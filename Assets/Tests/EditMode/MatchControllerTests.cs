using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class MatchControllerTests
    {
        private static readonly InputFrame Left = new InputFrame { Left = true };
        private static readonly InputFrame Right = new InputFrame { Right = true };
        private const double Epsilon = 1e-9;
        private MatchController _match;

        [SetUp]
        public void SetUp()
        {
            _match = new MatchController();
            _match.StartMatch();
        }

        private MatchSnapshot Advance(int frames, InputFrame player, InputFrame rival = default)
        {
            for (int i = 0; i < frames; i++)
                _match.Tick(i == 0 ? player : player.HeldOnly(), i == 0 ? rival : rival.HeldOnly());
            return _match.Snapshot;
        }

        [Test]
        public void StartMatch_PublishesInitialDataBeforeEvent()
        {
            IMatchController game = new MatchController();
            var events = new List<CombatEvent>();
            game.EventRaised += e =>
            {
                Assert.AreEqual(MatchPhase.Playing, game.Snapshot.Phase);
                events.Add(e);
            };
            game.StartMatch();
            var s = game.Snapshot;
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(CombatEventKind.RoundStarted, events[0].Kind);
            Assert.AreEqual(0, s.Frame);
            Assert.AreEqual(1, s.RoundNumber);
            Assert.AreEqual(100, s.RemainingSeconds);
            Assert.AreEqual(-2.78, s.Player.X);
            Assert.AreEqual(2.78, s.Rival.X);
            Assert.AreEqual(1, s.Player.Facing);
            Assert.AreEqual(-1, s.Rival.Facing);
            foreach (var f in new[] { s.Player, s.Rival })
            {
                Assert.AreEqual(300, f.Hp);
                Assert.AreEqual(100, f.Defense);
                Assert.AreEqual(50, f.Token);
                Assert.AreEqual(FighterStateType.Idle, f.State);
            }
        }

        [Test]
        public void Tick_UsesOneSixtiethSecond_AndOldSnapshotStaysUnchanged()
        {
            IMatchController game = _match;
            var before = game.Snapshot;
            for (int i = 0; i < 30; i++)
                game.Tick(Right);
            var after = game.Snapshot;
            Assert.AreEqual(-2.78, before.Player.X);
            Assert.AreEqual(-2.78 + 2.95 * 0.5, after.Player.X, Epsilon);
            Assert.AreEqual(before.Rival.X, after.Rival.X);
            Assert.AreEqual(99.5, after.RemainingSeconds, Epsilon);
            Assert.AreEqual(30, after.Player.ActionFrame);
            Assert.AreEqual(FighterStateType.Move, after.Player.State);
            game.Tick(default);
            Assert.AreEqual(FighterStateType.Idle, game.Snapshot.Player.State);
            Assert.AreEqual(1, game.Snapshot.Player.ActionFrame);
        }

        [Test]
        public void OppositeInputsCancel_AndHeldOnlyDropsButtonEdges()
        {
            var input = new InputFrame
            {
                Left = true, Right = true, Guard = true, BreakthroughHeld = true,
                JumpPressed = true, BreakthroughPressed = true, NormalPressed = true
            };
            var held = input.HeldOnly();
            Assert.IsTrue(held.Left && held.Right && held.Guard && held.BreakthroughHeld);
            Assert.IsFalse(held.JumpPressed || held.BreakthroughPressed || held.NormalPressed);
            Assert.IsTrue(input.NormalPressed);
            Assert.AreEqual(-2.78, Advance(30, input).Player.X);
        }

        [Test]
        public void SimultaneousMovement_StopsSymmetricallyAtContact()
        {
            var s = Advance(120, Right, Left);
            Assert.AreEqual(.76, s.Rival.X - s.Player.X, Epsilon);
            Assert.AreEqual(-s.Player.X, s.Rival.X, Epsilon);
            Assert.AreEqual(FighterStateType.Idle, s.Player.State);
            Assert.AreEqual(FighterStateType.Idle, s.Rival.State);
        }

        [Test]
        public void ArenaWalls_ClampBothFighters_EvenWhenFollowingEachOther()
        {
            var s = Advance(120, Left, Right);
            Assert.AreEqual(-4.75, s.Player.X, Epsilon);
            Assert.AreEqual(4.75, s.Rival.X, Epsilon);
            s = Advance(240, Right, Right);
            Assert.AreEqual(4.75, s.Rival.X, Epsilon);
            Assert.AreEqual(4.75 - .76, s.Player.X, Epsilon);
            s = Advance(240, Left, Left);
            Assert.AreEqual(-4.75, s.Player.X, Epsilon);
            Assert.AreEqual(-4.75 + .76, s.Rival.X, Epsilon);
        }

        [Test]
        public void CustomRules_ApplySpeedAndPreventPassingStationaryOpponent()
        {
            _match.StartMatch(new MatchRules(-2, 2, 5, 1, 2, initialToken: 0));
            var s = Advance(60, Right);
            Assert.AreEqual(0, s.Player.X, Epsilon);
            Assert.AreEqual(0, s.Player.Token);
            s = Advance(60, Right);
            Assert.AreEqual(1, s.Player.X, Epsilon);
            Assert.AreEqual(2, s.Rival.X);
        }

        [Test]
        public void PauseAndResume_DoNotAccumulateMovementOrTime()
        {
            _match.Pause();
            var s = Advance(120, Right);
            Assert.AreEqual(MatchPhase.Paused, s.Phase);
            Assert.AreEqual(0, s.Frame);
            Assert.AreEqual(-2.78, s.Player.X);
            _match.Resume();
            _match.Tick(default);
            Assert.AreEqual(1, _match.Snapshot.Frame);
            Assert.AreEqual(-2.78, _match.Snapshot.Player.X);
        }

        [Test]
        public void Timeout_PrecedesMovement_EndsOnce_AndAllowsNextRound()
        {
            var events = new List<CombatEvent>();
            _match.EventRaised += events.Add;
            _match.StartMatch(new MatchRules(roundSeconds: 1));
            var before = Advance(59, default);
            var ended = Advance(5, Right);
            Assert.AreEqual(before.Player.X, ended.Player.X);
            Assert.AreEqual(60, ended.Frame);
            Assert.AreEqual(0, ended.RemainingFrames);
            Assert.AreEqual(MatchPhase.RoundEnded, ended.Phase);
            Assert.AreEqual(2, events.Count);
            Assert.AreEqual(CombatEventKind.RoundEnded, events[1].Kind);
            Assert.AreEqual(60, events[1].Frame);
            _match.StartRound();
            Assert.AreEqual(2, events[2].RoundNumber);
            Assert.AreEqual(60, _match.Snapshot.RemainingFrames);
            Assert.AreEqual(60, _match.Snapshot.Frame);
            _match.StartMatch();
            Assert.AreEqual(1, _match.Snapshot.RoundNumber);
            Assert.AreEqual(0, _match.Snapshot.Frame);
        }

        [Test]
        public void InvalidRulesAndPrematureRoundReset_AreRejected()
        {
            Assert.Throws<ArgumentException>(() => new MatchRules(playerStartX: 2, minSeparation: 3.51));
            Assert.Throws<ArgumentException>(() => new MatchRules(playerStartX: -.37, rivalStartX: .38));
            Assert.Throws<ArgumentException>(() => new MatchRules(rivalStartX: double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MatchRules(moveSpeed: double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MatchRules(roundSeconds: 0));
            Assert.Throws<InvalidOperationException>(() => _match.StartRound());
        }
    }
}
