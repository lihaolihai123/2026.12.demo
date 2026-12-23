using UnityEngine;
namespace Cloude.Motion
{
    // Scene-only viewer. An independent host can construct CloudeRig directly.
    [DisallowMultipleComponent]
    public sealed class CloudePreview : MonoBehaviour
    {
        public Transform actor;
        public Camera lens;
        public Renderer footShadow;
        Transform heelL,heelR,hips,head;
        MaterialPropertyBlock block;
        public bool sequence=true;
        public MotionId solo=MotionId.Breathe;
        public bool faceLeft;
        public bool paused;
        [Range(.05f,1.5f)] public float speed=1f;
        [Range(0,1)] public float progress;
        [Range(-180,180)] public float orbit;
        [Range(.75f,1.5f)] public float viewSize=1;
        CloudeRig rig;
        float time;
        MotionId previous;
        bool wasSequence;
        Vector3 original;
        Quaternion rotation;
        public MotionId Current {get;private set;}
        public float Phase {get;private set;}
        public float Length => sequence ? Rehearsal.Duration : solo==MotionId.Pivot ? 4 : Choreography.Info(solo).duration;

        public void Prepare()
        {
            if(rig!=null)return;
            original=actor.localPosition;rotation=actor.localRotation;
            rig=new CloudeRig(actor);
            foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true;
            foreach(var bone in actor.GetComponentsInChildren<Transform>(true)){
                if(bone.name=="グルーブ")hips=bone;
                if(bone.name=="頭")head=bone;
                if(bone.name=="足先EX.L")heelL=bone;
                if(bone.name=="足先EX.R")heelR=bone;
            }
            block=new MaterialPropertyBlock();
            previous=solo;wasSequence=sequence;
        }
        void OnEnable(){Prepare();time=progress*Length;Seek(time);}
        void OnDisable()
        {
            if(rig==null)return;
            rig.Restore();actor.SetLocalPositionAndRotation(original,rotation);
            rig=null;
        }
        void Update()
        {
            if(solo!=previous||sequence!=wasSequence){previous=solo;wasSequence=sequence;time=progress=0;}
            time=paused?progress*Length:Mathf.Repeat(time+Time.deltaTime*speed,Length);
            Seek(time);
        }
        // A single turn finishes on the other side. Leave time to settle and
        // show the reverse step on the second beat of the same idle cycle.
        Rehearsal.Cue Single(float seconds)
        {
            if(solo!=MotionId.Pivot){
                float travel=Choreography.Stride(solo);
                return new Rehearsal.Cue{action=solo,length=Length,x=-travel*.5f,travel=travel};
            }
            float mid=.5f*Length;
            bool other=seconds>=mid;
            float start=other?mid:0;
            float turn=Choreography.Info(solo).duration;
            if(seconds<start+turn)
                return new Rehearsal.Cue{action=solo,start=start,length=turn,reversed=other};
            return new Rehearsal.Cue{action=MotionId.Breathe,start=start+turn,length=mid-turn,reversed=!other};
        }
        public void Seek(float seconds)
        {
            Prepare();
            time=Mathf.Clamp(seconds,0,Length);progress=time/Length;
            var c=sequence?Rehearsal.At(time):Single(time);
            float u=Mathf.Clamp01((time-c.start)/c.length);
            Phase=u; Current=c.action;
            var move=Rehearsal.Travel(c,u);
            int sign=faceLeft?-1:1;
            actor.SetLocalPositionAndRotation(new Vector3(sign*move.x,move.y+rig.SoleOffset,0),
                Quaternion.Euler(0,orbit-90*sign,0));
            var pose=Rehearsal.Pose(c,u,time);
            rig.Apply(pose,sign);
            if(footShadow && heelL && heelR)
            {
                block.SetVector("_Left",heelL.position);
                block.SetVector("_Right",heelR.position);
                block.SetVector("_Back",new Vector4(hips.position.x,hips.position.z,head.position.x,head.position.z));
                block.SetFloat("_Grounded",pose.contact*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,.17f,hips.position.y)));
                footShadow.SetPropertyBlock(block);
            }
            if(!lens)return;
            // Let the frame open just before toe release. The ballistic root
            // still leaves and meets the floor at full speed.
            float peak=Choreography.FlightHeight(Current,.485f);
            float lift=peak*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.051f,.40f,u))
                      *Mathf.SmoothStep(0,1,Mathf.InverseLerp(.944f,.57f,u));
            float half=(1.123f+.305f*lift)*viewSize;
            var pos=lens.transform.position;
            pos.y=1.265f+.38f*lift;
            lens.transform.position=pos;
            lens.fieldOfView=2*Mathf.Atan2(half,-pos.z)*Mathf.Rad2Deg;
        }
    }
}
