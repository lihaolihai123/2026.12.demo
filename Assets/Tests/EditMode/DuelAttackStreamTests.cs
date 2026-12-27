using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class DuelAttackStreamTests
    {
        [TestCase(true, 1)]
        [TestCase(true, -1)]
        [TestCase(false, 1)]
        [TestCase(false, -1)]
        public void FastMotionSurvivesLostDownAndFrozenCheckpoint(bool fish, int facing)
        {
            bool right = fish == (facing == 1);
            var down = new InputFrame { Crouch = true };
            var confirm = new InputFrame { Left = !right, Right = right, FinisherPressed = true };
            var local = new LocalDuelInput();
            local.SampleOffline(down, true);
            local.SampleOffline(confirm, true);
            local.SampleOffline(default, true);
            var send = new DuelAttackStream();
            var receive = new DuelInputReceiver();
            send.Write(local.TakeOffline());
            receive.Read(false, 0, default, true);
            var next = local.TakeOffline();
            int history = send.Write(next);
            receive.Read(true, history, next.HeldOnly(), true);
            var replay = new DuelInputReceiver();
            replay.Restore(receive.Capture());

            var command = new FinisherCommand();
            var first = replay.Read(true, send.Write(default), default, false);
            var second = replay.Read(true, send.Write(default), default, false);
            Assert.AreEqual(down, first);
            Assert.AreEqual(confirm, second);
            Assert.IsFalse(command.Sample(first, facing, fish, 1));
            Assert.IsTrue(command.Sample(second, facing, fish, 2));
            Assert.AreEqual(default(InputFrame), replay.Read(true, send.Write(default), default, false));
        }

        [Test]
        public void FourEdgesRetainOrderAndJumpDirectionAfterRestore()
        {
            var edges = new[]
            {
                new InputFrame { HeavyPressed = true },
                new InputFrame { JumpPressed = true, Left = true },
                new InputFrame { BurstPressed = true },
                new InputFrame { Right = true, KickPressed = true }
            };
            var send = new DuelAttackStream();
            var receive = new DuelInputReceiver();
            foreach (var edge in edges)
                receive.Read(true, send.Write(edge), edge.HeldOnly(), true);
            var replay = new DuelInputReceiver();
            replay.Restore(receive.Capture());
            foreach (var edge in edges)
                Assert.AreEqual(edge, replay.Read(true, send.Write(default), default, false));
        }

        [Test]
        public void PhaseTransitionDiscardsQueuedAndRepeatedJabsButAcceptsFreshPress()
        {
            var send = new DuelAttackStream();
            var receive = new DuelInputReceiver();
            var jab = new InputFrame { NormalPressed = true };
            int prior = send.Write(jab);
            receive.Read(true, prior, default, true);
            receive.ClearPending();
            Assert.AreEqual(default(InputFrame), receive.Read(true, prior, default, false));
            jab.ClearAttackBuffer = true;
            int clash = send.Write(jab);
            Assert.AreEqual(jab, receive.Read(true, clash, default, false));
            receive.ClearPending();
            Assert.AreEqual(default(InputFrame), receive.Read(true, clash, default, false));
        }

        [Test]
        public void SwitchingDeviceCanStartANewMotionOnTheClearTick()
        {
            var send = new DuelAttackStream();
            var receive = new DuelInputReceiver();
            var down = new InputFrame { ClearAttackBuffer = true, Crouch = true };
            var confirm = new InputFrame { Right = true, FinisherPressed = true };
            var command = new FinisherCommand();
            var start = receive.Read(true, send.Write(down), down.HeldOnly(), false);
            Assert.IsFalse(command.Sample(start, 1, true, 1));
            var end = receive.Read(true, send.Write(confirm), confirm.HeldOnly(), false);
            Assert.IsTrue(command.Sample(end, 1, true, 2));
        }
    }
}
