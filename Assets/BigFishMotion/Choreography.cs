using static BigFish.Motion.MotionId;
using static MotionKinematics.Timing;
using MotionKinematics;
using Pose=BigFish.Motion.FishPose;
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
        public float rollBack, contact;
        public GroundPath ground;
        public bool reversed;
        public HandGoal near, far;
        public FootGoal lead, back;
        public static FishPose Blend(FishPose a,FishPose b,float t)
        {
            return new FishPose {
                ground=GroundPath.Blend(a.ground,b.ground,t),
                rollBack=Lerp(a.rollBack,b.rollBack,t),contact=Lerp(a.contact,b.contact,t),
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
        // Author on a 60 Hz timing sheet. The host still supplies normalized
        // time. No input, hit detection or damage windows live here.
        public static (float duration,float accent,string label) Info(MotionId id)
        {
            (int length,int beat,string label) sheet=id switch {
                Breathe=>(240,61,"呼吸与重心"),
                StepIn=>(32,12,"垫步进身"),
                StepOut=>(36,14,"撤步"),
                Duck=>(39,15,"沉身闪躲"),
                Cover=>(35,8,"高位抱架"),
                LowCover=>(43,12,"沉肩护肋"),
                Hop=>(48,21,"腾跳"),
                Rush=>(25,10,"前冲"),
                Retreat=>(28,11,"跳撤"),
                Paw=>(22,6,"试探直拳"),
                Answer=>(27,8,"后手摆拳"),
                DoublePalm=>(38,13,"双掌推山"),
                Hammer=>(46,18,"合拳下砸"),
                ShinTap=>(28,9,"截腿"),
                FinKick=>(42,15,"蹬踢"),
                Breach=>(58,21,"鲸跃上勾"),
                TailSweep=>(54,25,"回旋甩尾"),
                HeadRush=>(35,14,"冲撞"),
                AirPaw=>(48,20,"空中俯冲拳"),
                AirKick=>(53,23,"空中双蹬"),
                Stagger=>(37,8,"失衡退让"),
                GuardImpact=>(29,6,"格挡卸力"),
                Down=>(57,52,"失足倒地"),
                Recover=>(76,36,"侧撑起身"),
                Proud=>(112,56,"甩尾得意"),
                Pivot=>(33,14,"换边转步"),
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
                case Stagger:case GuardImpact:case Proud:React(ref p,id,t);break;
                case Duck:case Cover:case LowCover:Defend(ref p,id,t);break;
                case Pivot:Turn(ref p,t);break;
                case StepIn:case StepOut:case Rush:case Retreat:case HeadRush:Move(ref p,id,t);break;
                case Hop:case AirPaw:case AirKick:case Breach:Jump(ref p,id,t);break;
                case ShinTap:case FinKick:case TailSweep:Kick(ref p,id,t);break;
                default:Strike(ref p,id,t);break;
            }
            return p;
        }

        static Pose Ready(float clock)
        {
            // The lead heel and the ball of the rear foot carry alternating
            // weight. The eyes, ribs and wrists each have their own delay.
            float a=clock*PI*.5f, b=2*a+.26f;
            float breath=Sin(a-.57f),transfer=Sin(b)+.21f*Sin(3*a+.3f);
            float bounce=Sin(b*2-.81f);
            float blink=Pulse(Repeat(clock,4),1.32f,1.392f,1.49f);
            var p=new Pose{
                clock=clock,blink=blink,gaze=1.8f*Sin(b-.51f),brow=.18f+.06f*breath,
                lead=new FootGoal(.175f,0,.121f,0,6,.17f),
                back=new FootGoal(-.19f,0,.118f,0,31,.41f),
                forward=-.027f+.025f*transfer,dip=.083f-.012f*breath+.01f*bounce,
                shift=-.011f+.012f*Sin(b-.8f),pelvis=16+3*transfer,bank=-2+1.8f*Sin(b-.7f),
                lean=8+1.9f*Sin(b-.45f),open=31+4*Sin(b-.32f),tilt=2+1.6f*breath,
                nod=3.8f+1.3f*Sin(2*b-1.44f),look=14+2*Sin(b-.9f),cant=3.4f+2*Sin(a-.8f),
                near=new HandGoal(.215f+.013f*Sin(b-.6f),.204f+.019f*Sin(b-.95f),-.161f,64,1,.35f,1.4f,.019f,.018f,.22f),
                far=new HandGoal(.365f+.026f*Sin(b-.82f),.157f+.018f*Sin(b-.3f),.082f,39,1,.35f,1.2f,.027f,.006f,-.21f),
                tail=7*Sin(b-1.03f),sweep=6*Sin(a-.65f),pout=.12f+.07f*breath,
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
            p.tail-=drive*19; p.lag+=snap*27; p.crest+=lateral*17;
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
