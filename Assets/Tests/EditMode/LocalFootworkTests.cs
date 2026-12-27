using NUnit.Framework;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat.Tests
{
    public sealed class LocalFootworkTests
    {
        MatchController game;
        static readonly InputFrame Right = new() { Right = true }, Left = new() { Left = true },
            J = new() { NormalPressed = true }, K = new() { KickPressed = true },
            W = new() { JumpPressed = true }, H = new() { Guard = true },
            ForwardPunch = new() { Right = true, NormalPressed = true };
        FighterSnapshot Me => game.Snapshot.Player;

        [SetUp]
        public void Start()
        {
            game = new MatchController();
            game.StartLocalMatch(true, false);
        }

        void Wait(int frames, InputFrame p1 = default, InputFrame p2 = default)
        {
            for (int i = 0; i < frames; i++) game.Tick(p1, p2);
        }

        [TestCase(0, MoveId.BodyRush, MoveId.Lunge)]
        [TestCase(3, MoveId.BodyRush, MoveId.Lunge)]
        [TestCase(4, MoveId.Normal, MoveId.Normal)]
        [TestCase(21, MoveId.Normal, MoveId.Normal)]
        public void WalkAndTapHaveSeparateCommandsForBothPlayers(int lead, MoveId fish, MoveId cloud)
        {
            Wait(lead, Right, Left);
            game.Tick(ForwardPunch, new InputFrame { Left = true, NormalPressed = true });
            Assert.AreEqual(fish, Me.Move);
            Assert.AreEqual(cloud, game.Snapshot.Rival.Move);
        }

        [Test]
        public void WalkPunchCarriesASmallStepThenPlantsAndReturnsToWalk()
        {
            Wait(10, Right);
            double x = Me.X;
            game.Tick(ForwardPunch);
            Assert.Greater(Me.X, x);
            Wait(2, Right);
            Assert.AreEqual(x + .09, Me.X, .00001);
            Wait(13, Right);
            Assert.AreEqual(x + .09, Me.X, .00001);
            game.Tick(Right);
            Assert.AreEqual(Move, Me.State);
            Assert.Greater(Me.X, x + .09);
            game.Tick(default);
            Assert.AreEqual(Idle, Me.State);
        }

        [Test]
        public void OverlappingReversalUsesLastDirectionAndRetreatNeverGuards()
        {
            game.Tick(Right);
            double x = Me.X;
            var both = new InputFrame { Left = true, Right = true };
            Wait(2, both);
            Assert.Less(Me.X, x);
            Assert.AreEqual(-1, Me.Direction);
            game.Tick(Left);
            Assert.AreEqual(Move, Me.State);
            Start();
            Wait(20, Right, Left);
            game.Tick(Left, J);
            Wait(4, Left);
            Assert.AreEqual(HitStun, Me.State);
            Assert.AreEqual(490, Me.Hp);
        }

        void DashStart()
        {
            game.Tick(Right);
            Wait(2);
            game.Tick(Right);
            Assert.AreEqual(Dash, Me.State);
        }

        [Test]
        public void DashKeepsEarlyKickAndRespectsCommitment()
        {
            DashStart();
            game.Tick(K);
            Wait(5);
            Assert.AreEqual(Dash, Me.State);
            game.Tick(default);
            Assert.AreEqual(MoveId.Kick, Me.Move);
        }

        [Test]
        public void EarlyDashJumpKeepsItsDirectionAfterRelease()
        {
            DashStart();
            game.Tick(new InputFrame { Right = true, JumpPressed = true });
            Wait(6);
            Assert.AreEqual(Jump, Me.State);
            double x = Me.X;
            Wait(5, Left);
            Assert.Greater(Me.X, x);
            Wait(47);
            Assert.AreEqual(0, Me.Y);
        }

        [Test]
        public void GuardAndPauseCancelQueuedDashAttacks()
        {
            DashStart();
            game.Tick(J);
            Wait(6, H);
            Assert.AreEqual(Guard, Me.State);
            Start();
            DashStart();
            game.Tick(K);
            game.Pause();
            game.Resume();
            Wait(16);
            Assert.AreEqual(Idle, Me.State);
        }

        [Test]
        public void ReverseBrakesOnFirstCancellableDashFrame()
        {
            DashStart();
            Wait(6);
            double x = Me.X;
            game.Tick(Left);
            Assert.AreEqual(Move, Me.State);
            Assert.Less(Me.X, x);
        }

        [TestCase(11, Idle)]
        [TestCase(12, Jump)]
        [TestCase(16, Jump)]
        public void JumpBufferOnlyCoversLastFiveFramesOfWhiff(int press, FighterStateType expected)
        {
            game.Tick(J);
            Wait(press - 2);
            game.Tick(W);
            Wait(16 - press);
            Assert.AreEqual(Attack, Me.State);
            game.Tick(default);
            Assert.AreEqual(expected, Me.State);
        }

        [Test]
        public void BufferedCrouchingPunchUsesDirectionAtPress()
        {
            game.Tick(J);
            Wait(12);
            game.Tick(new InputFrame { Crouch = true, NormalPressed = true });
            Wait(3);
            Assert.AreEqual(MoveId.Hammer, Me.Move);
        }

        [Test]
        public void ShortJumpDirectionSurvivesRendersButDoesNotStick()
        {
            var keys = new LocalDuelInput();
            keys.SampleOffline(new InputFrame { Right = true, JumpPressed = true }, false);
            keys.SampleOffline(default, false);
            var jump = keys.TakeOffline();
            Assert.IsTrue(jump.JumpPressed && jump.Right);
            Assert.AreEqual(default(InputFrame), keys.TakeOffline());
        }

        [Test]
        public void CrossingOverReversesForwardCommandWithoutReversingWorldKeys()
        {
            Wait(21, Right, Left);
            game.Tick(new InputFrame { Right = true, JumpPressed = true });
            Wait(54);
            Assert.Greater(Me.X, game.Snapshot.Rival.X);
            Assert.AreEqual(-1, Me.Facing);
            game.Tick(new InputFrame { Left = true, NormalPressed = true });
            Assert.AreEqual(MoveId.BodyRush, Me.Move);
        }

        [Test]
        public void MovingJabKeepsAllFourHitsWithForwardHeld()
        {
            Wait(21, Right, Left);
            game.Tick(ForwardPunch);
            Wait(2, Right);
            game.Tick(ForwardPunch);
            Wait(2, Right);
            game.Tick(new InputFrame { Right = true, KickPressed = true });
            Wait(4, Right);
            game.Tick(new InputFrame { Right = true, RoundhousePressed = true });
            Wait(10, Right);
            Assert.AreEqual(4, Me.ComboHits);
            Assert.AreEqual(MoveId.Roundhouse, Me.Move);
        }

        [Test]
        public void OnlineWalkKeepsForwardSpeedAndDoesNotBecomeADashAttackAfterRestore()
        {
            game.StartOnlineMatch(true, false);
            double x = Me.X;
            Wait(10, Right);
            Assert.AreEqual(x + 10 * MatchRules.OnlineDuel.MoveSpeed * 1.2 / 60, Me.X, .00001);
            var checkpoint = game.CaptureOnline();
            game = new MatchController();
            game.RestoreOnline(checkpoint);
            game.Tick(ForwardPunch);
            Assert.AreEqual(MoveId.Normal, Me.Move);
        }
    }
}
