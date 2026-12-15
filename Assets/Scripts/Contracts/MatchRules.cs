using System;

namespace Cd.Combat
{
    /// <summary>单位为米、秒。默认站位以原型 x=720 为中心，100 像素对应 1 米。</summary>
    public sealed class MatchRules
    {
        public const int FramesPerSecond = 60;
        public const double StepSeconds = 1.0 / FramesPerSecond;
        public static MatchRules Default { get; } = new MatchRules();

        public double PlayerStartX { get; }
        public double RivalStartX { get; }
        public double ArenaHalfWidth { get; }
        public double MinSeparation { get; }
        public double MoveSpeed { get; }
        public int RoundFrames { get; }
        public double InitialHp { get; }
        public double InitialDefense { get; }
        public double InitialToken { get; }

        public MatchRules(double playerStartX = -2.78, double rivalStartX = 2.78,
            double arenaHalfWidth = 4.75, double minSeparation = 3.51,
            double moveSpeed = 2.95, int roundSeconds = 100,
            double initialHp = 300, double initialDefense = 100, double initialToken = 50)
        {
            RequirePositive(arenaHalfWidth, nameof(arenaHalfWidth));
            RequirePositive(minSeparation, nameof(minSeparation));
            RequirePositive(moveSpeed, nameof(moveSpeed));
            RequirePositive(initialHp, nameof(initialHp));
            RequirePositive(initialDefense, nameof(initialDefense));
            if (!(initialToken >= 0 && initialToken <= 100))
                throw new ArgumentOutOfRangeException(nameof(initialToken));
            if (roundSeconds <= 0 || roundSeconds > int.MaxValue / FramesPerSecond)
                throw new ArgumentOutOfRangeException(nameof(roundSeconds));
            if (!(playerStartX >= -arenaHalfWidth && rivalStartX <= arenaHalfWidth &&
                  rivalStartX - playerStartX >= minSeparation))
                throw new ArgumentException("两名角色须在场内，玩家在左，且初始间距不能小于最小间距。");

            PlayerStartX = playerStartX;
            RivalStartX = rivalStartX;
            ArenaHalfWidth = arenaHalfWidth;
            MinSeparation = minSeparation;
            MoveSpeed = moveSpeed;
            RoundFrames = roundSeconds * FramesPerSecond;
            InitialHp = initialHp;
            InitialDefense = initialDefense;
            InitialToken = initialToken;
        }

        private static void RequirePositive(double value, string name)
        {
            if (!(value > 0 && value < double.PositiveInfinity))
                throw new ArgumentOutOfRangeException(name);
        }
    }
}
