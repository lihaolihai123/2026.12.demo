namespace Cd.Combat
{
    // Several renders can pass before the next simulation tick, especially during hit stop.
    // Keep distinct presses in render order while movement follows the latest sample.
    public struct LocalDuelInput
    {
        InputFrame held, first, second;
        int count;
        // Local play and Fusion both queue up to four presses during hit stop.
        InputFrame third, fourth;
        bool guardTap;
        uint directions;
        int directionCount;

        internal int PackedQueue => (count > 0 ? DuelAttackStream.Mask(first) : 0) |
            (count > 1 ? DuelAttackStream.Mask(second) << 8 : 0) |
            (count > 2 ? DuelAttackStream.Mask(third) << 16 : 0) |
            (count > 3 ? DuelAttackStream.Mask(fourth) << 24 : 0);

        // Eight three-bit directions and a guard tap fit beside the receiver's
        // held controls. The all-zero direction is never queued.
        internal int PackedDirections => (int)directions | (guardTap ? 1 << 24 : 0);

        internal void SetHeld(InputFrame buttons) => held = buttons;

        internal void RestoreQueue(InputFrame buttons, int packed, int path)
        {
            this = default;
            held = buttons;
            guardTap = (path & (1 << 24)) != 0;
            directions = (uint)path & 0xffffff;
            for (uint remaining = directions; remaining != 0; remaining >>= 3) directionCount++;
            count = (packed >> 24) != 0 ? 4 : (packed >> 16) != 0 ? 3 : (packed >> 8) != 0 ? 2 : packed != 0 ? 1 : 0;
            if (count >= 1) DuelAttackStream.Decode(ref first, packed & 255);
            if (count >= 2) DuelAttackStream.Decode(ref second, (packed >> 8) & 255);
            if (count >= 3) DuelAttackStream.Decode(ref third, (packed >> 16) & 255);
            if (count == 4) DuelAttackStream.Decode(ref fourth, (packed >> 24) & 255);
        }

        public void Sample(InputFrame keys) => Sample(keys, false, false);

        public void SampleLocal(InputFrame keys, bool parrying) => Sample(keys, true, parrying);

        // A local jump commits to its takeoff direction. A render with no battle
        // tick must not turn a short diagonal tap into a stationary jump.
        public void SampleOffline(InputFrame keys, bool parrying, bool onFloor = false)
        {
            if (onFloor)
            {
                // Do not spill rapid presses into the first actionable frame.
                this = default;
                held.Guard = keys.Guard;
                return;
            }
            guardTap |= keys.Guard && !held.Guard;
            SampleDirections(keys);
            Sample(keys, true, parrying, true);
        }

        // Eight non-neutral direction changes fit in one word. The button queue
        // still takes priority for jumps, guards and regular attacks.
        void SampleDirections(in InputFrame keys)
        {
            if (keys.Guard || keys.JumpPressed || keys.BurstPressed ||
                (!keys.FinisherPressed && DuelAttackStream.Mask(keys) != 0))
            {
                directions = 0;
                directionCount = 0;
                return;
            }
            // Freeze the path at the confirmation edge. A later release must not
            // erase its direction or add another input before the button.
            if (count != 0) return;
            uint next = Direction(keys);
            if (next == 0 || next == Direction(held)) return;
            if (directionCount == 8 || (directionCount == 1 && directions <= 2 && next <= 2))
            {
                // Drop an overfull path. Plain left/right movement uses the newest sample.
                directions = 0;
                directionCount = 0;
            }
            directions |= next << (3 * directionCount++);
        }

        static uint Direction(in InputFrame keys) =>
            (keys.Left ? 1u : 0) | (keys.Right ? 2u : 0) | (keys.Crouch ? 4u : 0);

        static void ApplyDirection(ref InputFrame keys, uint direction)
        {
            keys.Left = (direction & 1) != 0;
            keys.Right = (direction & 2) != 0;
            keys.Crouch = (direction & 4) != 0;
        }

        public InputFrame TakeOffline()
        {
            if (guardTap && !held.Guard)
            {
                // A short tap followed by an attack during hit stop occupies one
                // tick. Keep the later command for the following tick.
                guardTap = false;
                var tap = held;
                tap.Guard = true;
                return tap;
            }
            guardTap = false;
            uint direction = directions & 7;
            if (directionCount > 0)
            {
                directions >>= 3;
                if (--directionCount > 0)
                {
                    var step = held;
                    ApplyDirection(ref step, direction);
                    return step;
                }
            }
            int queued = count;
            var edge = first;
            var input = TakeLocal();
            if (queued >= 3) second = third;
            if (queued == 4) third = fourth;
            if (direction != 0) ApplyDirection(ref input, direction);
            else if (queued > 0 && edge.FinisherPressed) ApplyDirection(ref input, Direction(edge));
            if (queued > 0 && edge.JumpPressed)
            {
                input.JumpPressed = true;
                input.Left = edge.Left;
                input.Right = edge.Right;
            }
            return input;
        }

        void Sample(InputFrame keys, bool local, bool parrying, bool offline = false)
        {
            bool jump = held.JumpPressed || keys.JumpPressed;
            held = keys.HeldOnly();
            // Offline W is ordered like an attack. Pressing U then W between two
            // simulation ticks must not wipe the U or turn it into a neutral jump.
            held.JumpPressed = !offline && jump;
            if (!offline && local && keys.JumpPressed) count = 0;
            if ((!local && jump) || (held.Guard && !parrying))
            {
                count = 0;
                return;
            }
            if (!(offline && keys.JumpPressed) && !keys.NormalPressed && !keys.KickPressed && !keys.HeavyPressed &&
                !keys.RoundhousePressed && !keys.UltimatePressed && !keys.BurstPressed && !keys.FinisherPressed) return;
            if (count == 0) { first = keys; count = 1; }
            else if (count == 1) { second = keys; count = 2; }
            else if (offline && count == 2) { third = keys; count = 3; }
            else if (offline && count == 3) { fourth = keys; count = 4; }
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
