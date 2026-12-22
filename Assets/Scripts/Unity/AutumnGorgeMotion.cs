using System.Collections.Generic;
using Cd.Combat;
using UnityEngine;

namespace Cd.Duel
{
    // Scene-local presentation only. All gameplay state is read from the duel.
    [DisallowMultipleComponent]
    public sealed class AutumnGorgeMotion : MonoBehaviour
    {
        public CloudeDuel duel;
        static readonly int Wake = Shader.PropertyToID("_Wake");
        static readonly int Contact = Shader.PropertyToID("_Contact");
        static readonly int Pulse = Shader.PropertyToID("_Pulse");
        static readonly Vector3[] Cable = {
            new(-6.72f,4.04f,2.9f), new(-6.72f,4.04f,13.02f),
            new(13.5883f,4.71473f,76.5f), new(44.46f,10.601f,145), new(94,39,202) };
        static readonly float[] Sag = {0,.8f,.55f,1.5f};
        static readonly Vector3 DoorAxis = new(.37460659f,0,.92718385f);
        static readonly Vector3 Dock = new(9.692f,1.36f,3.67f);
        static readonly Vector3[] Flight = {
            Dock,new(7.959f,1.586f,3.624f),new(5.1f,4.38f,8.5f),new(-5.4f,4.25f,14),
            new(-5.1f,4.2f,10.9f),new(-5.32f,4.1f,11.3f),new(-2,4.9f,24),
            new(10,4.4f,28),new(8.2f,3.39f,11),new(7.959f,1.586f,3.624f),Dock };
        struct Part
        {
            public Transform tr;
            public string id;
            public Vector3 start;
            public Quaternion basis;
        }
        readonly List<Part> parts = new();
        readonly List<Renderer> plants = new();
        MaterialPropertyBlock props;
        MeshRenderer signal, scanner, road;
        MatchSnapshot prev;
        float clock, wake, impactX;
        int cursor;
        const int Ambient=28, Count=112;
        readonly Vector3[] points = new Vector3[4*Count];
        struct Flake { public Vector3 pos, speed; public float age, span, width; }
        readonly Flake[] flakes=new Flake[Count];
        readonly System.Random rng=new(803);
        Mesh leaves;
        float RandomRange(float a,float b) => a+(b-a)*(float)rng.NextDouble();

