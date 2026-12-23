using UnityEngine;
using static UnityEngine.Mathf;
using static Cloude.Motion.MotionId;

namespace Cloude.Motion
{
    public static partial class Choreography
    {
        // Cubic Hermite curve through unequal timing marks. Slopes at a
        // change of direction vanish without slowing the in-between keys.
        sealed class Track
        {
            readonly (float t,float v)[] keys;
            readonly float[] m;
            public Track(params (float t,float v)[] keys)
            {
                this.keys=keys;m=new float[keys.Length];
                float Rate(int i)=>(keys[i].v-keys[i-1].v)/(keys[i].t-keys[i-1].t);
                for(int i=1;i<keys.Length-1;i++){
                    float a=Rate(i),b=Rate(i+1);
                    if(a*b>0)m[i]=2*a*b/(a+b);
                }
            }
            public float At(float t)
            {
                for(int i=1;i<keys.Length;i++){
                    var a=keys[i-1];var b=keys[i];
                    if(t>b.t)continue;
                    float s=InverseLerp(a.t,b.t,t),r=1-s;
                    return Lerp(a.v,b.v,s*s*(1+2*r))+(b.t-a.t)*s*r*(r*m[i-1]-s*m[i]);
                }
                return keys[keys.Length-1].v;
            }
        }
        static readonly Track StepYaw=new((0,0),(.09f,-3),(.261f,25),(.455f,84),
            (.55f,110),(.742f,167),(.849f,183),(1,180));

        static HandGoal SwapHand(HandGoal h)
        {
            h.side=-h.side;h.inward=-h.inward;h.roll=-h.roll;
            return h;
        }
        static FootGoal SwapFoot(FootGoal f)
        {
            f.turn=-f.turn;return f;
        }
        static CloudePose Opposite(CloudePose p)
        {
            p.exchange=1;p.shift=-p.shift;p.pelvis=-p.pelvis;p.bank=-p.bank;
            p.open=-p.open;p.tilt=-p.tilt;p.look=-p.look;p.cant=-p.cant;
            p.sway=-p.sway;p.spin=-p.spin;p.gaze=-p.gaze;
            p.carry=-p.carry;p.drag=-p.drag;
            (p.near,p.far)=(SwapHand(p.far),SwapHand(p.near));
            (p.lead,p.back)=(SwapFoot(p.back),SwapFoot(p.lead));
            return p;
        }

        // A crossing step is solved in stage space. The planted shoe stays at
        // its contact point until it unloads, even when the hips have passed it.
        static FootGoal CrossStep(int side,float yaw,float phase,float height)
        {
            float a=side==1?.144f:-.164f;
            float b=side==1?.164f:-.144f;
            float k=side==1?-4:31;
            float f=Lerp(a,b,phase)+side*.058f*height;
            float depth=side*Lerp(side==1?.121f:.125f,side==1?-.125f:-.121f,phase);
            float angle=yaw*Deg2Rad;
            float x=f*Cos(angle)-depth*Sin(angle);
            float z=f*Sin(angle)+depth*Cos(angle);
            float local=side==1?Lerp(k,149,phase)-yaw:Lerp(k,184,phase)-yaw;
            // Heel lift is small at the pivots, with a separate unload for each leg.
            float shoeYaw=Lerp(Clamp(local,-32,34),local,.18f);
            return new FootGoal(x,(side==1?.068f:.093f)*height,z*side,
                (side==1?14:20)*height,shoeYaw,Lerp(side==1?.16f:.44f,side==1?.44f:.16f,phase));
        }

