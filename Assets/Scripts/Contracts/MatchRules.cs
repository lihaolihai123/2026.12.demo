using System;

namespace Cd.Combat
{
    /// <summary>单位为米、秒。默认站位以原型 x=720 为中心，100 像素对应 1 米。</summary>
    public sealed class MatchRules
    {
        public const int FramesPerSecond = 60;
        public const int FinisherChargeFrames = 27;
        public const double StepSeconds = 1.0 / FramesPerSecond;
        public static MatchRules Default { get; } = new MatchRules();
        public static MatchRules LocalDuel { get; } = LocalArena(3.25);
        public static MatchRules LocalArena(double halfWidth) => new MatchRules(-1.18, 1.18, halfWidth, .76, 2.55,
            initialHp: 500, initialToken: 0, localAttackTiming: true, localSkills: true);
        public static MatchRules OnlineDuel { get; } = LocalArena(2.5);
        public bool LocalAttackTiming { get; }
        // The local and networked duel share the same skill, movement and meter rules.
        public bool LocalSkills { get; }
        public bool Techniques => LocalSkills;
        public int PulseCost => LocalSkills ? 20 : 50;
        public const int BurstCost = 50, MaxEnergy = 100;
        public const int BurstDuration = 8 * FramesPerSecond, BurstCooldown = 15 * FramesPerSecond;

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
            double arenaHalfWidth = 4.75, double minSeparation = .76,
            double moveSpeed = 2.95, int roundSeconds = 100,
            double initialHp = 300, double initialDefense = 100, double initialToken = 50,
            bool localAttackTiming = false, bool localSkills = false)
        {
            RequirePositive(arenaHalfWidth, nameof(arenaHalfWidth));
            RequirePositive(minSeparation, nameof(minSeparation));
            RequirePositive(moveSpeed, nameof(moveSpeed));
            RequirePositive(initialHp, nameof(initialHp));
            if (initialHp < .01 || initialHp * 100 >= long.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(initialHp));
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
            LocalSkills = localSkills;
            LocalAttackTiming = localAttackTiming || localSkills;
        }

        private static void RequirePositive(double value, string name)
        {
            if (!(value > 0 && value < double.PositiveInfinity))
                throw new ArgumentOutOfRangeException(name);
        }
    }
}
