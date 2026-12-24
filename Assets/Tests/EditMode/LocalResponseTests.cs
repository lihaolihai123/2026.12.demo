using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class LocalResponseTests
    {
        readonly MatchController game = new();
        FighterSnapshot Player => game.Snapshot.Player;
        static readonly InputFrame Jab = new() { NormalPressed = true };
        static readonly InputFrame Kick = new() { KickPressed = true };
        static readonly InputFrame Guard = new() { Guard = true };

        [SetUp]
        public void Begin() => Start(.8);

        void Start(double gap) =>
            game.StartMatch(new MatchRules(-gap/2, gap/2, localAttackTiming:true));

        void Until(int frame, InputFrame opponent = default)
        {
            for (int i = game.Snapshot.Frame; i < frame; ++i) game.Tick(default, opponent);
        }

        [TestCase(MoveId.Normal, 5, 16)]
        [TestCase(MoveId.Kick, 8, 23)]
        [TestCase(MoveId.Heavy, 10, 26)]
        [TestCase(MoveId.Roundhouse, 14, 35)]
        [TestCase(MoveId.Ultimate, 10, 30)]
        public void FirstContactAndWhiffDuration(MoveId id, int contact, int miss)
        {
            var press = new InputFrame {
                NormalPressed = id == MoveId.Normal, KickPressed = id == MoveId.Kick,
                HeavyPressed = id == MoveId.Heavy, RoundhousePressed = id == MoveId.Roundhouse,
                UltimatePressed = id == MoveId.Ultimate
            };
            game.Tick(press, default);
            Assert.AreEqual(id, Player.Move);
            Until(contact - 1);
            Assert.AreEqual(300, game.Snapshot.Rival.Hp);
            game.Tick(default, default);
            Assert.AreEqual(Strike.Get(id).First, Player.ActionFrame);
            Assert.AreEqual(300 - Strike.Get(id).Damage, game.Snapshot.Rival.Hp);
            Until(70);
            Assert.AreEqual(300 - Strike.Get(id).Damage, game.Snapshot.Rival.Hp);

            Start(3);
            game.Tick(press, default);
            Until(miss);
            Assert.AreEqual(Strike.Get(id).Frames, Player.ActionFrame);
            game.Tick(default, default);
            Assert.AreEqual(MoveId.None, Player.Move);
        }

        [Test]
        public void RapidJJKIRespectsPressOrder()
        {
            game.Tick(Jab, default);
            Until(2);
            game.Tick(Jab, default);
            Until(4);
            game.Tick(Kick, default);
            Until(9);
            game.Tick(new InputFrame { RoundhousePressed = true }, Guard);
            Until(21, Guard);
            Assert.AreEqual(4, Player.ComboHits);
            Assert.AreEqual(230.30, game.Snapshot.Rival.Hp, .001);
            Assert.AreEqual(0, Player.CancelFrames);
        }

        [TestCase(10, MoveId.None)]
        [TestCase(11, MoveId.Kick)]
        [TestCase(16, MoveId.Kick)]
        public void OnlyLastSixWhiffFramesQueueANewAttack(int when, MoveId expected)
        {
            Start(3);
            game.Tick(Jab, default);
            Until(when - 1);
            game.Tick(Kick, default);
            Until(16);
            Assert.AreEqual(MoveId.Normal, Player.Move);
            Until(17);
            Assert.AreEqual(expected, Player.Move);
            Assert.AreEqual(0, Player.ComboHits);
        }

        [Test]
        public void FinisherDiscardsEarlyPresses()
        {
            game.Tick(new InputFrame {RoundhousePressed=true}, default);
            Until(5);
            game.Tick(Jab, default);
            Until(15);
            Assert.AreEqual(MoveId.Roundhouse, Player.Move);
            Until(45);
            Assert.AreEqual(MoveId.None, Player.Move);
        }

        [TestCase(2, MoveId.Heavy)]
        [TestCase(3, MoveId.Ultimate)]
        public void PreHitBufferExpiresAfterEightFrames(int when, MoveId expected)
        {
            // Walk into range on tick 11, one tick after the heavy becomes active.
            Start(1.155);
            game.Tick(new InputFrame { HeavyPressed = true }, default);
            Until(when - 1);
            game.Tick(new InputFrame { UltimatePressed = true }, default);
            Until(10);
            game.Tick(default, new InputFrame { Left = true });
            Assert.AreEqual(1, Player.ComboHits);
            Until(12);
            Assert.AreEqual(expected, Player.Move);
        }

        [Test]
        public void MultipleRendersDuringHitStopPreserveOrderAndLatestDirection()
        {
            var input = new LocalDuelInput();
            input.Sample(Jab);
            input.Sample(default);
            input.Sample(Kick);
            input.Sample(new InputFrame {Right = true});
            var first = input.Take();
            Assert.IsTrue(first.NormalPressed && !first.KickPressed && first.Right);
            var second = input.Take();
            Assert.IsTrue(!second.NormalPressed && second.KickPressed && second.Right);
            Assert.AreEqual(new InputFrame {Right = true}, input.Take());
            input.Sample(Jab);
            input.Sample(Guard);
            Assert.AreEqual(Guard, input.Take());
        }

        [Test]
        public void QueuedAttackAfterFinisherStartsFreshAndCanBeBlocked()
        {
            game.Tick(new InputFrame { RoundhousePressed = true }, default);
            Until(35);
            game.Tick(Jab, Guard);
            Until(41, Guard);
            Assert.AreEqual(MoveId.Roundhouse, Player.Move);
            Until(42, Guard);
            Assert.AreEqual(MoveId.Normal, Player.Move);
            Assert.AreEqual(0, Player.ComboHits);
            Assert.AreEqual(FighterStateType.HitStun, game.Snapshot.Rival.State);
            Until(46, Guard);
            Assert.AreEqual(FighterStateType.Guard, game.Snapshot.Rival.State);
        }

        [Test]
        public void PauseGuardBlockAndTradeDiscardEarlyPresses()
        {
            for (int i = 0; i < 4; ++i)
            {
                Start(.8);
                game.Tick(Jab, i == 3 ? Jab : default);
                game.Tick(Kick, default);
                if (i == 0) { game.Pause(); game.Resume(); }
                game.Tick(i == 1 ? Guard : default, default);
                Until(23, i == 2 ? Guard : default);
                Assert.AreEqual(MoveId.None, Player.Move);
                Assert.AreEqual(0, Player.ComboHits);
            }
        }
    }
}
