using UnityEngine;
using static UnityEngine.Mathf;
using static BigFish.Motion.MotionId;
namespace BigFish.Motion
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
            Rest(2.2f);Add(Pivot);Rest(.48f);Add(Hop);Rest(.39f);Add(Pivot);Rest(.66f);
            Add(StepIn,.286f); Add(StepIn,.286f);Rest(.26f);
            Add(StepOut,-.286f); Add(StepOut,-.286f); Rest(.33f);
            Add(Cover); Add(Duck); Add(LowCover); Rest(.32f);
            Add(Hop); Rest(.58f);
            Add(Paw); Rest(.23f); Add(Paw); Add(Answer,link:true); Add(DoublePalm,link:true); Rest(.45f);
            Add(Paw);Add(Answer,link:true);Add(Hammer,link:true);Rest(.43f);
            Add(ShinTap); Rest(.27f); Add(FinKick);Rest(.77f);
            Add(Rush,.69f); Add(Retreat,-.69f);Rest(.23f);
            Add(HeadRush,.69f); Add(Retreat,-.69f);Rest(.39f);
            Add(Breach);Rest(.77f);Add(TailSweep);Rest(.52f);Add(Pivot);Rest(.34f);Add(Breach);Rest(.46f);Add(Pivot);Rest(.45f);
            Add(AirPaw); Rest(.36f); Add(AirKick); Rest(.42f);
            Add(GuardImpact);Rest(.15f);Add(Stagger);Add(Down);Add(Recover);Rest(.47f);
            Add(Proud);Rest(36-t);
            Duration=t;Sequence=list.ToArray();
        }

        public static Cue At(float t)
        {
            for(int i=Sequence.Length-1;i>=0;i--)if(t>=Sequence[i].start)return Sequence[i];
            return Sequence[0];
        }

        // Only the demonstration overlaps these cues. A game can choose its
        // own blend or use Sample directly with an external, retimed phase.
        public static FishPose Pose(Cue cue,float phase,float clock)
        {
            var b=Choreography.Read(cue.action,phase*(cue.linkOut?.59f:1),clock);
            b.reversed=cue.reversed;
            if(!cue.linkIn)return b;
            float alpha=Clamp01(phase*cue.length/.062f);
            if(alpha>=1)return b;
            var a=Choreography.Read(cue.source,.59f+.23f*alpha,clock);
            a.reversed=cue.reversed;
            return FishPose.Blend(a,b,SmoothStep(0,1,alpha));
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
