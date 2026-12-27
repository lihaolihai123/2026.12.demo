using System.Runtime.InteropServices;

namespace Cd.Combat
{
    /// <summary>终结技输入。大肥鱼下前、克劳德下后，转一次再按确认。</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct FinisherCommand
    {
        public const int DirectionCount = 3;
        const int Window = 48, ConfirmGrace = 12;
        const int Down = 1, Diagonal = 2, Side = DirectionCount;
        int startTick, readyTick, previousTick;
        sbyte previousFacing;
        byte previousDirection, previousFish, progress;

        public int Progress { get => progress; private set => progress = (byte)value; }
        internal bool Started => Progress == Down && startTick == previousTick;

        // CPU and tutorial feed the very same direction samples as a keyboard.
        public static InputFrame Perform(int tick, int facing, bool fish, int hold = 4)
        {
            if (tick < 0 || hold < 1 || tick > DirectionCount * hold) return default;
            if (tick == DirectionCount * hold) return new InputFrame { FinisherPressed = true };
            int phase = tick / hold;
            int side = fish ? facing : -facing;
            return new InputFrame { Crouch = phase != 2, Left = phase != 0 && side < 0,
                Right = phase != 0 && side > 0 };
        }

        public bool Sample(in InputFrame keys, int facing, bool isFish, int tick)
        {
            if (facing != 1 && facing != -1)
            {
                this = default;
                return false;
            }
            // Device changes discard the old motion but can carry the new pad's first down edge.
            if (keys.ClearAttackBuffer || tick < previousTick) this = default;
            bool turned = previousFacing != 0 && (previousFacing != facing || (previousFish != 0) != isFish);
            if (!turned && previousFacing != 0 && tick == previousTick) return false;
            previousTick = tick;
            previousFacing = (sbyte)facing;
            previousFish = isFish ? (byte)1 : (byte)0;

            int side = keys.Horizontal * (isFish ? facing : -facing);
            int direction = keys.Crouch ? (side > 0 ? Diagonal : Down) : side > 0 ? Side : 0;
            bool changed = direction != previousDirection;
            previousDirection = (byte)direction;
            if (turned || keys.JumpPressed || keys.Guard ||
                (keys.Left && keys.Right) || side < 0)
            {
                Progress = 0;
                return false;
            }

            if (Progress > 0 && (tick - startTick >= Window || (Progress == Side && tick - readyTick > ConfirmGrace)))
                Progress = 0;
            if (changed && direction != 0) Advance(direction, tick);
            if (Progress == Side && direction == Side) readyTick = tick;
            if (!keys.FinisherPressed) return false;
            // Allow an early confirm while rolling through the correct diagonal.
            // Down must have been sampled first, so a lone diagonal cannot cast.
            bool ready = Progress == Side || (Progress == Diagonal && direction == Diagonal);
            Progress = 0;
            return ready;
        }

        void Advance(int direction, int tick)
        {
            switch (direction)
            {
                case Down:
                    // A second sweep is optional. Keep the original time and
                    // position for players still using the old double motion.
                    if (Progress != Side) startTick = tick;
                    Progress = Down;
                    break;
                case Diagonal:
                    if (Progress == Down) Progress = Diagonal;
                    break;
                case Side:
                    if (Progress == Down || Progress == Diagonal) Progress = Side;
                    break;
            }
        }
    }
}
