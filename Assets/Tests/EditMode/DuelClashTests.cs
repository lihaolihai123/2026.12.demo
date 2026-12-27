using System;
using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class DuelClashTests
    {
        static readonly InputFrame Jab = new() { NormalPressed = true };
        static readonly InputFrame Kick = new() { KickPressed = true };
        static readonly InputFrame Pulse = new() { UltimatePressed = true };
        MatchController game;
        int contacts;

        [SetUp]
        public void Setup()
        {
            game = new MatchController();
            game.EventRaised += e =>
            {
                if (e.Kind is CombatEventKind.Hit or CombatEventKind.Blocked or
                    CombatEventKind.GuardBroken or CombatEventKind.Parried) contacts++;
            };
            contacts = 0;
        }

        void Wait(int ticks)
        {
            for (int i = 0; i < ticks; ++i) game.Tick(default, default);
        }

        void StartAt(double gap)
        {
            game.StartMatch(new MatchRules(-gap / 2, gap / 2, localSkills:true));
        }

        [TestCase(.76)] // 双方同时命中身体时，角力优先
        [TestCase(1.35)] // 两拳相交，但任一拳都够不到对方身体
        [TestCase(1.54)] // 两个判定框恰好接触
        public void SameActiveMoveClashesBeforeDamageAndSlides(double gap)
        {
            StartAt(gap);
            game.Tick(Jab,Jab);
            Wait(3);
            Assert.IsFalse(DuelClash.IsActive(game.Snapshot));
            Wait(1);
            for (int i = 0; i < DuelClash.HoldTicks; ++i)
            {
                if (i > 0) Wait(1);
                Assert.IsTrue(DuelClash.IsActive(game.Snapshot));
                Assert.AreEqual(-gap / 2, game.Snapshot.Player.X, 1e-9);
                Assert.AreEqual(gap / 2, game.Snapshot.Rival.X, 1e-9);
            }
            double first = 0, peak = 0, last = 0;
            for (int i = 0; i < DuelClash.SlideTicks; ++i)
            {
                var before = game.Snapshot;
                Wait(1);
                var after = game.Snapshot;
                last = after.Rival.X - before.Rival.X;
                if (i == 0) first = last;
                peak = Math.Max(peak, last);
                Assert.Greater(last, 0);
                Assert.AreEqual(last, before.Player.X - after.Player.X, 1e-9);
                Assert.Less(last, .03);
            }
            Assert.Greater(peak, first);
            Assert.Greater(peak, last);
            Wait(1);
            var end = game.Snapshot;
            Assert.IsFalse(DuelClash.IsActive(end));
            Assert.AreEqual(gap / 2 + .24, end.Rival.X, 1e-9);
            Assert.AreEqual(600, end.Player.Hp + end.Rival.Hp);
            Assert.AreEqual(100, end.Player.Token + end.Rival.Token);
            Assert.AreEqual(200, end.Player.Defense + end.Rival.Defense);
            Assert.AreEqual(0, end.Player.ComboHits + end.Rival.ComboHits);
            Assert.AreEqual(0, contacts);
            game.Tick(Kick, default);
            Assert.AreEqual(MoveId.Kick, game.Snapshot.Player.Move);
        }

        [Test]
        public void MissAndOneFrameLeadAndDifferentTrades()
        {
            StartAt(1.55);
            game.Tick(Jab, Jab);
            Wait(7);
            Assert.IsFalse(DuelClash.IsActive(game.Snapshot));
            Assert.AreEqual(0, contacts);
            StartAt(.8);
            game.Tick(Jab, default);
            game.Tick(default, Jab);
            Wait(3);
            Assert.AreEqual(1, contacts);
            Assert.AreEqual(300, game.Snapshot.Player.Hp);
            Assert.AreEqual(290, game.Snapshot.Rival.Hp);
            StartAt(.8);
            game.Tick(default, Kick);
            Wait(2);
            game.Tick(Jab, default);
            Wait(4);
            Assert.AreEqual(3, contacts);
            Assert.AreEqual(286, game.Snapshot.Player.Hp);
            Assert.AreEqual(290, game.Snapshot.Rival.Hp);
        }

        [Test]
        public void DifferentStartTicksCanStillOverlapBeyondBodyRange()
        {
            StartAt(1.25);
            game.Tick(Jab, default);
            game.Tick(default, Jab);
            Wait(3);
            Assert.IsFalse(DuelClash.IsActive(game.Snapshot));
            Wait(1);
            Assert.IsTrue(DuelClash.IsActive(game.Snapshot));
            Assert.AreEqual(0, contacts);
        }

        [Test]
        public void WallClampsOnlyThePlayerAtTheWall()
        {
            game.StartMatch(new MatchRules(2.45, 3.25, 3.25, localSkills:true));
            game.Tick(Jab, Jab);
            Wait(38);
            Assert.AreEqual(3.25, game.Snapshot.Rival.X);
            Assert.AreEqual(2.21, game.Snapshot.Player.X, 1e-9);
            Assert.AreEqual(0, contacts);
        }

        [Test]
        public void OnlinePulseKeepsCostAndReplaysEveryClashFrame()
        {
            game.StartOnlineMatch(true, false);
            var opening = game.CaptureOnline();
            opening.Player.Token = opening.Rival.Token = MatchRules.OnlineDuel.PulseCost;
            game.RestoreOnline(opening);
            game.Tick(Pulse, Pulse);
            Wait(9);
            Assert.IsTrue(DuelClash.IsActive(game.Snapshot));
            for (int i = 0; i < 27; ++i)
            {
                var checkpoint = game.CaptureOnline();
                var copy = new MatchController();
                copy.RestoreOnline(checkpoint);
                Assert.AreEqual(DuelClash.IsActive(game.Snapshot), DuelClash.IsActive(checkpoint.View()));
                copy.Tick(default,default);
                Wait(1);
                Assert.AreEqual(game.CaptureOnline(), copy.CaptureOnline());
            }
            Assert.AreEqual(0, contacts);
            Assert.AreEqual(1000, game.Snapshot.Player.Hp + game.Snapshot.Rival.Hp);
            Assert.AreEqual(0, game.Snapshot.Player.Token + game.Snapshot.Rival.Token);
        }

        [Test]
        public void AirClashNeedsHeightOverlapAndSettlesOnGround()
        {
            var air = new InputFrame { JumpPressed=true, NormalPressed=true };
            StartAt(1.4);
            game.Tick(air, air);
            Wait(5);
            Assert.IsTrue(DuelClash.IsActive(game.Snapshot));
            Wait(30);
            Assert.AreEqual(0, game.Snapshot.Player.Y + game.Snapshot.Rival.Y);
            Assert.AreEqual(0, contacts);
            StartAt(1.4);
            game.Tick(air, default);
            Wait(2);
            game.Tick(default, air);
            Wait(5);
            Assert.IsFalse(DuelClash.IsActive(game.Snapshot));
            Assert.AreEqual(0, contacts);
        }
    }
}
