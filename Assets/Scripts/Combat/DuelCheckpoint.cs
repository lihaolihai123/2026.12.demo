using System.Runtime.InteropServices;

namespace Cd.Combat
{
    // The online simulation runs at four-byte word boundaries in Fusion. Keep this
    // a value-only copy: no clip strings, object references or platform-sized bools.
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct DuelCheckpoint
    {
        public FighterCheckpoint Player, Rival;
        public double ArenaHalfWidth, MaxSeparation;
        public int Frame, RoundNumber, RemainingFrames, PlayerWins, RivalWins, PlayerLeft;
        public MatchPhase Phase;

        public MatchSnapshot View() => new MatchSnapshot(Phase, Frame, RoundNumber, RemainingFrames,
            Player.View(), Rival.View(), PlayerWins, RivalWins);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct FighterCheckpoint
    {
        public double X, Y, Defense, Token, Recoil, HitY, Lift;
        // Frame counts simulation ticks. FighterSnapshot.ActionFrame is a mapped
        // animation sample and cannot recover a shortened startup or recovery.
        public int Frame, Facing, Direction, HpUnits, Stun, Recovery, Level, Charge, HoldUntil, RecoveryTicks;
        public MoveId StrikeId;
        public FighterStateType State;
        // All eight timers and directions fit in two four-byte Fusion words.
        internal sbyte PreviousDirection, TapDirection;
        internal byte TapWindow, Flight, JumpBuffer, ParryWindow, ParryCooldown, CounterBuffer;
        internal int Flags;
        internal const int Fish = 4, GuardHeld = 8, AirUsed = 16, Chasing = 32, CounterStep = 64;
        internal bool IsFish => (Flags & Fish) != 0;
        internal const int Spent = 1, Linked = 2;
        internal ComboChain Combo;
        internal LocalAttackQueue Pending;

        public FighterSnapshot View()
        {
            int actionFrame = Frame;
            var move = MoveId.None;
            if (State == FighterStateType.Attack)
            {
                move = StrikeId;
                var timing = LocalAttackTiming.For(move);
                int start = (Flags & Linked) != 0 ? timing.LinkStart : timing.Start;
                actionFrame = timing.Sample(Strike.Get(move), Frame, start, RecoveryTicks);
            }
            return new FighterSnapshot(X, Y, Facing, State, HpUnits / 100.0, Defense, Token,
                move, actionFrame, Level, Charge / (double)MatchRules.FramesPerSecond,
                direction: Direction, comboHits: Combo.Hits, cancelFrames: Combo.Window(Frame),
                attackIndex: State == FighterStateType.Attack && (Flags & Linked) != 0
                    ? System.Math.Max(1, Combo.Hits - ((Flags & Spent) != 0 ? 1 : 0)) : 0,
                stunTicks: State == FighterStateType.HitStun ? Stun : 0,
                guardImpactFrame: State == FighterStateType.Guard && Recovery > 0 && Frame >= 101 - Recovery
                    ? 101 - Recovery : 0);
        }
    }
}
