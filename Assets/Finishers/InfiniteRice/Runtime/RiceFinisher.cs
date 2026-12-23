using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Timeline;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static InfiniteRice.Sculpt;
using static InfiniteRice.V7Performance;

namespace InfiniteRice
{
    [DisallowMultipleComponent,RequireComponent(typeof(PlayableDirector))]
    public sealed class RiceFinisher:MonoBehaviour
    {
        public const float Duration=12.6f, Contact=119f/30f, Impact=333f/30f;
        [Header("Performance")]
        public GameObject bigFish;
        public TextAsset curves;
        public Shader ceramic,atmosphere,mist;
        public Texture2D noise;
        public Transform targetAnchor;
        public bool playOnStart=true,repeat=false;
        [Range(0,2)]public float speed=1;
        public Camera Lens {get;private set;}
        public bool Playing {get;private set;}
        public float Seconds{get;private set;}
        public float Frame=>Min(378,Seconds*30+1);
        public event Action TailStrike,GroundStrike,Completed;
        public string ShotName{
            get{
                if(rig==null)return "";
                int i=rig.starts.Length-1;
                while(i>0&&rig.starts[i]>Frame+.0001f)i--;
                return rig.labels[i];
            }
        }
        public Transform Performer=>fish;
        public Transform Vessel=>pot;
        public V Fluke=>rig.Point("tail.007");
        public V Finger=>rig.Tip;
        public Transform Kernel=>cheek;
        readonly List<UnityEngine.Object> pool=new();
        Transform root,fish,foundation,shore,pot,stack,cheek,sky,surf,cloudIsland,little;
        readonly Transform[] whales=new Transform[2], arcades=new Transform[13], rubble=new Transform[98], flying=new Transform[116];
        readonly V[] debrisSeed=new V[100], seeds=new V[120];
        readonly List<Material> paints=new();
        Light key;
        Bloom glow;Vignette framing;
        PlayableDirector clock;
        Brine foam;
        Islands.Paving paving;
        V7Performance rig;
        float[] frames=new float[6];
        bool sampling;
        public int ActiveTracks{get;private set;}
        public void TrackTime(Part channel,float frame){
            if(!sampling)return;
            float time=frame*2;
            frames[(int)channel]=Abs(time-Round(time))<.00025f?Round(time)*.5f:frame;
            ActiveTracks|=1<<(int)channel;
        }
        T Own<T>(T obj) where T:UnityEngine.Object {obj.hideFlags=HideFlags.DontSave;pool.Add(obj);return obj;}
        Transform Child(string label,Transform parent){
            var t=new GameObject(label){hideFlags=HideFlags.DontSave}.transform;
            t.SetParent(parent,false);return t;
        }
        Material Paint(Shader shader){
            var mat=Own(new Material(shader));
            mat.SetTexture("_GrainNoise",noise);paints.Add(mat);
            return mat;
        }
        Mesh Shape(Sculpt m,string label)=>Own(m.Make(label));
        Transform Show(string label,Mesh mesh,Material paint,Transform parent=null,bool shadow=true){
            var t=Child(label,parent?parent:root);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=paint;
            r.shadowCastingMode=shadow?ShadowCastingMode.TwoSided:ShadowCastingMode.Off;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return t;
        }
        bool started;
        int firstFrame=-1;
        void Start(){started=true;if(playOnStart&&!root)Play();}
        void OnEnable(){if(started&&playOnStart)Play();}
        void Update(){
            if(!Playing||speed<=0||Time.frameCount==firstFrame)return;
            Advance(Time.unscaledDeltaTime*speed);
        }
        void Advance(float dt){
            float old=Seconds;
            Seek(old+dt);
            if(old<Contact&&Seconds>=Contact)TailStrike?.Invoke();
            if(old<Impact&&Seconds>=Impact)GroundStrike?.Invoke();
            if(Seconds>=Duration){
                Playing=false;Completed?.Invoke();
                if(repeat&&this&&isActiveAndEnabled)Play();
            }
        }
        public void Play(){Seek(0);firstFrame=Time.frameCount;Playing=true;}
        public void Pause()=>Playing=false;
        public void Resume(){if(Seconds>=Duration)Seek(0);Playing=true;}
        public void FinishNow(){Pause();Seek(Duration);Completed?.Invoke();}
        public void Prepare(){
            if(root)return;
            clock=GetComponent<PlayableDirector>();
            clock.playOnAwake=false;clock.timeUpdateMode=DirectorUpdateMode.Manual;
            if(clock.playableAsset is TimelineAsset sequence)
                foreach(var t in sequence.GetOutputTracks())if(t is RiceTrack)clock.SetGenericBinding(t,this);
            root=Child("无量白饭  /  Live set",transform);
            root.SetPositionAndRotation(V.zero,Q.identity);
            var cam=Child("35 mm · Tide camera",root);
            Lens=cam.gameObject.AddComponent<Camera>();Lens.enabled=Application.isPlaying;
            Lens.tag="MainCamera";Lens.depth=17;Lens.nearClipPlane=.014f;Lens.farClipPlane=410;
            Lens.allowHDR=true;Lens.clearFlags=CameraClearFlags.SolidColor;
            Lens.backgroundColor=new Color(.23f,.51f,.84f);
            var data=Lens.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=true;data.requiresDepthTexture=true;
            data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality=AntialiasingQuality.High;
            var volume=Child("海风 · Local grade",root).gameObject.AddComponent<Volume>();
            volume.priority=150;volume.isGlobal=true;
            var profile=Own(ScriptableObject.CreateInstance<VolumeProfile>());volume.sharedProfile=profile;
            glow=Own(profile.Add<Bloom>());glow.threshold.Override(.89f);glow.intensity.Override(.31f);
            glow.scatter.Override(.58f);glow.highQualityFiltering.Override(true);
            framing=Own(profile.Add<Vignette>());framing.intensity.Override(.174f);framing.smoothness.Override(.41f);
            framing.color.Override(new Color(.035f,.091f,.19f));
            Own(profile.Add<DepthOfField>()).mode.Override(DepthOfFieldMode.Off);
            var tone=Own(profile.Add<Tonemapping>());tone.mode.Override(TonemappingMode.None);
            key=Child("Key · sea light",root).gameObject.AddComponent<Light>();
            key.type=LightType.Directional;key.shadows=LightShadows.Soft;key.shadowStrength=.71f;
            key.shadowBias=.027f;key.shadowNormalBias=.21f;key.color=new Color(1,.957f,.907f);
            var painted=Paint(ceramic);var skyMat=Paint(atmosphere);var veil=Paint(mist);
            fish=Instantiate(bigFish,root,false).transform;
            fish.SetLocalPositionAndRotation(V.zero,Q.identity);
            fish.name="BigFish07 · performance";fish.gameObject.hideFlags=HideFlags.DontSave;
            rig=new V7Performance(curves,fish);rig.RememberHead();
            var globe=new Sculpt();
            globe.Ell(V.zero,V.one*280,Color.white,0,32,20);
            sky=Show("Horizon · cloud bank and water",Shape(globe,"Atmosphere"),skyMat,root,false);
            var patio=Shape(Islands.Terrace(),"Sun terrace");
            shore=Show("01  ·  海岛花廊",patio,painted);
            cloudIsland=Show("02  ·  腾空回望",patio,painted,root,false);
            cloudIsland.localPosition=Y*(-5.5f);cloudIsland.localScale=V.one*.42f;
            Show("Reef chain",Shape(Islands.Distant(),"Reef chain"),painted,root,false);
            foundation=Show("03  ·  空场圆盘",Shape(Islands.Arena(),"Circular court"),painted);
            paving=new Islands.Paving();
            Show("错动石板",Own(paving.Surface),painted,foundation);
            var bridge=Shape(Islands.Arcade(),"Marble arcade");
            for(int i=0;i<arcades.Length;i++)arcades[i]=Show("海门 "+i,bridge,painted,foundation);
            pot=Show("深海釉 · 金鲸",Shape(Porcelain.Bowl(),"Gold inlay"),painted);
            stack=Show("白饭 · 玉粒",Shape(Porcelain.Rice(),"Rice mound"),painted,pot);
            var pearl=new Sculpt();
            pearl.Ell(V.zero,new V(.0046f,.0043f,.0087f),Milk,Grain,10,6);
            var kernel=Shape(pearl,"Pearl");
            cheek=Show("脸颊 · 米粒",kernel,painted,root,false);
            var whale=Shape(Porcelain.Whale(),"Rippleback");
            little=Show("炊烟 · 小鲸",whale,painted,root,false);
            var seed=new Seed(68291);
            for(int i=0;i<2;i++)whales[i]=Show("水鲸 "+i,whale,painted,root,false);
            var stone=new Sculpt();
            stone.Slab(V.zero,X*.37f,Y*.074f,Z*.233f,Ivory,Stone);
            stone.Slab(Y*.088f,X*.349f,Y*.015f,Z*.211f,C(0xeec99a),Stone);
            stone.Slab(Y*.112f,X*.34f,Y*.007f,Z*.024f,Gold,Gilt);
            var block=Shape(stone,"Fractured marble");
            for(int i=0;i<rubble.Length;i++){
                rubble[i]=Show("破片 "+i,block,painted,foundation);
                debrisSeed[i]=new V(seed.One(),seed.One(),seed.One());
            }
            surf=Child("米雨",root);
            for(int i=0;i<flying.Length;i++){
                flying[i]=Show("米粒 "+i,kernel,painted,surf,false);
                seeds[i]=new V(seed.One(),seed.One(),seed.One());
            }
            var fluid=Own(new Mesh{name="Foam • sampled wakes"});
            Show("潮涌 · procedural FX",fluid,veil,root,false);
            foam=new Brine(fluid,Lens.transform);
        }
        public void SeekFrame(float oneBased)=>Seek((oneBased-1)/30);
        public void Seek(float seconds){
            Prepare();
            Seconds=Clamp(seconds,0,Duration);
            ActiveTracks=0;
            float end=Min(Seconds,Duration-.0001f);
            for(int i=0;i<6;i++)frames[i]=1+end*30;
            if(clock.playableAsset){
                sampling=true;
                clock.time=end;
                clock.Evaluate();
                sampling=false;
            }
            RenderShow();
        }
        static void Enable(Transform t,bool value){if(t.gameObject.activeSelf!=value)t.gameObject.SetActive(value);}
        static float S(float a,float b,float f)=>SmoothStep(0,1,InverseLerp(a,b,f));
        void RenderShow(){
            float f=frames[(int)Part.Set]+.0001f;
            int stage=f<131||f>=245&&f<289?0:f<245?1:2;
            Enable(fish,stage==0); Enable(shore,stage==0);Enable(foundation,stage==2);
            Enable(cloudIsland,f>=131&&f<144);Enable(pot,f<245||f>=289);
            float a=frames[(int)Part.Body];
            if(stage==0){
                fish.localPosition=V.up*(a<131?.0306f+.0101f*Pulse(a,95,6.8f)+.0037f*Pulse(a,75,1.54f):0);
                rig.Pose(a);
                Enable(cheek,a<265.5f);
                V chip=rig.Read(a).cheek+fish.localPosition;
                cheek.position=V.Lerp(chip,rig.Tip,S(259,262,a));
                cheek.rotation=Q.Euler(35,-29,17+31*S(260,266,a));
                cheek.localScale=V.one*(1.12f-.98f*S(264,265.5f,a));
            }else Enable(cheek,false);
            float cameraFrame=frames[(int)Part.Lens];
            Shot lens=rig.Read(cameraFrame);
            if(f<131)lens.eye.y+=.0306f;
            if(f>=245&&f<255){
                lens.eye+=new V(.46f,.085f,.167f);
                lens.aim=(new V(.116f,1.012f,-.036f)-lens.eye).normalized;
            }
            V tremor=new V(Sin(3.93f*f),Sin(2.39f*f),Sin(5.61f*f));
            float force=.056f*Pulse(f,120.8f,1.65f)+.067f*Pulse(f,167,3)+.38f*Pulse(f,335,3)+.28f*Pulse(f,341,5);
            Q facing=Q.LookRotation(lens.aim,lens.up);
            Lens.transform.SetPositionAndRotation(lens.eye+facing*tremor*force*.27f,facing*Q.Euler(tremor*force*2.07f));
            sky.position=Lens.transform.position;
            float aspect=Max(.33f,Lens.aspect);
            float sensor=Max(20.25f,36/aspect);
            // Leave room for the breaching whales; keep a little air above the cap.
            float margin=stage==0?1.04f+.089f*(1-S(54,70,f))+.052f*S(244,247,f)+.048f*(S(244,245,f)-S(254,255,f)):
                stage==1?1+.21f*S(206,222,f):1;
            Lens.fieldOfView=2*Atan(.5f*sensor*margin/lens.mm)*Rad2Deg;
            float v=frames[(int)Part.Vessel];
            Shot shot=rig.Read(v);
            if(f<131)shot.bowl.y+=.0306f+.0037f*Pulse(f,75,1.54f)-.009f*Pulse(f,120,1.14f);
            pot.SetLocalPositionAndRotation(shot.bowl,shot.turn);
            pot.localScale=V.one*shot.size;
            float press=S(337,341,v)-S(350,357,v);
            float bounce=Pulse(v,357,3.12f);
            stack.localPosition=Y*.157f;
            stack.localScale=new V(1+.041f*press-.091f*bounce,1-.442f*press+.434f*bounce,1+.041f*press-.091f*bounce);
            Props(v,shot);
            if(stage==2)Breakers(f);
            float l=frames[(int)Part.Lighting];
            float flash=Pulse(l,120.38f,1.2f)+Pulse(l,334.7f,1.36f);
            key.transform.rotation=Q.Euler(stage==2?39:45,stage==0?-31f-14f*S(67,97,l):-34,0);
            key.intensity=stage==0?1.24f+flash*.31f:1.33f;
            glow.intensity.value=.166f+flash*.17f+.09f*Pulse(l,169,4)+.042f*Pulse(l,221,14);
            framing.intensity.value=.174f+.22f*Pulse(l,158,8)+.13f*Pulse(l,331,5);
            float radius=11.72f*S(288,302,f);
            foreach(var paint in paints){
                paint.SetVector("_RiceClock",new Vector4(l,stage,radius,flash));
                paint.SetVector("_IRBowl",new Vector4(shot.bowl.x,shot.bowl.y,shot.bowl.z,shot.size));
                paint.SetVector("_IRRoot",V.zero);
                paint.SetVector("_IRTouch",rig.Point("全ての親"));
                paint.SetVector("_IRFluke",rig.Point("tail.007"));
            }
            foam.Sample(frames[(int)Part.Spray],rig,shot,stage);
        }
        void Props(float f,Shot b){
            Enable(little,f<33&&f>=4);
            if(little.gameObject.activeSelf){
                float u=InverseLerp(4,33,f);
                little.position=b.bowl+new V(.035f-.083f*u,.259f+.083f*Sin(PI*u),-.012f);
                little.localScale=V.one*.076f*Sin(u*PI);
                little.localRotation=Q.Euler(0,159,-23+55*u);
            }
            for(int i=0;i<2;i++){
                int side=i==0?1:-1;
                var w=whales[i];Enable(w,f>=208&&f<245);
                if(!w.gameObject.activeSelf)continue;
                var offset=Brine.WhaleOffset(f,side);
                w.position=b.bowl+b.size*offset;
                float size=b.size*Lerp(.185f,.082f,S(217,239,f))*S(208,212,f);
                w.localScale=V.one*size;
                w.rotation=Q.Euler(0,side==1?0:180,57-112*S(210,241,f));
            }
            bool spray=f>=77&&f<227||f>=350;
            Enable(surf,spray);
            if(!spray)return;
            for(int i=0;i<flying.Length;i++){
                V r=seeds[i];float age;V p;float s;
                if(f<131){
                    float birth=i<34?79+r.z*31:120+r.z*6;
                    age=Clamp01((f-birth)/20);
                    var e=rig.Read(birth);
                    p=e.bowl+e.turn*(Rad(i*2.4f)*.143f+Y*.201f)+Rad(i*1.62f)*age*.57f+Y*age*((i<34?.19f:4.68f)-age*2.4f);
                    s=1.02f;
                }else if(f<184){
                    age=Repeat(r.z+f*.044f,1);
                    p=b.bowl+Rad(i*2.39f)*(.115f+age*.48f)-Y*(age*1.81f+.155f);s=1;
                }else if(f<350){
                    age=Repeat(r.z+f*.041f,1);
                    p=b.bowl+b.size*(Rad(i*2.41f+age*2.74f)*(.092f+.577f*(1-age))+Y*(.218f+Sin(age*PI)*.175f+r.x*.087f));s=b.size;
                }else{
                    age=Clamp01((f-351-10*r.x)/22f);
                    p=Rad(i*2.4f)*(2.38f+3.47f*r.z+age*4.32f)+Y*(9.1f+Sin(age*PI)*(2.46f+6.63f*r.y));s=39;
                }
                var k=flying[i];bool live=age>0&&age<1;
                Enable(k,live);if(!live)continue;
                k.SetLocalPositionAndRotation(p,Q.Euler(f*12,i*157,i*31+f*8));
                k.localScale=V.one*(s*(.54f+r.y*.77f)*S(0,.09f,age)*(1-S(.86f,1,age)));
            }
        }
        void Breakers(float f){
            paving.Evaluate(f);
            for(int i=0;i<arcades.Length;i++){
                float angle=(i-6)*Tau/22+PI;
                float weight=i%3==1?S(341+i%4,367+i%6,f):0;
                var arc=arcades[i];
                arc.localPosition=Rad(angle)*(12.48f+1.11f*weight)-Y*weight*1.6f;
                arc.localRotation=Q.LookRotation(Rad(angle),Y)*Q.Euler(-72*weight,0,weight*14);
            }
            for(int i=0;i<rubble.Length;i++){
                var t=rubble[i];var r=debrisSeed[i];float age=f-334-r.x*8;
                Enable(t,age>0);if(age<=0)continue;
                float u=Clamp01(age/(14+r.z*19));
                float rad=4.27f+S(0,.38f,u)*3.45f+u*(3.46f+r.y*6.47f);
                V p=Rad(2.4f*i)*rad+Y*((.24f+4.95f*r.x)*Sin(PI*u)+.132f-4*S(13,15.5f,rad)*u);
                t.SetLocalPositionAndRotation(p,Q.Euler(i*22+u*327,i*57+i%3*u*196,38*Sin(i+u*10)));
                t.localScale=V.one*(.42f+1.41f*r.z)*S(0,2,age);
            }
        }
        public void Release(){
            Playing=false;
            if(clock&&clock.playableGraph.IsValid())clock.Stop();
            void Drop(UnityEngine.Object o){if(!o)return;if(Application.isPlaying)Destroy(o);else DestroyImmediate(o);}
            if(root){root.gameObject.SetActive(false);Drop(root.gameObject);}
            foreach(var o in pool)Drop(o);
            pool.Clear();paints.Clear();root=null;Lens=null;rig=null;foam=null;paving=null;
        }
        void OnDisable()=>Release();
    }
}
