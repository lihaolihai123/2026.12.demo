using System.Linq;
using NUnit.Framework;
using Plan = Cd.Combat.PlanV1;

namespace Cd.Combat.Tests
{
    /// <summary>Focused regression checks for the document's data and pure frame math.</summary>
    public sealed class PlanV1RulesTests
    {
        [Test]
        public void CatalogContainsEveryNormalAndProneMove()
        {
            Assert.AreEqual(18, Plan.GamePlanV1.Moves.Count);
            Assert.AreEqual(6000, Plan.GamePlanV1.RoundFrames);
            Assert.AreEqual(1000, Plan.GamePlanV1.StartingHealth);
            Assert.AreEqual(2, Plan.GamePlanV1.WinsToTakeMatch);
            Assert.IsTrue(Plan.GamePlanV1.Moves.All(move => move.TotalFrames > 0));
        }

        [Test]
        public void LevelFourSpeedsStartupAndRecoveryWithoutChangingActiveFrames()
        {
            var jab = Plan.GamePlanV1.GetMove(Plan.MoveId.P01);
            var levelFour = jab.AtLevel(4);
            Assert.AreEqual(4, levelFour.Startup);
            Assert.AreEqual(4, levelFour.Active);
            Assert.AreEqual(7, levelFour.Recovery);
        }

        [Test]
        public void DownSmashArmorCoversActiveAndRecoveryOnly()
        {
            var downSmash = Plan.GamePlanV1.GetMove(Plan.MoveId.P03);
            Assert.IsFalse(downSmash.HasArmorAt(18));
            Assert.IsTrue(downSmash.HasArmorAt(19));
            Assert.IsTrue(downSmash.HasArmorAt(41));
            Assert.IsFalse(downSmash.HasArmorAt(42));
        }

        [Test]
        public void DamageUsesPreHitHeatAndGuardFollowUpWindow()
        {
            Assert.AreEqual(31, Plan.ResourceRules.HitDamage(31, 1, 0));
            Assert.AreEqual(33, Plan.ResourceRules.HitDamage(31, 1, 3));
            Assert.AreEqual(26, Plan.ResourceRules.HitDamage(31, 1, 7));
            Assert.AreEqual(20, Plan.ResourceRules.HitDamage(31, 1, 10));
            Assert.AreEqual(37, Plan.ResourceRules.GuardFollowUpDamage(31, 30));
            Assert.AreEqual(31, Plan.ResourceRules.GuardFollowUpDamage(31, 31));
            Assert.AreEqual(2, Plan.ResourceRules.BlockChip(31));
        }

        [Test]
        public void ChargeRetentionAndDurationsMatchCurrentLevel()
        {
            Assert.AreEqual(.4, Plan.ResourceRules.RetainedChargeAfterHit(1, .5), 1e-9);
            Assert.AreEqual(.325, Plan.ResourceRules.RetainedChargeAfterHit(2, .5), 1e-9);
            Assert.AreEqual(.29, Plan.ResourceRules.RetainedChargeAfterHit(3, .5), 1e-9);
            Assert.AreEqual(120, Plan.ResourceRules.ChargeFramesForTargetLevel(2));
            Assert.AreEqual(150, Plan.ResourceRules.ChargeFramesForTargetLevel(3));
            Assert.AreEqual(180, Plan.ResourceRules.ChargeFramesForTargetLevel(4));
        }

        [Test]
        public void HeatAndComboExpireOnTheirSpecifiedFrameBoundaries()
        {
            Assert.AreEqual(1, Plan.ResourceRules.ComboHitsAfterInactivity(1, 58));
            Assert.AreEqual(0, Plan.ResourceRules.ComboHitsAfterInactivity(1, 59));
            Assert.AreEqual(1, Plan.ResourceRules.CoolHeat(1, 57));
            Assert.AreEqual(1 - 2.9 / 60, Plan.ResourceRules.CoolHeat(1, 58), 1e-9);
        }

        [Test]
        public void DefenseRecoveryMatchesReferencePoints()
        {
            var expected = new[] { 0d, 0d, 1d, 5d, 16d, 30d, 50d, 78d, 100d };
            for (int second = 0; second < expected.Length; second++)
                Assert.AreEqual(expected[second],
                    Plan.ResourceRules.DefenseTarget(second * 60, 0), 1e-9, "From zero, second " + second);
            Assert.AreEqual(35, Plan.ResourceRules.DefenseTarget(0, 35), 1e-9);
            Assert.AreEqual(35, Plan.ResourceRules.DefenseTarget(60, 35), 1e-9);
            Assert.AreEqual(36, Plan.ResourceRules.DefenseTarget(2 * 60, 35), 1e-9);
            Assert.AreEqual(100, Plan.ResourceRules.DefenseTarget(7 * 60, 35), 1e-9);
        }

