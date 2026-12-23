using UnityEngine;
using static UnityEngine.Mathf;
using static BigFish.Motion.MotionId;

namespace BigFish.Motion
{
    public static partial class Choreography
    {
        // A monotone Hermite track keeps velocity through intermediate keys. Only
        // genuine reversals stop. Time is normalised so the host can scrub freely.
        sealed class Track
        {
            readonly (float time,float value)[] keys;
            readonly float[] slopes;
            public Track(params (float t,float v)[] points)
            {
                keys=points;
                slopes=new float[keys.Length];
                float Rate(int i)=>(keys[i+1].value-keys[i].value)/(keys[i+1].time-keys[i].time);
                for(int i=1;i<keys.Length-1;i++){
                    float a=Rate(i-1), b=Rate(i);
                    if(a*b>0)slopes[i]=2*a*b/(a+b);
                }
            }
            public float At(float t)
            {
                int i=0;
                while(i+2<keys.Length && keys[i+1].time<t)i++;
                float d=keys[i+1].time-keys[i].time;
                float u=Clamp01((t-keys[i].time)/d);
                return Lerp(keys[i].value,keys[i+1].value,u*u*(3-2*u))+
                       d*u*(1-u)*((1-u)*slopes[i]-u*slopes[i+1]);
            }
        }

