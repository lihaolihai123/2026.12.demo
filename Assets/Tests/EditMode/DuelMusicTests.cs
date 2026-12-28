using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Cd.Combat.Tests
{
    public class DuelMusicTests
    {
        [TestCase("MainMenu", "樱庭刃决富士巅")]
        [TestCase("AutumnGorge", "樱庭刃决富士巅")]
        [TestCase("SunsetShrine", "樱庭刃决富士巅")]
        [TestCase("CyberSakura", "霓虹竞技场的冷脉冲")]
        [TestCase("RomanColosseum", "罗马竞技场")]
        [TestCase("PeachWeir", "樱庭刃决富士巅")]
        [TestCase("GlacierWatch", "霓虹竞技场的冷脉冲")]
        public void SceneHasMusicAndCombatSounds(string sceneName, string song)
        {
            var scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/{sceneName}.unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                Assert.AreEqual(1, roots.Sum(g => g.GetComponentsInChildren<AudioListener>().Count(l => l.enabled)));
                bool menu = sceneName == "MainMenu";
                var controller = roots.SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>())
                    .Single(b => b && b.GetType().Name == (menu ? "DuelMenu" : "CloudeDuel"));
                using var settings = new SerializedObject(controller);
                var music = settings.FindProperty(menu ? "menuMusic" : "battleMusic").objectReferenceValue as AudioClip;
                Assert.IsNotNull(music);
                StringAssert.Contains(song, music.name);
                Assert.AreEqual(AudioClipLoadType.Streaming, music.loadType);
                Assert.AreEqual(2, music.channels);
                Assert.Greater(music.length, 140f);
                var bank = settings.FindProperty("sounds").objectReferenceValue;
                Assert.IsNotNull(bank);
                using var data = new SerializedObject(bank);
                foreach (var field in new[] { "punch", "kick", "guard", "swing", "freeze" })
                {
                    var fx = data.FindProperty(field).objectReferenceValue as AudioClip;
                    Assert.IsNotNull(fx, field);
                    Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, fx.loadType);
                    Assert.IsTrue(fx.preloadAudioData);
                    Assert.Greater(fx.length, .1f);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
