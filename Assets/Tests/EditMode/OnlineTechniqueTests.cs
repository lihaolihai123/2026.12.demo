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
                Assert.AreEqual(Host.CaptureOnline(),replica.CaptureOnline(),"host tick "+Host.Snapshot.Frame);
                Assert.AreEqual(Host.Snapshot,replica.Snapshot);
            }

            public void Wait(int frames,InputFrame guest=default, InputFrame host=default)
            {
                for(int i=0;i<frames;i++) Tick(guest,host);
            }
        }

        [TestCase(true,MoveId.BodyRush)]
        [TestCase(false,MoveId.Lunge)]
        public void RollbackAcrossDashDirectionalsJumpAndLanding(bool fish,MoveId opener)
        {
            var p = new Pair(fish);
            p.Tick(Left);p.Wait(3);p.Tick(Left);
            Assert.AreEqual(Dash,p.Host.Snapshot.Rival.State);
            p.Wait(25,Left);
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
            Assert.AreEqual(300-(15+25.5+8.4+8.8),s.Player.Hp,.001);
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
            Assert.AreEqual(50,p.Host.Snapshot.Player.Token);
            Assert.AreEqual(100,p.Host.Snapshot.Rival.Defense);
            p.Tick(new InputFrame {Guard=true,KickPressed=true});
            p.Wait(13,Guard);
            Assert.AreEqual(276,p.Host.Snapshot.Player.Hp);
            Assert.AreEqual(300,p.Host.Snapshot.Rival.Hp);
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
