using System;

namespace Cd.Combat.PlanV1
{
    /// <summary>
    /// Deterministic per-fighter resource state from the design document.
    /// Call Advance once per active logic frame; visual effects must only read this state.
    /// </summary>
    public sealed class FighterResources
    {
        const int TokenUnitsPerPoint = 60; // integer 1/60-point units avoid floating drift
        const int MaxTokenUnits = GamePlanV1.MaxToken * TokenUnitsPerPoint;
        static readonly int[] BreakthroughFrames = { 0, 0, 120, 150, 180 };
        static readonly int[] BurnUnitsPerFrame = { 0, 0, 4, 8, 16 };

        int tokenUnits;
        double chargeFrame;
        int retainedFrames;
        bool decayStarted;
        double chargeAtDecayStart;
        bool reading;
        int defenseUnits;
        double defenseAtLastGuard;
        int lastGuardFrame = int.MinValue;
        bool guardWindowActive;
        int guardWindowElapsed;
        int heatHundredths;
        int lastHitFrame = int.MinValue;

        public int Level { get; private set; } = 1;
        public int TokenUnits => tokenUnits;
        public double Token => tokenUnits / (double)TokenUnitsPerPoint;
        public double ChargeProgress => Level >= 4 ? 0 :
            chargeFrame / (double)BreakthroughFrames[Level + 1];
        public int RetainedFrames => Math.Max(0, retainedFrames);
        public double Heat => heatHundredths / 100.0;
        public double Defense => defenseUnits / (double)TokenUnitsPerPoint;
        public int GuardFollowUpFrame { get; private set; }

        /// <summary>Spend an ability cost atomically; insufficient Token leaves the balance unchanged.</summary>
        public bool TrySpendToken(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            int cost = amount * TokenUnitsPerPoint;
            if (tokenUnits < cost) return false;
            tokenUnits -= cost;
            return true;
        }

        /// <summary>Add contact energy without exceeding the authored Token cap.</summary>
        public void GainToken(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            tokenUnits = ClampToken(tokenUnits + amount * TokenUnitsPerPoint);
        }

        public FighterResources(int token = GamePlanV1.StartingToken,
            int defense = GamePlanV1.StartingDefense, int level = 1)
        {
            if (token < 0 || token > GamePlanV1.MaxToken) throw new ArgumentOutOfRangeException(nameof(token));
            if (defense < 0 || defense > 100) throw new ArgumentOutOfRangeException(nameof(defense));
            if (level < 1 || level > 4) throw new ArgumentOutOfRangeException(nameof(level));
            tokenUnits = token * TokenUnitsPerPoint;
            defenseUnits = defense * TokenUnitsPerPoint;
            Level = level;
        }

        /// <summary>
        /// Advance charge, token burn, and retained progress. Charge and breakthrough are
        /// mutually exclusive; callers resolve simultaneous Q+E as chargeHeld=true.
        /// </summary>
        public void Advance(bool chargeHeld, bool breakthroughHeld, bool stationary,
            bool canAct, bool wasHit)
        {
            if (wasHit)
            {
                InterruptCharge(true);
                Burn(Level == 1 ? 0 : BurnUnitsPerFrame[Level]);
                return;
            }

            bool retentionStartedThisFrame = false;
            if (reading && (!breakthroughHeld || !canAct || !stationary) && !chargeHeld)
            {
                InterruptCharge(false);
                retentionStartedThisFrame = true;
            }

            if (chargeHeld && canAct && stationary)
            {
                if (reading)
                {
                    InterruptCharge(false);
                    retentionStartedThisFrame = true;
                }
                if (chargeFrame > 0 && retainedFrames <= 0)
                {
                    retainedFrames = 1;
                    retentionStartedThisFrame = true;
                }
                else if (retainedFrames > 0 && !retentionStartedThisFrame) retainedFrames++;
                int burn = Level == 1 ? 0 : BurnUnitsPerFrame[Level];
                tokenUnits = ClampToken(tokenUnits + 26 - burn);
                DecayRetainedProgress();
                return;
            }

            if (breakthroughHeld && canAct && stationary)
            {
                // Holding E freezes Token burn. At level four E has no progress, so it burns.
                if (Level >= 4)
                {
                    reading = false;
                    Burn(BurnUnitsPerFrame[4]);
                    return;
                }
                // Resuming an interrupted/released reading keeps its exact fractional progress.
                reading = true;
                retainedFrames = 0;
                decayStarted = false;
                chargeFrame++;
                if (chargeFrame >= BreakthroughFrames[Level + 1])
                {
                    Level++;
                    chargeFrame = 0;
                    retainedFrames = 0;
                    reading = false;
                }
                return;
            }

            Burn(Level == 1 ? 0 : BurnUnitsPerFrame[Level]);
            if (retainedFrames < 0 && !retentionStartedThisFrame) retainedFrames = 1;
            else if (retainedFrames > 0 && !retentionStartedThisFrame) retainedFrames++;
            DecayRetainedProgress();
        }

