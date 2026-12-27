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

        // World-space input edges. Fish rolls toward its opponent and Cloude rolls away.
        // With Fish on the left and Cloude on the right both players roll to the right.
        static InputFrame Motion(int tick, bool right = true) => tick switch
        {
            0 or 3 => new InputFrame { Crouch = true },
            1 or 4 => new InputFrame { Crouch = true, Right = right, Left = !right },
            2 or 5 => right ? Right : Left,
            6 => Finish,
            _ => default
        };

        void Command(bool rival = false, bool book = false)
        {
            for (int i = 0; i <= 6; i++)
            {
                var input = Motion(i, right: rival == book);
                match.Tick(rival ? default : input, rival ? input : default);
            }
        }

        DuelLessons Lesson(int step)
        {
            var guide = new DuelLessons();
            guide.Start(step);
            match.StartLesson(guide);
            return guide;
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

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void FullMotionStartsOneCinematicAfterTheVulnerableWindup(bool book, bool rival)
        {
            bool fishLeft = book == rival;
            match.StartLocalMatch(fishLeft,!fishLeft);
            FighterSnapshot Attacker() => rival ? S.Rival : S.Player;
            FighterSnapshot Defender() => rival ? S.Player : S.Rival;
            Earn(19,rival);
            Command(rival,book);
            Assert.AreEqual(0,match.ChargeTick);
            Assert.AreEqual(0,match.FinisherTick);
            Assert.AreEqual(95,Attacker().Token);

            // Leave 160 HP for a lethal Rice, 300 HP for a nonlethal Book.
            Earn(book ? 1 : 15,rival);
            hits.Clear();
            double before = Defender().Hp;
            Assert.AreEqual(book ? 300 : 160,before);
            Assert.AreEqual(100,Attacker().Token);
            Command(rival,book);
            Assert.AreEqual(0,Attacker().Token);
            Assert.AreEqual(1,match.ChargeTick);
            Assert.AreEqual(!rival,match.ChargingPlayer);
            int clock = S.RemainingFrames;
            Assert.AreEqual(27, MatchController.ChargeDuration);
            Wait(MatchController.ChargeDuration - 2);
            Assert.AreEqual(MatchController.ChargeDuration - 1,match.ChargeTick);
            Assert.AreEqual(0,match.FinisherTick);
            match.Tick(default);
            Assert.AreEqual(clock-(MatchController.ChargeDuration - 1),S.RemainingFrames);
            Assert.AreEqual(0,match.ChargeTick);
            Assert.AreEqual(1,match.FinisherTick);
            Assert.AreEqual(book,match.BookCasting);
            Assert.AreEqual(!rival,match.PlayerCasting);

            clock = S.RemainingFrames;
            int impact = book ? MatchController.BookImpactTick : MatchController.RiceImpactTick;
            int duration = book ? MatchController.BookDurationTicks : MatchController.RiceDurationTicks;
            match.Pause();
            Wait(20);
            Assert.AreEqual(1,match.FinisherTick);
            match.Resume();
            Wait(impact-2,Finish,Finish);
            Assert.AreEqual(before,Defender().Hp);
            match.Tick(default);
            Assert.AreEqual(Math.Min(before,166.67),before-Defender().Hp,.001);
            Assert.AreEqual(MatchPhase.Playing,S.Phase);
            Wait(duration-impact);
            Assert.AreEqual(0,match.FinisherTick);
            Assert.AreEqual(clock,S.RemainingFrames);
            Assert.AreEqual(1,hits.Count);
            Assert.AreEqual(MoveId.Finisher,hits[0].Move);
            Assert.AreEqual(rival ? FighterId.Rival : FighterId.Player,hits[0].Source);
            Assert.AreEqual(book ? MatchPhase.Playing : MatchPhase.RoundEnded,S.Phase);
            if (book) return;
            match.StartRound();
            Assert.AreEqual(0,Attacker().Token);
            Assert.AreEqual(500,Defender().Hp);
        }

        [TestCase(1)]
        [TestCase(MatchController.BookImpactTick)]
        public void InterruptedBookPresentationStillSettlesOneHit(int interruptedAt)
        {
            match.StartLocalMatch(false,false);
            Earn(20);
            hits.Clear();
            Command(book:true);
            Wait(MatchController.ChargeDuration-1);
            Assert.IsTrue(match.BookCasting);
            Wait(interruptedAt-1);
            match.CompleteFinisher();
            match.CompleteFinisher();
            Assert.AreEqual(0,match.FinisherTick);
            Assert.AreEqual(1,hits.Count);
            Assert.AreEqual(MatchPhase.Playing,S.Phase);
        }

        [Test]
        public void CloudeCanStillChooseBreakthroughAtFullMeter()
        {
            Earn(20,true);
            Wait(180,default,new InputFrame { BreakthroughHeld=true });
            Assert.AreEqual(1,S.Rival.Level);
            Assert.AreEqual(50,S.Rival.Token);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BoostDoesNotScaleFinisherAndGuardTakesOneFifthWithoutFilm(bool guard)
        {
            Lesson(8);
            match.Tick(Burst);
            Earn(7);
            Assert.Greater(S.Player.BurstTicks,0);
            Assert.AreEqual(100,S.Player.Token);
            hits.Clear();
            int blocks = 0;
            match.EventRaised += e =>
            {
                if (e.Kind == CombatEventKind.Blocked && e.Move == MoveId.Finisher) blocks++;
            };
            double before = S.Rival.Hp;
            Command();
            Wait(MatchController.ChargeDuration-1,default,guard ? Guard : default);
            Assert.AreEqual(guard ? 0 : 1,match.FinisherTick);
            match.CompleteFinisher();
            Assert.AreEqual(guard ? 33.33 : 166.67,before-S.Rival.Hp,.001);
            Assert.AreEqual(guard ? 1 : 0,blocks);
            Assert.AreEqual(guard ? 0 : 1,hits.Count);
            Assert.AreEqual(0,S.Player.Token);
            Assert.AreEqual(MatchPhase.Playing,S.Phase);
        }

        [Test]
        public void IncompleteWrongOrExpiredCommandsPreserveFullMeter()
        {
            Lesson(12);
            void Reject()
            {
                match.Tick(Finish,Finish);
                Assert.AreEqual(0,match.ChargeTick);
                Assert.AreEqual(0,match.ClashTick);
                Assert.AreEqual(0,match.FinisherTick);
                Assert.AreEqual(100,S.Player.Token);
                Assert.AreEqual(100,S.Rival.Token);
            }
            Reject();
            match.Tick(Motion(0),Motion(0));
            Reject();
            for (int i = 0; i < 6; i++) match.Tick(Motion(i,false),Motion(i,false));
            Reject();
            for (int i = 0; i < 6; i++) match.Tick(Motion(i),Motion(i));
            Wait(12); // Confirm on the thirteenth tick after the final direction.
            Reject();
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BufferedFinisherRequiresThePrecedingKickToConnect(bool close)
        {
            Lesson(9);
            if (close) Wait(25,Right,Left);
            for (int i = 0; i <= 6; i++)
            {
                var input = Motion(i);
                input.KickPressed = i == 5;
                match.Tick(input);
            }
            Assert.AreEqual(0,match.ChargeTick);
            Wait(7);
            Assert.AreEqual(close ? 1 : 0,hits.Count);
            Assert.AreEqual(close ? 1 : 0,match.ChargeTick);
            Assert.AreEqual(close ? 0 : 100,S.Player.Token);
            Wait(MatchController.ChargeDuration - 1);
            Assert.AreEqual(close ? 1 : 0,match.FinisherTick);
        }

        [Test]
        public void JabLandingOnLastStartupTickInterruptsAndSpendsMeter()
        {
            Lesson(9);
            Wait(25,Right,Left);
            Command();
            Wait(MatchController.ChargeDuration - 6);
            match.Tick(default,Jab);
            Wait(3);
            Assert.AreEqual(MatchController.ChargeDuration - 1,match.ChargeTick);
            match.Tick(default);
            Assert.AreEqual(0,match.ChargeTick);
            Assert.AreEqual(0,match.FinisherTick);
            Assert.AreEqual(FinisherStop.Interrupted, match.StoppedBy);
            Assert.AreEqual(0,S.Player.Token);
            Assert.AreEqual(490,S.Player.Hp);
            Assert.AreEqual(500,S.Rival.Hp);
            Assert.AreEqual(1,hits.Count);
            Assert.AreEqual(MoveId.Normal,hits[0].Move);
        }

        [TestCase(6,true)]
        [TestCase(7,false)]
        public void FinishChecksReachAtReleaseAndWhiffLeavesRecovery(int retreat, bool connects)
        {
            Lesson(9);
            Wait(retreat,Left,Right);
            Command();
            Assert.AreEqual(1,match.ChargeTick);
            Assert.AreEqual(connects,S.Rival.X-S.Player.X <= 2.8);
            Wait(MatchController.ChargeDuration-1);
            Assert.AreEqual(connects ? 1 : 0,match.FinisherTick);
            Assert.AreEqual(0,S.Player.Token);
            if (connects) return;
            Assert.AreEqual(FighterStateType.Attack,S.Player.State);
            Wait(30);
            Assert.AreEqual(FighterStateType.Idle,S.Player.State);
            Assert.AreEqual(500,S.Rival.Hp);
            Assert.IsEmpty(hits);
        }

        [TestCase(false, 6)]
        [TestCase(true, 6)]
        [TestCase(false, 12)]
        [TestCase(true, 12)]
        public void BookCanReachFromStartingPositionsEvenAtSlowTempo(bool rival, int hold)
        {
            Lesson(rival ? 12 : 10);
            for (int i = 0; i <= FinisherCommand.DirectionCount * hold; i++)
            {
                var keys = FinisherCommand.Perform(i, rival ? -1 : 1, false, hold);
                match.Tick(rival ? default : keys, rival ? keys : default);
            }
            if (hold == 12) Assert.Greater(S.Rival.X - S.Player.X, MatchController.FinisherReach);
            Wait(MatchController.ChargeDuration - 1);
            Assert.IsTrue(match.BookCasting);
            Assert.AreEqual(!rival, match.PlayerCasting);
            Assert.AreEqual(FinisherStop.None, match.StoppedBy);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissedAndBlockedBookRecoverWithoutPlayingPulse(bool guard)
        {
            Lesson(10);
            if (!guard) Wait(18, default, Right);
            Command(book: true);
            Wait(MatchController.ChargeDuration - 1, default, guard ? Guard : default);
            Assert.AreEqual(guard ? FinisherStop.Blocked : FinisherStop.OutOfReach, match.StoppedBy);
            Assert.AreEqual(0, match.FinisherTick);
            Assert.AreEqual(MoveId.Finisher, S.Player.Move);
            Assert.Greater(S.Player.ActionFrame, Strike.Get(MoveId.Finisher).Last);
            for (int i = 0; i < 30; i++)
            {
                match.Tick(default);
                Assert.AreNotEqual(MoveId.Ultimate, S.Player.Move);
            }
            Assert.AreEqual(FighterStateType.Idle, S.Player.State);
            Assert.AreEqual(guard ? 466.67 : 500, S.Rival.Hp, .001);
            Assert.IsEmpty(hits);
        }

        void BothCommand(int delay)
        {
            Lesson(12);
            for (int i = 0; i <= 6+delay; i++) match.Tick(Motion(i),Motion(i-delay));
        }

        [TestCase(9,true)]
        [TestCase(10,false)]
        public void SecondCommandHasNineTicksToClash(int delay, bool clashes)
        {
            BothCommand(delay);
            Assert.AreEqual(clashes ? 1 : 0,match.ClashTick);
            Assert.AreEqual(0,S.Player.Token);
            Assert.AreEqual(clashes ? 0 : 100,S.Rival.Token);
            if (clashes) return;
            Assert.AreEqual(1 + delay, match.ChargeTick);
            Wait(MatchController.ChargeDuration - 1 - delay);
            Assert.AreEqual(1,match.FinisherTick);
            Assert.IsTrue(match.PlayerCasting);
        }

        void ResolveClash(int? a, int? b)
        {
            BothCommand(0);
            Assert.AreEqual(1,match.ClashTick);
            Assert.AreEqual(0,S.Player.Token + S.Rival.Token);
            int clock = S.RemainingFrames;
            for (int i = 1; i <= MatchController.ClashDuration; i++)
                match.Tick(i == MatchController.ClashTargetTick+a ? Jab : default,
                    i == MatchController.ClashTargetTick+b ? Jab : default);
            Assert.AreEqual(0,match.ClashTick);
            Assert.AreEqual(clock,S.RemainingFrames);
        }

        [TestCase(0,-7,1)]
        [TestCase(-7,0,2)]
        [TestCase(-10,11,1)]
        [TestCase(-11,10,2)]
        public void ClashPlaysAndDamagesOnlyForWinningSeat(int a, int b, int winner)
        {
            ResolveClash(a,b);
            Assert.AreEqual(winner,match.ClashWinner);
            Assert.AreEqual(1,match.FinisherTick);
            Assert.AreEqual(winner == 1,match.PlayerCasting);
            Assert.AreEqual(winner == 2,match.BookCasting);
            Assert.IsEmpty(hits);
            match.CompleteFinisher();
            Assert.AreEqual(1,hits.Count);
            Assert.AreEqual(MoveId.Finisher,hits[0].Move);
            Assert.AreEqual(winner == 1 ? FighterId.Player : FighterId.Rival,hits[0].Source);
            Assert.AreEqual(winner == 1 ? 500 : 333.33,S.Player.Hp,.001);
            Assert.AreEqual(winner == 2 ? 500 : 333.33,S.Rival.Hp,.001);
        }

        [TestCase(0,0,true)]
        [TestCase(-2,3,true)]
        [TestCase(-11,11,false)]
        [TestCase(null,null,false)]
        public void ClashTieCostsThirtyEachButDoubleMissOnlyRepels(int? a, int? b, bool trade)
        {
            ResolveClash(a,b);
            Assert.AreEqual(0,match.ClashWinner);
            Assert.AreEqual(0,match.FinisherTick);
            Assert.AreEqual(trade ? 2 : 0,hits.Count);
            Assert.AreEqual(trade ? 470 : 500,S.Player.Hp);
            Assert.AreEqual(S.Player.Hp,S.Rival.Hp);
            Assert.AreEqual(0,S.Player.Token + S.Rival.Token);
            double before = S.Rival.X-S.Player.X;
            Wait(10);
            Assert.Greater(S.Rival.X-S.Player.X,before);
        }

        [Test]
        public void FirstPunchLocksClashErrorEvenIfRepeatedOnTarget()
        {
            BothCommand(0);
            Wait(MatchController.ClashTargetTick-11);
            match.Tick(Jab);
            Wait(9);
            Assert.AreEqual(MatchController.ClashTargetTick,match.ClashTick);
            match.Tick(Jab,Jab);
            Assert.AreEqual(10,match.PlayerError);
            Assert.AreEqual(0,match.RivalError);
            Wait(MatchController.ClashDuration-MatchController.ClashTargetTick);
            Assert.AreEqual(2,match.ClashWinner);
            Assert.IsTrue(match.BookCasting);
        }

        [Test]
        public void OnlineBurstNeedsEarnedMeterAndSurvivesRestore()
        {
            match.StartMatch(MatchRules.OnlineDuel);
            match.Tick(Burst,Finish);
            Assert.AreEqual(0,S.Player.Token);
            Assert.AreEqual(0,S.Player.BurstTicks);
            Assert.AreEqual(500,S.Rival.Hp);
            Assert.AreEqual(0,match.FinisherTick);
            Earn(10);
            Assert.AreEqual(MatchRules.BurstCost, S.Player.Token);
            match.Tick(Burst);
            var checkpoint = match.CaptureOnline();
            var replay = new MatchController();
            replay.RestoreOnline(checkpoint);
            Assert.AreEqual(0, replay.Snapshot.Player.Token);
            Assert.AreEqual(MatchRules.BurstDuration, replay.Snapshot.Player.BurstTicks);
            Assert.AreEqual(MatchRules.BurstCooldown, replay.Snapshot.Player.BurstCooldownTicks);
            Assert.AreEqual(S, checkpoint.View());
            for (int i = 0; i < 40; i++)
            {
                var attack = i == 0 ? Kick : default;
                match.Tick(attack);
                replay.Tick(attack);
                Assert.AreEqual(match.CaptureOnline(), replay.CaptureOnline());
                Assert.AreEqual(S, replay.CaptureOnline().View());
            }
        }

        [Test]
        public void TutorialChecksAllThirteenPracticeGoalsIncludingBothFilmsGuardAndClash()
        {
            Assert.AreEqual(13,DuelLessons.Last);
            var guide = Lesson(1);
            match.EventRaised += e => guide.Contact(e,S);
            void Tick(InputFrame a = default) => guide.Tick(match,a);
            void Step(int n)
            {
                Assert.IsTrue(guide.Passed,"Lesson " + (n-1));
                guide.Start(n);
                match.StartLesson(guide);
                Assert.AreEqual(n == 7 ? 80 : n is >= 8 and <= 12 ? 100 : 0,S.Player.Token);
                Assert.AreEqual(n is 11 or 12 ? 100 : 0,S.Rival.Token);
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
            for (int i=0;i<120;i++) Tick(i%30==0 ? Jab : default);
            Assert.AreEqual(100,S.Player.Token);
            Step(8);
            Tick(Burst);
            for (int n=9;n<=10;n++)
            {
                Step(n);
                Tick(Finish);
                Assert.IsFalse(guide.Passed);
                for (int i=0;i<=3;i++) Tick(FinisherCommand.Perform(i,1,n==9,1));
                for (int i=1;i<MatchController.ChargeDuration;i++) Tick();
                Assert.IsTrue(match.PlayerCasting);
                Assert.AreEqual(n==10,match.BookCasting);
                Assert.IsFalse(guide.Passed);
                match.CompleteFinisher();
            }
            Step(11);
            for (int i=0;i<90+MatchController.ChargeDuration && !guide.Passed;i++) Tick(match.ChargeTick > 0 ? Guard : default);
            Assert.AreEqual(466.67,S.Player.Hp,.001);
            Step(12);
            for (int i=0;i<=3;i++) Tick(FinisherCommand.Perform(i,1,true,1));
            Assert.AreEqual(1,match.ClashTick);
            for (int i=0;i<MatchController.ClashDuration;i++)
                Tick(match.ClashTick == MatchController.ClashTargetTick ? Jab : default);
            Assert.AreEqual(7,match.RivalError);
            Assert.AreEqual(1,match.ClashWinner);
            Assert.IsTrue(match.PlayerCasting);
            match.CompleteFinisher();
            Step(13);
            for(int i=0;i<2500 && !S.IsRoundOver;i++) Tick(i%22==0 ? Jab : default);
            Assert.IsTrue(guide.Complete);
        }

        [TestCase(null,2)]
        [TestCase(7,0)]
        public void TutorialClashRequiresVictoryEvenWhenBothFightersDealDamage(int? offset, int winner)
        {
            var guide = Lesson(12);
            match.EventRaised += e => guide.Contact(e,S);
            for (int i=0;i<=6;i++) guide.Tick(match,Motion(i));
            for (int i=0;i<MatchController.ClashDuration;i++)
                guide.Tick(match,match.ClashTick == MatchController.ClashTargetTick+offset ? Jab : default);
            Assert.AreEqual(winner,match.ClashWinner);
            match.CompleteFinisher();
            guide.Tick(match,default);
            Assert.IsFalse(guide.Passed);
            Assert.IsTrue(guide.Retry);
        }

        [Test]
        public void DemonstrationsDriveRealInputsAndResetBeforePractice()
        {
            var guide = new DuelLessons();
            match.EventRaised += e => guide.Contact(e,S);
            for (int step=1;step<=DuelLessons.Last;step++)
            {
                string label = "Lesson " + step;
                guide.Start(step,demonstrate:true);
                match.StartLesson(guide);
                hits.Clear();
                if (step == 7) Assert.AreEqual(90,S.Player.Token);
                for (int tick=0;tick<1200 && !guide.DemoFinished;tick++) guide.Tick(match,default);
                Assert.IsTrue(guide.DemoFinished,label);
                Assert.IsFalse(guide.Passed,label);
                if (step == 3) Assert.AreEqual(25,S.Player.Defense);
                if (step is 4 or 5 or 6)
                {
                    int count = step == 6 ? 2 : step-1;
                    Assert.AreEqual(count,hits.Count,label);
                    Assert.AreEqual(count,hits[count-1].ComboHits,label);
                }
                if (step == 7) Assert.AreEqual(100,S.Player.Token);
                if (step == 8) Assert.Greater(S.Player.BurstTicks,0);
                if (step is 9 or 10 or 12)
                {
                    Assert.AreEqual(1,hits.Count,label);
                    Assert.AreEqual(MoveId.Finisher,hits[0].Move);
                    Assert.AreEqual(FighterId.Player,hits[0].Source);
                }
                if (step == 11) Assert.AreEqual(466.67,S.Player.Hp,.001);
                guide.Start(step);
                match.StartLesson(guide);
                Assert.IsFalse(guide.Demonstrating);
                Assert.IsFalse(guide.Passed);
                Assert.AreEqual(0,S.Frame);
                Assert.AreEqual(500,S.Player.Hp);
                Assert.AreEqual(500,S.Rival.Hp);
            }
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
