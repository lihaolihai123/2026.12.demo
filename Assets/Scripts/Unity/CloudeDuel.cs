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
        [SerializeField] GameObject rivalFighter;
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
        MaterialPropertyBlock stageData;
        AudioSource sound;
        AudioClip hit,block;
        LocalDuelInput first,second;
        double accumulator;
        const float EdgeMargin = .70f;
        float stop,finish,shake;
        bool help;
        bool initialized;

        public MatchSnapshot State => networkMovement ? networkState : match.Snapshot;

        void Awake()
        {
            if (!enabled) return;
            Initialize();
        }

        /// <summary>Allows the Plan V1 scene to opt into the proven legacy Fusion path.</summary>
        internal void StartLegacyNetwork()
        {
            networkMovement = true;
            enabled = true;
            Initialize();
        }

        void Initialize()
        {
            if (initialized) return;
            initialized = true;
            lens=GetComponent<Camera>();
            lens.orthographic=true;
            networkMovement |= System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-duelOnline") >= 0;
            if (!rivalFighter) rivalFighter=fighter;
            var sharedAnimations=fighter.GetComponentInChildren<Animator>()?.runtimeAnimatorController;
            if (!sharedAnimations) sharedAnimations=rivalFighter.GetComponentInChildren<Animator>()?.runtimeAnimatorController;
            one=new CloudeView(fighter,"P1",sharedAnimations);
            two=new CloudeView(rivalFighter,"P2",sharedAnimations);
            stageData=new MaterialPropertyBlock();
            sound=gameObject.AddComponent<AudioSource>();
            hit=ImpactSound(false);
            block=ImpactSound(true);
            if (networkMovement)
            {
                match.StartMatch(DuelMovement.Rules);
                networkState = match.Snapshot;
                if (hud) hud.Begin(false, networkState);
                Present(0);
                DuelMovementSession.Connect(this);
                return;
            }
            match.EventRaised+=OnCombat;
            Restart();
        }

        static AudioClip ImpactSound(bool guard)
        {
            var clip=AudioClip.Create(guard?"Parry":"Hit",9600,1,48000,false);
            float[] samples=new float[clip.samples];
            var random=new System.Random(14);
            for(int n=0;n<samples.Length;n++)
            {
                float t=n/48000f;
                float body=guard?Mathf.Sin(5450*t)*.4f+Mathf.Sin(8100*t)*.16f:
                    Mathf.Sin(490*t+22*(1-Mathf.Exp(-55*t)))*.8f;
                samples[n]=body*Mathf.Exp(-22*t)+((float)random.NextDouble()-.5f)*Mathf.Exp(-72*t);
            }
            clip.SetData(samples,0);
            return clip;
        }

        void OnDestroy()
        {
            match.EventRaised-=OnCombat;
            Destroy(hit); Destroy(block);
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

        void Restart(bool nextRound = false)
        {
            ClearInput();
            stop=finish=shake=0;
            help=false;
            sound.Stop();
            if (nextRound) match.StartRound();
            else match.StartMatch(rules);
            if (hud) hud.Begin(cpu,State);
            UpdateArenaBounds();
            Present(0);
        }

        void OnCombat(CombatEvent e)
        {
            if(e.Kind!=CombatEventKind.Hit && e.Kind!=CombatEventKind.Blocked &&
               e.Kind!=CombatEventKind.GuardBroken) return;
            bool guarded=e.Kind==CombatEventKind.Blocked;
            bool p1=e.Target==FighterId.Player;
            var target=p1?State.Player:State.Rival;
            var source=p1?State.Rival:State.Player;
            float h=(float)Strike.Get(e.Move).Height;
            if (hud) hud.Impact(new Vector3((float)target.X-.16f*source.Facing,h,0),e);
            if (!networkMovement)
                stop=Mathf.Max(stop,Strike.Get(e.Move).HitStopTicks(guarded)/(float)MatchRules.FramesPerSecond);
            shake=Mathf.Max(shake,guarded?.013f:e.ComboHits>=4?.072f:e.ComboHits==3?.055f:.043f);
            sound.PlayOneShot(guarded?block:hit,.72f);
        }

        void Update()
        {
            if (networkMovement) return;
            var k=Keyboard.current;
            if(k!=null)
            {
                if(k.rKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame)
                {
                    if(k.tabKey.wasPressedThisFrame) cpu=!cpu;
                    Restart();
                    return;
                }
                if(!help && State.Phase==MatchPhase.RoundEnded && finish>.5f && k.nKey.wasPressedThisFrame)
                {
                    Restart(nextRound:true);
                    return;
                }
                if(k.f1Key.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame)
                {
                    help=!help;
                    if (hud) hud.instructions.SetActive(help);
                    if(help) match.Pause(); else match.Resume();
                    ClearInput();
                }
                if(!help && State.Phase==MatchPhase.Playing)
                {
                    InputFrame a=default,b=default;
                    DuelControls.Sample(k,ref a,ref b);
                    first.Sample(a);
                    if (!cpu) second.Sample(b);
                }
            }
            if(help) return;
            float dt=Mathf.Min(.1f,Time.deltaTime);
            if (hud) hud.Advance(dt);
            UpdateArenaBounds();
            if(State.IsRoundOver) finish+=dt;
            float freeze=Mathf.Min(dt,stop);
            stop-=freeze;
            if(State.Phase==MatchPhase.Playing) accumulator+=dt-freeze;
            while(accumulator>=MatchRules.StepSeconds && stop<=0 && State.Phase==MatchPhase.Playing)
            {
                match.Tick(first.Take(),cpu?DuelControls.Spar(State):second.Take());
                accumulator-=MatchRules.StepSeconds;
            }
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
                    label.text = "WASD  移动    J K U I  攻击    H  格挡    空格  脉冲    E  突破";
        }

        int lastRoundKey, lastFirstHit, lastSecondHit;

        internal void ShowNetworkFrame(DuelMovement.CombatFrame state, bool host, bool joined)
        {
            networkState = state.View();
            if (lastRoundKey != state.RoundKey)
            {
                lastRoundKey = state.RoundKey;
                lastFirstHit = lastSecondHit = 0;
                shake = finish = 0;
                if (hud)
                {
                    hud.Begin(false, networkState);
                    hud.mode.text = joined ? $"联机 {(host ? "P1" : "P2")}   {state.Wins1} - {state.Wins2}" : "P1 等待对手";
                }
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
            lens.orthographicSize = Mathf.Max(1.81f, ((float)DuelMovement.Rules.ArenaHalfWidth + EdgeMargin) /
                Mathf.Max(.1f, lens.aspect));
            float dt = Mathf.Min(.1f, Time.deltaTime);
            if (hud) hud.Advance(dt);
            Present(dt);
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
            float halfWidth = lens.orthographicSize * lens.aspect - EdgeMargin;
            match.SetVisibleHalfWidth(System.Math.Max(rules.MinSeparation / 2, halfWidth));
        }

        void ApplyCameraShake(float dt)
        {
            // The street is attached to the camera. Panning would make an idle fighter slide.
            shake = Mathf.MoveTowards(shake, 0f, dt * .4f);
            var position = transform.position;
            position.x = shake * Mathf.Sin(Time.time * 140f);
            transform.position = position;
        }

        void Present(float dt)
        {
            var a=State.Player; var b=State.Rival;
            one.Apply(a,b,finish);
            two.Apply(b,a,finish);
            ApplyCameraShake(dt);
            stageData.SetVector("_Feet",new Vector4((float)a.X,(float)a.Y,(float)b.X,(float)b.Y));
            stageData.SetVector("_RingStrength",new Vector4(1+a.Level,1+b.Level,0,0));
            backdrop.SetPropertyBlock(stageData);
            if (hud) hud.Show(lens,State,dt,finish);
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
