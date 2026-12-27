using System.Linq;
using Cd.Duel;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat.Tests
{
    public sealed class ImpactResponseTests
    {
        // Use the combat clock and the same parent/child arrangement as CloudeView.
        sealed class PlayerRig : System.IDisposable
        {
            readonly GameObject root;
            readonly FighterMotion motion;
            public readonly MatchController battle = new();
            public readonly Transform[] parts;
            public float Hips => (parts[0].position.y + parts[1].position.y) * .5f;
            public float Ankle => Mathf.Min(parts[2].position.y, parts[3].position.y);
            public FighterSnapshot Fighter => battle.Snapshot.Player;

            public PlayerRig(bool fish)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    $"Assets/EFStudio/{(fish ? "BigFish07" : "Cloude07")}.prefab");
                Assert.IsNotNull(prefab);
                root = new GameObject("Test fighter root");
                var model = Object.Instantiate(prefab, root.transform);
                motion = new FighterMotion(model.transform, fish);
                var bones = model.GetComponentsInChildren<Transform>(true);
                string[] names = { "足.L","足.R","足首.L","足首.R","頭","手首.L","手首.R","ひざ.L","ひざ.R" };
                parts = names.Select(n => bones.First(b => b.name == n)).ToArray();
                battle.StartMatch(MatchRules.LocalDuel);
                Display();
            }

            public void Display()
            {
                var f = Fighter;
                var target = new Vector3((float)f.X,(float)f.Y,0);
                root.transform.position = target;
                motion.Apply(f, battle.Snapshot.Frame, false, 0, false, f.ActionFrame);
                Assert.AreEqual(target, root.transform.position);
            }

            public void Step(InputFrame a = default, InputFrame b = default)
            {
                battle.Tick(a, b);
                Display();
            }

            public void CloseDistance()
            {
                for (int i=0; i<20; ++i)
                    Step(new InputFrame {Right=true}, new InputFrame {Left=true});
                for (int i=0; i<6; ++i) Step();
            }

            public void Dispose() => Object.DestroyImmediate(root);
        }

        static void CheckJumpLanding(PlayerRig p, float standing)
        {
            Assert.AreEqual(0d, p.Fighter.Y, .0001);
            Assert.That(p.Ankle, Is.InRange(.10f, .21f), "Ground contact");
            float lowest = p.Hips;
            int bottom = 0;
            for (int i=1; i<=16; ++i)
            {
                p.Step();
                Assert.AreEqual(Idle, p.Fighter.State);
                if (p.Hips < lowest) { lowest = p.Hips; bottom = i; }
                Assert.That(p.Ankle, Is.InRange(.10f, .21f), $"Grounded +{i}");
            }
            Assert.That(bottom, Is.InRange(1, 5), "Knee compression timing");
            Assert.Greater(standing - lowest, .105f, "Missing compression");
            Assert.AreEqual(standing, p.Hips, .045f, "Return to stance");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void JumpRisesOnceThenAbsorbsTheLanding(bool fish)
        {
            using var p = new PlayerRig(fish);
            float standing = p.Hips;
            float high = 0;
            int apex = 0;
            for (int frame=1; frame<=52; ++frame)
            {
                p.Step(new InputFrame {JumpPressed=frame==1});
                Assert.AreEqual(Jump, p.Fighter.State);
                if (p.Hips > high) { high = p.Hips; apex = frame; }
                // The authored pose can tuck but cannot add another trajectory.
                Assert.AreEqual(standing + (float)p.Fighter.Y, p.Hips, .13f, $"Jump {frame}");
            }
            Assert.That(apex, Is.InRange(24,28));
            Assert.AreEqual(1.57f,high-standing,.10f);
            CheckJumpLanding(p,standing);
        }

        [TestCase(true, true)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(false, false)]
        public void LauncherOrAirInterceptFreezesThenSettles(bool fish, bool launch)
        {
            using var p = new PlayerRig(fish);
            p.CloseDistance();
            float standing = p.Hips;
            // The jab catches an ascending player. A grounded uppercut instead
            // generates a 23-tick launch. Both enter the protected floor states.
            for (int i=0; i<15 && p.Fighter.State!=HitStun; ++i)
                p.Step(new InputFrame {JumpPressed=!launch && i==1},
                    new InputFrame {HeavyPressed=launch && i==0, NormalPressed=!launch && i==0});
            Assert.AreEqual(HitStun,p.Fighter.State);
            Assert.AreEqual(launch ? 23 : 14,p.Fighter.StunTicks);
            Assert.AreEqual(launch ? HitReaction.Launch : HitReaction.Air, p.Fighter.Reaction);
            Assert.AreEqual(1,p.Fighter.ActionFrame);
            if (!launch) Assert.Greater(p.Fighter.Y,.15);
            var frozen = p.parts.Select(t=>t.position).ToArray();
            var angles = p.parts.Select(t=>t.rotation).ToArray();
            for (int i=0; i<3; ++i)
            {
                p.battle.TickHitStop();
                p.Display();
                for (int j=0; j<p.parts.Length; ++j)
                {
                    Assert.Less(Vector3.Distance(frozen[j],p.parts[j].position),.00001f);
                    Assert.Less(Quaternion.Angle(angles[j],p.parts[j].rotation),.1f);
                }
            }
            float high = p.Hips;
            int length = p.Fighter.StunTicks;
            for (int frame=2; frame<=length; ++frame)
            {
                double previous = p.Fighter.Y;
                p.Step();
                Assert.AreEqual(HitStun,p.Fighter.State);
                Assert.AreEqual(frame,p.Fighter.ActionFrame);
                if (!launch) Assert.LessOrEqual(p.Fighter.Y,previous+.00001);
                high = Mathf.Max(high,p.Hips);
                if (frame <= length - 7)
                    Assert.AreEqual(standing+(float)p.Fighter.Y,p.Hips,.15f,$"Reaction {frame}");
                else
                    Assert.LessOrEqual(p.Hips, standing+(float)p.Fighter.Y+.15f,$"Falling {frame}");
            }
            if (launch) Assert.AreEqual(.92f, high-standing, .105f);
            Assert.AreEqual(0, p.Fighter.Y, .0001, "Shoulder contact");
            Assert.Less(p.Hips, .34f);
            Assert.That(p.Ankle, Is.InRange(.095f, .23f));
            for (int i=1; i<=12; ++i)
            {
                p.Step();
                Assert.AreEqual(KnockedDown, p.Fighter.State);
                Assert.AreEqual(i, p.Fighter.ActionFrame);
                Assert.AreEqual(0, p.Fighter.Y, .0001);
                Assert.Less(p.Hips, .28f);
                Assert.Less(p.parts[4].position.y, .49f);
            }
            for (int i=1; i<=18; ++i)
            {
                p.Step();
                Assert.AreEqual(GettingUp, p.Fighter.State);
                Assert.AreEqual(i, p.Fighter.ActionFrame);
                Assert.AreEqual(0, p.Fighter.Y, .0001);
                Assert.That(p.Ankle, Is.InRange(.09f, .24f), $"Support {i}");
            }
            p.Step();
            Assert.AreEqual(Idle, p.Fighter.State);
            Assert.AreEqual(standing, p.Hips, .045f, "Return to stance after wake-up");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FirstActionAfterLandingStillHitsOnTime(bool fish)
        {
            using var p = new PlayerRig(fish);
            p.CloseDistance();
            for (int i=0; i<52; ++i) p.Step(new InputFrame {JumpPressed=i==0});
            double hp = p.battle.Snapshot.Rival.Hp;
            int first = Strike.Get(MoveId.Normal).First;
            for (int i=0; i<10; ++i)
            {
                p.Step(new InputFrame {NormalPressed=i==0});
                Assert.AreEqual(Attack,p.Fighter.State);
                if (p.Fighter.ActionFrame >= first) break;
                Assert.AreEqual(hp,p.battle.Snapshot.Rival.Hp);
            }
            Assert.AreEqual(first,p.Fighter.ActionFrame);
            Assert.Less(p.battle.Snapshot.Rival.Hp,hp);
            Assert.Greater(p.parts[5].position.x-(float)p.Fighter.X,.55f,
                "The landing must release the left wrist before the jab connects");
        }
    }
}
