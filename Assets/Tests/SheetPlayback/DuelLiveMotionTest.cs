using System.Collections;
using System.Linq;
using Cd.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class DuelLiveMotionTest
{
    [UnityTest]
    public IEnumerator DuelActuallyPlaysBothNewRigs()
    {
        yield return SceneManager.LoadSceneAsync("SunsetShrine");
        var cam = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .Single(c => c && c.GetType().FullName == "Cd.Duel.CloudeDuel");
        var state = cam.GetType().GetProperty("State");
        MatchSnapshot Read() => (MatchSnapshot)state.GetValue(cam);
        var a = GameObject.Find("P1 · BigFish");
        var b = GameObject.Find("P2 · Cloude");
        Assert.NotNull(a); Assert.NotNull(b);
        Transform Bone(GameObject g, string n) => g.GetComponentsInChildren<Transform>(true).First(t=>t.name==n);
        var hand = Bone(a, "中指１.L");
        var head = Bone(b, "頭");
        int cap = Time.captureFramerate;
        var testSettings = InputSystem.settings;
        var previousFocus = testSettings.backgroundBehavior;
#if UNITY_EDITOR
        var previousMode = testSettings.editorInputBehaviorInPlayMode;
#endif
        testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        testSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        var keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.EnableDevice(keyboard);
        try
        {
            Time.captureFramerate = 60;
            int start = Read().Frame;
            for (int i = 0; i < 25; i++)
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D,Key.LeftArrow));
                yield return null;
            }
            Assert.Greater(Read().Frame, start + 12);
            Assert.Less(Read().Rival.X - Read().Player.X, 1);
            var shader = Resources.Load<Shader>("DuelStrokes");
            Assert.IsTrue(shader, "The battle stroke shader must be included");
            var host = GameObject.Find("战斗接触与余光");
            if (shader.isSupported) Assert.IsTrue(host, "Arena must prewarm one shared mesh");
            var strokes = host ? host.GetComponent<MeshRenderer>() : null;
            bool seen = false;
            if (strokes) Assert.IsFalse(strokes.enabled, "Closing distance is not a contact");
            var before = head.position;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.J));
            yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            float reach = 0, recoil = 0;
            for(int i=0; i<29; i++)
            {
                yield return null;
                if (strokes && strokes.enabled)
                {
                    Assert.Less(Read().Rival.Hp, 500, "No sparks during jab startup");
                    seen = true;
                }
                reach = Mathf.Max(reach, hand.position.x - a.transform.position.x);
                recoil = Mathf.Max(recoil, (head.position-before).magnitude);
            }
            if (strokes)
            {
                Assert.IsTrue(seen, "A landed jab must illuminate the contact");
                Assert.IsFalse(strokes.enabled, "The jab should have faded after recovery");
                Assert.AreSame(host, GameObject.Find("战斗接触与余光"));
            }
            Assert.Greater(reach,.6f);
            Assert.Greater(recoil,.035f);
            Assert.Less(Read().Rival.Hp,500);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.S));
            for(int i=0;i<10;i++) yield return null;
            Assert.Less(Bone(a,"頭").position.y, 1.17f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.H));
            for(int i=0;i<12;i++) yield return null;
            Assert.AreEqual(FighterStateType.Guard,Read().Player.State);
            Assert.Greater(hand.position.y,1.17f);
            // After the parry window the same pair should make a block, on
            // the same pooled renderer. Holding guard alone must not flash.
            if (strokes) Assert.IsFalse(strokes.enabled);
            double defense = Read().Player.Defense;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.H, Key.Digit1));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.H));
            bool shield = false;
            for (int i = 0; i < 25; i++)
            {
                yield return null;
                if (strokes && strokes.enabled)
                {
                    Assert.Less(Read().Player.Defense, defense);
                    shield = true;
                }
            }
            Assert.AreEqual(defense - 25, Read().Player.Defense, .0001);
            if (strokes)
            {
                Assert.IsTrue(shield, "A confirmed block must light the shield");
                Assert.IsFalse(strokes.enabled, "A held guard should not keep spawning effects");
                Assert.AreEqual(1, Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                    .Count(r => r.gameObject.name == "战斗接触与余光"));
            }
            Debug.Log($"DuelLive {Read().Frame-start} ticks, reach {reach:F3}, head motion {recoil:F3}, defender HP {Read().Rival.Hp}");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            testSettings.backgroundBehavior = previousFocus;
#if UNITY_EDITOR
            testSettings.editorInputBehaviorInPlayMode = previousMode;
#endif
            Time.captureFramerate = cap;
        }
    }
}
