using System;
using UnityEngine;
using UnityEngine.InputSystem;
using static Cd.Duel.MenuCanvas;

namespace Cd.Duel
{
    public sealed partial class DuelMenu
    {
        const string HexDigits = "0123456789ABCDEF";
        bool codePadOpen, confirmExit;
        string enteredCode = "";
        int hexIndex;

        // Room codes are always CN- followed by exactly ten hex digits.
        // Use the same Connect validation as the keyboard and paste paths.
        void JoinOrEditCode()
        {
            if (MenuPad != null && invite.Length != 13) OpenRoomKeypad();
            else Connect(false, false);
        }

        void OpenRoomKeypad()
        {
            enteredCode = "";
            string value = invite.Trim().ToUpperInvariant();
            if (value.StartsWith("CN-", StringComparison.Ordinal)) value = value.Substring(3);
            if (value.Length <= 10 && System.Text.RegularExpressions.Regex.IsMatch(value, "^[0-9A-F]*$"))
                enteredCode = value;
            hexIndex = 0;
            focusCode = codePadOpen = refresh = true;
            message = "";
        }

        void CloseRoomKeypad()
        {
            invite = enteredCode.Length == 0 ? "" : "CN-" + enteredCode;
            codePadOpen = false;
            refresh = true;
            message = "";
        }

        void TypeDigit(char c)
        {
            c = char.ToUpperInvariant(c);
            if (enteredCode.Length == 10 || HexDigits.IndexOf(c) < 0) return;
            enteredCode += c;
            message = "";
            refresh = true;
        }

        void EraseDigit()
        {
            if (enteredCode.Length != 0) enteredCode = enteredCode.Substring(0, enteredCode.Length - 1);
            message = "";
            refresh = true;
        }

        void JoinByDigits()
        {
            if (enteredCode.Length != 10)
            {
                message = "还需输入 " + (10 - enteredCode.Length) + " 位";
                refresh = true;
                return;
            }
            CloseRoomKeypad();
            Connect(false, false);
        }

        void ReadRoomKeypad(Gamepad pad, Vector2Int d, Keyboard k)
        {
            if (pad?.buttonEast.wasPressedThisFrame == true || k?.escapeKey.wasPressedThisFrame == true)
            { CloseRoomKeypad(); return; }
            if (pad?.buttonNorth.wasPressedThisFrame == true || k != null && k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame)
            {
                PasteCode();
                OpenRoomKeypad();
                if (enteredCode.Length != 10) message = "请粘贴完整房间码";
                return;
            }
            if (pad?.buttonWest.wasPressedThisFrame == true || k?.backspaceKey.wasPressedThisFrame == true)
            { EraseDigit(); return; }
            if (pad?.startButton.wasPressedThisFrame == true || k?.enterKey.wasPressedThisFrame == true ||
                k?.numpadEnterKey.wasPressedThisFrame == true)
            { JoinByDigits(); return; }
            if (pad?.buttonSouth.wasPressedThisFrame == true)
            {
                if (enteredCode.Length == 10) JoinByDigits();
                else TypeDigit(HexDigits[hexIndex]);
                return;
            }
            if (d == Vector2Int.zero) return;
            int x = (hexIndex % 4 + d.x + 4) % 4;
            int y = (hexIndex / 4 - d.y + 4) % 4;
            hexIndex = y * 4 + x;
            refresh = true;
        }

        void RoomKeypad()
        {
            ui.Fill(0,0,1280,720,Alpha(Ink,.9f)).raycastTarget = true;
            PanelBox(328,64,624,592);
            ui.Label("加入好友房间",360,86,560,48,32,Ivory,Center,true);
            ui.Label("CN-" + enteredCode.PadRight(10, '·'),360,144,560,60,35,Gold,Center,true);
            bool full = enteredCode.Length == 10;
            for (int i = 0; i < 16; i++)
            {
                char c = HexDigits[i];
                ui.Button(c.ToString(),390+i%4*128,219+i/4*68,116,58,
                    () => TypeDigit(c), i == hexIndex && !full, 24);
            }
            string note = full ? $"房间码已填好，按 {Nav("A","Enter")} 加入房间" :
                MenuPad == null ? "可用键盘输入 10 位数字或字母 A–F，前缀已填好" :
                $"方向键选择    {Nav("A","")} 输入    {Nav("Y","")} 粘贴    {Nav("Menu","")} 加入";
            ui.Label(message == "" ? note : message,350,492,580,48,20,message == "" ? Soft : Coral);
            ui.Button(Nav("B","Esc") + "  返回",390,551,145,57,CloseRoomKeypad,false,18);
            ui.Button(Nav("X","退格") + "  删除",546,551,145,57,EraseDigit,false,18);
            ui.Button((full ? Nav("A","Enter") + "  " : "") + "加入房间",702,551,188,57,JoinByDigits,full,21);
        }

        static Vector2 PlazaDirection(Gamepad p)
        {
            if (!LocalPads.Available(p)) return Vector2.zero;
            Vector2 d = p.dpad.ReadValue();
            if (d == Vector2.zero)
            {
                d = p.leftStick.ReadUnprocessedValue();
                if (d.sqrMagnitude <= PadLayout.Deadzone * PadLayout.Deadzone) return Vector2.zero;
            }
            return new Vector2(d.x, -d.y);
        }

        // Guest cannot request rematch, but can always reselect or leave.
        int FirstResult => !ranked && Online && !room.Host ? 1 : 0;
        void ShiftResult(int dx)
        {
            int first = FirstResult, count = 3 - first;
            resultIndex = first + (resultIndex - first + dx + count) % count;
            refresh = true;
        }

        void PickResult(int choice)
        {
            if (choice == 0) Rematch();
            else if (ranked && choice == 1) { boardPage = 0; Leave(Page.Ladder); }
            else if (ranked || choice == 1) ReturnToSelect();
            else if (Online) ExitPrompt();
            else Leave(Page.Home);
        }

        void AcceptExit()
        {
            if (!confirmExit) Back();
            else if (ranked) Concede();
            else Leave(Page.Home);
        }
    }
}
