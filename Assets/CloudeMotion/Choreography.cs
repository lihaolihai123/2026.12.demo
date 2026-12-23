using UnityEngine;
using static UnityEngine.Mathf;
using static Cloude.Motion.MotionId;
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
        // Keep the thumb outside the index and middle fingers. Only a palm
        // technique releases the grip, with a short lead-in and a soft return.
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
        public float rollBack, contact;
        public bool reversed;
        public HandGoal near, far;
        public FootGoal lead, back;
        public static CloudePose Blend(CloudePose a,CloudePose b,float t)
        {
            return new CloudePose {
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
        // Timing marks describe key poses. Hit frames and movement are owned by the host.
        public static (float duration,float accent,string label) Info(MotionId id) => id switch {
            Breathe=>(4f,1.37f,"战斗待机"),
            Pivot=>(0.516f,0.251f,"换步转身"),
            StepIn=>(0.535f,0.207f,"滑步前进"),
            StepOut=>(0.586f,0.254f,"滑步后撤"),
            Rush=>(0.388f,0.171f,"疾进"),
            Retreat=>(0.397f,0.15f,"闪退"),
            Duck=>(0.604f,0.236f,"沉身下蹲"),
            Cover=>(0.656f,0.222f,"高位护架"),
            LowCover=>(0.642f,0.215f,"低位护架"),
            Parry=>(0.457f,0.123f,"引手拨挡"),
            Hop=>(0.903f,0.423f,"提膝跃起"),
            Jab=>(0.273f,0.076f,"前手刺拳"),
            Cross=>(0.334f,0.102f,"后手直拳"),
            Palm=>(0.424f,0.143f,"贯掌"),
            Elbow=>(0.485f,0.163f,"近身顶肘"),
            LowKick=>(0.367f,0.126f,"低位点踢"),
            SideKick=>(0.553f,0.202f,"侧身蹬踢"),
            Sweep=>(0.58f,0.238f,"下盘扫腿"),
            Lunge=>(0.523f,0.167f,"踏步双掌"),
            Rise=>(0.818f,0.235f,"弧步升拳"),
            Spin=>(0.798f,0.352f,"回旋蹬踢"),
            AirPalm=>(0.746f,0.3f,"空中劈掌"),
            AirKick=>(0.776f,0.318f,"腾空飞踢"),
            GuardImpact=>(0.412f,0.109f,"格挡受力"),
            Stagger=>(0.395f,0.084f,"受击后仰"),
            Down=>(0.822f,0.636f,"受击倒地"),
            Recover=>(0.71f,0.324f,"倒地起身"),
            Salute=>(2.38f,1.13f,"收势行礼"),
            _=>throw new System.ArgumentOutOfRangeException(nameof(id))
        };

        static float Ease(float t,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
        static float Arc(float t,float a,float b,float c,float d)=>Ease(t,a,b)*(1-Ease(t,c,d));
        static float Beat(float t,float a,float b,float c)=>Arc(t,a,b,b,c);
        static HandGoal Guide(float x,float y,float side,float pitch,float curl,float roll=0,
                              float drive=0,float shrug=0,float spread=0,float across=0,float elbow=.51f)
            =>new(x,y,side,pitch,curl,elbow,.18f,drive,shrug,across){roll=roll,fan=spread};
        public static CloudePose Read(MotionId id,float phase,float clock)
        {
            float u=Clamp01(phase);
            var p=Ready(clock);
            switch(id){
                case Breathe: break;
                case Pivot: Turn(ref p,u);break;
                case StepIn: case StepOut: case Rush: case Retreat:
                    Move(ref p,id,u);break;
                case Duck: case Cover: case LowCover: case GuardImpact: case Parry:
                    Defend(ref p,id,u);break;
                case Hop: case Rise: case AirKick: case AirPalm:
                    Leap(ref p,id,u);break;
                case LowKick: case Sweep: case SideKick: case Spin:
                    Kick(ref p,id,u);break;
                case Jab: case Cross: case Palm: case Elbow: case Lunge:
                    Strike(ref p,id,u);break;
                case Stagger: case Down: case Recover: case Salute:
                    Reaction(ref p,id,u);break;
                default: throw new System.ArgumentOutOfRangeException(nameof(id));
            }
            float release=Arc(u,.045f,.232f,.51f,.786f);
            p.far.CloseFist(id is Palm or Lunge or Parry?release:0);
            p.near.CloseFist(id is Lunge or AirPalm?release:0);
            return p;
        }

        static CloudePose Ready(float clock)
        {
            float q=clock*PI;
            float inhale=Sin(q-.41f), exhale=Sin(q-1.03f);
            float beat=Repeat(clock,4);
            float listen=Arc(beat,.42f,1.11f,1.44f,2.11f);
            float drift=Beat(beat,1.85f,2.83f,3.9f);
            var p=new CloudePose{
                clock=clock,dip=.049f-.009f*inhale+.013f*drift,
                forward=-.021f+.023f*listen-.013f*drift,
                shift=-.012f+.016f*Sin(.5f*q),bank=1.6f*exhale-2*drift,
                lean=1.5f+2.8f*listen-2*drift,open=43+3.2f*inhale+3*listen,
                tilt=-2+2.5f*drift,pelvis=15+1.8f*exhale,
                look=38+2*exhale+4*drift,nod=3-2*listen+1.4f*inhale,cant=-3-4*drift+1.3f*exhale,
                blink=Max(Arc(beat,.82f,.876f,.894f,.97f),Arc(beat,3.36f,3.414f,3.43f,3.51f)),
                focus=.12f+.1f*listen,gaze=1.4f*exhale-3*Arc(beat,.34f,.42f,.64f,.82f),
                grin=.10f+.13f*drift,brow=.08f*drift,
                sway=1.6f*exhale,spin=1.5f*Sin(.5f*q),hair=1.8f*exhale,carry=2.7f*Sin(q-1.64f),
                ribbons=2.5f*exhale,lead=new(.144f,0,.121f,0,-4,.16f),
                back=new(-.164f,0,.125f,0,31,.44f)
            };
            // The front hand measures the distance. The rear hand protects the cheek.
            p.far=Guide(.323f+.019f*listen+.012f*exhale,.161f+.015f*inhale-.014f*drift,
                .102f,21+6*exhale-6*drift,1,56+4*exhale,0,.008f*inhale,0,-.13f);
            p.near=Guide(.181f-.018f*listen+.016f*drift,.243f+.013f*exhale+.012f*listen,
                -.187f,53+6*inhale,1,-53+4*inhale,0,.007f*exhale,0,.22f,.79f);
            return p;
        }
    }
}
