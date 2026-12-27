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
        enum InputPhase { Fight, Clash, Cinematic }
        InputPhase inputPhase;
        Gamepad sampledPad;
        DuelPadInput padInput;
        bool blocked;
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
            inputPhase = InputPhase.Fight;
            sampledPad = null;
            padInput = default;
            blocked = false;
            filter = default;
            opponent.Reset();
            duel = view;
            if(bridge)bridge.ClearInput();
        }

        int rematchFrames;
        internal void ConfigureArena(MatchController match)
        {
            if (duel) duel.ConfigureNetworkArena(match);
        }

        internal void RequestRematch()=>rematchFrames=6;
        internal void ClearMenuInput()
        {
            padInput = default;
            if (bridge) bridge.ClearInput();
        }

        public static void Connect(CloudeDuel view)
        {
            LocalPads.Assign(null, null, true);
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
            ClearMenuInput();
            if (duel) duel.SetNetworkStatus("连接已断开");
            Debug.LogWarning($"[Duel] disconnected {reason}");
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) ClearMenuInput();
        }

        // Each computer controls one fighter. P2 on a remote machine has the
        // same bindings as P1; the host assigns the input to its actual seat.
        Gamepad SelectDevice(Keyboard keyboard)
        {
            var current = LocalPads.Pad(0);
            var next = LocalPads.Available(current) ? current : null;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) next = null;
            else if (!DuelPadInput.Active(next))
            {
                foreach (var pad in Gamepad.all)
                    if (DuelPadInput.Active(pad)) { next = pad; break; }
            }
            if (next != current)
            {
                LocalPads.Last = next;
                LocalPads.Assign(next, null, true);
            }
            if (sampledPad != next)
            {
                // Keep the match running on a disconnect, but drop stale held
                // directions and any pending attacks from the previous device.
                ClearMenuInput();
                sampledPad = next;
            }
            return next;
        }

        void Update()
        {
            if (!playing || !duel || !bridge) return;
            bool probing = combat != null || probe != null;
            bool suspend = duel.MenuBlocksInput || (!probing && !Application.isFocused);
            if (suspend && !blocked) ClearMenuInput();
            blocked = suspend;
            bool request = isHost && rematchFrames > 0;
            bool clash = inputPhase == InputPhase.Clash;
            if (rematchFrames > 0) rematchFrames--;
            if (blocked)
            {
                bridge.SampleDuel(default, request, clash);
                return;
            }

            probe?.QueueKeys(isHost, frame);
            combat?.QueueKeys(isHost);
            var k = combat?.Device ?? probe?.Device ?? Keyboard.current;
            var device = probing ? null : SelectDevice(k);
            InputFrame keys = default;
            if (device != null) keys = padInput.Sample(device);
            else if (k != null)
            {
                InputFrame unused = default;
                DuelControls.Sample(k, ref keys, ref unused);
            }
            if (clash)
                keys = new InputFrame { NormalPressed = keys.NormalPressed &&
                    latest.Simulation.Match.ClashTick <= MatchController.ClashInputEnd };
            else if (inputPhase == InputPhase.Cinematic) keys = default;
            // In menu matches, including ranked, only the result screen can
            // request another game. South is also a combat button.
            if (!DuelMenu.Instance && isHost && latest.Phase == MatchPhase.MatchEnded)
                request |= k != null && (k.rKey.wasPressedThisFrame || k.rKey.isPressed) ||
                    device != null && device.buttonSouth.wasPressedThisFrame;
            bridge.SampleDuel(keys, request, clash);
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
                inputPhase = InputPhase.Fight;
                sampledPad = LocalPads.Pad(0);
                padInput = default;
                filter = default;
                opponent.Reset();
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
            var checkpoint = state.Simulation.Match;
            var phase = checkpoint.FinisherTick > 0 ? InputPhase.Cinematic :
                checkpoint.ClashTick > 0 ? InputPhase.Clash : InputPhase.Fight;
            if (inputPhase != phase)
            {
                inputPhase = phase;
                // Keep the sampled stick position so holding up through a
                // cinematic cannot create a fresh jump on the first live tick.
                bridge.ClearInput();
                filter = default;
                opponent.Reset();
            }
            if (!isHost)
            {
                if (playing && inputPhase == InputPhase.Fight && state.Phase == MatchPhase.Playing)
                    opponent.Push(roundKey, checkpoint, Math.Max(state.FirstHit.Frame, state.SecondHit.Frame));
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
            if (!isHost && playing && inputPhase == InputPhase.Fight)
            {
                bool noPrediction = duel.MenuBlocksInput || !Application.isFocused;
                var predicted = bridge.Predict(latest.Simulation, latest.GuestAck, noPrediction);
                if (!noPrediction && latest.Phase == MatchPhase.Playing && !predicted.IsRoundOver)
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
            int leadTicks = isHost ? 0 : Mathf.Clamp(runner.Tick.Raw - latest.SourceTick, 0, 36);
            duel.ShowNetworkFrame(latest, isHost, playing, pose, ping, hostTick, hostActionFrame, leadTicks);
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
