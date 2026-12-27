using System;
using System.Text;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BookProjectionLab {
    // A frame contains camera, bind points, prop poses and quantized xyz + octahedral normals.
    // No camera images, map ids or rendered pixels are stored in the motion file.
    public sealed class V2Take : IDisposable {
        sealed class Piece {
            public string name;
            public int group;
            public Mesh mesh;
            public bool mannequin;
            public MaterialPropertyBlock[] paramsByPart;
        }
        public const int First=1, Last=450, Rate=30;
        // Keep the original V2 frames for animation, deformation and shader timing.
        // Playback and seeking operate on a continuous 0-based edit index.
        public const int TurnEnd=47, PullStart=203;
        public const int CutIndex=TurnEnd-First+1;
        public const int FrameCount=CutIndex+(Last-PullStart+1);
        public static int SourceAt(int editIndex){
            int i=Mathf.Clamp(editIndex,0,FrameCount-1);
            return i<CutIndex?First+i:PullStart+(i-CutIndex);
        }
        public static int IndexOf(int frame){
            int f=Mathf.Clamp(frame,First,Last);
            return f<=TurnEnd?f-First:CutIndex+Mathf.Max(0,f-PullStart);
        }
        public static readonly string[] TextureNames={"CL_Face_BaseColor","CL05_Amber_Paint","CL_Stitch1","CL_Stitch2","CL_Stitch3","CL05_Amber_Brush"};
        readonly BinaryReader input;
        readonly Piece[] actor;
        readonly Matrix4x4[] transforms;
        readonly long[] offsets=new long[Last-First+1];
        readonly byte[] packed;
        readonly Texture2D deform;
        readonly Material paint;
        readonly BookOpponent foe;
        public Texture StageColor { get; set; }
        // Contact point measured on the evaluated inner leaf for each of the first 47 source frames.
        static readonly Vector2[] contact={
            new Vector2(0.180546f,0.474390f),
            new Vector2(0.190403f,0.475486f),
            new Vector2(0.200241f,0.476565f),
            new Vector2(0.210050f,0.477627f),
            new Vector2(0.219832f,0.478674f),
            new Vector2(0.229580f,0.479704f),
            new Vector2(0.239293f,0.480718f),
            new Vector2(0.248966f,0.481716f),
            new Vector2(0.266285f,0.483073f),
            new Vector2(0.283566f,0.484435f),
            new Vector2(0.300795f,0.485799f),
            new Vector2(0.317964f,0.487168f),
            new Vector2(0.335061f,0.488543f),
            new Vector2(0.352075f,0.489923f),
            new Vector2(0.368995f,0.491311f),
            new Vector2(0.385809f,0.492705f),
            new Vector2(0.407982f,0.492462f),
            new Vector2(0.430140f,0.492275f),
            new Vector2(0.452263f,0.492143f),
            new Vector2(0.474331f,0.492072f),
            new Vector2(0.496325f,0.492062f),
            new Vector2(0.518226f,0.492119f),
            new Vector2(0.540015f,0.492243f),
            new Vector2(0.561670f,0.492437f),
            new Vector2(0.583178f,0.492704f),
            new Vector2(0.605153f,0.492634f),
            new Vector2(0.627089f,0.492634f),
            new Vector2(0.648967f,0.492705f),
            new Vector2(0.664811f,0.492612f),
            new Vector2(0.680659f,0.492540f),
            new Vector2(0.696503f,0.492489f),
            new Vector2(0.712335f,0.492461f),
            new Vector2(0.728149f,0.492456f),
            new Vector2(0.743937f,0.492478f),
            new Vector2(0.759692f,0.492526f),
            new Vector2(0.775406f,0.492599f),
            new Vector2(0.791073f,0.492704f),
            new Vector2(0.796349f,0.492711f),
            new Vector2(0.801621f,0.492713f),
            new Vector2(0.806888f,0.492714f),
            new Vector2(0.812150f,0.492712f),
            new Vector2(0.817405f,0.492708f),
            new Vector2(0.822652f,0.492704f),
            new Vector2(0.826616f,0.489942f),
            new Vector2(0.830570f,0.487189f),
            new Vector2(0.834512f,0.484448f),
            new Vector2(0.838441f,0.481715f)
        };
        readonly RenderTexture keyLight;
        static readonly int LightID=Shader.PropertyToID("_V2Light");
        static readonly int GlowID=Shader.PropertyToID("_V2Glow");
        static readonly int ColorID=Shader.PropertyToID("_V2Color");
        public readonly Matrix4x4[] Points=new Matrix4x4[13];
        public Matrix4x4 View {get;private set;}
        public Matrix4x4 Lens {get;private set;}
        public int Frame {get;private set;}
        // The transition follows the same evaluated point as the ink shader.
        public Vector2 TipViewport {get;private set;}
        public int Drawn {get;private set;}
        public int Skinned {get;private set;}
        public static string ClipPath=>Path.Combine(Application.streamingAssetsPath,"CloudeV2/Take.v2mesh");
        string Label()=>Encoding.UTF8.GetString(input.ReadBytes(input.ReadInt32()));
        float F()=>input.ReadSingle();
        Vector3 Triple()=>new Vector3(F(),F(),F());
        Matrix4x4 Mat(){
            Matrix4x4 m=default;
            for(int i=0;i<4;i++)m.SetRow(i,new Vector4(F(),F(),F(),F()));
            return m;
        }
        static void Release(Object o){
            if(!o)return;
            if(Application.isPlaying)Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
        public V2Take(Shader shader,Texture2D[] maps,GameObject opponent=null,Shader outfit=null){
            if(!shader||!shader.isSupported)throw new ArgumentException("V2 surface shader");
            if(maps==null||maps.Length!=TextureNames.Length)throw new ArgumentException("Cloude textures");
            input=new BinaryReader(File.OpenRead(ClipPath));
            try{
                if(input.ReadInt32()!=240126||input.ReadInt32()!=First||input.ReadInt32()!=Last)throw new InvalidDataException("Unknown take");
                int rows=input.ReadInt32();
                actor=new Piece[input.ReadInt32()];
                transforms=new Matrix4x4[actor.Length];
                if(input.ReadInt32()!=Points.Length)throw new InvalidDataException("Missing V2 anchors");
                paint=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                if(opponent && outfit)foe=new BookOpponent(opponent,outfit);
                packed=new byte[rows*1024*8];
                deform=new Texture2D(1024,rows,TextureFormat.RGBA64,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                keyLight=new RenderTexture(2048,2048,24,RenderTextureFormat.RFloat,RenderTextureReadWrite.Linear){name="Hands and binding",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Point};
                keyLight.Create();
                paint.SetTexture("_Motion",deform); paint.SetTexture("_Filament",maps[5]);
                for(int j=0;j<actor.Length;j++){
                    var p=actor[j]=new Piece{name=Label(),group=input.ReadInt32()};
                    p.mannequin=(p.group==4||p.group==6) && System.Array.IndexOf(new[]{"大腿","头盔","头盔层","护臂","拳","甲臂","肩甲","背板","胫甲","胸甲","蓝标","靴","靴灯","颈部","飘带","骨盆"},p.name.Split('.')[0])>=0;
                    int size=input.ReadInt32(),parts=input.ReadInt32();
                    var v=new Vector3[size];var uv=new Vector2[size]; var color=new Color[size];var point=new Vector2[size];
                    for(int k=0;k<size;k++){
                        v[k]=Triple();uv[k]=new Vector2(F(),F());color[k]=new Color(F(),F(),F(),1);
                        point[k]=new Vector2((F()+.5f)/1024f,(F()+.5f)/rows);
                    }
                    var mesh=p.mesh=new Mesh{name=p.name,hideFlags=HideFlags.HideAndDontSave,indexFormat=IndexFormat.UInt32};
                    mesh.vertices=v;mesh.colors=color;mesh.uv=uv;mesh.uv2=point;mesh.subMeshCount=parts;
                    p.paramsByPart=new MaterialPropertyBlock[parts];
                    for(int i=0;i<parts;i++){
                        string label=Label();
                        var props=p.paramsByPart[i]=new MaterialPropertyBlock();
                        props.SetVector("_Dye",new Vector4(F(),F(),F(),F()));
                        props.SetVector("_Red",Triple());props.SetVector("_Green",Triple());props.SetVector("_Blue",Triple());
                        var ix=new int[input.ReadInt32()];
                        for(int n=0;n<ix.Length;n++)ix[n]=input.ReadInt32();
                        mesh.SetTriangles(ix,i,false);
                        int role=p.group==0?1:0;
                        int tex=-1;
                        if(label=="CL_Skin")role=2;
                        if(label=="CL_Face"||label=="CL_Eye"){role=label=="CL_Eye"?4:3;tex=0;}
                        if(label=="CL_MarigoldHair"){role=5;tex=1;}
                        if(label.StartsWith("CL_MG_"))role=6;
                        if(label=="CL_Metal"||label=="CL_Pearl")role=7;
                        for(int n=1;n<=3;n++)if(label.Contains("_S"+n+"_"))tex=n+1;
                        if(tex>=0)props.SetTexture("_Albedo",maps[tex]);
                        int page=p.name=="翻起单页"?3:p.name=="扉页.001"?1:p.name=="扉页"?2:0;
                        if(label=="PV | 纸背")page=-1;
                        if(p.name=="地基"||p.name=="谷底")page=-2;
                        float end=label=="PV | 终幕"?1:label=="PV | 大地"?2:p.group==7?3:0;
                        if(p.name=="书影")page=-7;
                        if(p.name=="爆白")page=-8;
                        if(p.name.StartsWith("书页映光"))page=-3;
                        if(p.name=="金色中缝")page=-4;
                        if(label=="PV | leather"||label=="PV | ebony")page=-5;
                        if(label=="PV | page" && page==0 && p.group==1)page=-6;
                        props.SetVector("_Part",new Vector4(role,tex>=2?1:0,page,end));
                    }
                    mesh.RecalculateBounds();mesh.UploadMeshData(true);
                }
                for(int i=First;i<=Last;i++){
                    if(i>TurnEnd&&i<PullStart)continue;
                    offsets[i-First]=input.BaseStream.Position;
                    if(input.ReadInt32()!=i)throw new InvalidDataException("Out-of-order V2 frame");
                    input.BaseStream.Position+=64*(2+Points.Length+actor.Length);
                    if(input.ReadInt32()>0)input.BaseStream.Position+=packed.Length;
                }
                if(input.BaseStream.Position!=input.BaseStream.Length)throw new InvalidDataException("Incomplete take");
            }catch{Dispose();throw;}
        }
        void ReadFrame(int f){
            if(Frame==f)return;
            input.BaseStream.Position=offsets[f-First]+4;
            View=Mat();
            var lens=Mat();
            // A little headroom during the pull back and the held pose.
            if(f>=221&&f<=267) {
                float ease=Mathf.SmoothStep(0,1,Mathf.InverseLerp(221,237,f));
                lens.m00*=1-.043f*ease; lens.m11*=1-.043f*ease; lens.m12+=.017f*ease;
            }
            Lens=lens;
            for(int j=0;j<Points.Length;j++)Points[j]=Mat();
            for(int j=0;j<actor.Length;j++)transforms[j]=Mat();
            int size=input.ReadInt32();
            if(size>0){
                int o=0;
                while(o<packed.Length){
                    int n=input.Read(packed,o,packed.Length-o);
                    if(n<=0)throw new EndOfStreamException();
                    o+=n;
                }
                deform.LoadRawTextureData(packed);deform.Apply(false,false);
            }
            Frame=f;
        }
        // Independent shot camera, original Blender Z-up pose space. Unity owns projection conversion.
        public void Draw(int f,FoldedStage scene,RenderTexture ink,RenderTexture target,bool landscape=true){
            f=SourceAt(IndexOf(f));
            ReadFrame(f);
            var prev=RenderTexture.active;
            try{
                using var cmd=new CommandBuffer{name="V2 / page, world and actor"};
                paint.SetVector("_Eye",View.inverse.GetColumn(3));
                paint.SetTexture("_Drawing",ink);paint.SetFloat("_Frame",f);
                paint.SetTexture("_Reality",StageColor?StageColor:ink);
                var at=contact[Mathf.Clamp(f-First,0,contact.Length-1)];
                paint.SetVector("_Touch",new Vector4(at.x,at.y,0,0));
                Vector3 tip=Points[3].MultiplyPoint3x4(new Vector3(.5f-at.x,.5f-at.y,.5f));
                paint.SetVector("_Tip",tip);
                if(f<=TurnEnd){
                    Vector3 ndc=Lens.MultiplyPoint(View.MultiplyPoint3x4(tip));
                    TipViewport=new Vector2(.5f+.5f*ndc.x,.5f+.5f*ndc.y);
                }
                Vector3 subject=Points[0].GetColumn(3);
                if(f<=47)subject=Points[3].GetColumn(3);
                else if(f<=267)subject=Points[9].MultiplyPoint3x4(new Vector3(0,0,.016f));
                else if(f<=300)subject=new Vector3(0,-.075f,1.51f);
                else if(f<=327)subject=new Vector3(160,-.6f,1.1f);
                var aperture=f<=47?3.6f:f<=225?1.14f:f<=267?.83f:f<=300?2.15f:f<=327?.82f:f<=357?1.18f:f<=381?0:.9f;
                var focus=new Vector4(-View.MultiplyPoint3x4(subject).z,aperture,0,0);
                cmd.SetGlobalVector("_BookFocus",focus);
                if(f<=TurnEnd || (f>=203 && f<=300) || (f>=328&&f<=357) || f>=382){
                    cmd.SetRenderTarget(keyLight);
                    cmd.ClearRenderTarget(true,true,Color.white);
                    for(int j=0;j<actor.Length;j++){
                        var p=actor[j];
                        if(transforms[j].m33==0||p.group==5||p.group==7||(foe!=null&&p.mannequin))continue;
                        var t=p.group==0?Matrix4x4.identity:transforms[j];
                        for(int a=0;a<p.paramsByPart.Length;a++)cmd.DrawMesh(p.mesh,t,paint,a,2,p.paramsByPart[a]);
                    }
                    cmd.SetGlobalTexture(LightID,keyLight);
                }
                cmd.SetGlobalTexture("_AtlasInk",ink);
                cmd.SetRenderTarget(target);
                cmd.ClearRenderTarget(true,true,Color.black);
                cmd.SetViewProjectionMatrices(View,Lens);
                cmd.DrawProcedural(Matrix4x4.identity,paint,1,MeshTopology.Triangles,3,1);
                if(landscape)scene.DrawV2(cmd,target,Points,f);
                if((f>=203 && f<=267)||(f>=301 && f<=347))foe?.Append(cmd,f,Points,View);
                Drawn=Skinned=0;
                for(int i=0;i<actor.Length;i++){
                    var p=actor[i];var transform=transforms[i];
                    if(transform.m33==0||(foe!=null&&p.mannequin))continue;
                    if(p.group==0){transform=Matrix4x4.identity;Skinned++;}
                    for(int j=0;j<p.paramsByPart.Length;j++){
                        cmd.DrawMesh(p.mesh,transform,paint,j,0,p.paramsByPart[j]);
                        Drawn++;
                    }
                }
                cmd.GetTemporaryRT(ColorID,target.width,target.height,0,FilterMode.Bilinear,RenderTextureFormat.ARGB32);
                cmd.GetTemporaryRT(GlowID,target.width/4,target.height/4,0,FilterMode.Bilinear,RenderTextureFormat.ARGB32);
                cmd.Blit(target,ColorID);
                cmd.SetRenderTarget(GlowID);
                cmd.DrawProcedural(Matrix4x4.identity,paint,3,MeshTopology.Triangles,3,1);
                cmd.SetRenderTarget(target);
                cmd.DrawProcedural(Matrix4x4.identity,paint,4,MeshTopology.Triangles,3,1);
                cmd.ReleaseTemporaryRT(GlowID);cmd.ReleaseTemporaryRT(ColorID);
                cmd.SetGlobalVector("_BookFocus",Vector4.zero);
                cmd.SetGlobalTexture(LightID,Texture2D.whiteTexture);
                cmd.SetGlobalTexture("_AtlasInk",Texture2D.whiteTexture);
                Graphics.ExecuteCommandBuffer(cmd);
            }finally{RenderTexture.active=prev;}
        }
        public void Dispose(){
            foe?.Dispose();input?.Dispose();
            if(actor!=null)foreach(var p in actor)if(p!=null)Release(p.mesh);
            if(keyLight)keyLight.Release();Release(keyLight);Release(paint);Release(deform);
        }
    }
}
