using UnityEngine;
using static UnityEngine.Mathf;
using static Cloude.Motion.MotionId;
namespace Cloude.Motion
{
    // This lives entirely in the rehearsal. The player does not depend on this
    // sequence, its demo travel or its camera. Distances here are illustrative.
    public static class Rehearsal
    {
        public struct Cue
        {
            public MotionId action;
            public float start, length, x, travel;
            public bool linkIn, linkOut, reversed;
            public MotionId source;
        }
        public static readonly Cue[] Sequence;
        public static readonly float Duration;
        static Rehearsal()
        {
            float t=0,x=-.20f;
            bool reversed=false;
            var list=new System.Collections.Generic.List<Cue>();
            void Add(MotionId id,float travel=0,float duration=0,bool link=false)
            {
                float len=duration>0?duration:Choreography.Info(id).duration;
                var prior=default(Cue);
                if(link){
                    prior=list[list.Count-1];
                    t-=prior.length*.41f;
                    prior.length*=.59f;
                    prior.linkOut=true;
                    list[list.Count-1]=prior;
                }
                list.Add(new Cue{action=id,start=t,length=len,x=x,travel=reversed?-travel:travel,reversed=reversed,
                                 linkIn=link,source=prior.action});
                t+=len;x+=reversed?-travel:travel;
                if(id==Pivot)reversed=!reversed;
            }
            void Rest(float seconds)=>Add(Breathe,0,seconds);
            Rest(2.14f); Add(Pivot); Rest(.42f); Add(Hop); Rest(.45f); Add(Pivot); Rest(.53f);
            Add(StepIn,.255f); Add(StepIn,.255f); Rest(.28f);
            Add(StepOut,-.255f); Add(StepOut,-.255f); Rest(.38f);
            Add(Rush,.54f); Add(Retreat,-.54f); Rest(.43f);
            Add(Cover); Add(Parry); Rest(.32f); Add(Duck); Add(LowCover); Rest(.43f);
            Add(Jab); Rest(.39f); Add(Jab); Add(Cross,link:true); Add(Palm,link:true); Rest(.65f);
            Add(Jab); Add(Elbow,link:true); Rest(.38f); Add(Lunge); Rest(.55f);
            Add(LowKick); Rest(.38f); Add(SideKick); Rest(.43f); Add(Sweep); Rest(.55f);
            Add(Rise); Rest(.53f); Add(Spin); Rest(.56f); Add(Pivot); Rest(.37f);
            Add(Parry); Add(Cross); Rest(.54f); Add(Pivot); Rest(.46f);
            Add(Hop); Rest(.47f); Add(AirPalm); Rest(.45f); Add(AirKick); Rest(.56f);
            Add(GuardImpact); Rest(.14f); Add(Stagger); Add(Down); Add(Recover); Rest(.6f);
            Add(Salute); Rest(36-t);
            Duration=t;Sequence=list.ToArray();
        }

        public static Cue At(float t)
        {
            for(int i=Sequence.Length-1;i>=0;i--)if(t>=Sequence[i].start)return Sequence[i];
            return Sequence[0];
        }

        // Only the demonstration overlaps these cues. A game can choose its
        // own blend or use Sample directly with an external, retimed phase.
        public static CloudePose Pose(Cue cue,float phase,float clock)
        {
            var b=Choreography.Read(cue.action,phase*(cue.linkOut?.59f:1),clock);
            b.reversed=cue.reversed;
            if(!cue.linkIn)return b;
            float alpha=Clamp01(phase*cue.length/.062f);
            if(alpha>=1)return b;
            var a=Choreography.Read(cue.source,.59f+.23f*alpha,clock);
            a.reversed=cue.reversed;
            return CloudePose.Blend(a,b,SmoothStep(0,1,alpha));
        }

        public static Vector2 Travel(Cue cue,float t)
        {
            float progress=SmoothStep(0,1,InverseLerp(.095f,.85f,t));
            if(cue.action is StepIn or StepOut)
                progress=.5f*(SmoothStep(0,1,2*t)+SmoothStep(0,1,2*t-1));
            return new Vector2(cue.x+cue.travel*progress,Choreography.FlightHeight(cue.action,t));
        }
    }
}
