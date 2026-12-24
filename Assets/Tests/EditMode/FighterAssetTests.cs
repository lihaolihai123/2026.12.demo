using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Cd.Combat.Tests
{
    public class FighterAssetTests
    {
        const string Cloude = "Assets/EFStudio/Cloude07.prefab";
        const string BigFish = "Assets/EFStudio/BigFish07.prefab";

        [TestCase(Cloude, 24, 43)]
        [TestCase(BigFish, 1, 16)]
        public void FighterStartsFromUnmodifiedBindPose(string path, int meshes, int shapes)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab);
            Assert.IsEmpty(prefab.GetComponentsInChildren<Animator>(true));
            Assert.IsEmpty(prefab.GetComponentsInChildren<Animation>(true));
            var skins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.AreEqual(meshes, skins.Length);
            Assert.AreEqual(shapes, skins.Sum(r => r.sharedMesh.blendShapeCount));
            foreach (var skin in skins)
            {
                Assert.IsNotNull(skin.rootBone, skin.name);
                Assert.AreSame(skins[0].rootBone, skin.rootBone, skin.name);
                Assert.IsTrue(skin.bones.All(b => b), skin.name);
                Assert.IsTrue(skin.sharedMaterials.All(m => m && m.shader), skin.name);
            }

            foreach (string asset in AssetDatabase.GetDependencies(path))
            {
                Assert.IsFalse(asset.EndsWith(".controller") || asset.EndsWith(".overrideController")
                    || asset.EndsWith(".anim") || asset.EndsWith("CharacterClothSway.cs"), asset);
                if (AssetImporter.GetAtPath(asset) is ModelImporter model)
                    Assert.IsFalse(model.importAnimation, asset);
            }

            var bones = prefab.GetComponentsInChildren<Transform>(true);
            foreach (var side in new[] { ".L", ".R" })
            {
                var shoulder = bones.Single(b => b.name == "腕" + side).position;
                var wrist = bones.Single(b => b.name == "手首" + side).position;
                Assert.Less(wrist.y, shoulder.y - .2f);
                Assert.Greater(Mathf.Abs(wrist.x), Mathf.Abs(shoulder.x) + .2f);
            }
        }

        [TestCase("CloudeDuel")]
        [TestCase("SunsetShrine")]
        [TestCase("CyberSakura")]
        [TestCase("RomanColosseum")]
        [TestCase("AutumnCableway")]
        [TestCase("AutumnGorge")]
        [TestCase("PeachWeir")]
        [TestCase("GlacierWatch")]
        public void ArenaUsesBothMotionRigs(string name)
        {
            var scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/{name}.unity");
            try
            {
                var duel = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<MonoBehaviour>(true))
                    .Single(b => b && b.GetType().FullName == "Cd.Duel.CloudeDuel");
                using var data = new SerializedObject(duel);
                Assert.AreEqual(Cloude, AssetDatabase.GetAssetPath(data.FindProperty("fighter").objectReferenceValue));
                Assert.AreEqual(BigFish, AssetDatabase.GetAssetPath(data.FindProperty("bigFish").objectReferenceValue));
                Assert.AreEqual("Assets/Finishers/InfiniteRice/InfiniteRice.prefab",
                    AssetDatabase.GetAssetPath(data.FindProperty("riceFinisher").objectReferenceValue));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