        [Test]
        public void ResourceStateChargesAndBurnsAtSixtiethsWithoutAccumulatedDrift()
        {
            var state = new Plan.FighterResources();
            for (int frame = 0; frame < 120; frame++)
                state.Advance(false, true, true, true, false);
            Assert.AreEqual(2, state.Level);
            Assert.AreEqual(50, state.Token, 1e-9, "Breakthrough reading does not alter Token stock.");

            for (int frame = 0; frame < 60; frame++)
                state.Advance(true, false, true, true, false);
            Assert.AreEqual(72, state.Token, 1e-9, "Q adds 26/sec while level two burns 4/sec.");

            for (int frame = 0; frame < 60; frame++)
                state.Advance(false, false, false, true, false);
            Assert.AreEqual(68, state.Token, 1e-9, "Level two burns 4 Token per second.");
        }

        [Test]
        public void PulseAbilitySpendsFiftyTokenAndCannotOverdraw()
        {
            var state = new Plan.FighterResources(token: 50);
            Assert.IsTrue(state.TrySpendToken(Plan.GamePlanV1.PulseTokenCost));
            Assert.AreEqual(0, state.Token);
            Assert.IsFalse(state.TrySpendToken(Plan.GamePlanV1.PulseTokenCost));
            Assert.AreEqual(0, state.Token);
        }

        [Test]
        public void ContactEnergyIsAwardedToNonPulseAttackerOnHitOrBlock()
        {
            var resources = new Plan.FighterResources(token: 95);
            resources.GainToken(Plan.GamePlanV1.TokenRewardOnNonPulseContact);
            Assert.AreEqual(100, resources.Token, "Contact reward must respect the Token cap.");

            var hit = new Plan.DuelV1Simulator(500, 700);
            for (int frame = 0; frame < 5; frame++)
                hit.Step(frame == 0 ? new Plan.DuelInput(move: Plan.MoveId.P01) : default, default);
            Assert.AreEqual(63, hit.State.Player.Token, "A landed non-pulse attack grants 13 Token to its owner.");
            Assert.AreEqual(50, hit.State.Rival.Token, "Taking a hit does not grant Token under the legacy rule.");

            var blocked = new Plan.DuelV1Simulator(500, 700);
            for (int frame = 0; frame < 5; frame++)
                blocked.Step(frame == 0 ? new Plan.DuelInput(move: Plan.MoveId.P01) : default,
                    new Plan.DuelInput(guard: true));
            Assert.AreEqual(63, blocked.State.Player.Token, "A guarded non-pulse attack still grants its owner 13 Token.");
            Assert.AreEqual(50, blocked.State.Rival.Token, "The guarding player does not receive the attacker's reward.");
        }

        [Test]
        public void HoldingBreakthroughPublishesActionAndChargeProgress()
        {
            var match = new Plan.DuelV1Simulator();
            for (int frame = 0; frame < 10; frame++)
                match.Step(new Plan.DuelInput(breakthroughHeld: true), default);
            Assert.AreEqual(Plan.FighterAction.Breakthrough, match.State.Player.Action);
            Assert.AreEqual(10.0 / 120.0, match.State.Player.ChargeProgress, 1e-9);
            Assert.AreEqual(50, match.State.Player.Token);
        }

        [Test]
        public void ReleasedBreakthroughKeepsProgressForTwentySecondsThenDecaysLinearly()
        {
            var state = new Plan.FighterResources();
            for (int frame = 0; frame < 60; frame++)
                state.Advance(false, true, true, true, false);
            state.Advance(false, false, false, true, false);
            Assert.AreEqual(.5, state.ChargeProgress, 1e-9);

            for (int frame = 0; frame < 1200; frame++)
                state.Advance(false, false, false, true, false);
            Assert.AreEqual(.5, state.ChargeProgress, 1e-9, "No decay through the 1200th retained frame.");
            for (int frame = 0; frame < 60; frame++)
                state.Advance(false, false, false, true, false);
            Assert.AreEqual(.25, state.ChargeProgress, 1e-9, "Decay removes 25 percentage points per second.");
        }

        [Test]
        public void BreakWindowIsOneUseAndStartsOnTheFollowingFrame()
        {
            var state = new Plan.FighterResources(defense: 5);
            state.RegisterGuardedHit(5);
            Assert.AreEqual(0, state.GuardFollowUpFrame);
            state.TickGuard();
            Assert.AreEqual(1, state.GuardFollowUpFrame);
            for (int frame = 1; frame < 30; frame++) state.TickGuard();
            Assert.AreEqual(30, state.GuardFollowUpFrame);
            Assert.IsTrue(state.TryConsumeGuardFollowUp());
            Assert.IsFalse(state.TryConsumeGuardFollowUp());
            for (int frame = 0; frame < 60; frame++) state.TickGuard();
            Assert.AreEqual(0, state.GuardFollowUpFrame);
        }

        [Test]
        public void InterruptedBreakthroughRetainsTheLevelSpecificFraction()
        {
            var first = new Plan.FighterResources();
            for (int frame = 0; frame < 60; frame++) first.Advance(false, true, true, true, false);
            first.Advance(false, false, true, true, true);
            Assert.AreEqual(.4, first.ChargeProgress, 1e-9);

            var second = new Plan.FighterResources(level: 2);
            for (int frame = 0; frame < 75; frame++) second.Advance(false, true, true, true, false);
            second.Advance(false, false, true, true, true);
            Assert.AreEqual(.325, second.ChargeProgress, 1e-9);
        }

