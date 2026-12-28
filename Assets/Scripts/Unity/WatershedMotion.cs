using System.Collections.Generic;
using Cd.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cd.Duel
{
    // Only the presentation reads the combat snapshot. All moving parts are secondary to the duel.
    [DisallowMultipleComponent]
    public sealed class WatershedMotion : MonoBehaviour
    {
        public CloudeDuel duel;
        public bool winter;
        public Material scatter;
        static readonly int Seconds = Shader.PropertyToID("_Seconds");
        static readonly int Contact = Shader.PropertyToID("_Contact");
        static readonly int WakeA = Shader.PropertyToID("_WakeA");
        static readonly int WakeB = Shader.PropertyToID("_WakeB");
        static readonly Vector3 DrillAxis = new Vector3(.82f,0,-.57236f).normalized;
        const int Atmosphere=56, Count=160;
        struct Part
        {
            public string name;
            public Transform transform;
            public Renderer surface;
            public Vector3 home, scale;
            public Quaternion rest;
        }
        struct Drop
        {
            public Vector3 p, velocity;
            public float age, span, radius;
        }
        readonly List<Part> parts=new();
        readonly List<Renderer> waterAndWind=new();
        readonly System.Random rng=new(714);
        readonly Drop[] pool=new Drop[Count];
        readonly Vector3[] points=new Vector3[4*Count];
        readonly Vector4[] wakes={new(0,3,0,0),new(0,3,0,0)};
        readonly int[] lastStep={-30,-30};
        MaterialPropertyBlock block;
        Mesh particles;
        MatchSnapshot before;
        float seconds;
        int cursor;
        float Range(float a,float b)=>a+(b-a)*(float)rng.NextDouble();

        void Awake()
        {
            block=new MaterialPropertyBlock();
            foreach(var r in GetComponentsInChildren<MeshRenderer>()){
                string id=r.name.Split('_')[0];
                int style=(int)r.sharedMaterial.GetFloat("_Type");
                if(style is 6 or 7 or 8 or 9 or 12 or 13 or 14 or 15 or 16 or 17 or 18 or 19 or 20 or 24 or 26)
                    waterAndWind.Add(r);
                if(id is "Valve0" or "Valve1" or "Lift0" or "Lift1" or "Chute0" or "Chute1" or "HatchL" or "HatchR"
                    or "Antenna0" or "Antenna1" or "Anemometer" or "Radiometer" or "Slider" or "Drum" or "Auger"){
                    var tr=r.transform;
                    parts.Add(new Part{name=id,transform=tr,surface=r,home=tr.position,scale=tr.localScale,rest=tr.rotation});
                }
            }
            particles=new Mesh{name=winter?"Windblown ice crystals":"Petals and droplets"};
            particles.MarkDynamic();
            var obj=new GameObject(particles.name,typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(transform,false);
            obj.GetComponent<MeshFilter>().sharedMesh=particles;
            var display=obj.GetComponent<MeshRenderer>();
            display.sharedMaterial=scatter;
            display.shadowCastingMode=ShadowCastingMode.Off;
            var tri=new int[Count*6];
            var colors=new Color32[Count*4];
            var uv=new Vector2[Count*4];
            for(int i=0;i<Count;i++){
                int k=i*6,j=i*4;
                tri[k]=j;tri[k+1]=j+1;tri[k+2]=j+2;tri[k+3]=j;tri[k+4]=j+2;tri[k+5]=j+3;
                uv[j]=Vector2.zero;uv[j+1]=Vector2.right;uv[j+2]=Vector2.one;uv[j+3]=Vector2.up;
                var color=winter?new Color32(207,232,255,255):i<Atmosphere?new Color32(255,(byte)rng.Next(121,204),191,255):new Color32(164,220,249,255);
                for(int m=0;m<4;m++)colors[j+m]=color;
                if(i<Atmosphere)Recycle(i,true);
            }
            particles.vertices=points;particles.triangles=tri;particles.colors32=colors;particles.uv=uv;
            particles.bounds=new Bounds(new Vector3(0,2,2),new Vector3(29,11,16));
            Animate(0);
        }
        static float Step(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Pulse(float t,float a,float b,float c,float d)=>Step(t,a,b)-Step(t,c,d);
        void Animate(float time)
        {
            float t=Mathf.Repeat(time,72);
            float open=Pulse(t,4,6,15,17)+Pulse(t,45,47,54,56);
            float advance=Pulse(t,10,15,25,29)+Pulse(t,46,50,60,64);
            float turns=10*(Step(t,9,28)+Step(t,45,64));
            foreach(var part in parts){
                Vector3 p=part.home;
                var r=part.rest;
                switch(part.name){
                    case "Antenna0": case "Antenna1":
                        r=Quaternion.AngleAxis(17*Mathf.Sin(t*Mathf.PI/18)*(part.name=="Antenna0"?-1:1),Vector3.up)*r;break;
                    case "Radiometer":r=Quaternion.AngleAxis(-20*t,Vector3.up)*r;break;
                    case "Anemometer":r=Quaternion.AngleAxis(-180*t,Vector3.up)*r;break;
                    case "HatchL":case "HatchR":p.x+=(part.name=="HatchL"?-.305f:.305f)*open;break;
                    case "Drum":r=Quaternion.AngleAxis(270*advance,Vector3.forward)*r;break;
                    case "Slider":case "Auger":
                        p+=DrillAxis*(.22f*advance);
                        if(part.name=="Auger")r=Quaternion.AngleAxis(-360*turns,DrillAxis)*r;
                        break;
                    default:
                        float progress=Pulse(Mathf.Repeat(t-(part.name.EndsWith("1")?15:0),36),4,7,14,17);
                        if(part.name.StartsWith("Valve"))r=Quaternion.AngleAxis(progress*540,Vector3.forward)*r;
                        else if(part.name.StartsWith("Lift"))p.y+=.355f*progress;
                        else{
                            var scale=part.scale;scale.y*=Mathf.Max(.001f,.878f*progress);
                            part.transform.localScale=scale;
                            part.surface.enabled=progress>.012f;
                        }
                        break;
                }
                part.transform.SetPositionAndRotation(p,r);
            }
        }
        void Recycle(int index,bool warm){
            pool[index]=new Drop{
                p=new Vector3(Range(-9,7),warm?Range(.21f,4.5f):4.91f,Range(.69f,4.76f)),
                velocity=new Vector3(Range(.29f,.71f),Range(-.974f,-.383f),-.052f),
                radius=winter?Range(.006f,.021f):Range(.012f,.036f),span=16};
        }
        void Foot(FighterSnapshot f,FighterSnapshot prev,int id,int frame){
            bool hurt=f.Hp<prev.Hp;
            bool land=f.Y<=0 && prev.Y>0;
            bool leap=f.Y>0 && prev.Y<=0;
            bool strike=f.State==FighterStateType.Attack&&(f.State!=prev.State||f.Move!=prev.Move);
            bool step=f.State==FighterStateType.Move&&frame-lastStep[id]>=10;
            if(!(hurt||land||leap||strike||step)||f.Y>.18)return;
            if(step)lastStep[id]=frame;
            float strength=hurt?1:land?.84f:strike?.641f:leap?.53f:.27f;
            wakes[id]=new Vector4((float)f.X,0,strength,0);
            for(int j=0;j<(int)(strength*22);j++){
                float dx=Range(-.235f,.235f);
                int k=Atmosphere+cursor++%(Count-Atmosphere);
                pool[k]=new Drop{
                    p=new Vector3((float)f.X+dx,.01f,Range(-.134f,.134f)),
                    velocity=new Vector3(dx*7*strength,Range(1.22f,2.84f)*strength,Range(-.75f,.62f)*strength),
                    radius=Range(.007f,.023f),span=Range(.25f,.744f)};
            }
        }
        void Scatter(float dt){
            for(int i=0;i<Count;i++){
                ref Drop a=ref pool[i];
                int j=i*4;float t=seconds*3.539f+i*3.71f;
                if(i<Atmosphere){
                    if(a.p.y<.005f||a.age>=a.span)Recycle(i,false);
                    a.p.x+=Mathf.Sin(t)*.41f*dt;
                }else if(a.age>=a.span||a.p.y<0){
                    points[j]=points[j+1]=points[j+2]=points[j+3]=Vector3.zero;continue;
                }else a.velocity.y-=7.92f*dt;
                a.age+=dt;a.p+=a.velocity*dt;
                float w=a.radius*Mathf.Clamp01((a.span-a.age)*8);
                Vector3 side=new Vector3(Mathf.Cos(t),Mathf.Sin(t),.31f)*w;
                Vector3 up=new Vector3(-Mathf.Sin(t),Mathf.Cos(t),.32f)*w*(winter?.78f:.69f+.17f*Mathf.Cos(3*t));
                points[j]=a.p-side-up;points[j+1]=a.p+side-up;points[j+2]=a.p+side+up;points[j+3]=a.p-side+up;
            }
            particles.SetVertices(points,0,points.Length,MeshUpdateFlags.DontRecalculateBounds);
        }
        void LateUpdate(){
            if(!duel)return;
            var now=duel.State;
            // Match the other arenas during pause, clashes and finishers. Don't replay
            // a landing or a hit from the cinematic when the battle camera comes back.
            if(duel.FreezeScenery || now.Phase==MatchPhase.Paused){
                before=now;
                return;
            }
            float dt=Time.deltaTime;seconds+=dt;
            if(now.Frame<before.Frame || now.RoundNumber!=before.RoundNumber){
                lastStep[0]=lastStep[1]=-30;
                wakes[0]=wakes[1]=new Vector4(0,3,0,0);
                System.Array.Clear(pool,Atmosphere,Count-Atmosphere);
            }else if(now.Frame>before.Frame){
                Foot(now.Player,before.Player,0,now.Frame);
                Foot(now.Rival,before.Rival,1,now.Frame);
            }
            before=now;
            Animate(seconds);
            block.SetFloat(Seconds,seconds);
            block.SetVector(Contact,new Vector4((float)now.Player.X,(float)now.Player.Y,(float)now.Rival.X,(float)now.Rival.Y));
            block.SetVector(WakeA,wakes[0]);block.SetVector(WakeB,wakes[1]);
            foreach(var r in waterAndWind)r.SetPropertyBlock(block);
            wakes[0].y+=dt;wakes[1].y+=dt;
            Scatter(dt);
        }
        void OnDestroy(){if(particles)Destroy(particles);}
    }
}
