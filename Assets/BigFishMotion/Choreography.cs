using UnityEngine;
using static UnityEngine.Mathf;
namespace BigFish.Motion
{
    // Spatial goals are in metres in a right-facing performance, before mirroring.
    // Positive reach is towards the opponent. Hand heights are relative to the rib cage.
    public struct HandGoal
    {
        public Vector4 fingers;
        public float fan, oppose, roll, tip;
        public float reach, up, side, angle, curl, flare, thumb, drive, shrug, inward;
        public HandGoal(float x,float y,float z,float pitch,float grip,float elbow=.46f,
            float thumbUp=.44f,float protract=0,float raise=0,float cross=0)
        { this=default;reach=x;up=y;side=z;angle=pitch;curl=grip;flare=elbow;thumb=thumbUp;
          drive=protract;shrug=raise;inward=cross; }
        public HandGoal To(HandGoal h,float t)=>new(
            Lerp(reach,h.reach,t),Lerp(up,h.up,t),Lerp(side,h.side,t),
            Lerp(angle,h.angle,t),Lerp(curl,h.curl,t),Lerp(flare,h.flare,t),
            Lerp(thumb,h.thumb,t),Lerp(drive,h.drive,t),Lerp(shrug,h.shrug,t),Lerp(inward,h.inward,t))
            { fingers=Vector4.Lerp(fingers,h.fingers,t),fan=Lerp(fan,h.fan,t),
              oppose=Lerp(oppose,h.oppose,t),roll=Lerp(roll,h.roll,t),tip=Lerp(tip,h.tip,t) };
    }

    public struct FootGoal
    {
        public float reach, up, width, pitch, turn, outward;
        public FootGoal(float x,float y,float w,float a,float yaw,float knee=.24f)
        { reach=x;up=y;width=w;pitch=a;turn=yaw;outward=knee; }
        public FootGoal To(FootGoal f,float t)=>new(Lerp(reach,f.reach,t),Lerp(up,f.up,t),
            Lerp(width,f.width,t),Lerp(pitch,f.pitch,t),Lerp(turn,f.turn,t),Lerp(outward,f.outward,t));
    }
    public struct FishPose
    {
        public float forward,dip,shift,pelvis,bank,lean,open,tilt,nod,look,cant;
        public float cloth,flare,sway,spin,hair,tail,sweep,turn,straight,clock,blink,smile,mouth,pout,grin;
        public float heading, exchange, gaze, brow, carry, drag, crest, lag;
        public bool reversed;
        public HandGoal near, far;
        public FootGoal lead, back;
        public static FishPose Blend(FishPose a,FishPose b,float t)
        {
            return new FishPose {
                heading=Lerp(a.heading,b.heading,t),exchange=Lerp(a.exchange,b.exchange,t),
                gaze=Lerp(a.gaze,b.gaze,t),brow=Lerp(a.brow,b.brow,t),
                carry=Lerp(a.carry,b.carry,t),drag=Lerp(a.drag,b.drag,t),
                crest=Lerp(a.crest,b.crest,t),lag=Lerp(a.lag,b.lag,t),
                reversed=t<.5f?a.reversed:b.reversed,
                forward=Lerp(a.forward,b.forward,t),
                dip=Lerp(a.dip,b.dip,t),
                shift=Lerp(a.shift,b.shift,t),
                pelvis=Lerp(a.pelvis,b.pelvis,t),
                bank=Lerp(a.bank,b.bank,t),
                lean=Lerp(a.lean,b.lean,t),
                open=Lerp(a.open,b.open,t),
                tilt=Lerp(a.tilt,b.tilt,t),
                nod=Lerp(a.nod,b.nod,t),
                look=Lerp(a.look,b.look,t),
                cant=Lerp(a.cant,b.cant,t),
                cloth=Lerp(a.cloth,b.cloth,t),
                flare=Lerp(a.flare,b.flare,t),
                sway=Lerp(a.sway,b.sway,t),
                spin=Lerp(a.spin,b.spin,t),
                hair=Lerp(a.hair,b.hair,t),
                tail=Lerp(a.tail,b.tail,t),
                sweep=Lerp(a.sweep,b.sweep,t),
                turn=Lerp(a.turn,b.turn,t),
                straight=Lerp(a.straight,b.straight,t),
                clock=Lerp(a.clock,b.clock,t),
                blink=Lerp(a.blink,b.blink,t),
                smile=Lerp(a.smile,b.smile,t),
                mouth=Lerp(a.mouth,b.mouth,t),
                pout=Lerp(a.pout,b.pout,t),
                grin=Lerp(a.grin,b.grin,t),
                far=a.far.To(b.far,t),near=a.near.To(b.near,t),
                lead=a.lead.To(b.lead,t),back=a.back.To(b.back,t)
            };
        }
    }

