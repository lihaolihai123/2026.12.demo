using System;
using UnityEngine;
using UnityEngine.InputSystem;
using static Cd.Duel.MenuCanvas;

namespace Cd.Duel
{
    public sealed partial class DuelMenu
    {
        // Navigation stays fixed even if the player rebinds every attack.
        Gamepad MenuPad => LocalPads.Available(LocalPads.Last) ? LocalPads.Last : null;
        string Nav(string button, string keyboard) => MenuPad == null ? keyboard : LocalPads.Label(MenuPad, button);
        int optionIndex, resultIndex;

        void PadFooter(string info, Action back, string name = "返回")
        {
            ui.Footer(info, null);
            if (back != null) ui.Button(Nav("B", "Esc") + "   " + name, 1055, 671, 190, 39, back, false, 18);
        }

        static int ControllerSeat(Gamepad p) =>
            p == LocalPads.Pad(0) ? 0 : p == LocalPads.Pad(1) ? 1 : -1;

        Gamepad ReadMenuPad(out Vector2Int direction)
        {
            direction = default;
            foreach (var p in Gamepad.all)
            {
                if (!LocalPads.Available(p)) continue;
                if (page == Page.Battle)
                {
                    // Battle input owns face buttons, directions and skill chords.
                    if ((Online || Cpu || ControllerSeat(p) >= 0) && (p.startButton.wasPressedThisFrame || p.selectButton.wasPressedThisFrame))
                        return p;
                    continue;
                }
                // A replacement pad must still be able to leave the pause/results
                // screens. It must claim the missing seat before it can fight.
                if (!Online && !Cpu && (page == Page.Select || page == Page.Stage || HasBattle && page != Page.PadOptions)
                    && ControllerSeat(p) < 0 && !LocalPads.Missing(0) && !LocalPads.Missing(1)) continue;
                var d = LocalPads.MenuDirection(p);
                if (page == Page.Plaza && PlazaDirection(p) != Vector2.zero) return p;
                if (d == Vector2Int.zero && !p.buttonSouth.wasPressedThisFrame && !p.buttonEast.wasPressedThisFrame &&
                    !p.buttonWest.wasPressedThisFrame && !p.buttonNorth.wasPressedThisFrame &&
                    !p.leftShoulder.wasPressedThisFrame && !p.rightShoulder.wasPressedThisFrame &&
                    !p.startButton.wasPressedThisFrame && !p.selectButton.wasPressedThisFrame &&
                    !p.leftTrigger.wasPressedThisFrame && !p.rightTrigger.wasPressedThisFrame) continue;
                direction = d;
                return p;
            }
            return null;
        }

