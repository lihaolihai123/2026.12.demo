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
            bool rising=id==Recover;
            float kneel=rising?1-Ease(t,.135f,.823f):Ease(t,.083f,.77f);
            float drop=rising?Beat(t,0,.24f,.538f):Beat(t,.384f,.683f,1);
            float brace=rising?1-Ease(t,.38f,.844f):Ease(t,.162f,.656f);
            float settle=rising?Beat(t,.527f,.782f,1):Beat(t,0,.213f,.49f);
            // Share the same held kneel on both sides of the recovery cut.
            p.forward=Lerp(p.forward,-.042f,kneel)+.006f*drop;
            p.dip=Lerp(p.dip,.535f,kneel)+.013f*drop;
            p.open=Lerp(p.open,22,kneel)+8*settle;p.pelvis=Lerp(p.pelvis,4,kneel);
            p.bank=Lerp(p.bank,-3,kneel);p.shift=Lerp(p.shift,.013f,kneel);
            p.lean=Lerp(p.lean,29,kneel)+9*drop-5*settle;
            p.nod=Lerp(p.nod,27,kneel)+10*drop-(rising?19:0)*Beat(t,0,.412f,.758f);
            p.cant-=7*kneel;p.mouth+=.21f*kneel;p.brow+=.38f*brace;
            p.lead=p.lead.To(new(.703f,0,.155f,0,-2,.16f),kneel);
            p.lead.up+=.016f*Sin(PI*kneel);
            p.lead.reach+=.107f*Sin(PI*kneel);
            p.back=p.back.To(new(-.588f,.086f,.091f,53,8,.075f),kneel);
            p.far=p.far.To(Guide(.25f,.145f,.208f,-11,.226f,-14,0,-.024f,.46f),brace);
            p.near=p.near.To(Guide(.254f,.185f,-.214f,-8,.254f,-21,0,0,.53f),brace);
            p.hair+=7*drop+9*settle+14*kneel;p.ribbons+=15*brace;
            p.flare+=11*kneel;p.drop+=kneel*1.68f;p.cloth+=5*drop;p.sway-=7*settle;
        }
    }
}
