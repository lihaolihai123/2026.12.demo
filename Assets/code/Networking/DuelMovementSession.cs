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
        int frame;
        MovementProbe probe;
        CombatProbe combat;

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
            if (duel) duel.SetNetworkStatus("连接已断开");
            Debug.LogWarning($"[Duel] disconnected {reason}");
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && bridge) bridge.ClearInput();
        }

        void Update()
        {
            if (!playing) return;
            probe?.QueueKeys(isHost, frame);
            combat?.QueueKeys(isHost);
            var k = combat?.Device ?? probe?.Device ?? Keyboard.current;
            if ((combat == null && probe == null && !Application.isFocused) || k == null)
            {
                bridge.ClearInput();
                return;
            }
            int x = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0);
            bridge.SetMove(new Vector2(x, 0));
            bridge.SetButton(FightButton.Jump, k.wKey.wasPressedThisFrame || k.wKey.isPressed);
            bridge.SetButton(FightButton.Crouch, k.sKey.isPressed);
            bridge.SetButton(FightButton.Guard, k.hKey.isPressed);
            bridge.SetButton(FightButton.Breakthrough, k.eKey.isPressed);
            bridge.SetButton(FightButton.BasicAttack, k.jKey.wasPressedThisFrame || k.jKey.isPressed);
            bridge.SetButton(FightButton.Kick, k.kKey.wasPressedThisFrame || k.kKey.isPressed);
            bridge.SetButton(FightButton.Heavy, k.uKey.wasPressedThisFrame || k.uKey.isPressed);
            bridge.SetButton(FightButton.Roundhouse, k.iKey.wasPressedThisFrame || k.iKey.isPressed);
            bridge.SetButton(FightButton.Pulse, k.spaceKey.wasPressedThisFrame || k.spaceKey.isPressed);
            bridge.SetButton(FightButton.Rematch, isHost && (k.rKey.wasPressedThisFrame || k.rKey.isPressed));
        }

        void OnDestroy()
        {
            probe?.Dispose();
            combat?.Dispose();
        }

        internal void Present(DuelMovement.CombatFrame state)
        {
            if (!duel) return;
            frame = state.Frame;
            bool joined = state.Guest != PlayerRef.None;
            if (playing != joined)
            {
                playing = joined;
                bridge.ClearInput();
                Debug.Log($"[Duel] playing={playing} local={(isHost ? "P1" : "P2")}");
            }
            duel.ShowNetworkFrame(state, isHost, playing);
            if (playing) probe?.Trace(state);
            if (playing) combat?.Trace(state);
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
                $"P1={a.State},{a.Position.x:F2},{a.Position.y:F2},{a.Facing} P2={b.State},{b.Position.x:F2},{b.Position.y:F2},{b.Facing}");
            finished = frame >= 340;
            if (trace != lastTrace || finished)
            {
                Debug.Log($"[Motion] {frame} {trace}");
                lastTrace = trace;
            }
        }
    }
}
