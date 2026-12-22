using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cd.Combat.Tests
{
    public class FighterAssetTests
    {
        [TestCase("Cloude")]
        [TestCase("BigFishCombat")]
        public void DuelPrefabSupportsAllCombatPoses(string prefabName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Prefabs/Characters/{prefabName}.prefab");
            Assert.IsNotNull(prefab);
            var controller = prefab.GetComponent<Animator>().runtimeAnimatorController;
            Assert.IsNotNull(controller);
            var clips = controller.animationClips.ToDictionary(clip => clip.name);
            foreach (string name in new[] { "Ready", "Advance", "Retreat", "Crouch", "Guard", "Jump" })
                Assert.IsTrue(clips.ContainsKey(name), name);

            foreach (var id in new[] { MoveId.Normal, MoveId.Heavy, MoveId.Kick, MoveId.Roundhouse, MoveId.Ultimate })
            {
                var move = Strike.Get(id);
                Assert.IsTrue(clips.TryGetValue(move.Clip, out var clip), move.Clip);
                Assert.GreaterOrEqual(Mathf.RoundToInt(clip.length * MatchRules.FramesPerSecond),
                    move.Frames - 1, move.Clip);
            }

            foreach (var clip in clips.Values)
            {
                var paths = AnimationUtility.GetCurveBindings(clip)
                    .Where(b => b.type == typeof(Transform) && b.path.Length > 0)
                    .Select(b => b.path).Distinct().ToArray();
                Assert.IsTrue(paths.Any(path => path.EndsWith("/Hips")), clip.name);
                foreach (var path in paths)
                    Assert.IsNotNull(prefab.transform.Find(path), $"{clip.name} / {path}");
            }
        }
    }
}
