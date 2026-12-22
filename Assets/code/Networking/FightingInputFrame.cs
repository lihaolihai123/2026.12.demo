using Fusion;
using UnityEngine;

namespace ArenaDemo.Networking
{
    /// <summary>
    /// 格斗游戏单个 Fusion Tick 的玩家输入包。
    /// 这里只传输入意图；HP、命中、硬直和招式结果由战斗模拟计算。
    /// </summary>
    public struct FightingInputFrame : INetworkInput
    {
        public Vector2 Move;
        public NetworkButtons Buttons;
        /// <summary>短促按下沿；用于避免 Update 中的按下/松开落在两个 OnInput 之间而丢失。</summary>
        public NetworkButtons Pressed;
        // Only used in the two-player duel. Discard inputs from an earlier round.
        public int DuelRound, AttackHistory, InputSequence;

        public bool IsHeld(FightButton button) => Buttons.IsSet(button);

        public bool WasPressed(FightButton button, NetworkButtons previous)
        {
            return Pressed.IsSet(button) || (Buttons.IsSet(button) && !previous.IsSet(button));
        }

        public bool WasReleased(FightButton button, NetworkButtons previous)
        {
            return !Buttons.IsSet(button) && previous.IsSet(button);
        }
    }

    /// <summary>
    /// 按钮编号是网络协议的一部分；已发布联机版本后不要随意重排或复用编号。
    /// </summary>
    public enum FightButton
    {
        Jump = 0,
        Crouch = 1,
        Guard = 2,
        Charge = 3,
        Breakthrough = 4,
        BasicAttack = 5,
        SkillI = 6,
        SkillO = 7,
        SkillP = 8,
        Kick = 9,
        Heavy = 10,
        Roundhouse = 11,
        Pulse = 12,
        Rematch = 13
    }
}
