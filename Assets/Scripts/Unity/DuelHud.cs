using Cd.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace Cd.Duel
{
    [RequireComponent(typeof(Canvas))]
    public sealed class DuelHud : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Side
        {
            public Text tag, health, percent, ready, move, outcome, hits, damage, parry;
            public DuelShape life, trail, defense, energy, charge;
            public CanvasGroup ribbon, chain, burst, pulse;
            public RectTransform breakthrough;
            public RectTransform[] sparks;
            public Color accent;

            internal float contactTime, streakTime;
            internal int count;
            internal double total;
            internal Vector3 contact;
            internal CombatEventKind kind;
            internal int lastHp, lastEnergy, lastLevel;

            internal void Clear()
            {
                contactTime = streakTime = count = 0;
                lastHp = lastEnergy = lastLevel = -1;
                trail.Fill(1);
            }

            internal void Show(FighterSnapshot f, float dt)
            {
                int hp = Mathf.CeilToInt((float)f.Hp);
                if (lastHp != hp) health.text = (lastHp = hp).ToString();
                int value = (int)f.Token;
                if (lastEnergy != value || lastLevel != f.Level)
                {
                    lastEnergy = value;
                    lastLevel = f.Level;
                    percent.text = value + "%";
                    ready.text = f.Level > 0 ? "觉醒  ×1.2" : value >= 100 ? "突破就绪" :
                        value >= 50 ? "脉冲就绪" : "能量积蓄";
                    ready.color = value >= 50 || f.Level > 0 ? accent : Color.white;
                }
                life.Fill((float)f.Hp / (float)MatchRules.Default.InitialHp);
                if (contactTime < .86f) trail.Fill(Mathf.MoveTowards(trail.amount, life.amount, dt * .48f));
                defense.Fill((float)f.Defense / (float)MatchRules.Default.InitialDefense);
                energy.Fill(value / 100f);
                ribbon.alpha = Mathf.Clamp01(streakTime * 5);
                chain.alpha = count > 1 ? ribbon.alpha : 0;
            }
        }

        public Side left, right;
        public Text timer, mode, result, winner;
        public GameObject instructions, victory;
        public CanvasGroup intro;
        float introTime;
        public Text[] displayType, chineseType;
        Font display, chinese;
        int lastSecond;
        RectTransform canvasRect;

        // Use locally installed fonts without redistributing OS font files.
        void Awake()
        {
            display = Font.CreateDynamicFontFromOSFont(new[]{"Impact","Arial Black","Arial"}, 64);
            chinese = Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Noto Sans CJK SC","PingFang SC","Arial"}, 32);
            var fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (display) foreach (var label in displayType) if (label && label.font == fallback) label.font = display;
            if (chinese) foreach (var label in chineseType) if (label && label.font == fallback) label.font = chinese;
        }

        void OnDestroy()
        {
            if (display) Destroy(display);
            if (chinese) Destroy(chinese);
        }

        public void Begin(bool cpu)
        {
            canvasRect = (RectTransform)transform;
            lastSecond = -1;
            introTime = 0;
            left.Clear();
            right.Clear();
            right.tag.text = cpu ? "CPU" : "P2";
            mode.text = cpu ? "电脑陪练" : "本地双人";
            instructions.SetActive(false);
            victory.SetActive(false);
        }

        public void Impact(Vector3 point, CombatEvent e, MoveId move)
        {
            bool p1 = e.Target == FighterId.Player;
            Side target = p1 ? left : right, attacker = p1 ? right : left;
            target.contactTime = 1.1f;
            target.kind = e.Kind;
            target.contact = point;
            target.parry.text = e.Kind == CombatEventKind.Hit ? "" :
                e.Kind == CombatEventKind.Blocked ? "格挡" : "破防";
            target.count = 0;
            attacker.move.text = move switch
            {
                MoveId.Normal => "刺拳", MoveId.Kick => "正踢", MoveId.Heavy => "重直拳",
                MoveId.Roundhouse => "回旋踢", MoveId.Ultimate => "脉冲", _ => "交锋"
            };
            attacker.outcome.text = e.Kind == CombatEventKind.Hit ? "命中" :
                e.Kind == CombatEventKind.Blocked ? "被格挡" : "破防";
            // Short hit streak for the display only. No change to stun or damage rules.
            if (attacker.streakTime <= 0 || e.Kind != CombatEventKind.Hit) attacker.count = 0;
            if (e.Kind == CombatEventKind.Hit)
            {
                if (attacker.count++ == 0) attacker.total = 0;
                attacker.total += e.Amount;
                attacker.hits.text = attacker.count + " HITS";
                attacker.damage.text = attacker.total.ToString("0.##") + " DMG";
            }
            attacker.streakTime = 1.1f;
        }

        Vector2 Project(Camera camera, Vector3 point)
        {
            Vector3 p = camera.WorldToViewportPoint(point);
            return Vector2.Scale(new Vector2(p.x-.5f, p.y-.5f), canvasRect.rect.size);
        }

        void Effects(Camera camera, Side side, FighterSnapshot f)
        {
            bool charging = f.State == FighterStateType.Breakthrough;
            if (side.breakthrough.gameObject.activeSelf != charging) side.breakthrough.gameObject.SetActive(charging);
            if (charging)
            {
                side.breakthrough.anchoredPosition = Project(camera, new Vector3((float)f.X, 1.74f, 0));
                side.charge.Fill((float)f.BreakthroughSeconds / 3);
            }
            bool beam = f.Move == MoveId.Ultimate && f.ActionFrame >= 12 && f.ActionFrame < 35;
            side.pulse.alpha = beam ? Mathf.InverseLerp(35, 22, f.ActionFrame) : 0;
            if (beam)
            {
                var p = (RectTransform)side.pulse.transform;
                p.anchoredPosition = Project(camera, new Vector3((float)f.X + f.Facing*.48f, 1.16f, 0));
                float length = 1.56f * canvasRect.rect.height / (2*camera.orthographicSize);
                p.localScale = new Vector3(f.Facing * Mathf.InverseLerp(12,18,f.ActionFrame) * length/500, 1, 1);
            }
            float t = Mathf.Clamp01((1.1f - side.contactTime) / .34f);
            side.burst.alpha = 1 - t;
            if (t >= 1) return;
            ((RectTransform)side.burst.transform).anchoredPosition = Project(camera, side.contact);
            var color = side.kind == CombatEventKind.Blocked ? right.accent : left.accent;
            side.parry.color = color;
            side.parry.rectTransform.anchoredPosition = Vector2.up * (125 + 50*t);
            for (int i = 0; i < side.sparks.Length; i++)
            {
                var ray = side.sparks[i];
                ray.anchoredPosition = ray.localRotation * Vector3.right * (t * 115);
                ray.localScale = new Vector3(1-t,1,1);
                if (i%3 != 0) ray.GetComponent<Image>().color = color;
            }
        }

        public void Show(Camera camera, MatchSnapshot state, float dt, float finish)
        {
            if (introTime < 1)
            {
                introTime = Mathf.Min(1, introTime + dt);
                if (left.contactTime > 0 || right.contactTime > 0) introTime = 1;
                intro.alpha = Mathf.Clamp01(Mathf.Min(introTime * 9, (1 - introTime) * 4));
                intro.transform.localScale = Vector3.one * (1 + .28f * Mathf.Pow(1 - introTime, 14));
            }
            left.Show(state.Player, dt);
            right.Show(state.Rival, dt);
            Effects(camera, left, state.Player);
            Effects(camera, right, state.Rival);
            int sec = Mathf.CeilToInt((float)state.RemainingSeconds);
            if (sec != lastSecond)
            {
                timer.text = (lastSecond = sec).ToString("00");
                timer.color = sec <= 5 ? new Color32(255,99,62,255) : Color.white;
            }
            if (finish > .5f && !victory.activeSelf)
            {
                result.text = state.RemainingFrames == 0 ? "TIME" : "K.O.";
                double a = state.Player.Hp, b = state.Rival.Hp;
                winner.text = a == b ? "平局" : (a > b ? left : right).tag.text + "   胜出";
                winner.color = a == b ? Color.white : (a > b ? left : right).accent;
                victory.SetActive(true);
            }
        }

        public void Advance(float dt)
        {
            left.contactTime -= dt;
            right.contactTime -= dt;
            left.streakTime -= dt;
            right.streakTime -= dt;
        }
    }
}

