using static Cloude.Motion.MotionId;
using static MotionKinematics.Timing;
using MotionKinematics;
using Pose=Cloude.Motion.CloudePose;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Cloude.Motion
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
        // Keep the thumb outside the index and middle fingers.
        public void CloseFist(float release)
        {
            curl=Lerp(.996f,curl,release);
            fingers=Vector4.Lerp(new Vector4(-.006f,0,.003f,.004f),fingers,release);
            fan*=release;tip*=release;oppose*=release;
        }
        public HandGoal To(HandGoal h,float t)=>new(
            Lerp(reach,h.reach,t),Lerp(up,h.up,t),Lerp(side,h.side,t),
            Lerp(angle,h.angle,t),Lerp(curl,h.curl,t),Lerp(flare,h.flare,t),
            Lerp(thumb,h.thumb,t),Lerp(drive,h.drive,t),Lerp(shrug,h.shrug,t),Lerp(inward,h.inward,t))
            { fingers=Vector4.Lerp(fingers,h.fingers,t),fan=Lerp(fan,h.fan,t),
              oppose=Lerp(oppose,h.oppose,t),roll=Lerp(roll,h.roll,t),tip=Lerp(tip,h.tip,t) };
    }

    public struct FootGoal
    {
        public float reach, up, width, pitch, turn, outward, heelDrive;
        public FootGoal(float x,float y,float w,float a,float yaw,float knee=.24f)
        { reach=x;up=y;width=w;pitch=a;turn=yaw;outward=knee;heelDrive=0; }
        public FootGoal To(FootGoal f,float t)=>new(Lerp(reach,f.reach,t),Lerp(up,f.up,t),
            Lerp(width,f.width,t),Lerp(pitch,f.pitch,t),Lerp(turn,f.turn,t),Lerp(outward,f.outward,t))
            { heelDrive=Lerp(heelDrive,f.heelDrive,t) };
    }
    public struct CloudePose
    {
        public float forward,dip,shift,pelvis,bank,lean,open,tilt,nod,look,cant;
        public float cloth,flare,sway,spin,hair,clock,blink,smile,mouth,focus,grin;
        public float heading, exchange, gaze, brow, carry, drag, ribbons, drop;
        public float rollBack, contact, sashClearance;
        public GroundPath ground;
        public bool reversed;
        public HandGoal near, far;
        public FootGoal lead, back;
        public static CloudePose Blend(CloudePose a,CloudePose b,float t)
        {
            return new CloudePose {
                ground=GroundPath.Blend(a.ground,b.ground,t),
                sashClearance=Lerp(a.sashClearance,b.sashClearance,t),
                rollBack=Lerp(a.rollBack,b.rollBack,t),contact=Lerp(a.contact,b.contact,t),
                heading=Lerp(a.heading,b.heading,t),exchange=Lerp(a.exchange,b.exchange,t),
                gaze=Lerp(a.gaze,b.gaze,t),brow=Lerp(a.brow,b.brow,t),
                carry=Lerp(a.carry,b.carry,t),drag=Lerp(a.drag,b.drag,t),
                ribbons=Lerp(a.ribbons,b.ribbons,t),drop=Lerp(a.drop,b.drop,t),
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
                clock=Lerp(a.clock,b.clock,t),
                blink=Lerp(a.blink,b.blink,t),
                smile=Lerp(a.smile,b.smile,t),
                mouth=Lerp(a.mouth,b.mouth,t),
                focus=Lerp(a.focus,b.focus,t),
                grin=Lerp(a.grin,b.grin,t),
                far=a.far.To(b.far,t),near=a.near.To(b.near,t),
                lead=a.lead.To(b.lead,t),back=a.back.To(b.back,t)
            };
        }
    }

    public enum MotionId
    {
        Breathe, Pivot, StepIn, StepOut, Rush, Retreat, Duck, Cover, LowCover, Parry,
        Hop, Jab, Cross, Palm, Elbow, LowKick, SideKick, Sweep, Lunge, Rise, Spin,
        AirPalm, AirKick, GuardImpact, Stagger, Down, Recover, Salute
    }

    public static partial class Choreography
    {
        // Author on a 60 Hz timing sheet. The host still supplies normalized
        // time. No input, hit detection or damage windows live here.
        public static (float duration,float accent,string label) Info(MotionId id)
        {
            (int length,int beat,string label) sheet=id switch {
                Breathe=>(240,54,"迎敌呼吸"),
                StepIn=>(34,13,"滑步进身"),
                StepOut=>(37,14,"回撤"),
                Duck=>(36,14,"侧身潜避"),
                Cover=>(32,7,"高位格挡"),
                LowCover=>(40,11,"下段格挡"),
                Parry=>(26,8,"拨挡"),
                Hop=>(49,22,"提膝跃起"),
                Rush=>(24,9,"弓步前冲"),
                Retreat=>(26,10,"撤身"),
                Jab=>(20,6,"前手直拳"),
                Cross=>(26,8,"后手直拳"),
                Palm=>(34,11,"贯掌"),
                Elbow=>(33,11,"进身肘"),
                LowKick=>(32,11,"低段截踢"),
                SideKick=>(45,17,"侧身蹬踢"),
                Sweep=>(47,19,"低位扫腿"),
                Lunge=>(38,14,"踏步冲拳"),
                Rise=>(54,19,"腾身上勾"),
                Spin=>(56,25,"旋身后踢"),
                AirPalm=>(51,21,"空中压掌"),
                AirKick=>(54,24,"空中侧踹"),
                GuardImpact=>(27,6,"卸力反架"),
                Stagger=>(34,7,"受创失衡"),
                Down=>(54,50,"侧仰倒地"),
                Recover=>(70,34,"撑掌起身"),
                Salute=>(105,48,"收势致意"),
                Pivot=>(31,13,"轴转换边"),
                _=>throw new System.ArgumentOutOfRangeException(nameof(id))
            };
            return (sheet.length/60f,sheet.beat/60f,sheet.label);
        }

        public static Pose Read(MotionId id,float t,float clock)
        {
            t=Clamp01(t);
            var p=Ready(clock);
            switch(id){
                case Breathe:break;
                case Down:case Recover:Fall(ref p,t,id==Recover);break;
                case Stagger:case GuardImpact:case Salute:React(ref p,id,t);break;
                case Duck:case Cover:case LowCover:case Parry:Defend(ref p,id,t);break;
                case Pivot:Turn(ref p,t);break;
                case StepIn:case StepOut:case Rush:case Retreat:case Lunge:Move(ref p,id,t);break;
                case Hop:case AirPalm:case AirKick:case Rise:Jump(ref p,id,t);break;
                case LowKick:case SideKick:case Sweep:case Spin:Kick(ref p,id,t);break;
                default:Strike(ref p,id,t);break;
            }
            return p;
        }

        static Pose Ready(float clock)
        {
            // The lead heel and the ball of the rear foot carry alternating
            // weight. The eyes, ribs and wrists each have their own delay.
            float a=clock*PI*.5f, b=2*a+1.8f;
            float breath=Sin(a-.57f),transfer=Sin(b)+.21f*Sin(3*a+.3f);
            float bounce=Sin(b*2-.81f);
            float blink=Pulse(Repeat(clock,4),2.45f,2.516f,2.615f);
            var p=new Pose{
                clock=clock,blink=blink,gaze=1.8f*Sin(b-.51f),brow=.18f+.06f*breath,
                lead=new FootGoal(.175f,0, .135f,0,6,.17f),
                back=new FootGoal(-.19f,0,.123f,0,39,.41f),
                forward=-.008f+.021f*transfer,dip=.071f-.009f*breath+.006f*bounce,
                shift=.004f+.01f*Sin(b-.8f),pelvis=23+2*transfer,bank=1+1.3f*Sin(b-.7f),
                lean=5+1.5f*Sin(b-.45f),open=39+3*Sin(b-.32f),tilt=-2+1.3f*breath,
                nod=6+Sin(b-1.27f),look=17+1.4f*Sin(b-.9f),cant=-2+1.4f*Sin(a-.8f),
                near=new HandGoal(.24f+.012f*Sin(b-.6f),.22f+.014f*Sin(b-.95f),-.156f,63,1,.27f,1.8f,.027f,.02f,.15f),
                far=new HandGoal(.416f+.019f*Sin(b-.82f),.127f+.015f*Sin(b-.3f),.059f,27,1,.39f,1.5f,.033f,.009f,-.33f),
                focus=.32f,ribbons=2*Sin(b-.85f),
                hair=3+2*Sin(b-1.22f),carry=2*Sin(a-1.4f),sway=1.7f*Sin(b-1.15f),cloth=1.3f*Sin(2*b-1)
            };
            p.near.CloseFist(0);
            p.far.CloseFist(0);
            return p;
        }

        // Driven from the authored acceleration beats, so seeking works
        // identically in the game, the preview and the Blender export.
        static void Follow(ref Pose p,float drive,float lateral,float snap)
        {
            p.hair+=drive*16; p.carry+=lateral*14; p.drag+=snap*13;
            p.cloth+=drive*7; p.sway+=lateral*6; p.spin+=snap*11;
            p.ribbons+=drive*13; p.drop+=snap*.27f;
        }

        static HandGoal OpenHand(HandGoal h,float release,float curl)
        {
            h.curl=curl;
            h.fingers=new Vector4(-.034f,.006f,.038f,.084f);
            h.fan=.72f;
            h.oppose=.065f;
            h.CloseFist(release);
            return h;
        }
    }
}
