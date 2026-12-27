namespace Cd.Combat
{
    // Count simulation frames only. Hit stop pauses both the buffer and the cancel clock.
    internal struct ComboChain
    {
        internal const int BufferFrames = 8;
        const int CancelFrames = 12;
        internal const int MaxHits = 4;
        MoveId previous, last, buffered;
        int bufferedAt, confirmedAt;
        public int Hits { get; private set; }
        public int DamageUnits { get; private set; }

        public int NextDamagePercent => 100 - 15 * Hits;

        // Jab and kick can branch. A heavy after JJ or KJ ends the string;
        // JK into heavy can still spend meter on the fourth hit.
        bool Terminal => Hits >= MaxHits || last == MoveId.Roundhouse || last == MoveId.Ultimate || last == MoveId.Finisher ||
            last is MoveId.Hammer or MoveId.Sweep or MoveId.AirKick ||
            (Hits == 3 && last == MoveId.Heavy && previous == MoveId.Normal);

        bool Allows(MoveId next, bool extended)
        {
            if (Terminal || next == MoveId.None) return false;
            if (last == MoveId.AirPunch) return next == MoveId.AirKick;
            if (last is MoveId.BodyRush or MoveId.Lunge or MoveId.Elbow or MoveId.ShinTap)
                return next is MoveId.Heavy or MoveId.Roundhouse;
            if (extended && Hits >= 2 && previous == MoveId.Normal && last == MoveId.Normal &&
                next is MoveId.Normal or MoveId.Kick or MoveId.Roundhouse) return true;
            if (next == MoveId.Ultimate) return true;
            if (next == MoveId.Roundhouse) return Hits < 3 || last == MoveId.Kick;
            if (Hits >= 3 || last == MoveId.Heavy) return false;
            if (next == MoveId.Heavy) return true;
            if (next == MoveId.Normal) return Hits == 1;
            return next == MoveId.Kick && last == MoveId.Normal && previous != MoveId.Kick;
        }

        public void Confirm(MoveId move, int frame, int damageUnits)
        {
            previous = last;
            last = move;
            confirmedAt = frame;
            Hits++;
            DamageUnits += damageUnits;
        }

        public void CloseWindow()
        {
            // Retain confirmed hits and scaling across takeoff or landing.
            confirmedAt = bufferedAt = 0;
            buffered = MoveId.None;
        }

        public int Window(int frame, bool localChase = false) => confirmedAt == 0 ||
            (Terminal && !(localChase && Hits < MaxHits && last == MoveId.Heavy)) ? 0 :
            System.Math.Max(0, CancelFrames - (frame - confirmedAt));

        public MoveId Request(MoveId pressed, int frame, double energy, int pulseCost, bool extended = false)
        {
            if (confirmedAt == 0)
            {
                if (pressed != MoveId.None)
                {
                    buffered = pressed;
                    bufferedAt = frame;
                }
                return MoveId.None;
            }
            int elapsed = frame - confirmedAt;
            if (elapsed > CancelFrames || Terminal) return MoveId.None;
            if (pressed == MoveId.None && confirmedAt - bufferedAt <= BufferFrames) pressed = buffered;
            buffered = MoveId.None;
            if (!Allows(pressed, extended) || (pressed == MoveId.Ultimate && energy < pulseCost)) return MoveId.None;
            confirmedAt = 0;
            return pressed;
        }
    }
}
