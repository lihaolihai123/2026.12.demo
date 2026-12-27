namespace Cd.Combat
{
    // One 32-bit field per Fusion input. High 16 bits are a wrapping sequence,
    // then two bytes of input edges (older first). Never transmit a hit or damage.
    public struct DuelAttackStream
    {
        const int Clear = 64, Jump = 128;
        int sequence, previous, latest, previousAge, age;
        bool guarding, down;
        int sideWindow;

        // Low three bits select the action, then come left/right/down, clear and jump.
        // The finisher edge is just a confirm. Only the simulation resolves the motion.
        internal static int Mask(InputFrame input)
        {
            int action = input.FinisherPressed ? 7 : input.BurstPressed ? 6 :
                input.UltimatePressed ? 5 : input.RoundhousePressed ? 4 :
                input.HeavyPressed ? 3 : input.KickPressed ? 2 : input.NormalPressed ? 1 : 0;
            if (action == 0 && !input.JumpPressed) return 0;
            return action | Direction(input) | (input.JumpPressed ? Jump : 0);
        }

        static int Direction(in InputFrame keys) => (keys.Left ? 8 : 0) | (keys.Right ? 16 : 0) | (keys.Crouch ? 32 : 0);

        public int Write(InputFrame input)
        {
            int mask = Mask(input);
            // Repeat the down and horizontal milestones of a motion like a punch.
            // Ordinary held movement never consumes space in the edge history.
            bool crouched = input.Crouch && !input.Left && !input.Right;
            if (sideWindow > 0) sideWindow--;
            if (input.ClearAttackBuffer)
            {
                sideWindow = 0;
                down = false;
            }
            if (input.Guard || input.JumpPressed || input.FinisherPressed)
                sideWindow = 0;
            else if (crouched && !down)
            {
                sideWindow = 48;
                mask |= Direction(input);
            }
            else if (sideWindow > 0 && !input.Crouch && input.Horizontal != 0)
            {
                mask |= Direction(input);
                sideWindow = 0;
            }
            down = crouched;
            if (input.ClearAttackBuffer || input.Guard && !guarding) mask |= Clear;
            guarding = input.Guard;

            // Repeat each edge for at most three more sends to cover brief loss.
            if (previous != 0 && ++previousAge > 3) previous = 0;
            if (latest != 0 && ++age > 3) latest = 0;
            if (mask != 0)
            {
                previous = (mask & Clear) != 0 ? 0 : latest;
                previousAge = age;
                latest = mask;
                sequence = (sequence + 1) & 0xffff;
                age = 0;
            }
            return (sequence << 16) | (previous << 8) | latest;
        }

        internal static void Decode(ref InputFrame input, int value)
        {
            int action = value & 7;
            input.NormalPressed = action == 1;
            input.KickPressed = action == 2;
            input.HeavyPressed = action == 3;
            input.RoundhousePressed = action == 4;
            input.UltimatePressed = action == 5;
            input.BurstPressed = action == 6;
            input.FinisherPressed = action == 7;
            input.JumpPressed = (value & Jump) != 0;
            if ((value & ~Clear) != 0)
            {
                input.Left = (value & 8) != 0;
                input.Right = (value & 16) != 0;
                input.Crouch = (value & 32) != 0;
            }
            input.ClearAttackBuffer = (value & Clear) != 0;
        }
    }

    // Four words including up to four queued edges and eight non-neutral directions.
    public struct DuelReceiverState
    {
        public int Sequence, Missing, Held, Queue;
    }

    // One receiver per player, reset at each new round. Input ticks continue
    // during hit stop, but only a live battle tick can consume an attack.
    public struct DuelInputReceiver
    {
        LocalDuelInput buffered;
        InputFrame held;
        int sequence, missing;
        bool clear;

        public DuelReceiverState Capture() => new DuelReceiverState
        {
            Sequence = sequence, Missing = missing, Queue = buffered.PackedQueue,
            Held = (held.Left ? 1 : 0) | (held.Right ? 2 : 0) | (held.Crouch ? 4 : 0) |
                   (held.Guard ? 8 : 0) | (held.BreakthroughHeld ? 16 : 0) | (clear ? 32 : 0) |
                   (buffered.PackedDirections << 6)
        };

        public void Restore(DuelReceiverState state)
        {
            sequence = state.Sequence;
            missing = state.Missing;
            clear = (state.Held & 32) != 0;
            held = new InputFrame { Left = (state.Held & 1) != 0, Right = (state.Held & 2) != 0,
                Crouch = (state.Held & 4) != 0, Guard = (state.Held & 8) != 0,
                BreakthroughHeld = (state.Held & 16) != 0 };
            buffered.RestoreQueue(held, state.Queue, state.Held >> 6);
        }

        // Drop inputs that belong to the outgoing clash/cinematic phase without
        // accepting repeated copies of their sequence numbers in the next phase.
        public void ClearPending()
        {
            held = default;
            buffered = default;
            clear = false;
        }

        // Match the offline wake-up rule. Retain a held block but never let
        // presses recovered from a lost packet spill into the first idle tick.
        internal InputFrame OnFloor()
        {
            held = new InputFrame { Guard = held.Guard };
            buffered = default;
            buffered.SetHeld(held);
            clear = false;
            return held;
        }

        // Predict held directions/guard only. An unknown remote attack is never repeated.
        internal InputFrame PredictHeld(bool frozen) => Read(true, sequence << 16, held, frozen);

        public InputFrame Read(bool received, int history, InputFrame sample, bool frozen)
        {
            if (received)
            {
                missing = 0;
                int id = (int)((uint)history >> 16);
                int delta = (id - sequence) & 0xffff;
                // A delayed packet carrying an older attack sequence cannot
                // bring back an old direction after a turn or device change.
                if (delta < 0x8000) held = sample.HeldOnly();
                if (delta > 0 && delta < 0x8000)
                {
                    if (delta >= 2 && (history & 0xff00) != 0) Append(held, (history >> 8) & 255);
                    Append(held, history & 255);
                    // Recovered edges keep their original direction, but steady
                    // movement comes from the newest packet.
                    buffered.SetHeld(held);
                    sequence = id;
                }
                else buffered.SampleOffline(held, true);
            }
            else if (++missing > 3)
            {
                held = default;
                buffered = default;
                clear = true;
            }
            else buffered.SampleOffline(held, true);

            if (frozen) return default;
            var result = buffered.TakeOffline();
            result.ClearAttackBuffer = clear;
            clear = false;
            return result;
        }

        void Append(InputFrame sample, int mask)
        {
            DuelAttackStream.Decode(ref sample, mask);
            if (sample.ClearAttackBuffer)
            {
                buffered = default;
                clear = true;
            }
            buffered.SampleOffline(sample, true);
        }
    }
}