        static void Turn(ref CloudePose p,float t)
        {
            p=CloudePose.Blend(p,Opposite(p),Ease(t,.143f,.823f));
            p.heading=StepYaw.At(t);
            p.lead=CrossStep(1,p.heading,Ease(t,.081f,.49f),Beat(t,.08f,.281f,.49f));
            p.back=CrossStep(-1,p.heading,Ease(t,.49f,.881f),Beat(t,.49f,.679f,.881f));
            float wind=Beat(t,0,.165f,.365f),brake=Beat(t,.545f,.765f,.964f);
            float weight=Beat(t,.03f,.291f,.535f)-Beat(t,.446f,.676f,.9f);
            float flow=Arc(t,.056f,.454f,.528f,.901f),follow=Beat(t,.667f,.85f,1);
            p.dip+=.047f*wind+.061f*flow+.04f*brake;p.forward-=.022f*wind+.02f*flow;
            p.shift-=.049f*weight;p.bank+=3*weight;p.tilt-=5*weight;
            p.lean+=5*wind-3*flow+6*brake;p.nod+=4*wind-2*flow+5*brake;
            float eyes=Beat(t,0,.259f,.547f);
            p.gaze+=12*eyes-4*brake;p.look+=28*eyes-8*brake;p.cant+=3*wind-4*brake;
            p.open+=16*Beat(t,.04f,.305f,.616f)-6*brake;p.pelvis-=6*wind;
            p.spin-=16*flow-7*follow;p.sway-=4*weight;p.flare+=9*flow+5*follow;
            p.carry-=18*flow-10*follow;p.drag-=21*flow-6*follow;
            p.hair+=9*flow-2*follow;p.ribbons+=10*flow;
            p.far=p.far.To(Guide(.199f,.184f,.235f,25,.46f,-11,0,0,.23f,-.19f),flow);
            p.near=p.near.To(Guide(.208f,.097f,-.266f,-16,.31f,-6,0,0,.37f,.12f),flow);
            p.far.up+=.034f*weight;p.near.angle+=21*brake-11*weight;
        }

        static void Move(ref CloudePose p,MotionId id,float u)
        {
            bool front=id is StepIn or Rush,rapid=id is Rush or Retreat;
            float s=front?1:-1,dist=rapid?.54f:.255f;
            float weight=Beat(u,0,.234f,.5f)-Beat(u,.5f,.748f,1);
            float surge=Arc(u,0,.274f,.586f,1),push=Beat(u,0,.15f,.375f),check=Beat(u,.555f,.764f,1);
            float first=Ease(u,0,.5f),last=Ease(u,.5f,1);
            float travel=rapid?Ease(u,.095f,.85f):.5f*(first+last);
            float frontFoot=rapid?Ease(u,.074f,.646f):first;
            float rearFoot=rapid?Ease(u,.334f,.921f):last;
            float reach=rapid?Beat(u,.074f,.376f,.646f):Beat(u,0,.239f,.5f);
            float pull=rapid?Beat(u,.334f,.658f,.921f):Beat(u,.50f,.753f,1);
            FootGoal Step(FootGoal f,bool leading)
            {
                float lift=leading?reach:pull;
                f.reach+=s*dist*((leading?frontFoot:rearFoot)-travel);
                f.up=(rapid?.112f:.067f)*lift;f.pitch=(leading?-6:17)*s*lift;
                f.turn+=(leading?-6:8)*lift;f.width+=.017f*lift;
                return f;
            }
            p.lead=Step(p.lead,front);p.back=Step(p.back,!front);
            p.forward+=s*((rapid?.067f:.036f)*surge-.032f*push+.015f*check);
            p.dip+=(rapid?.051f:.019f)*(push+check)+(rapid?.013f:.005f)*surge+.009f*weight;
            p.shift-=s*.046f*weight;p.bank+=s*weight*4;
            p.open+=s*weight*7-(front?8:2)*surge;p.pelvis-=s*weight*7;
            p.lean+=s*(rapid?17:6)*surge+5*push+4*check;p.nod+=s*3*surge+3*check;
            p.tilt+=s*weight*4;p.look+=3*s*weight;
            p.far.reach-=.057f*surge+.053f*weight;p.far.up+=.024f*weight+.019f*surge;
            p.far.angle+=19*surge-9*weight;p.far.curl+=.24f*surge;
            p.near.reach+=.04f*weight;p.near.up-=.036f*weight;p.near.curl+=.15f*surge;
            if(rapid && front)
                p.near=p.near.To(Guide(.034f,.006f,-.238f,-39,.66f,-15),Beat(u,.037f,.365f,.85f));
            float stream=Arc(u,.107f,.42f,.614f,.889f);
            p.hair+=(front?1:-.27f)*(rapid?24:9)*stream-4*check;
            p.cloth-=s*(rapid?8:4)*(stream-.67f*check);
            p.flare+=(rapid?7:3)*surge;p.sway-=4*s*weight;p.ribbons+=(rapid?13:4)*stream;
            p.spin+=6*s*weight;p.carry+=s*7*weight;p.drag-=5*s*check;
        }
    }
}