        bool HandleMenuInput(Keyboard keyboard)
        {
            if (page == Page.Standby) return false;
            if (!Online && page == Page.Battle && HasBattle && Battle.WaitingForPad) return true;
            if (!Online && (page == Page.Select || page == Page.Stage))
            {
                if (LocalPads.Missing(0) || (!Cpu && LocalPads.Missing(1)))
                {
                    if (!Cpu) { OpenSeats(restore:true); return true; }
                    LocalPads.Assign(MenuPad, null, true);
                    refresh = true;
                }
            }
            if (page == Page.Pads) CheckSeats();
            var pad = ReadMenuPad(out var d);
            // In combat the network sampler owns automatic switching and handles
            // hot unplug without ever pausing the room or taking the other seat.
            if (Online && page == Page.Battle && pad == null &&
                !(keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.f1Key.wasPressedThisFrame)))
                return false;
            bool keyboardActive = keyboard != null && keyboard.anyKey.wasPressedThisFrame;
            if (pad != null || keyboardActive || LocalPads.Last != null && !LocalPads.Available(LocalPads.Last))
            {
                var last = LocalPads.Last;
                LocalPads.Last = pad;
                if (pad != last && page != Page.Battle) refresh = true;
                if (Online && LocalPads.Pad(0) != pad)
                {
                    LocalPads.Assign(pad, null, true);
                    if (room.Session) room.Session.ClearMenuInput();
                }
                else if (Cpu && (page == Page.Select || page == Page.Stage) && LocalPads.Pad(0) != pad)
                { LocalPads.Assign(pad, null, true); refresh = true; }
            }
            if (page == Page.PadOptions) { PadSettingsInput(MenuPad, d, keyboard); return true; }
            if (page == Page.Friends && codePadOpen) { ReadRoomKeypad(pad, d, keyboard); return true; }
            if (!Online && page == Page.Select && !Cpu && !LocalPads.KeyboardTwo(1))
            { PickFromOwnSeats(keyboard); return true; }
            if (pad == null) return false;
            bool confirm = pad.buttonSouth.wasPressedThisFrame;
            bool cancel = pad.buttonEast.wasPressedThisFrame;
            bool alt = pad.buttonWest.wasPressedThisFrame;
            bool menu = pad.startButton.wasPressedThisFrame, view = pad.selectButton.wasPressedThisFrame;
            int shoulder = (pad.rightShoulder.wasPressedThisFrame ? 1 : 0) -
                (pad.leftShoulder.wasPressedThisFrame ? 1 : 0);
            if (page == Page.Pads)
            {
                if (cancel) CancelSeat(pad);
                else if (alt) SwapSeats();
                else if (joined == 3) { if (confirm) JoinSeat(pad); }
                else
                {
                    // A simultaneous pair of presses fills both slots but never
                    // doubles as the next page's confirmation.
                    foreach (var p in Gamepad.all)
                    {
                        if (joined == 3) break;
                        if (p.buttonSouth.wasPressedThisFrame) JoinSeat(p);
                    }
                    if (joined != 3 && keyboard != null &&
                        (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                        JoinSeat(null);
                }
                return true;
            }
            if (cancel && page != Page.Battle)
            {
                if (page == Page.Select && Online && (locked & (1 << seat)) != 0)
                { Ready(false); return true; }
                Back();
                return true;
            }
            switch (page)
            {
                case Page.Title:
                    if (confirm || menu) { menuIndex = 1; Show(Page.Home); }
                    break;
                case Page.Home:
                    if (alt) Flip();
                    if (d.y != 0)
                    {
                        menuIndex = (menuIndex - d.y + Modes.Length) % Modes.Length;
                        refresh = true; message = "";
                    }
                    if (pad.buttonNorth.wasPressedThisFrame) OpenLadder();
                    else if (confirm) OpenMode(menuIndex);
                    break;
                case Page.Friends:
                    if (d.y != 0) { focusCode = !focusCode; refresh = true; }
                    if (pad.buttonNorth.wasPressedThisFrame) PasteCode();
                    else if (alt) OpenRoomKeypad();
                    else if (confirm)
                    {
                        if (focusCode) JoinOrEditCode();
                        else Connect(false, true);
                    }
                    break;
                case Page.Plaza:
                    if (confirm) Sit();
                    else if (alt && Table) Table.Send(ArenaDemo.Networking.RoomOp.Greet);
                    break;
                case Page.Rank:
                    if (d.x != 0) { rankHero = 1 - rankHero; refresh = true; }
                    if (alt) OpenLadder();
                    else if (confirm) JoinQueue();
                    break;
                case Page.Ladder:
                    if (d.x != 0 || shoulder != 0) ShiftBoard(d.x != 0 ? d.x : shoulder);
                    if (alt) directory.Connect();
                    else if (confirm) Back();
                    break;
                case Page.Story:
                    if (alt) StoryFight(); else if (confirm) NextLine();
                    break;
                case Page.Select:
                    if (view) { optionsBack = page; Show(Page.Keys); }
                    else if (shoulder != 0 && (!Online || room.Host)) Show(Page.Stage);
                    else if (alt && Online && !room.Plaza) CopyCode();
                    else if (alt && Cpu) { seat = 1 - seat; refresh = true; }
                    else if (d.x != 0 || confirm)
                    {
                        if (confirm) Accept(); else Pick(1 - Picks[seat]);
                    }
                    break;
                case Page.Stage:
                    int delta = shoulder != 0 ? shoulder : d.x;
                    if (delta != 0) ChooseMap((map + delta + MapCount) % MapCount, false);
                    else if (confirm) Back();
                    break;
                case Page.Battle:
                    if (menu || view)
                    {
                        if (Cpu && LocalPads.Pad(0) != pad) LocalPads.Assign(pad, null, true);
                        Pause();
                        if (view) PauseAction(1);
                    }
                    break;
                case Page.Pause:
                    if (menu) Resume();
                    else if (view) PauseAction(1);
                    else if (confirm) PauseAction(pauseIndex);
                    else if (d.y != 0) { int len = PauseLabels.Length; pauseIndex = (pauseIndex - d.y + len) % len; refresh = true; }
                    break;
                case Page.Keys:
                    if (view || confirm) Back();
                    break;
                case Page.Options:
                    AdjustOptions(d, confirm);
                    break;
                case Page.Results:
                    if (d.x != 0) ShiftResult(d.x);
                    if (confirm) PickResult(resultIndex);
                    break;
                case Page.Confirm:
                    if (d.x != 0) { confirmExit = d.x > 0; refresh = true; }
                    if (confirm) AcceptExit();
                    break;
            }
            return true;
        }

        // Unlike a shared keyboard, each assigned device owns one character.
        // Evaluate both players before deciding whether this frame can start a match.
        void PickFromOwnSeats(Keyboard keyboard)
        {
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame) { Back(); return; }
                if (keyboard.mKey.wasPressedThisFrame) { Show(Page.Stage); return; }
                if (keyboard.hKey.wasPressedThisFrame) { optionsBack = page; Show(Page.Keys); return; }
            }
            bool readyAtStart = locked == 3, start = false;
            for (int i = 0; i < 2; i++)
            {
                var p = LocalPads.Pad(i);
                bool confirm, cancel, change;
                if (p != null)
                {
                    if (p.selectButton.wasPressedThisFrame) { optionsBack = page; Show(Page.Keys); return; }
                    if (p.leftShoulder.wasPressedThisFrame || p.rightShoulder.wasPressedThisFrame)
                    { Show(Page.Stage); return; }
                    change = LocalPads.MenuDirection(p).x != 0;
                    confirm = p.buttonSouth.wasPressedThisFrame;
                    cancel = p.buttonEast.wasPressedThisFrame;
                }
                else
                {
                    if (keyboard == null) continue;
                    change = keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame ||
                        keyboard.aKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame;
                    confirm = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
                    cancel = keyboard.backspaceKey.wasPressedThisFrame;
                }
                if (!confirm && !cancel && !change) continue;
                bool mine = (locked & (1 << i)) != 0;
                if (!cancel && !change && mine && !readyAtStart) continue;
                seat = i;
                if (cancel)
                {
                    if (!mine) { Back(); return; }
                    Ready(false);
                }
                else if (change) Pick(1 - Picks[i]);
                else if (readyAtStart) start = true;
                else if (!mine) Ready(true);
            }
            if (start && locked == 3) StartLoad();
        }

