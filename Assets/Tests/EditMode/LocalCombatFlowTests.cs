using NUnit.Framework;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat.Tests
{
    public sealed class LocalCombatFlowTests
    {
        readonly MatchController match = new();
        static readonly InputFrame J = new() { NormalPressed = true }, K = new() { KickPressed = true },
            U = new() { HeavyPressed = true }, W = new() { JumpPressed = true },
            H = new() { Guard = true }, Forward = new() { Right = true }, Back = new() { Left = true };
        FighterSnapshot A => match.Snapshot.Player;
        FighterSnapshot B => match.Snapshot.Rival;

        void Start(bool fish = true, bool online = false)
        {
            if (online) match.StartOnlineMatch(fish, !fish);
            else match.StartLocalMatch(fish, !fish);
            for (int i = 0; i < 21; i++) match.Tick(Forward, Back);
            match.Tick(default);
        }

        void Wait(int ticks)
        {
            for (int i = 0; i < ticks; i++) match.Tick(default);
        }

        [TestCase(true, 3)]
        [TestCase(false, 5)]
        [TestCase(true, 8)]
        [TestCase(false, 12)]
        public void FourPunchesKeepTheirOrderAndStopAtFour(bool fish, int spacing)
        {
            Start(fish);
            for (int i = 0; i < 4; i++)
            {
                if (i > 0) Wait(spacing - 1);
                match.Tick(J);
            }
            for (int i = 0; i < 20 && A.ComboHits < 4; i++) match.Tick(default);
            Assert.AreEqual(4, A.ComboHits);
            Assert.AreEqual(3, A.AttackIndex);
            Assert.AreEqual(0, A.CancelFrames);
            Assert.AreEqual(469, B.Hp);
            Assert.AreEqual(20, A.Token);
            match.Tick(J);
            Wait(30);
            Assert.AreEqual(469, B.Hp);
            Assert.AreEqual(Idle, A.State);
        }

        [Test]
        public void HeldGuardClosesNewPunchRoute()
        {
            Start();
            for (int i = 0; i < 15; i++) match.Tick(i % 4 == 0 ? J : default, H);
            Assert.AreEqual(0, A.ComboHits);
            Assert.AreEqual(75, B.Defense);
            Assert.AreEqual(0, A.Token);
        }

        [Test]
        public void OnlineThirdJabUsesExtendedChainAndHitReaction()
        {
            Start(online: true);
            match.Tick(J); Wait(3); match.Tick(J); Wait(4); match.Tick(J); Wait(6);
            Assert.AreEqual(3, A.ComboHits);
            Assert.AreEqual(2, A.AttackIndex);
            Assert.AreEqual(HitReaction.High, B.Reaction);
            Assert.AreEqual(match.Snapshot, match.CaptureOnline().View());
            Assert.AreEqual(2, Strike.Get(MoveId.Normal).HitStopTicks(false));
        }

        [Test]
        public void EarlyChasePressBeforeLaunchIsNotLost()
        {
            Start();
            match.Tick(U); Wait(5); match.Tick(W); match.Tick(J); Wait(2);
            Assert.AreEqual(HitReaction.Launch, B.Reaction);
            match.Tick(default);
            Assert.AreEqual(MoveId.AirPunch, A.Move);
            Wait(4);
            Assert.AreEqual(HitReaction.Air, B.Reaction);
            Assert.AreEqual(2, A.ComboHits);
            match.Tick(K); Wait(5);
            Assert.AreEqual(3, A.ComboHits);
            Assert.AreEqual(HitReaction.Slam, B.Reaction);
            Assert.Greater(B.Y, 0);
            Wait(9);
            Assert.AreEqual(0, B.Y, .0001);
            Wait(3);
            Assert.Greater(B.Y, 0);
            Wait(2);
            Assert.AreEqual(0, A.Y, .0001);
            Wait(12);
            Assert.AreEqual(GettingUp, B.State);
            Wait(14);
            Assert.AreEqual(Idle, B.State);
            Assert.AreEqual(HitReaction.None, B.Reaction);
            Assert.AreEqual(461.6, B.Hp, .001);
        }

        [Test]
        public void KnockdownAtWallReboundsOnlyOnceAndRecovers()
        {
            match.StartMatch(new MatchRules(2.32,3.25,3.25,.76,2.55,initialHp:500,localSkills:true));
            match.Tick(new InputFrame { Crouch = true, KickPressed = true });
            Wait(11);
            Assert.AreEqual(HitReaction.Knockdown, B.Reaction);
            for (int i = 0; i < 22; i++)
            {
                double x = B.X;
                match.Tick(default);
                Assert.LessOrEqual(B.X, x + 1e-6);
                Assert.GreaterOrEqual(B.X - A.X, .7599);
            }
            Assert.Less(B.X, 3.25);
            Wait(8);
            Assert.AreEqual(GettingUp, B.State);
            Wait(10);
            Assert.AreEqual(Idle, B.State);
        }

        [Test]
        public void GroundRecoilDeceleratesAndKeepsTotalPush()
        {
            Start();
            double x = B.X;
            match.Tick(J); Wait(4);
            Assert.AreEqual(HitReaction.High, B.Reaction);
            Wait(1);
            double first = B.X - x;
            Wait(11);
            double before = B.X;
            Wait(1);
            Assert.Greater(first, B.X - before);
            Assert.AreEqual(Strike.Get(MoveId.Normal).Push, B.X - x, .00001);
            Assert.AreEqual(B.Reaction, B.WithPosition(0,0).Reaction);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LauncherAcceptsPunchAndKickJustBeforeImpactWithoutW(bool fish)
        {
            Start(fish);
            match.Tick(U); Wait(5); match.Tick(J); match.Tick(K);
            Wait(7);
            Assert.AreEqual(MoveId.AirPunch, A.Move);
            Assert.AreEqual(2, A.ComboHits);
            Wait(6);
            Assert.AreEqual(3, A.ComboHits);
            Assert.AreEqual(HitReaction.Slam, B.Reaction);
            Wait(10);
            Assert.AreEqual(KnockedDown, B.State);
        }

        [Test]
        public void ThirdHitUppercutAllowsOneMoreHitOnly()
        {
            Start();
            match.Tick(J); Wait(3); match.Tick(J); Wait(4);
            match.Tick(U); Wait(5);
            Assert.AreEqual(3, A.ComboHits);
            Assert.Greater(A.CancelFrames, 0);
            match.Tick(K); Wait(5);
            Assert.AreEqual(4, A.ComboHits);
            Assert.AreEqual(0, A.CancelFrames);
            Assert.AreEqual(HitReaction.Slam, B.Reaction);
        }

        [Test]
        public void LauncherCannotAutoChaseAMissOrBlock()
        {
            match.StartLocalMatch(true,false);
            match.Tick(U); Wait(6); match.Tick(J); Wait(5);
            Assert.AreEqual(0, A.Y);
            Start();
            match.Tick(U, H);
            for (int i=0; i<17; i++) match.Tick(i==7 ? K : default,H);
            Assert.AreEqual(0, A.Y);
            Assert.AreEqual(0, A.ComboHits);
        }

        [Test]
        public void DownAndWakeupProtectBothWaysAndNeverBufferButtons()
        {
            match.StartMatch(new MatchRules(2.4,3.25,3.25,.76,2.55,initialHp:500,
                initialToken:100,localSkills:true));
            match.Tick(new InputFrame { Crouch = true, KickPressed = true });
            Wait(21);
            double hp = B.Hp;
            for (int i = 0; i < 30; i++)
            {
                Assert.AreEqual(i < 12 ? KnockedDown : GettingUp, B.State, "protected tick " + i);
                var mash = new InputFrame { NormalPressed=true, KickPressed=true,
                    BurstPressed=true, JumpPressed=true, Left=true, UltimatePressed=true };
                match.Tick(i == 4 || i == 18 ? J : default, mash);
                Assert.AreEqual(hp, B.Hp);
                Assert.AreEqual(500, A.Hp);
                Assert.AreEqual(0, B.BurstTicks);
                Assert.AreEqual(100, B.Token);
                Assert.AreEqual(MoveId.None, B.Move);
            }
            Assert.AreEqual(Idle, B.State);
            match.Tick(default, J);
            Assert.AreEqual(MoveId.Normal, B.Move);
        }

        [Test]
        public void NormalFourthHitKnocksDownUntilStanding()
        {
            Start();
            for (int i = 1; i <= 31; i++)
                match.Tick(i == 1 || i == 5 || i == 9 || i == 14 ? J : default);
            Assert.AreEqual(KnockedDown, B.State);
            Assert.AreEqual(469, B.Hp);
            Wait(16);
            Assert.AreEqual(GettingUp, B.State);
            Wait(14);
            Assert.AreEqual(Idle, B.State);
        }

        [Test]
        public void OfflineEdgesRetainOrderAcrossAStop()
        {
            var input = new LocalDuelInput();
            input.SampleOffline(U, false);
            input.SampleOffline(W, false);
            input.SampleOffline(J, false);
            input.SampleOffline(K, false);
            Assert.AreEqual(U, input.TakeOffline());
            Assert.AreEqual(W, input.TakeOffline());
            Assert.AreEqual(J, input.TakeOffline());
            Assert.AreEqual(K, input.TakeOffline());
            input.SampleOffline(H, false);
            input.SampleOffline(J, false);
            Assert.AreEqual(H, input.TakeOffline());
            Assert.AreEqual(J, input.TakeOffline());
            input.SampleOffline(K, false, true);
            Assert.AreEqual(default(InputFrame), input.TakeOffline());
        }

        [TestCase(true, 2)]
        [TestCase(false, 4)]
        public void EarliestBufferedPunchAndRepeatedJStillAllowAirKick(bool fish, int press)
        {
            Start(fish);
            match.Tick(U);
            Wait(press - 2);
            match.Tick(J);
            match.Tick(J);
            match.Tick(K);
            Wait(21 - press - 2);
            Assert.AreEqual(MoveId.AirKick, A.Move);
            Assert.AreEqual(3, A.ComboHits);
            Assert.AreEqual(HitReaction.Slam, B.Reaction);
            Assert.AreEqual(461.6, B.Hp, .001);
        }

        [Test]
        public void LastFrameAirPunchMustRecoverBeforeGroundAttack()
        {
            Start();
            match.Tick(W);
            Wait(45);
            match.Tick(J);
            Wait(5);
            Assert.AreEqual(0, A.Y, .001);
            Assert.AreEqual(488, B.Hp);
            Assert.AreEqual(0, A.CancelFrames);
            match.Tick(J);
            Assert.AreEqual(MoveId.AirPunch, A.Move);
            Wait(20);
            Assert.AreEqual(488, B.Hp);
            Assert.AreEqual(Idle, A.State);
        }

        [Test]
        public void HeldGuardBlocksTheFirstVulnerableWakeupTickWithoutParrying()
        {
            match.StartMatch(new MatchRules(2.4, 3.25, 3.25, .76, 2.55, initialHp:500, localSkills:true));
            match.Tick(new InputFrame { Crouch = true, KickPressed = true });
            Wait(46);
            Assert.AreEqual(GettingUp, B.State);
            double hp = B.Hp;
            match.Tick(J, H);
            for (int i = 0; i < 4; i++) match.Tick(default, H);
            Assert.AreEqual(Guard, B.State);
            Assert.AreEqual(hp - .30, B.Hp, .001);
            Assert.AreEqual(75, B.Defense);
        }

        [Test]
        public void BlockingJabPushesAndAcceptsALateCounterOnlyAfterBlockStun()
        {
            Start();
            match.Tick(J, H);
            for (int i = 0; i < 4; i++) match.Tick(default, H);
            double x = B.X;
            match.Tick(default, J);
            Wait(9);
            Assert.AreEqual(Guard, B.State);
            Assert.Greater(B.X, x);
            match.Tick(default, K);
            Assert.AreEqual(Guard, B.State);
            match.Tick(default);
            Assert.AreEqual(MoveId.Kick, B.Move);
        }

        [Test]
        public void HitStopSeparatesGuardLightHeavyAndFinish()
        {
            var light = Strike.Get(MoveId.Normal);
            var heavy = Strike.Get(MoveId.Heavy);
            Assert.AreEqual(2, light.LocalHitStop(CombatEventKind.Hit,1));
            Assert.AreEqual(5, heavy.LocalHitStop(CombatEventKind.Hit,1));
            Assert.AreEqual(6, light.LocalHitStop(CombatEventKind.Hit,4));
            Assert.AreEqual(2, heavy.LocalHitStop(CombatEventKind.Blocked,0));
        }
    }
}
