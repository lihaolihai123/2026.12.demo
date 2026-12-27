using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace InfiniteRice
{
    public sealed partial class RiceFinisher
    {
        [Header("Spatial foley")]
        [Range(0,1)] public float soundLevel=1;
        RiceStereo ears;

        void PrepareFoley(){
            if (!Application.isPlaying || ears) return;
            if (!FindAnyObjectByType<AudioListener>())
                Lens.gameObject.AddComponent<AudioListener>();
            var node=Child("近岸 · 双声道拟音",root);
            var source=node.gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.loop=true;
            source.spatialBlend=0;
            source.dopplerLevel=0;
            source.priority=20;
            ears=node.gameObject.AddComponent<RiceStereo>();
            try { ears.Bind(this,source); }
            catch (System.InvalidOperationException error){
                // Missing or unreadable clips must not interrupt battle playback.
                ears.enabled=false;
                Debug.LogWarning($"[InfiniteRice] {error.Message}",this);
            }
        }

        internal enum At { Path, Bowl, Cuff, Sleeve, Toe, Tail, Mouth, Tip, WhaleA, WhaleB, Stone }
        internal void Locate(At target,ref float pan,ref float distance){
            if(target==At.Path)return;
            V pos;
            float scale=1, follow=.86f;
            switch(target){
                case At.Bowl:
                    pos=pot.position;
                    scale=Max(1,pot.lossyScale.x);
                    if(!pot.gameObject.activeSelf)return;
                    break;
                case At.Tail:pos=Fluke;scale=2.3f;break;
                case At.Cuff:pos=rig.Point("手首.R");break;
                case At.Sleeve:pos=rig.Point("手首.L");break;
                case At.Toe:pos=rig.Point("足首.L");scale=2;break;
                case At.Tip:pos=Finger;break;
                case At.Mouth:pos=rig.MouthPoint;break;
                case At.WhaleA:
                case At.WhaleB:
                    Transform w=whales[target==At.WhaleA?0:1];
                    if(!w.gameObject.activeSelf)return;
                    pos=w.position;scale=Max(3,pot.lossyScale.x*2);follow=.77f;
                    break;
                default:pos=foundation.position;scale=7;follow=.58f;break;
            }
            var point=Lens.WorldToViewportPoint(pos);
            float x=point.z>.01f?Clamp(2*point.x-1,-1,1):pan;
            pan=Lerp(pan,x,follow);
            float range=V.Distance(Lens.transform.position,pos)/scale;
            distance*=Clamp(.52f+.48f*range,.45f,6);
        }
    }

    internal readonly struct RiceCueSound
    {
        internal readonly string clip;
        internal readonly RiceFinisher.At target;
        internal readonly float start,span,level,rate,x0,x1,d0,d1,fadeIn,fadeOut;
        internal RiceCueSound(string clip,float start,float span,float level,float rate,
            RiceFinisher.At target,float x0,float x1,float d0,float d1,float fadeIn=.01f,float fadeOut=.06f){
            this.clip=clip; this.start=start; this.span=span; this.level=level; this.rate=rate;
            this.target=target; this.x0=x0; this.x1=x1; this.d0=d0; this.d1=d1;
            this.fadeIn=fadeIn; this.fadeOut=fadeOut;
        }
    }
}
