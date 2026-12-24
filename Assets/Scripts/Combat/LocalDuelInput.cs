namespace Cd.Combat
{
    // Several renders can pass before the next simulation tick, especially during hit stop.
    // Keep distinct presses in render order while movement follows the latest sample.
    public struct LocalDuelInput
    {
        InputFrame held, first, second;
        int count;
        bool jumpLeft, jumpRight;

        internal int PackedQueue => (held.JumpPressed ? 1 : 0) |
            (count > 0 ? DuelAttackStream.Mask(first) << 1 : 0) |
            (count > 1 ? DuelAttackStream.Mask(second) << 7 : 0);

        internal void RestoreQueue(InputFrame buttons, int packed)
        {
            this = default;
            held = buttons;
            held.JumpPressed = (packed & 1) != 0;
            DuelAttackStream.Decode(ref first, (packed >> 1) & 63);
            DuelAttackStream.Decode(ref second, (packed >> 7) & 63);
            count = packed >> 7 != 0 ? 2 : packed >> 1 != 0 ? 1 : 0;
        }

        public void Sample(InputFrame keys) => Sample(keys, false, false);

        public void SampleLocal(InputFrame keys, bool parrying) => Sample(keys, true, parrying);

        // A local jump commits to its takeoff direction. A render with no battle
        // tick must not turn a short diagonal tap into a stationary jump.
        public void SampleOffline(InputFrame keys, bool parrying)
        {
            if (keys.JumpPressed)
            {
                jumpLeft = keys.Left;
                jumpRight = keys.Right;
            }
            SampleLocal(keys, parrying);
        }

        public InputFrame TakeOffline()
        {
            var input = TakeLocal();
            if (input.JumpPressed)
            {
                input.Left = jumpLeft;
                input.Right = jumpRight;
            }
            return input;
        }

        void Sample(InputFrame keys, bool local, bool parrying)
        {
            bool jump = held.JumpPressed || keys.JumpPressed;
            held = keys.HeldOnly();
            held.JumpPressed = jump;
            if (local && keys.JumpPressed) count = 0;
            if ((!local && jump) || (held.Guard && !parrying))
            {
                count = 0;
                return;
            }
            if (!keys.NormalPressed && !keys.KickPressed && !keys.HeavyPressed &&
                !keys.RoundhousePressed && !keys.UltimatePressed && !keys.BurstPressed && !keys.FinisherPressed) return;
            if (count == 0) { first = keys; count = 1; }
            else if (count == 1) { second = keys; count = 2; }
        }

        public InputFrame TakeLocal()
        {
            // Preserve the direction at the button edge even through hit stop.
            var edge = first;
            bool directional = count > 0 && (edge.NormalPressed || edge.KickPressed);
            var input = Take();
            if (directional)
            {
                input.Left = edge.Left;
                input.Right = edge.Right;
                input.Crouch = edge.Crouch;
            }
            return input;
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
