using UnityEngine;
using static UnityEngine.Mathf;
using static BigFish.Motion.MotionId;

namespace BigFish.Motion
{
    public static partial class Choreography
    {
        static readonly Track StepYaw=new((0,0),(.09f,-3),(.255f,23),(.45f,84),
            (.54f,106),(.74f,168),(.83f,184),(1,180));
        static readonly Track SweepYaw=new((0,0),(.116f,-19),(.201f,3),(.355f,137),
            (.432f,181),(.529f,212),(.695f,328),(.798f,368),(.934f,359),(1,360));

        static HandGoal SwapHand(HandGoal h)
        {
            h.side=-h.side;h.inward=-h.inward;h.roll=-h.roll;
            return h;
        }
        static FootGoal SwapFoot(FootGoal f)
        {
            f.turn=-f.turn;return f;
        }
        static FishPose Opposite(FishPose p)
        {
            p.exchange=1;p.shift=-p.shift;p.pelvis=-p.pelvis;p.bank=-p.bank;
            p.open=-p.open;p.tilt=-p.tilt;p.look=-p.look;p.cant=-p.cant;
            p.sway=-p.sway;p.spin=-p.spin;p.sweep=-p.sweep;p.gaze=-p.gaze;
            p.carry=-p.carry;p.drag=-p.drag;
            (p.near,p.far)=(SwapHand(p.far),SwapHand(p.near));
            (p.lead,p.back)=(SwapFoot(p.back),SwapFoot(p.lead));
            return p;
        }

        // A crossing step is solved in stage space. The planted shoe stays at
        // its contact point until it unloads, even when the hips have passed it.
        static FootGoal CrossStep(int side,float yaw,float phase,float height)
        {
            float a=side==1?.128f:-.162f;
            float b=side==1?.162f:-.128f;
            float k=side==1?-6:29;
            float f=Lerp(a,b,phase)+side*.058f*height;
            float depth=side*Lerp(side==1?.119f:.118f,side==1?-.118f:-.119f,phase);
            float angle=yaw*Deg2Rad;
            float x=f*Cos(angle)-depth*Sin(angle);
            float z=f*Sin(angle)+depth*Cos(angle);
            float local=side==1?Lerp(k,151,phase)-yaw:Lerp(k,186,phase)-yaw;
            // Heel lift is small at the pivots, with a separate unload for each leg.
            float shoeYaw=Lerp(Clamp(local,-32,34),local,.18f);
            return new FootGoal(x,(side==1?.068f:.093f)*height,z*side,
                (side==1?14:20)*height,shoeYaw,Lerp(side==1?.24f:.5f,side==1?.5f:.24f,phase));
        }

        static FishPose Turn(MotionId id,float t,float clock)
        {
            bool sweep=id==TailSweep;
            var a=Read(Breathe,t,clock);
            var b=Opposite(a);
            float s=sweep?SweepYaw.At(t):StepYaw.At(t);
            float first=sweep?Ease(t,.168f,.427f):Ease(t,.109f,.792f);
            float last=sweep?Ease(t,.502f,.781f):0;
            float arc=first-last;
            var p=FishPose.Blend(a,b,arc);
            p.heading=s;
            float pivot=sweep?Ease(t,.14f,.478f):t;
            float reverse=sweep?Ease(t,.48f,.838f):0;
            float cross=Ease(pivot,.093f,.49f);
            float step=Ease(pivot,.49f,.863f);
            float lift=Beat(pivot,.088f,.309f,.49f);
            float up=Beat(pivot,.49f,.679f,.884f);
            if(!sweep || t<.48f){
                float ankleYaw=sweep?Lerp(s,180,Ease(t,.421f,.48f)):s;
                p.lead=CrossStep(1,ankleYaw,cross,lift);
                p.back=CrossStep(-1,ankleYaw,step,up);
            }else{
                // The second step follows through in the same direction.
                float rise=Beat(t,.48f,.629f,.767f);
                float trail=Beat(t,.49f,.688f,.86f);
                p.lead=b.lead.To(a.lead,reverse);
                p.back=b.back.To(a.back,reverse);
                p.lead.up=.156f*trail;p.lead.pitch=32*trail;
                p.back.up=.048f*rise;p.back.pitch=18*rise;
                p.lead.reach-=.07f*trail;
                p.back.reach+=.054f*rise;
                p.dip-=.062f*rise;
            }
            float wind=sweep?Beat(t,0,.126f,.246f):Beat(t,0,.142f,.34f);
            float brake=sweep?Beat(t,.658f,.812f,.96f):Beat(t,.578f,.774f,.95f);
            float shift=Beat(pivot,.04f,.316f,.55f)-Beat(pivot,.444f,.672f,.89f);
            float hit=sweep?Arc(t,.29f,.426f,.467f,.673f):0;
            float flow=Sin(PI*pivot)+Sin(PI*reverse);
            float follow=sweep?Beat(t,.712f,.855f,1):Beat(t,.673f,.843f,1);
            p.dip+=.041f*wind+.042f*flow+.026f*brake+.033f*hit;
            p.forward-=.027f*wind+.018f*flow;
            p.shift-=.032f*shift;
            p.bank+=3*shift;p.tilt-=4*shift;
            p.lean+=6*wind-2*flow+5*brake+17*hit;
            p.nod+=5*wind-3*flow+5*brake;p.cant+=4*wind-6*brake;
            // Spot the next facing before the belt line crosses the camera.
            float eyes=sweep?Beat(t,.087f,.219f,.365f)+Beat(t,.44f,.58f,.75f):Beat(t,0,.248f,.55f);
            float chest=sweep?Beat(t,.102f,.253f,.417f)+Beat(t,.477f,.607f,.797f):Beat(t,.04f,.326f,.585f);
            p.look+=24*eyes-7*brake;
            p.gaze+=11*eyes-6*brake;
            p.open+=13*chest-6*brake;
            p.pelvis-=6*wind;
            p.spin+=-15*flow+6*follow;
            p.sway-=6*shift;p.flare+=(sweep?15:5)*flow+5*hit;
            p.carry-=22*flow-9*follow;
            p.drag-=26*flow-8*follow;
            p.tail+=12*wind-7*flow+9*brake;
            p.crest+=15*wind-11*flow+10*follow;
            p.lag=(sweep?-52:-39)*flow+13*follow;
            p.straight=hit;
            p.sweep+=12*wind-9*brake;
            float free=Clamp01(flow+.65f*hit);
            float span=sweep?.35f:.253f;
            p.far=p.far.To(new(.219f,.132f,span,14,.37f,.68f,.55f),free);
            p.near=p.near.To(new(.165f,.046f,-span,-29,.49f,.63f,.50f),free);
            p.far.up+=.042f*shift;
            p.near.angle+=15*brake-10*shift;
            p.far.fan+=.57f*hit;p.near.fan+=.47f*hit;
            p.mouth+=.24f*hit;p.brow+=.21f*hit;
            return p;
        }
    }
}
