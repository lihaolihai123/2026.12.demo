using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace BookProjectionLab
{
    // Holds the mesh and its pose, not the camera image. Camera and page angle may change after Capture.
    public sealed class FoldedStage : IDisposable
    {
        struct Draw {
            public Mesh mesh;
            public Matrix4x4 pose;
            public int sub, side;
            public MaterialPropertyBlock data;
        }
        readonly List<Draw> draws=new List<Draw>();
        // Runtime-deformed vertex buffers can change even if the pose is frozen.
        readonly Dictionary<Mesh,Mesh> copies=new Dictionary<Mesh, Mesh>();
        void ClearMeshes(){
            draws.Clear();
            foreach(var mesh in copies.Values){
                if(Application.isPlaying)Object.Destroy(mesh);else Object.DestroyImmediate(mesh);
            }
            copies.Clear();
        }
        readonly Material surface;
        readonly FolioBase binding;
        readonly Mesh bed;
        static Mesh Support(){
            var corners=new List<Vector3>(); var ix=new List<int>();
            foreach(float y in new[]{.0005f,.013f})foreach(float z in new[]{-.903f,.903f})foreach(float x in new[]{-1.304f,1.304f})
                corners.Add(new Vector3(x,y,z));
            void Quad(int a,int b,int c,int d){ix.AddRange(new[]{a,b,c,c,d,a});}
            Quad(4,6,7,5);Quad(0,1,3,2);Quad(0,4,5,1);Quad(2,3,7,6);Quad(0,2,6,4);Quad(1,5,7,3);
            var m=new Mesh{name="Map support",vertices=corners.ToArray(),triangles=ix.ToArray()};
            m.RecalculateNormals();
            return m;
        }
        readonly RenderTexture shadow;
        public Transform Environment {get;private set;}
        public int Parts {get;private set;}
        public long SourceTriangles {get;private set;}
        public int SharedAcrossSpine {get;private set;}
        public int Batches=>draws.Count;
        public int MeshDrawsPerPass {get;private set;}
        public FoldedStage(Shader geometry,Shader cover) {
            if(!geometry||!geometry.isSupported)throw new NotSupportedException("Book mesh shader unavailable");
            binding=new FolioBase(cover);bed=Support();
            surface=new Material(geometry){hideFlags=HideFlags.HideAndDontSave};
            shadow=new RenderTexture(2048,2048,24,RenderTextureFormat.RFloat,RenderTextureReadWrite.Linear){
                name="Folio light", filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            shadow.Create();
        }
        static float Read(Material m,string prop,float fallback=0) => m.HasProperty(prop)?m.GetFloat(prop):fallback;
        static Texture Tex(Material m,string prop) => m.HasProperty(prop)&&m.GetTexture(prop)?m.GetTexture(prop):Texture2D.whiteTexture;
        static Color Tint(Material m) => m.HasProperty("_BaseColorFactor")?m.GetColor("_BaseColorFactor"):
            m.HasProperty("_BaseColor")?m.GetColor("_BaseColor"):m.HasProperty("_Color")?m.GetColor("_Color"):Color.white;

        // Both snapshots are borrowed. Call Match(null, null) before releasing them if
        // the miniature will continue to be drawn with its mesh materials alone.
        public void Match(BookProjection book, BookProjection wide) {
            bool Bind(BookProjection capture, string prefix) {
                bool valid=capture!=null && capture.View && capture.Range &&
                           capture.View.IsCreated() && capture.Range.IsCreated() &&
                           capture.SourceVP!=Matrix4x4.zero;
                surface.SetTexture(prefix+"RGB",valid?capture.View:null);
                surface.SetTexture(prefix+"Range",valid?capture.Range:null);
                surface.SetMatrix(prefix+"VP",valid?capture.SourceVP:Matrix4x4.identity);
                surface.SetMatrix(prefix+"View",valid?capture.SourceView:Matrix4x4.identity);
                return valid;
            }
            bool primary=Bind(book,"_Battle"), secondary=Bind(wide,"_Wide");
            surface.SetVector("_Match",new Vector4(primary?1:0,secondary?1:0,0,0));
        }
        public void Capture(Camera battle, Vector3 anchor, Transform root=null, float halfWidth=13.65f,
                            bool copyDeformingMeshes=true){
            ClearMeshes();MeshDrawsPerPass=Parts=SharedAcrossSpine=0; SourceTriangles=0;
            Environment=root?root:BookProjection.Discover(battle);
            if(Environment.gameObject.scene!=battle.gameObject.scene || halfWidth<=0)throw new ArgumentException("Invalid scene or crop");
            // Use the current game's lateral axis and the floor under the target, not a map identifier.
            Vector3 right=Vector3.ProjectOnPlane(battle.transform.right,Vector3.up).normalized;
            Vector3 forward=Vector3.Cross(right,Vector3.up);
            float s=1.30f/halfWidth;
            Matrix4x4 toPage=Matrix4x4.TRS(anchor,Quaternion.LookRotation(forward),Vector3.one/s).inverse;
            toPage.m23-=.635f;
            Vector3 size=Vector3.zero;
            var srcBlock=new MaterialPropertyBlock();
            float facing=0;
            foreach(var r in BookProjection.Candidates(Environment,battle)){
                if(!r.TryGetComponent<MeshFilter>(out var f)||!f.sharedMesh)continue;
                var mesh=f.sharedMesh;
                var box=r.bounds;var c=toPage.MultiplyPoint3x4(box.center);
                var e=box.extents;
                for(int j=0;j<3;j++)size[j]=Mathf.Abs(toPage[j,0])*e.x+Mathf.Abs(toPage[j,1])*e.y+Mathf.Abs(toPage[j,2])*e.z;
                float spread=1+Mathf.Max(0,c.z+size.z-.72f)*.92f;
                if(Mathf.Abs(c.x)>1.31f*spread+size.x||c.z+size.z<-.91f||c.y+size.y<-.90f||c.y-size.y>1.6f*spread)continue;
                r.GetPropertyBlock(srcBlock);
                int mask=(c.x-size.x<0 ? 1 : 0) | (c.x+size.x>=0 ? 2 : 0);
                var mats=r.sharedMaterials;int before=draws.Count;
                for(int i=0;i<mesh.subMeshCount && i<mats.Length;i++) {
                    Material m=mats[i]; if(!m||mesh.GetTopology(i)!=MeshTopology.Triangles)continue;
                    bool autumn=m.HasProperty("_Style")&&m.HasProperty("_Pigment");
                    bool seasonal=m.HasProperty("_Type")&&m.HasProperty("_Pigment");
                    int family=autumn?1:seasonal?2:0;
                    int kind=Mathf.RoundToInt(Read(m,autumn?"_Style":"_Type",-1));
                    if(autumn && kind==11)continue;
                    if(seasonal && (kind==19||kind==20||kind==22||kind==23||kind==24||kind==30))continue;
                    bool cut=family!=0 && (m.IsKeywordEnabled("_VEGETATION")||m.IsKeywordEnabled("_CANOPY"));
                    var block=new MaterialPropertyBlock();
                    block.SetMatrix("_ToPage",toPage);
                    block.SetTexture("_Grain",Tex(m,"_Weather"));
                    if(seasonal)facing=Read(m,"_Winter")>.5f?2:1;
                    block.SetTexture("_Paint",Tex(m,"_Pigment"));
                    block.SetTexture("_Leaf",Tex(m,autumn?"_Canopy":"_Plants"));
                    block.SetTexture("_Details",Tex(m,autumn?"_Workshop":"_Chart"));
                    string diffuse=m.HasProperty("_BaseColorTexture") && m.GetTexture("_BaseColorTexture")?"_BaseColorTexture":
                        m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap")?"_BaseMap":"_MainTex";
                    block.SetTexture("_Diffuse",Tex(m,diffuse));
                    var scale=m.HasProperty(diffuse)?m.GetTextureScale(diffuse):Vector2.one;
                    var offset=m.HasProperty(diffuse)?m.GetTextureOffset(diffuse):Vector2.zero;
                    block.SetVector("_DiffuseST",new Vector4(scale.x,scale.y,offset.x,offset.y));
                    block.SetColor("_Tint",Tint(m));
                    block.SetVector("_Category",new Vector4(family,kind,cut?1:0,Read(m,"_Winter")));
                    bool alphaTest=m.IsKeywordEnabled("_ALPHATEST_ON")||Read(m,"_AlphaClip")>.5f||m.GetTag("RenderType",false)=="TransparentCutout";
                    float cutoff=alphaTest ? Read(m,"_Cutoff",.5f) : (m.renderQueue>=3000 ? .1f : 0f);
                    block.SetVector("_Params",new Vector4(srcBlock.GetFloat("_Seconds"), Read(m,"_Patina",1),mesh.HasVertexAttribute(VertexAttribute.Color)?1:0,cutoff));
                    var captured=mesh;
                    if(copyDeformingMeshes && mesh.isReadable && !copies.TryGetValue(mesh,out captured)){
                        captured=Object.Instantiate(mesh);captured.hideFlags=HideFlags.HideAndDontSave;
                        copies.Add(mesh,captured);
                    }
                    draws.Add(new Draw{mesh=captured,pose=r.localToWorldMatrix,sub=i,side=mask,data=block});
                    SourceTriangles+=mesh.GetIndexCount(i)/3;
                    MeshDrawsPerPass+=mask==3?2:1;
                }
                if(draws.Count>before){Parts++;if(mask==3)SharedAcrossSpine++;}
            }
            if(Parts==0)throw new InvalidOperationException("No visible stage meshes");
            var ground=new MaterialPropertyBlock();
            ground.SetVector("_Category",new Vector4(-1,facing,0,0));
            ground.SetMatrix("_ToPage",Matrix4x4.identity);
            draws.Add(new Draw{mesh=bed,pose=Matrix4x4.identity,sub=0,side=3,data=ground});
        }
        public static float Retraction(float degrees)=>1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(37,78,degrees));
        void Submit(CommandBuffer cmd, int pass, float angle,float h,Matrix4x4 model){
            for(int sign=-1;sign<=1;sign+=2){
                int bit=sign<0?1:2;
                var fold=new Vector4(sign,Mathf.Cos(angle),Mathf.Sin(angle),h);
                foreach(var d in draws)if((d.side&bit)!=0){
                    d.data.SetFloat("_Placement",0);
                    d.data.SetVector("_Bend",fold);
                    d.data.SetMatrix("_BookToWorld",model);
                    if(pass==1)d.data.SetTexture("_LightMapBook",shadow);
                    cmd.DrawMesh(d.mesh,d.pose,surface,d.sub,pass,d.data);
                }
            }
        }
        // Matrices are evaluated in the original V2 camera basis. All triangles and
        // the actor share a depth buffer, including the hinge at the close-up cut.
        internal void DrawV2(CommandBuffer cmd, RenderTexture target, Matrix4x4[] pivots, int f){
            int mode=(f>=151 && f<=202)?1:(f>=203 && f<=267 || f>=328 && f<347)?2:(f>=301 && f<=327)?3:0;
            if(mode==0)return;
            for(int pass=0;pass<2;pass++){
                if(pass==0){cmd.SetRenderTarget(shadow);cmd.ClearRenderTarget(true,true,Color.white);}
                else cmd.SetRenderTarget(target);
                for(int sign=-1;sign<=1;sign+=2){
                    Matrix4x4 pose;
                    if(mode==1){
                        pose=pivots[10];
                        if(sign<0)pose=Matrix4x4.Translate(pose.GetColumn(3));
                    }else if(mode==2)pose=pivots[sign<0?7:8];
                    else pose=pivots[sign<0?11:12];
                    var relative=mode==2?pivots[0].inverse*pose:Matrix4x4.identity;
                    foreach(var d in draws)if((d.side&(sign<0?1:2))!=0){
                        d.data.SetFloat("_Placement",mode);
                        d.data.SetVector("_Bend",new Vector4(sign,1,0,1));
                        d.data.SetMatrix("_BookToWorld",pose);
                        d.data.SetMatrix("_ToSpine",relative);
                        if(pass==1)d.data.SetTexture("_LightMapBook",shadow);
                        cmd.DrawMesh(d.mesh,d.pose,surface,d.sub,pass,d.data);
                    }
                }
            }
        }
        // Both passes use the same original triangles, split by object-space clipping at the spine.
        public void Render(RenderTexture target,Matrix4x4 view,Matrix4x4 projection,float angleDeg,float height=-1f,bool drawBook=true){
            if(!target||target.depth<16)throw new ArgumentException("Depth attachment required");
            var prev=RenderTexture.active;
            float deg=Mathf.Clamp(angleDeg,0,90),rad=deg*Mathf.Deg2Rad;
            float h=height<0?Retraction(deg):Mathf.Clamp01(height);
            try{
                using var cmd=new CommandBuffer{name="Book / stage meshes"};
                cmd.SetRenderTarget(shadow);cmd.ClearRenderTarget(true,true,Color.white);
                if(h>.0001f)Submit(cmd,0,rad,h,Matrix4x4.identity);
                cmd.SetRenderTarget(target);cmd.ClearRenderTarget(true,true,Color.clear);
                cmd.SetViewProjectionMatrices(view,projection);
                if(drawBook){binding.Background(cmd);binding.Draw(cmd,deg);}
                if(h>.0001f)Submit(cmd,1,rad,h,Matrix4x4.identity);
                Graphics.ExecuteCommandBuffer(cmd);
            }finally{RenderTexture.active=prev;}
        }
        public void Dispose(){
            binding.Dispose();ClearMeshes();shadow.Release();
            if(Application.isPlaying){Object.Destroy(surface);Object.Destroy(shadow);Object.Destroy(bed);}
            else{Object.DestroyImmediate(surface);Object.DestroyImmediate(shadow);Object.DestroyImmediate(bed);}
        }
    }
}
