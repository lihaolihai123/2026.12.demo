using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class CheckpointTests
    {
        static MatchController Online()
        {
            var match = new MatchController();
            match.StartMatch(MatchRules.OnlineDuel);
            return match;
        }

        [Test]
        public void NetworkStateIsWordAlignedAndOnlyAcceptsOnlineMatches()
        {
            static void CheckWords<T>(int words) where T : unmanaged =>
                Assert.AreEqual(words * sizeof(int), Marshal.SizeOf<T>());
            CheckWords<FighterCheckpoint>(52);
            CheckWords<DuelCheckpoint>(127);
            CheckWords<RollbackFrame>(136);
            var match = new MatchController();
            Assert.Throws<ArgumentException>(() => match.RestoreOnline(default));
            match.StartMatch(MatchRules.LocalDuel);
            Assert.Throws<InvalidOperationException>(() => match.CaptureOnline());
        }

        static void ComboTick(MatchController game, int tick)
        {
            if (tick == 6 || tick == 13) game.TickHitStop();
            else game.Tick(new InputFrame
            {
                NormalPressed = tick == 0, KickPressed = tick == 2,
                HeavyPressed = tick == 4, UltimatePressed = tick == 11
            });
        }

        [Test]
        public void EveryTickOfFourHitComboReplaysIncludingQueueHitStopAndLaunch()
        {
            var host = Online();
            for (int i = 0; i < 20; i++)
                host.Tick(new InputFrame { Right = true }, new InputFrame { Left = true });
            var events = new List<CombatEvent>();
            host.EventRaised += events.Add;
            var frames = new DuelCheckpoint[65];
            for (int i = 0; i < frames.Length; i++)
            {
                if (i > 0) ComboTick(host, i - 1);
                frames[i] = host.CaptureOnline();
                Assert.AreEqual(host.Snapshot, frames[i].View());
            }
            Assert.AreEqual(4, events.Count);
            Assert.AreEqual(4, events[3].ComboHits);
            Assert.Greater(frames[21].Rival.Y, 0);

            var replay = new MatchController();
            var replayed = new List<CombatEvent>();
            replay.EventRaised += replayed.Add;
            for (int start = 0; start < frames.Length; start++)
            {
                replayed.Clear();
                replay.RestoreOnline(frames[start]);
                Assert.AreEqual(0, replayed.Count);
                Assert.AreEqual(frames[start].View(), replay.Snapshot);
                for (int i = start; i < frames.Length - 1; i++)
                {
                    ComboTick(replay, i);
                    Assert.AreEqual(frames[i + 1], replay.CaptureOnline());
                }
                CollectionAssert.AreEqual(events.FindAll(e => e.Frame > frames[start].Frame), replayed);
            }
        }

        [Test]
        public void RestorePreservesSideSwitchBoundsPauseAndRoundResult()
        {
            var match = Online();
            match.SetVisibleHalfWidth(1.4);
            match.SetMaxSeparation(1.1);
            for (int i = 0; i < 36; i++)
                match.Tick(new InputFrame { Right = true, JumpPressed = i == 0 },
                    new InputFrame { Left = true });
            match.Pause();
            var checkpoint = match.CaptureOnline();
            Assert.AreEqual(0, checkpoint.PlayerLeft);
            var other = new MatchController();
            other.RestoreOnline(checkpoint);
            Assert.AreEqual(MatchPhase.Paused, other.Snapshot.Phase);
            other.Resume();
            match.Resume();
            for (int i = 0; i < 40; i++)
            {
                match.Tick(default);
                other.Tick(default);
                Assert.AreEqual(match.CaptureOnline(), other.CaptureOnline());
            }
            checkpoint = other.CaptureOnline();
            checkpoint.RemainingFrames = 1;
            checkpoint.Rival.HpUnits--;
            other.RestoreOnline(checkpoint);
            other.TickHitStop();
            match.RestoreOnline(other.CaptureOnline());
            Assert.AreEqual(MatchPhase.RoundEnded, match.Snapshot.Phase);
            match.StartRound();
            Assert.AreEqual(1, match.Snapshot.PlayerWins);
            Assert.AreEqual(2, match.Snapshot.RoundNumber);
        }
    }
}