        /// <summary>Interrupt reading due to a hit; a movement/action interruption keeps full progress.</summary>
        public void InterruptCharge(bool wasHit)
        {
            if (!reading || chargeFrame <= 0) return;
            double progress = ChargeProgress;
            if (wasHit) progress = ResourceRules.RetainedChargeAfterHit(Level, progress);
            chargeFrame = progress * BreakthroughFrames[Level + 1];
            reading = false;
            retainedFrames = -1; // first retained frame begins on the following valid logic step
            decayStarted = false;
        }

        /// <summary>Record a successful body hit, then cool from the next frame.</summary>
        public void RegisterEffectiveHit()
        {
            heatHundredths = Math.Min(1300, heatHundredths + 100);
            lastHitFrame = 0;
        }

        public void TickHeat()
        {
            if (heatHundredths <= 0) return;
            if (lastHitFrame < int.MaxValue) lastHitFrame++;
            if (lastHitFrame < ResourceRules.CoolingDelayFrames) return;
            // 2.9 heat per second = 290 hundredths over 60 frames, carried exactly.
            heatRemainder += 290;
            int removed = heatRemainder / GamePlanV1.FramesPerSecond;
            heatRemainder %= GamePlanV1.FramesPerSecond;
            heatHundredths = Math.Max(0, heatHundredths - removed);
        }
        int heatRemainder;

        /// <summary>Store the pre-hit heat tier for callers before RegisterEffectiveHit.</summary>
        public double HeatBeforeHit => Heat;

        public void RegisterGuardedHit(int guardDamage)
        {
            if (guardDamage < 0) throw new ArgumentOutOfRangeException(nameof(guardDamage));
            lastGuardFrame = 0;
            defenseUnits = Math.Max(0, defenseUnits - guardDamage * TokenUnitsPerPoint);
            defenseAtLastGuard = defenseUnits / (double)TokenUnitsPerPoint;
            if (defenseUnits == 0)
            {
                guardWindowActive = true;
                guardWindowElapsed = 0;
                GuardFollowUpFrame = 0;
            }
        }

        /// <summary>Advances guard timing and grants the one-use 30-frame punish window.</summary>
        public void TickGuard()
        {
            if (lastGuardFrame >= 0 && lastGuardFrame < int.MaxValue) lastGuardFrame++;
            if (guardWindowActive)
            {
                guardWindowElapsed++;
                GuardFollowUpFrame = guardWindowElapsed <= ResourceRules.GuardBreakFollowUpFrames
                    ? guardWindowElapsed : 0;
                if (guardWindowElapsed > ResourceRules.GuardBreakFollowUpFrames) guardWindowActive = false;
            }
            if (defenseUnits == 0 && lastGuardFrame <= 60) return;
            if (defenseUnits < 100 * TokenUnitsPerPoint && lastGuardFrame > 60)
            {
                // The 0 defense boundary has a one-unit recovery on frame 61.
                if (defenseAtLastGuard == 0 && lastGuardFrame == 61)
                    defenseUnits = 1;
                else
                {
                    double target = ResourceRules.DefenseTarget(lastGuardFrame, defenseAtLastGuard);
                    int targetUnits = (int)Math.Ceiling(target * TokenUnitsPerPoint);
                    defenseUnits = Math.Max(defenseUnits, targetUnits);
                }
            }
        }

        public bool TryConsumeGuardFollowUp()
        {
            if (GuardFollowUpFrame <= 0 || !guardWindowActive) return false;
            guardWindowActive = false;
            GuardFollowUpFrame = 0;
            return true;
        }

        void DecayRetainedProgress()
        {
            if (chargeFrame <= 0 || retainedFrames <= ResourceRules.FullRetainFrames) return;
            if (!decayStarted)
            {
                decayStarted = true;
                chargeAtDecayStart = chargeFrame;
            }
            int frames = retainedFrames - ResourceRules.FullRetainFrames;
            int total = BreakthroughFrames[Level + 1];
            // After 20 seconds, progress drains by 25 percentage points each second.
            chargeFrame = Math.Max(0, chargeAtDecayStart -
                frames * total * .25 / GamePlanV1.FramesPerSecond);
            if (chargeFrame == 0) { retainedFrames = 0; decayStarted = false; }
        }

        void Burn(int units)
        {
            if (units <= 0) return;
            tokenUnits = Math.Max(0, tokenUnits - units);
            if (tokenUnits != 0) return;
            Level = 1;
            chargeFrame = 0;
            retainedFrames = 0;
        }

        static int ClampToken(int units) => Math.Max(0, Math.Min(MaxTokenUnits, units));
    }
}
