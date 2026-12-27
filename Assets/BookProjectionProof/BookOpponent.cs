using System;
using System.Collections.Generic;
using BigFish.Motion;
using Cloud = Cloude.Motion;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using static UnityEngine.Mathf;

namespace BookProjectionLab {
    // Sample the production rig in metres. Only the baked draw uses the V2 Z-up basis.
    public sealed class BookOpponent : IDisposable {
        sealed class Layer {
            public SkinnedMeshRenderer skin;
            public Mesh mesh;
            public MaterialPropertyBlock[] parts;
        }
        readonly GameObject root;
        readonly BigFishRig fish;
        readonly Cloud.CloudeRig cloude;
        readonly Layer[] layers;
        readonly Material paint;
        int sampled = -1;
        static readonly int Observer = Shader.PropertyToID("_Observer");
        static readonly int Seal = Shader.PropertyToID("_Seal");
        static readonly string[] Textures = {"_BaseMap","_MRO","_Mask","_Silk","_Fiber","_NormalGL"};
        static readonly string[] Vectors = {"_Tint","_Shade","_Packed","_Style","_Extra","_Red","_Green","_Blue"};

        static MaterialPropertyBlock CopySurface(Material m) {
            if (!m.HasProperty("_Mode") || m.GetFloat("_Mode")<0) return null;
            var block = new MaterialPropertyBlock();
            block.SetFloat("_Mode",m.GetFloat("_Mode"));
            foreach (var key in Textures) {
                if (!m.HasProperty(key)) continue;
                var tex = m.GetTexture(key);
                if (tex) block.SetTexture(key,tex);
            }
            foreach (var key in Vectors) if (m.HasProperty(key)) block.SetVector(key,m.GetVector(key));
            return block;
        }

        public BookOpponent(GameObject prefab, Shader shader) {
            if (!prefab || !shader) throw new ArgumentException("Missing book opponent prefab or shader");
            root = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            root.hideFlags = HideFlags.HideAndDontSave;
            try {
                foreach (var item in root.GetComponentsInChildren<Behaviour>(true)) item.enabled = false;
                if (prefab.name == "Cloude07") cloude = new Cloud.CloudeRig(root.transform);
                else if (prefab.name == "BigFish07") fish = new BigFishRig(root.transform);
                else throw new ArgumentException($"Unsupported book opponent: {prefab.name}");
                paint = new Material(shader) { hideFlags=HideFlags.HideAndDontSave };
                // Cloude07 splits the face, hair and clothing over 24 skins sharing one rig.
                var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                layers = new Layer[skins.Length];
                var blocks = new Dictionary<Material, MaterialPropertyBlock>();
                for (int j=0;j<skins.Length;j++) {
                    var skin = skins[j];
                    skin.forceRenderingOff = true;
                    skin.updateWhenOffscreen = false;
                    if (!skin.sharedMesh) throw new ArgumentException($"Missing book opponent mesh: {skin.name}");
                    var layer = layers[j] = new Layer { skin=skin };
                    layer.mesh = new Mesh { name=skin.name+" in the fold", indexFormat=skin.sharedMesh.indexFormat, hideFlags=HideFlags.HideAndDontSave };
                    layer.mesh.MarkDynamic();
                    var originals = skin.sharedMaterials;
                    layer.parts = new MaterialPropertyBlock[Math.Min(originals.Length,skin.sharedMesh.subMeshCount)];
                    for (int i=0;i<layer.parts.Length;i++) {
                        var m = originals[i];
                        if (!m) continue;
                        if (!blocks.TryGetValue(m,out var block)) block = blocks[m] = CopySurface(m);
                        layer.parts[i] = block;
                    }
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
        static Cloud.CloudePose CloudeReaction(int f, float guard) {
            float time = (f-203)/30f;
            float a = Sin(time*4.7f), b = Sin(time*5.9f+.6f);
            // Hold the airborne part of her stagger, then shield her face as the covers close.
            float phase = .04f+.186f*Rise(f,203,214)+.104f*Rise(f,214,240);
            var p = Cloud.Choreography.Read(Cloud.MotionId.Stagger,phase,time);
            p.look = -8+11*a;
            p.nod = -12+5*b;
            p.bank += 4*a;
            p.near = new Cloud.HandGoal(.16f,.27f+.06f*a,-.43f,49,.17f,.69f,.8f) { fan=.94f,roll=-18 };
            p.far = new Cloud.HandGoal(.19f,.33f-.05f*b,.46f,58,.21f,.68f,.78f) { fan=.86f,roll=17 };
            p = Cloud.CloudePose.Blend(p,Cloud.Choreography.Read(Cloud.MotionId.Cover,.32f,time),guard);
            p.blink = Max(p.blink,Rise(f,325,343));
            p.lead.up = .04f+.017f*b+.09f*guard;
            p.back.up = .12f+.05f*a+.075f*guard;
            p.hair += 10+6*a;
            p.ribbons += 9+5*b;
            p.cloth += 8+6*b;
            return p;
        }
        public void Append(CommandBuffer cmd, int frame, Matrix4x4[] points, Matrix4x4 view) {
            if (frame<203 || (frame>267 && frame<301) || frame>347) return;
            bool canyon = frame>=301 && frame<=327;
            float guard = .35f*Rise(frame,301,323)+.65f*Rise(frame,328,342);
            if (sampled!=frame) {
                if (cloude != null) cloude.Apply(CloudeReaction(frame,guard),1);
                else fish.Apply(React(frame,guard),1);
                foreach (var layer in layers) layer.skin.BakeMesh(layer.mesh,false);
                sampled=frame;
            }
            // Enemy looks into the spread towards the caster (+Y in the take).
            Matrix4x4 anchor = canyon ? Matrix4x4.Translate(new Vector3(160,-.6f,.04f)) : points[9];
            float scale = canyon ? 1.2f : .018f;
            var basis = Matrix4x4.identity;
            basis.m11=basis.m22=0;
            basis.m12=basis.m21=basis.m00=scale;
            float lift = .048f+.038f*Sin((frame-203)*.15f)+.07f*guard;
            float sole = cloude != null ? cloude.SoleOffset : fish.SoleOffset;
            var placement = Matrix4x4.TRS(new Vector3(0,sole+lift,0),
                Quaternion.Euler(0,174+9*Sin((frame-206)*.105f),0),Vector3.one);
            // BakeMesh already accounts for the FBX scale. Reapply only the local axes and offset.
            var actor = anchor*basis*placement;
            paint.SetVector(Observer,view.inverse.GetColumn(3));
            paint.SetFloat(Seal,guard);
            foreach (var layer in layers) {
                var t = layer.skin.transform;
                var model = actor*Matrix4x4.TRS(t.position,t.rotation,Vector3.one);
                for (int i=0;i<layer.parts.Length;i++) {
                    var block = layer.parts[i];
                    if (block!=null) cmd.DrawMesh(layer.mesh,model,paint,i,0,block);
                }
            }
        }
        static void Release(Object item) {
            if (!item) return;
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
        public void Dispose() {
            if (layers!=null) foreach (var layer in layers) Release(layer?.mesh);
            Release(paint);
            Release(root);
        }
    }
}