        void AdjustOptions(Vector2Int d, bool confirm)
        {
            if (d.y != 0) { optionIndex = (optionIndex - d.y + 8) % 8; refresh = true; return; }
            if (optionIndex < 3 && d.x != 0)
            {
                float v = optionIndex == 0 ? AudioListener.volume : optionIndex == 1 ? music.Volume : DuelEffects.Volume;
                SetVolume(optionIndex, Mathf.Clamp(Mathf.RoundToInt(v * 100) + 10 * d.x, 0, 100) / 100f);
            }
            else if (optionIndex == 3 && (confirm || d.x != 0 && Screen.fullScreen != (d.x > 0))) ToggleScreen();
            else if (optionIndex == 4 && (confirm || d.x != 0 && DuelVfxProfile.Reduced != (d.x > 0))) ToggleEffects();
            else if ((optionIndex == 5 || optionIndex == 6) && d.x != 0)
            { optionIndex = d.x < 0 ? 5 : 6; refresh = true; }
            else if (optionIndex == 5 && confirm) Show(Page.PadOptions);
            else if (optionIndex == 6 && confirm) { fromOptions = true; Show(Page.Keys); }
            else if (optionIndex == 7 && confirm) Back();
        }

        // A null slot with its bit set means a keyboard player. Both slots may
        // share the keyboard, but a physical gamepad can only claim one side.
        readonly Gamepad[] controllers = new Gamepad[2];
        int joined, padCount;

        void OpenSeats(bool restore = false)
        {
            joined = locked = seat = 0;
            for (int i = 0; i < 2; i++)
            {
                controllers[i] = null;
                if (!restore || LocalPads.Missing(i)) continue;
                joined |= 1 << i;
                controllers[i] = LocalPads.Pad(i);
            }
            padCount = Gamepad.all.Count;
            Show(Page.Pads);
        }

