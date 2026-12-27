using Cd.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace Cd.Duel
{
    [RequireComponent(typeof(Canvas))]
    public sealed partial class DuelHud : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Side
        {
            public Text fighterName;
            public Image portrait;
            public Text tag, health, percent, ready, move, outcome, hits, damage, parry;
            public DuelShape life, trail, defense, energy, charge;
            public CanvasGroup ribbon, chain, burst, pulse;
            public RectTransform breakthrough;
            public RectTransform[] sparks;
            public Color accent;

            internal float contactTime, streakTime, impactScale = 1f;
            internal int count;
            internal Vector3 contact;
            internal CombatEventKind kind;
            internal int lastHp, lastEnergy, lastLevel;
            bool canFollow, canCounter, canChase;
            internal bool fish;
            internal LocalMeter meter;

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
                bool chase = f.Move == MoveId.Heavy && f.CancelFrames > 0;
                bool counter = f.State == FighterStateType.Parry;
                if (lastEnergy != value || lastLevel != f.Level || canFollow != (f.CancelFrames > 0) ||
                    canCounter != counter || canChase != chase)
                {
                    canCounter = counter;
                    canChase = chase;
                    canFollow = f.CancelFrames > 0;
                    lastEnergy = value;
                    lastLevel = f.Level;
                    percent.text = value + "%";
                    ready.text = canCounter ? "可反击" : canChase ? "可跳追" : canFollow ? "可追击" : f.Level > 0 ? "觉醒  ×1.2" : value >= 100 ? "突破就绪" :
                        value >= 50 ? "脉冲就绪" : "能量积蓄";
                    ready.color = canCounter || canFollow ? new Color32(255,211,80,255) :
                        value >= 50 || f.Level > 0 ? accent : Color.white;
                }
                life.Fill((float)f.Hp / (float)(meter == null ? MatchRules.OnlineDuel : MatchRules.LocalDuel).InitialHp);
                meter?.Refresh(f);
                if (contactTime < .86f) trail.Fill(Mathf.MoveTowards(trail.amount, life.amount, dt * .48f));
                defense.Fill((float)f.Defense / (float)MatchRules.Default.InitialDefense);
                energy.Fill((float)f.Token / 100f);
                ribbon.alpha = Mathf.Clamp01(streakTime * 5);
                chain.alpha = count > 1 ? ribbon.alpha : 0;
            }
        }

        public Side left, right;
        [SerializeField] Sprite bigFishPortrait;

        internal static string FinisherName(bool bigFish) => bigFish ? "无量白饭" : "恕不续写";

        internal void SetFighter(bool isFirst, bool bigFish)
        {
            var side = isFirst ? left : right;
            side.fish = bigFish;
            side.fighterName.text = bigFish ? "BIGFISH" : "CLOUDE";
            side.portrait.overrideSprite = bigFish ? bigFishPortrait : null;
        }

        public Text timer, mode, result, winner, roundTitle, replay;
        public GameObject instructions, victory;
        public CanvasGroup intro;
        float introTime;
        public Text[] displayType, chineseType;
        Font display, chinese;
        int lastSecond;
        RectTransform canvasRect;
        [SerializeField] RectTransform[] footer;
        float footerHeight = -1f;

        // Use locally installed fonts without redistributing OS font files.
        void Awake()
        {
            if(DuelMenu.Instance)
                foreach(var label in GetComponentsInChildren<Text>(true))
                    if(label.name=="Shortcuts") label.text="Esc  暂停      /      F1  招式      /      R  重开";
            EnsureFonts();
        }

        void EnsureFonts()
        {
            if (chinese) return;
            display = Font.CreateDynamicFontFromOSFont(new[]{"Impact","Arial Black","Arial"}, 64);
            chinese = Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Noto Sans CJK SC","PingFang SC","Arial"}, 32);
            var fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (display) foreach (var label in displayType) if (label && label.font == fallback) label.font = display;
            if (chinese) foreach (var label in chineseType) if (label && label.font == fallback) label.font = chinese;
        }

        void OnDestroy()
        {
            if (timingRing) Destroy(timingRing);
            if (display) Destroy(display);
            if (chinese) Destroy(chinese);
        }

        int onlineSide = -1;

        public void Begin(bool cpu, MatchSnapshot state, bool local = false, DuelLessons lessons = null,
            int onlineSeat = -1)
        {
            onlineSide = onlineSeat;
            if (local) SetupLocal(lessons, cpu);
            canvasRect = (RectTransform)transform;
            lastSecond = -1;
            introTime = 0;
            left.Clear();
            right.Clear();
            right.tag.text = cpu ? "CPU" : "P2";
            mode.text = $"{(onlineSide >= 0 ? "联机" : cpu ? "电脑陪练" : "本地双人")}   {state.PlayerWins} - {state.RivalWins}";
            roundTitle.text = $"ROUND {state.RoundNumber}";
            instructions.SetActive(false);
            victory.SetActive(false);
        }

        internal void AlignImpact(bool firstTarget, Vector3 point, int strength)
        {
            Side target = firstTarget ? left : right;
            target.contact = point;
            target.impactScale = Mathf.Lerp(.72f, 1.24f, Mathf.InverseLerp(2, 6, strength));
        }

        public void Impact(Vector3 point, CombatEvent e) => Impact(point, e, true);

        internal void Impact(Vector3 point, CombatEvent e, bool showContact)
        {
            bool p1 = e.Target == FighterId.Player;
            Side target = p1 ? left : right, attacker = p1 ? right : left;
            target.contactTime = showContact ? 1.1f : 0;
            target.impactScale = 1f;
            target.kind = e.Kind;
            target.contact = point;
            target.parry.text = e.Kind == CombatEventKind.Hit ? "" :
                e.Kind == CombatEventKind.Parried ? "精准格挡" : e.Kind == CombatEventKind.Blocked ? "格挡" : "破防";
            target.count = 0;
            attacker.move.text = e.Move switch
            {
                MoveId.Normal => "刺拳", MoveId.Kick => "正踢", MoveId.Heavy => "升龙",
                MoveId.BodyRush => "冲撞", MoveId.Lunge => "踏步冲拳",
                MoveId.Hammer => "合拳下砸", MoveId.Elbow => "进身肘",
                MoveId.Sweep => "低位扫腿", MoveId.ShinTap => "截腿",
                MoveId.AirPunch => attacker.fish ? "俯冲拳" : "空中压掌",
                MoveId.AirKick => attacker.fish ? "空中双蹬" : "空中侧踹",
                MoveId.Roundhouse => "回旋踢", MoveId.Ultimate => "脉冲",
                MoveId.Finisher => FinisherName(attacker.fish), _ => "交锋"
            };
            attacker.outcome.text = e.Kind == CombatEventKind.Hit ? "命中" :
                e.Kind == CombatEventKind.Parried ? "被弹开" : e.Kind == CombatEventKind.Blocked ? "被格挡" : "破防";
            // The match supplies totals even if a remote render skipped a hit.
            attacker.count = e.ComboHits;
            if (e.ComboHits > 1)
            {
                attacker.hits.text = e.ComboHits + " HITS";
                attacker.hits.color = e.ComboHits == 2 ? Color.white :
                    e.ComboHits == 3 ? new Color32(255,211,80,255) : new Color32(255,94,48,255);
                attacker.damage.text = (e.ComboDamageUnits / 100.0).ToString("0.##") + " DMG";
                attacker.outcome.text = e.ComboHits == 4 ? "连招终结" : "连击";
            }
            attacker.streakTime = 1.1f;
        }

        Vector2 Project(Camera camera, Vector3 point)
        {
            Vector3 p = camera.WorldToViewportPoint(point);
            return Vector2.Scale(new Vector2(p.x-.5f, p.y-.5f), canvasRect.rect.size);
        }

        bool strokes;

        internal void SetStrokes(bool enabled)
        {
            strokes = enabled;
            if (!enabled) return;
            left.pulse.alpha = right.pulse.alpha = 0;
            foreach (var ray in left.sparks) ray.gameObject.SetActive(false);
            foreach (var ray in right.sparks) ray.gameObject.SetActive(false);
        }

        void Effects(Camera camera, Side side, FighterSnapshot f)
        {
            if (side.meter != null)
            {
                var root = new Vector3((float)f.X,(float)f.Y,0);
                var feet = Project(camera, root);
                float height = Project(camera, root + Vector3.up * 1.60f).y - feet.y;
                side.meter.Aura(canvasRect, feet, height, f.BurstTicks);
            }
            bool charging = f.State == FighterStateType.Breakthrough;
            if (side.breakthrough.gameObject.activeSelf != charging) side.breakthrough.gameObject.SetActive(charging);
            if (charging)
            {
                side.breakthrough.anchoredPosition = Project(camera, new Vector3((float)f.X, 1.74f, 0));
                side.charge.Fill((float)f.BreakthroughSeconds / 3);
            }
            bool beam = !strokes && f.Move == MoveId.Ultimate &&
                f.ActionFrame is >= DuelVfxProfile.PulseStart and <= DuelVfxProfile.PulseEnd;
            side.pulse.alpha = beam ? Mathf.InverseLerp(35, 22, f.ActionFrame) : 0;
            if (beam)
            {
                var p = (RectTransform)side.pulse.transform;
                var start = new Vector3((float)f.X + f.Facing*.48f, 1.16f, 0);
                p.anchoredPosition = Project(camera, start);
                float length = side.meter != null
                    ? Mathf.Abs(Project(camera, start + Vector3.right * (1.56f * f.Facing)).x - p.anchoredPosition.x)
                    : 1.56f * canvasRect.rect.height / (2*camera.orthographicSize);
                p.localScale = new Vector3(f.Facing * Mathf.InverseLerp(12,18,f.ActionFrame) * length/500, 1, 1);
            }
            float life = side.meter == null || side.kind != CombatEventKind.Hit ? .34f :
                .21f * side.impactScale;
            float t = Mathf.Clamp01((1.1f - side.contactTime) / life);
            side.burst.alpha = 1 - t;
            if (t >= 1) return;
            ((RectTransform)side.burst.transform).anchoredPosition = Project(camera, side.contact);
            var color = side.kind == CombatEventKind.Parried ? Gold :
                side.kind == CombatEventKind.Blocked ? right.accent : left.accent;
            side.parry.color = color;
            side.parry.rectTransform.anchoredPosition = Vector2.up * (125 + 50*t);
            if (strokes) return;
            for (int i = 0; i < side.sparks.Length; i++)
            {
                var ray = side.sparks[i];
                ray.anchoredPosition = ray.localRotation * Vector3.right * (t * 115 * side.impactScale);
                ray.localScale = new Vector3((1-t)*side.impactScale,side.impactScale,1);
                if (i%3 != 0) ray.GetComponent<Image>().color = color;
            }
        }

        public void Show(Camera camera, MatchSnapshot state, float dt, float finish,
            FighterSnapshot displayedPlayer, FighterSnapshot displayedRival)
        {
            // Fit the lower panels below the foot rings, including on wide screens.
            float floor = camera.WorldToViewportPoint(Vector3.down * .09f).y * canvasRect.rect.height;
            if (!Mathf.Approximately(footerHeight, floor))
            {
                footerHeight = floor;
                foreach (var panel in footer)
                {
                    float scale = Mathf.Clamp01((floor - 4f) / panel.rect.height);
                    panel.localScale = Vector3.one * scale;
                    var position = panel.anchoredPosition;
                    position.y = 2f + panel.rect.height * panel.pivot.y * scale;
                    panel.anchoredPosition = position;
                }
            }
            if (introTime < 1)
            {
                introTime = Mathf.Min(1, introTime + dt);
                if (left.contactTime > 0 || right.contactTime > 0) introTime = 1;
                intro.alpha = Mathf.Clamp01(Mathf.Min(introTime * 9, (1 - introTime) * 4));
                intro.transform.localScale = Vector3.one * (1 + .28f * Mathf.Pow(1 - introTime, 14));
            }
            if (left.meter != null && controlRevision != LocalPads.Revision)
                RefreshLocalLabels(right.tag.text == "CPU");
            left.Show(state.Player, dt);
            right.Show(state.Rival, dt);
            Effects(camera, left, displayedPlayer);
            Effects(camera, right, displayedRival);
            if (guide != null) ShowLesson(state);
            int sec = Mathf.CeilToInt((float)state.RemainingSeconds);
            if (sec != lastSecond)
            {
                timer.text = (lastSecond = sec).ToString("00");
                timer.color = sec <= 5 ? new Color32(255,99,62,255) : Color.white;
            }
            if (guide == null && finish > .5f && !victory.activeSelf)
            {
                result.text = state.RemainingFrames == 0 ? "TIME" : "K.O.";
                bool final = state.Phase == MatchPhase.MatchEnded;
                bool tied = state.RoundWinner == FighterId.None;
                var side = state.RoundWinner == FighterId.Player ? left : right;
                string score = $"{state.PlayerWins} - {state.RivalWins}";
                string title = tied ? "平局" : side.tag.text + (final ? " 整场获胜" : " 本局胜出");
                winner.text = $"{title}   {score}";
                winner.color = tied ? Color.white : side.accent;
                replay.text = final ? "R    再战一场" : DuelMenu.Instance
                    ? "3 秒后继续       N    下一局" : "N    下一局       R    整场重开";
                if (left.meter != null && ActivePad != null)
                    replay.text = PadReplay(final);
                if (onlineSide < 0) mode.text = $"{(right.tag.text == "CPU" ? "电脑陪练" : "本地双人")}   {score}";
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
