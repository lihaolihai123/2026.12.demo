using UnityEngine;
using UnityEngine.InputSystem;
using static Cd.Duel.MenuCanvas;

namespace Cd.Duel
{
    public sealed partial class DuelMenu
    {
        static readonly string[] PadMoves = { "刺拳", "正踢", "升龙", "回旋踢", "格挡", "脉冲", "突破", "终结技确认" };
        const int RumbleRow = 8, StrengthRow = 9, DeadzoneRow = 10, ResetRow = 11;
        int settingRow, bindingCursor;
        bool capturingPad, resettingPad;
        string bindingNote;

        void BeginPadSettings()
        {
            settingRow = 0;
            capturingPad = resettingPad = false;
            bindingNote = "";
        }

        void ChangePadSetting(int row, int step = 0)
        {
            settingRow = row;
            bindingNote = "";
            switch (row)
            {
                case RumbleRow: PadLayout.ToggleVibration(); break;
                case StrengthRow: PadLayout.AdjustStrength(step); break;
                case DeadzoneRow: PadLayout.AdjustDeadzone(step); break;
                case ResetRow: resettingPad = true; break;
                default:
                    capturingPad = true;
                    bindingCursor = PadLayout.Position((PadAction)row);
                    break;
            }
            refresh = true;
        }

        void CancelPadDialog()
        {
            capturingPad = resettingPad = false;
            refresh = true;
        }

        void ResetPadSettings()
        {
            PadLayout.RestoreDefaults();
            bindingNote = "已恢复默认按键、震动和摇杆死区";
            CancelPadDialog();
        }

        void ChooseBinding(int position)
        {
            int other = PadLayout.Owner(position);
            PadLayout.Bind((PadAction)settingRow, position);
            bindingNote = other == settingRow ? "保留原按键" : PadMoves[settingRow] + " 与 " + PadMoves[other] + " 的按键已互换";
            CancelPadDialog();
        }

        void PadSettingsInput(Gamepad pad, Vector2Int direction, Keyboard keyboard)
        {
            bool enter = keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
            bool esc = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            int dx = direction.x, dy = -direction.y;
            if (keyboard != null)
            {
                if (keyboard.leftArrowKey.wasPressedThisFrame) dx = -1;
                if (keyboard.rightArrowKey.wasPressedThisFrame) dx = 1;
                if (keyboard.upArrowKey.wasPressedThisFrame) dy = -1;
                if (keyboard.downArrowKey.wasPressedThisFrame) dy = 1;
            }
            if (capturingPad)
            {
                // All eight combat buttons, including the usual cancel button, can be captured.
                if (esc) { CancelPadDialog(); return; }
                foreach (var device in Gamepad.all)
                {
                    if (!LocalPads.Available(device)) continue;
                    if (device.startButton.wasPressedThisFrame) { CancelPadDialog(); return; }
                    for (int pos = 0; pos < PadMoves.Length; pos++)
                    {
                        if (!PadLayout.Physical(device, pos).wasPressedThisFrame) continue;
                        LocalPads.Last = device;
                        ChooseBinding(pos);
                        return;
                    }
                }
                if (enter) ChooseBinding(bindingCursor);
                else if (dx != 0 || dy != 0)
                {
                    bindingCursor = (bindingCursor + (dy != 0 ? dy * 4 : dx) + PadMoves.Length) % PadMoves.Length;
                    refresh = true;
                }
                return;
            }
            if (esc || pad != null && pad.buttonEast.wasPressedThisFrame)
            {
                if (resettingPad) CancelPadDialog();
                else Back();
                return;
            }
            bool confirm = enter || pad != null && pad.buttonSouth.wasPressedThisFrame;
            if (resettingPad)
            {
                if (confirm) ResetPadSettings();
                return;
            }
            if (dy != 0)
            {
                settingRow = (settingRow + dy + ResetRow + 1) % (ResetRow + 1);
                refresh = true;
            }
            else if (confirm) ChangePadSetting(settingRow);
            else if (dx != 0)
            {
                if (settingRow < RumbleRow) settingRow = RumbleRow;
                else if (settingRow == ResetRow) settingRow = 0;
                else ChangePadSetting(settingRow, dx);
                refresh = true;
            }
        }

