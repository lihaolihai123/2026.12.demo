using Cd.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cd.Duel
{
    [RequireComponent(typeof(Camera))]
    public sealed class CloudeDuel : MonoBehaviour
    {
        [SerializeField] GameObject fighter;
        [SerializeField] MeshRenderer backdrop;
        [SerializeField] bool cpu;
        public bool showBoxes;
        readonly MatchController match=new();
        [SerializeField] DuelHud hud;
        CloudeView one,two;
        Camera lens;
        MaterialPropertyBlock stageData;
        AudioSource sound;
        AudioClip hit,block;
        InputFrame first,second;
        double accumulator;
        float stop,finish,shake,center,size;
        bool help;

        public MatchSnapshot State => match.Snapshot;

        void Awake()
        {
            lens=GetComponent<Camera>();
            lens.orthographic=true;
            one=new CloudeView(fighter,"P1 · Cloude");
            two=new CloudeView(fighter,"P2 · Cloude");
            stageData=new MaterialPropertyBlock();
            sound=gameObject.AddComponent<AudioSource>();
            hit=ImpactSound(false);
            block=ImpactSound(true);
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
        }

        void OnApplicationFocus(bool focused)
        {
            if(!focused) ClearInput();
        }

        void Restart()
        {
            ClearInput();
            center=stop=finish=shake=0;
            help=false;
            sound.Stop();
            if (hud) hud.Begin(cpu);
            match.StartMatch(new MatchRules(-1.18,1.18,3.25,.76,2.55));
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
            float h=source.Move==MoveId.None?1.22f:(float)Strike.Get(source.Move).Height;
            if (hud) hud.Impact(new Vector3((float)target.X-.16f*source.Facing,h,0),e,source.Move);
            stop=Mathf.Max(stop,guarded?.044f:.074f);
            shake=Mathf.Max(shake,guarded?.013f:.043f);
            sound.PlayOneShot(guarded?block:hit,.72f);
        }

        void Update()
        {
            var k=Keyboard.current;
            if(k!=null)
            {
                if(k.rKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame)
                {
                    if(k.tabKey.wasPressedThisFrame) cpu=!cpu;
                    Restart();
                    return;
                }
                if(k.f1Key.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame)
                {
                    help=!help;
                    if (hud) hud.instructions.SetActive(help);
                    if(help) match.Pause(); else match.Resume();
                    ClearInput();
                }
                if(!help && State.Phase==MatchPhase.Playing) DuelControls.Sample(k,ref first,ref second);
            }
            if(help) return;
            float dt=Mathf.Min(.1f,Time.deltaTime);
            if (hud) hud.Advance(dt);
            if(State.Phase==MatchPhase.RoundEnded) finish+=dt;
            float freeze=Mathf.Min(dt,stop);
            stop-=freeze;
            if(State.Phase==MatchPhase.Playing) accumulator+=dt-freeze;
            while(accumulator>=MatchRules.StepSeconds && stop<=0 && State.Phase==MatchPhase.Playing)
            {
                match.Tick(first,cpu?DuelControls.Spar(State):second);
                first=first.HeldOnly();
                second=second.HeldOnly();
                accumulator-=MatchRules.StepSeconds;
            }
            Present(dt);
        }

        void Present(float dt)
        {
            var a=State.Player; var b=State.Rival;
            one.Apply(a,b,finish);
            two.Apply(b,a,finish);
            float middle=(float)(a.X+b.X)*.5f;
            float gap=(float)System.Math.Abs(a.X-b.X);
            float height=(float)System.Math.Max(a.Y,b.Y);
            float fit=(gap*.5f+.85f+Mathf.Clamp01(finish)*.8f)/lens.aspect;
            float target=Mathf.Max(1.40f+height*.71f,fit);
            float blend=dt==0?1:1-Mathf.Exp(-dt*9);
            center=Mathf.Lerp(center,middle,blend);
            size=Mathf.Max(target,Mathf.Lerp(size,target,blend));
            float slack=size*lens.aspect-gap*.5f-.65f;
            center=Mathf.Clamp(center,middle-slack,middle+slack);
            shake=Mathf.MoveTowards(shake,0,dt*.4f);
            float x=center+shake*Mathf.Sin(Time.time*140);
            float y=.784f+height*.46f+shake*Mathf.Cos(Time.time*105);
            lens.orthographicSize=size;
            transform.position=new Vector3(x,y,-10);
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

