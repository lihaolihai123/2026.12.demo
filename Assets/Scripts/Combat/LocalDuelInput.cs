namespace Cd.Combat
{
    // Several renders can pass before the next simulation tick, especially during hit stop.
    // Keep distinct presses in render order while movement follows the latest sample.
    public struct LocalDuelInput
    {
        InputFrame held, first, second;
        int count;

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
                !keys.RoundhousePressed && !keys.UltimatePressed) return;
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
            first = second;
            count--;
            return input;
        }
    }
}
