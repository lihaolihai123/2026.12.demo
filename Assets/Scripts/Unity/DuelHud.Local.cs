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

        internal sealed class LocalMeter
        {
            readonly Side side;
            readonly Text burstLabel;
            readonly Image energy, life;
            readonly string burstKey, finishKey;
            readonly Image[] motes = new Image[18];
            int lastSeconds = -1;
            bool active;

            internal LocalMeter(Side s, bool first, Font font)
            {
                side = s;
                burstKey = first ? "L" : "6";
                finishKey = first ? "O" : "9";
                energy = s.energy.GetComponent<Image>();
                life = s.life.GetComponent<Image>();
                s.energy.segments = 10;
                s.energy.bottom = new Color32(16,91,248,255);
                s.defense.bottom = new Color32(218,131,12,255);
                s.defense.GetComponent<Image>().color = Gold;
                burstLabel = s.energy.transform.parent.Find("Title").GetComponent<Text>();
                burstLabel.font = font;
                burstLabel.fontSize = 27;
                burstLabel.alignment = TextAnchor.MiddleCenter;
                burstLabel.rectTransform.anchoredPosition = new Vector2(81,-24);
                s.ready.rectTransform.anchoredPosition = new Vector2(245,-24);
                s.ready.rectTransform.sizeDelta = new Vector2(184,42);
                s.ready.fontSize = 25;
                s.ready.alignment = TextAnchor.MiddleCenter;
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
                    burstLabel.text = boosted ? $"爆气 {seconds}s" : seconds > 0 ? $"冷却 {seconds}s" : burstKey+" 爆气";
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
                    full && side.fish ? finishKey+" 终结就绪" : follow ? "可追击" :
                    full && f.Level == 0 ? "突破就绪" : f.Level > 0 ? "已突破" :
                    f.Token >= 20 ? "脉冲就绪" : "命中蓄能";
                side.ready.color = f.State == FighterStateType.Parry ? Gold : full ? Color.Lerp(Gold, Color.white, glow) : follow ? Gold :
                    f.Token >= 20 ? Cyan : Color.white;
                bool low = side.life.amount <= .25f;
                side.life.bottom = low ? new Color32(185,31,39,255) : new Color32(14,157,98,255);
                life.color = low ? new Color32(255,108,80,255) : new Color32(125,255,174,255);
            }
        }

        void SetupLocal(DuelLessons lessons)
        {
            guide = lessons;
            if (left.meter != null) return;
            EnsureFonts();
            var font = chinese ? chinese : left.ready.font;
            left.meter = new LocalMeter(left,true,font);
            right.meter = new LocalMeter(right,false,font);
            foreach (var label in instructions.GetComponentsInChildren<Text>(true))
            {
                if (label.name == "Rules")
                    label.text = "拳脚命中回蓝    L / 6 爆气消耗 50    O / 9 大肥鱼满蓝终结技";
                if (label.name == "Action" && label.text.StartsWith("脉冲")) label.text = "脉冲   ·   20 能量";
            }
            if (guide == null) return;
            var banner = new GameObject("教学指引",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            banner.raycastTarget = false;
            banner.color = new Color32(7,22,44,235);
            var r = banner.rectTransform;
            r.SetParent(transform,false);
            r.anchorMin = r.anchorMax = new Vector2(.5f,1);
            r.sizeDelta = new Vector2(832,128);
            r.anchoredPosition = new Vector2(0,-245);
            banner.gameObject.AddComponent<DuelShape>().bottom = new Color32(13,37,66,228);
            Text Label(string name, int size, float y, Color color)
            {
                var t = new GameObject(name,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                t.rectTransform.SetParent(r,false);
                t.rectTransform.anchoredPosition = new Vector2(0,y);
                t.rectTransform.sizeDelta = new Vector2(818,48);
                t.raycastTarget = false;
                t.font = font;
                t.fontSize = size;
                t.color = color;
                t.alignment = TextAnchor.MiddleCenter;
                return t;
            }
            lessonTitle = Label("课次",24,42,Gold);
            lessonHint = Label("目标",32,2,Color.white);
            lessonControls = Label("教学按键",22,-41,Cyan);
        }

        void ShowLesson(in MatchSnapshot state)
        {
            intro.alpha = 0;
            mode.text = "新手教学";
            lessonTitle.text = $"实战训练      {guide.Step:00}  /  {DuelLessons.Last}";
            lessonHint.text = guide.Hint(state);
            lessonHint.color = guide.Passed ? Gold : Color.white;
            lessonControls.text = guide.Step == DuelLessons.Last ? "Backspace  上一课     R  重练" :
                "Backspace  上一课     R  重练     Tab  跳过";
        }
    }
}
