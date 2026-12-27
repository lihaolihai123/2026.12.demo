using System.Linq;
using Cd.Duel;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cd.Combat.Tests
{
    public sealed class SurfaceContactTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void ContactPassUsesTheIntendedSlotsAndCurrentPose(bool fish)
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/EFStudio/{(fish ? "BigFish07" : "Cloude07")}.prefab"));
            try
            {
                var rig = new SheetRig(model.transform,fish);
                rig.Preview(MotionSheets.Get("B02"),0,16);
                var knee = model.GetComponentsInChildren<Transform>(true).First(t=>t.name=="ひざ.L");
                var block = new MaterialPropertyBlock();
                int hem = 0, locks = 0, trim = 0, other = 0;
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                for (int i = 0; i < skin.sharedMaterials.Length; i++)
                {
                    var layer = rig.SurfaceLayer(skin,i);
                    if (fish) skin.GetPropertyBlock(block,i);
                    else skin.GetPropertyBlock(block);
                    Assert.AreEqual(layer,block.GetVector("_DuelContact"),skin.name);
                    if (layer.x == 0) { other++; continue; }
                    if (layer.x == 1) hem++;
                    else if (layer.x == 2) locks++;
                    else if (layer.x == 3) trim++;
                    else Assert.Fail("Unexpected layer on "+skin.name);
                    Assert.Less(Vector3.Distance(knee.position,block.GetVector("_DuelKneeL")),.00001f);
                    var near = rig.CorrectSurface(knee.position + Vector3.right * .009f,layer);
                    Assert.Greater(Vector3.Distance(near,knee.position),.049f);
                    Assert.GreaterOrEqual(rig.CorrectSurface(new Vector3(2,-.2f,1),layer).y,0);
                }
                Assert.Greater(hem,0);
                Assert.Greater(locks,0);
                Assert.AreEqual(!fish,trim>0);
                Assert.Greater(other,0);
                var below = Vector3.down * .03f;
                Assert.AreEqual(below,rig.CorrectSurface(below,Vector4.zero));
            }
            finally { Object.DestroyImmediate(model); }
        }

        [Test]
        public void PairUsesBothCurrentPosesAndClearsWhenReturningToSolo()
        {
            GameObject Instance(string id) => Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/EFStudio/" + id + ".prefab"));
            var a = Instance("Cloude07");
            var b = Instance("BigFish07");
            try
            {
                var first = new SheetRig(a.transform,false);
                var second = new SheetRig(b.transform,true);
                var skirt = a.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.name.StartsWith("06A "));
                var leg = b.GetComponentsInChildren<Transform>().First(t=>t.name=="ひざ.L");
                var block = new MaterialPropertyBlock();
                var sheet = MotionSheets.Get("C19");
                foreach (int f in new[]{7,18,13,7})
                {
                    first.Preview(sheet,0,f);
                    second.Preview(sheet,1,f);
                    SheetRig.ResolvePair(first,second);
                    skirt.GetPropertyBlock(block);
                    Assert.AreEqual(1f,block.GetVector("_DuelDivider").w);
                    var other = block.GetVectorArray("_DuelRival");
                    Assert.AreEqual(17,other.Length);
                    Assert.Less(Vector3.Distance(leg.position,other[4]),.00001f);
                }
                first.Preview(MotionSheets.Get("M01"),0,1);
                skirt.GetPropertyBlock(block);
                Assert.AreEqual(Vector4.zero,block.GetVector("_DuelDivider"));
            }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }
    }
}
