using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

namespace BigFish.Motion.Checks
{
    public sealed class BigFishMotionTests
    {
        Transform root;
        BigFishRig rig;
        Transform[] joints;

        [SetUp]
        public void Create()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/EFStudio/BigFish07.prefab");
            root=Object.Instantiate(prefab).transform;
            root.SetPositionAndRotation(new Vector3(1.2f,.08f,-.61f),Quaternion.Euler(0,-90,0));
            rig=new BigFishRig(root);
            joints=root.GetComponentsInChildren<Transform>(true);
        }

        [TearDown] public void Destroy()
        {
            if(root)Object.DestroyImmediate(root.gameObject);
        }

        [TestCase(-1)]
        [TestCase(1)]
        public void CanSeekDirectlyAndRestoreTheBindPose(int side)
        {
            var bind=joints.Select(b=>(b.localPosition,b.localRotation)).ToArray();
            var skin=root.GetComponentInChildren<SkinnedMeshRenderer>();
            foreach(MotionId id in Enum.GetValues(typeof(MotionId)))
            {
                var (length,accent,label)=Choreography.Info(id);
                Assert.That(accent,Is.InRange(.001f,length));
                Assert.IsNotEmpty(label);
                float u=accent/length;
                rig.Sample(id,u,.93f,side);
                var sample=joints.Select(b=>(b.localPosition,b.localRotation)).ToArray();
                rig.Sample(MotionId.TailSweep,.29f,1.27f,-side);
                rig.Sample(id,u,.93f,side);
                for(int i=0;i<joints.Length;i++)
                {
                    var b=joints[i];
                    if(!(Vector3.Distance(b.localPosition,sample[i].localPosition)<.0001f &&
                        Mathf.Abs(Quaternion.Dot(b.localRotation,sample[i].localRotation))>.99999f))
                        Assert.Fail($"Unstable pose {id} / {b.name}");
                }
                Assert.AreEqual(bind[0].localPosition,root.position);
                Assert.AreEqual(bind[0].localRotation,root.rotation);
            }
            rig.Restore();
            for(int i=0;i<joints.Length;i++){
                Assert.Less(Vector3.Distance(joints[i].localPosition,bind[i].localPosition),.0001f);
                Assert.Greater(Mathf.Abs(Quaternion.Dot(joints[i].localRotation,bind[i].localRotation)),.99999f);
            }
            for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)Assert.AreEqual(0,skin.GetBlendShapeWeight(i));
        }

        [Test] public void SinglePawExtendsAndIndependentFacingKeepsTheChestOpen()
        {
            foreach(int side in new[]{-1,1})
            {
                root.rotation=Quaternion.Euler(0,-90*side,0);
                rig.Sample(MotionId.Breathe,0,0,side);
                var hand=joints.Single(t=>t.name==(side==1?"手首.L":"手首.R"));
                var other=joints.Single(t=>t.name==(side==1?"手首.R":"手首.L"));
                Assert.Greater((hand.position.x-other.position.x)*side,.1f);
                Assert.Greater(hand.position.y-other.position.y,.045f);
                float x=hand.position.x;
                var beat=Choreography.Info(MotionId.Paw);
                rig.Sample(MotionId.Paw,beat.accent/beat.duration,0,side);
                Assert.Greater((hand.position.x-x)*side,.27f);
            }
        }

        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(-1, false)]
        [TestCase(-1, true)]
        public void PivotSettlesIntoOtherStanceWithoutAJump(int side,bool reverse)
        {
            var cue=new Rehearsal.Cue{action=MotionId.Pivot,reversed=reverse};
            var idle=new Rehearsal.Cue{action=MotionId.Breathe,reversed=!reverse};
            const float clock=1.29f;
            rig.Apply(Rehearsal.Pose(cue,1,clock),side);
            var end=joints.Select(j=>(j.position,j.rotation)).ToArray();
            rig.Apply(Rehearsal.Pose(idle,0,clock),side);
            for(int i=0;i<joints.Length;i++)
            {
                var joint=joints[i];
                if(Vector3.Distance(end[i].position,joint.position)>.0001f ||
                    Mathf.Abs(Quaternion.Dot(end[i].rotation,joint.rotation))<.99999f)
                    Assert.Fail($"Turn discontinuity at {joint.name}");
            }
        }

        [Test] public void PivotLoadsOneFootAtATime()
        {
            var feet=new[]{"足首.L","足首.R"}.Select(name=>joints.Single(j=>j.name==name)).ToArray();
            rig.Sample(MotionId.Breathe,0,0);
            var rest=feet.Select(j=>j.position).ToArray();
            for(int i=1;i<=60;i++){
                float t=i/60f;
                rig.Sample(MotionId.Pivot,t,.52f+.58f*t);
                if(t<=.49f)Assert.Less(Vector3.Distance(feet[1].position,rest[1]),.0003f);
                if(i==30)rest[0]=feet[0].position;
                if(i>30)Assert.Less(Vector3.Distance(feet[0].position,rest[0]),.0003f);
            }
        }

        [TestCase(MotionId.Hop)]
        [TestCase(MotionId.Breach)]
        public void JumpHasCompressionFlightAndStaggeredFootContact(MotionId id)
        {
            FishPose At(float t)=>Choreography.Read(id,t,.51f);
            Assert.Greater(At(.09f).dip-At(.17f).dip,.09f);
            Assert.Greater(Choreography.FlightHeight(id,.48f),.53f);
            Assert.AreEqual(0,Choreography.FlightHeight(id,.8f));
            Assert.Greater(At(.8f).back.up-At(.8f).lead.up,.035f);
            Assert.Greater(At(.87f).dip-At(1).dip,.11f);
        }

        [Test] public void FingersFoldSeparatelyAndOpenForPalm()
        {
            var loose=Choreography.Read(MotionId.Breathe,0,.42f).far;
            Assert.Greater(loose.fingers.w-loose.fingers.x,.05f);
            var (length,contact,_)=Choreography.Info(MotionId.Paw);
            var punch=Choreography.Read(MotionId.Paw,contact/length,.42f);
            Assert.Greater(punch.far.curl,.96f);
            var push=Choreography.Read(MotionId.DoublePalm,.33f,.42f);
            Assert.Less(push.far.curl,.24f);
            Assert.Greater(push.near.fan,.6f);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void KickKneeRemainsContinuousThroughExtension(int facing)
        {
            var knee=joints.Single(j=>j.name=="ひざ"+(facing>0?".L":".R"));
            var previous=knee.localRotation;
            for(int frame=0;frame<=48;frame++){
                rig.Sample(MotionId.AirKick,frame/48f,frame/60f,facing);
                if(frame>0)Assert.Less(Quaternion.Angle(previous,knee.localRotation),50);
                previous=knee.localRotation;
            }
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void LeadPalmRestsDownThroughTheBreathingCycle(int facing)
        {
            root.rotation=Quaternion.Euler(0,-90*facing,0);
            string side=facing>0?".L":".R";
            var wrist=joints.Single(j=>j.name=="手首"+side);
            var index=joints.Single(j=>j.name=="人指１"+side);
            var little=joints.Single(j=>j.name=="小指１"+side);
            for(int i=0;i<24;i++)
            {
                rig.Sample(MotionId.Breathe,i/24f,i/6f,facing);
                var palm=facing*Vector3.Cross(index.position-wrist.position,little.position-wrist.position).normalized;
                Assert.Less(palm.y,-.75f);
                Assert.Less(Mathf.Abs(palm.z),.3f);
            }
        }

        [Test] public void StandaloneSceneHasNoGameDriverAndCoversEveryCue()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/BigFishMotion/BigFishPreview.unity");
            try
            {
                var behaviours=scene.GetRootGameObjects()
                    .SelectMany(obj=>obj.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
                Assert.IsFalse(behaviours.Any(c=>!c||c.GetType().Namespace=="Cd.Duel"));
                var player=behaviours.OfType<BigFishPreview>().Single();
                Assert.IsTrue(player.actor && player.lens && player.footShadow);
                CollectionAssert.AreEquivalent(Enum.GetValues(typeof(MotionId)),
                    Rehearsal.Sequence.Select(c=>c.action).Distinct().ToArray());
                Assert.Less(Mathf.Abs(Rehearsal.Duration%4),.001f);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