        void CheckSeats()
        {
            if (padCount != Gamepad.all.Count) { padCount = Gamepad.all.Count; refresh = true; }
            for (int i = 0; i < 2; i++)
                if (controllers[i] != null && !LocalPads.Available(controllers[i])) { DropSeat(i); message = "手柄已断开，按确认键重新加入。"; }
        }

        void DropSeat(int i)
        {
            joined &= ~(1 << i); controllers[i] = null; refresh = true; message = "";
        }

        void CancelSeat(Gamepad pad)
        {
            for (int i = 1; i >= 0; i--)
                if ((joined & (1 << i)) != 0 && controllers[i] == pad) { DropSeat(i); return; }
            Back();
        }

        void SwapSeats()
        {
            (controllers[0], controllers[1]) = (controllers[1], controllers[0]);
            joined = (joined >> 1) | ((joined & 1) << 1);
            refresh = true;
        }

        void JoinSeat(Gamepad pad, int preferred = -1)
        {
            CheckSeats();
            if (joined == 3)
            {
                if (pad != null && controllers[0] != pad && controllers[1] != pad) return;
                LocalPads.Assign(controllers[0], controllers[1], false);
                Show(Page.Select);
                return;
            }
            if (pad != null && (controllers[0] == pad || controllers[1] == pad))
            { message = "请用另一只手柄或按键盘 Enter 加入。"; refresh = true; return; }
            int i = preferred >= 0 ? preferred : (joined & 1) == 0 ? 0 : 1;
            controllers[i] = pad; joined |= 1 << i; refresh = true; message = "";
        }

        void Seats()
        {
            ui.Art(heroArt, 0, 0, 1280, 720);
            ui.Fill(0, 0, 1280, 720, Alpha(Ink, .83f));
            ui.Header("选择控制器", "LOCAL VS", "本地双人    /    已连接手柄 " + padCount);
            var example = MenuPad ?? Gamepad.current;
            string join = example == null ? "A" : LocalPads.Label(example, "A");
            ui.Label("按手柄 " + join + " 或键盘 Enter 加入，双方就绪后再次确认", 88, 114, 1104, 57, 27, Ivory, Center, true);
            for (int i = 0; i < 2; i++)
            {
                int n = i, x = i == 0 ? 81 : 717;
                bool ready = (joined & (1 << i)) != 0;
                Gamepad pad = controllers[i];
                Color color = ready ? i == 0 ? Cyan : Coral : Soft;
                PanelBox(x, 201, 482, 271);
                ui.Fill(x+28, 226, 64, 39, color);
                ui.Label((i + 1) + "P", x+28, 226, 64, 39, 24, Ink, Center, true);
                ui.Label(ready ? "已就绪" : "等待加入", x+111, 226, 340, 39, 23, color, Left, true);
                string device = !ready ? "空席" : LocalPads.Name(pad);
                ui.Label(device, x+28, 277, 426, 52, 26, Ivory, Center, true);
                string hint = !ready ? "可使用手柄或键盘" : pad != null ? "十字键  /  左摇杆" :
                    i == 1 && joined == 3 && controllers[0] == null ? "方向键  /  数字键" : "WASD  /  J K U I";
                ui.Label(hint, x+28, 332, 426, 40, 20, Soft);
                ui.Button(ready ? "取消加入" : "使用键盘", x+117, 394, 248, 48,
                    () => { if (ready) DropSeat(n); else JoinSeat(null, n); }, false, 20);
            }
            ui.Vs(640, 333, 109);
            ui.Label(message == "" ? "支持两只手柄、键盘搭配手柄，或两人共用键盘。" : message, 60, 492, 1160, 50, 21, Gold);
            ui.Button(Nav("X", "F") + "   交换席位", 313, 561, 261, 62, SwapSeats);
            ui.Button(joined == 3 ? Nav("A", "Enter") + "   选择角色" : "等待两位玩家加入", 596, 561, 371, 62,
                joined == 3 ? () => JoinSeat(null) : (Action)null, joined == 3);
            PadFooter("共用键盘时按两次 Enter 加入    /    " + Nav("B", "Backspace") + "   取消加入", Back, "主菜单");
        }
    }
}
