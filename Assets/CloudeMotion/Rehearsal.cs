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
            public float sourceStart;
        }
        public static readonly Cue[] Sequence;
        public static readonly float Duration;
        static Rehearsal()
        {
            int frame=0;
            float x=-.20f;
            bool reversed=false;
            var list=new System.Collections.Generic.List<Cue>();
            void Add(MotionId id,bool link=false,int frames=0)
            {
                if(frames==0)frames=RoundToInt(Choreography.Info(id).duration*60);
                var prior=default(Cue);
                if(link){
                    int i=list.Count-1;
                    prior=list[i];
                    // Carry the last six frames of follow-through into the
                    // next action. A combo never visits idle in the middle.
                    float cut=Choreography.Info(prior.action).accent+.1f;
                    frame-=RoundToInt((prior.length-cut)*60);
                    prior.length=cut; prior.linkOut=true;
                    list[i]=prior;
                }
                float distance=Choreography.Stride(id);
                float travel=reversed?-distance:distance;
                list.Add(new Cue{action=id,start=frame/60f,length=frames/60f,x=x,travel=travel,
                    reversed=reversed,linkIn=link,linkOut=false,source=prior.action,sourceStart=prior.length});
                frame+=frames; x+=travel;
                if(id==Pivot)reversed=!reversed;
            }
            void Rest(int frames)=>Add(Breathe,false,frames);
            Rest(96); Add(StepIn); Rest(9); Add(Jab); Rest(18);
            Add(Jab); Add(Cross,true); Add(Elbow,true); Rest(32); Add(StepOut);
            Rest(12); Add(Parry); Add(Palm,true); Rest(22); Add(Cover);
            Add(GuardImpact,true); Rest(13); Add(Duck); Add(LowCover); Rest(19);
            Add(Stagger); Rest(14); Add(Down); Add(Recover); Rest(54);
            Add(Pivot); Rest(17); Add(StepIn); Rest(14); Add(LowKick);
            Rest(20); Add(SideKick); Rest(30); Add(StepOut); Rest(10);
            Add(Rush); Rest(9); Add(Retreat); Rest(21); Add(Lunge);
            Rest(17); Add(Retreat); Rest(24); Add(Pivot); Rest(17);
            Add(Hop); Rest(25); Add(AirPalm); Rest(24); Add(AirKick);
            Rest(32); Add(Jab); Add(Cross,true); Add(Palm,true); Rest(23);
            Add(Sweep); Rest(18); Add(Spin); Rest(33); Add(Rise);
            Rest(45); Add(GuardImpact); Rest(9); Add(Down); Add(Recover);
            Rest(36); Add(Salute);
            Rest(36*60-frame);
            Duration=frame/60f; Sequence=list.ToArray();
        }

        public static Cue At(float t)
        {
            for(int i=Sequence.Length-1;i>=0;i--)if(t>=Sequence[i].start)return Sequence[i];
            return Sequence[0];
        }

        public static CloudePose Pose(Cue cue,float phase,float clock)
        {
            float seconds=phase*cue.length;
            float t=cue.linkOut?seconds/Choreography.Info(cue.action).duration:phase;
            var b=Choreography.Read(cue.action,t,clock);
            b.reversed=cue.reversed;
            if(!cue.linkIn||seconds>=.094f)return b;
            var a=Choreography.Read(cue.source,(cue.sourceStart+seconds)/Choreography.Info(cue.source).duration,clock);
            a.reversed=cue.reversed;
            return CloudePose.Blend(a,b,SmoothStep(0,1,seconds/.094f));
        }

        public static Vector2 Travel(Cue cue,float t)
        {
            float progress=Choreography.Advance(cue.action,t);
            return new Vector2(cue.x+cue.travel*progress,Choreography.FlightHeight(cue.action,t));
        }
    }
}
