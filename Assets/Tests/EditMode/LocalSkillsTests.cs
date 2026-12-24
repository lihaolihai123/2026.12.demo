using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class LocalSkillsTests
    {
        MatchController match;
        readonly List<CombatEvent> hits = new();
        MatchSnapshot S => match.Snapshot;
        static readonly InputFrame Jab = new() { NormalPressed = true };
        static readonly InputFrame Kick = new() { KickPressed = true };
        static readonly InputFrame Guard = new() { Guard = true };
        static readonly InputFrame Pulse = new() { UltimatePressed = true };
        static readonly InputFrame Burst = new() { BurstPressed = true };
        static readonly InputFrame Finish = new() { FinisherPressed = true };
        static readonly InputFrame Right = new() { Right = true };
        static readonly InputFrame Left = new() { Left = true };

        [SetUp]
        public void Begin()
        {
            hits.Clear();
            match = new MatchController();
            match.EventRaised += e => { if (e.Kind == CombatEventKind.Hit) hits.Add(e); };
            match.StartLocalMatch(true,false);
        }

        void Wait(int n, InputFrame a = default, InputFrame b = default)
        {
            for (int i=0;i<n;i++) match.Tick(a,b);
        }

        void Earn(int jabs, bool mirror = false)
        {
            for (int i=0;i<jabs;i++)
            {
                Wait(30, Right, Left);
                match.Tick(mirror ? default : Jab, mirror ? Jab : default);
                Wait(23);
            }
        }

        [Test]
        public void OnlyCleanContactsEarnMeterAndGuardCostsThreePercent()
        {
            Assert.AreEqual(500, S.Rival.Hp);
            Assert.AreEqual(0, S.Player.Token + S.Rival.Token);
            match.Tick(Jab);
            Wait(80);
            Assert.AreEqual(0, S.Player.Token);
            Wait(35, Right, Left);
            for (int i=0;i<4;i++)
            {
                match.Tick(Jab,Guard);
                Wait(20, Right, Guard);
            }
            Assert.AreEqual(0, S.Rival.Defense);
            Assert.AreEqual(498.80,S.Rival.Hp,.001);
            Assert.AreEqual(0, S.Player.Token + S.Rival.Token);
            Wait(75);
            Earn(1);
            Assert.AreEqual(5,S.Player.Token);
            Assert.AreEqual(0,S.Rival.Token);
        }

        [Test]
        public void PulseNeedsTwentyAndDoesNotRefundItself()
        {
            Earn(3);
            match.Tick(Pulse);
            Assert.AreEqual(MoveId.None,S.Player.Move);
            Earn(1);
            match.Tick(Pulse);
            Assert.AreEqual(MoveId.Ultimate,S.Player.Move);
            Wait(15);
            Assert.AreEqual(0,S.Player.Token);
            Assert.AreEqual(436,S.Rival.Hp);
        }

        [Test]
        public void BurstChangesMovementWindupDamageAndEnergyThenExpires()
        {
            Earn(9);
            match.Tick(Burst);
            Assert.AreEqual(0,S.Player.BurstTicks);
            Earn(1);
            double x=S.Player.X;
            match.Tick(new InputFrame { BurstPressed=true, Left=true });
            Assert.AreEqual(0,S.Player.Token);
            Assert.AreEqual(480,S.Player.BurstTicks);
            Assert.AreEqual(900,S.Player.BurstCooldownTicks);
            Assert.AreEqual(.051,x-S.Player.X,.00001);
            match.Tick(Jab);
            Wait(3);
            Assert.AreEqual(387.50,S.Rival.Hp);
            Assert.AreEqual(7.5,S.Player.Token);
            Wait(476);
            Assert.AreEqual(0,S.Player.BurstTicks);
            Assert.AreEqual(420,S.Player.BurstCooldownTicks);
            Wait(420);
            Assert.AreEqual(0,S.Player.BurstCooldownTicks);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RiceNeedsBigFishAndFullMeterAndHitsOnceAcrossArena(bool mirror)
        {
            match.StartLocalMatch(!mirror,mirror);
            void Cast() => match.Tick(mirror ? Guard : Finish, mirror ? Finish : Guard);
            FighterSnapshot Attacker() => mirror ? S.Rival : S.Player;
            FighterSnapshot Defender() => mirror ? S.Player : S.Rival;
            Earn(19,mirror);
            Cast();
            Assert.AreEqual(0,match.FinisherTick);
            Assert.AreEqual(95,Attacker().Token);
            Earn(15,mirror); // 34 jabs leave 160 HP, within lethal range of Infinite Rice.
            Wait(90,Left,Right);
            match.Tick(mirror ? Guard : default,mirror ? default : Guard);
            int clock = S.RemainingFrames;
            hits.Clear();
            Cast();
            Assert.AreEqual(0,Attacker().Token);
            Assert.AreEqual(1,match.FinisherTick);
            match.Pause();
            Wait(20);
            Assert.AreEqual(1,match.FinisherTick);
            match.Resume();
            Wait(MatchController.RiceImpactTick-2,Finish,Finish);
            Assert.AreEqual(160,Defender().Hp);
            match.Tick(default);
            Assert.AreEqual(0,Defender().Hp);
            Assert.AreEqual(MatchPhase.Playing,S.Phase);
            Wait(MatchController.RiceDurationTicks-MatchController.RiceImpactTick);
            Assert.AreEqual(0,match.FinisherTick);
            Assert.AreEqual(clock,S.RemainingFrames);
            Assert.AreEqual(1,hits.Count);
            Assert.AreEqual(MoveId.Finisher,hits[0].Move);
            Assert.AreEqual(MatchPhase.RoundEnded,S.Phase);
            match.StartRound();
            Assert.AreEqual(0,Attacker().Token);
            Assert.AreEqual(500,Defender().Hp);
        }

        [Test]
        public void CloudeCannotSpendFullMeterOnRice()
        {
            Earn(20,true);
            match.Tick(default,Finish);
            Assert.AreEqual(0,match.FinisherTick);
            Assert.AreEqual(100,S.Rival.Token);
            Wait(180,default,new InputFrame { BreakthroughHeld=true });
            Assert.AreEqual(1,S.Rival.Level);
            Assert.AreEqual(50,S.Rival.Token);
        }

        [Test]
        public void FinisherIgnoresBoostAndGuardAndClearsEnergy()
        {
            Earn(20);
            match.StartLocalMatch(true,false,true);
            match.Tick(Burst);
            Earn(7);
            Assert.Greater(S.Player.BurstTicks,0);
            Assert.AreEqual(100,S.Player.Token);
            double before = S.Rival.Hp;
            match.Tick(default,Guard);
            match.Tick(Finish,Guard);
            Wait(MatchController.RiceDurationTicks-1);
            Assert.AreEqual(166.67,before-S.Rival.Hp,.001);
            Assert.AreEqual(0,S.Player.Token);
            Assert.AreEqual(MatchPhase.Playing,S.Phase);
        }

        [Test]
        public void ReleasedOnlineRulesIgnoreNewSkillInputs()
        {
            match.StartMatch(MatchRules.OnlineDuel);
            match.Tick(Burst,Finish);
            Assert.AreEqual(50,S.Player.Token);
            Assert.AreEqual(0,S.Player.BurstTicks);
            Assert.AreEqual(300,S.Rival.Hp);
            Assert.AreEqual(0,match.FinisherTick);
        }

        [Test]
        public void TutorialChecksRealMovementBlocksCombosEnergyAndFinalWin()
        {
            var guide = new DuelLessons();
            match.EventRaised += e => guide.Contact(e,S);
            void Tick(InputFrame a = default)
            {
                match.Tick(a,guide.Opponent(S));
                guide.Observe(S);
            }
            void Step(int n)
            {
                Assert.IsTrue(guide.Passed,"Lesson " + (n-1));
                guide.Start(n);
                match.StartLocalMatch(true,false,n is 8 or 9);
                for (int i=0;i<45;i++) Tick();
            }
            void Chain(params InputFrame[] moves)
            {
                foreach (var move in moves)
                {
                    int previous = hits.Count;
                    Tick(move);
                    for (int i=0;i<25 && hits.Count==previous;i++) Tick();
                    Assert.AreEqual(previous+1,hits.Count);
                }
            }
            Tick(Left); Tick(Right);
            Tick(new InputFrame { JumpPressed=true });
            for (int i=0;i<54;i++) Tick();
            Tick(new InputFrame { Crouch=true });
            Step(2);
            Chain(Jab,Kick);
            Step(3);
            for(int i=0;i<200;i++) Tick(Guard);
            Step(4);
            var spin = new InputFrame { RoundhousePressed=true };
            Chain(Jab,Kick,spin);
            Step(5);
            Chain(Jab,Jab,Kick,spin);
            Step(6);
            Chain(new InputFrame { HeavyPressed=true },spin);
            Step(7);
            void Fill()
            {
                for (int i=0;i<1200 && S.Player.Token<100;i++)
                    Tick(i%30==0 ? Jab : default);
                Assert.AreEqual(100,S.Player.Token);
            }
            Fill();
            Step(8);
            Tick(Burst);
            Step(9);
            Fill();
            Tick(Finish);
            for(int i=0;i<MatchController.RiceDurationTicks;i++) Tick();
            Step(10);
            for(int i=0;i<2500 && !S.IsRoundOver;i++) Tick(i%22==0 ? Jab : default);
            Assert.IsTrue(guide.Complete);
        }

        [Test]
        public void PressesSurviveSamplingOnlyUntilTaken()
        {
            var input = new LocalDuelInput();
            input.Sample(Burst); input.Sample(Finish); input.Sample(default);
            Assert.IsTrue(input.Take().BurstPressed);
            Assert.IsTrue(input.Take().FinisherPressed);
            Assert.IsFalse(input.Take().FinisherPressed);
        }
    }
}