        void PadSettings()
        {
            var pad = MenuPad ?? Gamepad.current;
            ui.Fill(0, 0, 1280, 720, Alpha(Ink, .97f));
            ui.Header("手柄设置", "CONTROLLER", pad == null ? "未连接手柄    /    可预设键位" : LocalPads.Name(pad));
            PanelBox(44, 106, 630, 533);
            ui.Label("战斗按键", 75, 122, 251, 53, 29, Ivory, Left, true);
            ui.Label(Online ? "仅本机生效    ·    对战继续计时" : "两位玩家共用    ·    自动保存", 323, 123, 319, 51, 18, Soft, Right);
            ui.Label("动作", 92, 176, 180, 35, 18, Gold, Left);
            ui.Label("默认", 340, 176, 122, 35, 18, Gold);
            ui.Label("当前", 483, 176, 122, 35, 18, Gold);
            for (int i = 0; i < PadMoves.Length; i++)
            {
                int row = i, y = 214 + i * 47;
                bool hot = row == settingRow;
                ui.Fill(72, y, 574, 43, hot ? Gold : Panel);
                ui.Label(PadMoves[row], 92, y, 221, 43, 22, hot ? Ink : Ivory, Left);
                ui.Label(PadLayout.Label(pad, row), 340, y, 122, 43, 21, hot ? Ink : Soft);
                ui.Label(PadLayout.Key(pad, (PadAction)row), 483, y, 122, 43, 24, hot ? Ink : Cyan, Center, true);
                ui.Hit(PadMoves[row], 72, y, 574, 43, () => ChangePadSetting(row));
            }
            ui.Label(string.IsNullOrEmpty(bindingNote) ? "选择一项即可换键，菜单按键固定。" : bindingNote,
                78, 593, 565, 33, 18, Cyan, Left);

            PanelBox(696, 106, 540, 533);
            ui.Label("操作反馈", 726, 122, 451, 53, 29, Ivory, Left, true);
            ui.Label("手柄震动", 731, 186, 200, 47, 22, settingRow == RumbleRow ? Gold : Ivory, Left);
            ui.Button(PadLayout.Vibration ? "开启" : "关闭", 948, 187, 246, 45,
                () => ChangePadSetting(RumbleRow), settingRow == RumbleRow, 21);
            PadSettingValue(StrengthRow, "震动强度", 247, PadLayout.StrengthPercent);
            PadSettingValue(DeadzoneRow, "左摇杆死区", 308, PadLayout.DeadzonePercent);
            ui.Label(settingRow == StrengthRow ? "调节强度会开启震动，实际效果取决于手柄。" : "摇杆松开后仍会移动时，可适当增大死区。",
                731, 364, 467, 38, 18, Soft, Left);
            ui.Fill(731, 419, 463, 1, Alpha(Gold, .55f));
            string finish = PadLayout.Key(pad, PadAction.Finish);
            ui.Label("爆气", 731, 437, 130, 41, 21, Ivory, Left);
            ui.Label(PadLayout.Key(pad, PadAction.Breakthrough) + "  +  " + finish + "    同按", 871, 437, 322, 41, 21, Cyan, Right);
            ui.Label("终结技", 731, 483, 130, 41, 21, Ivory, Left);
            ui.Label("搓一次  +  " + finish, 871, 483, 322, 41, 21, Cyan, Right);
            ui.Button("恢复手柄默认设置", 731, 554, 463, 52, () => ChangePadSetting(ResetRow), settingRow == ResetRow);
            string ok = Nav("A", "Enter");
            PadFooter("↑ ↓  选择    /    ← →  调节    /    " + ok + "  确认", Back);
            if (capturingPad || resettingPad) PadSettingsDialog(pad, ok);
        }

        void PadSettingValue(int row, string label, int y, int percent)
        {
            bool hot = settingRow == row;
            ui.Label(label, 731, y, 207, 46, 22, hot ? Gold : Ivory, Left);
            ui.Button("−", 948, y, 62, 46, () => ChangePadSetting(row, -1), hot);
            ui.Label(percent + "%", 1012, y, 118, 46, 23, hot ? Gold : Cyan);
            ui.Button("+", 1132, y, 62, 46, () => ChangePadSetting(row, 1), hot);
        }

        void PadSettingsDialog(Gamepad pad, string ok)
        {
            ui.Fill(0, 0, 1280, 720, Alpha(Ink, .9f)).raycastTarget = true;
            if (resettingPad)
            {
                PanelBox(311, 213, 658, 294);
                ui.Label("恢复手柄默认设置？", 337, 239, 606, 64, 32, Ivory, Center, true);
                ui.Label("本机的按键、震动与摇杆死区将一并恢复。", 333, 310, 614, 44, 20, Soft);
                string cancel = Nav("B", "Esc");
                ui.Button(cancel + "   取消", 373, 389, 249, 56, CancelPadDialog);
                ui.Button(ok + "   恢复默认", 658, 389, 249, 56, ResetPadSettings, true);
                return;
            }
            PanelBox(283, 152, 714, 416);
            ui.Label("为「" + PadMoves[settingRow] + "」选择按键", 310, 176, 660, 58, 31, Ivory, Center, true);
            ui.Label("直接按下新按键，或用方向键选择后按 Enter。原动作将互换。", 306, 233, 668, 40, 19, Soft);
            for (int i = 0; i < PadMoves.Length; i++)
            {
                int position = i, x = 320 + i % 4 * 164, y = 292 + i / 4 * 83;
                string key = PadLayout.Label(pad, position);
                string current = PadMoves[PadLayout.Owner(position)];
                ui.Button(key + "\n" + current, x, y, 148, 72, () => ChooseBinding(position), position == bindingCursor, 21);
            }
            string menu = pad == null ? "Esc" : LocalPads.Label(pad, "Menu") + " / Esc";
            ui.Button(menu + "   取消", 483, 485, 314, 50, CancelPadDialog, false, 19);
        }
    }
}
