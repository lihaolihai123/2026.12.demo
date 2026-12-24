using System.Linq;
using Cd.Duel;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cd.Combat.Tests
{
    public class BattleMotionTests
    {
        static readonly MoveId[] Moves = { MoveId.Normal, MoveId.Kick, MoveId.Heavy, MoveId.Roundhouse, MoveId.Ultimate,
            MoveId.BodyRush, MoveId.Lunge, MoveId.Hammer, MoveId.Elbow, MoveId.Sweep, MoveId.ShinTap,
            MoveId.AirPunch, MoveId.AirKick };

        [Test]
        public void ContactStaysAtAuthoredAccentThroughRetiming()
        {
            foreach (var move in Moves)
            {
                var strike = Strike.Get(move);
                const float peak = .34f;
                Assert.AreEqual(0, FighterMotion.AttackPhase(move, 1, peak));
                Assert.AreEqual(peak, FighterMotion.AttackPhase(move, strike.First, peak), 1e-5f);
                Assert.AreEqual(1, FighterMotion.AttackPhase(move, strike.Frames, peak), 1e-5f);
                float previous = 0;
                for (float t=1; t<=strike.Frames; t+=.25f)
                {
                    float sample = FighterMotion.AttackPhase(move, t, peak);
                    Assert.GreaterOrEqual(sample, previous);
                    previous = sample;
                }
            }
        }

        [TestCase("BigFish07", true, 1)]
        [TestCase("BigFish07", true, -1)]
        [TestCase("Cloude07", false, 1)]
        [TestCase("Cloude07", false, -1)]
        public void EveryStrikeMovesTheSkeletonAndFreezesOnHitStop(string name, bool fish, int facing)
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/EFStudio/{name}.prefab"));
            try
            {
                var rig = new FighterMotion(model.transform, fish);
                var bones = model.GetComponentInChildren<SkinnedMeshRenderer>().bones;
                var idle = new FighterSnapshot(0,0,facing,FighterStateType.Idle,300,100,50,actionFrame:1);
                rig.Apply(idle,1,false,0,false,1);
                var ready = bones.Select(b=>b.localRotation).ToArray();
                int tick=2;
                foreach (var move in Moves)
                {
                    var f = new FighterSnapshot(0,0,facing,FighterStateType.Attack,300,100,50,move,Strike.Get(move).First);
                    rig.Apply(f,tick++,false,0,false,f.ActionFrame);
                    Assert.IsTrue(bones.Where((b,i)=>Quaternion.Angle(ready[i],b.localRotation)>12).Any(), move.ToString());
                    var held = bones.Select(b=>b.localRotation).ToArray();
                    rig.Apply(f,tick++,false,0,false,f.ActionFrame);
                    CollectionAssert.AreEqual(held,bones.Select(b=>b.localRotation).ToArray());
                    rig.Apply(idle,tick++,false,0,false,1);
                }
                var dead = new FighterSnapshot(0,0,facing,FighterStateType.Dead,0,0,0,actionFrame:1);
                rig.Apply(dead,tick,true,1.5f,false,1);
                var head = bones.First(b=>b.name=="頭");
                Assert.Less(head.position.y,.55f);
                rig.Reset();
                rig.Apply(idle,1,false,0,false,1);
                Assert.Greater(head.position.y,1f);
            }
            finally { Object.DestroyImmediate(model); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PlaybackAndRollbackKeepComboAndReactionTiming(bool block)
        {
            var m = new MatchController();
            m.StartMatch(MatchRules.OnlineDuel);
            for (int i=0;i<20;i++) m.Tick(new InputFrame {Right=true}, new InputFrame {Left=true});
            var playback = new RemotePlayback();
            bool reacted=false;
            for (int i=0;i<30;i++)
            {
                m.Tick(new InputFrame {Guard=block},new InputFrame {NormalPressed=i==0||i==2});
                var state=m.CaptureOnline();
                Assert.AreEqual(m.Snapshot,state.View());
                int contact = i>=8 && !block ? 29 : i>=4 ? 25 : 0;
                playback.Push(1,state,contact);
                var pose=playback.Apply(m.Snapshot,MatchRules.StepSeconds,out float action);
                Assert.AreEqual(m.Snapshot.Rival,pose.Rival);
                if (i==4)
                {
                    Assert.AreEqual(m.Snapshot.Player,pose.Player);
                    Assert.AreEqual(m.Snapshot.Player.ActionFrame,action);
                }
                if(block ? pose.Player.GuardImpactFrame>0 : pose.Player.StunTicks>0) reacted=true;
            }
            Assert.IsTrue(reacted);
        }

        [Test]
        public void SecondJabKeepsItsOwnMotionBeforeAndAfterContact()
        {
            var m=new MatchController();
            m.StartMatch(MatchRules.LocalDuel);
            for(int i=0;i<20;i++) m.Tick(new InputFrame {Right=true}, new InputFrame {Left=true});
            for(int i=1;i<=9;i++)
            {
                m.Tick(new InputFrame {NormalPressed=i==1||i==3});
                Assert.AreEqual(i<6?0:1,m.Snapshot.Player.AttackIndex);
            }
            Assert.AreEqual(2,m.Snapshot.Player.ComboHits);
            Assert.AreEqual(Strike.Get(MoveId.Normal).Stun,m.Snapshot.Rival.StunTicks);
        }
    }
}
