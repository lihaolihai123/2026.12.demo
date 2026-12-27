using System;

namespace Cd.Combat
{
    // Training checks actual hits and combo counters, never raw attack keys.
    public sealed partial class DuelLessons
    {
        public const int Last = 13;
        public int Step { get; private set; } = 1;
        public bool Passed { get; private set; }
        public bool Complete => Step == Last && Passed;
        int flags, blocks, sequence;
        static readonly MoveId[] Three = { MoveId.Normal, MoveId.Kick, MoveId.Roundhouse };
        static readonly MoveId[] Four = { MoveId.Normal, MoveId.Normal, MoveId.Kick, MoveId.Roundhouse };
        static readonly MoveId[] Air = { MoveId.Heavy, MoveId.Roundhouse };
        public void Start(int step, bool demonstrate = false)
        {
            Step = Math.Clamp(step,1,Last);
            Passed = false;
            flags = blocks = sequence = 0;
            Demonstrating = demonstrate;
            ShownInput = default;
            DemoFinished = Retry = wonTiming = false;
            Cue = "";
            MotionIndex = -1;
        }

        public InputFrame Opponent(in MatchSnapshot s)
        {
            if (Step == 1 || Passed) return default;
            // Keep the guard lesson's telegraph on tick 84 after shortening the motion.
            if (Step == 11 && s.Frame >= 72)
                return FinisherCommand.Perform(s.Frame - 72, s.Rival.Facing, false);
            if (Step == 12) return default;
            double dx = s.Player.X - s.Rival.X;
            if (Math.Abs(dx) > .83) return new InputFrame { Left = dx < 0, Right = dx > 0 };
            if (Step == 3 && s.Frame % 70 == 60) return new InputFrame { NormalPressed = true };
            if (Step == Last && s.Frame % 65 == 50)
                return s.Frame / 65 % 2 == 0 ? new InputFrame { KickPressed = true } :
                    new InputFrame { NormalPressed = true };
            return default;
        }

        public void Contact(CombatEvent e, in MatchSnapshot s)
        {
            if (Passed || Demonstrating) return;
            if (Step == 11 && e.Target == FighterId.Player && e.Move == MoveId.Finisher &&
                e.Kind is CombatEventKind.Blocked or CombatEventKind.GuardBroken)
                Passed = true;
            if (Step == 3 && e.Target == FighterId.Player && (e.Kind == CombatEventKind.Blocked || e.Kind == CombatEventKind.Parried))
                Passed = ++blocks == 3;
            if (e.Source != FighterId.Player || e.Kind != CombatEventKind.Hit) return;
            if (Step == 2)
            {
                if (e.Move is MoveId.Normal or MoveId.BodyRush or MoveId.Lunge) flags |= 1;
                if (e.Move == MoveId.Kick) flags |= 2;
                Passed = flags == 3;
            }
            if (Step >= 4 && Step <= 6)
            {
                var route = Step == 4 ? Three : Step == 5 ? Four : Air;
                if (e.ComboHits == 1) sequence = 0;
                if (sequence < route.Length && sequence + 1 == e.ComboHits && e.Move == route[sequence])
                    sequence++;
                else sequence = 0;
                Passed = sequence == route.Length && (Step != 6 || s.Rival.Y > 0);
            }
            if (e.Move == MoveId.Finisher && (Step is 9 or 10 || Step == 12 && wonTiming)) Passed = true;
        }

        public void Observe(in MatchSnapshot s)
        {
            if (Passed || Demonstrating) return;
            var p = s.Player;
            if (Step == 1)
            {
                if (p.State == FighterStateType.Move) flags |= p.Direction < 0 ? 1 : 2;
                if (p.State == FighterStateType.Jump) flags |= 4;
                if (p.State == FighterStateType.Crouch) flags |= 8;
                Passed = flags == 15;
            }
            if (Step == 7) Passed = p.Token >= 100;
            if (Step == 8) Passed = p.BurstTicks > 0;
            if (Step == Last) Passed = s.IsRoundOver && s.RoundWinner == FighterId.Player;
        }

        public string Hint(in MatchSnapshot s)
        {
            if (Demonstrating) return Cue.Length == 0 ? "先看角色示范，再跟着练习" : Cue;
            if (Complete) return "教学完成    Enter 返回主菜单    R 再战";
            if (Passed) return "完成！    即将进入下一课";
            if (Retry) return "再来一次    自动重置站位与蓝条";
            if (s.IsRoundOver) return "再试一次    按 R 重练本课";
            string Key(int bit, string key) => (flags & bit) != 0 ? "<color=#70F5C4>" + key + "</color>" : key;
            return Step switch
            {
                1 => Key(1,"A 左移")+"    "+Key(2,"D 右移")+"    "+Key(4,"W 跳跃")+"    "+Key(8,"S 下蹲"),
                2 => "贴近对手，分别命中    "+Key(1,"J 刺拳")+"    "+Key(2,"K 正踢"),
                3 => "按住 H 格挡刺拳     "+blocks+" / 3",
                4 => "命中后迅速接招    J → K → I",
                5 => "连续两拳要松开再按    J → J → K → I",
                6 => "升龙挑空后接回旋踢    U → I",
                7 => "拳脚命中积满蓝条    "+(int)s.Player.Token+" / 100",
                8 => s.Player.Token < 50 ? "拳脚命中积攒 50 蓝，再按 L 爆气" : "按 L 爆气    消耗 50 蓝，强化 8 秒",
                9 => "大肥鱼    0.8 秒内搓一次下前，按 O 确认",
                10 => "克劳德    0.8 秒内搓一次下后，按 O 确认",
                11 => "看到蓄力就按住 H    挡下终结技只承受 20% 伤害",
                12 => "下前 + O    陪练同步出招，双圈重合时点一次 J",
                _ => "击败陪练    空格消耗 20 蓝    满蓝长按 E 突破"
            };
        }
    }
}
