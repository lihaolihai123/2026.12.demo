using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class OnlineResponseTests
    {
        static readonly InputFrame Jab = new() { NormalPressed = true };
        static readonly InputFrame Kick = new() { KickPressed = true };
        static readonly InputFrame Guard = new() { Guard = true };

        [TestCase(MoveId.Normal, 5, 2)]
        [TestCase(MoveId.Kick, 8, 3)]
        [TestCase(MoveId.Heavy, 10, 5)]
        [TestCase(MoveId.Roundhouse, 14, 6)]
        [TestCase(MoveId.Ultimate, 10, 6)]
        public void BothPlayersUseSharedTiming(MoveId id, int start, int stop)
        {
            Assert.IsTrue(MatchRules.OnlineDuel.LocalAttackTiming);
            Assert.AreEqual(2, Strike.Get(id).HitStopTicks(true));
            Assert.AreEqual(stop, Strike.Get(id).HitStopTicks(false));
            var attack = new InputFrame {
                NormalPressed = id == MoveId.Normal, KickPressed = id == MoveId.Kick,
                HeavyPressed = id == MoveId.Heavy, RoundhousePressed = id == MoveId.Roundhouse,
                UltimatePressed = id == MoveId.Ultimate
            };
            foreach (bool guest in new[] {false, true})
            {
                var game = new MatchController();
                game.StartMatch(MatchRules.OnlineDuel);
                if (id == MoveId.Ultimate)
                {
                    var state = game.CaptureOnline();
                    state.Player.Token = state.Rival.Token = MatchRules.OnlineDuel.PulseCost;
                    game.RestoreOnline(state);
                }
                for (int i = 0; i < 20; i++)
                    game.Tick(new InputFrame { Right = true }, new InputFrame { Left = true });
                var sender = new DuelAttackStream();
                var receiver = new DuelInputReceiver();
                for (int i = 1; i <= start; i++)
                {
                    var history = sender.Write(i == 1 ? attack : default);
                    var input = receiver.Read(true, history, default, false);
                    game.Tick(guest ? default : input, guest ? input : default);
                    var hp = guest ? game.Snapshot.Player.Hp : game.Snapshot.Rival.Hp;
                    Assert.AreEqual(500 - (i == start ? Strike.Get(id).DamageFor(MatchRules.LocalDuel) : 0), hp);
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LostPacketAndHitStopKeepTwoPressesInOrder(bool sameButton)
        {
            var sender = new DuelAttackStream();
            var receiver = new DuelInputReceiver();
            int first = sender.Write(Jab);
            receiver.Read(false, 0, default, true);
            int next = sender.Write(sameButton ? Jab : Kick);
            Assert.AreEqual(default(InputFrame), receiver.Read(true, next, default, true));
            Assert.AreEqual(Jab, receiver.Read(true, next, default, false));
            Assert.AreEqual(sameButton ? Jab : Kick, receiver.Read(true, first, default, false));
            Assert.AreEqual(default(InputFrame), receiver.Read(true, next, default, false));
        }

        [Test]
        public void ShortLossKeepsMovementWithoutRepeatingAndLongLossExpiresAttack()
        {
            var sender = new DuelAttackStream();
            var receiver = new DuelInputReceiver();
            var held = new InputFrame { Right = true };
            Assert.IsTrue(receiver.Read(true, sender.Write(Jab), held, false).NormalPressed);
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(held, receiver.Read(false, 0, default, false));
            var lost = receiver.Read(false, 0, default, false);
            Assert.IsFalse(lost.Right);
            Assert.IsTrue(lost.ClearAttackBuffer);
            sender.Write(Kick);
            int history = 0;
            for (int i = 0; i < 4; i++) history = sender.Write(default);
            Assert.AreEqual(default(InputFrame), receiver.Read(true, history, default, false));
        }

        [Test]
        public void GuardAndFocusLossCancelDuringFreeze()
        {
            foreach (var cancel in new[] { Guard, new InputFrame { ClearAttackBuffer = true } })
            {
                var sender = new DuelAttackStream();
                var receiver = new DuelInputReceiver();
                receiver.Read(true, sender.Write(Jab), default, true);
                receiver.Read(true, sender.Write(cancel), cancel.HeldOnly(), true);
                var result = receiver.Read(true, sender.Write(default), default, false);
                Assert.IsTrue(result.ClearAttackBuffer);
                Assert.IsFalse(result.NormalPressed);
            }
        }
    }
}
