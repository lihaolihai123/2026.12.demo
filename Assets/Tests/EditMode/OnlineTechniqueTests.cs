using NUnit.Framework;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat.Tests
{
    public sealed class OnlineTechniqueTests
    {
        static readonly InputFrame Left = new(){Left=true}, Right = new(){Right=true},
            Jab = new(){NormalPressed=true}, Kick = new(){KickPressed=true}, Guard = new(){Guard=true};

        // Replace the replica at every tick so a missing checkpoint field cannot hide in a live instance.
        sealed class Pair
        {
            public readonly MatchController Host = new();
            public Pair(bool guestFish=true)
            {
                Host.StartOnlineMatch(!guestFish,guestFish);
            }

            public void Tick(InputFrame guest=default,InputFrame host=default)
            {
                var replica = new MatchController();
                replica.RestoreOnline(Host.CaptureOnline());
                replica.Tick(host,guest);
                Host.Tick(host,guest);
                var checkpoint = Host.CaptureOnline();
                Assert.AreEqual(checkpoint,replica.CaptureOnline(),"host tick "+Host.Snapshot.Frame);
                Assert.AreEqual(Host.Snapshot, checkpoint.View());
                Assert.AreEqual(Host.Snapshot,replica.Snapshot);
            }

            public void Wait(int frames,InputFrame guest=default, InputFrame host=default)
            {
                for(int i=0;i<frames;i++) Tick(guest,host);
            }
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        [TestCase(false, true)]
        public void RestoreThroughMotionWindupClashAndBothFilms(bool hostWins, bool clash)
        {
            var pair = new Pair(guestFish: false);
            var game = pair.Host;
            var opening = game.CaptureOnline();
            opening.Player.Token = opening.Rival.Token = MatchRules.MaxEnergy;
            game.RestoreOnline(opening);
            int hits = 0;
            game.EventRaised += e =>
            {
                if (e.Kind != CombatEventKind.Hit) return;
                Assert.AreEqual(MoveId.Finisher, e.Move);
                Assert.AreEqual(hostWins ? FighterId.Player : FighterId.Rival, e.Source);
                hits++;
            };

            // Offset the guest's sweep so one player is already charging on rollback.
            int delay = clash ? 4 : 0;
            for (int tick = 0; tick <= FinisherCommand.DirectionCount + delay; tick++)
            {
                pair.Tick(guest: !hostWins || clash ? FinisherCommand.Perform(tick - delay, -1, false, 1) : default,
                    host: hostWins || clash ? FinisherCommand.Perform(tick, 1, true, 1) : default);
                var view = game.CaptureOnline();
                Assert.AreEqual(game.PlayerCommand, view.PlayerCommand);
                Assert.AreEqual(game.RivalCommand, view.RivalCommand);
                Assert.AreEqual(game.ChargeTick, view.ChargeTick);
                Assert.AreEqual(game.ChargingPlayer, view.ChargingPlayer);
            }
            if (clash)
            {
                Assert.AreEqual(1, game.ClashTick);
                Assert.AreEqual(0, game.Snapshot.Player.Token + game.Snapshot.Rival.Token);
                int clock = game.Snapshot.RemainingFrames;
                int target = MatchController.ClashTargetTick;
                for (int tick = 1; tick <= MatchController.ClashDuration; tick++)
                {
                    pair.Tick(guest: tick == target - (hostWins ? 7 : 0) ? Jab : default,
                        host: tick == target - (hostWins ? 0 : 7) ? Jab : default);
                    var view = game.CaptureOnline();
                    Assert.AreEqual(game.ClashTick, view.ClashTick);
                    Assert.AreEqual(game.PlayerError, view.PlayerError);
                    Assert.AreEqual(game.RivalError, view.RivalError);
                }
                Assert.AreEqual(hostWins ? 1 : 2, game.CaptureOnline().ClashWinner);
                Assert.AreEqual(clock, game.Snapshot.RemainingFrames);
            }
            else
            {
                Assert.AreEqual(1, game.ChargeTick);
                Assert.AreEqual(hostWins, game.ChargingPlayer);
                pair.Wait(MatchController.ChargeDuration - 1);
            }

            int impact = hostWins ? MatchController.RiceImpactTick : MatchController.BookImpactTick;
            int duration = hostWins ? MatchController.RiceDurationTicks : MatchController.BookDurationTicks;
            int filmClock = game.Snapshot.RemainingFrames;
            for (int tick = 1; tick < duration; tick++)
            {
                var view = game.CaptureOnline();
                Assert.AreEqual(tick, view.FinisherTick);
                Assert.AreEqual(hostWins, view.PlayerCasting);
                Assert.AreEqual(!hostWins, view.BookCasting);
                Assert.AreEqual(tick < impact ? 0 : 1, hits);
                pair.Tick();
            }
            Assert.AreEqual(0, game.FinisherTick);
            Assert.AreEqual(1, hits);
            Assert.AreEqual(filmClock, game.Snapshot.RemainingFrames);
            Assert.AreEqual(hostWins ? 500 : 333.33, game.Snapshot.Player.Hp, .001);
            Assert.AreEqual(hostWins ? 333.33 : 500, game.Snapshot.Rival.Hp, .001);
        }

        [Test]
        public void DeviceChangeDiscardsOldMotionButAcceptsFirstNewDirection()
        {
            var pair = new Pair(guestFish: false);
            var open = pair.Host.CaptureOnline();
            open.Player.Token = MatchRules.MaxEnergy;
            pair.Host.RestoreOnline(open);
            pair.Tick(host: new InputFrame { Crouch = true });
            var confirm = new InputFrame { Right = true, FinisherPressed = true, ClearAttackBuffer = true };
            pair.Tick(host: confirm);
            Assert.AreEqual(0, pair.Host.ChargeTick);
            pair.Tick(host: new InputFrame { Crouch = true, ClearAttackBuffer = true });
            Assert.AreEqual(1, pair.Host.PlayerCommand);
            confirm.ClearAttackBuffer = false;
            pair.Tick(host: confirm);
            Assert.AreEqual(1, pair.Host.ChargeTick);
        }

        [Test]
        public void BlockedFinisherRetainsCasterAndReasonUntilExpiry()
        {
            var pair = new Pair(guestFish: false);
            var open = pair.Host.CaptureOnline();
            open.Player.Token = MatchRules.MaxEnergy;
            pair.Host.RestoreOnline(open);
            for (int tick = 0; tick <= FinisherCommand.DirectionCount; tick++)
                pair.Tick(host: FinisherCommand.Perform(tick, 1, true, 1));
            // Restore the final visible frame on a fresh replica. A guard
            // pressed only on the release tick must still stop the film.
            pair.Wait(MatchController.ChargeDuration - 2);
            var winding = pair.Host.CaptureOnline();
            Assert.AreEqual(26, winding.ChargeTick);
            Assert.AreEqual(0, winding.FinisherTick);
            Assert.IsTrue(winding.ChargingPlayer);
            pair.Tick(Guard);
            var blocked = pair.Host.CaptureOnline();
            Assert.AreEqual(FinisherStop.Blocked, blocked.StoppedBy);
            Assert.IsTrue(blocked.StoppedPlayer);
            Assert.AreEqual(0, blocked.FinisherTick);
            Assert.AreEqual(466.67, blocked.Snapshot.Rival.Hp, .001);
            pair.Wait(55);
            Assert.AreEqual(FinisherStop.None, pair.Host.StoppedBy);
        }

        [Test]
        public void WideStageLimitsSurviveRestoreAndNewRound()
        {
            var pair = new Pair();
            pair.Host.SetOnlineArena(10, 5.38);
            pair.Wait(200, Right, Right);
            Assert.AreEqual(10, pair.Host.Snapshot.Rival.X, 1e-6);
            pair.Wait(180, Right, Left);
            var state = pair.Host.CaptureOnline();
            Assert.AreEqual(5.38, state.Rival.X - state.Player.X, 1e-6);
            state.RemainingFrames = 1;
            state.Player.HpUnits--;
            pair.Host.RestoreOnline(state);
            pair.Tick();
            pair.Host.StartRound();
            var next = pair.Host.CaptureOnline();
            Assert.AreEqual(10, next.ArenaHalfWidth);
            Assert.AreEqual(5.38, next.MaxSeparation);
        }

        [TestCase(true,MoveId.BodyRush)]
        [TestCase(false,MoveId.Lunge)]
        public void RollbackAcrossDashDirectionalsJumpAndLanding(bool fish,MoveId opener)
        {
            var p = new Pair(fish);
            p.Tick(Left);p.Wait(3);p.Tick(Left);
            Assert.AreEqual(Dash,p.Host.Snapshot.Rival.State);
            p.Wait(25,Left);
            p.Tick(); // Release before the deliberate forward + punch chord.
            p.Tick(new InputFrame {Left=true,NormalPressed=true});
            Assert.AreEqual(opener,p.Host.Snapshot.Rival.Move);
            p.Wait(LocalAttackTiming.For(opener).Start-1);
            p.Tick(new InputFrame {HeavyPressed=true});
            p.Wait(3);
            p.Tick(new InputFrame {JumpPressed=true}); // buffer before launch connects
            p.Wait(2);
            p.Tick(Jab);p.Wait(4);p.Tick(Kick);p.Wait(5);
            var s=p.Host.Snapshot;
            Assert.AreEqual(4,s.Rival.ComboHits);
            Assert.AreEqual(MoveId.AirKick,s.Rival.Move);
            Assert.Greater(s.Rival.Y,0);
            Assert.AreEqual(500-(15+14.45+8.4+8.8),s.Player.Hp,.001);
            Assert.AreEqual(HitReaction.Slam,s.Player.Reaction);
            p.Wait(60);
            Assert.AreEqual(0,p.Host.Snapshot.Rival.Y);
            Assert.AreEqual(Idle,p.Host.Snapshot.Rival.State);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PreciseGuardRetainsCounterDuringReplay(bool fish)
        {
            var p=new Pair(fish);
            p.Wait(21,Left,Right);
            p.Tick(default,Jab);p.Wait(2);p.Wait(2,Guard);
            Assert.AreEqual(Parry,p.Host.Snapshot.Rival.State);
            Assert.AreEqual(0,p.Host.Snapshot.Player.Token);
            Assert.AreEqual(100,p.Host.Snapshot.Rival.Defense);
            p.Tick(new InputFrame {Guard=true,KickPressed=true});
            p.Wait(13,Guard);
            Assert.AreEqual(486,p.Host.Snapshot.Player.Hp);
            Assert.AreEqual(500,p.Host.Snapshot.Rival.Hp);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LostAndReorderedPacketsPreserveCommandDuringFreeze(bool jump)
        {
            var send = new DuelAttackStream();
            var receive = new DuelInputReceiver();
            var keys = new InputFrame {Left=true,Crouch=!jump,JumpPressed=jump,NormalPressed=true};
            int lost = send.Write(keys);
            receive.Read(false,0,default,true);
            int repeat=send.Write(Kick);
            receive.Read(true,repeat,Right,true);
            var replay=new DuelInputReceiver();
            replay.Restore(receive.Capture());
            Assert.AreEqual(keys,replay.Read(true,repeat,Right,false));
            Assert.AreEqual(Kick,replay.Read(true,lost,Right,false));
            Assert.AreEqual(Right,replay.Read(true,repeat,Right,false));
        }

        [Test]
        public void CounterAndGuardSurviveAllFiveHitStopTicks()
        {
            var send=new DuelAttackStream();
            var receive=new DuelInputReceiver();
            receive.Read(true,send.Write(Guard),Guard,false);
            var counter=new InputFrame {Guard=true,NormalPressed=true};
            for(int i=0;i<5;i++)
            {
                receive.Read(true,send.Write(i==1?counter:Guard),Guard,true);
                var state=receive.Capture();
                receive=default;
                receive.Restore(state);
            }
            Assert.AreEqual(counter,receive.Read(true,send.Write(Guard),Guard,false));
            Assert.AreEqual(Guard,receive.Read(true,send.Write(Guard),Guard,false));
        }

        [Test]
        public void MissingInputResetDoesNotFinishAnEarlierDash()
        {
            var p = new Pair();
            p.Tick(Left);
            p.Tick(new InputFrame { ClearAttackBuffer = true });
            p.Tick(Left);
            Assert.AreEqual(Move, p.Host.Snapshot.Rival.State);
        }

        [Test]
        public void RoundTransitionRetainsMirrorPicksAndClearsPreviousTap()
        {
            var p=new Pair();
            p.Host.StartOnlineMatch(true,true);
            p.Tick(Left,Right);
            var checkpoint=p.Host.CaptureOnline();
            checkpoint.RemainingFrames=1;
            checkpoint.Rival.HpUnits--;
            p.Host.RestoreOnline(checkpoint);
            p.Host.TickHitStop();
            p.Host.StartRound();
            p.Tick(Left,Right);
            Assert.AreEqual(Move,p.Host.Snapshot.Rival.State);
            var down=new InputFrame {Crouch=true,NormalPressed=true};
            p.Tick(down,down);
            Assert.AreEqual(MoveId.Hammer,p.Host.Snapshot.Player.Move);
            Assert.AreEqual(MoveId.Hammer,p.Host.Snapshot.Rival.Move);
        }
    }
}