        void Awake()
        {
            props=new MaterialPropertyBlock();
            Material leafMaterial=null;
            foreach(var r in GetComponentsInChildren<MeshRenderer>()){
                string id=r.name.Split('_')[0];
                if(id.StartsWith("SpanDoor"))id="Span";
                if(id.StartsWith("SummitDoor"))id="Summit";
                if(id=="Signal")signal=r;
                if(id=="Lane")road=r;
                if(r.name=="Survey_Glow")scanner=r;
                if(r.name=="Litter_Leaves")leafMaterial=r.sharedMaterial;
                if(r.name.EndsWith("_Reed")||r.name.EndsWith("_Leaves")||r.name.EndsWith("_Herbs")||r.name.EndsWith("_Spray")||r.name.EndsWith("_Blade"))plants.Add(r);
                if(id is "Apron" or "Turngate" or "Cabin" or "DoorL" or "DoorR" or "Span" or "Summit" or "Survey"
                    || id.StartsWith("Sheave")||id.StartsWith("Rotor")||id.StartsWith("Island"))
                    parts.Add(new Part{tr=r.transform,id=id,start=r.transform.position,basis=r.transform.rotation});
            }
            leaves=new Mesh{name="Falling ginkgo and maple leaves"};
            leaves.MarkDynamic();
            var go=new GameObject("Windborne leaves",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(transform,false);
            go.GetComponent<MeshFilter>().sharedMesh=leaves;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=leafMaterial;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var tri=new int[Count*6];
            var colors=new Color32[points.Length];
            var uv=new Vector2[points.Length];
            for(int i=0;i<Count;i++){
                int j=i*4,k=i*6;
                tri[k]=j;tri[k+1]=j+1;tri[k+2]=j+2;tri[k+3]=j;tri[k+4]=j+2;tri[k+5]=j+3;
                bool maple=i%3==0;
                float u=maple?.5f:.75f, v=maple?.75f:0;
                uv[j]=new Vector2(u+.002f,v+.002f);
                uv[j+1]=new Vector2(u+.248f,v+.002f);
                uv[j+2]=new Vector2(u+.248f,v+.248f);
                uv[j+3]=new Vector2(u+.002f,v+.248f);
                var col=new Color32(255,(byte)(maple?rng.Next(44,97):rng.Next(139,211)),22,0);
                for(int l=0;l<4;l++)colors[j+l]=col;
                if(i<Ambient)ResetLeaf(i,true);
            }
            leaves.vertices=points;leaves.triangles=tri;leaves.colors32=colors;leaves.uv=uv;
            leaves.bounds=new Bounds(new Vector3(0,2,2),new Vector3(28,10,15));
        }

        void ResetLeaf(int i,bool warm)
        {
            flakes[i]=new Flake{
                pos=new Vector3(RandomRange(-9,7),warm?RandomRange(.2f,4.1f):4.5f,RandomRange(1,4)),
                speed=new Vector3(RandomRange(.32f,.76f),RandomRange(-.98f,-.42f),-.07f),
                width=RandomRange(.023f,.054f),span=15};
        }

        void Gust(FighterSnapshot f,FighterSnapshot last)
        {
            bool hit=f.Hp<last.Hp;
            bool land=last.Y>0 && f.Y<=0;
            bool launch=f.Y>0 && last.Y<=0;
            bool strike=f.State==FighterStateType.Attack && (last.State!=f.State || last.Move!=f.Move);
            bool step=f.State==FighterStateType.Move && (prev.Frame%10==0);
            if(!hit&&!land&&!launch&&!strike&&!step)return;
            float power=hit?1:land?.73f:strike?.64f:launch?.5f:.21f;
            if(wake<=power){wake=power;impactX=(float)f.X;}
            for(int j=0;j<(int)(17*power);j++){
                int index=Ambient+cursor++%(Count-Ambient);
                flakes[index]=new Flake{
                    pos=new Vector3((float)f.X+RandomRange(-.38f,.38f),.02f,RandomRange(-.31f,.32f)),
                    speed=new Vector3(RandomRange(-1.9f,1.9f)*power,RandomRange(1.15f,3.36f)*power,RandomRange(-.6f,.64f)),
                    width=RandomRange(.016f,.046f),span=RandomRange(.46f,.96f)};
            }
        }

        void Scatter(float dt)
        {
            for(int i=0;i<Count;i++){
                ref Flake f=ref flakes[i];
                int j=i*4;
                if(f.age>=f.span){
                    if(i<Ambient)ResetLeaf(i,false);
                    else {points[j]=points[j+1]=points[j+2]=points[j+3]=Vector3.zero;continue;}
                }
                f.age+=dt;
                float a=clock*3.6f+i*6.9f;
                if(i<Ambient){
                    f.pos.x+=Mathf.Cos(a)*.62f*dt;
                    if(f.pos.y<.015f){ResetLeaf(i,false);continue;}
                }else f.speed.y-=dt*6.4f;
                f.pos+=f.speed*dt;
                if(f.pos.y<.012f){f.pos.y=.012f;f.speed=Vector3.zero;}
                float w=f.width*Mathf.Clamp01((f.span-f.age)*5);
                var axis=new Vector3(Mathf.Sin(a),Mathf.Cos(a)*.56f,.27f)*w;
                var tip=new Vector3(-Mathf.Cos(a),Mathf.Sin(a),Mathf.Cos(a*2.3f))*(w*.62f);
                points[j]=f.pos-axis-tip;points[j+1]=f.pos+axis-tip;
                points[j+2]=f.pos+axis+tip;points[j+3]=f.pos-axis+tip;
            }
            leaves.SetVertices(points,0,points.Length,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            leaves.RecalculateNormals();
        }

        static float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static Vector3 Track(float z)
        {
            int k=z<=13.02f?0:z<76.5f?1:z<145?2:3;
            float f=Mathf.InverseLerp(Cable[k].z,Cable[k+1].z,z);
            return Vector3.Lerp(Cable[k],Cable[k+1],f)-Vector3.up*(Sag[k]*4*f*(1-f));
        }

        void Animate(float t)
        {
            float cycle=t%72;
            float approach=Ease(cycle,3,10)-Ease(cycle,17,24);
            float travel=Ease(cycle,24,45)-Ease(cycle,49,72);
            float z=13.02f-3.2f*approach+23*travel;
            float slide=(Ease(cycle,10.5f,12)-Ease(cycle,15,16.5f))*.484f;
            // Finish lifting before the gate and the cabin doors open. Hold both
            // floors steady until the last moving leaf has closed.
            float boarding=Ease(cycle,5.94f,9.92f)-Ease(cycle,17.08f,21.06f);
            float gate=Ease(cycle,10.08f,11.32f)-Ease(cycle,15.19f,16.62f);
            float fly=Mathf.Clamp((cycle-28)*.32f,0,Flight.Length-1);
            int index=Mathf.Min((int)fly,Flight.Length-2);
            var drone=Vector3.Lerp(Flight[index],Flight[index+1],Ease(fly-index,0,1));
            drone.y+=.053f*Mathf.Sin(t*3.94f);
            foreach(var item in parts){
                var pos=item.start;
                var rot=item.basis;
                switch(item.id){
                    case "Apron":pos.y+=1.665f*boarding;break;
                    case "Turngate":rot=Quaternion.AngleAxis(87*gate,DoorAxis)*rot;break;
                    case "Cabin":case "DoorL":case "DoorR":
                        pos+=Track(z)-Cable[1];
                        // Guide shoes pick up the cabin progressively and hold the sill level at the berth.
                        float sway=1f-approach;
                        var swing=Quaternion.Euler(.72f*sway*Mathf.Sin(t*1.21f),0,1.18f*sway*Mathf.Sin(t*1.76f));
                        if(item.id!="Cabin")pos+=swing*DoorAxis*(item.id=="DoorL"?-slide:slide);
                        rot=swing*rot;
                        break;
                    case "Span":pos+=Track(76.5f+19*Mathf.Sin(cycle*(2f*Mathf.PI/72f)))-Cable[2];break;
                    case "Summit":pos+=Track(145+21*Mathf.Sin(cycle*(2f*Mathf.PI/72f)))-Cable[3];break;
                    case "Survey":pos+=drone-Dock;break;
                    default:
                        if(item.id.StartsWith("Sheave"))rot=Quaternion.AngleAxis((z-13.02f)*130,Vector3.right)*rot;
                        else if(item.id.StartsWith("Rotor")){
                            pos+=drone-Dock;
                            rot=Quaternion.AngleAxis(t*1267,Vector3.up)*rot;
                        }else pos.y+=Mathf.Sin(t*.307f+item.start.x*.33f)*.31f;
                        break;
                }
                item.tr.SetPositionAndRotation(pos,rot);
            }
            props.Clear();
            props.SetColor(Pulse,slide>.01f?new Color(.05f,2,.16f):new Color(.96f,.29f,.07f));
            signal.SetPropertyBlock(props);
            props.SetColor(Pulse,Color.white*(index==4?2+1.9f*Mathf.Sin(14*t):.78f));
            scanner.SetPropertyBlock(props);
        }

        void LateUpdate()
        {
            if(!duel)return;
            MatchSnapshot now=duel.State;
            if(now.Phase==MatchPhase.Paused)return;
            float dt=Time.deltaTime;
            clock+=dt;
            Animate(clock);
            wake=Mathf.MoveTowards(wake,0,dt*2.21f);
            if(now.Frame>prev.Frame){
                Gust(now.Player,prev.Player);
                Gust(now.Rival,prev.Rival);
            }
            prev=now;
            props.Clear();props.SetVector(Wake,new Vector4(impactX,wake,0,0));
            foreach(var r in plants)r.SetPropertyBlock(props);
            props.Clear();
            props.SetVector(Contact,new Vector4((float)now.Player.X,(float)now.Player.Y,(float)now.Rival.X,(float)now.Rival.Y));
            road.SetPropertyBlock(props);
            Scatter(dt);
        }

        void OnDestroy(){if(leaves)Destroy(leaves);}
    }
}
