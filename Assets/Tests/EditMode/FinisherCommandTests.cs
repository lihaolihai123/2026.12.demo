using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class FinisherCommandTests
    {
        static readonly InputFrame Down = new() { Crouch = true };
        static readonly InputFrame Right = new() { Right = true };
        static readonly InputFrame Left = new() { Left = true };
        static readonly InputFrame Confirm = new() { FinisherPressed = true };
        static readonly InputFrame RightConfirm = new() { Right = true, FinisherPressed = true };

        [TestCase(true, 1, true)]
        [TestCase(true, -1, false)]
        [TestCase(false, 1, false)]
        [TestCase(false, -1, true)]
        public void OneQuarterCircleIsRelativeToTheFighter(bool fish, int facing, bool right)
        {
            var command = new FinisherCommand();
            var side = right ? Right : Left;
            var diagonal = side;
            diagonal.Crouch = true;
            var path = new[] { Down, diagonal, side };
            for (int i = 0; i < path.Length; i++)
            {
                Assert.IsFalse(command.Sample(path[i], facing, fish, i));
                Assert.AreEqual(i + 1, command.Progress);
            }
            Assert.IsTrue(command.Sample(Confirm, facing, fish, 3));
            Assert.AreEqual(0, command.Progress);
            Assert.IsFalse(command.Sample(Confirm, facing, fish, 4));
        }

        [TestCase(true, true)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(false, false)]
        public void DownThenTheCorrectSideCanConfirmEvenWhileStillCrouching(bool fish, bool crouch)
        {
            var command = new FinisherCommand();
            var finish = new InputFrame { Crouch = crouch, Right = fish, Left = !fish, FinisherPressed = true };
            Assert.IsFalse(command.Sample(finish, 1, fish, 0));
            Assert.IsFalse(command.Sample(Down, 1, fish, 1));
            Assert.IsTrue(command.Sample(finish, 1, fish, 2));
            Assert.IsFalse(command.Sample(finish, 1, fish, 3));
            command.Sample(Down, 1, fish, 4);
            Assert.IsFalse(command.Sample(finish, 1, !fish, 5));
            command.Sample(Down, 1, !fish, 6);
            Assert.IsFalse(command.Sample(finish, 1, !fish, 7));
        }

        [Test]
        public void KeyboardCanSkipDiagonalsAndBufferDuringNormalAttacks()
        {
            var command = new FinisherCommand();
            var path = new[] {
                Down, new InputFrame { NormalPressed = true }, Right,
                new InputFrame { Right = true, Crouch = true }, Down, new InputFrame { KickPressed = true }
            };
            for (int i = 0; i < path.Length; i++) Assert.IsFalse(command.Sample(path[i], 1, true, i));
            Assert.AreEqual(1, command.Progress);
            Assert.IsTrue(command.Sample(RightConfirm, 1, true, path.Length));
        }

        [Test]
        public void HoldingOneMotionConfirmsOnceAndMashingDoesNotRepeatIt()
        {
            var command = new FinisherCommand();
            Assert.IsFalse(command.Sample(Confirm, 1, true, 0));
            for (int i = 1; i <= 12; i++) command.Sample(Down, 1, true, i);
            Assert.AreEqual(1, command.Progress);
            for (int i = 13; i <= 26; i++) command.Sample(Right, 1, true, i);
            Assert.AreEqual(3, command.Progress);
            Assert.IsTrue(command.Sample(RightConfirm, 1, true, 27));
            Assert.AreEqual(0, command.Progress);
            for (int i = 28; i < 40; i++) Assert.IsFalse(command.Sample(RightConfirm, 1, true, i));
        }

        [Test]
        public void WrongDirectionJumpGuardAndTurningInvalidateTheMotion()
        {
            var invalid = new[] {
                Left, new InputFrame { Left = true, Right = true }, new InputFrame { JumpPressed = true },
                new InputFrame { Guard = true }, new InputFrame { ClearAttackBuffer = true }
            };
            foreach (var keys in invalid)
            {
                var command = new FinisherCommand();
                command.Sample(Down, 1, true, 0);
                command.Sample(Right, 1, true, 1);
                command.Sample(keys, 1, true, 2);
                Assert.AreEqual(0, command.Progress);
                Assert.IsFalse(command.Sample(RightConfirm, 1, true, 3));
                command.Sample(Down, 1, true, 4);
                Assert.IsTrue(command.Sample(RightConfirm, 1, true, 5));
            }

            var turned = new FinisherCommand();
            turned.Sample(Down, 1, true, 0);
            turned.Sample(Right, 1, true, 1);
            turned.Sample(default, -1, true, 2);
            Assert.AreEqual(0, turned.Progress);
            var leftConfirm = new InputFrame { Left = true, FinisherPressed = true };
            Assert.IsFalse(turned.Sample(leftConfirm, -1, true, 3));
            turned.Sample(Down, -1, true, 4);
            Assert.IsTrue(turned.Sample(leftConfirm, -1, true, 5));
        }

        [TestCase(47, 47, true)]
        [TestCase(48, 48, false)]
        [TestCase(4, 16, true)]
        [TestCase(4, 17, false)]
        [TestCase(45, 48, false)]
        public void ConfirmationRespectsBothBattleTickLimits(int end, int confirm, bool expected)
        {
            var command = new FinisherCommand();
            command.Sample(Down, 1, true, 0);
            if (end < confirm) command.Sample(Right, 1, true, end);
            Assert.AreEqual(expected, command.Sample(end == confirm ? RightConfirm : Confirm, 1, true, confirm));
        }

        [TestCase(47, true)]
        [TestCase(48, false)]
        public void HoldingFinalBackKeepsBookReadyWithinTheOriginalWindow(int confirm, bool expected)
        {
            var command = new FinisherCommand();
            command.Sample(Down, 1, false, 0);
            command.Sample(Left, 1, false, 1);
            command.Sample(Down, 1, false, 2);
            for (int i = 3; i < confirm - 1; i++) command.Sample(Left, 1, false, i);
            command.Sample(default, 1, false, confirm - 1);
            var backConfirm = new InputFrame { Left = true, FinisherPressed = true };
            Assert.AreEqual(expected, command.Sample(backConfirm, 1, false, confirm));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SeveralRendersBeforeOneTickKeepTheWholeMotionAndOnlyOneButton(bool releaseFirst)
        {
            var input = new LocalDuelInput();
            var diagonal = new InputFrame { Crouch = true, Right = true };
            foreach (var keys in new[] { Down, diagonal, Right, Down, diagonal })
                input.SampleOffline(keys, false);
            if (releaseFirst)
            {
                input.SampleOffline(Right, false);
                input.SampleOffline(default, false);
            }
            input.SampleOffline(releaseFirst ? Confirm : RightConfirm, false);
            input.SampleOffline(default, false);

            var command = new FinisherCommand();
            for (int i = 0; i < 6; i++)
            {
                var step = input.TakeOffline();
                Assert.AreEqual(i == 5, step.FinisherPressed);
                Assert.AreEqual(i == 5, command.Sample(step, 1, true, i));
            }
            Assert.AreEqual(default(InputFrame), input.TakeOffline());
            Assert.AreEqual(default(InputFrame), input.TakeOffline());
        }

        [Test]
        public void ConfirmationCapturesHeldDirectionEvenWhenReleasedBeforeSimulation()
        {
            var input = new LocalDuelInput();
            input.SampleOffline(Right, false);
            Assert.AreEqual(Right, input.TakeOffline());
            input.SampleOffline(RightConfirm, false);
            input.SampleOffline(default, false);
            Assert.AreEqual(RightConfirm, input.TakeOffline());
            Assert.AreEqual(default(InputFrame), input.TakeOffline());
        }

        [Test]
        public void PendingMovementDoesNotDelayNormalAttacksOrSurviveKnockdown()
        {
            var input = new LocalDuelInput();
            input.SampleOffline(Left, false);
            input.SampleOffline(Right, false);
            Assert.AreEqual(Right, input.TakeOffline());
            input.SampleOffline(Down, false);
            input.SampleOffline(Right, false);
            var punch = new InputFrame { NormalPressed = true, Crouch = true };
            input.SampleOffline(punch, false);
            input.SampleOffline(default, false);
            Assert.AreEqual(punch, input.TakeOffline());
            Assert.AreEqual(default(InputFrame), input.TakeOffline());
            input.SampleOffline(Down, false);
            input.SampleOffline(RightConfirm, false);
            input.SampleOffline(default, false, onFloor: true);
            Assert.AreEqual(default(InputFrame), input.TakeOffline());
        }
    }
}
