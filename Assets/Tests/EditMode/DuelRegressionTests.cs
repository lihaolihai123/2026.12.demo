using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class DuelRegressionTests
    {
        static readonly InputFrame Jab = new() { NormalPressed = true };
        static readonly InputFrame Kick = new() { KickPressed = true };
        static readonly InputFrame Heavy = new() { HeavyPressed = true };
        static readonly InputFrame Roundhouse = new() { RoundhousePressed = true };
        static readonly InputFrame Guard = new() { Guard = true };
        static readonly InputFrame Left = new() { Left = true };
        static readonly InputFrame Right = new() { Right = true };
        static readonly InputFrame Charge = new() { BreakthroughHeld = true };
        static readonly MatchRules Arena = new(-1.18, 1.18, 3.25, .76, 2.55);
        MatchController match;
        List<CombatEvent> events;
        MatchSnapshot State => match.Snapshot;

        [SetUp]
        public void SetUp()
        {
            match = new MatchController();
            events = new List<CombatEvent>();
            match.EventRaised += events.Add;
            match.StartMatch(Arena);
            Step(40, Right);
        }

        void Step(int count, InputFrame a = default, InputFrame b = default)
        {
            for (int i = 0; i < count; i++)
                match.Tick(i == 0 ? a : a.HeldOnly(), i == 0 ? b : b.HeldOnly());
        }

        [Test]
        public void NetworkHitStopKeepsClockAndDoesNotRepeatContact()
        {
            Step(11, Jab);
            var contact = State;
            Assert.AreEqual(FighterStateType.HitStun, contact.Rival.State);
            int ticks = Strike.Get(MoveId.Normal).HitStopTicks(false);
            Assert.Greater(ticks, 0);
            for (int i = 0; i < ticks; i++) match.TickHitStop();
            Assert.AreEqual(contact.RemainingFrames - ticks, State.RemainingFrames);
            Assert.AreEqual(contact.Frame + ticks, State.Frame);
            Assert.AreEqual(contact.Player.ActionFrame, State.Player.ActionFrame);
            Assert.AreEqual(contact.Rival.ActionFrame, State.Rival.ActionFrame);
            Assert.AreEqual(contact.Rival.X, State.Rival.X);
            Step(8);
            Assert.AreEqual(contact.Rival.Hp, State.Rival.Hp);
            Assert.AreEqual(contact.Player.Token, State.Player.Token);
            Assert.AreEqual(1, events.FindAll(e => e.Kind == CombatEventKind.Hit).Count);
        }

        [Test]
        public void TimeoutDuringHitStopResolvesExactlyOnce()
        {
            match.StartMatch(new MatchRules(-.38, .38, roundSeconds: 1));
            Step(48);
            Step(11, Jab);
            Assert.AreEqual(1, State.RemainingFrames);
            match.TickHitStop();
            match.TickHitStop();
            Assert.AreEqual(MatchPhase.RoundEnded, State.Phase);
            Assert.AreEqual(1, State.PlayerWins);
            Assert.AreEqual(0, State.RemainingFrames);
            Assert.AreEqual(1, events.FindAll(e => e.Kind == CombatEventKind.RoundEnded).Count);
        }

        [Test]
        public void WideLocalStageLetsThePairTravelWithoutDraggingTheIdleFighter()
        {
            match.StartLocalMatch(true, false, stageHalfWidth: 10);
            match.SetMaxSeparation(5.38);
            Step(150, Left);
            Assert.AreEqual(1.18, State.Rival.X, 1e-8);
            Assert.AreEqual(1.18 - 5.38, State.Player.X, 1e-8);

            Step(300, Left, Left);
            Assert.AreEqual(-10, State.Player.X, 1e-8);
            Assert.AreEqual(-9.24, State.Rival.X, 1e-8);
            Step(550, Right, Right);
            Assert.AreEqual(10, State.Rival.X, 1e-8);
            Assert.AreEqual(9.24, State.Player.X, 1e-8);
            Assert.AreEqual(500, State.Player.Hp);

            match.StartLocalMatch(true, false);
            Step(150, Left);
            Assert.AreEqual(-3.25, State.Player.X, 1e-8);
        }

        [Test]
        public void VisibleWallsStopOnlyTheMovingFighter()
        {
            match.StartMatch(Arena);
            match.SetVisibleHalfWidth(2);
            Step(120, Left);
            Assert.AreEqual(-2, State.Player.X, 1e-9);
            Assert.AreEqual(Arena.RivalStartX, State.Rival.X, 1e-9);
            Step(120, default, Left);
            Assert.AreEqual(-2, State.Player.X, 1e-9);
            Assert.AreEqual(-2 + Arena.MinSeparation, State.Rival.X, 1e-9);
            Step(120, default, Right);
            Assert.AreEqual(-2, State.Player.X, 1e-9);
            Assert.AreEqual(2, State.Rival.X, 1e-9);
        }

        [Test]
        public void ResizingAtOneEdgePreservesSpacingAndRoundBounds()
        {
            Step(120, Right, Right);
            match.SetVisibleHalfWidth(1);
            Assert.AreEqual(1, State.Rival.X, 1e-9);
            Assert.AreEqual(1 - Arena.MinSeparation, State.Player.X, 1e-9);
            Step(State.RemainingFrames);
            match.StartRound();
            Assert.AreEqual(-1, State.Player.X, 1e-9);
            Assert.AreEqual(1, State.Rival.X, 1e-9);
        }

        [Test]
        public void RetreatLimitLeavesStationaryOpponentInPlace()
        {
            match.SetMaxSeparation(2);
            double x = State.Rival.X;
            Step(100, Left);
            Assert.AreEqual(x, State.Rival.X, 1e-9);
            Assert.AreEqual(2, State.Rival.X - State.Player.X, 1e-9);
            Step(10, Left, Left);
            Assert.Less(State.Rival.X, x);
            Assert.AreEqual(2, State.Rival.X - State.Player.X, 1e-9);
        }

        [Test]
        public void SeparationLimitAppliesDuringJumpAndAfterSideSwitch()
        {
            match.SetMaxSeparation(1.2);
            Step(26, new InputFrame { JumpPressed = true, Left = true }, Right);
            Assert.Greater(State.Player.Y, 1.24);
            Assert.AreEqual(1.2, State.Rival.X - State.Player.X, 1e-9);
            Step(26);
            Step(52, new InputFrame { JumpPressed = true, Right = true }, Left);
            Assert.AreEqual(1.2, State.Player.X - State.Rival.X, 1e-9);
            Assert.AreEqual(-1, State.Player.Facing);
        }

        [Test]
        public void SmallerViewportKeepsMidpointAndRoundLimit()
        {
            match.StartMatch(Arena);
            Step(120, Left, Right);
            match.SetMaxSeparation(2);
            Assert.AreEqual(-1, State.Player.X, 1e-9);
            Assert.AreEqual(1, State.Rival.X, 1e-9);
            Assert.Throws<ArgumentOutOfRangeException>(() => match.SetMaxSeparation(.5));
            Step(State.RemainingFrames);
            match.StartRound();
            Assert.AreEqual(2, State.Rival.X - State.Player.X, 1e-9);
        }

        [Test]
        public void DefaultSpacingAllowsGroundAttacks()
        {
            match.StartMatch();
            Step(120, Right, Left);
            Step(11, Jab);
            Assert.AreEqual(283, State.Rival.Hp);
        }

        [Test]
        public void SameDamageInDifferentOrdersIsDraw()
        {
            Step(44, Guard, Kick);
            Step(50, Heavy);
            Step(20, Right);
            Step(50, default, Heavy);
            Step(20, Right);
            Step(45, Kick, Guard);
            Step(State.RemainingFrames);
            Assert.AreEqual(268.56, State.Player.Hp);
            Assert.AreEqual(State.Player.Hp, State.Rival.Hp);
            Assert.AreEqual(FighterId.None, State.RoundWinner);
            Assert.AreEqual(0, State.PlayerWins + State.RivalWins);
        }

        [Test]
        public void ExactlyLethalChipDamageEndsRound()
        {
            // 5 x 39 + 4 x 24 leaves exactly 9 HP for 150 points of guarded damage.
            foreach (var attack in new[] { Roundhouse, Roundhouse, Roundhouse, Roundhouse, Roundhouse,
                                           Kick, Kick, Kick, Kick })
            {
                Step(70, attack);
                Step(150, Right, Left);
            }
            Assert.AreEqual(9, State.Rival.Hp);
            foreach (var attack in new[] { Roundhouse, Roundhouse, Kick, Kick, Kick })
            {
                Step(70, attack, Guard);
                Step(150, Right, Left);
            }
            Assert.AreEqual(0, State.Rival.Hp);
            Assert.AreEqual(FighterStateType.Dead, State.Rival.State);
            Assert.AreEqual(MatchPhase.RoundEnded, State.Phase);
            Assert.AreEqual(1, State.PlayerWins);
        }

        [Test]
        public void ZeroDefenseCannotBlockUntilRecovery()
        {
            for (int i = 0; i < 3; i++) Step(30, Jab, Guard);
            Step(11, Jab, Guard);
            Step(72, default, Guard);
            Assert.AreEqual(0, State.Rival.Defense);
            Assert.AreNotEqual(FighterStateType.Guard, State.Rival.State);
            double hp = State.Rival.Hp;
            Step(11, Jab, Guard);
            Assert.AreEqual(17, hp - State.Rival.Hp, 1e-9);
            Step(35, default, Guard);
            Assert.Greater(State.Rival.Defense, 0);
            Assert.AreEqual(FighterStateType.Guard, State.Rival.State);
        }

        [Test]
        public void FirstAvailableAttackFacesOpponentAfterCrossing()
        {
            Step(52, new InputFrame { Right = true, JumpPressed = true }, Roundhouse);
            Step(13, Left);
            Assert.Greater(State.Player.X, State.Rival.X);
            Step(14, default, Jab);
            Assert.AreEqual(1, State.Rival.Facing);
            Assert.AreEqual(283, State.Player.Hp);
        }

        [Test]
        public void TradesKeepBothMoveIds()
        {
            Step(6, default, Heavy);
            Step(11, Jab);
            var hits = events.FindAll(e => e.Kind == CombatEventKind.Hit);
            Assert.AreEqual(2, hits.Count);
            Assert.AreEqual(MoveId.Normal, hits[0].Move);
            Assert.AreEqual(MoveId.Heavy, hits[1].Move);
        }

        [Test]
        public void InterruptedBreakthroughNotifiesOnce()
        {
            match.StartMatch(new MatchRules(-.38, .38, initialToken: 100));
            Step(60, Charge);
            Step(11, Charge, Jab);
            Assert.AreEqual(1.05, State.Player.BreakthroughSeconds, 1e-9);
            Step(10);
            Assert.AreEqual(1, events.FindAll(e => e.Kind == CombatEventKind.BreakthroughInterrupted
                && e.Source == FighterId.Player).Count);
        }

        [Test]
        public void MatchCarriesOnlyCompletedUpgradeAndResetsOnRematch()
        {
            var rules = new MatchRules(-.38, .38, initialHp: 17, initialToken: 100);
            match.StartMatch(rules);
            Step(180, Charge);
            Step(11, Jab, Charge);
            Assert.AreEqual(1, State.PlayerWins);
            Assert.AreEqual(1, events.FindAll(e => e.Kind == CombatEventKind.BreakthroughCompleted).Count);
            match.StartRound();
            Assert.AreEqual(1, State.Player.Level);
            Assert.AreEqual(0, State.Rival.BreakthroughSeconds);
            Assert.AreEqual(100, State.Player.Token);
            Assert.AreEqual(17, State.Rival.Hp);
            Step(11, default, Jab);
            Assert.AreEqual(1, State.RivalWins);
            match.StartRound();
            Step(50, Jab);
            Assert.AreEqual(2, State.PlayerWins);
            Assert.AreEqual(MatchPhase.MatchEnded, State.Phase);
            Assert.AreEqual(1, events.FindAll(e => e.Kind == CombatEventKind.MatchEnded).Count);
            Assert.Throws<InvalidOperationException>(() => match.StartRound());
            match.StartMatch(rules);
            Assert.AreEqual(0, State.Player.Level);
            Assert.AreEqual(0, State.PlayerWins + State.RivalWins);
            Assert.AreEqual(1, State.RoundNumber);
        }
    }
}

