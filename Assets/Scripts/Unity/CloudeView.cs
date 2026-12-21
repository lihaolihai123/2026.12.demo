using System.Collections.Generic;
using Cd.Combat;
using UnityEngine;
using static Cd.Combat.FighterStateType;

namespace Cd.Duel
{
    internal sealed class CloudeView
    {
        readonly GameObject model;
        readonly Transform root, spine, hips;
        readonly Dictionary<string,AnimationClip> clips = new();
        readonly Transform[] bones;
        readonly Quaternion[] previousPose;
        Vector3 previousHips;
        float previousStep;
        MoveId lastMove;
        int lastFrame;

        public CloudeView(GameObject prefab, string playerName, RuntimeAnimatorController sharedAnimations = null)
        {
            root=new GameObject(playerName).transform;
            model=Object.Instantiate(prefab,root);
            var animator=model.GetComponentInChildren<Animator>();
            if (!animator) throw new System.InvalidOperationException($"Character prefab '{prefab.name}' has no Animator.");
            var controller=animator.runtimeAnimatorController ? animator.runtimeAnimatorController : sharedAnimations;
            if (!controller) throw new System.InvalidOperationException($"Character prefab '{prefab.name}' has no animation controller or shared controller.");
            animator.runtimeAnimatorController=controller;
            foreach (var clip in controller.animationClips) clips[clip.name]=clip;
            // Sample the authored clips directly. Animator transitions must not advance during hit stop.
            animator.enabled=false;
            foreach (var t in model.GetComponentsInChildren<Transform>())
            {
                if (t.name=="Spine") spine=t;
                if (t.name=="Hips") hips=t;
            }
            if (!spine || !hips)
                throw new System.InvalidOperationException($"Character prefab '{prefab.name}' must contain Spine and Hips bones for the shared combat rig.");
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                skin.updateWhenOffscreen=true;
            bones=hips.GetComponentsInChildren<Transform>();
            previousPose=new Quaternion[bones.Length];
        }

        public void Apply(FighterSnapshot f,FighterSnapshot opponent,float finish)
        {
            int frame=Mathf.Max(0,f.ActionFrame-1);
            string clip="Ready";
            float sample=frame%120, step=0, lean=0, fall=0;
            switch(f.State)
            {
                case Move:
                    clip=f.Direction==f.Facing?"Advance":"Retreat";
                    sample=frame%46;
                    break;
                case Guard:
                    clip="Guard"; sample=Mathf.Min(23,frame*3); break;
                case Crouch:
                    clip="Crouch"; sample=Mathf.Min(30,frame*3); break;
                case Jump:
                    clip="Jump"; sample=frame/51f*72; break;
                case Attack:
                    var m=Strike.Get(f.Move);
                    clip=m.Clip;
                    sample=frame;
                    float room=Mathf.Max(0,Mathf.Abs((float)(f.X-opponent.X))-.71f);
                    float t=frame<m.Last?Mathf.InverseLerp(0,m.First-1,frame):Mathf.InverseLerp(m.Frames,m.Last,frame);
                    step=Mathf.SmoothStep(0,Mathf.Min(room,(float)m.Step),t);
                    break;
                case HitStun:
                    // The imported Cloude set has no dedicated Hit clip; hold Ready and
                    // animate the spine recoil over the simulator's 12-frame hit state.
                    sample=0; lean=38*Mathf.Pow(1-Mathf.Clamp01(frame/11f),2); break;
                case Breakthrough:
                    clip="Guard"; sample=19; break;
                case Dead:
                    clip="Crouch"; sample=26*Mathf.Clamp01(finish*4);
                    fall=Mathf.SmoothStep(0,1,finish*1.8f); lean=12; break;
            }
            // Blend only the wind-up. Use the exact authored pose on every contact frame.
            float weight=1;
            if (f.State==Attack)
            {
                if (lastMove!=f.Move || frame<lastFrame)
                {
                    for(int i=0;i<bones.Length;i++) previousPose[i]=bones[i].localRotation;
                    previousHips=hips.localPosition;
                    previousStep=model.transform.localPosition.z;
                }
                weight=Mathf.Clamp01(.2f+1.5f*frame/(Strike.Get(f.Move).First-1));
            }
            lastMove=f.Move;
            lastFrame=frame;
            clips[clip].SampleAnimation(model,sample/60f);
            if (weight<1)
            {
                for(int i=0;i<bones.Length;i++)
                    bones[i].localRotation=Quaternion.Slerp(previousPose[i],bones[i].localRotation,weight);
                hips.localPosition=Vector3.Lerp(previousHips,hips.localPosition,weight);
                step=Mathf.Lerp(previousStep,step,weight);
            }
            if(lean>0) spine.rotation=Quaternion.AngleAxis(-lean,root.right)*spine.rotation;
            float y=(float)f.Y;
            if(f.State==Jump) y-=Mathf.Max(0,hips.localPosition.y-.93f);
            root.SetPositionAndRotation(new Vector3((float)f.X,y+.16f*fall,0),
                Quaternion.Euler(0,95*f.Facing,0)*Quaternion.Euler(-87*fall,0,0));
            model.transform.localPosition=new Vector3(0,0,step);
        }
    }
}
