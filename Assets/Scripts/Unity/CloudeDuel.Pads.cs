using Cd.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Cd.Duel.MenuCanvas;

namespace Cd.Duel
{
    public sealed partial class CloudeDuel
    {
        DuelPadInput firstPad, secondPad;
        DuelPadFeedback padFeedback;
        bool focusLost;
        int disconnected = -1;
        GameObject reconnect;

        internal bool WaitingForPad => !networkMovement && (disconnected >= 0 ||
            !State.IsRoundOver && (LocalPads.Missing(0) || !cpu && LocalPads.Missing(1)));

        void ResetPads()
        {
            padFeedback?.Stop();
            firstPad = secondPad = default;
            LocalPads.ClearDisplay();
        }

        void OnDisable()
        {
            padFeedback?.Stop();
            CloseFinishers();
            vfx?.ClearScene();
        }

        void LateUpdate()
        {
            if (padFeedback == null) return;
            if (MenuBlocksInput || focusLost || help || disconnected >= 0)
            {
                padFeedback.Stop();
                return;
            }
            padFeedback.Update(networkMovement ? clashDisplayTick : match.ClashTick, networkSeat);
        }

        void SampleLocalControls(Keyboard keyboard)
        {
            InputFrame a = default, b = default;
            if (keyboard != null) DuelControls.Sample(keyboard, ref a, ref b);
            // A single keyboard on either side gets WASD. Only a split keyboard
            // uses arrows and the number keys for the second player.
            if (!cpu && !LocalPads.KeyboardTwo(1)) b = a;
            if (LocalPads.Pad(0) is Gamepad onePad) a = firstPad.Sample(onePad);
            if (!cpu && LocalPads.Pad(1) is Gamepad twoPad) b = secondPad.Sample(twoPad);
            if (match.ClashTick > 0)
            {
                a = new InputFrame { NormalPressed = a.NormalPressed };
                b = new InputFrame { NormalPressed = b.NormalPressed };
            }
            first.SampleOffline(a, State.Player.State == FighterStateType.Parry,
                State.Player.State is FighterStateType.KnockedDown or FighterStateType.GettingUp);
            if (!cpu) second.SampleOffline(b, State.Rival.State == FighterStateType.Parry,
                State.Rival.State is FighterStateType.KnockedDown or FighterStateType.GettingUp);
        }

        void ChooseSoloDevice(Keyboard keyboard)
        {
            var active = LocalPads.Pad(0);
            var next = active;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) next = null;
            else if (!DuelPadInput.Active(active))
                foreach (var candidate in Gamepad.all)
                    if (DuelPadInput.Active(candidate)) { next = candidate; break; }
            if (next == active) return;
            LocalPads.Last = next;
            LocalPads.Assign(next, null, true);
            first = default;
            ResetPads();
            match.ClearBufferedAttacks();
        }

        bool HandleLocalDevices(Keyboard keyboard)
        {
            if (WaitingForPad)
            {
                if (disconnected < 0)
                {
                    disconnected = LocalPads.Missing(0) ? 0 : 1;
                    PauseLocal(true);
                    OpenReconnect();
                }
                else if (keyboard != null && keyboard.enterKey.wasPressedThisFrame)
                    RestoreSeat(null);
                else
                    foreach (var candidate in Gamepad.all)
                    {
                        if (candidate == LocalPads.Pad(1 - disconnected) || !LocalPads.Available(candidate) ||
                            !candidate.buttonSouth.wasPressedThisFrame) continue;
                        RestoreSeat(candidate);
                        break;
                    }
                return true;
            }
            if (cpu) ChooseSoloDevice(keyboard);
            else if (!DuelMenu.Instance)
            {
                // Directly opened maps have no assignment screen.
                foreach (var p in Gamepad.all)
                {
                    if (p == LocalPads.Pad(0) || p == LocalPads.Pad(1) || !DuelPadInput.Active(p)) continue;
                    if (LocalPads.Pad(0) == null) LocalPads.Assign(p, LocalPads.Pad(1), false);
                    else if (LocalPads.Pad(1) == null) LocalPads.Assign(LocalPads.Pad(0), p, false);
                    else break;
                    ClearInput();
                }
            }

            for (int i = 0; i < (cpu ? 1 : 2); i++)
            {
                var p = LocalPads.Pad(i);
                if (!LocalPads.Available(p)) continue;
                if (!DuelMenu.Instance)
                {
                    if (p.startButton.wasPressedThisFrame || p.selectButton.wasPressedThisFrame ||
                        help && p.buttonEast.wasPressedThisFrame)
                    {
                        help = !help;
                        if (standaloneMusic) standaloneMusic.Play(battleMusic, help ? .25f : .64f);
                        if (hud) hud.instructions.SetActive(help);
                        PauseLocal(help);
                        return true;
                    }
                    if (help && p.buttonNorth.wasPressedThisFrame)
                    {
                        Restart();
                        return true;
                    }
                }
                if (lessons == null && !help && State.IsRoundOver && finish > .5f &&
                    p.buttonSouth.wasPressedThisFrame && (State.Phase == MatchPhase.RoundEnded || !DuelMenu.Instance))
                {
                    Restart(nextRound: State.Phase == MatchPhase.RoundEnded);
                    return true;
                }
            }
            return false;
        }

        void RestoreSeat(Gamepad device)
        {
            LocalPads.Assign(disconnected == 0 ? device : LocalPads.Pad(0),
                disconnected == 1 ? device : LocalPads.Pad(1), cpu);
            LocalPads.Last = device;
            CloseReconnect();
            PauseLocal(help);
        }

        void CloseReconnect()
        {
            disconnected = -1;
            if (reconnect) Destroy(reconnect);
            reconnect = null;
        }

        // Independent overlay: finisher playback temporarily hides the normal HUD.
        void OpenReconnect()
        {
            reconnect = new GameObject("本地手柄断开", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            reconnect.transform.SetParent(transform, false);
            var canvas = reconnect.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = reconnect.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var dim = new GameObject("遮罩", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            dim.rectTransform.SetParent(reconnect.transform, false);
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.sizeDelta = Vector2.zero;
            dim.color = Alpha(Ink, .54f);
            var panel = new GameObject("设备恢复", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            panel.rectTransform.SetParent(reconnect.transform, false);
            panel.rectTransform.sizeDelta = new Vector2(790, 172);
            panel.color = Alpha(Ink, .97f);
            var font = hud && hud.mode ? hud.mode.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            void Line(string value, int y, int size, Color color)
            {
                var text = new GameObject("说明", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                text.rectTransform.SetParent(panel.transform, false);
                text.rectTransform.sizeDelta = new Vector2(765, 61);
                text.rectTransform.anchoredPosition = new Vector2(0, y);
                text.alignment = TextAnchor.MiddleCenter;
                text.font = font;
                text.fontSize = size;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 15;
                text.resizeTextMaxSize = size;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.color = color;
                text.text = value;
            }
            Line($"P{disconnected + 1}  手柄已断开    ·    对战已暂停", 32, 32, Gold);
            string keys = !cpu && LocalPads.Pad(1 - disconnected) == null
                ? "共用键盘（P1 用 WASD，P2 用方向键）" : "改用键盘（WASD）";
            Line("空闲手柄按 A / × 重新加入，或按 Enter " + keys, -29, 21, Ivory);
        }
    }
}
