using System;
using System.Collections.Generic;
using NUnit.Framework;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat.Tests
{
    public sealed class LocalTechniqueTests
    {
        MatchController game;
        readonly List<CombatEvent> hits = new();
        static readonly InputFrame J = new(){ NormalPressed=true }, K = new(){ KickPressed=true },
            U = new(){ HeavyPressed=true }, W = new(){ JumpPressed=true }, H = new(){ Guard=true },
            A = new(){ Left=true }, D = new(){ Right=true };
        FighterSnapshot Me => game.Snapshot.Player;
        FighterSnapshot Them => game.Snapshot.Rival;

        [SetUp]
        public void Begin()
        {
            game = new MatchController();
            hits.Clear();
            game.EventRaised += e => { if(e.Kind == CombatEventKind.Hit) hits.Add(e); };
            game.StartLocalMatch(true,false);
        }

        void Wait(int ticks, InputFrame a=default, InputFrame b=default)
        {
            for (int i=0;i<ticks;i++) game.Tick(a,b);
        }

        [TestCase(true,true)]
        [TestCase(true,false)]
        [TestCase(false,true)]
        [TestCase(false,false)]
        public void DoubleTapUsesFacingAndRespectsWalls(bool guest, bool forward)
        {
            var dir = guest == forward ? A : D;
            void Tap() => game.Tick(guest ? default : dir, guest ? dir : default);
            FighterSnapshot Actor() => guest ? Them : Me;
            Tap(); Wait(4); Tap();
            Assert.AreEqual(forward ? Dash : Backstep,Actor().State);
            Wait(22);
            Assert.That(Math.Abs(Actor().X),forward ? Is.LessThan(.2) : Is.GreaterThan(2));
            Assert.AreEqual(Idle,Actor().State);
            for(int i=0;i<3;i++){ Tap(); Wait(2); Tap(); Wait(23); }
            Assert.LessOrEqual(Math.Abs(Actor().X),3.25);
            Assert.GreaterOrEqual(Them.X-Me.X,.7599);
        }

        [Test]
        public void NoDashFromLongHoldLateTapOrMenu()
        {
            Wait(32,D);
            Assert.AreNotEqual(Dash,Me.State);
            Wait(18); game.Tick(D);
            Assert.AreNotEqual(Dash,Me.State);
            game.Pause();game.Resume();Wait(2);game.Tick(D);
            Assert.AreNotEqual(Dash,Me.State);
        }

        [TestCase(false,MoveId.BodyRush,MoveId.Hammer,MoveId.ShinTap)]
        [TestCase(true,MoveId.Lunge,MoveId.Elbow,MoveId.Sweep)]
        public void CharacterMovesUseRealContacts(bool p2,MoveId forward,MoveId down,MoveId low)
        {
            void Test(InputFrame keys, MoveId expected)
            {
                game.StartLocalMatch(true,false);
                Wait(21,D,A);
                game.Tick(default); // release before a deliberate forward + punch chord
                game.Tick(p2 ? default : keys,p2 ? keys : default);
                Assert.AreEqual(expected,(p2 ? Them : Me).Move);
                int count=hits.Count;
                Wait(40);
                Assert.AreEqual(count+1,hits.Count);
                Assert.AreEqual(expected,hits[count].Move);
                Assert.Greater((p2 ? Them : Me).Token,0);
            }
            Test(new InputFrame {NormalPressed=true,Right=!p2,Left=p2},forward);
            Test(new InputFrame {NormalPressed=true,Crouch=true},down);
            Test(new InputFrame {KickPressed=true,Crouch=true},low);
        }

        [TestCase(true,0)]
        [TestCase(false,4)]
        [TestCase(true,9)]
        public void UppercutJumpPunchKickOneChainAndLand(bool fish,int delay)
        {
            game.StartLocalMatch(fish,!fish);
            Wait(21,D,A);
            game.Tick(U); Wait(9+delay);
            Assert.AreEqual(1,hits.Count);
            game.Tick(W);
            Wait(2);game.Tick(J);Wait(5);
            Assert.AreEqual(MoveId.AirPunch,Me.Move);
            Assert.Greater(Me.Y,0);
            Assert.AreEqual(2,hits.Count);
            game.Tick(K);Wait(6);
            Assert.AreEqual(MoveId.AirKick,Me.Move);
            Assert.AreEqual(3,hits.Count);
            Assert.AreEqual(3,hits[2].ComboHits);
            Assert.Greater(Them.Y,0);
            Wait(60);
            Assert.AreEqual(0,Me.Y+Them.Y,.001);
            Assert.AreEqual(Idle,Me.State);
            Assert.AreEqual(3,hits.Count);
        }

        [Test]
        public void MissAndGuardDoNotOpenLaunchCancel()
        {
            game.Tick(U); Wait(10);game.Tick(W);
            Assert.AreEqual(Attack,Me.State);
            Wait(30);Wait(21,D,A);
            game.Tick(U,H);Wait(10,default,H);game.Tick(W,H);
            Assert.AreEqual(Attack,Me.State);
            Assert.AreEqual(0,Me.Y);
            Assert.AreEqual(0,hits.Count);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void GuardTimingAndManualCounter(bool fish)
        {
            game.StartLocalMatch(!fish,fish);
            Wait(21,D,A);
            game.Tick(J); Wait(2); Wait(2,default,H);
            Assert.AreEqual(Parry,Them.State);
            Assert.AreEqual(500,Them.Hp);
            Assert.AreEqual(100,Them.Defense);
            Assert.AreEqual(HitStun,Me.State);
            Assert.AreEqual(0,Me.Token + Them.Token);
            game.Tick(default,new InputFrame {Guard=true,KickPressed=true});
            Wait(14,default,H);
            Assert.AreEqual(1,hits.Count);
            Assert.AreEqual(FighterId.Rival,hits[0].Source);
            Assert.AreEqual(MoveId.Kick,hits[0].Move);
        }

        [Test]
        public void HeldGuardStillCostsDefenseAndChip()
        {
            Wait(21,D,A);game.Tick(J,H);Wait(4,default,H);
            Assert.AreEqual(Guard,Them.State);
            Assert.AreEqual(75,Them.Defense);
            Assert.AreEqual(499.7,Them.Hp,.001);
        }

        [Test]
        public void BufferedDirectionAndSimultaneousJumpAttackSurviveHitStop()
        {
            var q=new LocalDuelInput();
            q.SampleLocal(new InputFrame {Right=true,NormalPressed=true},false);
            q.SampleLocal(default,false);
            game.Tick(q.TakeLocal());
            Assert.AreEqual(MoveId.BodyRush,Me.Move);
            game.StartLocalMatch(false,true);
            q.SampleLocal(new InputFrame {JumpPressed=true,KickPressed=true},false);
            q.SampleLocal(default,false);
            game.Tick(q.TakeLocal());
            Assert.AreEqual(MoveId.AirKick,Me.Move);
            Assert.Greater(Me.Y,0);
        }

        [Test]
        public void BoostedFourHitAirRouteLeavesHealthAfterSevenSets()
        {
            game.StartMatch(new MatchRules(2.45,3.25,3.25,.76,2.55,initialHp:500,initialToken:100,localSkills:true));
            Wait(180,new InputFrame {BreakthroughHeld=true});
            game.Tick(new InputFrame {BurstPressed=true});
            for(int i=0;i<7;i++)
            {
                game.Tick(new InputFrame {Right=true,NormalPressed=true});
                Wait(8);
                game.Tick(U); Wait(4);
                game.Tick(W); game.Tick(J); Wait(3);
                game.Tick(K); Wait(4);
                Assert.AreEqual(4,Me.ComboHits);
                Assert.AreEqual(4*(i+1),hits.Count);
                Assert.LessOrEqual(hits[hits.Count-1].ComboDamageUnits,7050);
                Assert.Greater(Them.Hp,0);
                Assert.Greater(Me.BurstTicks,0);
                Wait(43);
            }
            Assert.AreEqual(10.14,Them.Hp,.01);
        }

        [Test]
        public void LateKickCannotHitDuringWakeupButANewStringCanStartAfterward()
        {
            Wait(21,D,A);game.Tick(U);Wait(9);game.Tick(W);
            Wait(36);
            Assert.AreEqual(GettingUp,Them.State);
            game.Tick(K);Wait(9);
            Assert.AreEqual(1,hits.Count);
            Wait(12);
            Assert.AreEqual(Idle,Them.State);
            Wait(12,D,A);
            game.Tick(J);Wait(5);
            Assert.AreEqual(2,hits.Count);
            Assert.AreEqual(1,hits[1].ComboHits);
        }

        [Test]
        public void InterruptedDashCannotKeepSliding()
        {
            Wait(21,D,A);game.Tick(A,J);Wait(1);game.Tick(D);Wait(1);game.Tick(D);
            Assert.AreEqual(HitStun,Me.State);
            Wait(17);
            Assert.AreEqual(Idle,Me.State);
            Assert.AreEqual(0,Me.Y);
        }

        [Test]
        public void OnlineTechniquesUseRoomPicksAndParryAwardsNoMeter()
        {
            game.StartOnlineMatch(true,false);
            game.Tick(D); Wait(3); game.Tick(D);
            Assert.AreEqual(Dash,Me.State);
            Wait(21,D,A);
            game.Tick(default);
            game.Tick(new InputFrame{Right=true,NormalPressed=true});
            Assert.AreEqual(MoveId.BodyRush,Me.Move);
            Wait(8);Wait(2,default,H);
            Assert.AreEqual(Parry,Them.State);
            Assert.AreEqual(500,Them.Hp);
            Assert.AreEqual(0,Me.Token);
            Wait(32);game.Tick(W);game.Tick(K);
            Assert.AreEqual(MoveId.AirKick,Me.Move);
            Assert.AreEqual(game.Snapshot,game.CaptureOnline().View());
        }
    }
}
