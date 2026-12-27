using System;
using ArenaDemo.Networking;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Cd.Duel.MenuCanvas;

namespace Cd.Duel
{
    public sealed partial class DuelMenu
    {
        Keyboard typing;
        void WatchKeyboard()
        {
            if (typing == Keyboard.current) return;
            if (typing != null) typing.onTextInput -= TypeCode;
            typing = Keyboard.current;
            if (typing != null) typing.onTextInput += TypeCode;
        }
        void HandleKeys(Keyboard k)
        {
            if (k.escapeKey.wasPressedThisFrame && page != Page.Standby) { Back(); return; }
            int dy = (k.downArrowKey.wasPressedThisFrame ? 1 : 0) - (k.upArrowKey.wasPressedThisFrame ? 1 : 0);
            int dx = (k.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (k.leftArrowKey.wasPressedThisFrame ? 1 : 0);
            bool enter = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
            switch (page)
            {
                case Page.Title: if (enter || k.spaceKey.wasPressedThisFrame) Show(Page.Home); break;
                case Page.Home:
                    if (k.bKey.wasPressedThisFrame) { OpenLadder(); break; }
                    if (k.fKey.wasPressedThisFrame) Flip();
                    if (dy != 0) { menuIndex = (menuIndex + dy + Modes.Length) % Modes.Length; refresh = true; message = ""; }
                    if (enter) OpenMode(menuIndex);
                    break;
                case Page.Rank:
                    if (dx != 0) { rankHero = 1 - rankHero; refresh = true; }
                    if (k.bKey.wasPressedThisFrame) OpenLadder();
                    else if (enter) JoinQueue();
                    break;
                case Page.Ladder:
                    if (dx != 0) ShiftBoard(dx);
                    if (k.rKey.wasPressedThisFrame) directory.Connect();
                    else if (enter) Back();
                    break;
                case Page.Friends:
                    if (k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame) PasteCode();
                    if (k.backspaceKey.wasPressedThisFrame && invite.Length > 0)
                    { invite = invite.Substring(0, invite.Length - 1); refresh = true; }
                    if (k.tabKey.wasPressedThisFrame) { focusCode = !focusCode; refresh = true; }
                    if (enter) Connect(false, !focusCode);
                    break;
                case Page.Pads:
                    if (enter) JoinSeat(null);
                    else if (k.fKey.wasPressedThisFrame) SwapSeats();
                    else if (k.backspaceKey.wasPressedThisFrame) CancelSeat(null);
                    break;
                case Page.Select:
                    if (k.hKey.wasPressedThisFrame) { optionsBack = page; Show(Page.Keys); }
                    else if (k.mKey.wasPressedThisFrame && (!Online || room.Host)) Show(Page.Stage);
                    else if (k.fKey.wasPressedThisFrame && !Online) { seat = 1 - seat; refresh = true; }
                    else if (dx != 0) Pick(1 - Picks[seat]);
                    else if (enter) Accept();
                    break;
                case Page.Stage:
                    if (dx != 0) ChooseMap((map + dx + MapCount) % MapCount, false); else if (enter) Back();
                    break;
                case Page.Plaza:
                    if (enter) Sit();
                    if (k.gKey.wasPressedThisFrame && Table) Table.Send(RoomOp.Greet);
                    break;
                case Page.Story: if (enter) NextLine(); break;
                case Page.Options:
                    AdjustOptions(new Vector2Int(dx, -dy), enter);
                    break;
                case Page.Battle:
                    if (k.f1Key.wasPressedThisFrame) { Pause(); PauseAction(1); }
                    break;
                case Page.Pause:
                    if (dy != 0) { int len = PauseLabels.Length; pauseIndex = (pauseIndex + dy + len) % len; refresh = true; }
                    if (enter) PauseAction(pauseIndex); break;
                case Page.Keys: if (k.f1Key.wasPressedThisFrame) Back(); break;
                case Page.Results:
                    if (dx != 0) ShiftResult(dx);
                    if (enter) PickResult(resultIndex);
                    else if (k.rKey.wasPressedThisFrame && FirstResult == 0) Rematch();
                    break;
                case Page.Confirm:
                    if (dx != 0) { confirmExit = dx > 0; refresh = true; }
                    if (enter) AcceptExit();
                    break;
            }
        }

        readonly RectTransform[] pins = new RectTransform[4];
        readonly Text[] greetings = new Text[4];
        readonly PlayerRef[] seen = new PlayerRef[4];
        Vector2 plazaPoint;
        float nextMove;
        bool positioned;
        void Sit()
        {
            if (!Table) return;
            if (!room.Host && snapshot.Guest == PlayerRef.None) Table.Send(RoomOp.Sit);
            else { message = room.Host ? "你是房主，等待其他玩家挑战。" : "对战台已有两位玩家，请稍候。"; refresh = true; }
        }
        void Plaza()
        {
            if (!Table) return;
            int count = 0;
            ui.Art(plazaArt, 0, 82, 1280, 241, 0, .143f, 1, .194f);
            ui.Art(plazaArt, 0, 323, 1280, 340, .268f, .688f, .464f, .229f);
            ui.Fade(0, 257, 1280, 66, Alpha(Ink, .8f));
            ui.Fill(0, 322, 1280, 2, Gold);
            ui.Fade(0, 465, 1280, 198, Ink);
            for (int i = 0; i < 4; i++)
            {
                var v = Table.Visitors[i]; seen[i] = v.Player;
                if (v.Player == PlayerRef.None) continue;
                count++;
                bool mine = v.Player == room.Runner.LocalPlayer;
                var badge = ui.Fill(0, 0, 128, 126, Alpha(Ink, .94f)).rectTransform;
                pins[i] = badge;
                void Pin(RectTransform t)
                {
                    var pos = t.anchoredPosition; t.SetParent(badge, false); t.anchoredPosition = pos;
                }
                Pin(ui.Fill(2, 2, 124, 91, mine ? Gold : Soft).rectTransform);
                Pin(ui.Art(faces[(i + 1) % 2], 4, 4, 120, 87, 0, .085f, 1, .73f).rectTransform);
                Pin(ui.Label(mine ? "旅行者 · 你" : "旅行者 " + (i + 1), 2, 90, 124, 35, 17, mine ? Gold : Ivory, Center, true).rectTransform);
                var greet = ui.Label("你好！", -4, -47, 136, 44, 22, Cyan, Center, true);
                greet.gameObject.AddComponent<Outline>().effectColor = Ink;
                Pin(greet.rectTransform); greetings[i] = greet;
                badge.anchoredPosition = new Vector2(v.Position.x - 64, 63 - v.Position.y);
                greet.enabled = !v.Greeting.ExpiredOrNotRunning(room.Runner);
                if (mine && !positioned) { plazaPoint = v.Position; positioned = true; }
            }
            ui.Header("空岛广场", "SKY LOBBY", room.Code + "     /     " + count + " 人 · 4 席");
            ui.Button(room.Host ? "房主等待挑战" : snapshot.Guest == PlayerRef.None ? "挑战房主" : "对战进行中", 491, 277, 298, 61, Sit, true);
            ui.Button(Nav("X","G") + "   打招呼", 1001, 588, 226, 53, () => Table.Send(RoomOp.Greet));
            ui.Label(message == "" ? $"同区自动入场  ·  房主守擂，挑战者按 {Nav("A","Enter")} 入座。" : message, 45, 582, 909, 60, 21, Ivory, Left);
            PadFooter((MenuPad == null ? "WASD" : "左摇杆 / 十字键") +
                $"   移动    /    {Nav("X","G")}   打招呼    /    {Nav("A","Enter")}   对战台    ·    房主离开将解散广场。", Back, "离开");
        }
        void UpdatePlaza(Keyboard k)
        {
            if (refresh) return;
            for (int i = 0; i < 4; i++)
            {
                var visitor = Table.Visitors[i];
                if (seen[i] != visitor.Player) { refresh = true; return; }
                if (visitor.Player == PlayerRef.None) continue;
                var pos = visitor.Position;
                if (visitor.Player == room.Runner.LocalPlayer)
                {
                    var d = PlazaDirection(MenuPad);
                    if (d == Vector2.zero && k != null)
                        d = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.sKey.isPressed ? 1 : 0) - (k.wKey.isPressed ? 1 : 0));
                    plazaPoint += d.normalized * (Time.unscaledDeltaTime * 300);
                    plazaPoint.x = Mathf.Clamp(plazaPoint.x, 86, 1194); plazaPoint.y = Mathf.Clamp(plazaPoint.y, 404, 519);
                    if (Time.unscaledTime >= nextMove && (plazaPoint - pos).sqrMagnitude > 1)
                    {
                        nextMove = Time.unscaledTime + .09f;
                        Table.Send(RoomOp.Move, 0, plazaPoint);
                    }
                    pos = plazaPoint;
                }
                pins[i].anchoredPosition = new Vector2(pos.x - 64, 63 - pos.y);
                greetings[i].enabled = !visitor.Greeting.ExpiredOrNotRunning(room.Runner);
            }
        }
    }
}
