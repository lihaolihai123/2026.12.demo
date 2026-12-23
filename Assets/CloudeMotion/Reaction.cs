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
        static void Fall(ref Pose p,float t,bool rising)
        {
            var f=GroundPath.At(t,rising,false);
            p.ground=f;
            p.contact=f.weight; p.rollBack=f.pelvis;
            float w=f.weight,loose=f.loose;
            p.clock=Lerp(p.clock,1.68f+f.tip,loose);
            p.shift*=1-w;
            p.dip*=1-w; p.forward*=1-w;
            p.pelvis=Lerp(p.pelvis,-f.twist*.18f,w);
            p.bank=Lerp(p.bank,-f.effort*6,w);
            p.lean=Lerp(p.lean,f.pelvis-f.spine,w);
            p.open=Lerp(p.open,f.twist,w);
            p.tilt=Lerp(p.tilt,f.roll,w);
            p.look=Lerp(p.look,f.turn,w);
            p.cant=Lerp(p.cant,f.roll*.52f,w);
            p.nod=Lerp(p.nod,f.pelvis-f.chin,w);
            p.gaze=Lerp(p.gaze,-6*f.effort,w);
            p.blink=Lerp(p.blink,f.eyes,w);
            p.brow=Lerp(p.brow,.14f+.6f*f.flinch+.25f*f.effort,w);
            p.mouth=.28f*f.flinch+.12f*loose+.23f*f.effort;
            p.focus=Lerp(p.focus,.52f*f.effort,w);
            p.near=OpenHand(p.near,loose,Lerp(.18f,.018f,f.brace));
            p.far=OpenHand(p.far,loose,.23f+.09f*f.effort);
            p.near.drive*=1-w; p.far.drive*=1-w;
            p.near.shrug*=1-w; p.far.shrug*=1-w;
            p.lead.turn=Lerp(p.lead.turn,12,w);
            p.back.turn=Lerp(p.back.turn,-21,w);
            p.lead.outward=Lerp(p.lead.outward,.23f,w);
            p.back.outward=Lerp(p.back.outward,.24f,w);
            p.hair*=1-w; p.carry*=1-w; p.sway*=1-w; p.cloth*=1-w;
            Follow(ref p,-.55f*f.flinch-.46f*f.lag,.57f*f.lag,-.26f*f.lag);
            p.ribbons=Lerp(p.ribbons,-12*f.settle+9*f.lag,w);
        }

        static void React(ref Pose p,MotionId id,float t)
        {
            if(id==Salute){
                float rest=Hold(t,.02f,.263f,.66f,.973f);
                float lift=Pulse(t,.241f,.478f,.798f);
                float breath=Pulse(t,.558f,.72f,1);
                p.dip-=.029f*rest-.033f*breath;
                p.forward-=.047f*rest;
                p.pelvis+=13*rest; p.open+=21*rest;
                p.look+=14*lift; p.cant+=-6*lift;
                p.brow+=.32f*lift;
                p.far=p.far.To(new HandGoal(.229f,-.012f,.313f,-53,1,.34f),rest);
                p.near=p.near.To(new HandGoal(.294f,.183f,-.164f,26,1,.53f,1.36f,.042f),rest);
                p.sashClearance=.036f*lift;
                p.lean+=23*lift-6*breath; p.nod+=34*lift-4*breath;
                p.blink=Max(p.blink,Hold(t,.304f,.41f,.553f,.68f));
                p.focus*=1-rest; p.grin=.49f*rest;
                Follow(ref p,.43f*lift-.23f*breath,-.6f*rest,.42f*breath);
                return;
            }
            bool block=id==GuardImpact;
            float jolt=Pulse(t,0,block?.163f:.112f,.362f);
            float recoil=Pulse(t,.024f,.226f,.628f);
            float weight=Pulse(t,.078f,.334f,.835f);
            float catchStep=Pulse(t,.327f,.628f,1);
            float lookBack=Pulse(t,.429f,.694f,1);
            p.forward-=(block?.079f:.126f)*weight-.028f*catchStep;
            p.dip+=(block?.069f:.047f)*weight+.068f*catchStep;
            p.lean-=(block?9:26)*recoil-11*catchStep;
            p.tilt+=-11*recoil;
            p.open+=(block?16:-26)*recoil+14*catchStep;
            p.pelvis-=11*weight; p.nod-=(block?12:33)*jolt-9*catchStep;
            p.cant+=-12*recoil;
            p.look+=(block?-8:31)*recoil-11*lookBack;
            p.blink=Max(p.blink,Hold(t,.013f,.102f,.201f,.39f)); p.mouth=.34f*recoil;
            p.brow+=.53f*weight;
            if(block){
                float hands=Hold(t,0,.115f,.439f,.841f);
                p.near=p.near.To(new HandGoal(.22f,.242f,-.153f,71,1,.32f,1.43f,.041f,.042f),hands);
                p.far=p.far.To(new HandGoal(.296f,.26f,.084f,59,1,.27f,1.28f,.065f,.038f),hands);
                p.far.reach+=.085f*jolt-.049f*weight;
            }else{
                p.back.reach-=.138f*weight;
                p.back.up+=.076f*jolt+.08f*catchStep;
                p.lead.pitch-=19*weight;
                p.near=p.near.To(new HandGoal(.064f,-.086f,-.309f,-26,1,.75f),weight);
                p.far=p.far.To(new HandGoal(.263f,.238f,.242f,47,1,.73f,.91f),recoil);
                p.far.up-=.13f*catchStep;
            }
            Follow(ref p,-.81f*recoil+.54f*catchStep,-.6f*weight,.72f*recoil-.49f*lookBack);
        }
    }
}
