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
    public sealed partial class RiceFinisher:MonoBehaviour
    {
        public const float Duration=15.4f, Contact=101f/30f, Impact=417f/30f;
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
        public bool TargetVisible {get;private set;}
        int battleFrame=-1;
        internal bool AudioPlaying=>Playing || battleFrame==Time.frameCount;
        public float Seconds{get;private set;}
        public float Frame=>Min(462,Seconds*30+1);
        public event Action TailStrike,GroundStrike,Completed;
        public string ShotName{
            get{
                if(rig==null)return "";
                int i=rig.starts.Length-1;
                float source=SourceFrame(Frame);
                while(i>0&&rig.starts[i]>source+.0001f)i--;
                return rig.labels[i];
            }
        }
        public Transform Performer=>fish;
        public Transform Vessel=>pot;
        public V Fluke=>rig.Point("tail.007");
        public V Finger=>rig.Tip;
        public Transform Kernel=>cheek;
        readonly List<UnityEngine.Object> pool=new();
        Transform reef,root,fish,foundation,shore,pot,stack,cheek,sky,surf,cloudIsland,little;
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
            frames[(int)channel]=SourceFrame(Abs(time-Round(time))<.00025f?Round(time)*.5f:frame);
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
        // Keep sub-frame time between updates so 60 Hz playback crosses each
        // contact on the same tick as an explicit seek to the rendered frame.
        double elapsed;
        void Advance(float dt){
            float old=Seconds;
            double next=elapsed+dt;
            Seek((float)next);
            elapsed=System.Math.Min(next,Duration);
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
            reef=Show("Reef chain",Shape(Islands.Distant(),"Reef chain"),painted,root,false);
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
            MakeRice(painted,whale);
            little=Show("炊烟 · 小鲸",whale,painted,root,false);
            var seed=new Seed(68291);
            for(int i=0;i<2;i++)whales[i]=Show("水鲸 "+i,whale,painted,root,false);
            var stone=new Sculpt();
            Stones(painted,ref stone);
            var block=Shape(stone,"Fractured marble");
            for(int i=0;i<rubble.Length;i++){
                rubble[i]=Show("破片 "+i,ChipMesh(i,block),painted,foundation);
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
            PrepareFoley();
        }
        public void SeekFrame(float oneBased)=>Seek((oneBased-1)/30);
        // A battle drives the timeline by ticks. Keep audio running between ticks
        // without starting the independent preview clock or sounding on editor seeks.
        public void SampleBattle(float seconds,float volume){
            Playing=false;
            soundLevel=Clamp01(volume);
            if(battleFrame<0 || !root || Seconds!=seconds)Seek(seconds);
            battleFrame=Time.frameCount;
        }
        public void Seek(float seconds){
            Prepare();
            Seconds=Clamp(seconds,0,Duration);
            elapsed=Seconds;
            ActiveTracks=0;
            float end=Min(Seconds,Duration-.0001f);
            float fallback=SourceFrame(1+end*30);
            for(int i=0;i<6;i++)frames[i]=fallback;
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
            // Use the retimed set track so the opponent appears only in the impact court.
            TargetVisible=stage==2 && f<333;
            bool returnView=f>=131&&f<144;
            Enable(fish,stage==0||returnView); Enable(shore,stage==0);Enable(foundation,stage==2);
            Enable(cloudIsland,returnView);Enable(pot,f<245||f>=289);
            Enable(reef,f<144||f>=245);
            float a=frames[(int)Part.Body];
            if(stage==0||returnView){
                fish.localScale=V.one;
                fish.localPosition=a<131||returnView?Y*.0306f:V.zero;
                rig.Pose(returnView?Min(a,143):a);
                if(returnView){
                    fish.localScale=cloudIsland.localScale;
                    fish.position=cloudIsland.TransformPoint(Y*.0306f);
                    Enable(cheek,false);
                }else Taste(a);
            }else Enable(cheek,false);
            float cameraFrame=frames[(int)Part.Lens];
            Shot lens=rig.Read(cameraFrame);
            if(f<131)ActionCamera(cameraFrame,ref lens);
            else if(f<245)SkyLens(cameraFrame,ref lens);
            else if(f<255)SeatCamera(cameraFrame,ref lens);
            else if(f<289)FaceCamera(cameraFrame,ref lens);
            else ImpactLens(cameraFrame,ref lens);
            V tremor=new V(Sin(3.93f*f),Sin(2.39f*f),Sin(5.61f*f));
            float force=(f<120?0:.037f*Pulse(f,120.8f,1.65f))+.052f*Pulse(f,167,3)+(f<334?0:.32f*Pulse(f,335,3)+.23f*Pulse(f,341,5));
            Q facing=Q.LookRotation(lens.aim,lens.up);
            Lens.transform.SetPositionAndRotation(lens.eye+facing*tremor*force*.27f,facing*Q.Euler(tremor*force*2.07f));
            sky.position=Lens.transform.position;
            float aspect=Max(.33f,Lens.aspect);
            float sensor=Max(20.25f,36/aspect);
            Lens.fieldOfView=2*Atan(.5f*sensor/lens.mm)*Rad2Deg;
            float v=frames[(int)Part.Vessel];
            Shot shot=rig.Read(v);
            if(f<131)shot.bowl.y+=.0306f;
            else if(f<245)SkyShot(v,ref shot);
            else if(f>=289)ImpactShot(v,ref shot);
            pot.SetLocalPositionAndRotation(shot.bowl,shot.turn);
            pot.localScale=V.one*shot.size;
            RiceShape(v,shot);
            Props(v,shot);
            if(stage==2)Breakers(f);
            float l=frames[(int)Part.Lighting];
            float flash=(l<120?0:.71f*Pulse(l,120.56f,1.1f))+(l<334?0:.49f*Pulse(l,334.7f,1.36f));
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
        public void Release(){
            Playing=false;
            battleFrame=-1;
            TargetVisible=false;
            if(clock&&clock.playableGraph.IsValid())clock.Stop();
            void Drop(UnityEngine.Object o){if(!o)return;if(Application.isPlaying)Destroy(o);else DestroyImmediate(o);}
            if(root){root.gameObject.SetActive(false);Drop(root.gameObject);}
            foreach(var o in pool)Drop(o);
            pool.Clear();paints.Clear();ears=null;root=null;Lens=null;rig=null;foam=null;paving=null;
        }
        void OnDisable()=>Release();
    }
}
