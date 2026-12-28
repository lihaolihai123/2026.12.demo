using ArenaDemo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using static Cd.Duel.MenuCanvas;

namespace Cd.Duel
{
    public sealed partial class DuelMenu
    {
        bool Waiting => Online && snapshot.Guest == Fusion.PlayerRef.None;

        // Both model renders face right. Crop at the panel aspect before
        // mirroring so the result cards and featured panel keep the same proportions.
        UnityEngine.UI.RawImage FighterBanner(Texture2D art, Rect panel, Vector2 center, float span, bool mirror)
        {
            if (!art) return ui.Fill(panel.x, panel.y, panel.width, panel.height, Ink);
            float ratio = panel.width * art.height / (panel.height * art.width);
            float du = span * Mathf.Min(1f, ratio), dv = span * Mathf.Min(1f, 1f / ratio);
            float u = Mathf.Clamp(center.x - du * .5f, 0, 1 - du);
            float v = Mathf.Clamp(center.y - dv * .5f, 0, 1 - dv);
            return ui.Art(art, panel.x, panel.y, panel.width, panel.height,
                mirror ? u + du : u, v, mirror ? -du : du, dv);
        }

        void Face(int i, float x, float y, float w, float h, bool blank = false)
        {
            var img = FighterBanner(Picks[i] == 1 ? fishArt : versusArt, new Rect(x, y, w, h),
                new Vector2(.42f, .48f), .81f, mirror: i == 1);
            if (blank) img.color = Hex("27394A");
            ui.Fade(x, y + h * .50f, w, h * .5f + 1, Ink);
        }
        void Versus(bool loadingScreen)
        {
            ui.Fill(0, 82, 1280, 582, Ink);
            for (int i = 0; i < 2; i++)
            {
                bool absent = i == 1 && Waiting;
                Color tint = i == 0 ? Cyan : Coral;
                var align = i == 0 ? Left : Right;
                int x = i == 0 ? 53 : 787;
                Face(i, i * 640, 83, 640, 345, absent);
                string role = i == 0 ? "1P  ·  玩家一" : Cpu ? "2P  ·  电脑陪练" : "2P  ·  玩家二";
                if (!Online && !(Cpu && i == 1)) role = (i+1) + "P  ·  " + LocalPads.Name(LocalPads.Pad(i));
                if (Online) role = (i == 0 ? "1P  ·  房主" : "2P  ·  挑战者") +
                    (i == Seat ? "    /    你 · " + LocalPads.Name(LocalPads.Pad(0)) : "");
                if (ranked)
                {
                    var card = i == seat ? directory.Record.self : opponent;
                    role = (i == seat ? "你    " : "对手    ") + card.Tag + "   ·   " + card.Title + "  " + card.points;
                }
                ui.Label(role, x, 327, 440, 37, 22, tint, align, true);
                ui.Label(absent ? "等待好友" : Names[Picks[i]], x, 367, 440, 77, 57, Ivory, align, true);
                ui.Fill(x, 450, 440, 2, tint);
                bool yes = loadingScreen ? (!Online ? loadProgress >= 1 : (snapshot.Loaded & (1 << i)) != 0) : (locked & (1 << i)) != 0;
                string caption = absent ? "未加入" : loadingScreen ? (yes ? "加载完成" : "加载中 …") : yes ? "已锁定" : "选择中 …";
                ui.Label(caption, x, 458, 440, 40, 23, yes ? Cyan : tint, align);
                if (!absent)
                {
                    bool fish = Picks[i] == 1;
                    bool other = Online ? i != Seat : i == 1 && Cpu;
                    string input = other ? "满蓝" : DuelHud.CommandArrows(fish, i == 0 ? 1 : -1) +
                        " " + LocalPads.Key(Online ? 0 : i, PadAction.Finish);
                    ui.Label($"{input}  ·  {DuelHud.FinisherName(fish)}",
                        i == 0 ? x + 145 : x, 458, 295, 40, 21, Gold, i == 0 ? Right : Left);
                }
            }
            ui.Fill(639, 84, 2, 265, Gold);
            ui.Vs(640, 258, loadingScreen ? 180 : 134);
            ui.Art(maps[map], 544, 362, 192, 108);
            ui.Frame(544, 362, 192, 108, Gold, 2);
            ui.Label(MapNames[map], 495, 470, 290, 43, 22, Gold, Center, true);
        }
        void Selection()
        {
            Versus(false);
            string info = Online ? (room.Plaza ? "空岛对战台" : room.Code +
                (MenuPad == null ? "    复制房间码" : "    " + Nav("X","") + " 复制房间码")) : "本地对战    /    三局两胜";
            ui.Header("角色选择", "CHARACTER SELECT", info);
            if (Online && !room.Plaza) ui.Hit("复制房间码", 740, 4, 505, 69, CopyCode);
            if (!Online || room.Host) ui.Hit("选择场地", 528, 361, 224, 150, () => Show(Page.Stage));
            if (!Online)
            {
                ui.Hit("1P", 0, 86, 520, 408, () => { seat = 0; refresh = true; });
                ui.Hit("2P", 760, 86, 520, 408, () => { seat = 1; refresh = true; });
            }
            if (!Online || room.Host) ui.Button("选择场地", 57, 533, 200, 66, () => Show(Page.Stage));
            else ui.Label("房主选择场地", 53, 533, 220, 65, 22, Soft);
            ui.Label((seat + 1) + "P 选角", 276, 531, 103, 69, 21, seat == 0 ? Cyan : Coral, Center, true);
            for (int i = 0; i < 2; i++)
            {
                int hero = 1 - i, x = 399 + i * 115;
                ui.Art(faces[hero], x, 514, 99, 99);
                ui.Frame(x, 514, 99, 99, Picks[seat] == hero ? Gold : Soft, Picks[seat] == hero ? 5 : 1);
                for (int j = 0; j < 2; j++)
                {
                    if (Picks[j] != hero || j == 1 && Waiting) continue;
                    int px = j == 0 ? x - 5 : x + 64, py = j == 0 ? 508 : 591;
                    ui.Fill(px, py, 41, 27, j == 0 ? Cyan : Coral);
                    ui.Label((j + 1) + "P", px, py, 41, 27, 17, Ink, Center, true);
                }
                ui.Hit(Names[hero], x, 514, 99, 99, () => Pick(hero));
            }
            bool separate = !Online && !Cpu && !LocalPads.KeyboardTwo(1);
            if (!Online) ui.Button((separate ? "" : Nav("X", "F") + "  ") + "切换席位", 655, 536, 173, 57, () => { seat = 1 - seat; refresh = true; }, false, 20);
            else if (locked == 3 && room.Host) ui.Button("取消锁定", 655, 536, 174, 57, () => Ready(false), false, 20);
            else ui.Label(Waiting ? "等待好友加入" : locked == 3 ? "等待房主开战" : "双方锁定后开战", 630, 522, 250, 79, 20, Soft);
            bool mine = (locked & (1 << seat)) != 0;
            string action = locked == 3 && (!Online || room.Host) ? "开始对战" : mine ? "取消锁定" : "锁定角色";
            ui.Button(action, 889, 532, 337, 68, Accept, !mine || locked == 3 && (!Online || room.Host), 26);
            string tip = "← →   换人     F   切换席位     Enter   确认     M   选图     H   招式";
            if (separate) tip = "各自操作    ← →   换人    Enter   锁定    Backspace   解锁    M   选图    H   招式";
            if (Online)
            {
                string stageKey = MenuPad == null ? "M" : Nav("LB","") + " / " + Nav("RB","");
                tip = $"← →   换人    {Nav("A","Enter")}   确认    " + (room.Host ? stageKey + "   选图" : "房主选图") +
                    $"    {Nav("View","H")}   招式    ·    换图后双方需重新锁定";
            }
            else if (MenuPad != null)
                tip = (Cpu ? Nav("X","F") + "   切换席位" : Nav("B","Esc") + "   解锁") + "    ← →   换人    " + Nav("A","Enter") + "   确认    " +
                    Nav("LB","M") + " / " + Nav("RB","M") + "   选图    " + Nav("View","H") + "   招式";
            if (Online && MenuPad != null && mine)
                PadFooter(message == "" ? tip : message, () => Ready(false), "解锁");
            else
                PadFooter(message == "" ? tip : message, Back, Online ? room.Plaza ? "回广场" : "离开房间" : Cpu ? "主菜单" : "控制器");
        }
        void CopyCode()
        {
            GUIUtility.systemCopyBuffer = room.Code; message = "房间码已复制，分享给使用相同版本的好友。"; refresh = true;
        }
        void Pick(int hero)
        {
            if (hero == Picks[seat]) return;
            message = "";
            if (Online) Table.Send(RoomOp.Pick, hero);
            else { Picks[seat] = hero; locked &= ~(1 << seat); refresh = true; }
        }
        void Ready(bool value)
        {
            if (Online) Table.Send(RoomOp.Ready, value ? 1 : 0);
            else
            {
                if (value) locked |= 1 << seat; else locked &= ~(1 << seat);
                if (value && locked != 3) seat = 1 - seat;
                refresh = true;
            }
        }
        void Accept()
        {
            if (locked == 3 && (!Online || room.Host))
            {
                if (Online) Table.Send(RoomOp.Start);
                else StartLoad();
            }
            else Ready((locked & (1 << seat)) == 0);
        }
        void Stage()
        {
            ui.Art(maps[map], 0, 0, 1280, 720);
            ui.Fade(0, 318, 1280, 351, Ink);
            ui.Header("场地选择", "STAGE SELECT", Online ? "房主选择    /    全员同步" : "本地对战    /    三局两胜");
            var title = ui.Label(MapNames[map], 56, 374, 890, 94, 55, Ivory, Left, true);
            var shadow = title.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = Alpha(Ink, .9f);
            shadow.effectDistance = new Vector2(2, -3);
            const int bottom = 624, caption = 38;
            int width = (1168 - 20 * (MapCount - 1)) / MapCount;
            int height = Mathf.RoundToInt(width * 9f / 16f);
            int top = bottom - caption - height;
            for (int i = 0; i < MapCount; i++)
            {
                int x = 56 + (width+20) * i, n = i;
                ui.Art(maps[i], x, top, width, height);
                ui.Fill(x, bottom-caption, width, caption, i == map ? Gold : Ink);
                ui.Label(MapNames[i], x, bottom-caption, width, caption, 21, i == map ? Ink : Ivory, Center, true);
                ui.Frame(x, top, width, height+caption, i == map ? Gold : Soft, i == map ? 4 : 1);
                ui.Hit(MapNames[i], x, top, width, height+caption, () => ChooseMap(n));
            }
            PadFooter(MenuPad == null ? "点击场地切换    ·    更换地图会解除两名角色的锁定。" :
                $"← → 或 {Nav("LB","")} / {Nav("RB","")}   切换地图    {Nav("A","")}   确认    ·    换图后双方需重新锁定。", Back, "回到选角");
        }
        void ChooseMap(int value, bool close = true)
        {
            if (value != map)
            {
                if (Online) { if (room.Host) Table.Send(RoomOp.Map, FirstMapId + value); }
                else { map = value; locked = 0; }
            }
            Show(close ? Page.Select : Page.Stage);
        }
        void Standby()
        {
            Versus(true); ui.Header(ranked ? "排位对战" : "战前等待", "STANDBY", MapNames[map] + "    /    三局两胜");
            status = ui.Label("正在加载战斗资源", 267, 525, 746, 67, 32, Gold, Center, true);
            ui.Fill(410, 605, 460, 7, Panel); loadBar = ui.Fill(410, 605, 1, 7, Gold);
            ui.Footer(ranked ? $"你是 {seat+1}P    /    双方加载完成后同步开战。开战后退出计负。" :
                Online ? "双方加载完成后同步开战。" : "正在准备场景与角色。", null);
        }
        string[] PauseLabels => Online ? new[] { "继续对战", "查看招式", "系统设置", "离开对战" } :
            new[] { "继续对战", "查看招式", "系统设置", "重新对战", "重选角色", "返回主菜单" };
        void PauseScreen()
        {
            ui.Fill(0, 0, 1280, 720, Alpha(Ink, .7f)); PanelBox(423, 70, 434, 575);
            ui.Label(Online ? "联机菜单" : "对战暂停", 441, 99, 398, 59, 34, Ivory, Center, true);
            ui.Label(Online ? "比赛继续计时，操作已暂停" : "P A U S E D", 432, 154, 416, 43, 18, Online ? Coral : Gold);
            if (Online)
                ui.Label(MenuPad == null ? "键盘可用，连接手柄后按方向键切换" : LocalPads.Name(MenuPad) + "    ·    断开后可用键盘",
                    432, 502, 416, 43, 18, Soft);
            var labels = PauseLabels;
            for (int i = 0; i < labels.Length; i++)
            {
                int n = i;
                ui.Button(labels[i], 469, 217 + i * 64, 342, 53, () => PauseAction(n), i == pauseIndex);
            }
            PadFooter("↑ ↓   切换    /    " + Nav("A","Enter") + "   确认", Resume, "继续");
        }
        void PauseAction(int n)
        {
            if (n == 0) Resume();
            else if (n == 1 || n == 2) { optionsBack = Page.Pause; Show(n == 1 ? Page.Keys : Page.Options); }
            else if (Online) ExitPrompt();
            else if (n == 3) Rematch();
            else if (n == 4) ReturnToSelect();
            else Leave(Page.Home);
        }
        void Results()
        {
            var s = Battle.State; bool p1 = s.PlayerWins > s.RivalWins;
            ui.Header("对战结算", "MATCH RESULT", MapNames[map] + "    /    " + (ranked ? "排位赛  ·  S1" : Online ? room.Plaza ? "空岛对战" : "好友对战" : Cpu ? "电脑陪练" : "本地双人"));
            for (int i = 0; i < 2; i++)
            {
                int x = i == 0 ? 0 : 760; bool win = p1 == (i == 0);
                Face(i, x, 83, 520, 239);
                if (!win) ui.Fill(x, 83, 520, 239, Alpha(Ink, .48f));
                ui.Label(Names[Picks[i]] + (win ? "   胜利" : "   败北"), x + 46, 236, 428, 74, 39, win ? Gold : Soft, i == 0 ? Left : Right, true);
            }
            ui.Label("FINAL SCORE", 520, 102, 240, 51, 20, Gold, Center, true);
            ui.Label(s.PlayerWins + " : " + s.RivalWins, 520, 142, 240, 105, 72, Ivory, Center, true);
            ui.Label("三局两胜", 520, 249, 240, 42, 22, Soft);
            if (ranked) ui.Label(rankReport, 200, 317, 880, 40, 23, Gold, Center, true);
            string[] labels = { "命中数", "造成伤害", "最高连击" };
            for (int i = 0; i < 3; i++)
            {
                var stats = i == 0 ? Battle.Hits : i == 1 ? Battle.Damage : Battle.Best;
                int y = 359 + 59 * i, max = Mathf.Max(1, Mathf.Max(stats[0], stats[1]));
                ui.Label(labels[i], 544, y, 192, 49, 22, Ivory, Center, true);
                for (int j = 0; j < 2; j++)
                {
                    float w = 315f * stats[j] / max;
                    ui.Fill(j == 0 ? 92 : 873, y + 21, 315, 9, Panel);
                    ui.Fill(j == 0 ? 407 - w : 873, y + 21, w, 9, j == 0 ? Cyan : Coral);
                    ui.Label((stats[j] / (i == 1 ? 100f : 1f)).ToString("0.##"), j == 0 ? 420 : 741, y, 119, 49, 24, Ivory);
                }
            }
            if (ranked)
            {
                ui.Button("继续匹配", 261, 564, 246, 60, () => PickResult(0), resultIndex == 0);
                ui.Button("排行榜", 517, 564, 246, 60, () => PickResult(1), resultIndex == 1);
                ui.Button("返回排位", 773, 564, 246, 60, () => PickResult(2), resultIndex == 2);
                ui.Footer($"← →   选择    {Nav("A","Enter")}   确认    {Nav("B","Esc")}   返回排位    /    积分已结算    ·    " + directory.Status, null);
                return;
            }
            if (FirstResult == 0) ui.Button("再战一场", 261, 564, 246, 60, () => PickResult(0), resultIndex == 0);
            else ui.Label("等待房主再战", 261, 564, 246, 60, 23, Soft);
            string back = Online ? "返回房间" : "重选角色";
            ui.Button(back, 517, 564, 246, 60, () => PickResult(1), resultIndex == 1);
            ui.Button("主菜单", 773, 564, 246, 60, () => PickResult(2), resultIndex == 2);
            ui.Footer($"← →   选择    {Nav("A","Enter")}   确认    {Nav("B","Esc")}   {back}    /    命中数不计格挡，伤害包含格挡削血。", null);
        }
    }
}
