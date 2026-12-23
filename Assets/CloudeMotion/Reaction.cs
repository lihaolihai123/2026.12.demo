using UnityEngine;
using static UnityEngine.Mathf;
using static Cloude.Motion.MotionId;

namespace Cloude.Motion
{
    public static partial class Choreography
    {
        static void Reaction(ref CloudePose p,MotionId id,float t)
        {
            if(id==Salute){
                float gather=Arc(t,0,.253f,.714f,.975f),bow=Arc(t,.229f,.451f,.515f,.785f);
                float returnStep=Beat(t,.704f,.823f,1);
                p.forward+=.046f*gather-.028f*bow;
                p.dip-=.025f*gather-.014f*bow;p.shift+=.004f*gather;
                p.open+=21*gather;p.pelvis+=9*gather;p.lean+=23*bow;
                p.look+=17*gather;p.nod+=24*bow-6*returnStep;p.cant+=6*gather;
                p.far=p.far.To(Guide(.234f,.169f,-.029f,24,.24f,-18,.027f,0,.09f,-.55f),gather);
                p.near=p.near.To(Guide(.204f,.175f,-.21f,42,.82f,32,.04f,.005f,0,.65f),gather);
                p.smile+=.84f*Arc(t,.282f,.399f,.548f,.698f);
                p.grin+=.56f*gather;p.brow+=.28f*returnStep;
                p.spin+=6*returnStep;p.hair+=8*gather-6*bow+9*returnStep;
                p.drag-=6*bow;p.ribbons+=9*bow;
                return;
            }
            if(id==Stagger){
                float hit=Beat(t,0,.204f,.719f),head=Beat(t,.072f,.297f,.776f);
                float sink=Beat(t,.261f,.62f,1);
                p.forward-=.09f*hit+.039f*sink;p.dip+=.027f*hit+.099f*sink;
                p.lean+=-18*hit+14*sink;p.nod+=-24*head+9*sink;
                p.open+=16*hit-9*sink;p.look+=21*head;p.cant-=9*head;
                p.blink=Max(p.blink,head);p.mouth+=.38f*hit;p.brow+=.41f*sink;
                p.far=p.far.To(Guide(.227f,.249f,.289f,56,.218f,-22,0,0,.67f),hit);
                p.near=p.near.To(Guide(.238f,.121f,-.324f,-21,.24f,8,0,0,.57f),head);
                p.hair+=12*sink;p.carry-=15*head;p.cloth+=7*hit;p.ribbons+=7*sink;
                return;
            }
            Knockdown(ref p,t,id==Recover);
        }

        // The impact settles on the back. Stand by first gathering the legs,
        // then rocking forward onto both heels and driving through the hips.
        static void Knockdown(ref CloudePose p,float t,bool rising)
        {
            float weight=rising?1-Ease(t,.49f,.94f):Ease(t,0,.51f);
            float flat=rising?1-Ease(t,.14f,.69f):Ease(t,.14f,.641f);
            float hit=rising?0:Beat(t,0,.19f,.52f);
            float bounce=rising?0:Beat(t,.62f,.713f,.875f);
            float tuck=rising?Beat(t,.036f,.39f,.768f):0;
            float plant=rising?Beat(t,.31f,.624f,.96f):0;
            float kick=rising?0:Beat(t,.22f,.536f,.845f);
            float recoil=rising?Beat(t,.69f,.854f,1):0;
            float hands=rising?1-Ease(t,.374f,.825f):Ease(t,.091f,.554f);
            p.contact=weight;
            p.rollBack=90*flat+12*hit-5*bounce;
            p.forward=Lerp(p.forward,0,weight)-.062f*plant;
            p.shift=Lerp(p.shift,0,weight);
            p.dip=Lerp(p.dip,.017f,weight)+.08f*hit+.054f*kick+.177f*tuck+.157f*plant-.017f*recoil;
            p.pelvis=Lerp(p.pelvis,7,weight)+7*plant;
            p.open=Lerp(p.open,23,weight)+13*hit+11*tuck;
            p.bank=Lerp(p.bank,-2,weight);p.tilt=Lerp(p.tilt,-3,weight)+6*tuck;
            p.lean=Lerp(p.lean,1,weight)-12*hit+5*bounce+32*tuck+19*plant-6*recoil;
            p.nod=Lerp(p.nod,10,weight)-19*hit+7*bounce+49*tuck+12*plant-5*recoil;
            p.look=Lerp(p.look,39,weight)-14*tuck;
            p.cant=Lerp(p.cant,-7,weight)+6*tuck;
            p.blink=Lerp(p.blink,1,flat)*(1-Clamp01(tuck*1.6f));
            p.grin*=1-weight;p.brow+=.31f*weight;p.mouth+=.18f*weight+.21f*hit;
            p.lead=p.lead.To(new(.048f,0,.112f,28,-7,.22f),weight);
            p.back=p.back.To(new(-.009f,0,.101f,36,14,.27f),weight);
            p.lead.reach+=.221f*kick+.299f*tuck+.133f*plant;
            p.back.reach+=.116f*kick+.185f*tuck-.123f*plant;
            p.lead.pitch+=7*kick-24*plant;p.back.pitch+=5*kick-29*plant;
            p.far=p.far.To(new HandGoal(.173f,-.026f,.291f,4,1,.64f){roll=32},hands);
            p.near=p.near.To(new HandGoal(.164f,.058f,-.305f,19,1,.58f){roll=-34},hands);
            p.far.reach+=.141f*hit+.178f*tuck;p.near.reach+=.103f*hit+.15f*tuck;
            p.far.up+=.139f*hit+.162f*tuck;p.near.up+=.203f*hit+.13f*tuck;
            p.hair+=14*hit-9*flat+13*plant;
            p.flare+=7*kick+5*tuck;p.cloth+=7*hit+6*plant;
            p.sway-=6*kick+8*tuck;p.carry+=8*hit+11*tuck;
            p.ribbons+=8*kick+11*plant;
        }
    }
}
