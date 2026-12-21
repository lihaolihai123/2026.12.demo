using System;

namespace Cd.Combat.PlanV1
{
    /// <summary>Pure frame math for health, guard, temperature, and model progression.</summary>
    public static class ResourceRules
    {
        public const int GuardBreakFollowUpFrames = 30;
        public const int FullRetainFrames = 1200;
        public const int CoolingDelayFrames = 58;
        public const int ComboResetFrames = 59;

        /// <summary>Round once after applying all multipliers, matching the design's order.</summary>
        public static int HitDamage(int baseDamage, int level, double heatBefore,
            int guardFollowUpMultiplierPercent = 100)
        {
            double levelMultiplier = level >= 4 ? 1.28 : 1.0;
            double heatMultiplier = heatBefore < 3 ? 1.0 : heatBefore < 7 ? 1.08 :
                heatBefore < 10 ? .85 : .63;
            double followUp = guardFollowUpMultiplierPercent / 100.0;
            return Math.Max(0, (int)Math.Round(baseDamage * levelMultiplier * heatMultiplier * followUp,
                MidpointRounding.AwayFromZero));
        }

        public static int BlockChip(int baseDamage) => Math.Max(1,
            (int)Math.Ceiling(baseDamage * .045));

        /// <summary>Incoming heat uses the tier that existed before this hit is applied.</summary>
        public static double HeatAfterEffectiveHit(double current) => Math.Min(13, Math.Max(0, current) + 1);

        public static double CoolHeat(double current, int framesSinceHit)
        {
            if (framesSinceHit < CoolingDelayFrames) return Math.Max(0, current);
            return Math.Max(0, current - 2.9 / GamePlanV1.FramesPerSecond);
        }

        /// <summary>At step 58 of inactivity the first 1/60 heat point is removed.</summary>
        public static int ComboHitsAfterInactivity(int hits, int framesSinceHit) =>
            framesSinceHit >= ComboResetFrames ? 0 : Math.Max(0, hits);

        public static int GuardFollowUpDamage(int normalDamage, int windowFrame) =>
            windowFrame >= 1 && windowFrame <= GuardBreakFollowUpFrames
                ? HitDamage(normalDamage, 1, 0, 120) : HitDamage(normalDamage, 1, 0);

        /// <summary>Progress lost by interruption; preserve fractions for deterministic replays.</summary>
        public static double RetainedChargeAfterHit(int currentLevel, double progress) =>
            Math.Max(0, Math.Min(1, progress)) * (currentLevel <= 1 ? .80 : currentLevel == 2 ? .65 : .58);

        public static int ChargeFramesForTargetLevel(int targetLevel) => targetLevel switch
        {
            2 => 120,
            3 => 150,
            4 => 180,
            _ => throw new ArgumentOutOfRangeException(nameof(targetLevel), "Only levels 2 through 4 require charging.")
        };

        /// <summary>Returns the recovery target fraction from the document's piecewise table.</summary>
        public static double DefenseTarget(int elapsedFrames, double startingDefense)
        {
            double[] secondsFromZero = { 0, 0, 1, 5, 16, 30, 50, 78, 100 };
            double[] secondsFromThirtyFive = { 35, 35, 36, 40, 51, 65, 85, 100, 100 };
            double seconds = Math.Max(0, elapsedFrames) / (double)GamePlanV1.FramesPerSecond;
            int low = Math.Min(8, (int)seconds);
            if (low >= 8) return 100;
            double blend = seconds - low;
            double fromZero = secondsFromZero[low] +
                (secondsFromZero[low + 1] - secondsFromZero[low]) * blend;
            double fromThirtyFive = secondsFromThirtyFive[low] +
                (secondsFromThirtyFive[low + 1] - secondsFromThirtyFive[low]) * blend;
            double baseline = Math.Max(0, Math.Min(100, startingDefense));
            return baseline <= 35
                ? fromZero + (fromThirtyFive - fromZero) * (baseline / 35)
                : Math.Min(100, fromThirtyFive + baseline - 35);
        }
    }
}
