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

        [TestCase("M02", 40, 1)]
        [TestCase("M03", 45, -1)]
        public void WalkingClipsUseEightyPercentCadenceAndACompactGuard(string id, int frames, int sign)
        {
            var sheet = MotionSheets.Get(id);
            Assert.AreEqual(frames, sheet.Frames - sheet.First + 1);
            Assert.AreEqual(sign * .65f, sheet.keys[^1].a[78] - sheet.keys[0].a[78], .0001f);
            foreach (var key in sheet.keys)
            {
                var a = key.a;
                Assert.That(a[39] - a[66], Is.InRange(.30f, .61f), key.label);
                Assert.That(a[40], Is.InRange(.084f, .13f), key.label);
                Assert.That(a[67], Is.InRange(.084f, .13f), key.label);
                Assert.Greater(a[30], a[3], key.label);
                Assert.Greater(a[57], a[3], key.label);
            }
        }

        [TestCase("D_Dash", 17, 1.32f)]
        [TestCase("D_Back", 19, -1.04f)]
        public void DashKeepsTheGuardAndPlantsOnTheFirstTick(string id, int frames, float distance)
        {
            var sheet = MotionSheets.Get(id);
            Assert.AreEqual(frames, sheet.Frames);
            float firstStep = distance * Mathf.SmoothStep(0, 1, 1f / frames);
            foreach (int ankle in new[] { 39, 66 })
                Assert.AreEqual(sheet.keys[^1].a[ankle], sheet.keys[0].a[ankle] + firstStep, .0001f);
            foreach (var key in sheet.keys)
            {
                var a = key.a;
                Assert.That(a[39] - a[66], Is.InRange(.55f, .76f), key.label);
                Assert.Greater(a[30], a[3], key.label);
                Assert.Greater(a[57], a[3], key.label);
            }
        }

        [TestCase(true, 1)]
        [TestCase(true, -1)]
        [TestCase(false, 1)]
        [TestCase(false, -1)]
        public void ShufflePlantsThroughStartReverseAndRelease(bool fish, int facing)
        {
            string name = fish ? "BigFish07" : "Cloude07";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/EFStudio/{name}.prefab");
            var model = Object.Instantiate(prefab);
            try
            {
                var motion = new FighterMotion(model.transform, fish);
                var bones = model.GetComponentsInChildren<Transform>(true);
                var lead = bones.First(t => t.name == "足首.L");
                var rear = bones.First(t => t.name == "足首.R");
                int tick = 0;
                void Pose(int step, int dir, int frame)
                {
                    // Sixteen evenly spaced samples over one 0.65 m cycle.
                    double x = facing * .65 * step / 16;
                    model.transform.position = Vector3.right * (float)x;
                    var state = dir == 0 ? FighterStateType.Idle : FighterStateType.Move;
                    var f = new FighterSnapshot(x, 0, facing, state, 500, 100, 0,
                        actionFrame: frame, direction: dir * facing);
                    motion.Apply(f, ++tick, false, 0, false, frame);
                }

                Pose(0, 0, 1);
                var left = lead.position;
                var right = rear.position;
                for (int i = 1; i <= 16; ++i)
                {
                    Pose(i, 1, i);
                    Assert.AreEqual("M02", motion.CurrentSheet);
                    if (i <= 3) Assert.Less(Vector3.Distance(left, lead.position), .005f);
                    Assert.That(facing * (lead.position.x - rear.position.x), Is.InRange(.29f, .62f));
                }
                Assert.Less(Vector3.Distance(left + model.transform.position, lead.position), .005f);
                Assert.Less(Vector3.Distance(right + model.transform.position, rear.position), .005f);
                for (int i = 17; i <= 23; ++i) Pose(i, 1, i);
                var beforeLeft = lead.position;
                var beforeRight = rear.position;
                Pose(24, 1, 24);
                Pose(24, 1, 24); // Held snapshot.
                Pose(23, -1, 1);
                Assert.AreEqual("M03", motion.CurrentSheet);
                Assert.Less(Vector3.Distance(beforeLeft, lead.position), .005f);
                Assert.Less(Vector3.Distance(beforeRight, rear.position), .005f);
                for (int i = 1; i <= 7; ++i) Pose(23, 0, i);
                Assert.Less(Vector3.Distance(left + model.transform.position, lead.position), .005f);
                Assert.Less(Vector3.Distance(right + model.transform.position, rear.position), .005f);
            }
            finally { Object.DestroyImmediate(model); }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ChargeRecoilAndParriedJumpHaveSeparateExits(bool fish)
        {
            string name = fish ? "BigFish07" : "Cloude07";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/EFStudio/{name}.prefab");
            var player = Object.Instantiate(prefab);
            try
            {
                var motion = new FighterMotion(player.transform, fish);
                int tick = 0;
                void Pose(FighterStateType state, int frame, string track, MoveId move = MoveId.None,
                    int charge = 0, double y = 0, int stun = 0, HitReaction reaction = HitReaction.None)
                {
                    var f = new FighterSnapshot(0, y, 1, state, 500, 100, 0, move, frame,
                        stunTicks: stun, reaction: reaction);
                    motion.Apply(f, ++tick, false, 0, false, frame, charge);
                    Assert.AreEqual(track, motion.CurrentSheet);
                }

                Pose(FighterStateType.Idle, 1, fish ? "D_Tide" : "D_Ink", charge: 7);
                Pose(FighterStateType.Idle, 1, fish ? "D_Tide" : "D_Ink", charge: 115);
                Pose(FighterStateType.Attack, 47, fish ? "D_TideOut" : "D_InkOut", MoveId.Finisher);
                Pose(FighterStateType.Idle, 1, "M01");
                Pose(FighterStateType.Breakthrough, 1, "E04");
                Pose(FighterStateType.Idle, 1, "E07");
                Pose(FighterStateType.HitStun, 1, "H08", stun: 72, reaction: HitReaction.GuardBreak);
                Pose(FighterStateType.HitStun, 70, "H08", stun: 72, reaction: HitReaction.GuardBreak);
                // An airborne parry and a launch can both last exactly 23 ticks.
                Pose(FighterStateType.HitStun, 1, "H09", y: .6, stun: 23);
                Pose(FighterStateType.HitStun, 23, "H09", stun: 23);
                Pose(FighterStateType.Idle, 1, "H13");
                Pose(FighterStateType.HitStun, 1, "H05A", stun: 23, reaction: HitReaction.Launch);
                Pose(FighterStateType.HitStun, 23, "H07", stun: 23, reaction: HitReaction.Launch);
                Pose(FighterStateType.KnockedDown, 7, "H11");
                Pose(FighterStateType.GettingUp, 1, "H12");
                motion.Reset();
                Pose(FighterStateType.Idle, 1, "M01");
                // A last-step aerial stays an Attack through recovery. Hit
                // stop holds its accent but must not postpone ground support.
                void Touchdown(MoveId move, string track, string landing)
                {
                    int first = Strike.Get(move).First;
                    Pose(FighterStateType.Attack, first - 1, track, move, y: .12);
                    Pose(FighterStateType.Attack, first, track, move);
                    Pose(FighterStateType.Attack, first, track, move);
                    Pose(FighterStateType.Attack, first + 1, landing, move);
                    Pose(FighterStateType.Attack, first + 2, landing, move);
                }
                Touchdown(MoveId.AirPunch, fish ? "D_Dive" : "D_Palm", "J09");
                Touchdown(MoveId.AirKick, fish ? "D_DoubleKick" : "D_Side", "J13");
            }
            finally { Object.DestroyImmediate(player); }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DirectionalsAerialsAndFourthHitReachTheirOwnAccent(bool fish)
        {
            string name = fish ? "BigFish07" : "Cloude07";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/EFStudio/{name}.prefab");
            var player = Object.Instantiate(prefab);
            var reference = Object.Instantiate(prefab);
            try
            {
                var motion = new FighterMotion(player.transform, fish, localFootwork: true);
                var rig = new SheetRig(reference.transform, fish);
                var rendered = player.GetComponentsInChildren<Transform>(true);
                var expected = reference.GetComponentsInChildren<Transform>(true);
                string[] labels = { "手首.L", "手首.R", "ひじ.R", "足首.L", "足首.R", "頭" };
                int tick = 0;
                void Contact(MoveId move, string id, int link = 0)
                {
                    var sheet = MotionSheets.Get(id);
                    int impact = Strike.Get(move).First;
                    double y = move is MoveId.AirPunch or MoveId.AirKick ? .56 : 0;
                    var f = new FighterSnapshot(0,y,1,FighterStateType.Attack,500,100,0,move,impact,attackIndex:link);
                    motion.Apply(f, ++tick, false, 0, false, impact);
                    rig.InPlace(sheet, 0, sheet.Contact);
                    Assert.Greater(sheet.Contact, sheet.First, id);
                    foreach (string label in labels)
                    {
                        var a = rendered.First(b => b.name == label);
                        var b = expected.First(t => t.name == label);
                        Assert.Less(Vector3.Distance(a.position, b.position), .0002f, $"{id} {label}");
                    }
                }
                Contact(fish ? MoveId.BodyRush : MoveId.Lunge, fish ? "D_Rush" : "D_Lunge");
                Contact(fish ? MoveId.Hammer : MoveId.Elbow, fish ? "D_Hammer" : "D_Elbow");
                Contact(fish ? MoveId.ShinTap : MoveId.Sweep, fish ? "D_Tap" : "D_Sweep");
                Contact(MoveId.AirPunch, fish ? "D_Dive" : "D_Palm");
                Contact(MoveId.AirKick, fish ? "D_DoubleKick" : "D_Side");
                Contact(MoveId.Normal, "A01T", 2);
                Contact(MoveId.Normal, fish ? "D_Push" : "D_Finish", 3);
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(reference);
            }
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
