using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using Fusion.Sockets;
using Cd.Combat;

namespace ArenaDemo.Networking
{
    /// <summary>
    /// 将 Input System/键鼠适配层采集的当前意图交给 Fusion 的 OnInput。
    /// 本组件不主动读取键盘，也不根据受击状态过滤输入。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FusionFightingInputBridge : MonoBehaviour, INetworkRunnerCallbacks
    {
        [SerializeField] private NetworkRunner runner;

        private Vector2 move;
        private NetworkButtons buttons;
        private NetworkButtons pressedSinceLastInput;
        private bool callbacksRegistered;
        private LocalDuelInput duelKeys;
        private DuelAttackStream attacks;
        private int duelRound;
        private bool clearAttacks;
        internal readonly DuelRollback Rollback = new DuelRollback();
        internal MatchSnapshot Predict(in RollbackFrame state, int ack, bool blocked)
        {
            var copy = duelKeys;
            var pending = copy.TakeOffline();
            pending.ClearAttackBuffer = clearAttacks;
            var stream = attacks;
            return Rollback.Reconcile(state, ack, pending, stream.Write(pending), blocked);
        }

        internal void BeginDuelRound(int round)
        {
            ClearInput();
            duelRound = round;
            Rollback.Reset();
            attacks = default;
            clearAttacks = false;
        }

        internal void SampleDuel(InputFrame keys, bool rematch, bool clash)
        {
            // The authoritative state decides whether an attack held with guard is a parry counter.
            // Preserve a fast roll and confirm, even if several render frames
            // land between two Fusion input callbacks.
            duelKeys.SampleOffline(keys, true);
            SetMove(new Vector2(keys.Horizontal, 0));
            SetButton(FightButton.Crouch, keys.Crouch);
            SetButton(FightButton.Guard, keys.Guard);
            SetButton(FightButton.Breakthrough, keys.BreakthroughHeld);
            SetButton(FightButton.Rematch, rematch);
            // An ordinary jab sent before the clash appeared must never
            // count as the guest's first (and only) timing attempt.
            SetButton(FightButton.Clash, clash);
        }

        /// <summary>由后续 InputAdapter 每帧更新；Fusion 在网络 Tick 取样并发送。</summary>
        public void SetMove(Vector2 value)
        {
            move = Vector2.ClampMagnitude(value, 1f);
        }

        /// <summary>按下/按住传 true，松开传 false；受击时也照常调用。</summary>
        public void SetButton(FightButton button, bool isHeld)
        {
            if (isHeld && !buttons.IsSet(button))
                pressedSinceLastInput.Set(button, true);
            buttons.Set(button, isHeld);
        }

        /// <summary>Runner 在运行时创建时可由启动脚本显式绑定。</summary>
        public void BindRunner(NetworkRunner networkRunner)
        {
            Unregister();
            runner = networkRunner;
            Register();
        }

        private void OnEnable() => Register();

        public void ClearInput()
        {
            move = default;
            buttons = pressedSinceLastInput = default;
            duelKeys = default;
            Rollback.Discard();
            clearAttacks = duelRound != 0;
        }

        private void OnDisable()
        {
            Unregister();
            ClearInput();
        }

        private void Register()
        {
            if (callbacksRegistered || runner == null)
                return;

            runner.AddCallbacks(this);
            callbacksRegistered = true;
        }

        private void Unregister()
        {
            if (!callbacksRegistered || runner == null)
                return;

            runner.RemoveCallbacks(this);
            callbacksRegistered = false;
        }

        public void OnInput(NetworkRunner inputRunner, NetworkInput input)
        {
            if (inputRunner != runner)
                return;

            var keys = duelKeys.TakeOffline();
            keys.ClearAttackBuffer = clearAttacks;
            clearAttacks = false;
            if (keys.JumpPressed) pressedSinceLastInput.Set(FightButton.Jump, true);
            int history = duelRound != 0 ? attacks.Write(keys) : 0;
            var sampledButtons = buttons;
            if (duelRound != 0)
            {
                sampledButtons.Set(FightButton.Crouch, keys.Crouch);
                sampledButtons.Set(FightButton.Guard, keys.Guard);
                sampledButtons.Set(FightButton.Breakthrough, keys.BreakthroughHeld);
                sampledButtons.Set(FightButton.BothDirections, keys.Left && keys.Right);
            }
            input.Set(new FightingInputFrame
            {
                Move = duelRound == 0 ? move : new Vector2(keys.Horizontal, 0),
                Buttons = sampledButtons,
                Pressed = pressedSinceLastInput,
                DuelRound = duelRound,
                InputSequence = duelRound != 0 && !runner.IsServer ? Rollback.Record(keys, history) : 0,
                AttackHistory = history
            });
            pressedSinceLastInput = default;
        }

        // Fusion requires the remaining callbacks even though this bridge does not use them.
        public void OnObjectExitAOI(NetworkRunner r, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner r, NetworkObject obj, PlayerRef player) { }
        public void OnPlayerJoined(NetworkRunner r, PlayerRef player) { }
        public void OnPlayerLeft(NetworkRunner r, PlayerRef player) { }
        public void OnInputMissing(NetworkRunner r, PlayerRef player, NetworkInput input) { }
        public event Action<ShutdownReason> Shutdown;
        public void OnShutdown(NetworkRunner r, ShutdownReason shutdownReason)
        {
            ClearInput();
            Shutdown?.Invoke(shutdownReason);
        }
        public void OnConnectedToServer(NetworkRunner r) { }
        public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason) { }
        public void OnConnectRequest(NetworkRunner r, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnConnectFailed(NetworkRunner r, NetAddress remoteAddress, NetConnectFailedReason reason) { }
        internal event Action<List<SessionInfo>> SessionsChanged;
        public void OnSessionListUpdated(NetworkRunner r, List<SessionInfo> sessionList) => SessionsChanged?.Invoke(sessionList);
        public void OnCustomAuthenticationResponse(NetworkRunner r, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner r, HostMigrationToken hostMigrationToken) { }
        public void OnReliableDataReceived(NetworkRunner r, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner r, PlayerRef player, ReliableKey key, float progress) { }
        public void OnSceneLoadDone(NetworkRunner r) { }
        public void OnSceneLoadStart(NetworkRunner r) { }
    }

    /// <summary>
    /// 玩家 NetworkObject 上的模拟基类模板。具体 Fighter 子类实现战斗规则。
    /// 受击/硬直过滤应在 SimulateFightTick 中按概要设计的状态机处理，不能丢弃输入包。
    /// </summary>
    public abstract class FightingInputSimulation : NetworkBehaviour
    {
        [Networked] private NetworkButtons PreviousButtons { get; set; }

        public sealed override void FixedUpdateNetwork()
        {
            if (!GetInput(out FightingInputFrame input))
                return;

            SimulateFightTick(input, PreviousButtons);
            PreviousButtons = input.Buttons;
        }

        /// <summary>每个 Fusion Tick 调用；此处只推进逻辑状态，不播放不可回滚的表现效果。</summary>
        protected abstract void SimulateFightTick(FightingInputFrame input, NetworkButtons previousButtons);
    }
}
