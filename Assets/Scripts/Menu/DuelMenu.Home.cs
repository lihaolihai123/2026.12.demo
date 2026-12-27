using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Cd.Duel.MenuCanvas;

namespace Cd.Duel
{
    public sealed partial class DuelMenu
    {
        const TextAnchor Left = TextAnchor.MiddleLeft, Right = TextAnchor.MiddleRight, Center = TextAnchor.MiddleCenter;
        static readonly string[] Modes = { "好友房间", "本地双人", "电脑陪练", "在线大厅", "排位对战", "剧情序章", "新手教学", "系统设置" };
        static readonly string[] English = { "ROOM MATCH", "LOCAL VS", "TRAINING", "SKY LOBBY", "RANKED", "STORY", "TUTORIAL", "OPTIONS" };
        static readonly string[] Details = { "创建中国区房间或粘贴好友发来的完整房间码。", "键盘双人、键盘与手柄或双手柄同屏对战。", "选择你的角色与电脑对手，练习连招。", "中国区四人广场  ·  挑战房主或向同伴打招呼。", "中国区真人匹配，三局两胜。查看本赛季排行榜。", "阅读序章《消失的一秒》，进入练习战。", "13 课角色示范与跟练，进入后按 F4 直达终结技。", "调整声音、显示、战斗特效、手柄按键与震动，查看连招。" };
        const string RegionLabel = "中国大陆  ·  CN";
        void Render()
        {
            refresh = false; status = codeText = null; loadBar = null;
            ui.Clear(page != Page.Battle && !HasBattle || page == Page.Results || page == Page.Standby);
            switch (page)
            {
                case Page.Battle: ui.Hit("对战菜单", 522, 664, 237, 55, Pause); break;
                case Page.Title: TitleScreen(); break;
                case Page.Home: Home(); break;
                case Page.Pads: Seats(); break;
                case Page.PadOptions: PadSettings(); break;
                case Page.Rank: RankHub(); break;
                case Page.Ladder: Leaderboard(); break;
                case Page.Queue: Matchmaking(); break;
                case Page.Story: Story(); break;
                case Page.Friends: Friends(); break;
                case Page.Connecting:
                    Hero(); PanelBox(80, 168, 480, 380);
                    ui.Label(message, 94, 237, 452, 64, 32, Ivory, Center, true);
                    ui.Label("正在连接  ·  " + RegionLabel, 100, 319, 440, 36, 20, Soft);
                    ui.Button(Nav("B","Esc") + "   取消连接", 148, 412, 344, 60, Back); break;
                case Page.Select: Selection(); break;
                case Page.Stage: Stage(); break;
                case Page.Standby: Standby(); break;
                case Page.Plaza: Plaza(); break;
                case Page.Pause: PauseScreen(); break;
                case Page.Results: Results(); break;
                case Page.Options: Options(); break;
                case Page.Keys: Keys(); break;
                case Page.Confirm:
                    ui.Fill(0, 0, 1280, 720, Alpha(Ink, .86f)); PanelBox(320, 207, 640, 301);
                    ui.Label(ranked ? "确定认输并离开排位赛？" : room && room.Host ? "解散房间并离开？" : "离开当前对战？", 332, 239, 616, 68, 35, Ivory, Center, true);
                    ui.Label(ranked ? "开战后离开计为一负，最多扣 15 分。" : room && room.Host ? "所有连接的玩家都会离开本房间。" : "当前对局进度不会保留。", 360, 314, 560, 42, 21, Soft);
                    ui.Button("取消", 379, 398, 240, 60, Back, !confirmExit);
                    ui.Button("确认离开", 661, 398, 240, 60, () => { confirmExit = true; AcceptExit(); }, confirmExit);
                    ui.Label("← →   选择    /    " + Nav("A","Enter") + "   确认    /    " + Nav("B","Esc") + "   取消",373,460,534,38,18,Soft);
                    break;
            }
        }
        void PanelBox(int x, int y, int w, int h)
        {
            ui.Fill(x, y, w, h, Ink); ui.Frame(x, y, w, h, Gold, 2);
            ui.Frame(x + 6, y + 6, w - 12, h - 12, Alpha(Gold, .46f));
        }
        void TitleScreen()
        {
            ui.Art(titleArt, 0, 0, 1280, 551, 0, 0, 1, .765f);
            ui.Fill(0, 551, 1280, 169, Ink); ui.Fade(0, 390, 1280, 162, Ink);
            ui.Frame(17, 17, 1246, 686, Alpha(Gold, .6f), 3);
            ui.Button("✦   进入游戏   ✦", 437, 519, 406, 68, () => Show(Page.Home), true, 32);
            ui.Button("好友联机", 437, 602, 195, 52, () => Show(Page.Friends));
            ui.Button("本地双人", 648, 602, 195, 52, () => StartLocal(false));
            ui.Button("新手教学", 78, 602, 195, 52, StartTutorial);
            var pad = MenuPad ?? Gamepad.current;
            ui.Label((pad == null ? "Enter" : "Enter  /  " + LocalPads.Label(pad,"A")) + "   进入主菜单", 948, 643, 285, 40, 17, Soft, Right);
        }
        void Hero()
        {
            ui.Art(heroArt, 0, 0, 1280, 720);
            ui.Fill(0, 0, 532, 720, Panel);
            ui.Fade(528, 0, 365, 720, Panel, true);
            if (featured == 1)
            {
                FighterBanner(versusArt, new Rect(529, 80, 751, 588), new Vector2(.60f, .50f), 1f, mirror: true);
                ui.Fade(527, 80, 230, 589, Panel, true);
                ui.Fade(529, 420, 751, 250, Ink);
                ui.Label("F E A T U R E D", 891, 516, 329, 35, 19, Gold, Right, true);
                ui.Label(Names[0], 849, 551, 375, 82, 56, Ivory, Right, true);
            }
            ui.Fade(0, 519, 630, 152, Alpha(Ink, .75f));
        }
        void Home()
        {
            Hero(); ui.Header("主菜单", "MAIN MENU", "旅行者    /    1P");
            ui.Button(Nav("Y","B") + "   排行榜", 1028, 99, 193, 48, OpenLadder, false, 20);
            ui.Label("✦    M O D E   S E L E C T", 72, 100, 426, 48, 20, Gold, Left, true);
            for (int i = 0; i < Modes.Length; i++)
            {
                int n = i, x = 66 + (i == menuIndex ? 18 : 0), y = 146 + i * 63;
                bool hot = i == menuIndex;
                Color fg = hot ? Hex("32243A") : Ivory;
                ui.Button(Modes[i], x, y, 450, 57, () => OpenMode(n), hot, 1);
                ui.Label("0" + (i + 1), x + 21, y, 43, 57, 20, fg, Center, true);
                ui.Label(Modes[i], x + 77, y, 191, 57, 28, fg, Left, true);
                ui.Label(English[i], x + 269, y + 2, 160, 55, 17, fg, Right, true);
            }
            string detail = Details[menuIndex];
            if (MenuPad != null)
            {
                if (menuIndex == 6) detail = "13 课角色示范与跟练，按下右摇杆直达终结技。";
                if (menuIndex == 0) detail = $"创建好友房，或用 {Nav("X","")} 输入房间码加入。";
            }
            PadFooter(message != "" ? message : detail, Back, "标题页");
            ui.Button(Nav("X","F") + "   切换立绘", 684, 671, 157, 39, Flip, false, 18);
            ui.Button(Nav("A","Enter") + "   进入", 863, 671, 173, 39, () => OpenMode(menuIndex), false, 18);
        }
        void OpenMode(int i)
        {
            menuIndex = i;
            switch (i)
            {
                case 0: Show(Page.Friends); break;
                case 1: StartLocal(false); break;
                case 2: StartLocal(true); break;
                case 3: Connect(true, false); break;
                case 4: Show(Page.Rank); break;
                case 5: storyIndex = 0; Show(Page.Story); break;
                case 6: StartTutorial(); break;
                case 7: optionsBack = Page.Home; Show(Page.Options); break;
            }
        }
        void Flip() { featured = 1 - featured; refresh = true; }

