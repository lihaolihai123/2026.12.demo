using System;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat
{
    /// <summary>角力 BR02。1 米对应 100 设计单位，时间单位为 60 Hz 的战斗帧。</summary>
    public static class DuelClash
    {
        public const int HoldTicks = 7;
        public const int SlideTicks = 18;
        public const double SlideMetres = .24;
        const double HalfHeight = .10; // 与 CloudeDuel.DrawBox 的攻击框高度 .20 对齐

        // 身体半宽不参与角力。只看两片由脚底世界坐标出发的攻击区。
        internal static bool Overlap(FighterSnapshot a, FighterSnapshot b)
        {
            if (a.State != Attack || b.State != Attack || a.Move != b.Move ||
                a.Move is MoveId.None or MoveId.Finisher || a.Facing != -b.Facing) return false;
            var strike = Strike.Get(a.Move);
            if (a.ActionFrame < strike.First || a.ActionFrame > strike.Last ||
                b.ActionFrame < strike.First || b.ActionFrame > strike.Last) return false;
            double forward = (b.X - a.X) * a.Facing;
            return forward >= 0 && forward <= 2 * strike.Reach &&
                   Math.Abs(a.Y - b.Y) <= 2 * HalfHeight;
        }

        // 普通出招 Enter(Attack) 时清零 Direction。只有角力收招时双方同时反向滑行。
        // 直接读取确认快照，避免客机预测错误时冒出火花，亦无需增加网络包字段。
        public static bool IsActive(in MatchSnapshot match)
        {
            var a = match.Player;
            var b = match.Rival;
            return !match.IsRoundOver && a.State == Attack && b.State == Attack &&
                   a.Move == b.Move && a.Move != MoveId.None && a.Facing == -b.Facing &&
                   a.Direction == -a.Facing && b.Direction == -b.Facing;
        }

        internal static double Travel(int elapsed)
        {
            double t = Math.Clamp(elapsed / (double)SlideTicks, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }

    internal sealed partial class Fighter
    {
        // MatchController 已移动双方、限墙并确定朝向，此时还没有结算任何身体命中。
        // 第一次检测成功就消耗双方判定。第二次调用及后续帧都由 spent 阻止重复命中。
        internal Strike? ContactOrClash(Fighter other)
        {
            if (ruleset.Techniques && !spent && !other.spent && state == Attack &&
                other.state == Attack && strike.Id == other.strike.Id &&
                DuelClash.Overlap(Snapshot(), other.Snapshot()))
            {
                BeginClash();
                other.BeginClash();
                return null;
            }
            return Contact(other);
        }

        void BeginClash()
        {
            spent = true;
            combo = default;
            ClearBufferedAttacks();
            counterStep = chasing = false;
            flight = 0;

            // 仍属本招的收势，保留原动作和连段姿势。无 Receive / Confirm，无受击、得分或回能。
            // 这些量都随 FighterCheckpoint 保存。Attack 与 HitStun 互斥，分别使用停留计时和起始高度。
            direction = -facing;
            frame = ActiveEnd;
            recoveryTicks = DuelClash.SlideTicks;
            holdUntil = DuelClash.HoldTicks - 1; // 相交当帧已显示一次
            hitY = Y;
        }

        internal void AdvanceOrClash(InputFrame input, MatchRules rules)
        {
            if (state == Attack && spent && direction == -facing)
            {
                if (holdUntil > 0)
                {
                    holdUntil--;
                    return;
                }
                int elapsed = frame - ActiveEnd;
                if (elapsed < DuelClash.SlideTicks)
                {
                    // 仅施加本帧增量，墙边由 ResolveBodies 独立限位，另一方不会被拖走。
                    double next = DuelClash.Travel(elapsed + 1);
                    X += direction * DuelClash.SlideMetres * (next - DuelClash.Travel(elapsed));
                    Y = hitY * (1 - next);
                }
                else direction = 0;
            }
            // 复用原有收招、技能计时以及末段预输入。下一次进入 Attack 会重置方向。
            Advance(input, rules);
        }
    }
}
