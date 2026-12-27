using System;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat
{
    public enum FinisherStop { None, OutOfReach, Evaded, Blocked, Interrupted }

    // The local simulation and the network playback frame expose the same HUD data.
    public interface IFinisherView
    {
        MatchSnapshot Snapshot { get; }
        int FinisherTick { get; }
        bool PlayerCasting { get; }
        bool BookCasting { get; }
        int PlayerCommand { get; }
        int RivalCommand { get; }
        int ChargeTick { get; }
        bool ChargingPlayer { get; }
        FinisherStop StoppedBy { get; }
        bool StoppedPlayer { get; }
        int ClashTick { get; }
        int PlayerError { get; }
        int RivalError { get; }
        int ClashWinner { get; }
    }

    // Normal combat continues through the telegraph. Only the
    // timing challenge and a confirmed cinematic suspend the simulation.
    public sealed partial class MatchController : IFinisherView
    {
        // C1..C26 are visible. On C27 (0.45 s) resolve the final interrupt,
        // guard and reach before publishing T1. The counter-cast window stays independent.
        public const int ChargeDuration = MatchRules.FinisherChargeFrames, ClashWindow = 9;
        public const int ClashTargetTick = 90, ClashInputEnd = 102, ClashDuration = 150;
        public const double FinisherReach = 2.8;
        FinisherCommand playerMotion, rivalMotion;
        public int PlayerCommand => playerMotion.Progress;
        public int RivalCommand => rivalMotion.Progress;
        public int ChargeTick { get; private set; }
        public bool ChargingPlayer => ChargeTick > 0 && playerCast;
        public FinisherStop StoppedBy { get; private set; }
        public bool StoppedPlayer => StoppedBy != FinisherStop.None && playerCast;
        int stopUntil;
        public int ClashTick { get; private set; }
        public int PlayerError { get; private set; } = -1;
        public int RivalError { get; private set; } = -1;
        public int ClashWinner { get; private set; }

        void ResetFinisher()
        {
            playerMotion = rivalMotion = default;
            ChargeTick = ClashTick = FinisherTick = ClashWinner = stopUntil = 0;
            PlayerError = RivalError = -1;
            playerCast = false;
            StoppedBy = FinisherStop.None;
        }

        bool TickFinisher(ref InputFrame a, ref InputFrame b)
        {
            if (FinisherTick > 0) { AdvanceFinisher(1); return true; }
            if (ClashTick > 0) { AdvanceClash(a.NormalPressed, b.NormalPressed); return true; }
            if (frame >= stopUntil) StoppedBy = FinisherStop.None;
            if (remaining <= 1) { ChargeTick = 0; return false; }
            if (player.ProtectedFromHits || rival.ProtectedFromHits)
            {
                playerMotion = rivalMotion = default;
                player.CancelFinisherInput();
                rival.CancelFinisherInput();
                if (ChargeTick == 0) return false;
            }
            else if (ChargeTick <= ClashWindow)
            {
                // Evaluate both seats against the same frame before choosing a caster.
                bool p1 = (ChargeTick == 0 || !playerCast) && player.TryFinisher(ref playerMotion, a, frame);
                bool p2 = (ChargeTick == 0 || playerCast) && rival.TryFinisher(ref rivalMotion, b, frame);
                if (p1 || p2) StoppedBy = FinisherStop.None;
                if (p1 && p2 || ChargeTick > 0 && (p1 || p2))
                {
                    ClearBufferedAttacks();
                    ChargeTick = ClashWinner = 0;
                    PlayerError = RivalError = -1;
                    ClashTick = 1;
                    frame++;
                    Publish(MatchPhase.Playing);
                    return true;
                }
                if (p1 || p2) playerCast = p1;
                else if (ChargeTick == 0) return false;
            }
            ChargeTick++;
            if (playerCast) a = default;
            else b = default;
            return false;
        }

        void StopCharge(FinisherStop reason)
        {
            ChargeTick = 0;
            StoppedBy = reason;
            stopUntil = frame + 54;
        }

        void ResolveCharge(ref CombatEvent? first, ref CombatEvent? second)
        {
            // A strike connecting on the final startup tick still interrupts.
            if ((playerCast ? second : first).HasValue)
            {
                StopCharge(FinisherStop.Interrupted);
                return;
            }
            if (ChargeTick < ChargeDuration) return;
            ChargeTick = 0;
            var caster = playerCast ? player : rival;
            var target = playerCast ? rival : player;
            var miss = caster.FinisherMiss(target);
            if (miss != FinisherStop.None)
            {
                StopCharge(miss);
                caster.RecoverFinisher(blocked: false);
                return;
            }
            if (target.BlocksFinisher)
            {
                StopCharge(FinisherStop.Blocked);
                var hit = Strike.Get(MoveId.Finisher);
                if (playerCast) first = Resolve(hit, player, rival, FighterId.Player, FighterId.Rival);
                else second = Resolve(hit, rival, player, FighterId.Rival, FighterId.Player);
                caster.RecoverFinisher(blocked: true);
                return;
            }
            ClearBufferedAttacks();
            FinisherTick = 1;
        }

        // Errors are measured against the ring the players just saw. Never replace
        // the first press and never decide a tie from input processing order.
        void AdvanceClash(bool punchA, bool punchB)
        {
            frame++;
            if (ClashTick <= ClashInputEnd)
            {
                int error = Math.Abs(ClashTick - ClashTargetTick);
                if (punchA && PlayerError < 0) PlayerError = error;
                if (punchB && RivalError < 0) RivalError = error;
                if (ClashTick == ClashInputEnd)
                {
                    bool a = Scored(PlayerError), b = Scored(RivalError);
                    if (a != b) ClashWinner = a ? 1 : 2;
                    else if (a && Math.Abs(PlayerError - RivalError) > 1)
                        ClashWinner = PlayerError < RivalError ? 1 : 2;
                }
            }
            if (ClashTick < ClashDuration)
            {
                ClashTick++;
                Publish(MatchPhase.Playing);
                return;
            }

            ClashTick = 0;
            ClearBufferedAttacks();
            if (ClashWinner != 0)
            {
                playerCast = ClashWinner == 1;
                FinisherTick = 1;
                Publish(MatchPhase.Playing);
                return;
            }
            bool trade = Scored(PlayerError) && Scored(RivalError);
            double lostA = player.Repel(trade), lostB = rival.Repel(trade);
            CombatEvent? one = trade ? new CombatEvent(CombatEventKind.Hit, frame, round,
                FighterId.Player, FighterId.Rival, lostB, MoveId.Finisher, 1, (int)Math.Round(lostB * 100)) : null;
            CombatEvent? two = trade ? new CombatEvent(CombatEventKind.Hit, frame, round,
                FighterId.Rival, FighterId.Player, lostA, MoveId.Finisher, 1, (int)Math.Round(lostA * 100)) : null;
            if (player.Hp == 0 || rival.Hp == 0) EndRound(one, two);
            else
            {
                Publish(MatchPhase.Playing);
                Notify(one, two, null, null);
            }
        }

        static bool Scored(int error) => error >= 0 && error <= 10;
    }

    internal sealed partial class Fighter
    {
        int bufferedFinisher;
        double motionStartX, castOrigin;
        internal void CancelFinisherInput() => bufferedFinisher = 0;
        internal bool BlocksFinisher => state == Guard;

        internal bool TryFinisher(ref FinisherCommand motion, in InputFrame input, int tick)
        {
            if (input.ClearAttackBuffer) CancelFinisherInput();
            bool command = motion.Sample(input, facing, fish, tick);
            if (motion.Started) motionStartX = X;
            // A confirm during an attack's last startup frames may only cancel a
            // connected attack. A whiff never converts a queued input into a cast.
            bool cancel = state == Attack && CancelFrames > 0;
            if (bufferedFinisher > 0)
            {
                bufferedFinisher--;
                if (cancel) command = true;
                if (state != Attack) bufferedFinisher = 0;
            }
            bool landed = state == Jump && flight > 0 && flight >= FlightLimit && Y <= .001;
            if (!command || token < MatchRules.MaxEnergy || (flight != 0 && !landed) || Y > .001 || blockTicks > 0)
                return false;
            if (state == Attack && !cancel)
            {
                if (!spent && frame <= ActiveEnd) bufferedFinisher = ComboChain.BufferFrames;
                return false;
            }
            if (!cancel && !landed && state is not (Idle or Crouch or Move)) return false;
            // Compensate only Cloude's own retreat during this motion,
            // up to one walking cycle. The opponent can still move away or jump.
            double retreat = fish ? 0 : Math.Clamp((motionStartX - X) * facing, 0, .68);
            castOrigin = X + facing * retreat;
            token = 0;
            ClearBufferedAttacks();
            if (cancel) combo.CloseWindow();
            Enter(Idle, cancel);
            return true;
        }

        internal FinisherStop FinisherMiss(Fighter other)
        {
            if (other.ProtectedFromHits || other.Y > 1.15 && other.state != HitStun)
                return FinisherStop.Evaded;
            if ((other.X - X) * facing < 0) return FinisherStop.Evaded;
            return (other.X - castOrigin) * facing > MatchController.FinisherReach
                ? FinisherStop.OutOfReach : FinisherStop.None;
        }

        internal void RecoverFinisher(bool blocked)
        {
            // A spent finisher has no second hit, pulse beam or pulse animation.
            ClearBufferedAttacks();
            combo = default;
            strike = Strike.Get(MoveId.Finisher);
            timing = LocalAttackTiming.For(strike.Id);
            linked = false;
            spent = true;
            Enter(Attack);
            frame = ActiveEnd + 1;
            recoveryTicks = blocked ? timing.Recovery : timing.MissRecovery;
        }

        internal double Repel(bool trade)
        {
            long loss = trade ? Math.Min(3000L, hpUnits) : 0;
            hpUnits -= loss;
            Enter(hpUnits == 0 ? Dead : HitStun);
            stun = 20;
            hitY = lift = Y = holdUntil = 0;
            recoil = -facing * .48 / (stun - 1);
            reaction = HitReaction.Body;
            return loss / 100.0;
        }
    }
}