        void Friends()
        {
            Hero(); ui.Header("好友房间", "ROOM MATCH", "私密对战     /     2 人");
            PanelBox(54, 117, 506, 505);
            ui.Label("创建房间", 92, 142, 250, 51, 30, Ivory, Left, true);
            ui.Label("房主  1P", 356, 144, 162, 46, 19, Cyan, Right);
            ui.Label("联机区域", 94, 205, 174, 45, 21, Soft, Left);
            ui.Label(RegionLabel, 283, 205, 235, 45, 21, Gold, Right, true);
            ui.Button("创建房间", 94, 268, 424, 59, () => Connect(false, true), !focusCode, 26);
            ui.Fill(95, 352, 422, 1, Alpha(Gold, .65f));
            ui.Label("加入房间", 92, 367, 240, 56, 30, Ivory, Left, true);
            ui.Label("好友  2P", 356, 367, 162, 54, 19, Coral, Right);
            ui.Fill(94, 432, 307, 51, Hex("061122")); ui.Frame(94, 432, 307, 51, focusCode ? Gold : Soft);
            codeText = ui.Label(invite.Length == 0 ? "输入完整房间码" : invite, 106, 433, 286, 48, 20, invite.Length == 0 ? Soft : Ivory, Left);
            ui.Hit("房间码", 94, 432, 307, 51, () => { if (MenuPad != null) OpenRoomKeypad(); else focusCode = refresh = true; });
            ui.Button(MenuPad == null ? "粘贴" : Nav("Y","") + " 粘贴", 413, 432, 105, 51, PasteCode, false, 20);
            ui.Button(MenuPad == null || invite.Length == 13 ? "加入房间" : "输入房间码加入",
                94, 502, 424, 56, JoinOrEditCode, focusCode, 25);
            ui.Label(message == "" ? "双方请使用同一版本，房间码以 CN- 开头。" : message, 80, 561, 454, 49, 17, message == "" ? Soft : Coral);
            PadFooter(MenuPad == null ? "Enter   创建房间     /     Ctrl + V   粘贴后按 Enter 加入    ·    房主退出将解散房间。" :
                $"↑ ↓   选择    /    {Nav("A","")}   确认    /    {Nav("X","")}   输入房间码    /    {Nav("Y","")}   粘贴", Back, "主菜单");
            if (codePadOpen) RoomKeypad();
        }
        void PasteCode()
        {
            string s = (GUIUtility.systemCopyBuffer ?? "").Trim();
            invite = s.Length <= 31 ? s.ToUpperInvariant() : ""; focusCode = true; refresh = true;
            message = invite.Length == 0 ? "剪贴板里没有有效的房间码。" : "";
        }
        void TypeCode(char c)
        {
            if (page != Page.Friends || !focusCode || (Keyboard.current?.ctrlKey.isPressed ?? false)) return;
            if (codePadOpen) { TypeDigit(c); return; }
            if (invite.Length < 31 && ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-'))
            { invite += char.ToUpperInvariant(c); if (codeText) { codeText.text = invite; codeText.color = Ivory; } }
        }
        void Options()
        {
            if (!HasBattle)
            {
                Hero();
                ui.Fill(0, 0, 1280, 84, Panel);
            }
            else ui.Fill(0, 0, 1280, 720, Alpha(Ink, .8f));
            var track = HasBattle ? Battle.BattleMusic : menuMusic;
            bool muted = music.Volume <= 0 || AudioListener.volume <= 0;
            ui.Fill(0, 662, 1280, 58, Panel);
            ui.Label(!track ? "" : (muted ? "已静音    " : "正在播放    ") + track.name,
                37, 673, 960, 40, 18, Soft, Left);
            ui.Label(Nav("B","Esc") + "   返回", 1020, 673, 218, 40, 18, Gold, Right, true);
            PanelBox(302, 50, 676, 620);
            ui.Label("系统设置", 342, 61, 596, 62, 38, Ivory, Center, true);
            VolumeRow("总音量", 133, AudioListener.volume, value => SetVolume(0, value));
            VolumeRow("背景音乐", 189, music.Volume, value => SetVolume(1, value));
            VolumeRow("打击音效", 245, DuelEffects.Volume, value => SetVolume(2, value));
            ui.Fill(365, 301, 539, 1, Alpha(Gold, .55f));
            ui.Label("显示模式", 365, 312, 190, 48, 23, Soft, Left);
            ui.Button(Screen.fullScreen ? "全屏" : "窗口", 611, 312, 293, 48, ToggleScreen);
            ui.Label("减弱特效", 365, 368, 228, 48, 23, Soft, Left);
            ui.Button(DuelVfxProfile.Reduced ? "开   ·   柔和淡入淡出" : "关   ·   完整演出",
                611, 368, 293, 48, ToggleEffects);
            ui.Label("联机区域", 365, 424, 228, 48, 23, Soft, Left);
            ui.Label(RegionLabel, 611, 424, 293, 48, 22, Gold, Center, true);
            if (optionIndex < 5) ui.Frame(348, optionIndex < 3 ? 128 + optionIndex * 56 :
                307 + (optionIndex - 3) * 56, 574, 58, Gold, 2);
            ui.Button("手柄与震动", 365, 506, 258, 52, () => Show(Page.PadOptions), optionIndex == 5);
            ui.Label("↑ ↓  选择     ← →  调整     " + Nav("A","Enter") + "  确认", 363, 632, 544, 31, 17, Soft);
            ui.Button("查看按键与连招", 646, 506, 258, 52, () => { Show(Page.Keys); fromOptions = true; }, optionIndex == 6);
            ui.Button("返回", 365, 577, 539, 52, Back, optionIndex == 7);
        }

        void ToggleEffects()
        {
            DuelVfxProfile.Reduced = !DuelVfxProfile.Reduced;
            if (HasBattle && DuelVfxProfile.Reduced) Battle.ReduceVisuals();
            refresh = true;
        }

        void ToggleScreen() { Screen.fullScreen = !Screen.fullScreen; StartCoroutine(RedrawNext()); }
        void SetVolume(int channel, float value)
        {
            if (channel == 0)
            {
                AudioListener.volume = value;
                PlayerPrefs.SetFloat("Duel.Volume", value);
                PlayerPrefs.Save();
            }
            else if (channel == 1) music.SetVolume(value);
            else
            {
                DuelEffects.Volume = value;
                preview.Stop();
                if (sounds && sounds.punch && value > 0) preview.PlayOneShot(sounds.punch, .82f * value);
            }
            refresh = true;
        }
        bool fromOptions;
        System.Collections.IEnumerator RedrawNext() { yield return null; yield return null; refresh = true; }
        void VolumeRow(string label, int y, float volume, Action<float> apply)
        {
            int percent = Mathf.RoundToInt(volume * 100);
            void Change(int step)
            {
                apply(Mathf.Clamp(percent + step, 0, 100) / 100f);
                refresh = true;
            }
            ui.Label(label, 365, y, 215, 48, 23, Soft, Left);
            ui.Button("−", 611, y, 66, 48, () => Change(-10));
            ui.Label(percent + "%", 687, y, 137, 48, 24, Gold);
            ui.Button("+", 838, y, 66, 48, () => Change(10));
        }
        void Keys()
        {
            ui.Fill(0, 0, 1280, 720, Alpha(Ink, .94f));
            ui.Header("按键与连招", "COMMAND LIST", Online ? (HasBattle ? "联机双方各用自己的设备    /    对战继续计时" : "联机双方各用自己的键盘或手柄") : "满蓝终结技    /    0.8 秒内完成方向与按键");
            string[] rows = { "左右移动", "跳跃 / 下蹲", "格挡 / 突破", "刺拳 / 正踢", "升龙 / 回旋踢", "脉冲", "爆气", "满蓝终结技" };
            string[] a = { "A  D", "W  S", "H  E", "J  K", "U  I", "空格", "L", "指令 + O" }, b = { "←  →", "↑  ↓", "0   Enter", "1  2", "4  5", "3", "6", "指令 + 9" };
            bool assigned = !Online && (HasBattle || optionsBack == Page.Select);
            var firstPad = Online ? null : assigned ? LocalPads.Pad(0) : MenuPad ?? Gamepad.current;
            var secondPad = Online ? MenuPad ?? Gamepad.current : assigned && !Cpu ? LocalPads.Pad(1) : null;
            string[] PadRows(Gamepad p)
            {
                string Key(PadAction move) => PadLayout.Key(p, move);
                return new[] { "←  →", "↑  ↓", Key(PadAction.Guard) + "  " + Key(PadAction.Breakthrough),
                    Key(PadAction.Punch) + "  " + Key(PadAction.Kick), Key(PadAction.Heavy) + "  " + Key(PadAction.Roundhouse),
                    Key(PadAction.Pulse), Key(PadAction.Breakthrough) + " + " + Key(PadAction.Finish), "指令 + " + Key(PadAction.Finish) };
            }
            if (Online || secondPad != null) b = PadRows(secondPad);
            else if (firstPad != null) b = a;
            if (firstPad != null) a = PadRows(firstPad);
            string firstTitle = firstPad == null ? "1P" : (assigned ? "1P " : "") + LocalPads.Name(firstPad);
            string secondTitle = secondPad != null ? "2P " + LocalPads.Name(secondPad) : firstPad == null ? "本地 2P" :
                assigned && !Cpu ? "2P 键盘" : "键盘";
            if (Online) { firstTitle = "键盘"; secondTitle = secondPad == null ? "手柄" : LocalPads.Name(secondPad); }
            ui.Label("动作", 92, 142, 163, 48, 25, Gold, Left, true);
            ui.Label(firstTitle, 325, 142, 130, 48, 23, Cyan); ui.Label(secondTitle, 477, 142, 155, 48, 23, Coral);
            var pad = secondPad != null && MenuPad == secondPad ? secondPad : firstPad;
            if (assigned && !Cpu && MenuPad == null && (firstPad == null || secondPad == null)) pad = null;
            string Button(PadAction move, string fallback) => pad != null ? PadLayout.Key(pad, move) : fallback;
            string j = Button(PadAction.Punch, "J"), k = Button(PadAction.Kick, "K"), u = Button(PadAction.Heavy, "U"),
                roundhouse = Button(PadAction.Roundhouse, "I"), guard = Button(PadAction.Guard, "H"), pulse = Button(PadAction.Pulse, "空格");
            const int rowHeight = 42;
            for (int i = 0; i < rows.Length; i++)
            {
                int y = 202 + i * rowHeight;
                ui.Fill(88, y, 540, 1, Alpha(Soft, .32f)); ui.Label(rows[i], 92, y, 216, rowHeight-2, 22, Ivory, Left);
                ui.Label(a[i], 325, y, 130, rowHeight-2, 22, Ivory); ui.Label(b[i], 477, y, 155, rowHeight-2, 22, Ivory);
            }
            ui.Label("面朝右    大肥鱼  ↓↘→    克劳德  ↓↙←    再按确认键",88,539,550,31,20,Gold,Left);
            ui.Label("0.8 秒内搓一次，可省略斜方向。换边后反向。射程 2.8 米。",88,570,550,30,18,Soft,Left);
            ui.Fill(88,608,1120,43,Panel);
            ui.Label($"终结技起手 {DuelHud.FinisherStartup}    /    格挡承伤 20%    /    {Cd.Combat.MatchController.ClashWindow} 帧内接招对拼，双圈重合时按刺拳",90,609,1116,41,20,Ivory);
            PanelBox(690, 133, 519, 460);
            ui.Label((Online ? "联机进阶招式" : "本地进阶招式") + (pad == null ? "" : "   ·   " + LocalPads.Name(pad)), 721, 151, 456, 46, 27, Gold, Left, true);
            string[] actions = { "前冲 / 后撤", "冲撞 / 踏步冲拳", "下砸 / 进身肘", "截腿 / 低位扫腿",
                "空中拳 / 踢", "升龙追击", "精准格挡", "反击" };
            string[] keys = { "双击前 / 后", $"前进 4 帧内按 {j}", $"下 + {j}", $"下 + {k}", $"跳起后 {j} / {k}",
                $"{u} → {j} → {k} 或 ↑ 追跳", $"受击前瞬间按 {guard}", $"精准格挡后 {j} / {k}" };
            for (int i=0; i<actions.Length; i++)
            {
                ui.Label(actions[i],721,202+i*36,216,36,20,Ivory,Left);
                ui.Label(keys[i],932,202+i*36,246,36,20,Cyan,Right,true);
            }
            ui.Fill(721,501,456,1,Alpha(Soft,.4f));
            ui.Label($"四连拳 {j} × 4    /    {j} → {j} → {k} → {roundhouse}    /    {j} → {k} → {u} → {pulse}",710,505,479,38,18,Gold);
            ui.Label("脉冲 20 蓝    爆气 50 蓝    满蓝长按突破键 3 秒",708,543,482,35,18,Soft);
            PadFooter(Online ? $"开局 500 血、0 蓝    /    命中回蓝    /    走稳后按 {j} 出普通拳    /    按 {guard} 防御" :
                $"向前走稳后按 {j} 出普通拳    /    后退不格挡，按 {guard} 防御    /    另一方用左表对应按键", Back);
        }
        void Story()
        {
            ui.Art(storyArt, 0, 0, 1280, 720);
            ui.Header("剧情序章", "PROLOGUE", "消失的一秒   /   " + (storyIndex + 1) + " · 4");
            PanelBox(39, 285, 751, 340);
            string[] lines ={"午夜，空岛的钟漏掉了一秒。两道光从钟楼上空掠过，落在了空无一人的对战台上。",
                "大肥鱼看着对面的身影。她才刚抬起手，克劳德的拳影就已经出现在了水面的倒影里。",
                "“别盯着倒影。听钟声。” 克劳德退后半步。钟摆又一次停在了空中。",
                "第三声钟响之前，接住她的拳。按住 H 格挡，贴近后用 J、J、K、I 还击。"};
            if (MenuPad != null)
            {
                string Key(PadAction move) => PadLayout.Key(MenuPad, move);
                string punch = Key(PadAction.Punch);
                lines[3] = $"第三声钟响之前，接住她的拳。按住 {Key(PadAction.Guard)} 格挡，贴近后用 {punch}、{punch}、{Key(PadAction.Kick)}、{Key(PadAction.Roundhouse)} 还击。";
            }
            ui.Label("消失的一秒", 80, 317, 639, 55, 31, Gold, Left, true);
            ui.Label(lines[storyIndex], 80, 382, 650, 113, 23, Ivory, Left);
            ui.Button(MenuPad != null ? Nav("X","") + "  跳过" : "跳过", 80, 521, 180, 53, StoryFight);
            ui.Button(storyIndex == 3 ? "开始练习" : "下一句", 290, 521, 270, 53, NextLine, true);
            PadFooter(Nav("A","Enter") + "   继续剧情", Back, "主菜单");
        }
        void NextLine() { if (storyIndex == 3) StoryFight(); else { storyIndex++; refresh = true; } }
        void StoryFight()
        {
            StartLocal(true);
            Picks[0] = 1; Picks[1] = 0;
            map = Array.IndexOf(Scenes, "SunsetShrine");
            StartLoad();
        }
    }
}
