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
            var before = head.position;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.J));
            yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            float reach = 0, recoil = 0;
            for(int i=0; i<29; i++)
            {
                yield return null;
                reach = Mathf.Max(reach, hand.position.x - a.transform.position.x);
                recoil = Mathf.Max(recoil, (head.position-before).magnitude);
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
