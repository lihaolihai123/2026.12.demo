using System.Linq;
using Cd.Duel;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat.Tests
{
    public sealed class ContinuityTests
    {
        static GameObject Spawn(bool fish) => Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            $"Assets/EFStudio/{(fish ? "BigFish07" : "Cloude07")}.prefab"));

        static readonly string[] Probes = {
            "下半身","上半身2","頭","肩.L","腕.L","ひじ.L","手首.L","足.L","ひざ.L","足首.L",
            "肩.R","腕.R","ひじ.R","手首.R","足.R","ひざ.R","足首.R"
        };

        static Transform[] Parts(GameObject model)
        {
            var parts = model.GetComponentsInChildren<Transform>(true);
            return Probes.Select(n => parts.First(t => t.name == n)).ToArray();
        }

        [TestCase(false, "B02")]
        [TestCase(true, "B02")]
        [TestCase(false, "C07")]
        [TestCase(true, "C07")]
        public void ArmsFollowAContinuousQuarterFrameArc(bool fish, string id)
        {
            var go = Spawn(fish);
            try
            {
                var rig = new SheetRig(go.transform, fish);
                var parts = Parts(go);
                var arms = new[] { 3, 4, 5, 6, 10, 11, 12, 13 }.Select(i => parts[i]).ToArray();
                var sheet = MotionSheets.Get(id);
                var last = new Quaternion[arms.Length];
                var speed = new float[arms.Length];
                for (int role = 0; role < sheet.Actors; ++role)
                for (int i = sheet.First * 4; i <= sheet.Frames * 4; ++i)
                {
                    float frame = i * .25f;
                    rig.Preview(sheet, role, frame);
                    for (int j = 0; j < arms.Length; ++j)
                    {
                        var q = arms[j].localRotation;
                        float step = Quaternion.Angle(last[j], q);
                        if (i > sheet.First * 4 && !(step < 14))
                            Assert.Fail($"{id} role {role} F{frame} {arms[j].name} turned {step} degrees in a quarter frame");
                        if (i > sheet.First * 4 + 1 && !(Mathf.Abs(step - speed[j]) < 5.5f))
                            Assert.Fail($"{id} role {role} F{frame} {arms[j].name} changed from {speed[j]} to {step} degrees");
                        last[j] = q;
                        speed[j] = step;
                    }
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LowSweepTransfersWeightWithoutDroppingTheShoulder(bool fish)
        {
            var go = Spawn(fish);
            try
            {
                var rig = new SheetRig(go.transform, fish);
                var parts = Parts(go);
                // Compare signed vertical motion. A test of arm rotations
                // alone misses a one-tick drop at maximum leg extension.
                foreach (var (id, impact) in new[] { ("B05", 13), ("C04", 18), ("C10", 38), ("C25", 27) })
                {
                    var sheet = MotionSheets.Get(id);
                    int start = (impact - 4) * 8, end = (impact + 7) * 8;
                    float y = 0, dy = 0, support = 0;
                    for (int tick = start; tick <= end; ++tick)
                    {
                        float frame = tick * .125f;
                        rig.Preview(sheet, 0, frame);
                        float shoulder = parts[3].position.y;
                        float foot = parts[9].position.y;
                        float step = shoulder - y;
                        if (tick == start) support = foot;
                        if (tick > start && !(Mathf.Abs(step) < .016f))
                            Assert.Fail($"{id} F{frame} shoulder step {step} m");
                        if (tick > start + 1 && !(Mathf.Abs(step - dy) < .005f))
                            Assert.Fail($"{id} F{frame} vertical step changed by {step - dy} m");
                        if (!(Mathf.Abs(foot - support) < .002f))
                            Assert.Fail($"{id} F{frame} support height changed by {foot - support} m");
                        y = shoulder;
                        dy = step;
                    }
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(44f)]
        [TestCase(44.5f)]
        [TestCase(48f)]
        [TestCase(48.5f)]
        [TestCase(49f)]
        public void CrossActionSeekRebuildsDrapeAndPose(float frame)
        {
            var cloude = Spawn(false);
            var fish = Spawn(true);
            try
            {
                var a = new SheetRig(cloude.transform, false);
                var b = new SheetRig(fish.transform, true);
                var skirt = cloude.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .First(s => s.name.StartsWith("06B "));
                var block = new MaterialPropertyBlock();
                var fall = MotionSheets.Get("C07");
                var kick = MotionSheets.Get("B02");
                var joints = Parts(cloude);
                Vector4[] Sample()
                {
                    SheetRig.PreviewPair(a, b, fall, 1, frame);
                    skirt.GetPropertyBlock(block);
                    return block.GetVectorArray("_DuelRing");
                }

                var expected = Sample();
                Assert.AreEqual(80, expected.Length);
                var rotations = joints.Select(t => t.localRotation).ToArray();
                skirt.forceRenderingOff = true;
                a.Preview(kick, 0, 16.25f);
                SheetRig.PreviewPair(a, b, fall, 0, 47);
                a.Preview(MotionSheets.Get("M01"), 0, 25.5f);
                a.Preview(kick, 0, 21.75f);
                skirt.forceRenderingOff = false;
                var actual = Sample();
                Assert.AreEqual(expected.Length, actual.Length);
                for (int i = 0; i < actual.Length; ++i)
                    Assert.Less((actual[i] - expected[i]).sqrMagnitude, 1e-10f, $"Ring {i}");
                for (int i = 0; i < joints.Length; ++i)
                    Assert.Less(Quaternion.Angle(joints[i].localRotation, rotations[i]), .1f, Probes[i]);
            }
            finally
            {
                Object.DestroyImmediate(cloude);
                Object.DestroyImmediate(fish);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HighKickBootFollowsShinAtQuarterFrames(bool fish)
        {
            var model = Spawn(fish);
            try
            {
                var rig = new SheetRig(model.transform, fish);
                var parts = Parts(model);
                var ankle = parts[16];
                var bind = ankle.localRotation;
                var previous = bind;
                var sheet = MotionSheets.Get("B02");
                for (int tick = 12 * 4; tick <= 24 * 4; ++tick)
                {
                    float frame = tick * .25f;
                    rig.Preview(sheet, 0, frame);
                    if (ankle.position.y > .51f)
                        Assert.Less(Quaternion.Angle(bind, ankle.localRotation), 46f, $"Ankle F{frame}");
                    if (tick > 12 * 4)
                        Assert.Less(Quaternion.Angle(previous, ankle.localRotation), 20f, $"Step F{frame}");
                    previous = ankle.localRotation;
                    foreach (var i in new[] { 7, 14 })
                    {
                        Vector3 femur = parts[i+1].position - parts[i].position;
                        Vector3 shin = parts[i+2].position - parts[i+1].position;
                        Assert.Less(Vector3.Angle(femur, shin), 155f, $"Knee F{frame}");
                    }
                }
            }
            finally { Object.DestroyImmediate(model); }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void NoSingleFrameInversionAndSeekMatchesPlayback(bool fish)
        {
            var model = Spawn(fish);
            try
            {
                var rig = new SheetRig(model.transform, fish);
                var parts = Parts(model);
                var rng = new System.Random(1226);
                foreach (var s in MotionSheets.All)
                for (int who = 0; who < s.Actors; ++who)
                {
                    int n = s.Frames - s.First + 1;
                    var q = new Quaternion[n, parts.Length];
                    var p = new Vector3[n, parts.Length];
                    var local = new Quaternion[parts.Length];
                    for (int i = 0; i < n; ++i)
                    {
                        rig.Preview(s, who, i + s.First);
                        for (int j = 0; j < parts.Length; j++)
                        {
                            if (i > 0 && Quaternion.Angle(local[j],parts[j].localRotation) >= 90)
                                Assert.Fail($"{s.id} role {who} frame {i + s.First} local flip {Probes[j]}");
                            local[j] = parts[j].localRotation;
                            q[i,j] = parts[j].rotation;
                            p[i,j] = parts[j].position;
                            if (i > 0 && Quaternion.Angle(q[i-1,j],q[i,j]) >= 90)
                                Assert.Fail($"{s.id} role {who} frame {i + s.First} flipped {Probes[j]}");
                        }
                    }
                    // Seek across cache boundaries, including a switch to a
                    // different coordinate space and fractional frame.
                    rig.InPlace(s,who,s.First + .5f);
                    int[] checks = { n - 1, n / 2, 0, rng.Next(n), rng.Next(n) };
                    foreach (int i in checks)
                    {
                        rig.Preview(s,who,i + s.First);
                        for (int j = 0; j < parts.Length; j++)
                            if (Vector3.Distance(p[i,j],parts[j].position) > .0001f ||
                                Quaternion.Angle(q[i,j],parts[j].rotation) > .1f)
                                Assert.Fail($"{s.id} role {who} frame {i + s.First} seek drifted {Probes[j]}");
                    }
                }
            }
            finally { Object.DestroyImmediate(model); }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ShortenedStartupFreezesWithoutCatchupAndMeetsItsStrike(bool fish)
        {
            var direct = Spawn(fish);
            var model = Spawn(fish);
            try
            {
                var rig = new SheetRig(direct.transform,fish);
                var motion = new FighterMotion(model.transform,fish);
                var actual = Parts(model);
                var expected = Parts(direct);
                int tick = 0;
                void AttackFrame(int frame,int index)
                {
                    var f = new FighterSnapshot(0,0,1,Attack,500,1,0,MoveId.Normal, frame, attackIndex:index);
                    motion.Apply(f,++tick,false,0,false,frame);
                }
                for (int i = 1; i <= 13; ++i) AttackFrame(i,0);
                var last = actual.Select(p => p.rotation).ToArray();
                void Step(int frame)
                {
                    AttackFrame(frame,1);
                    for (int j = 0; j < actual.Length; j++)
                    {
                        Assert.Less(Quaternion.Angle(last[j],actual[j].rotation),90f,Probes[j]);
                        last[j] = actual[j].rotation;
                    }
                }
                Step(6);
                var frozen = actual.Select(p => p.position).ToArray();
                for (int i=0; i<4; ++i) Step(6);
                for (int j=0; j<actual.Length; ++j)
                    Assert.Less(Vector3.Distance(frozen[j],actual[j].position),.00001f);
                for (int i = 7; i <= Strike.Get(MoveId.Normal).First; ++i) Step(i);
                var sheet = MotionSheets.Get("A01R");
                rig.InPlace(sheet,0,sheet.Contact);
                for (int j=0; j<actual.Length; ++j)
                    Assert.Less(Vector3.Distance(expected[j].position,actual[j].position),.0001f,Probes[j]);
                motion.Apply(new FighterSnapshot(0,0,-1,Idle,500,1,0), ++tick,false,0,false,1);
                Assert.Greater(Quaternion.Angle(Quaternion.identity,model.transform.localRotation),0);
                motion.Reset();
                Assert.Less(Quaternion.Angle(Quaternion.identity,model.transform.localRotation),.01f);
            }
            finally { Object.DestroyImmediate(direct); Object.DestroyImmediate(model); }
        }
    }
}
