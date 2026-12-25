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
        static readonly string[] Details = { "创建中国区房间或粘贴好友发来的完整房间码。", "两名玩家使用同一键盘，分别选择角色。", "选择你的角色与电脑对手，练习连招。", "中国区四人广场  ·  挑战房主或向同伴打招呼。", "中国区真人匹配，三局两胜。查看本赛季排行榜。", "阅读序章《消失的一秒》，进入练习战。", "在秋日峡谷练习基础操作、爆气与大肥鱼的终结技。", "调整音量和显示模式，查看按键与连招。" };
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
                case Page.Rank: RankHub(); break;
                case Page.Ladder: Leaderboard(); break;
                case Page.Queue: Matchmaking(); break;
                case Page.Story: Story(); break;
                case Page.Friends: Friends(); break;
                case Page.Connecting:
                    Hero(); PanelBox(80, 168, 480, 380);
                    ui.Label(message, 94, 237, 452, 64, 32, Ivory, Center, true);
                    ui.Label("正在连接  ·  " + RegionLabel, 100, 319, 440, 36, 20, Soft);
                    ui.Button("取消连接", 148, 412, 344, 60, Back); break;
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
                    ui.Button("取消", 379, 398, 240, 60, Back, true);
                    ui.Button("确认离开", 661, 398, 240, 60, () => { if (ranked) Concede(); else Leave(Page.Home); }); break;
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
            ui.Label("Enter   进入主菜单", 948, 643, 285, 40, 17, Soft, Right);
        }
        void Hero()
        {
            ui.Art(heroArt, 0, 0, 1280, 720);
            ui.Fill(0, 0, 532, 720, Panel);
            ui.Fade(528, 0, 365, 720, Panel, true);
            if (featured == 1)
            {
                ui.Art(versusArt, 529, 80, 751, 588, .559f, .107f, .439f, .382f);
                ui.Fade(527, 80, 230, 589, Panel, true);
                ui.Fade(529, 420, 751, 250, Ink);
                ui.Label("F E A T U R E D", 891, 516, 329, 35, 19, Gold, Right, true);
                ui.Label("Claude娘", 849, 551, 375, 82, 56, Ivory, Right, true);
            }
            ui.Fade(0, 519, 630, 152, Alpha(Ink, .75f));
        }
        void Home()
        {
            Hero(); ui.Header("主菜单", "MAIN MENU", "旅行者    /    1P");
            ui.Button("B   排行榜", 1028, 99, 193, 48, OpenLadder, false, 20);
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
            ui.Footer(message != "" ? message : Details[menuIndex], Back, "标题页");
            ui.Button("F   切换立绘", 684, 671, 157, 39, Flip, false, 18);
            ui.Button("Enter   进入", 863, 671, 173, 39, () => OpenMode(menuIndex), false, 18);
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
            ui.Button("创建房间", 94, 268, 424, 59, () => Connect(false, true), true, 26);
            ui.Fill(95, 352, 422, 1, Alpha(Gold, .65f));
            ui.Label("加入房间", 92, 367, 240, 56, 30, Ivory, Left, true);
            ui.Label("好友  2P", 356, 367, 162, 54, 19, Coral, Right);
            ui.Fill(94, 432, 307, 51, Hex("061122")); ui.Frame(94, 432, 307, 51, focusCode ? Gold : Soft);
            codeText = ui.Label(invite.Length == 0 ? "输入完整房间码" : invite, 106, 433, 286, 48, 20, invite.Length == 0 ? Soft : Ivory, Left);
            ui.Hit("房间码", 94, 432, 307, 51, () => { focusCode = true; refresh = true; });
            ui.Button("粘贴", 413, 432, 105, 51, PasteCode, false, 20);
            ui.Button("加入房间", 94, 502, 424, 56, () => Connect(false, false), false, 25);
            ui.Label(message == "" ? "双方请使用同一版本，房间码以 CN- 开头。" : message, 80, 561, 454, 49, 17, message == "" ? Soft : Coral);
            ui.Footer("Enter   创建房间     /     Ctrl + V   粘贴后按 Enter 加入    ·    房主退出将解散房间。", Back, "主菜单");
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
            ui.Label("Esc   返回", 1020, 673, 218, 40, 18, Gold, Right, true);
            PanelBox(302, 50, 676, 620);
            ui.Label("系统设置", 342, 72, 596, 62, 38, Ivory, Center, true);
            VolumeRow("总音量", 151, AudioListener.volume, value =>
            {
                AudioListener.volume = value;
                PlayerPrefs.SetFloat("Duel.Volume", value);
                PlayerPrefs.Save();
            });
            VolumeRow("背景音乐", 215, music.Volume, music.SetVolume);
            VolumeRow("打击音效", 279, DuelEffects.Volume, value =>
            {
                DuelEffects.Volume = value;
                preview.Stop();
                if (sounds && sounds.punch && value > 0) preview.PlayOneShot(sounds.punch, .82f * value);
            });
            ui.Fill(365, 345, 539, 1, Alpha(Gold, .55f));
            ui.Label("显示模式", 365, 365, 190, 48, 23, Soft, Left);
            ui.Button(Screen.fullScreen ? "全屏" : "窗口", 611, 365, 293, 48, () => { Screen.fullScreen = !Screen.fullScreen; StartCoroutine(RedrawNext()); });
            ui.Label("联机区域", 365, 429, 228, 48, 23, Soft, Left);
            ui.Label(RegionLabel, 611, 429, 293, 48, 22, Gold, Center, true);
            ui.Button("查看按键与连招", 365, 506, 539, 52, () => { Show(Page.Keys); fromOptions = true; });
            ui.Button("返回", 365, 577, 539, 52, Back, true);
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
            ui.Fill(0, 0, 1280, 720, Alpha(Ink, .94f)); ui.Header("按键与连招", "COMMAND LIST", "联机双方使用 1P 按键");
            string[] rows = { "左右移动", "跳跃 / 下蹲", "格挡 / 突破", "刺拳 / 正踢", "升龙 / 回旋踢", "脉冲", "爆气 / 大肥鱼终结技" };
            string[] a = { "A  D", "W  S", "H  E", "J  K", "U  I", "空格", "L   O" }, b = { "←  →", "↑  ↓", "0   Enter", "1  2", "4  5", "3", "6   9" };
            ui.Label("动作", 92, 142, 163, 48, 25, Gold, Left, true);
            ui.Label("1P", 325, 142, 130, 48, 25, Cyan); ui.Label("本地 2P", 477, 142, 155, 48, 25, Coral);
            for (int i = 0; i < rows.Length - (Online ? 1 : 0); i++)
            {
                int y = 202 + i * 60;
                ui.Fill(88, y, 540, 1, Alpha(Soft, .32f)); ui.Label(rows[i], 92, y, 216, 58, 22, Ivory, Left);
                ui.Label(a[i], 325, y, 130, 58, 22, Ivory); ui.Label(b[i], 477, y, 155, 58, 22, Ivory);
            }
            PanelBox(690, 133, 519, 460);
            ui.Label(Online ? "联机进阶招式" : "本地进阶招式", 721, 151, 456, 46, 27, Gold, Left, true);
            string[] actions = { "前冲 / 后撤", "冲撞 / 踏步冲拳", "下砸 / 进身肘", "截腿 / 低位扫腿",
                "空中拳 / 踢", "升龙追击", "精准格挡", "反击" };
            string[] keys = { "双击前 / 后", Online ? "前 + J" : "前与 J 同按", "下 + J", "下 + K", "跳起后 J / K",
                Online ? "U → W → J → K" : "U → J → K 或 W 追跳", "受击前瞬间按 H", "精准格挡后 J / K" };
            for (int i=0; i<actions.Length; i++)
            {
                ui.Label(actions[i],721,202+i*36,216,36,20,Ivory,Left);
                ui.Label(keys[i],932,202+i*36,246,36,20,Cyan,Right,true);
            }
            ui.Fill(721,501,456,1,Alpha(Soft,.4f));
            ui.Label(Online ? "地面连招    J → J → K → I      /      J → K → U → 空格" :
                "四连拳 J × 4    /    J → J → K → I    /    J → K → U → 空格",710,505,479,38,18,Gold);
            ui.Label(Online ? "脉冲 50 能量    满能量长按突破键 3 秒" : "脉冲 20 蓝    爆气 50 蓝    满蓝长按突破键 3 秒",708,543,482,35,18,Soft);
            ui.Footer(Online ? "双方都用 1P 按键    /    前指朝对手的方向    /    联机查看招式时对战继续" : "向前走稳后按 J 出普通拳    /    后退不格挡，按 H 防御    /    2P 用左表对应按键", Back);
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
            ui.Label("消失的一秒", 80, 317, 639, 55, 31, Gold, Left, true);
            ui.Label(lines[storyIndex], 80, 382, 650, 113, 23, Ivory, Left);
            ui.Button("跳过", 80, 521, 180, 53, StoryFight);
            ui.Button(storyIndex == 3 ? "开始练习" : "下一句", 290, 521, 270, 53, NextLine, true);
            ui.Footer("Enter   继续剧情", Back, "主菜单");
        }
        void NextLine() { if (storyIndex == 3) StoryFight(); else { storyIndex++; refresh = true; } }
        void StoryFight() { StartLocal(true); Picks[0] = 1; Picks[1] = 0; map = 1; StartLoad(); }
    }
}
