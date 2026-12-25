using Cd.Combat;
using ArenaDemo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cd.Duel
{
    [RequireComponent(typeof(Camera))]
    public sealed class CloudeDuel : MonoBehaviour
    {
        [SerializeField] GameObject fighter;
        [SerializeField] GameObject bigFish;
        [SerializeField] InfiniteRice.RiceFinisher riceFinisher;
        RicePlayback rice;
        DuelLessons lessons;
        float lessonDelay;
        [SerializeField] AudioClip battleMusic;
        internal AudioClip BattleMusic => battleMusic;
        DuelMusic standaloneMusic;
        [SerializeField] bool p1BigFish = true;
        [SerializeField] bool p2BigFish;
        [SerializeField] MeshRenderer backdrop;
        [SerializeField] bool cpu;
        [SerializeField] bool networkMovement;
        MatchSnapshot networkState;
        public bool showBoxes;
        readonly MatchController match=new();
        readonly MatchRules rules=MatchRules.LocalDuel;
        [SerializeField] DuelHud hud;
        CloudeView one,two;
        Camera lens;
        float battleHalfHeight, restingCameraY;
        MaterialPropertyBlock stageData;
        [SerializeField] DuelSoundBank sounds;
        DuelEffects effects;
        LocalDuelInput first,second;
        double accumulator;
        const float EdgeMargin = .70f;
        float stop,finish,shake;
        CombatEvent? impactOnOne, impactOnTwo;
        int impactSign;
        float shakeAge;
        bool help;
        internal bool MenuBlocksInput { get; set; }
        internal float Finish => finish;
        internal readonly int[] Hits = new int[2], Damage = new int[2], Best = new int[2];
        internal void PauseLocal(bool value)
        {
            ClearInput();
            if(value) match.Pause(); else match.Resume();
        }

        public MatchSnapshot State => networkMovement ? networkState : match.Snapshot;

        void Awake()
        {
            lens=GetComponent<Camera>();
            battleHalfHeight=lens.orthographicSize;
            restingCameraY=transform.position.y;
            // A straight jumping fighter needs the same headroom in all perspective arenas.
            if (!lens.orthographic && !TryGetComponent<CablewayFraming>(out _))
                gameObject.AddComponent<CablewayFraming>();
            networkMovement |= System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-duelOnline") >= 0;
            var menu = DuelMenu.Instance;
            if(menu)
            {
                // The menu's listener stays live while the battle camera is active.
                if (TryGetComponent<AudioListener>(out var listener)) listener.enabled = false;
                networkMovement = menu.OnlineBattle;
                cpu = menu.Cpu;
                p1BigFish = menu.Picks[0] == 1;
                p2BigFish = menu.Picks[1] == 1;
                menu.ConfigureBattle(this);
            }
            else
            {
                standaloneMusic = gameObject.AddComponent<DuelMusic>();
                standaloneMusic.Play(battleMusic, .64f);
            }
            one = SpawnFighter(true);
            two = SpawnFighter(false);
            stageData=new MaterialPropertyBlock();
            effects = new DuelEffects(gameObject, sounds);
            if (networkMovement)
            {
                match.StartMatch(DuelMovement.Rules);
                networkState = match.Snapshot;
                if (hud) hud.Begin(false, networkState);
                Present(0);
                if(!menu) DuelMovementSession.Connect(this);
                else SetNetworkStatus("等待双方加载");
                return;
            }
            rice = new RicePlayback(lens, hud, riceFinisher);
            if (menu && menu.Tutorial) lessons = new DuelLessons();
            match.EventRaised+=OnCombat;
            Restart();
        }

        CloudeView SpawnFighter(bool isFirst)
        {
            bool fish = (!networkMovement || DuelMenu.Instance) && bigFish && (isFirst ? p1BigFish : p2BigFish);
            if (hud) hud.SetFighter(isFirst, fish);
            string slot = isFirst ? "P1" : "P2";
            return new CloudeView(fish ? bigFish : fighter, slot + (fish ? " · BigFish" : " · Cloude"), gameObject.scene, fish, !networkMovement);
        }

        void OnDestroy()
        {
            match.EventRaised-=OnCombat;
            rice?.Close();
        }

        void ClearInput()
        {
            accumulator=0;
            first=second=default;
            if (!networkMovement) match.ClearBufferedAttacks();
        }

        void OnApplicationFocus(bool focused)
        {
            if(!focused) ClearInput();
        }

        internal void Restart(bool nextRound = false, bool continuePractice = false)
        {
            rice?.Close();
            lessonDelay = 0;
            lessons?.Start(lessons.Step);
            ClearInput();
            stop=finish=shake=shakeAge=0;
            impactOnOne=impactOnTwo=null;
            help=false;
            if (standaloneMusic) standaloneMusic.Play(battleMusic, .64f);
            effects.Reset();
            one.ResetMotion();
            two.ResetMotion();
            if (nextRound) match.StartRound();
            else
            {
                for(int i=0;i<2;i++) Hits[i]=Damage[i]=Best[i]=0;
                match.StartLocalMatch(p1BigFish && bigFish && riceFinisher, p2BigFish && bigFish && riceFinisher,
                    lessons != null && continuePractice);
            }
            if (hud) hud.Begin(cpu,State, true, lessons);
            UpdateArenaBounds();
            Present(0);
        }

        void OnCombat(CombatEvent e)
        {
            if(e.Kind!=CombatEventKind.Hit && e.Kind!=CombatEventKind.Blocked &&
               e.Kind!=CombatEventKind.GuardBroken && e.Kind!=CombatEventKind.Parried) return;
            lessons?.Contact(e,State);
            bool guarded=e.Kind is CombatEventKind.Blocked or CombatEventKind.Parried;
            bool p1=e.Target==FighterId.Player;
            var target=p1?State.Player:State.Rival;
            var source=p1?State.Rival:State.Player;
            float h=(float)Strike.Get(e.Move).Height;
            if (e.Move is MoveId.AirPunch or MoveId.AirKick) h += (float)source.Y;
            if (hud) hud.Impact(new Vector3((float)target.X-.16f*source.Facing,h,0),e);
            if (!networkMovement)
            {
                var index=e.Source==FighterId.Player?0:1;
                Damage[index]+=(int)System.Math.Round(e.Amount*100);
                if(e.Kind==CombatEventKind.Hit) { Hits[index]++; Best[index]=Mathf.Max(Best[index],e.ComboHits); }
                if (e.Move != MoveId.Finisher)
                {
                    int ticks = Strike.Get(e.Move).LocalHitStop(e.Kind, e.ComboHits);
                    stop = Mathf.Max(stop, ticks / (float)MatchRules.FramesPerSecond);
                    if (p1) impactOnOne = e; else impactOnTwo = e;
                    impactSign = source.Facing;
                    shakeAge = 0;
                    shake = guarded ? .012f : .011f * ticks;
                }
            }
            else shake=Mathf.Max(shake,guarded?.013f:e.ComboHits>=4?.072f:e.ComboHits==3?.055f:.043f);
            effects.Contact(e);
        }

        bool LessonInput(Keyboard k, float dt)
        {
            if (lessons == null || match.FinisherTick > 0) return false;
            if (lessons.Complete && k != null && k.enterKey.wasPressedThisFrame)
            {
                DuelMenu.Instance.FinishTutorial();
                return true;
            }
            bool back = k != null && k.backspaceKey.wasPressedThisFrame;
            bool skip = k != null && k.tabKey.wasPressedThisFrame && lessons.Step < DuelLessons.Last;
            bool next = lessons.Passed && !lessons.Complete && (lessonDelay += dt) >= 1.15f;
            if (back || skip || next)
            {
                bool keep = !back && lessons.Step is 7 or 8;
                bool continueBurst = next && lessons.Step == 8 && !State.IsRoundOver;
                lessons.Start(lessons.Step + (back ? -1 : 1));
                if (continueBurst)
                {
                    // Let the player earn the rest of the meter with their active buff.
                    ClearInput();
                    lessonDelay = 0;
                }
                else Restart(continuePractice:keep);
                return true;
            }
            if (State.IsRoundOver && !lessons.Passed && finish >= 2f)
            {
                Restart(continuePractice:lessons.Step is 7 or 8 or 9);
                return true;
            }
            return false;
        }

        void Update()
        {
            if (networkMovement || MenuBlocksInput) return;
            var k=Keyboard.current;
            float dt=Mathf.Min(.1f,Time.deltaTime);
            if (LessonInput(k,dt)) return;
            if(k!=null)
            {
                if (!DuelMenu.Instance && bigFish && (k.f2Key.wasPressedThisFrame || k.f3Key.wasPressedThisFrame))
                {
                    if (k.f2Key.wasPressedThisFrame)
                    {
                        p1BigFish = !p1BigFish;
                        one.Dispose();
                        one = SpawnFighter(true);
                    }
                    if (k.f3Key.wasPressedThisFrame)
                    {
                        p2BigFish = !p2BigFish;
                        two.Dispose();
                        two = SpawnFighter(false);
                    }
                    Restart();
                    return;
                }
                if(k.rKey.wasPressedThisFrame || (!DuelMenu.Instance && k.tabKey.wasPressedThisFrame))
                {
                    if(k.tabKey.wasPressedThisFrame) cpu=!cpu;
                    Restart();
                    return;
                }
                if(lessons == null && !help && State.Phase==MatchPhase.RoundEnded && finish>.5f && k.nKey.wasPressedThisFrame)
                {
                    Restart(nextRound:true);
                    return;
                }
                if(!DuelMenu.Instance && (k.f1Key.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame))
                {
                    help=!help;
                    if (standaloneMusic) standaloneMusic.Play(battleMusic, help ? .25f : .64f);
                    if (hud) hud.instructions.SetActive(help);
                    if(help) match.Pause(); else match.Resume();
                    ClearInput();
                }
                if(!help && State.Phase==MatchPhase.Playing && match.FinisherTick == 0 && lessons?.Passed != true)
                {
                    InputFrame a=default,b=default;
                    DuelControls.Sample(k,ref a,ref b);
                    first.SampleOffline(a, State.Player.State == FighterStateType.Parry);
                    if (!cpu) second.SampleOffline(b, State.Rival.State == FighterStateType.Parry);
                }
            }
            if(help) return;
            if (hud && match.FinisherTick == 0) hud.Advance(dt);
            UpdateArenaBounds();
            if(State.IsRoundOver) finish+=dt;
            if(lessons == null && DuelMenu.Instance && State.Phase==MatchPhase.RoundEnded && finish>=3f)
            {
                Restart(nextRound:true);
                return;
            }
            float freeze=Mathf.Min(dt,stop);
            stop-=freeze;
            if(State.Phase==MatchPhase.Playing) accumulator+=dt-freeze;
            while(accumulator>=MatchRules.StepSeconds && stop<=0 && State.Phase==MatchPhase.Playing)
            {
                var opponent = lessons != null ? lessons.Opponent(State) :
                    cpu ? DuelControls.Spar(State,p2BigFish) : second.TakeOffline();
                match.Tick(first.TakeOffline(),opponent);
                if (match.FinisherTick != 0) first=second=default;
                else lessons?.Observe(State);
                accumulator-=MatchRules.StepSeconds;
            }
            bool otherFish = match.PlayerCasting ? p2BigFish : p1BigFish;
            rice.Sample(match.FinisherTick, otherFish ? bigFish : fighter, otherFish);
            if (match.FinisherTick > 0) return;
            Present(dt);
        }

        internal void SetNetworkStatus(string status)
        {
            if (!hud) return;
            hud.mode.text = status;
            hud.intro.alpha = 0;
            hud.victory.SetActive(false);
            foreach (var label in hud.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                if (label.name == "Shortcuts")
                    label.text = DuelMenu.Instance ? "Esc  菜单      /      F1  招式"
                        : "WASD  移动    J K U I  攻击    H  格挡    空格  脉冲    E  突破";
        }

        int lastRoundKey, lastFirstHit, lastSecondHit;

        int lastPing = -1;
        internal void ShowNetworkFrame(DuelMovement.CombatFrame state, bool host, bool joined,
            MatchSnapshot? predicted, int ping, float? hostTick, float? hostActionFrame)
        {
            networkState = state.View();
            Hits[0]=state.Hits1; Hits[1]=state.Hits2;
            Damage[0]=state.Damage1; Damage[1]=state.Damage2;
            Best[0]=state.Best1; Best[1]=state.Best2;
            if (lastRoundKey != state.RoundKey)
            {
                lastRoundKey = state.RoundKey;
                one.ResetMotion();
                two.ResetMotion();
                effects.Reset();
                lastFirstHit = lastSecondHit = 0;
                shake = finish = 0;
                if (hud)
                {
                    hud.Begin(false, networkState);
                    lastPing = -1;
                    if (!joined) hud.mode.text = "P1 等待对手";
                }
            }
            if (hud && joined && ping != lastPing)
            {
                lastPing = ping;
                string delay = ping > 0 ? $"   {ping} ms" : "";
                hud.mode.text = $"联机 {(host ? "P1" : "P2")}   {state.Wins1} - {state.Wins2}{delay}";
            }
            if (state.FirstHit.Frame > lastFirstHit)
            {
                lastFirstHit = state.FirstHit.Frame;
                OnCombat(state.FirstHit.ToEvent(state.Round, FighterId.Player));
            }
            if (state.SecondHit.Frame > lastSecondHit)
            {
                lastSecondHit = state.SecondHit.Frame;
                OnCombat(state.SecondHit.ToEvent(state.Round, FighterId.Rival));
            }
            finish = state.EndTicks / (float)MatchRules.FramesPerSecond;
            battleHalfHeight = Mathf.Max(1.81f, ((float)DuelMovement.Rules.ArenaHalfWidth + EdgeMargin) /
                Mathf.Max(.1f, lens.aspect));
            float dt = Mathf.Min(.1f, Time.deltaTime);
            if (hud) hud.Advance(dt);
            Present(dt, predicted, hostTick, hostActionFrame);
            if (!hud) return;
            if (!joined) hud.intro.alpha = 0;
            if (networkState.IsRoundOver && hud.victory.activeSelf)
            {
                hud.mode.text = $"联机 {(host ? "P1" : "P2")}   {state.Wins1} - {state.Wins2}";
                int seconds = Mathf.CeilToInt((DuelMovement.Intermission - state.EndTicks) / 60f);
                hud.replay.text = state.Phase == MatchPhase.MatchEnded
                    ? (host ? "房主按 R 再战一场" : "等待房主按 R 再战")
                    : $"下一局将在 {seconds} 秒后开始";
            }
        }

        void UpdateArenaBounds()
        {
            float halfWidth = battleHalfHeight * lens.aspect - EdgeMargin;
            match.SetVisibleHalfWidth(System.Math.Max(rules.MinSeparation / 2, halfWidth));
        }

        void ApplyCameraShake(float dt)
        {
            // The street is attached to the camera. Panning would make an idle fighter slide.
            shake = Mathf.MoveTowards(shake, 0f, dt * .4f);
            var position = transform.position;
            position.x = networkMovement ? shake * Mathf.Sin(Time.time * 140f) :
                -impactSign * shake * Mathf.Cos(shakeAge * 87f);
            shakeAge += dt;
            transform.position = position;
        }

        void Present(float dt, MatchSnapshot? predicted = null, float? hostTick = null, float? hostActionFrame = null)
        {
            // Position, facing and swing cues follow prediction. HUD, score and contact effects
            // are driven exclusively by the confirmed frame in ShowNetworkFrame.
            var visual = predicted ?? State;
            effects.Observe(visual);
            var a=visual.Player; var b=visual.Rival;
            one.Apply(a, hostTick ?? visual.Frame, visual.IsRoundOver, finish,
                visual.RoundWinner == FighterId.Player, hostActionFrame);
            two.Apply(b, visual.Frame, visual.IsRoundOver, finish, visual.RoundWinner == FighterId.Rival);
            if (hud && impactOnOne is CombatEvent hit1)
                hud.AlignImpact(true, two.ContactPoint(hit1.Move, b, a),
                    Strike.Get(hit1.Move).LocalHitStop(hit1.Kind, hit1.ComboHits));
            if (hud && impactOnTwo is CombatEvent hit2)
                hud.AlignImpact(false, one.ContactPoint(hit2.Move, a, b),
                    Strike.Get(hit2.Move).LocalHitStop(hit2.Kind, hit2.ComboHits));
            impactOnOne = impactOnTwo = null;
            ApplyCameraShake(dt);
            if (lens.orthographic)
            {
                // The street quad follows the camera. Anchor the floor in the viewport
                // while zooming, keeping the simulation's arena width independent.
                float height = Mathf.Max((float)a.Y, (float)b.Y);
                float zoom = 1f + Mathf.SmoothStep(0, .30f, Mathf.InverseLerp(.06f, 1.57f, height));
                lens.orthographicSize = battleHalfHeight * zoom;
                var eye = transform.position;
                eye.y = restingCameraY * zoom;
                transform.position = eye;
            }
            else
            {
                lens.orthographicSize = battleHalfHeight;
                // Match the duel width at the fighters' plane, including narrow online windows.
                float depth = Vector3.Dot(new Vector3(0, 1.4f, 0) - transform.position, transform.forward);
                lens.fieldOfView = 2f * Mathf.Atan2(lens.orthographicSize, depth) * Mathf.Rad2Deg;
            }
            stageData.SetVector("_Feet",new Vector4((float)a.X,(float)a.Y,(float)b.X,(float)b.Y));
            stageData.SetVector("_RingStrength",new Vector4(a.BurstTicks>0?3:1+a.Level,b.BurstTicks>0?3:1+b.Level,0,0));
            backdrop.SetPropertyBlock(stageData);
            if (hud) hud.Show(lens,State,dt,finish,a);
        }

        void OnDrawGizmos()
        {
            if(!Application.isPlaying || !showBoxes) return;
            DrawBox(State.Player);
            DrawBox(State.Rival);
        }

        static void DrawBox(FighterSnapshot f)
        {
            var p=new Vector3((float)f.X,(float)f.Y,0);
            Gizmos.color=Color.green;
            float h=f.State==FighterStateType.Crouch?1.13f:1.57f;
            Gizmos.DrawWireCube(p+Vector3.up*h/2,new Vector3(.42f,h,.1f));
            if(f.State!=FighterStateType.Attack) return;
            var m=Strike.Get(f.Move);
            if(f.ActionFrame<m.First || f.ActionFrame>m.Last) return;
            Gizmos.color=Color.red;
            Gizmos.DrawWireCube(p+new Vector3(f.Facing*(float)m.Reach/2,(float)m.Height,0),
                new Vector3((float)m.Reach,.2f,.1f));
        }
    }
}