    public enum MotionId
    {
        Breathe, StepIn, StepOut, Duck, Cover, LowCover, Hop, Rush, Retreat,
        Paw, Answer, DoublePalm, Hammer, ShinTap, FinKick, Breach, TailSweep, HeadRush,
        AirPaw, AirKick, Stagger, GuardImpact, Down, Recover, Proud, Pivot
    }

    public static partial class Choreography
    {
        // Pose markers for editing and retiming, independent of combat windows.
        // Accent is the strongest silhouette, in seconds. No game events are emitted.
        public static (float duration,float accent,string label) Info(MotionId id) => id switch {
            MotionId.StepIn=>(.60f,.30f,"前行"),
            MotionId.StepOut=>(.68f,.34f,"后退"),
            MotionId.Duck=>(.78f,.33f,"下蹲"),
            MotionId.Cover=>(.64f,.26f,"护头"),
            MotionId.LowCover=>(.75f,.32f,"蹲防"),
            MotionId.Pivot=>(.58f,.283f,"换向转身"),
            MotionId.Hop=>(.976f,.457f,"跃起与落地"),
            MotionId.Rush=>(.41f,.18f,"前冲"),
            MotionId.Retreat=>(.40f,.18f,"后撤步"),
            MotionId.Paw=>(.30f,.078f,"试探小拳"),
            MotionId.Answer=>(.32f,.087f,"反手补拳"),
            MotionId.DoublePalm=>(.46f,.15f,"双掌推开"),
            MotionId.Hammer=>(.61f,.26f,"双手下砸"),
            MotionId.ShinTap=>(.40f,.13f,"踢脚踝"),
            MotionId.FinKick=>(.55f,.185f,"蹬腿"),
            MotionId.Breach=>(.847f,.253f,"鲸跃升龙"),
            MotionId.TailSweep=>(.795f,.351f,"鲸尾横扫"),
            MotionId.HeadRush=>(.48f,.16f,"头槌"),
            MotionId.AirPaw=>(.72f,.30f,"空中轻踢"),
            MotionId.AirKick=>(.80f,.35f,"双脚飞踹"),
            MotionId.Stagger=>(.38f,.077f,"受击"),
            MotionId.GuardImpact=>(.43f,.125f,"格挡受力"),
            MotionId.Down=>(.83f,.68f,"力竭跪伏"),
            MotionId.Recover=>(.74f,.32f,"起身"),
            MotionId.Proud=>(2.4f,.88f,"得意"),
            _=>(4,1.05f,"战斗待机")
        };

