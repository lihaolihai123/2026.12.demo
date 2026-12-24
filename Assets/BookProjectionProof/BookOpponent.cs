using System;
using BigFish.Motion;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using static UnityEngine.Mathf;

namespace BookProjectionLab {
    // Sample the production rig in metres. Only the baked draw uses the V2 Z-up basis.
    public sealed class BookOpponent : IDisposable {
        readonly GameObject root;
        readonly BigFishRig rig;
        readonly SkinnedMeshRenderer skin;
        readonly Material paint;
        readonly MaterialPropertyBlock[] parts;
        readonly Mesh mesh;
        int sampled = -1;
        static readonly int Observer = Shader.PropertyToID("_Observer");
        static readonly int Seal = Shader.PropertyToID("_Seal");

        public BookOpponent(GameObject prefab, Shader shader) {
            if (!prefab || !shader) throw new ArgumentException("Missing book opponent prefab or shader");
            root = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            root.hideFlags = HideFlags.HideAndDontSave;
            try {
                foreach (var item in root.GetComponentsInChildren<Behaviour>(true)) item.enabled = false;
                skin = root.GetComponentInChildren<SkinnedMeshRenderer>();
                skin.forceRenderingOff = true;
                rig = new BigFishRig(root.transform);
                mesh = new Mesh { name="BigFish in the fold", indexFormat=skin.sharedMesh.indexFormat, hideFlags=HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                paint = new Material(shader) { hideFlags=HideFlags.HideAndDontSave };
                var originals = skin.sharedMaterials;
                parts = new MaterialPropertyBlock[Math.Min(originals.Length,skin.sharedMesh.subMeshCount)];
                string[] textures = {"_BaseMap","_MRO","_Mask","_Silk","_Fiber","_NormalGL"};
                string[] vectors = {"_Tint","_Shade","_Packed","_Style","_Extra"};
                for (int i=0;i<parts.Length;i++) {
                    var m = originals[i];
                    if (!m || !m.HasProperty("_Mode") || m.GetFloat("_Mode")<0) continue;
                    var block = parts[i] = new MaterialPropertyBlock();
                    block.SetFloat("_Mode",m.GetFloat("_Mode"));
                    foreach (var key in textures) {
                        if (!m.HasProperty(key)) continue;
                        var tex = m.GetTexture(key);
                        if (tex) block.SetTexture(key,tex);
                    }
                    foreach (var key in vectors) if (m.HasProperty(key)) block.SetVector(key,m.GetVector(key));
                }
            } catch { Dispose(); throw; }
        }
        static float Rise(int frame, int start, int end) => SmoothStep(0,1,InverseLerp(start,end,frame));

        static FishPose React(int f, float guard) {
            float time = (f-203)/30f;
            var p = Choreography.Read(MotionId.Breathe,0,time);
            float recoil = Rise(f,203,214)*(1-Rise(f,214,240));
            float a = Sin(time*4.7f), b = Sin(time*5.9f+.6f);
            float close = Rise(f,325,343);
            p.forward = -.025f-.035f*recoil;
            p.dip = .069f+.033f*recoil+.067f*close;
            p.shift = .02f*a;
            p.pelvis = -8+5*b;
            p.bank = 4*a;
            p.lean = -9-9*recoil+15*guard;
            p.open = 10+8*a-19*guard;
            p.tilt = 4*b-4*recoil;
            p.nod = -16-8*recoil+4*b+24*guard;
            p.look = -11+13*a;
            p.cant = -6*b;
            p.tail = 17+11*a;
            p.sway = -6*b;
            p.cloth = 10+7*b+6*recoil;
            p.flare = 7+6*recoil;
            p.hair = 14+6*a+9*recoil;
            p.blink = Max(close,1-Abs(f-215)/2.5f);
            p.mouth = .46f+.24f*recoil+.12f*b;
            p.brow = .66f;
            p.near = new HandGoal(.19f,.36f+.06f*a,-.49f,58+8*b,.16f,.68f,.72f,.018f,.04f,-.5f) { fan=.94f,roll=-18 }
                .To(new HandGoal(.36f,.28f,-.17f,75,.46f,.74f,.64f,.03f,.045f,.34f),guard);
            p.far = new HandGoal(.15f,.30f-.05f*b,.56f,49-10*a,.23f,.66f,.76f,.015f,.035f,.62f) { fan=.86f,roll=17 }
                .To(new HandGoal(.29f,.33f,.20f,66,.56f,.65f,.75f,.02f,.038f,-.43f),guard);
            p.lead = new FootGoal(.145f,.035f+.017f*b,.21f,9,5)
                .To(new FootGoal(.083f,.13f,.13f,19,9),guard);
            p.back = new FootGoal(-.189f,.123f+.06f*a,.20f,26,12)
                .To(new FootGoal(-.23f,.195f,.10f,34,7),guard);
            return p;
        }
        public void Append(CommandBuffer cmd, int frame, Matrix4x4[] points, Matrix4x4 view) {
            if (frame<203 || (frame>267 && frame<301) || frame>347) return;
            bool canyon = frame>=301 && frame<=327;
            float guard = .35f*Rise(frame,301,323)+.65f*Rise(frame,328,342);
            if (sampled!=frame) {
                rig.Apply(React(frame,guard),1);
                skin.BakeMesh(mesh,false);
                sampled=frame;
            }
            // Enemy looks into the spread towards the caster (+Y in the take).
            Matrix4x4 anchor = canyon ? Matrix4x4.Translate(new Vector3(160,-.6f,.04f)) : points[9];
            float scale = canyon ? 1.2f : .018f;
            var basis = Matrix4x4.identity;
            basis.m11=basis.m22=0;
            basis.m12=basis.m21=basis.m00=scale;
            float lift = .048f+.038f*Sin((frame-203)*.15f)+.07f*guard;
            var placement = Matrix4x4.TRS(new Vector3(0,rig.SoleOffset+lift,0),
                Quaternion.Euler(0,174+9*Sin((frame-206)*.105f),0),Vector3.one);
            // BakeMesh already accounts for the FBX scale. Reapply only the local axes and offset.
            var model = anchor*basis*placement*Matrix4x4.TRS(skin.transform.position,skin.transform.rotation,Vector3.one);
            var eye = view.inverse.GetColumn(3);
            for (int i=0;i<parts.Length;i++) {
                var block = parts[i];
                if (block==null) continue;
                block.SetVector(Observer,eye);
                block.SetFloat(Seal,guard);
                cmd.DrawMesh(mesh,model,paint,i,0,block);
            }
        }
        static void Release(Object item) {
            if (!item) return;
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
        public void Dispose() {
            Release(mesh);
            Release(paint);
            Release(root);
        }
    }
}