        static float Beat(float t,float a,float b,float c) => Arc(t,a,b,b,c);
        static void Refine(ref FishPose p,MotionId id,float t,float clock)
        {
            float q=PI*clock;
            float breathe=Sin(q-.47f), slow=Sin(q*.5f-.31f);
            float beat=Repeat(clock,4);
            float listen=Arc(beat,.44f,1.29f,1.54f,2.87f);
            float shift=Beat(beat,1.63f,2.48f,3.56f);
            float free=id==Breathe?1:1-Arc(t,0,.25f,.7f,1f);
            // Weight drifts to one hip before the chin follows. The fingers keep
            // moving after the shoulders have reached the high point of a breath.
            p.forward+=free*(.017f*listen-.014f*shift);
            p.dip+=free*(.011f*shift+.004f*Sin(q*2-.72f));
            p.shift+=free*(.018f*listen-.01f*shift);
            p.bank+=free*(-2.7f*listen+1.6f*shift);
            p.open+=free*(5.4f*listen-4*shift);
            p.lean+=free*(3.5f*listen-2.2f*shift);
            p.tilt+=free*(3.7f*listen-3*shift);
            p.nod+=free*(-5.5f*listen+3.5f*shift);
            p.look+=free*(4.7f*listen-4.3f*shift);
            p.cant+=free*(8.3f*shift-1.4f*Sin(2*q));
            p.gaze=free*(2*Sin(q*1.5f)-4*Arc(beat,.77f,.83f,.98f,1.17f));
            p.grin+=.18f*shift*free;
            p.pout+=.14f*listen*free;
            p.brow=.14f*listen*free;
            p.near.up+=free*(.025f*shift+.009f*Sin(q*2-.72f));
            p.far.up+=free*(.023f*listen-.022f*shift+.005f*Sin(q*2+.23f));
            p.near.shrug+=free*.009f*Sin(q+.08f);
            p.far.shrug+=free*.008f*Sin(q+1.62f);
            p.near.angle+=free*(10*Sin(q-1.52f)+11*shift);
            p.far.angle+=free*(7*Sin(q-.43f)+12*listen);
            p.near.curl+=free*(-.12f+.075f*Sin(q-1.9f)+.091f*shift);
            p.far.curl+=free*(-.10f+.094f*Sin(q-.85f)-.065f*listen);
            p.near.reach+=free*(.015f*Sin(q-1.14f)-.012f*listen);
            p.far.reach+=free*(.018f*slow-.03f*shift);
            p.near.roll+=free*(-13+7*Sin(q-1.1f));
            p.far.roll+=free*(12+9*Sin(q-.37f));
            p.far.inward+=free*(-.085f+.08f*Sin(q-.1f));
            p.near.inward+=free*(.06f-.075f*Sin(q-1.62f));
            p.crest=free*6*Sin(q*.5f-1.2f);
            p.carry=free*4*Sin(q-1.75f);
            if(id is Paw or Answer or DoublePalm or Hammer)
                StrikeGesture(ref p,id,t);
            if(id is Cover or LowCover or Duck or GuardImpact){
                float settle=Beat(t,.19f,.36f,.82f);
                p.far.up+=.012f*settle;
                p.near.up-=.021f*settle;
                p.near.angle-=9*settle;
                p.far.shrug+=.009f*settle;p.nod+=3.5f*settle;
                p.cant-=3*settle;p.look+=3*settle;
                if(id!=Duck){
                    p.near.curl-=.14f*settle;
                    p.far.curl+=.10f*settle;
                    p.far.roll+=14*settle;
                    if(id==LowCover)
                    {
                        // In a crouch the cheek comes forward into the near hand.
                        float guard=Arc(t,.016f,.198f,.716f,.971f);
                        p.near.reach+=.054f*guard;
                        p.near.side-=.024f*guard;
                        p.near.angle+=6*guard;
                    }
                    else p.near.reach-=.026f*settle;
                }
            }
            if(id is StepIn or StepOut){
                float stride=Sin(t*2*PI);
                p.tilt-=3.5f*stride;p.nod+=2.7f*Sin(PI*4*t);
                p.far.angle+=11*stride;
                p.near.angle-=12*stride;
                p.near.curl+=.11f*stride;
                p.far.curl-=.11f*stride;
                p.cant+=2.5f*stride;
                p.bank+=2*stride;
                p.crest+=13*stride;
                p.spin+=4.8f*stride;
                if(id==StepOut)
                {
                    // Lift the front panels as the leading knee folds back.
                    float draw=Beat(t,.433f,.715f,.95f);
                    p.cloth+=5.6f*draw;
                    p.flare+=3.5f*draw;
                }
            }
            if(id is AirPaw or AirKick or ShinTap or FinKick){
                float hit=Info(id).accent/Info(id).duration;
                float push=Beat(t,hit*.3f,hit,.79f);
                float catchUp=Beat(t,hit*.7f,hit+.135f,.94f);
                p.nod-=4.8f*push;p.cant+=6*catchUp;
                p.tilt+=10*push-6*catchUp;
                p.near.angle+=24*catchUp;p.near.fan+=.6f*push;
                p.far.angle+=26*push-17*catchUp;
                p.far.curl-=.26f*push;
                p.near.up+=.094f*push;
                p.far.up+=.057f*catchUp;
                p.drag+=8*push-13*catchUp;
                p.crest+=15*push-17*catchUp;
                if(id is AirPaw or AirKick){
                    float pushOff=Beat(t,.067f,.179f,.308f);
                    float fold=Beat(t,.13f,.262f,.436f);
                    float land=Beat(t,.823f,.916f,1);
                    float tuck=Beat(t,.53f,.675f,.823f);
                    p.dip+=-.053f*pushOff+.027f*fold-.065f*Beat(t,.641f,.815f,.903f);
                    p.lead.up+=.063f*fold-.024f*tuck;
                    if(id==AirKick)
                        p.lead.up-=.043f*Beat(t,.247f,.35f,.437f);
                    p.lead.pitch+=17*fold+11*tuck;
                    p.back.reach-=(id==AirKick?.047f:.105f)*fold+.063f*tuck;
                    p.back.up+=.03f*fold+.046f*tuck;
                    p.back.pitch+=13*fold+18*tuck;
                    p.open+=12*pushOff-10*fold+8*tuck-11*land;
                    p.tail+=12*fold+13*tuck-8*land;
                    p.flare+=5*tuck+11*Beat(t,.7f,.818f,.95f);
                    p.hair+=-6*pushOff+11*land;
                    p.lean-=8*pushOff+4*fold-9*tuck;
                    p.nod+=-8*pushOff+6*tuck;
                    p.near.side-=.057f*tuck;
                    p.near.reach+=.137f*tuck;
                    p.far.angle+=21*fold-33*tuck;
                    p.far.roll+=16*tuck;
                    p.near.fan+=.61f*tuck;
                    p.spin-=8*catchUp;
                    p.brow=.21f*push;
                }
            }
            if(id is Stagger or GuardImpact or Down or Recover){
                float recoil=id==Stagger?Beat(t,.04f,.27f,.74f):
                    id==GuardImpact?Beat(t,.19f,.34f,.72f):SmoothStep(0,1,id==Down?t:1-t);
                p.far.fan+=.3f*recoil;
                p.near.roll-=8*recoil;
                p.far.angle+=10*recoil;
                p.crest-=12*recoil;
                p.brow=.43f*recoil;
                if(id==Stagger){p.near.up+=.06f*recoil;p.near.curl-=.19f*recoil;}
            }
            if(id==Proud){
                float h=Arc(t,.19f,.32f,.74f,.91f);
                p.far.angle+=12*h*Sin(6*PI*t);
                p.far.roll+=23*h*Sin(4*PI*t);
                p.far.curl-=.71f*h*Beat(t,.42f,.56f,.73f);
                p.near.shrug+=.009f*h;
            }
            HandLife(ref p.near,clock,0);
            HandLife(ref p.far,clock,1.67f);
        }
        static void HandLife(ref HandGoal hand,float clock,float offset)
        {
            float s=clock*PI-offset;
            float loose=1-Ease(hand.curl,.51f,.93f);
            hand.fingers+=loose*new Vector4(-.077f+.056f*Sin(s),-.008f+.049f*Sin(s-.43f),
                .057f+.036f*Sin(s-.85f),.103f+.048f*Sin(s-1.18f));
            hand.fan+=loose*(.29f+.10f*Sin(s-.88f));
            hand.oppose+=loose*(.046f*Sin(s-1.46f)-.043f);
            hand.tip+=loose*(.055f+.034f*Cos(s+.33f));
        }

