using Cd.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace Cd.Duel
{
    public sealed partial class DuelHud
    {
        static readonly Color Ink = new Color32(7, 18, 37, 245), Mist = new Color32(175, 199, 224, 255);
        static readonly Color Miss = new Color32(255, 139, 118, 255);
        Texture2D timingRing;
        CommandStrip firstCommand, secondCommand;
        RectTransform windup, contest;
        Text windupTitle, windupHint, clashTitle, clashHint, cue;
        DuelShape chargeBar;
        Dial firstDial, secondDial;

        const int ConfirmStep = FinisherCommand.DirectionCount;
        internal static string CommandArrows(bool fish, int facing) =>
            fish == (facing > 0) ? "↓↘→" : "↓↙←";

        static RectTransform Place(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        static Image Band(Transform parent, float x, float y, float w, float h, Color tint)
        {
            var image = Place(parent, "Band", x, y, w, h).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = tint;
            return image;
        }

        Text Caption(Transform parent, string value, float x, float y, float w, int size, Color tint, bool latin = false)
        {
            var text = Place(parent, "Label", x, y, w, size * 1.6f).gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.font = latin && display ? display : chinese ? chinese : left.ready.font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = tint;
            text.text = value;
            return text;
        }

        sealed class CommandStrip
        {
            readonly RectTransform panel;
            readonly Text[] keys = new Text[ConfirmStep + 1];
            readonly Image[] marks = new Image[ConfirmStep + 1];
            readonly Color accent;
            readonly int seat;
            int progress = -1;
            string motion;

            internal CommandStrip(DuelHud hud, bool first)
            {
                seat = first ? 0 : 1;
                accent = first ? Gold : Cyan;
                panel = Place(hud.transform, "终结技指令", first ? 297 : -297, 149, 272, 56);
                // Keep the input order left-to-right even under the mirrored P2 HUD.
                panel.anchorMin = panel.anchorMax = first ? Vector2.zero : Vector2.right;
                Band(panel, 0, 0, 272, 56, Ink);
                for (int i = 0; i < keys.Length; i++)
                {
                    float x = (i - ConfirmStep * .5f) * 64;
                    marks[i] = Band(panel, x, -23, 50, 4, Mist);
                    keys[i] = hud.Caption(panel, "", x, 2, 54, i == ConfirmStep ? 28 : 32, Mist);
                }
            }

            internal void Show(bool visible, string arrows, int completed, bool online)
            {
                if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
                if (!visible) return;
                keys[ConfirmStep].text = LocalPads.Key(online ? 0 : seat, PadAction.Finish);
                if (progress == completed && arrows == motion) return;
                if (arrows != motion)
                    for (int i = 0; i < ConfirmStep; i++) keys[i].text = arrows[i].ToString();
                motion = arrows;
                progress = completed;
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].color = i < completed ? accent : i == completed ? Color.white : Mist;
                    marks[i].color = i <= completed ? keys[i].color : new Color32(49, 69, 94, 255);
                    marks[i].rectTransform.localScale = new Vector3(1, i == completed ? 2 : 1, 1);
                }
            }
        }

        // Both target and moving circles share a single antialiased texture.
        RawImage Ring(Transform parent, float diameter, Color tint)
        {
            if (!timingRing)
            {
                const int n = 256;
                var pixels = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = x - 127.5f, dy = y - 127.5f;
                        float distance = Mathf.Abs(Mathf.Sqrt(dx*dx + dy*dy) - 121);
                        pixels[y*n+x] = new Color(1, 1, 1, Mathf.Clamp01(5.5f - distance));
                    }
                timingRing = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                timingRing.SetPixels32(pixels);
                timingRing.Apply(false, true);
            }
            var ring = Place(parent, "Ring", 0, 0, diameter, diameter).gameObject.AddComponent<RawImage>();
            ring.texture = timingRing;
            ring.color = tint;
            ring.raycastTarget = false;
            return ring;
        }

        sealed class Dial
        {
            readonly Text seat, key, grade, offset;
            readonly Text technique;
            readonly Image portrait;
            readonly Side side;
            readonly RectTransform card;
            readonly RawImage moving, goal;
            readonly Color accent;
            readonly bool first;
            int lastError = int.MinValue;

            internal Dial(DuelHud hud, bool p1)
            {
                first = p1;
                accent = p1 ? Gold : Cyan;
                side = p1 ? hud.left : hud.right;
                card = Place(hud.contest, p1 ? "P1 特写" : "P2 特写", p1 ? -748 : 748, 0, 274, 338);
                Band(card, 0, 0, 274, 338, Ink);
                Band(card, 0, 165, 274, 8, accent);
                portrait = Band(card, 0, 30, 256, 256, Color.white);
                if (!first) portrait.rectTransform.localScale = new Vector3(-1,1,1);
                technique = hud.Caption(card, "", 0, -133, 262, 31, accent);
                var root = Place(hud.contest, p1 ? "P1" : "P2", p1 ? -365 : 365, 10, 350, 350);
                seat = hud.Caption(root, "", 0, 203, 280, 32, accent, true);
                goal = hud.Ring(root, 146, Mist);
                moving = hud.Ring(root, 146, accent);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 axis = Quaternion.Euler(0, 0, i * 90) * Vector3.right;
                    Band(root, axis.x * 79, axis.y * 79, 13, 4, accent).rectTransform.localRotation =
                        Quaternion.Euler(0, 0, i * 90);
                }
                key = hud.Caption(root, "", 0, 0, 120, 62, Color.white);
                grade = hud.Caption(root, "", 0, -192, 340, 38, accent, true);
                offset = hud.Caption(root, "", 0, -234, 360, 23, Mist);
            }

            internal void Draw(int tick, int error, bool cpu, bool won, int onlineSide)
            {
                bool ended = tick > MatchController.ClashInputEnd;
                bool waiting = error < 0 && !ended;
                portrait.sprite = side.portrait.overrideSprite ? side.portrait.overrideSprite : side.portrait.sprite;
                portrait.color = ended && !won ? new Color(.64f,.67f,.74f,1) : Color.white;
                technique.text = FinisherName(side.fish);
                float entry = Mathf.SmoothStep(0,1,Mathf.Clamp01(tick/10f));
                card.anchoredPosition = new Vector2((first ? -1 : 1) * Mathf.Lerp(1070,748,entry),0);
                card.localScale = Vector3.one * (won ? 1.08f : 1f);
                int delta = MatchController.ClashTargetTick - tick;
                bool hitTime = Mathf.Abs(delta) <= 3;
                seat.text = first ? "P1" : cpu ? "CPU" : "P2";
                int seatIndex = first ? 0 : 1;
                key.text = cpu ? "CPU" : onlineSide >= 0 && onlineSide != seatIndex ? "对手" :
                    LocalPads.Key(onlineSide >= 0 ? 0 : seatIndex, PadAction.Punch);
                key.fontSize = key.text.Length >= 3 ? 41 : 62;
                key.color = won || hitTime ? accent : Color.white;
                seat.rectTransform.localScale = Vector3.one * (won ? 1.25f : 1);
                // Continue through the target so a late input has a visible reference.
                moving.rectTransform.localScale = Vector3.one * (1 + 1.4f * delta / MatchController.ClashTargetTick);
                moving.enabled = !ended;
                moving.color = hitTime ? Color.white : accent;
                goal.color = ended ? won ? accent : Mist : hitTime ? accent : new Color32(133, 156, 182, 255);
                int value = waiting ? -2 : error;
                if (value == lastError) return;
                lastError = value;
                grade.text = waiting ? "" : error < 0 || error > 10 ? "MISS" :
                    error <= 3 ? "PERFECT" : error <= 6 ? "GREAT" : "GOOD";
                grade.color = error < 0 || error > 10 ? Miss : error <= 3 ? Gold : Cyan;
                offset.text = waiting ? "等待输入" : error < 0 ? "未按键" : $"误差 {error} 帧    {Mathf.RoundToInt(error * 1000f / MatchRules.FramesPerSecond)} ms";
            }
        }

        void CreateFinisherHud()
        {
            firstCommand = new CommandStrip(this, true);
            secondCommand = new CommandStrip(this, false);
            windup = Place(transform, "终结技前摇", 0, 132, 600, 118);
            Band(windup, 0, 0, 600, 118, Ink);
            windupTitle = Caption(windup, "", 0, 24, 580, 36, Gold);
            windupHint = Caption(windup, "", 0, -23, 580, 24, Color.white);
            chargeBar = Band(windup, 0, -55, 600, 7, Gold).gameObject.AddComponent<DuelShape>();
            chargeBar.bottom = Gold;
            chargeBar.segments = MatchController.ChargeDuration;
            contest = Place(transform, "终结对拼", 0, -58, 1190, 546);
            Band(contest, 0, 58, 4000, 4000, new Color32(2, 8, 22, 132));
            var panel = Band(contest, 0, 0, 1190, 546, Ink).gameObject.AddComponent<DuelShape>();
            panel.bottom = new Color32(15, 38, 64, 249);
            panel.leftSlope = panel.rightSlope = 36;
            Band(contest, -274, 271, 600, 4, Gold);
            Band(contest, 274, -271, 600, 4, Cyan);
            firstDial = new Dial(this, true);
            secondDial = new Dial(this, false);
            clashTitle = Caption(contest, "", 0, 118, 350, 39, Gold);
            clashHint = Caption(contest, "", 0, 16, 340, 28, Color.white);
            cue = Caption(contest, "", 0, -103, 340, 48, Cyan);
            // F1 in a directly opened stage must cover the frozen clash and lesson.
            instructions.transform.SetAsLastSibling();
        }

        internal void ShowFinisher<T>(in T match, bool tutorialDemo, int displayClashTick = 0) where T : IFinisherView
        {
            if (!contest) CreateFinisherHud();
            var state = match.Snapshot;
            bool cpu = right.tag.text == "CPU";
            int tick = displayClashTick > 0 ? displayClashTick : match.ClashTick;
            bool clash = tick > 0;
            bool charging = !clash && match.ChargeTick > 0;
            bool show = !clash && !state.IsRoundOver && match.FinisherTick == 0;
            bool stopped = show && !charging && match.StoppedBy != FinisherStop.None;
            firstCommand.Show(show && onlineSide != 1 && state.Player.Token >= MatchRules.MaxEnergy,
                CommandArrows(left.fish, state.Player.Facing), match.PlayerCommand, onlineSide >= 0);
            secondCommand.Show(show && onlineSide != 0 && !cpu && state.Rival.Token >= MatchRules.MaxEnergy,
                CommandArrows(right.fish, state.Rival.Facing), match.RivalCommand, onlineSide >= 0);
            if (windup.gameObject.activeSelf != (charging || stopped)) windup.gameObject.SetActive(charging || stopped);
            if (contest.gameObject.activeSelf != clash) contest.gameObject.SetActive(clash);
            if (stopped)
            {
                bool first = match.StoppedPlayer;
                windupTitle.text = (first ? "P1" : cpu ? "CPU" : "P2") + "   ·   " + FinisherName(first ? left.fish : right.fish);
                windupTitle.color = first ? Gold : Cyan;
                windupHint.text = match.StoppedBy switch
                {
                    FinisherStop.OutOfReach => "距离太远    靠近对手再发动",
                    FinisherStop.Evaded => "对手已避开",
                    FinisherStop.Blocked => "已被格挡    只造成 20% 伤害",
                    _ => "蓄力被打断"
                };
                chargeBar.Fill(0);
            }
            if (charging)
            {
                bool first = match.ChargingPlayer;
                bool canClash = match.ChargeTick <= MatchController.ClashWindow &&
                    (first ? state.Rival.Token : state.Player.Token) >= MatchRules.MaxEnergy;
                windupTitle.text = (first ? "P1" : cpu ? "CPU" : "P2") + "   ·   " + FinisherName(first ? left.fish : right.fish);
                windupTitle.color = first ? Gold : Cyan;
                windupHint.text = first && cpu || onlineSide == (first ? 0 : 1) ? "终结技发动" : (first ? "P2  按住 " : "P1  按住 ") +
                    LocalPads.Key(onlineSide >= 0 ? 0 : first ? 1 : 0,PadAction.Guard) +
                    (canClash ? " 格挡，或完成终结技指令对拼" : " 格挡");
                chargeBar.Fill(match.ChargeTick / (float)MatchController.ChargeDuration);
            }
            if (!clash) return;
            bool ended = tick > MatchController.ClashInputEnd;
            int win = ended ? match.ClashWinner : 0;
            firstDial.Draw(tick, match.PlayerError, false, win == 1, onlineSide);
            secondDial.Draw(tick, match.RivalError, cpu, win == 2, onlineSide);
            clashTitle.text = tutorialDemo ? "对拼教学" : "终结对拼";
            if (!ended)
            {
                int distance = MatchController.ClashTargetTick - tick;
                clashHint.text = "双圈重合时\n按一次刺拳";
                cue.color = Gold;
                cue.text = distance > 3 ? "准备" : distance >= -3 ? "按！" : distance >= -10 ? "快按" : "结束";
                return;
            }
            bool trade = win == 0 && match.PlayerError is >= 0 and <= 10;
            clashHint.text = win == 0 ? trade ? "双方命中，各扣 30 HP" : "双方未命中" :
                FinisherName(win == 1 ? left.fish : right.fish);
            cue.color = win == 1 ? Gold : win == 2 ? Cyan : Mist;
            cue.text = win == 0 ? "平手" : win == 1 ? "P1 胜" : cpu ? "CPU 胜" : "P2 胜";
        }
    }
}
