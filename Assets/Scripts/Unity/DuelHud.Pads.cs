using System.Text.RegularExpressions;
using Cd.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Cd.Duel
{
    public sealed partial class DuelHud
    {
        int controlRevision;
        string lessonPadControls, previousHint, mappedHint;
        LessonPadView padView;
        Gamepad ActivePad => LocalPads.Pad(0) ?? LocalPads.Pad(1);

        static string BurstKey(int seat) => LocalPads.Pad(seat) != null
            ? LocalPads.Key(seat, PadAction.Breakthrough) + "+" + LocalPads.Key(seat, PadAction.Finish)
            : LocalPads.KeyboardTwo(seat) ? "6" : "L";

        string PadReplay(bool final)
        {
            var pad = ActivePad;
            string confirm = LocalPads.Label(pad, "A");
            if (!final) return (DuelMenu.Instance ? "3 秒后继续      " : "") + confirm + "    下一局";
            return confirm + "    再战一场";
        }

        // Called on a local round start or after changing the device/bindings.
        // The menu has a separate command list. These rows also support a stage
        // opened directly in the editor where no DuelMenu is present.
        void RefreshLocalLabels(bool cpu)
        {
            controlRevision = LocalPads.Revision;
            left.meter.Bind(onlineSide == 1 ? "" : BurstKey(0));
            right.meter.Bind(cpu || onlineSide == 0 ? "" : BurstKey(onlineSide == 1 ? 0 : 1));
            var pad = ActivePad;
            var menu = pad == null ? "Esc" : LocalPads.Label(pad, "Menu");
            var view = pad == null ? "F1" : LocalPads.Label(pad, "View");
            string Paired(string a, string b) => onlineSide >= 0 || cpu || a == b ? a : a + " / " + b;
            string Both(PadAction action) => Paired(LocalPads.Key(0, action), LocalPads.Key(1, action));
            foreach (var label in GetComponentsInChildren<Text>(true))
            {
                if (label.name == "Shortcuts")
                {
                    if (onlineSide >= 0)
                    {
                        label.text = DuelMenu.Instance ? menu + "  菜单      /      " + view + "  招式" :
                            Both(PadAction.Punch) + "  刺拳    " + Both(PadAction.Guard) + "  格挡    " + BurstKey(0) + "  爆气";
                        continue;
                    }
                    label.text = pad == null && !DuelMenu.Instance
                        ? "F1 按键   /   F2 F3 换人   /   TAB 模式   /   R 重开"
                        : menu + "  暂停      /      " + view + "  招式" + (pad == null ? "      /      R  重开" : "");
                    continue;
                }
                if (!label.transform.IsChildOf(instructions.transform)) continue;
                switch (label.name)
                {
                    case "Rules":
                        label.fontSize = 21;
                        label.rectTransform.anchoredPosition = new Vector2(540, -589);
                        label.rectTransform.sizeDelta = new Vector2(1060, 86);
                        label.text = $"拳脚命中回蓝    {Paired(BurstKey(0),BurstKey(1))} 爆气消耗 50    满蓝后 0.8 秒内输入方向并按 {Both(PadAction.Finish)}\n" +
                            "面朝右    大肥鱼  ↓↘→    克劳德  ↓↙←    可跳过斜向    换边后左右反向\n" +
                            $"射程 2.8 米    起手 {FinisherStartup}    格挡承伤 20%    {MatchController.ClashWindow} 帧内接招对拼    双圈重合按 {Both(PadAction.Punch)}";
                        break;
                    case "Keys P1":
                    case "Keys P2":
                        int seat = label.name == "Keys P1" ? 0 : 1;
                        label.font = chinese ? chinese : label.font;
                        label.text = onlineSide >= 0 && onlineSide != seat ? "对手" :
                            HelpKey(label.transform.parent.name, onlineSide >= 0 ? 0 : seat, cpu);
                        break;
                    case "Close":
                        label.text = onlineSide >= 0 ? "联机对战持续进行" : pad == null
                            ? "F2 / F3   P1 / P2 换人并重开      ·      Tab   切换模式      ·      F1 / Esc   继续"
                            : LocalPads.Label(pad, "Y") + "    重开      ·      " + menu + " / " + view + "    继续";
                        break;
                    case "Action" when label.text.StartsWith("脉冲"):
                        label.text = "脉冲   ·   20 能量";
                        break;
                    case "Action" when label.text.StartsWith("重直拳"):
                        label.text = "升龙  /  回旋踢";
                        break;
                }
            }
            previousHint = null;
            padView?.Reset();
            if (guide == null || LocalPads.Pad(0) == null)
            {
                if (lessonKeys) lessonKeys.anchoredPosition = new Vector2(0, -22);
                return;
            }
            string practice = guide.Demonstrating ? LocalPads.Label(pad, "A") + "  开始练习" : menu + "  暂停重练";
            lessonPadControls = practice + "     按下左摇杆  重看示范     右摇杆 ← / →  切课" +
                (guide.Step < 9 ? "     按下右摇杆  终结技教学" : "");
        }

        static string HelpKey(string row, int seat, bool cpu)
        {
            if (cpu && seat == 1) return row == "Row 0" ? "CPU" : "—";
            bool pad = LocalPads.Pad(seat) != null;
            string Key(PadAction action) => LocalPads.Key(seat, action);
            return row switch
            {
                "Row 1" => pad ? "左摇杆 / 十字键" : LocalPads.KeyboardTwo(seat) ? "← →   /   ↑   /   ↓" : "A D   /   W   /   S",
                "Row 2" => Key(PadAction.Guard),
                "Row 3" => Key(PadAction.Punch) + "   /   " + Key(PadAction.Kick),
                "Row 4" => Key(PadAction.Heavy) + "   /   " + Key(PadAction.Roundhouse),
                "Row 5" => Key(PadAction.Pulse),
                "Row 6" => Key(PadAction.Breakthrough),
                _ => (seat == 0 ? "P1" : "P2") + (pad ? "    手柄" : "    键盘")
            };
        }

        // Translate a cue once, preserving the rich-text progress marks and
        // never reinterpreting a translated button (e.g. Xbox A) as a direction.
        static readonly Regex LessonToken = new Regex(@"<[^>]+>|Enter|空格|[A-Z]");
        string PadHint(string hint)
        {
            if (previousHint == hint) return mappedHint;
            previousHint = hint;
            string Key(PadAction action) => LocalPads.Key(0, action);
            string confirm = LocalPads.Label(LocalPads.Pad(0), "A");
            if (guide.Complete) return mappedHint = "教学完成    " + confirm + " 返回主菜单";
            if (!guide.Demonstrating && hint.Contains("按 R")) return mappedHint = "再试一次    即将自动重练";
            if (guide.Demonstrating && guide.MotionLesson &&
                (guide.Step != 12 || !hint.Contains("光圈") && !hint.Contains("重合")))
            {
                string side = guide.PlayerFish ? "→" : "←";
                string diagonal = guide.PlayerFish ? "↘" : "↙";
                return mappedHint = guide.MotionIndex switch
                {
                    -1 => guide.PlayerFish ? "从下朝前转一次 ↓↘→    可直接按 ↓ →" : "从下朝后转一次 ↓↙←    可直接按 ↓ ←",
                    0 => "推向 ↓    下蹲",
                    1 => "转到 " + diagonal + " 就能按 " + Key(PadAction.Finish) + "    也可直接转到 " + side,
                    2 => "继续转到 " + side,
                    _ => "点按 " + Key(PadAction.Finish) + " 确认    演出中按 " + confirm + " 可跳过"
                };
            }
            if (guide.Step == 1 && guide.Demonstrating && hint.Contains("A → D"))
                return mappedHint = "左摇杆或十字键    ← 左移    → 右移    ↑ 跳跃    ↓ 下蹲";
            return mappedHint = LessonToken.Replace(hint, token => token.Value switch
            {
                "A" => "←", "D" => "→", "W" => "↑", "S" => "↓",
                "J" => Key(PadAction.Punch), "K" => Key(PadAction.Kick),
                "U" => Key(PadAction.Heavy), "I" => Key(PadAction.Roundhouse),
                "H" => Key(PadAction.Guard), "空格" => Key(PadAction.Pulse),
                "E" => Key(PadAction.Breakthrough), "O" => Key(PadAction.Finish),
                "L" => BurstKey(0), "Enter" => confirm, _ => token.Value
            });
        }

        void ShowPadInput(bool sequence)
        {
            padView ??= new LessonPadView(this);
            lessonKeys.anchoredPosition = new Vector2(32, -22);
            padView.Draw(LocalPads.Display(0), sequence);
        }

        sealed class LessonPadView
        {
            static readonly string[] Names = { "拳", "踢", "升龙", "回旋", "格挡", "脉冲", "突破", "确认" };
            readonly RectTransform root, keys, grid;
            readonly Image[] lights = new Image[8], directions = new Image[9];
            readonly Text[] labels = new Text[8];
            readonly float[] litUntil = new float[8], trail = new float[9];
            int revision = -1;

            internal LessonPadView(DuelHud hud)
            {
                root = Place(hud.lessonPanel, "实时输入", 0, -22, 920, 50);
                keys = Place(root, "按键", 0, 0, 920, 50);
                grid = Place(root, "方向轨迹", -408, 0, 46, 46);
                for (int i = 0; i < directions.Length; i++)
                    directions[i] = Band(grid, (i%3 - 1)*16, (i/3 - 1)*16, 13, 13, Mist);
                for (int i = 0; i < labels.Length; i++)
                {
                    int x = -308 + i*101;
                    lights[i] = Band(keys, x, 0, 94, 40, Ink);
                    labels[i] = hud.Caption(keys, "", x, 0, 94, 20, Color.white);
                }
            }

            internal void Reset()
            {
                root.gameObject.SetActive(false);
                System.Array.Clear(litUntil, 0, litUntil.Length);
                System.Array.Clear(trail, 0, trail.Length);
            }

            internal void Draw(in InputFrame f, bool sequence)
            {
                if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
                if (keys.gameObject.activeSelf == sequence)
                {
                    keys.gameObject.SetActive(!sequence);
                    grid.anchoredPosition = new Vector2(sequence ? -219 : -408, 0);
                }
                // Keep a short history of the quantized directions actually sent
                // to combat, not the analog stick's unfiltered physical position.
                float now = Time.unscaledTime;
                int cell = 4 + f.Horizontal + (f.JumpPressed ? 3 : f.Crouch ? -3 : 0);
                trail[cell] = now + .48f;
                for (int i = 0; i < directions.Length; i++)
                    directions[i].color = i == cell ? Gold :
                        Color.Lerp(new Color32(46,68,94,255), Cyan, (trail[i] - now)/.48f);
                if (sequence) return;
                for (int i = 0; i < labels.Length; i++)
                {
                    var action = (PadAction)i;
                    if (revision != LocalPads.Revision) labels[i].text = LocalPads.Key(0, action) + " " + Names[i];
                    bool pressed = action switch
                    {
                        PadAction.Punch => f.NormalPressed, PadAction.Kick => f.KickPressed,
                        PadAction.Heavy => f.HeavyPressed, PadAction.Roundhouse => f.RoundhousePressed,
                        PadAction.Guard => f.Guard, PadAction.Pulse => f.UltimatePressed,
                        PadAction.Breakthrough => f.BreakthroughHeld || f.BurstPressed,
                        _ => f.FinisherPressed || f.BurstPressed
                    };
                    if (pressed) litUntil[i] = now + .14f;
                    bool on = litUntil[i] > now;
                    lights[i].color = on ? Gold : new Color32(31,55,82,255);
                    labels[i].color = on ? Ink : Color.white;
                }
                revision = LocalPads.Revision;
            }
        }
    }
}
