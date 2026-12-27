using System.Linq;
using Cd.Duel;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cd.Combat.Tests
{
    public sealed class SheetMotionTests
    {
        [Test]
        public void NewRigHasNoDependencyOnThePreviousMotionAssemblies()
        {
            var refs = typeof(FighterMotion).Assembly.GetReferencedAssemblies().Select(a => a.Name);
            CollectionAssert.DoesNotContain(refs, "BigFish.Motion");
            CollectionAssert.DoesNotContain(refs, "Cloude.Motion");
            CollectionAssert.DoesNotContain(refs, "MotionKinematics");
        }

        [Test]
        public void AllRoutesAndAccentsArePresent()
        {
            for (int i = 1; i <= 26; ++i)
            {
                var s = MotionSheets.Get($"C{i:00}");
                Assert.AreEqual(2, s.Actors, s.id);
                Assert.GreaterOrEqual(s.keys.Count(k => k.stop > 0), 2, s.id);
            }
            string Stops(string id) => string.Join(",", MotionSheets.Get(id).keys
                .Where(k => k.stop > 0).Select(k => $"{k.frame}+{k.stop}"));
            Assert.AreEqual("5+3,12+3,20+5", Stops("C01"));
            Assert.AreEqual("5+3,12+3,22+5,33+6", Stops("C07"));
            Assert.AreEqual("5+3,15+5,26+6", Stops("C06"));
            string[] ids = { "A01L","A01R","A01T","A02","A03","A04","A05","A06",
                             "B01","B02","B03","B04","B05","B06" };
            int[] peaks = { 5,6,7,12,19,6,7,10,9,15,23,8,13,10 };
            for (int i = 0; i < ids.Length; ++i)
                Assert.AreEqual(peaks[i], MotionSheets.Get(ids[i]).Contact, ids[i]);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BothSkeletonsCanScrubEveryRoleWithoutHistoryOrRootDrift(bool fish)
        {
            string name = fish ? "BigFish07" : "Cloude07";
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/EFStudio/{name}.prefab"));
            try
            {
                var rig = new SheetRig(model.transform, fish);
                var parts = model.GetComponentsInChildren<Transform>(true);
                string[] joints = {"頭","手首.L","手首.R","ひじ.L","ひじ.R","足首.L","足首.R","ひざ.L","ひざ.R"};
                var check = joints.Select(n => parts.First(b => b.name == n)).ToArray();
                foreach (var s in MotionSheets.All)
                for (int a = 0; a < s.Actors; ++a)
                {
                    rig.Preview(s, a, s.First);
                    var initial = check.Select(b => b.position).ToArray();
                    for (int frame = s.First; frame <= s.Frames; ++frame)
                    {
                        rig.Preview(s, a, frame);
                        foreach (var b in check)
                            if (!(b.position.sqrMagnitude < 64))
                                Assert.Fail($"{s.id} actor {a} F{frame}: {b.name} escaped at {b.position}");
                    }
                    rig.InPlace(s, a, s.Frames);
                    rig.Preview(s, a, s.First);
                    for (int j = 0; j < check.Length; ++j)
                        if (Vector3.Distance(initial[j], check[j].position) > .0001f)
                            Assert.Fail($"Scrub drift in {s.id} {check[j].name}");
                }
                Assert.AreEqual(Vector3.zero, model.transform.position);
                Assert.AreEqual(Quaternion.identity, model.transform.rotation);
            }
            finally { Object.DestroyImmediate(model); }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void JabCrossJabAndSameArmElbowKeepTheSupportFoot(bool fish)
        {
            string name = fish ? "BigFish07" : "Cloude07";
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/EFStudio/{name}.prefab"));
            try
            {
                var rig = new SheetRig(model.transform, fish);
                var parts = model.GetComponentsInChildren<Transform>(true);
                Transform Find(string n) => parts.First(t => t.name == n);
                var lf = Find("足首.L");
                var l = Find("中指１.L");
                var r = Find("中指１.R");
                var elbow = Find("ひじ.L");
                var jab = MotionSheets.Get("C01");
                rig.Preview(jab, 0, 1);
                var plant = lf.position;
                for (int f = 1; f <= 36; f++)
                {
                    rig.Preview(jab, 0, f);
                    Assert.Less((plant - lf.position).magnitude, .008f, "Lead foot F" + f);
                    if (f == 5 || f == 20) Assert.Greater(l.position.x, r.position.x + .22f);
                    if (f == 12) Assert.Greater(r.position.x, l.position.x + .22f);
                }
                var hook = MotionSheets.Get("C07");
                rig.Preview(hook, 0, 22);
                Assert.Greater(l.position.y, 1.2f);
                rig.Preview(hook, 0, 25);
                Assert.Greater(l.position.y, 1.45f);
                rig.Preview(hook, 0, 33);
                Assert.Greater(elbow.position.x, Find("ひじ.R").position.x + .1f);
                Assert.Less((plant - lf.position).magnitude, .01f);
            }
            finally { Object.DestroyImmediate(model); }
        }
    }
}
