using Cd.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace Cd.Duel
{
    public sealed partial class DuelHud
    {
        static readonly Color Cyan = new Color32(113,232,255,255), Gold = new Color32(255,214,97,255);
        DuelLessons guide;
        Text lessonTitle, lessonHint, lessonControls;
        RectTransform lessonPanel, lessonKeys;
        readonly Image[] lessonCaps = new Image[ConfirmStep + 1];
        readonly Text[] lessonLetters = new Text[ConfirmStep + 1];

        internal sealed class LocalMeter
        {
            readonly Side side;
            readonly Text burstLabel;
            readonly Image energy, life;
            string burstKey;
            readonly Image[] motes = new Image[18];
            int lastSeconds = -1;
            bool active;

            internal LocalMeter(Side s, Font font)
            {
                side = s;
                energy = s.energy.GetComponent<Image>();
                life = s.life.GetComponent<Image>();
                s.energy.segments = 10;
                s.energy.bottom = new Color32(16,91,248,255);
                s.defense.bottom = new Color32(218,131,12,255);
                s.defense.GetComponent<Image>().color = Gold;
                burstLabel = s.energy.transform.parent.Find("Title").GetComponent<Text>();
                burstLabel.font = font;
                burstLabel.fontSize = 27;
                burstLabel.resizeTextForBestFit = true;
                burstLabel.resizeTextMinSize = 16;
                burstLabel.resizeTextMaxSize = 27;
                burstLabel.alignment = TextAnchor.MiddleCenter;
                burstLabel.rectTransform.anchoredPosition = new Vector2(81,-24);
                s.ready.rectTransform.anchoredPosition = new Vector2(245,-24);
                s.ready.rectTransform.sizeDelta = new Vector2(184,42);
                s.ready.fontSize = 25;
                s.ready.alignment = TextAnchor.MiddleCenter;
            }

            internal void Bind(string key)
            {
                burstKey = key;
                lastSeconds = -1;
            }

            internal void Aura(RectTransform canvas, Vector2 feet, float height, int remaining)
            {
                if (remaining == 0 && !motes[0]) return;
                float elapsed = (MatchRules.BurstDuration - remaining) / 60f;
                float flare = Mathf.Clamp01(1 - elapsed * 2.6f);
                for (int i = 0; i < motes.Length; i++)
                {
                    if (!motes[i])
                    {
                        var ray = new GameObject("爆气 · 光点",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                        ray.rectTransform.SetParent(canvas,false);
                        ray.rectTransform.SetAsFirstSibling();
                        ray.raycastTarget = false;
                        var shape = ray.gameObject.AddComponent<DuelShape>();
                        shape.tip = .65f;
                        shape.bottom = new Color32(40,178,255,0);
                        motes[i] = ray;
                    }
                    var mote = motes[i];
                    mote.enabled = remaining > 0;
                    if (!mote.enabled) continue;
                    float t = Mathf.Repeat(elapsed * (.68f + .11f * (i%5)) + i * .373f, 1);
                    float x = Mathf.Sin(i * 4.12f + t * .84f) * (.24f + .12f * flare);
                    var r = mote.rectTransform;
                    r.anchoredPosition = feet + height * new Vector2(x, .025f + 1.05f*t);
                    r.sizeDelta = height * new Vector2(.009f + flare*.007f, .055f + .028f * (i%3) + .18f*flare);
                    r.localRotation = Quaternion.Euler(0,0,-x*36);
                    var color = i%3==0 ? Gold : Cyan;
                    color.a = Mathf.Sin(t*Mathf.PI) * Mathf.Min(1, remaining/18f);
                    mote.color = color;
                }
            }

            internal void Refresh(in FighterSnapshot f)
            {
                bool full = f.Token >= MatchRules.MaxEnergy;
                bool boosted = f.BurstTicks > 0;
                int seconds = Mathf.CeilToInt((boosted ? f.BurstTicks : f.BurstCooldownTicks) / 60f);
                if (seconds != lastSeconds || boosted != active)
                {
                    active = boosted;
                    lastSeconds = seconds;
                    burstLabel.text = boosted ? $"爆气 {seconds}s" : seconds > 0 ? $"冷却 {seconds}s" :
                        burstKey == "" ? "爆气" : burstKey+" 爆气";
                }
                burstLabel.color = boosted ? Gold : seconds == 0 && f.Token >= 50 ? Cyan : Color.white;
                float glow = full ? .55f + .45f * Mathf.Sin(Time.time * 8f) : 0;
                energy.color = Color.Lerp(Cyan, Color.white, glow);
                side.energy.bottom = Color.Lerp(new Color32(22,89,238,255),new Color32(20,187,255,255),glow);
                if (full) energy.SetVerticesDirty();
                bool follow = f.CancelFrames > 0;
                side.ready.text = f.State == FighterStateType.KnockedDown ? "倒地保护" :
                    f.State == FighterStateType.GettingUp ? "起身保护" :
                    f.State == FighterStateType.Parry ? "可反击" :
                    f.Move == MoveId.Heavy && follow ? "可空追" :
                    full ? FinisherName(side.fish) : follow ? "可追击" : f.Level > 0 ? "已突破" :
                    f.Token >= 20 ? "脉冲就绪" : "命中蓄能";
                side.ready.color = f.State == FighterStateType.Parry ? Gold : full ? Color.Lerp(Gold, Color.white, glow) : follow ? Gold :
                    f.Token >= 20 ? Cyan : Color.white;
                bool low = side.life.amount <= .25f;
                side.life.bottom = low ? new Color32(185,31,39,255) : new Color32(14,157,98,255);
                life.color = low ? new Color32(255,108,80,255) : new Color32(125,255,174,255);
            }
        }

        void SetupLocal(DuelLessons lessons, bool cpu)
        {
            guide = lessons;
            EnsureFonts();
            var font = chinese ? chinese : left.ready.font;
            left.meter ??= new LocalMeter(left,font);
            right.meter ??= new LocalMeter(right,font);
            RefreshLocalLabels(cpu);
            if (lessonPanel) lessonPanel.gameObject.SetActive(guide != null);
            if (guide == null || lessonPanel) return;
            var banner = new GameObject("教学指引",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            banner.raycastTarget = false;
            banner.color = new Color32(7,22,44,235);
            var r = banner.rectTransform;
            lessonPanel = r;
            r.SetParent(transform,false);
            r.anchorMin = r.anchorMax = new Vector2(.5f,1);
            r.sizeDelta = new Vector2(960,134);
            r.anchoredPosition = new Vector2(0,-244);
            banner.gameObject.AddComponent<DuelShape>().bottom = new Color32(13,37,66,228);
            Text Label(string name, int size, float y, Color color)
            {
                var t = new GameObject(name,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                t.rectTransform.SetParent(r,false);
                t.rectTransform.anchoredPosition = new Vector2(0,y);
                t.rectTransform.sizeDelta = new Vector2(942,48);
                t.raycastTarget = false;
                t.font = font;
                t.fontSize = size;
                t.color = color;
                t.alignment = TextAnchor.MiddleCenter;
                return t;
            }
            lessonTitle = Label("课次",24,43,Gold);
            lessonHint = Label("目标",30,2,Color.white);
            lessonControls = Label("教学按键",21,-42,Cyan);
            lessonKeys = Place(r, "搓招键位", 0,-22, 420,44);
            for (int i=0;i<lessonCaps.Length;i++)
            {
                float x = (i - ConfirmStep * .5f) * 108;
                lessonCaps[i] = Band(lessonKeys, x,0,94,40,Ink);
                lessonLetters[i] = Caption(lessonKeys,"",x,0,94,24,Color.white);
            }
        }

        void ShowLesson(in MatchSnapshot state)
        {
            intro.alpha = 0;
            mode.text = "新手教学";
            bool demo = guide.Demonstrating;
            bool sequence = guide.MotionLesson;
            bool pad = LocalPads.Pad(0) != null;
            bool expand = sequence || pad;
            lessonPanel.sizeDelta = new Vector2(960,expand ? 190 : 134);
            lessonTitle.rectTransform.anchoredPosition = new Vector2(0,expand ? 69 : 43);
            lessonHint.rectTransform.anchoredPosition = new Vector2(0,expand ? 29 : 2);
            lessonControls.rectTransform.anchoredPosition = new Vector2(0,expand ? -69 : -42);
            lessonTitle.color = demo ? Gold : Cyan;
            string phase = demo ? sequence && guide.MotionIndex >= 0 ? "慢动作示范" : "角色示范" : "轮到你了";
            lessonTitle.text = $"{guide.Step:00}  /  {DuelLessons.Last}      {guide.Title}      ·      {phase}";
            string hint = guide.Hint(state);
            lessonHint.text = pad ? PadHint(hint) : hint;
            lessonHint.color = guide.Passed ? Gold : Color.white;
            lessonControls.text = pad ? lessonPadControls : (demo ? "Enter  开始练习" : "R  重练") + "     V  重看示范" +
                (guide.Step > 1 ? "     Backspace  上一课" : "") +
                (guide.Step < DuelLessons.Last ? "     Tab  下一课" : "") +
                (guide.Step < 9 ? "     F4  终结技教学" : "");
            if (lessonKeys.gameObject.activeSelf != sequence) lessonKeys.gameObject.SetActive(sequence);
            if (pad) ShowPadInput(sequence);
            if (!sequence) return;
            bool rightward = guide.PlayerFish == (state.Player.Facing > 0);
            // The recognizer resets to zero as soon as a command is accepted.
            // Keep the confirm highlighted through the charge instead of
            // pointing back at the first down input during those twelve ticks.
            int progress = !demo && !guide.Retry && state.Player.Token < MatchRules.MaxEnergy ? ConfirmStep : guide.MotionIndex;
            string down = pad ? "↓" : "S";
            string diagonal = pad ? rightward ? "↘" : "↙" : rightward ? "S+D" : "S+A";
            string side = pad ? rightward ? "→" : "←" : rightward ? "D" : "A";
            for (int i=0; i<lessonCaps.Length; i++)
            {
                bool current = !guide.Passed && i == progress;
                bool done = guide.Passed || i < progress;
                lessonCaps[i].color = current ? Gold : done ? Cyan : new Color32(31,55,82,255);
                lessonLetters[i].color = current || done ? Ink : Color.white;
                lessonLetters[i].text = i == ConfirmStep ? LocalPads.Key(0,PadAction.Finish) :
                    i == 0 ? down : i == 1 ? diagonal : side;
            }
        }
    }
}
