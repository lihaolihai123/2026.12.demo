using System;
using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class RemotePlaybackTests
    {
        const double Step = MatchRules.StepSeconds;
        static readonly InputFrame Right = new InputFrame { Right = true };

        static MatchController Online()
        {
            var match = new MatchController();
            match.StartMatch(MatchRules.OnlineDuel);
            return match;
        }

        static DuelCheckpoint[] Walk()
        {
            var match = Online();
            var start = match.CaptureOnline();
            start.Player.X = -2.45;
            start.Rival.X = 2.4;
            match.RestoreOnline(start);
            var result = new DuelCheckpoint[81];
            for (int i = 0; i < result.Length; ++i)
            {
                match.Tick(Right);
                result[i] = match.CaptureOnline();
            }
            return result;
        }

        [TestCase(60)]
        [TestCase(445)]
        public void SparseHostSamplesKeepMovingBetweenPackets(int fps)
        {
            var playback = new RemotePlayback();
            var walk = Walk();
            var predicted = walk[80].View();
            int[] spacing = { 3, 3, 4, 2, 5, 2 };
            int latest = 0, next = 0, packet = 0, samples = 0, moving = 0, animating = 0;
            double lastX = walk[0].Player.X;
            float previousAction = 0;
            for (int draw = 0; draw * 60 < 80 * fps; ++draw)
            {
                int tick = draw * 60 / fps;
                if (tick >= next)
                {
                    latest = next;
                    playback.Push(3, walk[latest], 0);
                    next += spacing[packet++ % spacing.Length];
                }
                var view = playback.Apply(predicted, 1.0 / fps, out float action);
                Assert.AreEqual(predicted.Rival, view.Rival);
                Assert.AreEqual(predicted.Frame, view.Frame);
                Assert.LessOrEqual(view.Player.X, walk[latest].Player.X + 1e-7);
                if (tick >= 20)
                {
                    Assert.GreaterOrEqual(view.Player.X, lastX - 1e-7);
                    if (view.Player.X > lastX + 1e-7) moving++;
                    if (action > previousAction) animating++;
                    samples++;
                }
                previousAction = action;
                lastX = view.Player.X;
            }
            // Directly presenting each packet changes the pose on only about 19 renders/s.
            Assert.Greater(moving, samples / 2);
            Assert.Greater(animating, samples / 2);
        }

        [Test]
        public void ScrollingStageKeepsTheGuestAndDelayedHostInsideTheSameView()
        {
            var game = Online();
            game.SetOnlineArena(10, 5.38);
            var host = game.CaptureOnline();
            host.Player.X = 3.1;
            host.Rival.X = 8.4;
            var playback = new RemotePlayback();
            playback.Push(1, host, 0);
            var current = host;
            current.Player.X = 3.5;
            current.Rival.X = 8.8;
            var view = playback.Apply(current.View(), Step, out _);
            Assert.AreEqual(current.Rival.X, view.Rival.X);
            Assert.AreEqual(5.38, view.Rival.X - view.Player.X, 1e-8);
            Assert.Greater(view.Player.X, MatchRules.OnlineDuel.ArenaHalfWidth);
        }

        [Test]
        public void DuplicateLateAndMissingPacketsCannotRewindOrExtrapolate()
        {
            var playback = new RemotePlayback();
            var walk = Walk();
            var predicted = walk[60].View();
            Assert.AreEqual(predicted, playback.Apply(predicted, Step, out _));
            playback.Push(1, walk[20], 0);
            playback.Push(1, walk[24], 0);
            playback.Push(1, walk[24], 0);
            playback.Push(1, walk[22], 0);
            for (int i = 0; i < 60; i++)
            {
                var view = playback.Apply(predicted, Step, out float action);
                Assert.LessOrEqual(view.Player.X, walk[24].Player.X + 1e-7);
                if (i > 30)
                {
                    Assert.AreEqual(walk[24].Player.X, view.Player.X, 1e-6);
                    Assert.AreEqual(walk[24].Player.View().ActionFrame, action, 1e-4);
                }
            }
            playback.Push(2, walk[0], 0);
            Assert.AreEqual(walk[0].Player.X, playback.Apply(predicted, Step, out _).Player.X, 1e-6);
            playback.Reset();
            Assert.AreEqual(predicted, playback.Apply(predicted, Step, out _));
        }

        [Test]
        public void ContactAlignsImmediatelyAndNextJabRestartsWithoutPlayingBackwards()
        {
            var match = Online();
            for (int i = 0; i < 20; i++) match.Tick(Right, new InputFrame { Left = true });
            var playback = new RemotePlayback();
            var predicted = match.Snapshot;
            playback.Push(1, match.CaptureOnline(), 0);
            playback.Apply(predicted, Step, out _);
            for (int tick = 1; tick <= 5; tick++)
                match.Tick(new InputFrame { NormalPressed = tick == 1 || tick == 3 });
            var impact = match.Snapshot;
            Assert.AreEqual(FighterStateType.HitStun, impact.Rival.State);
            playback.Push(1, match.CaptureOnline(), impact.Frame);
            var shown = playback.Apply(predicted, Step, out float contact);
            Assert.AreEqual(MoveId.Normal, shown.Player.Move);
            Assert.AreEqual(impact.Player.ActionFrame, contact, 1e-4);
            match.TickHitStop();
            match.Tick(default);
            var restart = match.Snapshot.Player;
            Assert.AreEqual(MoveId.Normal, restart.Move);
            Assert.Less(restart.ActionFrame, contact);
            playback.Push(1, match.CaptureOnline(), impact.Frame);
            float action = contact;
            for (int i = 0; i < 40; i++)
            {
                playback.Apply(predicted, Step / 2, out action);
                Assert.IsTrue(Math.Abs(action - contact) < 1e-4 || Math.Abs(action - restart.ActionFrame) < 1e-4,
                    "A second jab must not blend through the first jab in reverse.");
            }
            Assert.AreEqual(restart.ActionFrame, action, 1e-4);
        }

        [Test]
        public void DelayedHostCannotPushThePredictedGuestOrOverlapOnGround()
        {
            var playback = new RemotePlayback();
            var state = Online().CaptureOnline();
            state.Player.X = .1;
            playback.Push(1, state, 0);
            state.Player.X = -.6;
            state.Rival.X = .3;
            var predicted = state.View();
            var view = playback.Apply(predicted, Step, out _);
            Assert.AreEqual(predicted.Rival, view.Rival);
            Assert.GreaterOrEqual(view.Rival.X - view.Player.X, MatchRules.OnlineDuel.MinSeparation - 1e-7);
        }

        [Test]
        public void ReversingBetweenEqualPositionsStillShowsTheTurn()
        {
            var match = Online();
            var playback = new RemotePlayback();
            match.Tick(Right);
            var before = match.CaptureOnline();
            playback.Push(1, before, 0);
            match.Tick(Right);
            match.Tick(Right);
            double peak = match.Snapshot.Player.X;
            match.Tick(new InputFrame { Left = true });
            match.Tick(new InputFrame { Left = true });
            var after = match.CaptureOnline();
            Assert.AreEqual(before.Player.X, after.Player.X, 1e-6);
            playback.Push(1, after, 0);
            double furthest = before.Player.X;
            for (int i = 0; i < 48; ++i)
            {
                var shown = playback.Apply(after.View(), Step / 4, out _);
                furthest = Math.Max(furthest, shown.Player.X);
            }
            Assert.AreEqual(peak, furthest, .01);
            Assert.AreEqual(after.Player.X, playback.Apply(after.View(), Step, out _).Player.X, 1e-6);
        }

        [TestCase(14)]
        [TestCase(19)]
        public void PredictedCrossingCannotFlipTheHostBeforeTheVisibleJump(int lead)
        {
            var match = Online();
            double gap = MatchRules.OnlineDuel.MinSeparation;
            var start = match.CaptureOnline();
            start.Player.X = -gap;
            start.Rival.X = 0;
            match.RestoreOnline(start);
            const int draws = 112;
            var frames = new DuelCheckpoint[draws + lead];
            for (int tick = 0; tick < frames.Length; ++tick)
            {
                match.Tick(new InputFrame { JumpPressed = tick == 30, Right = tick >= 30 && tick < 82 });
                frames[tick] = match.CaptureOnline();
            }

            var playback = new RemotePlayback();
            double lastX = start.Player.X;
            bool wasLeft = lastX < start.Rival.X;
            int crossings = 0;
            for (int tick = 0; tick < draws; ++tick)
            {
                if (tick % 3 == 0) playback.Push(1, frames[tick], 0);
                // P2 predicts a crossing while the delayed P1 may still be ascending.
                var predicted = frames[tick + lead].View();
                var view = playback.Apply(predicted, Step, out _);
                Assert.AreEqual(predicted.Rival, view.Rival);
                double x = view.Player.X;
                Assert.Less(Math.Abs(x - lastX), gap, $"P1 teleported at tick {tick}");
                bool left = x < view.Rival.X;
                if (left != wasLeft)
                {
                    Assert.Greater(Math.Abs(view.Player.Y - view.Rival.Y), 1.24,
                        $"P1 changed sides while visually grounded at tick {tick}");
                    crossings++;
                }
                lastX = x;
                wasLeft = left;
            }
            Assert.AreEqual(1, crossings);
            Assert.IsFalse(wasLeft);
        }
    }
}
