namespace Cd.Combat
{
    // One 32-bit field per Fusion input. High 16 bits are a wrapping sequence,
    // then two bytes of attacks (older first). Never transmit a hit or damage.
    public struct DuelAttackStream
    {
        const int Clear = 32;
        int sequence, previous, latest, previousAge, age;
        bool guarding;

        internal static int Mask(InputFrame input) =>
                (input.NormalPressed ? 1 : 0) | (input.KickPressed ? 2 : 0) |
                (input.HeavyPressed ? 4 : 0) | (input.RoundhousePressed ? 8 : 0) |
                (input.UltimatePressed ? 16 : 0);

        public int Write(InputFrame input)
        {
            int mask = Mask(input);
            if (input.Guard) mask = 0;
            if (input.ClearAttackBuffer || input.JumpPressed || (input.Guard && !guarding))
                mask = Clear;
            guarding = input.Guard;

            // Repeat each edge for at most three more sends to cover brief loss.
            if (previous != 0 && ++previousAge > 3) previous = 0;
            if (latest != 0 && ++age > 3) latest = 0;
            if (mask != 0)
            {
                previous = mask == Clear ? 0 : latest;
                previousAge = age;
                latest = mask;
                sequence = (sequence + 1) & 0xffff;
                age = 0;
            }
            return (sequence << 16) | (previous << 8) | latest;
        }

        internal static void Decode(ref InputFrame input, int value)
        {
            input.NormalPressed = (value & 1) != 0;
            input.KickPressed = (value & 2) != 0;
            input.HeavyPressed = (value & 4) != 0;
            input.RoundhousePressed = (value & 8) != 0;
            input.UltimatePressed = (value & 16) != 0;
            input.ClearAttackBuffer = (value & Clear) != 0;
        }
    }

    // Blittable transport state, including the two presses waiting during hit stop.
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
                   (held.Guard ? 8 : 0) | (held.BreakthroughHeld ? 16 : 0) | (clear ? 32 : 0)
        };

        public void Restore(DuelReceiverState state)
        {
            sequence = state.Sequence;
            missing = state.Missing;
            clear = (state.Held & 32) != 0;
            held = new InputFrame { Left = (state.Held & 1) != 0, Right = (state.Held & 2) != 0,
                Crouch = (state.Held & 4) != 0, Guard = (state.Held & 8) != 0,
                BreakthroughHeld = (state.Held & 16) != 0 };
            buffered.RestoreQueue(held, state.Queue);
        }

        // Predict held directions/guard only. An unknown remote attack is never repeated.
        internal InputFrame PredictHeld(bool frozen) => Read(true, sequence << 16, held, frozen);

        public InputFrame Read(bool received, int history, InputFrame sample, bool frozen)
        {
            if (received)
            {
                missing = 0;
                held = sample.HeldOnly();
                int id = (int)((uint)history >> 16);
                int delta = (id - sequence) & 0xffff;
                if (delta > 0 && delta < 0x8000)
                {
                    if (delta >= 2) Append(sample, history >> 8);
                    Append(sample, history);
                    sequence = id;
                }
                else buffered.Sample(sample);
            }
            else if (++missing > 3)
            {
                held = default;
                buffered = default;
                clear = true;
            }
            else buffered.Sample(held);

            if (frozen) return default;
            var result = buffered.Take();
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
            buffered.Sample(sample);
        }
    }
}
