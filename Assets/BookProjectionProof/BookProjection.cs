// Desktop URP proof. Capture once after movement, outside the render loop.
// Use the battle camera as input. No scene names or per-arena components required.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UObject = UnityEngine.Object;

namespace BookProjectionLab
{
    public sealed class BookProjection : IDisposable
    {
        public RenderTexture View { get; private set; }
        public RenderTexture Range { get; private set; }
        public RenderTexture Ink { get; private set; }
        public Matrix4x4 SourceVP {get;private set;}
        public Matrix4x4 SourceView {get;private set;}
        public int DrawCount { get; private set; }
        public int PartCount { get; private set; }
        public Transform Source { get; private set; }
        readonly Material mat;
        readonly int width, height;
        public BookProjection(Shader shader, int width=1600, int height=900)
        {
            if (!shader || !shader.isSupported) throw new NotSupportedException("Projection shader unavailable");
            this.width = width; this.height = height;
            mat = new Material(shader) {hideFlags=HideFlags.HideAndDontSave};
            View=Surface("Source",24,RenderTextureFormat.ARGB32);
            Ink=Surface("Page",0,RenderTextureFormat.ARGB32);
            Range=Surface("Depth proxy",24,RenderTextureFormat.RHalf);
        }
        RenderTexture Surface(string name,int bits,RenderTextureFormat fmt) {
            var t=new RenderTexture(width,height,bits,fmt) {name=name,wrapMode=TextureWrapMode.Clamp,
                useMipMap=name!="Depth proxy",autoGenerateMips=true,
                filterMode=name=="Depth proxy"?FilterMode.Bilinear:FilterMode.Trilinear,hideFlags=HideFlags.HideAndDontSave};
            t.Create();return t;
        }
        // For the existing arenas: select the only substantial static-mesh root.
        // Ambiguity fails closed. Multi-root stages should pass a specific environment root.
        public static Transform Discover(Camera battle)
        {
            var roots=battle.gameObject.scene.GetRootGameObjects();
            Transform pick=null;
            foreach(var g in roots)
                foreach(var marker in g.GetComponentsInChildren<BookEnvironmentRoot>()) {
                    if (!marker.isActiveAndEnabled) continue;
                    if (pick) throw new InvalidOperationException("More than one active BookEnvironmentRoot.");
                    pick=marker.transform;
                }
            if (pick) return pick;
            foreach(var g in roots) {
                if(!g.activeInHierarchy || g.GetComponentInChildren<Camera>() ||
                    g.GetComponentInChildren<Canvas>() || g.GetComponentInChildren<SkinnedMeshRenderer>())continue;
                if(g.GetComponentsInChildren<MeshRenderer>().Length<4)continue;
                if(pick)throw new InvalidOperationException("Multiple environment roots. Pass the stage transform.");
                pick=g.transform;
            }
            return pick?pick:throw new InvalidOperationException("No environment root. Pass the stage transform.");
        }
        // Freeze a single detail level per group, with the same choice for ink and folded geometry.
        internal static IEnumerable<MeshRenderer> Candidates(Transform root,Camera battle) {
            var excluded=new HashSet<Renderer>();
            foreach(var group in root.GetComponentsInChildren<LODGroup>()){
                if(!group.enabled)continue;
                bool chosen=false;
                foreach(var level in group.GetLODs()){
                    bool enabled=false;
                    foreach(var part in level.renderers){
                        if(!part)continue;
                        if(chosen)excluded.Add(part);
                        else if(part is MeshRenderer && part.enabled && !part.forceRenderingOff &&
                            part.gameObject.activeInHierarchy && (battle.cullingMask & (1<<part.gameObject.layer))!=0)
                            enabled=true;
                    }
                    chosen|=enabled;
                }
            }
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>()){
                if(excluded.Contains(r)||!r.enabled||r.forceRenderingOff||(battle.cullingMask & (1<<r.gameObject.layer))==0)continue;
                if(!r.TryGetComponent<MeshFilter>(out var f)||!f.sharedMesh)continue;
                yield return r;
            }
        }
        public void Capture(Camera battle,Transform environment=null, float focusU=.5f,float zoom=1)
        {
            Source=environment?environment:Discover(battle);
            if (Source.gameObject.scene!=battle.gameObject.scene)throw new ArgumentException("Source outside battle scene");
            var visible=new List<MeshRenderer>();
            var layerByObject=new Dictionary<GameObject,int>();
            int reserved=0;
            foreach(var r in UObject.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
                reserved |= 1<<r.gameObject.layer;
            int spare=31;
            while(spare>=8 && ((reserved & (1<<spare))!=0 || LayerMask.LayerToName(spare)!=""))spare--;
            if(spare<8) throw new InvalidOperationException("No free render layer. Supply an isolated render pass.");
            foreach(var r in Candidates(Source,battle)) {
                // Exclude the project's weather particle mesh from the linework.
                var m=r.sharedMaterial;
                if(m && m.HasProperty("_Pigment") && m.HasProperty("_Type") && Mathf.RoundToInt(m.GetFloat("_Type"))==30)continue;
                visible.Add(r);
                layerByObject[r.gameObject]=r.gameObject.layer;
            }
            PartCount=visible.Count;
            if (PartCount==0) throw new InvalidOperationException("No capture candidates");
            var go=new GameObject("Book proof capture") {hideFlags=HideFlags.HideAndDontSave};
            var prev=RenderTexture.active;
            try{
                var cam=go.AddComponent<Camera>();
                cam.enabled=false;cam.CopyFrom(battle);cam.enabled=false;
                go.transform.SetPositionAndRotation(battle.transform.position,battle.transform.rotation);
                cam.targetTexture=View;cam.aspect=(float)width/height;
                // Preserve proportions for different display ratios; bias an ultrawide crop toward the hit.
                float ratio=battle.aspect/cam.aspect;
                var crop=Matrix4x4.identity;
                crop.m00=Mathf.Max(1f,ratio);
                crop.m11=Mathf.Max(1f,1f/ratio);
                crop.m03=Mathf.Clamp((1-2*focusU)*ratio,1-crop.m00,crop.m00-1);
                cam.projectionMatrix=Matrix4x4.Scale(new Vector3(zoom,zoom,1))*crop*battle.projectionMatrix;
                cam.useOcclusionCulling=false;
                cam.cullingMask=1<<spare;
                // Lab-only synchronous scope. In production use an isolated URP draw list.
                try{
                    foreach(var obj in layerByObject.Keys)obj.layer=spare;
                    cam.Render();
                }finally{foreach(var p in layerByObject)if(p.Key)p.Key.layer=p.Value;}
                var view=cam.worldToCameraMatrix;
                SourceView=view; SourceVP=cam.projectionMatrix*view;
                var vp=GL.GetGPUProjectionMatrix(cam.projectionMatrix,true)*view;
                using(var cb=new CommandBuffer {name="Opaque depth for the book"}) {
                    cb.SetRenderTarget(Range);
                    cb.ClearRenderTarget(true,true,Color.black);
                    var block=new MaterialPropertyBlock();
                    block.SetMatrix("_StageVP",vp);block.SetMatrix("_StageView",view);DrawCount=0;
                    foreach(var r in visible){
                        Mesh mesh=r.GetComponent<MeshFilter>().sharedMesh;
                        var mats=r.sharedMaterials;
                        for(int i=0;i<mesh.subMeshCount && i<mats.Length;i++){
                            var m=mats[i];if(!m || m.renderQueue>=3000)continue;
                            if((m.HasProperty("_ZWrite")&&m.GetFloat("_ZWrite")<.5f) ||
                               (m.HasProperty("_Write")&&m.GetFloat("_Write")<.5f))continue;
                            bool canopy=m.IsKeywordEnabled("_CANOPY"), plants=m.IsKeywordEnabled("_VEGETATION");
                            string prop=m.HasProperty("_Style")?"_Canopy":"_Plants";
                            Texture leaf=(canopy||plants)&&m.HasProperty(prop)?m.GetTexture(prop):null;
                            float cutoff=prop=="_Canopy"?(Mathf.RoundToInt(m.GetFloat("_Style"))==10?.544f:.442f):.421f;
                            block.SetFloat("_AlphaClipBook",leaf?cutoff:-1);
                            block.SetTexture("_AlphaBook",leaf?leaf:Texture2D.whiteTexture);
                            cb.DrawMesh(mesh,r.localToWorldMatrix,mat,i,0,block);DrawCount++;
                        }
                    }
                    Graphics.ExecuteCommandBuffer(cb);
                }
                cam.targetTexture=null;
                mat.SetTexture("_RangeTex",Range);
                mat.SetTexture("_ColorTex",View);
                mat.SetVector("_Pixel",new Vector4(1f/width,1f/height,0,0));
                if(zoom==1)Graphics.Blit(View,Ink,mat,1);
            }finally{RenderTexture.active=prev;UObject.Destroy(go);}
        }
        public void Dispose(){
            foreach(var rt in new[]{View,Range,Ink})if(rt){rt.Release();UObject.Destroy(rt);}
            UObject.Destroy(mat);
        }
    }
}
