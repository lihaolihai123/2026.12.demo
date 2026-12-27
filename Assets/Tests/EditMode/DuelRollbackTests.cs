using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class DuelRollbackTests
    {
        static readonly InputFrame Left = new InputFrame { Left = true };
        static readonly InputFrame Right = new InputFrame { Right = true };
        static readonly InputFrame Jab = new InputFrame { NormalPressed = true };
        static readonly InputFrame Guard = new InputFrame { Guard = true };
        static readonly InputFrame Jump = new InputFrame { JumpPressed = true };

        // Only the delivery of authoritative frames is delayed. The reference host runs
        // independently with real input history, receiver queues and per-strike hit stop.
        sealed class Peers
        {
            internal readonly MatchController Host = new MatchController();
            internal readonly DuelRollback Client = new DuelRollback();
            internal readonly List<CombatEvent> Contacts = new List<CombatEvent>();
            internal readonly List<RollbackFrame> Frames = new List<RollbackFrame>();
            readonly List<int> acknowledgements = new List<int>();
            DuelAttackStream hostStream, guestStream;
            DuelInputReceiver hostInput, guestInput;
            int ack, frozen;

            internal Peers(bool close = false)
            {
                Host.StartMatch(MatchRules.OnlineDuel);
                if (close)
                    for (int i = 0; i < 20; i++) Host.Tick(Right, Left);
                Host.EventRaised += e =>
                {
                    if (e.Kind != CombatEventKind.Hit && e.Kind != CombatEventKind.Blocked &&
                        e.Kind != CombatEventKind.GuardBroken && e.Kind != CombatEventKind.Parried) return;
                    Contacts.Add(e);
                    frozen = Math.Max(frozen, DuelRollback.ContactStop(e, Host.FinisherTick));
                };
                Publish();
            }

            void Publish()
            {
                Frames.Add(new RollbackFrame
                {
                    Match = Host.CaptureOnline(), HitStop = frozen,
                    Host = hostInput.Capture(), Guest = guestInput.Capture()
                });
                acknowledgements.Add(ack);
            }

            internal MatchSnapshot Draw(int delivered, InputFrame pending = default, bool blocked = false)
            {
                var preview = guestStream;
                return Client.Reconcile(Frames[delivered], acknowledgements[delivered],
                    pending, preview.Write(pending), blocked);
            }

            static InputFrame Sample(InputFrame input)
            {
                var sample = input.HeldOnly();
                sample.JumpPressed = input.JumpPressed;
                return sample;
            }

            internal void Send(InputFrame guest, InputFrame host = default, bool dropped = false)
            {
                int history = guestStream.Write(guest);
                int sequence = Client.Record(guest, history);
                if (!dropped) ack = sequence;
                var a = hostInput.Read(true, hostStream.Write(host), Sample(host), frozen > 0);
                var b = guestInput.Read(!dropped, history, Sample(guest), frozen > 0);
                DuelRollback.Advance(Host, a, b, ref hostInput, ref guestInput, ref frozen);
                Publish();
            }
        }

        [TestCase(8)]
        [TestCase(16)]
        public void DelayedGuestDashAndAirChainMatchEveryAuthoritativeFrame(int delay)
        {
            var p = new Peers();
            int live = 0;
            for (int t = 1; t <= 130; t++)
            {
                // Release before the forward chord. Advance the script only on
                // live ticks so impact freezes don't shorten the launch buffer.
                InputFrame keys = p.Frames[t - 1].HitStop > 0 ? default : (++live) switch
                {
                    1 or >= 5 and <= 30 => Left,
                    32 => new InputFrame { Left = true, NormalPressed = true },
                    42 => new InputFrame { HeavyPressed = true },
                    46 => Jump,
                    49 => Jab,
                    54 => new InputFrame { KickPressed = true },
                    _ => default
                };
                var predicted = p.Draw(Math.Max(0, t - 1 - delay), keys);
                p.Send(keys);
                Assert.AreEqual(p.Host.Snapshot, predicted, "Tick " + t);
            }
            Assert.AreEqual(4, p.Contacts.Count);
            Assert.AreEqual(MoveId.AirKick, p.Contacts[3].Move);
            Assert.AreEqual(0, p.Client.Corrections);
            Assert.Greater(p.Client.Resimulated, 0);
        }

        [TestCase(2)]
        [TestCase(6)]
        [TestCase(12)]
        [TestCase(20)]
        public void ContinuousMovementAndFullAttackAtDelayedConfirmation(int delay)
        {
            var p = new Peers();
            double start = p.Host.Snapshot.Rival.X;
            for (int t = 1; t <= 118; t++)
            {
                var keys = t <= 24 ? Right : t == 25 ? Jab : t == 48 ? Jump : t == 105 ? Guard : default;
                int delivered = Math.Max(0, t - 1 - delay);
                var predicted = p.Draw(delivered, keys);
                Assert.AreEqual(predicted, p.Draw(delivered, keys), "Extra render advanced simulation");
                if (t <= 24)
                    Assert.AreEqual(start + t * MatchRules.OnlineDuel.MoveSpeed / 60, predicted.Rival.X, 1e-9);
                if (t == 29) Assert.AreEqual(Strike.Get(MoveId.Normal).First, predicted.Rival.ActionFrame);
                if (t == 30) Assert.Greater(predicted.Rival.ActionFrame, Strike.Get(MoveId.Normal).First);
                if (t == 48) Assert.Greater(predicted.Rival.Y, 0);
                if (t == 105) Assert.AreEqual(FighterStateType.Guard, predicted.Rival.State);
                p.Send(keys);
                Assert.AreEqual(p.Host.Snapshot, predicted, "Tick " + t);
            }
            Assert.Greater(p.Client.Rewinds, 0);
            Assert.Greater(p.Client.Resimulated, 0);
            Assert.AreEqual(0, p.Client.Corrections);
            Assert.AreEqual(0, p.Client.Overflows);
        }

        [Test]
        public void LateRemoteGuardReplacesPredictedHitAndReplaysOnlyOutstandingKeys()
        {
            var p = new Peers(true);
            for (int t = 1; t <= 7; t++)
            {
                var keys = t == 1 ? Jab : default;
                p.Draw(0, keys);
                p.Send(keys, Guard);
            }
            Assert.Less(p.Client.Predicted.Player.Hp, p.Host.Snapshot.Player.Hp);
            var corrected = p.Draw(2);
            p.Send(default, Guard);
            Assert.AreEqual(p.Host.Snapshot, corrected);
            Assert.AreEqual(1, p.Client.Corrections);
            // Keys 3 through 6 were already recorded when the previous preview ran.
            // Key 7 was pending and is simulated as a recorded key for the first time.
            Assert.AreEqual(4, p.Client.Resimulated);
            Assert.AreEqual(1, p.Contacts.Count);
            Assert.AreEqual(CombatEventKind.Blocked, p.Contacts[0].Kind);
        }

        [TestCase(2)]
        [TestCase(12)]
        [TestCase(20)]
        public void BufferedChainReplaysAcrossFrozenFramesAndMissingSnapshots(int delay)
        {
            var p = new Peers(true);
            for (int t = 1; t <= 90; t++)
            {
                var keys = new InputFrame
                {
                    NormalPressed = t == 1, KickPressed = t == 6,
                    HeavyPressed = t == 7, UltimatePressed = t == 12
                };
                int delivered = Math.Max(0, t - 1 - delay);
                if (t > 40) delivered -= delivered % 3;
                var predicted = p.Draw(delivered, keys);
                p.Send(keys);
                Assert.AreEqual(p.Host.Snapshot, predicted, "Tick " + t);
            }
            Assert.AreEqual(2, p.Frames[5].HitStop);
            Assert.AreEqual(p.Frames[5].Match.Rival.Frame, p.Frames[6].Match.Rival.Frame);
            Assert.AreNotEqual(0, p.Frames[6].Guest.Queue);
            Assert.AreEqual(4, p.Contacts.Count);
            Assert.AreEqual(4, p.Contacts[3].ComboHits);
            Assert.AreEqual(0, p.Client.Corrections);
        }

        [Test]
        public void LostInputConsumesItsHostTickAndRecoversOneAttackEdge()
        {
            var p = new Peers(true);
            p.Send(default);
            p.Send(Jab, dropped: true);
            Assert.AreEqual(1, p.Frames[2].Guest.Missing);
            for (int t = 3; t <= 32; t++)
            {
                var predicted = p.Draw(t - 1);
                p.Send(default);
                Assert.AreEqual(p.Host.Snapshot, predicted);
            }
            Assert.AreEqual(1, p.Contacts.Count);
            p.Draw(32);
            Assert.AreEqual(0, p.Client.Depth);

            p.Send(Right);
            for (int t = 34; t <= 39; t++) p.Send(Right, dropped: true);
            var stopped = p.Draw(39);
            Assert.AreEqual(0, p.Client.Depth);
            p.Send(default);
            Assert.AreEqual(p.Host.Snapshot, stopped);
        }

        [Test]
        public void ButtonsAreImmediateButCannotBypassMeterWallsOrBodies()
        {
            var p = new Peers();
            Assert.AreEqual(FighterStateType.Crouch, p.Draw(0, new InputFrame { Crouch = true }).Rival.State);
            Assert.AreEqual(FighterStateType.Jump, p.Draw(0, Jump).Rival.State);
            Assert.AreEqual(FighterStateType.Guard, p.Draw(0, Guard).Rival.State);
            var pulse = new InputFrame { UltimatePressed = true };
            Assert.AreEqual(MoveId.None, p.Draw(0, pulse).Rival.Move);
            var ready = p.Frames[0];
            ready.Match.Rival.Token = MatchRules.OnlineDuel.PulseCost;
            p.Client.Reset();
            Assert.AreEqual(MoveId.Ultimate, p.Client.Reconcile(ready, 0, pulse, new DuelAttackStream().Write(pulse)).Rival.Move);
            Assert.AreEqual(0, p.Host.Snapshot.Rival.Token);

            p = new Peers();
            for (int t = 0; t < 48; t++) p.Send(Right);
            Assert.AreEqual(MatchRules.OnlineDuel.ArenaHalfWidth, p.Draw(0, Right).Rival.X);
            p = new Peers(true);
            var contact = p.Draw(0, Left);
            Assert.AreEqual(MatchRules.OnlineDuel.MinSeparation, contact.Rival.X - contact.Player.X, 1e-9);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HistoryOverflowReturnsAuthorityAndDropsStaleInput(bool alreadyDrawn)
        {
            var p = new Peers();
            // Let the short retransmission window expire while the attack is still active.
            for (int i = 0; i < DuelRollback.Capacity; i++)
                p.Send(i == DuelRollback.Capacity - 5 ? Jab : Right);
            if (alreadyDrawn) p.Draw(0);
            p.Send(Right);
            Assert.AreEqual(p.Frames[0].Match.View(), p.Draw(0));
            Assert.AreEqual(1, p.Client.Overflows);
            Assert.AreEqual(MoveId.None, p.Draw(0).Rival.Move);
            var next = p.Draw(p.Client.Sent);
            p.Send(default);
            Assert.AreEqual(p.Host.Snapshot, next);
        }

        [Test]
        public void ConfirmedStunOverridesPredictedMovementAndIsNeverSmoothedAway()
        {
            var p = new Peers(true);
            var filter = new DuelPoseFilter();
            var initial = p.Frames[0].Match.View();
            filter.Apply(initial, MatchRules.StepSeconds);
            var away = p.Frames[0].Match;
            away.Rival.X += .3;
            var filtered = filter.Apply(away.View(), MatchRules.StepSeconds);
            Assert.Greater(filtered.Rival.X, initial.Rival.X);
            Assert.Less(filtered.Rival.X, away.Rival.X);
            for (int i = 0; i < 5; i++) p.Send(default, i == 0 ? Jab : default);
            Assert.AreEqual(FighterStateType.Move, p.Draw(0, Right).Rival.State);
            var corrected = p.Draw(5, Right);
            Assert.AreEqual(FighterStateType.HitStun, corrected.Rival.State);
            Assert.AreEqual(corrected.Rival, filter.Apply(corrected, MatchRules.StepSeconds).Rival);
            p.Send(Right);
            Assert.AreEqual(p.Host.Snapshot, corrected);
        }

        [Test]
        public void LostPressRecoveredOnLastWakeupTickCannotStartAnAttack()
        {
            var p = new Peers();
            var down = p.Host.CaptureOnline();
            down.Rival.State = FighterStateType.GettingUp;
            down.Rival.Frame = 17;
            p.Host.RestoreOnline(down);
            p.Send(Jab, dropped: true);
            p.Send(new InputFrame { KickPressed = true });
            Assert.AreEqual(FighterStateType.Idle, p.Host.Snapshot.Rival.State);
            Assert.AreEqual(0, p.Frames[2].Guest.Queue);
            var predicted = p.Draw(2);
            p.Send(default);
            Assert.AreEqual(p.Host.Snapshot, predicted);
            Assert.AreEqual(MoveId.None, predicted.Rival.Move);
            p.Send(Jab);
            Assert.AreEqual(MoveId.Normal, p.Host.Snapshot.Rival.Move);
        }

        [Test]
        public void MenuInvalidAckAndRoundChangeCannotLeakInput()
        {
            var p = new Peers();
            p.Send(Jab);
            var start = p.Frames[0];
            Assert.AreEqual(start.Match.View(), p.Draw(0, Left, true));
            Assert.AreEqual(0, p.Client.Depth);
            // The input bridge marks the next sample clear after losing focus or opening a menu.
            Assert.AreEqual(MoveId.None, p.Draw(0, new InputFrame { ClearAttackBuffer = true }).Rival.Move);
            Assert.AreEqual(start.Match.View(), p.Client.Reconcile(start, -1, Jump, 0));
            Assert.AreEqual(start.Match.View(), p.Client.Reconcile(start, 2, Jump, 0));
            var end = start;
            end.Match.Phase = MatchPhase.RoundEnded;
            Assert.AreEqual(end.Match.View(), p.Client.Reconcile(end, 1, Jab, 0));
            p.Client.Reset();
            Assert.AreEqual(0, p.Client.Sent);
            Assert.AreEqual(0, p.Client.Depth);
            Assert.AreEqual(0, p.Client.Corrections);
            Assert.AreEqual(0, p.Client.Overflows);
            start.Match.RoundNumber++;
            Assert.AreEqual(MoveId.None, p.Client.Reconcile(start, 0, default, 0).Rival.Move);
            Assert.AreEqual(1, p.Client.Record(default, 0));
        }
    }
}
