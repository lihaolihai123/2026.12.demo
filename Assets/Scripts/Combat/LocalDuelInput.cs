namespace Cd.Combat
{
    // Several renders can pass before the next simulation tick, especially during hit stop.
    // Keep distinct presses in render order while movement follows the latest sample.
    public struct LocalDuelInput
    {
        InputFrame held, first, second;
        int count;

        internal int PackedQueue => (held.JumpPressed ? 1 : 0) |
            (count > 0 ? DuelAttackStream.Mask(first) << 1 : 0) |
            (count > 1 ? DuelAttackStream.Mask(second) << 6 : 0);

        internal void RestoreQueue(InputFrame buttons, int packed)
        {
            this = default;
            held = buttons;
            held.JumpPressed = (packed & 1) != 0;
            DuelAttackStream.Decode(ref first, (packed >> 1) & 31);
            DuelAttackStream.Decode(ref second, (packed >> 6) & 31);
            count = packed >> 6 != 0 ? 2 : packed >> 1 != 0 ? 1 : 0;
        }

        public void Sample(InputFrame keys)
        {
            bool jump = held.JumpPressed || keys.JumpPressed;
            held = keys.HeldOnly();
            held.JumpPressed = jump;
            if (jump || held.Guard)
            {
                count = 0;
                return;
            }
            if (!keys.NormalPressed && !keys.KickPressed && !keys.HeavyPressed &&
                !keys.RoundhousePressed && !keys.UltimatePressed && !keys.BurstPressed && !keys.FinisherPressed) return;
            if (count == 0) { first = keys; count = 1; }
            else if (count == 1) { second = keys; count = 2; }
        }

        public InputFrame Take()
        {
            var input = held;
            held.JumpPressed = false;
            if (count == 0) return input;
            input.NormalPressed = first.NormalPressed;
            input.KickPressed = first.KickPressed;
            input.HeavyPressed = first.HeavyPressed;
            input.RoundhousePressed = first.RoundhousePressed;
            input.UltimatePressed = first.UltimatePressed;
            input.BurstPressed = first.BurstPressed;
            input.FinisherPressed = first.FinisherPressed;
            first = second;
            count--;
            return input;
        }
    }
}
