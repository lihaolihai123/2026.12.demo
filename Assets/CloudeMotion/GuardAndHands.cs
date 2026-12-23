using UnityEngine;
using static UnityEngine.Mathf;
using static Cloude.Motion.MotionId;

namespace Cloude.Motion
{
    public static partial class Choreography
    {
        static void Defend(ref CloudePose p,MotionId id,float t)
        {
            bool low=id is Duck or LowCover,block=id!=Duck,hit=id==GuardImpact,parry=id==Parry;
            float set=hit?Arc(t,0,.16f,.54f,1):Arc(t,0,.296f,.613f,1);
            float recoil=hit?Beat(t,.113f,.264f,.669f):0;
            float catchStep=parry?Beat(t,0,.268f,.657f):0;
            float after=Beat(t,.43f,.715f,1);
            p.dip+=(low?.235f:.053f)*set+.043f*recoil+.022f*after;
            p.forward-=(low?.081f:.026f)*set+.068f*recoil-.043f*catchStep;
            p.shift+=.024f*set-.051f*catchStep;p.bank-=3*set;
            p.open+=(block?7:-7)*set-19*catchStep;p.pelvis+=6*set;
            p.lean+=(low?24:10)*set-11*recoil;p.nod+=11*set-9*recoil;
            p.tilt+=5*set-10*catchStep;p.cant+=4*set;p.look-=5*set;
            p.focus+=.52f*set;p.blink=Max(p.blink,.92f*recoil);p.mouth+=.21f*recoil;
            var close=Guide(.221f,.324f,.087f,72,.85f,-48,.031f,.025f,0,-.26f,.29f);
            var shield=Guide(.19f,.288f,-.111f,79,.78f,39,.024f,.023f,0,.33f,.36f);
            if(low){shield.side=-.146f;shield.flare=.61f;shield.reach+=.018f;}
            if(!block){
                close=Guide(.358f,.114f,.104f,10,.29f,-18,0,0,.53f,-.2f);
                shield=Guide(.235f,.176f,-.17f,22,.47f,23);
            }
            close.reach-=.033f*recoil;shield.up-=.044f*recoil;
            p.far=p.far.To(close,set);p.near=p.near.To(shield,set);
            if(parry){
                float guide=Beat(t,.217f,.488f,.808f);
                p.far=p.far.To(Guide(.42f,.227f,.088f,45,.089f,-37,.014f,0,.63f,-.21f),catchStep);
                p.far=p.far.To(Guide(.321f,.106f,.303f,5,.18f,-22,0,0,.45f,.29f),guide);
                p.carry+=12*guide;p.cloth+=4*guide;
            }
            p.flare+=(low?7:3)*set;p.spin-=9*catchStep;
            p.hair+=7*set+9*recoil-3*after;p.ribbons+=12*after+5*set;
            p.drag-=9*after;p.drop+=(low?.72f:.1f)*set;
        }

        static void Strike(ref CloudePose p,MotionId id,float t)
        {
            var meta=Info(id);
            float a=meta.accent/meta.duration;
            bool lead=id is Jab or Palm,both=id==Lunge;
            float sign=lead?1:-1;
            float wind=Beat(t,0,a*.38f,a*.8f);
            float root=Beat(t,0,a*.76f,.79f),drive=Arc(t,.018f,a-.031f,a+.064f,.902f);
            float reach=Arc(t,.056f,a,a+.039f,.827f);
            float brake=Beat(t,a+.047f,a+.235f,.945f),trail=Beat(t,.587f,.814f,1);
            float power=id==Jab?.58f:1;
            p.dip+=power*(.055f*wind+.018f*drive+.037f*brake-.009f*trail);
            p.forward+=power*((both?.19f:.112f)*drive-.025f*wind+.017f*brake);
            p.shift+=.038f*sign*root;p.bank-=3*sign*root;
            p.lean+=power*(13*drive+6*wind+3*brake);p.nod+=6*wind-3*reach+4*brake;
            p.tilt-=sign*6*reach;p.cant+=sign*4*reach;
            float aim=id switch{Jab=>55,Cross=>-23,Palm=>51,Elbow=>-39,_=>9};
            p.pelvis+=(aim-24)*.56f*root;
            p.open=Lerp(p.open,aim,drive)-sign*11*wind+sign*4*brake;
            p.look+=sign*6*wind-(lead?4:18)*drive+4*trail;p.gaze-=sign*5*wind;
            p.focus+=.62f*drive;p.mouth+=power*.29f*reach;
            p.back.pitch+=(lead?9:22)*root;p.back.turn-=(lead?6:25)*root;
            if(both){
                p.lead.reach+=.208f*Arc(t,0,a-.03f,.57f,.917f);
                p.lead.up+=.074f*(Beat(t,0,.146f,a-.03f)+Beat(t,.57f,.719f,.917f));
                p.back.reach+=.096f*drive;p.back.up+=.055f*drive;
            }
            var active=lead?p.far:p.near;
            var passive=lead?p.near:p.far;
            var draw=Guide(.155f,.165f,.16f*sign,21,.74f,-sign*18,-.013f,-.012f,0,-sign*.21f);
            var target=id switch{
                Jab=>Guide(.542f,.248f,.042f,8,.99f,-31,.046f,.028f,0,-.109f),
                Cross=>Guide(.54f,.194f,-.041f,4,1,-27,.046f,.016f,0,.117f),
                Palm=>Guide(.545f,.212f,.048f,52,.093f,-54,.033f,.008f,.31f,-.157f),
                Elbow=>Guide(.23f,.285f,-.098f,43,.91f,15,.037f,.019f,0,.26f,1.74f),
                _=>Guide(.51f,.235f,-.103f,55,.112f,46,.061f,.013f,.31f,.08f)
            };
            active=active.To(draw,wind).To(target,reach);
            // Close before contact. The palm heel stays forward for the open strikes.
            float lockGrip=Arc(t,0,a*.75f,a+.109f,.84f);
            if(id is Jab or Cross or Elbow){
                active.curl=Lerp(active.curl,1,lockGrip);
                active.fingers*=1-lockGrip;active.oppose-=.15f*wind;
            }else{
                active.fingers+=lockGrip*new Vector4(-.045f,-.038f,.027f,.069f);
                active.angle+=7*brake;active.tip+=.065f*brake;
            }
            passive=passive.To(both?Guide(.486f,.115f,.102f,31,.124f,-43,.042f,-.019f,.32f,-.12f):
                Guide(.177f,.248f,-sign*.164f,54,.69f,sign*23,.012f,.002f,0,sign*.21f),drive);
            p.near=lead?passive:active;p.far=lead?active:passive;
            p.spin-=sign*power*(13*drive-8*trail);p.flare+=power*4*drive;
            p.cloth-=power*(4*root-5*brake);
            p.hair+=power*(13*drive-4*trail);p.sway-=sign*4*brake;
            p.carry-=sign*12*drive;p.drag-=sign*(16*brake-7*trail);
            p.ribbons+=10*brake+3*wind;
        }
    }
}
