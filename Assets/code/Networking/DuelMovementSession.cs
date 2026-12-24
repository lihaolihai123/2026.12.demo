using System;
using Cd.Combat;
using Cd.Duel;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArenaDemo.Networking
{
    public sealed class DuelMovementSession : MonoBehaviour
    {
        CloudeDuel duel;
        FusionFightingInputBridge bridge;
        bool isHost, playing;
        int frame, roundKey;
        DuelMovement.CombatFrame latest;
        NetworkRunner runner;
        bool received;
        float nextPing;
        int ping;
        float measuredSince, nextReport;
        int draws, lowPing, highPing, snapshotsMissed;
        float lostGroups;
        DuelPoseFilter filter;
        readonly RemotePlayback opponent = new RemotePlayback();
        void Awake() => runner = GetComponent<NetworkRunner>();
        MovementProbe probe;
        CombatProbe combat;

        internal void Configure(FusionFightingInputBridge input, bool host)
        {
            bridge = input;
            isHost = host;
        }

        internal void Attach(CloudeDuel view)
        {
            playing = false;
            received = false;
            roundKey = rematchFrames = 0;
            nextPing = 0;
            filter = default;
            opponent.Reset();
            duel = view;
            if(bridge)bridge.ClearInput();
        }

        int rematchFrames;
        internal void RequestRematch()=>rematchFrames=6;
        internal void ClearMenuInput(){ if(bridge)bridge.ClearInput(); }

        public static void Connect(CloudeDuel view)
        {
            var go = new GameObject("Duel NetworkRunner");
            go.AddComponent<NetworkRunner>();
            var session = go.AddComponent<DuelMovementSession>();
            session.duel = view;
            session.bridge = go.AddComponent<FusionFightingInputBridge>();
            session.bridge.Shutdown += reason => session.Disconnected(reason.ToString());
            var launch = go.AddComponent<FusionSessionAutoStart>();
            launch.Started += session.Ready;
            launch.Failed += session.Disconnected;
            if (Application.isBatchMode &&
                Array.IndexOf(Environment.GetCommandLineArgs(), "-movementProbe") >= 0)
                session.probe = new MovementProbe();
            if (Application.isBatchMode &&
                Array.IndexOf(Environment.GetCommandLineArgs(), "-combatProbe") >= 0)
                session.combat = new CombatProbe();
            view.SetNetworkStatus("正在连接");
        }

        void Ready(NetworkRunner runner)
        {
            isHost = runner.IsServer;
            duel.SetNetworkStatus(isHost ? "P1 等待对手" : "P2 正在同步");
            if (!isHost) return;
            var prefab = Resources.Load<NetworkObject>("DuelMovement");
            if (!prefab || !runner.Spawn(prefab))
                throw new InvalidOperationException("DuelMovement network prefab unavailable");
        }

        void Disconnected(string reason)
        {
            playing = false;
            received = false;
            opponent.Reset();
            if (bridge) bridge.ClearInput();
            if (duel) duel.SetNetworkStatus("连接已断开");
            Debug.LogWarning($"[Duel] disconnected {reason}");
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && bridge) bridge.ClearInput();
        }

        void Update()
        {
            if (!playing || !duel) return;
            if (duel.MenuBlocksInput)
            {
                bridge.SampleDuel(default, isHost && rematchFrames > 0);
                if(rematchFrames>0)rematchFrames--;
                return;
            }
            probe?.QueueKeys(isHost, frame);
            combat?.QueueKeys(isHost);
            var k = combat?.Device ?? probe?.Device ?? Keyboard.current;
            if ((combat == null && probe == null && !Application.isFocused) || k == null)
            {
                bridge.ClearInput();
                return;
            }
            InputFrame keys = default;
            DuelControls.SampleFirst(k, ref keys);
            bridge.SampleDuel(keys, isHost && (k.rKey.wasPressedThisFrame || k.rKey.isPressed));
        }

        void OnDestroy()
        {
            probe?.Dispose();
            combat?.Dispose();
        }

        internal void Present(DuelMovement.CombatFrame state)
        {
            if (!duel) return;
            if (state.RoundKey < roundKey || (state.RoundKey == roundKey && state.Frame < frame)) return;
            if (state.RoundKey == roundKey && state.Frame > frame + 1)
                snapshotsMissed += state.Frame - frame - 1;
            frame = state.Frame;
            bool joined = state.Guest != PlayerRef.None;
            if (roundKey != state.RoundKey)
            {
                roundKey = state.RoundKey;
                bridge.BeginDuelRound(roundKey);
                filter = default;
                draws = highPing = snapshotsMissed = 0;
                lostGroups = 0;
                lowPing = int.MaxValue;
                measuredSince = Time.unscaledTime;
                nextReport = measuredSince + 2;
            }
            if (playing != joined)
            {
                playing = joined;
                Debug.Log($"[Duel] playing={playing} local={(isHost ? "P1" : "P2")}");
            }
            latest = state;
            if (!isHost)
            {
                if (playing && state.Phase == MatchPhase.Playing)
                    opponent.Push(roundKey, state.Simulation.Match, Math.Max(state.FirstHit.Frame, state.SecondHit.Frame));
                else opponent.Reset();
            }
            received = true;
            if (isHost) Draw();
            if (playing) probe?.Trace(state);
            if (playing) combat?.Trace(state);
        }

        // For the guest only, include keys sampled in Update even if Fusion ran first.
        void LateUpdate()
        {
            if (!isHost) Draw();
        }

        void Draw()
        {
            if (!received || !duel || !bridge || !runner || !runner.IsRunning) return;
            received = false;
            if (playing && Time.unscaledTime >= nextPing)
            {
                var peer = isHost ? latest.Guest : runner.LocalPlayer;
                if (runner.IsPlayerValid(peer))
                    ping = Mathf.RoundToInt((float)runner.GetPlayerRtt(peer) * 1000);
                nextPing = Time.unscaledTime + .5f;
            }
            MatchSnapshot? pose = null;
            float? hostTick = null, hostActionFrame = null;
            if (!isHost && playing)
            {
                bool blocked = duel.MenuBlocksInput || !Application.isFocused;
                var predicted = bridge.Predict(latest.Simulation, latest.GuestAck, blocked);
                if (!blocked && latest.Phase == MatchPhase.Playing && !predicted.IsRoundOver)
                    pose = filter.Apply(predicted, Time.unscaledDeltaTime);
                else filter = default;
                if (latest.Phase == MatchPhase.Playing)
                {
                    // Replay only P1 on a smooth clock. P2 keeps the current local input,
                    // even on renders between two distinct authoritative snapshots.
                    pose = opponent.Apply(pose ?? latest.View(), Time.unscaledDeltaTime, out float action);
                    hostTick = opponent.SampleTick;
                    hostActionFrame = action;
                    TrackConnection();
                }
            }
            duel.ShowNetworkFrame(latest, isHost, playing, pose, ping, hostTick, hostActionFrame);
        }

        void TrackConnection()
        {
            draws++;
            if (ping > 0) lowPing = Mathf.Min(lowPing, ping);
            highPing = Mathf.Max(highPing, ping);
            if (runner.TryGetFusionStatistics(out var stats) &&
                stats.SimulationSnapshot.Stats.TryGetValue(Fusion.Statistics.FusionStatType.StateFragmentGroupsLost,
                    out float lost)) lostGroups += lost;
            float now = Time.unscaledTime;
            if (now < nextReport) return;
            var sync = bridge.Rollback;
            Debug.Log($"[Rollback] P2 round={roundKey} frame={frame} rtt={ping}ms " +
                $"range={(lowPing == int.MaxValue ? 0 : lowPing)}-{highPing}ms fps={draws / (now - measuredSince):F0} " +
                $"pending={sync.Depth} rewinds={sync.Rewinds} replayed={sync.Resimulated} " +
                $"corrections={sync.Corrections} overflow={sync.Overflows} missingInputTicks={latest.MissingInputs} " +
                $"skippedViewTicks={snapshotsMissed} lostStateGroups={lostGroups:F0} route={runner.CurrentConnectionType} " +
                $"hostBufferTicks={opponent.BufferTicks:F1} hostHolds={opponent.Holds}");
            measuredSince = now;
            nextReport = now + 5;
            lowPing = int.MaxValue;
            highPing = draws = 0;
        }
    }

    // Only used by the headless two-process test. Keep device sampling and Fusion input identical.
    internal sealed class MovementProbe : IDisposable
    {
        public readonly Keyboard Device = InputSystem.AddDevice<Keyboard>();
        string lastTrace;
        bool finished;

        public void Dispose()
        {
            if (Device.added) InputSystem.RemoveDevice(Device);
        }

        public void QueueKeys(bool host, int frame)
        {
            var keys = new UnityEngine.InputSystem.LowLevel.KeyboardState();
            if (host)
            {
                if (frame is >= 24 and < 42 or >= 155 and < 202) keys.Press(Key.D);
                if (frame is >= 155 and < 165) keys.Press(Key.W);
                if (frame is >= 245 and < 290) keys.Press(Key.S);
            }
            else
            {
                if (frame is >= 75 and < 99) keys.Press(Key.A);
                if (frame is >= 155 and < 200) keys.Press(Key.S);
                if (frame is >= 245 and < 255) keys.Press(Key.W);
            }
            InputSystem.QueueStateEvent(Device, keys);
        }

        public void Trace(DuelMovement.CombatFrame state)
        {
            if (finished) return;
            int frame = state.Frame;
            var a = state.First;
            var b = state.Second;
            var trace = FormattableString.Invariant(
                $"P1={a.State},{a.X:F2},{a.Y:F2},{a.Facing} P2={b.State},{b.X:F2},{b.Y:F2},{b.Facing}");
            finished = frame >= 340;
            if (trace != lastTrace || finished)
            {
                Debug.Log($"[Motion] {frame} {trace}");
                lastTrace = trace;
            }
        }
    }
}
