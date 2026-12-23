using UnityEngine;
using static UnityEngine.Mathf;
using static MotionKinematics.Timing;
using static Cloude.Motion.MotionId;
using MotionKinematics;
using Pose=Cloude.Motion.CloudePose;

namespace Cloude.Motion
{
    public static partial class Choreography
    {
        public static float Stride(MotionId id)=>id switch {
            StepIn=>.326f, StepOut=>-.326f,
            Rush or Lunge=>.666f, Retreat=>-.666f, _=>0
        };

        public static float Advance(MotionId id,float t)=>Footwork.Travel(t,id is Rush or Retreat or Lunge);

        static void Turn(ref Pose p,float t)
        {
            float exchange=S(t,.114f,.831f),flip=1-2*exchange;
            float head=S(t,.017f,.571f),ribs=S(t,.052f,.673f);
            float load=Pulse(t,0,.191f,.492f),catchStep=Pulse(t,.43f,.712f,1);
            float whip=Pulse(t,.11f,.48f,.87f),settle=Pulse(t,.61f,.83f,1);
            float yaw=180*exchange;
            p.heading=yaw; p.exchange=exchange;
            p.look=Lerp(p.look,180-p.look,head)-yaw;
            p.gaze=p.gaze*flip+10*Pulse(t,.001f,.127f,.51f);
            p.open=Lerp(p.open,180-p.open,ribs)-yaw;
            p.pelvis=p.pelvis*flip-6*whip;
            p.forward+=.026f*(catchStep-load);
            p.shift=p.shift*flip-.033f*load+.043f*catchStep;
            p.dip+=.046f*load+.036f*catchStep-.016f*whip;
            p.nod+=4*load-5*whip;
            p.bank=p.bank*flip-4*load+3*catchStep;
            p.tilt=p.tilt*flip+5*whip-4*settle;
            p.cant=p.cant*flip-5*whip;
            p.blink=Max(p.blink,.72f*Pulse(t,.068f,.144f,.241f));

            HandGoal CrossBody(HandGoal a,HandGoal b,float u,int sign)
            {
                b.side*=-1; b.roll*=-1; b.inward*=-1;
                var h=a.To(b,u);
                h.reach-=.094f*whip;
                h.side+=.073f*whip*sign;
                h.up+=sign*.062f*whip-.032f*catchStep;
                return h;
            }
            var near=p.near;
            p.near=CrossBody(near,p.far,S(t,.27f,.819f),-1);
            p.far=CrossBody(p.far,near,S(t,.13f,.69f),1);

            FootGoal Place(int sign,FootGoal a,FootGoal b)
            {
                bool lead=sign>0;
                var v=Footwork.PivotShoe(t,yaw,lead,a.reach,b.reach,a.width*sign,b.width*sign,.059f);
                float swivel=lead?S(t,.055f,.52f):S(t,.308f,.917f);
                return new FootGoal(-v.z,Max(0,v.y),v.x*sign,0,
                    Lerp(a.turn,180-b.turn,swivel)-yaw,Lerp(a.outward,b.outward,swivel));
            }
            var first=p.lead;
            p.lead=Place(1,first,p.back); p.back=Place(-1,p.back,first);
            p.sway*=flip; p.carry*=flip;
            p.flare+=8*whip+4*settle;
            Follow(ref p,.23f*whip,-1.3f*whip+.62f*settle,-1.43f*catchStep+.44f*settle);
        }

        static void Move(ref Pose p,MotionId id,float t)
        {
            bool attack=id==Lunge,fast=attack||id==Rush||id==Retreat;
            int dir=id==StepOut||id==Retreat?-1:1;
            float travel=Advance(id,t);
            float length=Stride(id);
            float first=S(t,.02f,fast?.48f:.455f);
            float second=S(t,fast?.28f:.485f,fast?.855f:.943f);
            float pass=Sin(first*PI),close=Sin(second*PI);
            float front=Pulse(t,0,.216f,.516f),land=Pulse(t,.369f,.669f,1);
            float drive=Pulse(t,0,fast?.36f:.406f,.954f);
            float delay=Pulse(t,.19f,.63f,1);
            FootGoal Swing(FootGoal foot,bool goesFirst)
            {
                float step=goesFirst?first:second;
                float arc=goesFirst?pass:close;
                foot.reach+=length*(step-travel);
                foot.up=arc*(fast?(goesFirst?.091f:.121f):.043f);
                foot.pitch=arc*(goesFirst?-11:19)*dir;
                foot.turn+=arc*(goesFirst?-9:8);
                return foot;
            }
            p.lead=Swing(p.lead,dir==1);
            p.back=Swing(p.back,dir==-1);
            p.forward+=(fast?.058f:.013f)*(drive-delay)*dir;
            p.shift+=.023f*(close-pass)*dir;
            p.dip+=fast?.121f*front+.087f*land+.028f*drive:.034f*(front+land)-.017f*close;
            p.pelvis+=dir*(pass-close)*7;
            p.open+=dir*(close-pass)*12;
            p.tilt+=dir*(pass-close)*6;
            p.lean+=dir*(fast?15:6)*drive-4*land;
            p.nod+=dir*(fast?6:2)*drive;
            p.near.reach+=.019f*dir*(pass-close); p.near.side-=.041f*pass; p.far.reach-=.057f*dir*(pass-close);
            p.near.up-=.032f*pass; p.far.up+=.021f*close;
            if(fast){
                p.near=p.near.To(new HandGoal(-.113f,-.091f,-.324f,-36,1,.59f),drive);
                p.far=p.far.To(new HandGoal(.237f,.217f,.129f,54,1,.4f,1.4f,.056f),drive);
                p.back.pitch+=dir>0?19*front:0;
                p.flare+=7*drive; p.cloth-=4*drive;
            }
            if(attack){
                float hit=Throw(t,.094f,14f/38)*(1-S(t,.418f,.786f));
                p.open-=26*hit; p.lean+=8*hit; p.focus+=.44f*hit;
                p.far=p.far.To(new HandGoal(.667f,.18f,.051f,52,1,.46f,1.4f,.1f,.047f),hit);
                p.near=p.near.To(new HandGoal(.325f,.001f,-.174f,28,1,.32f,1.5f,.04f),hit);
                p.far=OpenHand(p.far,Hold(t,.04f,.246f,.547f,.84f),.12f);
                p.near=OpenHand(p.near,Hold(t,.095f,.31f,.519f,.8f),.159f);
            }
            Follow(ref p,dir*(fast?1.12f:.39f)*(drive-.88f*land),.28f*(pass-close),dir*.46f*(front-delay));
        }
    }
}