        static float Ease(float t,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
        static float Arc(float t,float a,float b,float c,float d)=>Ease(t,a,b)*(1-Ease(t,c,d));
        public static FishPose Read(MotionId id,float t,float clock)
        {
            t=Clamp01(t);
            if(id==MotionId.Pivot || id==MotionId.TailSweep)
                return Turn(id,t,clock);
            if(id==MotionId.Hop || id==MotionId.Breach)
                return Leap(id,t,clock);
            var p=BasePose(id,t,clock);
            Refine(ref p,id,t,clock);
            return p;
        }

        static FishPose BasePose(MotionId id,float t,float clock)
        {
            float wave=Sin(PI*clock), lag=Sin(PI*clock-.68f), slow=Sin(PI*clock*.5f);
            float blinkTime=Repeat(clock,4);
            FishPose p=new(){
                clock=clock, forward=-.014f+.012f*slow, dip=.043f-.009f*wave,
                shift=-.017f+.012f*slow, pelvis=17+2*slow, bank=1.6f*lag,
                lean=-3+wave*1.5f, open=42+2.6f*lag,tilt=-2+slow,
                nod=4-2.2f*lag, look=38+2*slow,cant=-6-3.5f*slow,
                flare=1.5f*lag, sway=1.5f*lag, hair=2*wave,
                blink=Max(Arc(blinkTime,1.03f,1.095f,1.112f,1.19f),Arc(blinkTime,3.42f,3.47f,3.48f,3.57f)),
                grin=.18f+.11f*wave,
                lead=new(.128f,0,.119f,0,-6),back=new(-.162f,0,.118f,0,29,.50f),
                near=new(.162f+.014f*wave,.042f+.016f*lag,-.203f,-31+5*lag,.52f,.46f,.4f,0,0,.1f),
                // Rest palm-down. Blend this forearm roll out as the next hand goal takes over.
                far=new(.346f+.011f*lag,.131f+.016f*wave,.071f,-23-6*wave,.46f,.5f,.20f,0,0,-.10f)
                    {roll=-16}
            };
            if(id==MotionId.Breathe)return p;
            var info=Info(id);
            float at=info.accent/info.duration;
            float a=Arc(t,0,at*.94f,at+.025f,.93f);
            float charge=Arc(t,0,at*.53f,at*.54f,at);
            float punch=Arc(t,at*.14f,at,at+.052f,.846f);
            float follow=Arc(t,at*.54f,at+.11f,at+.17f,1);
            float settle=Arc(t,at+.1f,.76f,.78f,1);
            p.grin*=1-a;
            p.blink*=1-a;
            p.hair+=8*follow-4*settle;
            p.sway+=5*follow;
            p.cloth+=6*follow-4*settle;
            switch(id)
            {
                case MotionId.Paw:
                case MotionId.Answer:
                case MotionId.DoublePalm:
                    bool near=id==MotionId.Answer,both=id==MotionId.DoublePalm;
                    p.forward+=(both?.15f:.115f)*a-.017f*charge;
                    p.dip+=.038f*a;
                    p.pelvis+=(near?-23:9)*punch;
                    p.open+=(near?-56:both?-20:13)*punch-7*charge;
                    p.lean+=14*a;
                    p.look-=12*a;p.cant+=8*a;p.nod-=3*a;
                    p.tail+=14*charge-13*follow;p.sweep+=17*follow;
                    p.pout+=.33f*a;
                    p.far=p.far.To(new(.264f,.15f,.097f,12,.49f),charge)
                        .To(near?new(.19f,.09f,.139f,39,.91f):
                            both?new(.477f,.202f,.12f,65,.11f,.4f,.16f,.064f):
                            new(.555f,.182f,.028f,4,.98f,.72f,.14f,.074f,.022f),punch);
                    p.near=p.near.To(new(.155f,.12f,-.184f,13,.52f),charge)
                        .To(near?new(.537f,.171f,-.046f,3,.97f,.8f,.17f,.08f,.022f):
                            both?new(.426f,.097f,-.15f,49,.12f,.38f,.18f,.075f):
                            new(.111f,.029f,-.231f,29,.84f),punch);
                    break;
                case MotionId.Duck:
                case MotionId.Cover:
                case MotionId.LowCover:
                case MotionId.GuardImpact:
                    float hold=Arc(t,0,.23f,.69f,1);
                    bool low=id==MotionId.Duck||id==MotionId.LowCover;
                    float recoil=id==MotionId.GuardImpact?Arc(t,.17f,.29f,.32f,.74f):0;
                    p.dip+=(low?.245f:.047f)*hold+.035f*recoil;
                    p.forward-=(low?.095f:.034f)*hold+.10f*recoil;
                    p.lean+=(low?23:3)*hold-10*recoil;
                    p.pelvis-=12*hold;p.open-=17*hold;p.nod+=8*hold;p.cant+=5*hold;
                    p.look-=5*hold;p.tail+=24*hold;p.cloth+=10*hold;
                    p.near=p.near.To(id==MotionId.Duck?new(.239f,-.017f,-.205f,-9,.45f):new(.154f,.28f,-.126f,78,.82f,.57f,.86f,.032f,.015f),hold);
                    p.far=p.far.To(id==MotionId.Duck?new(.316f,.067f,.123f,-22,.46f):new(.235f,.271f,.067f,62,.8f,.45f,.83f,.025f,.016f),hold);
                    p.blink=Max(p.blink,.83f*recoil);
                    break;
                case MotionId.StepIn:
                case MotionId.StepOut:
                {
                    bool go=id==MotionId.StepIn;
                    float foot=SmoothStep(0,1,Clamp01(2*t));
                    float lagFoot=SmoothStep(0,1,Clamp01(2*t-1));
                    float walk=(foot+lagFoot)*.5f;
                    float step=foot-walk;
                    float one=Sin(foot*PI), two=Sin(lagFoot*PI);
                    float swing=Sin(t*2*PI),w=Sin(PI*t);
                    p.lead.reach+=step*.286f;p.back.reach-=step*.286f;
                    p.lead.up+=(go?one:two)*.073f;p.back.up+=(go?two:one)*.066f;
                    p.lead.pitch+=11*(go?one:two);p.back.pitch+=15*(go?two:one);
                    p.dip+=.041f*step*2+.008f*swing;
                    p.shift-=swing*(go?.04f:-.04f);p.forward+=(go?.039f:-.043f)*w;
                    p.lean+=(go?7:-4)*w;p.pelvis+=step*18;
                    p.open-=9*swing;p.tail-=13*swing;p.hair+=5*swing;
                    p.cloth=6*swing;p.sway=3*swing;
                    p.near.reach+=.076f*swing;p.near.up-=.064f*w;
                    p.far.reach-=.057f*swing;p.far.up-=.056f*w;
                    if(!go){
                        p.far=p.far.To(new(.414f,.15f,.064f,53,.18f),w);
                        p.near=p.near.To(new(.267f,.06f,-.199f,46,.17f),w);
                    }
                    break;
                }
                case MotionId.Rush:
                case MotionId.Retreat:
                case MotionId.HeadRush:
                {
                    bool ahead=id!=MotionId.Retreat;
                    bool ram=id==MotionId.HeadRush;
                    float step=Arc(t,0,.31f,.51f,1);
                    float reach=Arc(t,.018f,.37f,.49f,.957f);
                    float back=Arc(t,.032f,.406f,.426f,.89f);
                    float hang=Beat(t,.08f,.372f,.86f);
                    p.lean+=(ram?57:ahead?34:-19)*step;
                    p.dip+=(ram?.136f:.095f)*step+.054f*settle;
                    p.forward+=(ahead?.086f:-.048f)*step;p.open-=23*step;
                    p.nod+=(ram?41:ahead?9:-9)*step;
                    p.look-=17*step;p.cant+=6*step;
                    p.lead.reach+=.15f*step;
                    p.lead.up+=.087f*Beat(t,.125f,.458f,.773f);
                    p.lead.pitch+=-13*Beat(t,.137f,.48f,.817f);
                    p.back.reach-=.112f*step;p.back.up+=.092f*hang;
                    p.back.pitch+=21*hang;
                    p.crest+=15*Beat(t,.157f,.53f,.962f);
                    p.drag+=(ahead?-8:9)*Beat(t,.25f,.64f,1);p.tail+=(ahead?22:-24)*step;
                    p.cloth+=(ahead?-12:11)*step;p.hair+=22*step;
                    p.near=p.near.To(ahead?new(-.30f,-.054f,-.343f,-62,.21f,.64f,.96f):new(.301f,.13f,-.20f,59,.12f),reach);
                    p.far=p.far.To(ahead?new(-.154f,-.056f,.463f,-53,.25f,.93f,1):new(.422f,.196f,.09f,49,.15f),back);
                    if(ahead)p.far.side+=.094f*4*back*(1-back);
                    if(ram)p.blink=Max(p.blink,step);
                    break;
                }
                case MotionId.Hammer:
                {
                    float high=Arc(t,0,.31f,.33f,at+.05f);
                    float strike=Arc(t,.328f,at+.036f,.61f,.91f);
                    float lunge=Arc(t,.29f,.47f,.56f,1);
                    p.dip+=.04f*charge+.129f*lunge;p.forward+=.148f*lunge;
                    p.open-=32*(high+strike);p.pelvis-=8*a;
                    p.lean+=-9*high+35*strike;p.nod+=-11*high+12*strike;
                    p.look-=13*(strike+high);p.tail+=23*strike-17*high;
                    p.mouth=.49f*strike;p.hair+=21*strike-8*settle;
                    p.near=p.near.To(new(.174f,.534f,-.077f,73,.96f,1.4f,.86f,0,.063f),high)
                        .To(new(.464f,-.039f,-.078f,-14,.97f,.77f,.66f,.04f),strike);
                    p.far=p.far.To(new(.185f,.542f,.059f,64,.9f,1.3f,.79f,0,.054f),high)
                        .To(new(.491f,.029f,.082f,-15,.94f,.91f,.86f,.042f),strike);
                    break;
                }
                case MotionId.ShinTap:
                case MotionId.FinKick:
                case MotionId.AirPaw:
                case MotionId.AirKick:
                {
                    bool flick=id==MotionId.ShinTap;
                    bool two=id==MotionId.AirKick;
                    bool air=two||id==MotionId.AirPaw;
                    float gather=air?Beat(t,0,.072f,.152f):.59f*charge;
                    float hang=air?Arc(t,.12f,.29f,.68f,.86f):0;
                    float land=air?Beat(t,.805f,.911f,1):0;
                    float kick=Arc(t,at*.44f,at,at+.033f,.73f);
                    float recover=Arc(t,at+.09f,.68f,.69f,.90f);
                    p.pelvis-=11*(gather+land);p.dip+=.112f*gather+.139f*land+.016f*a;
                    p.lean+=12*gather+18*land;
                    p.forward-=.053f*gather+.05f*land;
                    p.tail+=24*gather-21*hang+19*land;p.hair+=10*land+9*hang;
                    p.flare+=11*hang+4*land;p.cloth+=7*land;p.open-=14*hang;
                    p.mouth=hang*.28f+kick*.12f;p.blink=Max(p.blink,.67f*land);
                    {
                        float lift=Arc(t,0,at*.55f,.671f,air?.854f:.94f);
                        float h=flick?.248f:two?.659f:id==MotionId.AirPaw?.489f:.606f;
                        p.dip+=(flick?.094f:.014f)*lift;
                        p.forward-=(air?.02f:.094f)*lift;p.shift-=.08f*lift;
                        p.lean-=(flick?6:two?35:21)*kick;
                        p.nod+=7*kick;p.open-=12*kick;p.pelvis*=1-.98f*lift;
                        p.tail+=18*lift;
                        p.lead=p.lead.To(new(.141f,.131f,.10f,17,-2,.088f),lift)
                            .To(new(flick?.64f:.793f,h,.089f,-33,-2,.05f),kick);
                        if(air)p.back=p.back.To(new(-.159f,.144f,.118f,23,15),hang);
                        if(two)p.back=p.back.To(new(.744f,.524f,.10f,-28,7,.05f),kick);
                        p.lead.up-=.094f*kick*(1-kick)*4;
                        if(two)p.back.up-=.142f*kick*(1-kick)*4;
                        p.near=p.near.To(new(-.165f,-.057f,-.37f,-63,.24f,.7f),lift);
                        p.far=p.far.To(new(.407f,.201f,.253f,15,.37f),lift);
                        p.sway+=6*recover;
                    }
                    break;
                }
                case MotionId.Stagger:
                    p.lean-=28*a;p.nod-=22*follow;p.dip+=.082f*follow;
                    p.forward-=.122f*a;p.tilt+=12*a;p.open+=21*a;
                    p.tail-=21*follow;p.cloth+=13*follow;p.hair-=22*follow;
                    p.blink=Max(p.blink,follow);p.mouth=.42f*a;
                    p.near=p.near.To(new(.019f,.024f,-.344f,-18,.31f),a);
                    p.far=p.far.To(new(.189f,.219f,.324f,64,.13f),a);
                    break;
                case MotionId.Down:
                case MotionId.Recover:
                {
                    float u=id==MotionId.Down?t:1-t;
                    float fall=Ease(u,0,.62f),sink=Ease(u,.39f,.91f);
                    float bob=Arc(u,.45f,.65f,.67f,.87f);
                    p.pelvis-=17*fall;p.dip+=.273f*fall+.015f*bob;p.forward-=.18f*fall;
                    p.lean+=39*sink;p.nod+=29*sink;p.cant-=7*fall;
                    p.look-=13*sink;p.open-=15*fall;
                    p.cloth+=6*bob;p.flare+=11*fall;
                    p.hair+=25*bob;p.tail+=11*fall-19*sink;p.sweep+=24*fall;
                    p.blink=Max(p.blink,sink);p.grin*=1-sink;
                    p.near=p.near.To(new(.245f,.048f,-.274f,-22,.59f),fall);
                    p.far=p.far.To(new(.321f,.063f,.172f,-18,.56f),fall);
                    break;
                }
                case MotionId.Proud:
                {
                    float yay=Arc(t,.06f,.31f,.73f,1);
                    float bounce=Sin(t*PI*6)*yay;
                    p.lean-=9*yay;p.nod-=7*yay;p.cant+=15*yay;
                    p.dip+=.015f*bounce;p.open+=17*yay;p.look+=21*yay;
                    p.smile=yay;p.grin=Lerp(p.grin,.68f,yay);p.tail+=25*yay+14*bounce;
                    p.near=p.near.To(new(.07f,-.057f,-.186f,-77,.62f,1.42f),yay);
                    p.far=p.far.To(new(.304f,.415f+.051f*bounce,.171f,65,.92f,1.1f,.73f,.02f,.039f),yay);
                    break;
                }
            }
            return p;
        }
    }
}
