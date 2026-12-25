using System;

namespace Cd.Combat
{
    // Both duel modes use 60 Hz battle ticks. The authored clip and its
    // contact samples stay aligned even when preparation and recovery are shorter.
    public readonly struct LocalAttackTiming
    {
        public readonly int Start, LinkStart, Recovery, MissRecovery;

        LocalAttackTiming(int start, int link, int recovery, int miss)
        {
            Start = start;
            LinkStart = link;
            Recovery = recovery;
            MissRecovery = miss;
        }

        public static LocalAttackTiming For(MoveId move) => move switch
        {
            MoveId.Normal     => new(5, 4, 12, 8),
            MoveId.Kick       => new(8, 5, 14, 10),
            MoveId.Heavy      => new(10, 6, 17, 12),
            MoveId.Roundhouse => new(14, 7, 21, 15),
            MoveId.Ultimate   => new(10, 6, 23, 14),
            MoveId.BodyRush   => new(11, 8, 17, 15),
            MoveId.Lunge      => new(10, 7, 15, 13),
            MoveId.Hammer     => new(13, 9, 19, 16),
            MoveId.Elbow      => new(7, 5, 13, 10),
            MoveId.Sweep      => new(12, 8, 20, 16),
            MoveId.ShinTap    => new(7, 5, 13, 10),
            MoveId.AirPunch   => new(6, 5, 15, 11),
            MoveId.AirKick    => new(8, 6, 18, 13),
            _ => throw new ArgumentOutOfRangeException(nameof(move))
        };

        internal LocalAttackTiming PunchLink(int index) =>
            index >= 3 ? new(Start, 6, 15, MissRecovery) : new(Start, 5, Recovery, MissRecovery);

        // Scale the windup and recovery once on entry, keeping active frames and cancel windows intact.
        internal LocalAttackTiming Accelerated() =>
            new(Faster(Start), Faster(LinkStart), Faster(Recovery), Faster(MissRecovery));
        static int Faster(int ticks) => (ticks * 100 + 57) / 115;

        internal int Sample(Strike strike, int tick, int first, int recovery)
        {
            if (tick < first) return 1 + tick * (strike.First - 1) / first;
            int offset = tick - first;
            int active = strike.Last - strike.First;
            if (offset <= active) return strike.First + offset;
            return strike.Last + (offset - active) * (strike.Frames - strike.Last) / recovery;
        }
    }

    // A second early press must not replace the first requested follow-up.
    internal struct LocalAttackQueue
    {
        MoveId first, second;
        int firstLife, secondLife;

        public void Advance()
        {
            if (second != MoveId.None) secondLife--;
            if (first != MoveId.None && --firstLife <= 0) Take();
        }

        public void Push(MoveId move, int life)
        {
            if (move == MoveId.None) return;
            if (first == MoveId.None) { first = move; firstLife = life; }
            else if (second == MoveId.None) { second = move; secondLife = life; }
        }

        public MoveId Take()
        {
            MoveId result = first;
            first = second;
            firstLife = secondLife;
            second = MoveId.None;
            return result;
        }
    }
}
