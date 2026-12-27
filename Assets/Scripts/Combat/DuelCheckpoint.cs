using System.Runtime.InteropServices;

namespace Cd.Combat
{
    // The online simulation runs at four-byte word boundaries in Fusion. Keep this
    // a value-only copy: no clip strings, object references or platform-sized bools.
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct DuelCheckpoint : IFinisherView
    {
        public FighterCheckpoint Player, Rival;
        public double ArenaHalfWidth, MaxSeparation;
        public int Frame, RoundNumber, RemainingFrames, PlayerWins, RivalWins, PlayerLeft;
        public MatchPhase Phase;
        internal FinisherCommand PlayerMotion, RivalMotion;
        internal int StopUntil;
        // The longest film is 924 ticks, the contest 150, the windup 27.
        internal ushort FilmTick;
        internal byte WindupTick, ContestTick;
        internal sbyte P1Error, P2Error;
        internal byte Winner, Caster;
        internal FinisherStop StopReason;

        public MatchSnapshot Snapshot => View();
        public int FinisherTick => FilmTick;
        public int ChargeTick => WindupTick;
        public int ClashTick => ContestTick;
        public int PlayerError => P1Error;
        public int RivalError => P2Error;
        public int ClashWinner => Winner;
        public int PlayerCommand => PlayerMotion.Progress;
        public int RivalCommand => RivalMotion.Progress;
        public FinisherStop StoppedBy => StopReason;
        public bool PlayerCasting => FinisherTick > 0 && Caster != 0;
        public bool BookCasting => FinisherTick > 0 && !(Caster != 0 ? Player.IsFish : Rival.IsFish);
        public bool ChargingPlayer => ChargeTick > 0 && Caster != 0;
        public bool StoppedPlayer => StoppedBy != FinisherStop.None && Caster != 0;

        public MatchSnapshot View() => new MatchSnapshot(Phase, Frame, RoundNumber, RemainingFrames,
            Player.View(), Rival.View(), PlayerWins, RivalWins);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct FighterCheckpoint
    {
        public double X, Y, Defense, Token, Recoil, HitY, Lift;
        internal double DescentHeight, BlockDistance, MotionStartX, CastOrigin;
        // Frame counts simulation ticks. FighterSnapshot.ActionFrame is a mapped
        // animation sample and cannot recover a shortened startup or recovery.
        public int Frame, Facing, Direction, HpUnits, Stun, Recovery, Level, Charge, HoldUntil, RecoveryTicks;
        public MoveId StrikeId;
        public FighterStateType State;
        public HitReaction Reaction;
        // All eight timers and directions fit in two four-byte Fusion words.
        internal sbyte PreviousDirection, TapDirection;
        internal byte TapWindow, Flight, JumpBuffer, ParryWindow, ParryCooldown, CounterBuffer;
        internal ushort Flags;
        internal byte BufferedFinisher, AttackIndex;
        internal byte RawDirections, DirectionTicks, QueuedJump, DashAttack;
        internal sbyte WalkDirection, TakeoffDirection, QueuedJumpDirection;
        internal byte FlightEnd;
        internal ushort DescentStart;
        internal byte BlockTicks, BlockDuration;
        public ushort BurstTicks, BurstCooldownTicks;
        internal LocalAttackTiming Timing;
        internal const int Fish = 4, GuardHeld = 8, AirUsed = 16, Chasing = 32, CounterStep = 64;
        internal const int StepIn = 128, WallBounced = 256, ChaseArc = 512, FellFromAir = 1024;
        internal bool IsFish => (Flags & Fish) != 0;
        internal const int Spent = 1, Linked = 2;
        internal ComboChain Combo;
        internal DuelAttackBuffer Pending;

        public FighterSnapshot View()
        {
            int actionFrame = Frame;
            var move = MoveId.None;
            if (State == FighterStateType.Attack)
            {
                move = StrikeId;
                int start = (Flags & Linked) != 0 ? Timing.LinkStart : Timing.Start;
                actionFrame = Timing.Sample(Strike.Get(move), Frame, start, RecoveryTicks);
            }
            int cancelFrames = Combo.Window(Frame, true);
            if (Flight != 0 && StrikeId == MoveId.AirPunch)
                cancelFrames = System.Math.Clamp(FlightEnd - Flight -
                    LocalAttackTiming.For(MoveId.AirKick).LinkStart + 1, 0, cancelFrames);
            return new FighterSnapshot(X, Y, Facing, State, HpUnits / 100.0, Defense, Token,
                move, actionFrame, Level, Charge / (double)MatchRules.FramesPerSecond,
                direction: Direction, comboHits: Combo.Hits, cancelFrames: cancelFrames,
                attackIndex: State == FighterStateType.Attack && (Flags & Linked) != 0 ? AttackIndex : 0,
                stunTicks: State == FighterStateType.HitStun ? Stun : 0,
                guardImpactFrame: State == FighterStateType.Guard && Recovery > 0 && Frame >= 101 - Recovery
                    ? 101 - Recovery : 0,
                burstTicks: BurstTicks, burstCooldownTicks: BurstCooldownTicks, reaction: Reaction);
        }
    }
}