        static void StrikeGesture(ref FishPose p,MotionId id,float t)
        {
            var beat=Info(id);
            float hit=beat.accent/beat.duration;
            bool heavy=id==Hammer,push=id==DoublePalm, second=id==Answer;
            float wind=Beat(t,0,hit*.43f,hit);
            float snap=Beat(t,.04f,hit,.57f+.48f*hit);
            float recoil=Beat(t,hit,hit+.18f,.88f);
            float lag=Beat(t,hit+.08f,hit+.33f,1);
            float finish=Beat(t,.63f,.84f,1);
            float sense=second?-1:1;
            p.bank+=sense*(2*wind-3*snap);
            p.nod+=-2*wind+3*recoil-2*finish;
            p.look+=3*wind-5*snap+3*lag;
            p.tilt+=sense*(3*wind-4.3f*snap+2.8f*lag);
            p.shift+=sense*.015f*snap;
            p.dip+=.014f*recoil-.006f*finish;
            p.lean+=3.4f*recoil-2*finish;
            p.spin+=sense*(6*lag-4*recoil);
            p.carry+=sense*(7*wind-6*snap+8*lag);
            p.crest+=12*wind-14*recoil+6*finish;
            p.brow=.33f*snap;
            if(!heavy&&!push){
                ref HandGoal attack=ref (second?ref p.near:ref p.far);
                ref HandGoal guard=ref (second?ref p.far:ref p.near);
                // Closing the little finger precedes contact. The thumb locks last.
                float close=Arc(t,0,hit*.97f,hit+.138f,.86f);
                float roll=Beat(t,.0f,hit*.39f,hit*.98f)-Beat(t,.46f,.64f,.91f);
                attack.curl=Lerp(Min(attack.curl,.495f),1,close);
                attack.fingers+=new Vector4(-.12f,-.015f,.069f,.107f)*roll;
                attack.oppose-=.13f*roll;
                attack.angle-=13*wind+10*lag;
                // Pronate into contact. The reverse punch unrolls a little earlier.
                float turn=Beat(t,0,hit+.023f,second?.62f:.717f);
                attack.roll+=sense*(11*wind-22*snap-39*turn+4*recoil);
                attack.up+=.023f*wind-.026f*lag;
                attack.side+=sense*(.037f*wind+.047f*lag);
                guard.reach-=.018f*snap;
                guard.up+=.044f*recoil;
                guard.curl+=.1f*recoil;
                guard.angle+=13*recoil;
                p.pout+=.14f*recoil;
            }
            if(push){
                p.far.fan+=.66f*snap;
                p.near.fan+=.85f*snap;
                p.near.inward+=.18f*snap;
                p.far.roll+=19*snap;
                p.near.roll-=11*snap;
                p.near.angle+=9*recoil;
                p.far.up+=.035f*wind;
                p.far.angle+=11*lag;
            }
            if(heavy){
                p.near.up+=.028f*wind;
                p.far.angle-=14*recoil;
                p.far.roll-=21*snap;
                p.far.shrug+=.024f*wind;
                p.near.angle+=10*lag;
                p.cant-=7*recoil;
                p.blink=Max(p.blink,Beat(t,hit-.028f,hit+.04f,hit+.13f));
            }
        }
    }
}
