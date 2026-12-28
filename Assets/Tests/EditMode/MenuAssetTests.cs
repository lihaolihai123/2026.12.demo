using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Cd.Combat.Tests
{
    public class MenuAssetTests
    {
        const string Menu = "Assets/Scenes/MainMenu.unity";
        static readonly string[] Stages = { "SunsetShrine", "CyberSakura", "RomanColosseum", "AutumnGorge",
                                           "PeachWeir", "GlacierWatch" };

        [Test]
        public void PhotonUsesMainlandChinaOnly()
        {
            var asset = AssetDatabase.LoadMainAssetAtPath("Assets/Photon/Fusion/Resources/PhotonAppSettings.asset");
            Assert.IsNotNull(asset);
            using var data = new SerializedObject(asset);
            var settings = data.FindProperty("AppSettings");
            Assert.IsTrue(settings.FindPropertyRelative("UseNameServer").boolValue);
            Assert.AreEqual("ns.photonengine.cn", settings.FindPropertyRelative("Server").stringValue);
            Assert.AreEqual("cn", settings.FindPropertyRelative("FixedRegion").stringValue);
            Assert.IsTrue(System.Guid.TryParse(settings.FindPropertyRelative("AppIdFusion").stringValue, out var id)
                          && id != System.Guid.Empty, "Missing Fusion AppId");
        }

        [Test]
        public void MainMenuHasCameraAndMatchingArt()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Menu);
            try
            {
                var menu = scene.GetRootGameObjects().SelectMany(go => go.GetComponents<MonoBehaviour>())
                    .Single(b => b && b.GetType().FullName == "Cd.Duel.DuelMenu");
                using var data = new SerializedObject(menu);
                foreach (string field in new[] { "menuCamera", "titleArt", "heroArt", "versusArt",
                                                "plazaArt", "storyArt", "fishArt" })
                    Assert.IsNotNull(data.FindProperty(field).objectReferenceValue, field);
                AssertOrder("maps", Stages);
                AssertOrder("faces", new[] { "Cloude", "BigFish" });

                void AssertOrder(string key, string[] names)
                {
                    var images = data.FindProperty(key);
                    Assert.AreEqual(names.Length, images.arraySize);
                    for (int i = 0; i < names.Length; i++)
                    {
                        var image = images.GetArrayElementAtIndex(i).objectReferenceValue;
                        Assert.IsInstanceOf<Texture2D>(image);
                        Assert.AreEqual(names[i], image.name);
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void PlayerLoadsMenuFirstAndCanReachAllArenas()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Assert.AreEqual(Menu, scenes.First());
            foreach (var stage in Stages)
            {
                var path = $"Assets/Scenes/{stage}.unity";
                CollectionAssert.Contains(scenes, path);
                var dependencies = AssetDatabase.GetDependencies(path);
                foreach (var prefab in new[] { "BigFish07", "Cloude07" })
                    CollectionAssert.Contains(dependencies, $"Assets/EFStudio/{prefab}.prefab");
            }
        }
    }
}
