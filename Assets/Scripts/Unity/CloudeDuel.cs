using Cd.Combat;
using ArenaDemo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cd.Duel
{
    [RequireComponent(typeof(Camera))]
    public sealed partial class CloudeDuel : MonoBehaviour
    {
        [SerializeField] GameObject fighter;
        [SerializeField] GameObject bigFish;
        [SerializeField] InfiniteRice.RiceFinisher riceFinisher;
        RicePlayback rice;
        BookPlayback book;
        bool showingFinisher, resampleArena;
        DuelLessons lessons;
        float lessonDelay;
        [SerializeField] AudioClip battleMusic;
        internal AudioClip BattleMusic => battleMusic;
        DuelMusic standaloneMusic;
        [SerializeField] bool p1BigFish = true;
        [SerializeField] bool p2BigFish;
        [SerializeField] MeshRenderer backdrop;
        [Tooltip("透视地图对战可走区域的半宽（米）。0 表示使用固定画面。")]
        [SerializeField, Min(0)] float localStageHalfWidth;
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
        LocalFraming localFraming;
        float stageHalfWidth;
        bool Scrolls => stageHalfWidth > 0;
        DuelCheckpoint confirmed;
        int networkSeat = -1, clashDisplayTick;
        bool movieFailed;
        MaterialPropertyBlock stageData;
        [SerializeField] DuelSoundBank sounds;
        DuelEffects effects;
        [SerializeField, Tooltip("关闭新接触笔触，沿用 HUD 火花、光束与落地效果。进入场景时读取。")]
        bool useLegacyHitEffects;
        DuelVfx vfx;
        [SerializeField, Tooltip("关闭终结技暗角、金墨或水浪遮罩与折射。进入场景时读取。")]
        bool skipFinisherTransition;
        FinisherTransition transition;
        LocalDuelInput first,second;
        double accumulator;
        const float EdgeMargin = .70f;
        float stop,finish,shake;
        CombatEvent? impactOnOne, impactOnTwo;
        float shakeAge, shakeY;
        FighterSnapshot previousOne, previousTwo;
        bool wasClashing;
        bool help;
        internal bool MenuBlocksInput { get; set; }
        internal float Finish => finish;
        internal readonly int[] Hits = new int[2], Damage = new int[2], Best = new int[2];
        internal void PauseLocal(bool value)
        {
            ClearInput();
            rice?.SetPaused(value);
            book?.SetPaused(value);
            effects?.PauseCast(value);
            if(value) match.Pause(); else match.Resume();
        }

        public MatchSnapshot State => networkMovement ? networkState : match.Snapshot;
        internal bool FreezeScenery => networkMovement
            ? confirmed.FinisherTick != 0 || confirmed.ClashTick != 0
            : MenuBlocksInput || match.FinisherTick != 0 || match.ClashTick != 0 || State.Phase == MatchPhase.Paused;

        internal void ConfigureNetworkArena(MatchController simulation)
        {
            if (networkMovement && Scrolls)
                simulation.SetOnlineArena(stageHalfWidth, 2 * (ReferenceHalfWidth - EdgeMargin));
        }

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
            effects = new DuelEffects(gameObject, sounds, true);
            vfx = new DuelVfx(lens, hud, !useLegacyHitEffects);
            if (!skipFinisherTransition) transition = new FinisherTransition(lens);
            if (!menu) LocalPads.Standalone(networkMovement || cpu);
            padFeedback = new DuelPadFeedback();
            if (!lens.orthographic && localStageHalfWidth >= rules.RivalStartX)
            {
                stageHalfWidth = localStageHalfWidth;
                // The 3D stages use a world-space quad for both fighter rings.
                var scale = backdrop.transform.localScale;
                scale.x = Mathf.Max(scale.x, 2 * (stageHalfWidth + EdgeMargin));
                backdrop.transform.localScale = scale;
            }
            rice = new RicePlayback(lens, hud, riceFinisher);
            ArenaAnimationPlayer scenery = null;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                scenery = root.GetComponentInChildren<ArenaAnimationPlayer>();
                if (!scenery) continue;
                scenery.Duel = this;
                break;
            }
            var environment = scenery ? scenery.transform : lens.orthographic && backdrop ? backdrop.transform : null;
            book = new BookPlayback(lens, hud, environment);
            if (networkMovement)
            {
                match.StartOnlineMatch(menu && p1BigFish, menu && p2BigFish);
                ConfigureNetworkArena(match);
                confirmed = match.CaptureOnline();
                networkState = match.Snapshot;
                networkSeat = 0;
                if (hud) hud.Begin(false, networkState, true, onlineSeat: networkSeat);
                Present(0);
                if(!menu) DuelMovementSession.Connect(this);
                else SetNetworkStatus("等待双方加载");
                return;
            }
            if (menu && menu.Tutorial) lessons = new DuelLessons();
            match.EventRaised+=OnCombat;
            Restart(demonstrate: lessons != null);
        }

        CloudeView SpawnFighter(bool isFirst)
        {
            bool fish = (!networkMovement || DuelMenu.Instance) && bigFish && (isFirst ? p1BigFish : p2BigFish);
            if (hud) hud.SetFighter(isFirst, fish);
            string slot = isFirst ? "P1" : "P2";
            return new CloudeView(fish ? bigFish : fighter, slot + (fish ? " · BigFish" : " · Cloude"), gameObject.scene, fish, true);
        }

        void OnDestroy()
        {
            padFeedback?.Stop();
            match.EventRaised-=OnCombat;
            CloseFinishers();
            transition?.Dispose();
            vfx?.Dispose();
        }

        internal void ReduceVisuals()
        {
            transition?.Clear();
            vfx?.Reduce();
        }

        void CloseFinishers(bool natural = false)
        {
            if (!natural || showingFinisher)
            {
                transition?.Clear(natural);
                effects?.EndCast();
            }
            if (!showingFinisher) return;
            showingFinisher = false;
            resampleArena = true;
            book?.Close();
            rice?.Close();
        }

        void SettleFinisher()
        {
            match.CompleteFinisher();
            lessons?.Observe(State);
            CloseFinishers();
        }

        void ClearInput()
        {
            accumulator=0;
            first=second=default;
            if (networkMovement) padFeedback?.Stop();
            if (!networkMovement)
            {
                match.ClearBufferedAttacks();
                ResetPads();
            }
        }

        void OnApplicationFocus(bool focused)
        {
            focusLost = !focused;
            if(!focused) ClearInput();
        }

        internal void Restart(bool nextRound = false, bool demonstrate = false, int lessonStep = 0)
        {
            CloseReconnect();
            CloseFinishers();
            rice?.SetPaused(false);
            lessonDelay = 0;
            if (lessons != null)
            {
                lessons.Start(lessonStep == 0 ? lessons.Step : lessonStep, demonstrate);
                if (p1BigFish != lessons.PlayerFish || p2BigFish == lessons.PlayerFish)
                {
                    p1BigFish = lessons.PlayerFish;
                    p2BigFish = !p1BigFish;
                    one.Dispose();
                    two.Dispose();
                    one = SpawnFighter(true);
                    two = SpawnFighter(false);
                }
            }
            ClearInput();
            stop=finish=shake=shakeAge=shakeY=0;
            localFraming = default;
            previousOne=previousTwo=default;
            wasClashing=false;
            impactOnOne=impactOnTwo=null;
            help=false;
            if (standaloneMusic) standaloneMusic.Play(battleMusic, .64f);
            effects.Reset();
            vfx.Reset();
            ResetArenaPoses();
            if (nextRound) match.StartRound();
            else
            {
                for(int i=0;i<2;i++) Hits[i]=Damage[i]=Best[i]=0;
                double? width = Scrolls ? (double?)stageHalfWidth : null;
                if (lessons != null) match.StartLesson(lessons, width);
                else match.StartLocalMatch(p1BigFish && bigFish, p2BigFish && bigFish, stageHalfWidth:width);
            }
            if (hud) hud.Begin(cpu,State, true, lessons);
            UpdateArenaBounds();
            Present(0);
        }

        void OnCombat(CombatEvent e)
        {
            if (e.Kind is CombatEventKind.BreakthroughCompleted or CombatEventKind.BreakthroughInterrupted)
            {
                vfx.Progress(e.Source, e.Kind == CombatEventKind.BreakthroughCompleted, State);
                return;
            }
            if (e.Kind is not (CombatEventKind.Hit or CombatEventKind.Blocked or
                CombatEventKind.GuardBroken or CombatEventKind.Parried)) return;
            lessons?.Contact(e, State);
            if (!networkMovement)
            {
                var index=e.Source==FighterId.Player?0:1;
                Damage[index]+=(int)System.Math.Round(e.Amount*100);
                if(e.Kind==CombatEventKind.Hit) { Hits[index]++; Best[index]=Mathf.Max(Best[index],e.ComboHits); }
            }
            // The film owns its sound and picture. Its real damage tick still
            // drives the original controller impulse and authoritative totals.
            if (e.Move == MoveId.Finisher && (networkMovement ? confirmed.FinisherTick : match.FinisherTick) != 0)
            {
                if (hud) hud.Impact(default, e, showContact: false);
                padFeedback?.Contact(e);
                return;
            }
            // Presentation expiry must never shorten the simulation's hit stop.
            if (!networkMovement)
                stop = Mathf.Max(stop, Strike.Get(e.Move).LocalHitStop(e.Kind, e.ComboHits) / (float)MatchRules.FramesPerSecond);
            if (!vfx.Confirm(e, State, out var point)) return;
            if (hud) hud.Impact(point, e);
            padFeedback?.Contact(e);
            if (e.Target == FighterId.Player) impactOnOne = e; else impactOnTwo = e;
        }

        bool LessonInput(Keyboard k, float dt)
        {
            if (lessons == null) return false;
            var pad = LocalPads.Pad(0);
            bool enter = k != null && k.enterKey.wasPressedThisFrame || pad?.buttonSouth.wasPressedThisFrame == true;
            if (lessons.Complete && enter)
            {
                DuelMenu.Instance.FinishTutorial();
                return true;
            }
            if (k != null && k.f4Key.wasPressedThisFrame || pad?.rightStickButton.wasPressedThisFrame == true)
            {
                Restart(demonstrate:true, lessonStep:9);
                return true;
            }
            if (k != null && k.vKey.wasPressedThisFrame || pad?.leftStickButton.wasPressedThisFrame == true)
            {
                Restart(demonstrate:true);
                return true;
            }
            if (lessons.Demonstrating && (enter || lessons.DemoFinished))
            {
                Restart();
                return true;
            }
            if (enter && match.FinisherTick > 0)
            {
                SettleFinisher();
                ClearInput();
                Present(0);
                return true;
            }
            bool back = lessons.Step > 1 && (k != null && k.backspaceKey.wasPressedThisFrame ||
                pad?.rightStick.left.wasPressedThisFrame == true);
            bool skip = lessons.Step < DuelLessons.Last && (k != null && k.tabKey.wasPressedThisFrame ||
                pad?.rightStick.right.wasPressedThisFrame == true);
            bool next = match.FinisherTick == 0 && lessons.Passed && !lessons.Complete && (lessonDelay += dt) >= 1.15f;
            if (back || skip || next)
            {
                Restart(demonstrate:true, lessonStep:lessons.Step + (back ? -1 : 1));
                return true;
            }
            if (lessons.Retry && (lessonDelay += dt) >= 1.1f ||
                State.IsRoundOver && !lessons.Passed && finish >= 2f)
            {
                Restart();
                return true;
            }
            return false;
        }

        void Update()
        {
            if (networkMovement) return;
            if (MenuBlocksInput || focusLost)
            {
                padFeedback.Stop();
                return;
            }
            var k=Keyboard.current;
            if (HandleLocalDevices(k)) return;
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
                    if(k.tabKey.wasPressedThisFrame)
                    {
                        cpu=!cpu;
                        LocalPads.Standalone(cpu);
                    }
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
                    PauseLocal(help);
                }
            }
            if(help) return;
            if(State.Phase == MatchPhase.Playing && match.FinisherTick == 0 &&
                lessons?.Passed != true && lessons?.Demonstrating != true && lessons?.Retry != true)
                SampleLocalControls(k);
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
            // Slow the demonstrated hand motions only. The timing game and
            // cinematic always run at their actual speeds.
            bool slow = lessons?.Demonstrating == true && lessons.MotionLesson &&
                match.ChargeTick == 0 && match.ClashTick == 0 && match.FinisherTick == 0 && State.Frame >= 48;
            if(State.Phase==MatchPhase.Playing) accumulator+=(dt-freeze)*(slow ? .4f : 1f);
            while(accumulator>=MatchRules.StepSeconds && stop<=0 && State.Phase==MatchPhase.Playing)
            {
                int clash = match.ClashTick;
                var input = first.TakeOffline();
                if (lessons != null)
                {
                    lessons.Tick(match, input);
                    LocalPads.ShowInput(0, lessons.ShownInput);
                }
                else
                {
                    var other = cpu ? DuelControls.Spar(State, p2BigFish, clash, match.RivalCommand) : second.TakeOffline();
                    match.Tick(input, other);
                    LocalPads.ShowInput(0, input);
                    LocalPads.ShowInput(1, other);
                }
                if (match.FinisherTick != 0 || (clash == 0) != (match.ClashTick == 0))
                    first=second=default;
                if (clash == 0 && match.ClashTick > 0 || clash == MatchController.ClashInputEnd)
                    effects.Clash();
                accumulator-=MatchRules.StepSeconds;
                if (lessons?.DemoFinished == true) break;
            }
            if (!PresentMovie(match)) Present(dt);
        }

        // Only sample the confirmed film tick. A prediction correction must never
        // start a film or advance its damage event on the viewing client.
        bool PresentMovie<T>(in T action) where T : IFinisherView
        {
            if (action.FinisherTick == 0)
            {
                movieFailed = false;
                CloseFinishers(natural: true);
                return false;
            }
            if (movieFailed) return false;
            showingFinisher = true;
            effects.CutSound(action.FinisherTick, action.BookCasting);
            if (!book.Picture && !rice.Lens)
            {
                // Preserve the actual fighters and hand trails as the screen
                // closes. Both playback paths hide this camera on first sample.
                try
                {
                    if (transition != null && transition.CoverArena(action)) return true;
                }
                catch (System.Exception error) { DisableTransition(error); }
                vfx.ClearScene();
                impactOnOne = impactOnTwo = null;
            }
            bool otherFish = bigFish && (!networkMovement || DuelMenu.Instance) &&
                (action.PlayerCasting ? p2BigFish : p1BigFish);
            var target = otherFish ? bigFish : fighter;
            try
            {
                if (action.BookCasting) book.Sample(action.FinisherTick, target);
                else rice.Sample(action.FinisherTick, target, otherFish);
            }
            catch (System.Exception error)
            {
                Debug.LogException(error, this);
                if (!networkMovement) SettleFinisher();
                else
                {
                    movieFailed = true;
                    CloseFinishers();
                }
                return false;
            }
            // An optional transition must never settle or skip the movie.
            try
            {
                transition?.Movie(action, book, rice);
            }
            catch (System.Exception error) { DisableTransition(error); }
            return true;
        }

        void DisableTransition(System.Exception error)
        {
            transition?.Dispose();
            transition = null;
            Debug.LogWarning($"关闭附加转场，继续播放终结技。{error.Message}", this);
        }

        internal void SetNetworkStatus(string status)
        {
            CloseFinishers();
            vfx?.ClearScene();
            impactOnOne = impactOnTwo = null;
            padFeedback?.Stop();
            clashDisplayTick = 0;
            lastPing = -1;
            if (!hud) return;
            hud.mode.text = status;
            hud.intro.alpha = 0;
            hud.victory.SetActive(false);
        }

        int lastRoundKey, lastFirstHit, lastSecondHit;

        int lastPing = -1;
        internal void ShowNetworkFrame(DuelMovement.CombatFrame state, bool host, bool joined,
            MatchSnapshot? predicted, int ping, float? hostTick, float? hostActionFrame, int leadTicks)
        {
            int previousClash = confirmed.ClashTick;
            confirmed = state.Simulation.Match;
            networkState = confirmed.View();
            networkSeat = host ? 0 : 1;
            Hits[0]=state.Hits1; Hits[1]=state.Hits2;
            Damage[0]=state.Damage1; Damage[1]=state.Damage2;
            Best[0]=state.Best1; Best[1]=state.Best2;
            if (lastRoundKey != state.RoundKey)
            {
                lastRoundKey = state.RoundKey;
                CloseFinishers();
                movieFailed = wasClashing = false;
                previousClash = clashDisplayTick = 0;
                previousOne = previousTwo = default;
                impactOnOne = impactOnTwo = null;
                localFraming = default;
                padFeedback.Stop();
                ResetArenaPoses();
                effects.Reset();
                vfx.Reset();
                lastFirstHit = lastSecondHit = 0;
                shake = shakeY = shakeAge = finish = 0;
                if (hud)
                {
                    hud.Begin(false, networkState, true, onlineSeat: networkSeat);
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
            int clash = confirmed.ClashTick;
            // Show the guest's timing ring at the tick where their input will be
            // judged. Scores and results still come exclusively from the host.
            clashDisplayTick = clash > 0 && clash <= MatchController.ClashInputEnd
                ? Mathf.Min(MatchController.ClashInputEnd, Mathf.Max(clashDisplayTick, clash + leadTicks))
                : clash;
            if (previousClash == 0 && clash > 0 ||
                previousClash <= MatchController.ClashInputEnd && clash > MatchController.ClashInputEnd)
                effects.Clash();
            float dt = Mathf.Min(.1f, Time.deltaTime);
            if (hud) hud.Advance(dt);
            if (PresentMovie(confirmed)) return;
            if (clash > 0 || state.HitStop > 0) Present(dt);
            else Present(dt, predicted, hostTick, hostActionFrame);
            if (!hud) return;
            if (!joined) hud.intro.alpha = 0;
            if (networkState.IsRoundOver && hud.victory.activeSelf)
            {
                hud.mode.text = $"联机 {(host ? "P1" : "P2")}   {state.Wins1} - {state.Wins2}";
                int seconds = Mathf.CeilToInt((DuelMovement.Intermission - state.EndTicks) / 60f);
                if (state.Phase != MatchPhase.MatchEnded) hud.replay.text = $"下一局将在 {seconds} 秒后开始";
                else if (DuelMenu.Instance) hud.replay.text = "对局结束";
                else if (!host) hud.replay.text = "等待房主再战";
                else hud.replay.text = "再战一场    " + (LocalPads.Pad(0) is Gamepad pad ? LocalPads.Label(pad, "A") : "R");
            }
        }

        // A scrolling stage keeps its physical walls and maximum fighter spacing
        // through jumps and window resizes. Narrow windows widen the lens instead.
        float ReferenceHalfWidth => battleHalfHeight * (16f / 9f);

        void UpdateArenaBounds()
        {
            if (Scrolls)
            {
                match.SetMaxSeparation(2 * (ReferenceHalfWidth - EdgeMargin));
                return;
            }
            float halfWidth = battleHalfHeight * lens.aspect - EdgeMargin;
            match.SetVisibleHalfWidth(System.Math.Max(rules.MinSeparation / 2, halfWidth));
        }

        static int ImpactWeight(CombatEvent hit) => hit.Kind switch
        {
            CombatEventKind.GuardBroken => 6,
            CombatEventKind.Parried => 4,
            CombatEventKind.Blocked => 1,
            _ => Strike.Get(hit.Move).LocalHitStop(hit.Kind, hit.ComboHits)
        };

        void LocalFeedback(in MatchSnapshot state)
        {
            var a = state.Player;
            var b = state.Rival;
            bool clash = DuelClash.IsActive(state);
            bool landA = a.State == FighterStateType.KnockedDown && previousOne.State != a.State;
            bool landB = b.State == FighterStateType.KnockedDown && previousTwo.State != b.State;
            padFeedback.Motion(0, previousOne, a);
            padFeedback.Motion(1, previousTwo, b);
            if (impactOnOne.HasValue || impactOnTwo.HasValue)
            {
                // Preserve both sparks and damage totals. Sound and camera use one
                // impulse per trade, with the harder contact taking precedence.
                bool hitOne = impactOnOne.HasValue && (!impactOnTwo.HasValue ||
                    ImpactWeight(impactOnOne.Value) >= ImpactWeight(impactOnTwo.Value));
                var hit = hitOne ? impactOnOne.Value : impactOnTwo.Value;
                int sign = hitOne ? b.Facing : a.Facing;
                int weight = ImpactWeight(hit);
                effects.Contact(hit);
                shakeAge = 0;
                shake = (hit.Kind == CombatEventKind.Parried ? sign : -sign) * .009f * weight;
                shakeY = hit.Kind switch
                {
                    CombatEventKind.Blocked => 0,
                    CombatEventKind.Parried => .009f,
                    CombatEventKind.GuardBroken => -.025f,
                    _ => hit.Move == MoveId.Heavy ? -.036f : .003f * weight
                };
            }
            else if (clash && !wasClashing)
            {
                effects.Clash();
                shakeAge = 0;
                shake = -.022f * a.Facing;
                shakeY = .028f;
            }
            else if (landA || landB)
            {
                bool air = (landA && FromAir(previousOne)) || (landB && FromAir(previousTwo));
                effects.Land(air);
                shakeAge = shake = 0;
                shakeY = air ? .038f : .021f;
            }
            previousOne = a;
            previousTwo = b;
            wasClashing = clash;
        }

        static bool FromAir(in FighterSnapshot f) =>
            f.Reaction is HitReaction.Slam or HitReaction.Launch or HitReaction.Air;

        float ApplyCameraShake(float dt, float centerX)
        {
            var position = transform.position;
            position.x = centerX + shake * Mathf.Cos(shakeAge * 81f);
            float offsetY = shakeY * Mathf.Cos(shakeAge * 64f);
            position.y = restingCameraY + offsetY;
            shake = Mathf.MoveTowards(shake, 0f, dt * .38f);
            shakeY = Mathf.MoveTowards(shakeY, 0f, dt * .30f);
            shakeAge += dt;
            transform.position = position;
            return offsetY;
        }

        // Local presentation only. The lens never feeds back into arena bounds.
        struct LocalFraming
        {
            const float AirThreshold = .30f;
            const float LandingHold = .10f;
            float airPeak, hold, extra, velocity;
            float center, panVelocity;

            internal float Follow(float a, float b, float stageHalfWidth, float safeHalfWidth, float dt)
            {
                // Leave the set in world space. Stop panning before the fighters
                // hit a real wall, and never let camera lag crop either fighter.
                float travel = Mathf.Max(0, stageHalfWidth - safeHalfWidth);
                float midpoint = (a + b) * .5f;
                float target = Mathf.Clamp(midpoint, -travel, travel);
                if (dt > 0)
                    center = Mathf.SmoothDamp(center, target, ref panVelocity, .16f, Mathf.Infinity, dt);
                else center = target;
                float room = Mathf.Max(0, safeHalfWidth - Mathf.Abs(a - b) * .5f);
                float visible = Mathf.Clamp(center, midpoint - room, midpoint + room);
                float clamped = Mathf.Clamp(visible, -travel, travel);
                if (clamped != center) panVelocity = 0;
                center = clamped;
                return center;
            }

            internal float Advance(float height, float wall, float dt)
            {
                if (dt <= 0) return extra;
                // Keep the highest framing requested by either fighter through
                // descent, a short landing bounce, or an immediate second jump.
                if (height > AirThreshold)
                {
                    float air = Mathf.InverseLerp(AirThreshold, 1.20f, height);
                    airPeak = Mathf.Max(airPeak, Mathf.SmoothStep(0, .25f, air));
                    hold = LandingHold;
                }
                else
                {
                    hold = Mathf.Max(0, hold - dt);
                    if (hold == 0) airPeak = 0;
                }

                float target = Mathf.Max(wall, airPeak);
                float smoothTime = target > extra ? .16f : .34f;
                extra = Mathf.SmoothDamp(extra, target, ref velocity, smoothTime, 1.15f, dt);
                if (target == 0 && extra < .0001f) extra = velocity = 0;
                return extra;
            }
        }

        void ResetArenaPoses()
        {
            one.ResetMotion();
            two.ResetMotion();
            resampleArena = false;
        }

        void Present(float dt, MatchSnapshot? predicted = null, float? hostTick = null, float? hostActionFrame = null)
        {
            // The stage skipped hundreds of film ticks. Re-enter on the real
            // post-film pose, without interpolating from an old casting hand.
            if (resampleArena) ResetArenaPoses();
            // Position, facing and swing cues follow prediction. HUD, score and contact effects
            // are driven exclusively by the confirmed frame in ShowNetworkFrame.
            var visual = predicted ?? State;
            LocalFeedback(State);
            effects.Observe(visual);
            var a=visual.Player; var b=visual.Rival;
            int charge = networkMovement ? confirmed.ChargeTick : match.ChargeTick;
            int clash = networkMovement ? confirmed.ClashTick : match.ClashTick;
            bool firstCasting = networkMovement ? confirmed.ChargingPlayer : match.ChargingPlayer;
            effects.Windup(charge, firstCasting ? one.Fish : two.Fish);
            int charging = clash > 0 ? clash + MatchController.ChargeDuration : charge;
            int chargeA = firstCasting || clash > 0 ? charging : 0;
            int chargeB = !firstCasting || clash > 0 ? charging : 0;
            one.Apply(a, hostTick ?? visual.Frame, visual.IsRoundOver, finish,
                visual.RoundWinner == FighterId.Player, hostActionFrame, chargeA);
            two.Apply(b, visual.Frame, visual.IsRoundOver, finish, visual.RoundWinner == FighterId.Rival,
                chargeFrame: chargeB);
            one.ResolvePair(two);
            vfx.Advance(dt);
            if (impactOnOne is CombatEvent hit1)
            {
                Vector3 point = vfx.Contact(hit1, State.Frame, two, one, b, a);
                if (hud) hud.AlignImpact(true, point, ImpactWeight(hit1));
            }
            if (impactOnTwo is CombatEvent hit2)
            {
                Vector3 point = vfx.Contact(hit2, State.Frame, one, two, a, b);
                if (hud) hud.AlignImpact(false, point, ImpactWeight(hit2));
            }
            impactOnOne = impactOnTwo = null;
            float halfHeight = battleHalfHeight;
            float centerX = 0;
            if (networkMovement && !Scrolls)
                halfHeight = Mathf.Max(halfHeight, ((float)confirmed.ArenaHalfWidth + EdgeMargin) / Mathf.Max(.1f, lens.aspect));
            if (Scrolls)
            {
                halfHeight = Mathf.Max(halfHeight, ReferenceHalfWidth / Mathf.Max(.1f, lens.aspect));
                centerX = localFraming.Follow((float)a.X, (float)b.X, stageHalfWidth,
                    halfHeight * lens.aspect - EdgeMargin, dt);
            }
            float offsetY = ApplyCameraShake(dt, centerX);
            float height = Mathf.Max((float)a.Y, (float)b.Y);
            float wall = lens.orthographic ? 0 :
                CablewayFraming.WallMargin(halfHeight * lens.aspect, visual, centerX);
            float localExtra = localFraming.Advance(height, wall, dt);
            if (lens.orthographic)
            {
                // The street quad follows the camera. Anchor the floor in the viewport
                // while zooming, keeping the simulation's arena width independent.
                float zoom = 1f + localExtra;
                lens.orthographicSize = halfHeight * zoom;
                var eye = transform.position;
                eye.y = restingCameraY * zoom + offsetY;
                transform.position = eye;
            }
            else
            {
                lens.orthographicSize = halfHeight;
                // Match the duel width at the fighters' plane, including narrow online windows.
                float depth = Vector3.Dot(new Vector3(0, 1.4f, 0) - transform.position, transform.forward);
                lens.fieldOfView = 2f * Mathf.Atan2(lens.orthographicSize, depth) * Mathf.Rad2Deg;
                // Project effects with the very same lens that draws the fighters.
                CablewayFraming.Apply(lens, localExtra);
            }
            stageData.SetVector("_Feet",new Vector4((float)a.X,(float)a.Y,(float)b.X,(float)b.Y));
            stageData.SetVector("_RingStrength",new Vector4(a.BurstTicks>0?3:1+a.Level,b.BurstTicks>0?3:1+b.Level,0,0));
            backdrop.SetPropertyBlock(stageData);
            vfx.Present(State, a, b, one, two, chargeA, chargeB, networkMovement,
                networkMovement ? confirmed.StoppedBy : match.StoppedBy);
            transition?.Arena(charge, clash, dt, firstCasting, one, two, a.Facing, b.Facing, !vfx.Available);
            if (hud) hud.Show(lens, State, dt, finish, visual.Player, visual.Rival);
            if (hud)
            {
                if (!vfx.Available) hud.DrawLanding(lens, State);
                if (networkMovement) hud.ShowFinisher(confirmed, false, clashDisplayTick);
                else hud.ShowFinisher(match, lessons?.Demonstrating == true);
            }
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