        [Test]
        public void SimulatorStartsAtDocumentHealthAndRoundDuration()
        {
            var match = new Plan.DuelV1Simulator();
            Assert.AreEqual(1000, match.State.Player.Health);
            Assert.AreEqual(1000, match.State.Rival.Health);
            Assert.AreEqual(6000, match.State.RemainingFrames);
            Assert.AreEqual(Plan.DuelPhase.Playing, match.State.Phase);
        }

        [Test]
        public void SameMoveActiveBoxesCancelEvenWhenNeitherTouchesTheBody()
        {
            var match = new Plan.DuelV1Simulator(500, 800);
            for (int frame = 0; frame < 5; frame++)
                match.Step(frame == 0 ? new Plan.DuelInput(move: Plan.MoveId.P01) : default,
                    frame == 0 ? new Plan.DuelInput(move: Plan.MoveId.P01) : default);
            Assert.AreEqual(1000, match.State.Player.Health);
            Assert.AreEqual(1000, match.State.Rival.Health);
            Assert.AreEqual(Plan.DuelEventKind.Clash, match.Events[0].Kind);
            Assert.AreEqual(7, match.State.HitStopFrames);
        }

        [Test]
        public void JabHitsOnFifthStepAndFreezesTheGlobalClockForThreeFrames()
        {
            var match = new Plan.DuelV1Simulator(500, 700);
            for (int frame = 0; frame < 5; frame++)
                match.Step(frame == 0 ? new Plan.DuelInput(move: Plan.MoveId.P01) : default, default);
            Assert.AreEqual(969, match.State.Rival.Health);
            Assert.AreEqual(Plan.FighterAction.Hit, match.State.Rival.Action,
                "An unblocked light hit must publish the hit-stun animation state.");
            Assert.AreEqual(3, match.State.HitStopFrames);
            int remaining = match.State.RemainingFrames;
            for (int frame = 0; frame < 3; frame++) match.Step(default, default);
            Assert.AreEqual(remaining, match.State.RemainingFrames);
        }

        [Test]
        public void WalkingSnapshotPublishesTravelDirectionSeparatelyFromFacing()
        {
            var match = new Plan.DuelV1Simulator(500, 1000);
            match.Step(new Plan.DuelInput(horizontal: -1), default);
            Assert.AreEqual(Plan.FighterAction.Walk, match.State.Player.Action);
            Assert.AreEqual(1, match.State.Player.Facing);
            Assert.AreEqual(-1, match.State.Player.Direction,
                "Walking backward must select the Retreat clip while still facing the opponent.");
            int firstFrame = match.State.Player.ActionFrame;
            match.Step(new Plan.DuelInput(horizontal: -1), default);
            Assert.Greater(match.State.Player.ActionFrame, firstFrame,
                "A held movement state must advance the sampled animation frame.");
        }

        [Test]
        public void GroundPulseHitsFromItsAuthoredProjectileLane()
        {
            var match = new Plan.DuelV1Simulator(400, 1100);
            for (int frame = 0; frame < 17; frame++)
                match.Step(frame == 0 ? new Plan.DuelInput(move: Plan.MoveId.R01) : default, default);
            Assert.Less(match.State.Rival.Health, Plan.GamePlanV1.StartingHealth,
                "R01 must apply damage at range when its active frame reaches the opponent.");
            Assert.AreEqual(0, match.State.Player.Token, "The pulse must consume its 50 Token cost on activation.");
            Assert.AreEqual(50, match.State.Rival.Token, "Being hit does not grant the defender Token under the legacy rule.");
            Assert.AreEqual(Plan.DuelEventKind.Hit, match.Events[0].Kind);
        }

        [Test]
        public void FacingGuardReducesDefenseAndAppliesOnlyChipDamage()
        {
            var match = new Plan.DuelV1Simulator(500, 700);
            for (int frame = 0; frame < 5; frame++)
                match.Step(frame == 0 ? new Plan.DuelInput(move: Plan.MoveId.P01) : default,
                    new Plan.DuelInput(guard: true));
            Assert.AreEqual(998, match.State.Rival.Health);
            Assert.AreEqual(95, match.State.Rival.Defense);
            Assert.AreEqual(Plan.DuelEventKind.Blocked, match.Events[0].Kind);
        }

        [Test]
        public void TimeoutTieCreatesVoidRoundAndRestartsAtOneHundredSeconds()
        {
            var match = new Plan.DuelV1Simulator();
            for (int frame = 0; frame < 6000; frame++) match.Step(default, default);
            Assert.AreEqual(Plan.DuelPhase.RoundEnded, match.State.Phase);
            Assert.AreEqual(0, match.State.PlayerWins);
            Assert.AreEqual(0, match.State.RivalWins);
            var next = match.StartNextRound();
            Assert.AreEqual(6000, next.RemainingFrames);
            Assert.AreEqual(1000, next.Player.Health);
        }
    }
}
