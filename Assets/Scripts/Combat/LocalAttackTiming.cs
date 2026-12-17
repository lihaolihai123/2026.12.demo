using System;

namespace Cd.Combat
{
    // Local timing is expressed in 60 Hz battle ticks. The authored clip and its
    // contact samples stay aligned even when preparation and recovery are shorter.
    public readonly struct LocalAttackTiming
    {
        public readonly int Start, LinkStart, Recovery, MissRecovery, Impact;

        LocalAttackTiming(int start, int link, int recovery, int miss, int impact)
        {
            Start = start;
            LinkStart = link;
            Recovery = recovery;
            MissRecovery = miss;
            Impact = impact;
        }

        public static LocalAttackTiming For(MoveId move) => move switch
        {
            MoveId.Normal     => new(5, 4, 12, 8, 1),
            MoveId.Kick       => new(8, 5, 14, 10, 2),
            MoveId.Heavy      => new(10, 6, 17, 12, 2),
            MoveId.Roundhouse => new(14, 7, 21, 15, 3),
            MoveId.Ultimate   => new(10, 6, 23, 14, 3),
            _ => throw new ArgumentOutOfRangeException(nameof(move))
        };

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
