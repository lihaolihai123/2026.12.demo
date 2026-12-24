using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace BookProjectionLab {
    // Preview overlay only. Intentionally independent of health, input, networking and battle clocks.
    public sealed class BoundBookPreview : MonoBehaviour {
        public Shader character,geometry,book,ink;
        public Texture2D[] textures;
        public GameObject targetActor;
        public Shader costume;
        public AudioClip effect;
        AudioSource foley;
        public RenderTexture Output {get; private set;}
        public RenderTexture CapturedView=>drawing?.View;
        public RenderTexture InkView=>drawing?.Ink;
        public bool Muted {
            get=>foley&&foley.mute;
            set{if(foley)foley.mute=value;}
        }
        public int SourceFrame=>take?.Frame??0;
        public bool Playing {get;private set;}
        public bool loop;
        V2Take take;
        FoldedStage stage;
        BookProjection drawing,wide;
        double startTime;
        int warmup;
        bool overlay;
        public void Begin(Camera battle,Vector3 foot,Transform root=null,int width=1280,bool showOverlay=true,bool autoPlay=true){
            StopShow();
            try{
                take=new V2Take(character,textures,targetActor,costume);
                stage=new FoldedStage(geometry,book);
                drawing=new BookProjection(ink,2048,1152);
                wide=new BookProjection(ink,2560,1440);
                var environment=root?root:BookProjection.Discover(battle);
                stage.Capture(battle,foot,environment);
                drawing.Capture(battle,environment);
                wide.Capture(battle,environment,zoom:.38f);
                stage.Match(drawing,wide);
                take.StageColor=drawing.View;
                Output=new RenderTexture(width,width*9/16,24,RenderTextureFormat.ARGB32){antiAliasing=4};
                Output.Create();overlay=showOverlay;
                if(effect&&!foley){foley=gameObject.AddComponent<AudioSource>();foley.playOnAwake=false;foley.loop=false;}
                if(foley)foley.clip=effect;
                if(autoPlay)Replay();else Seek(V2Take.First);
            }catch{StopShow();throw;}
        }
        public void Pause(){
            Playing=false;
            if(foley)foley.Stop();
        }
        public void Seek(int frame){
            if(take==null)return;
            Pause();
            take.Draw(frame,stage,drawing.Ink,Output);
        }
        public void Replay(){
            if(take==null)return;
            Seek(V2Take.First);
            Resume();
        }
        public void Resume(){
            if(take==null)return;
            startTime=Time.realtimeSinceStartupAsDouble-V2Take.IndexOf(SourceFrame)/(double)V2Take.Rate;
            if(foley&&effect) {
                foley.time=Mathf.Min(effect.length-.001f,V2Take.IndexOf(SourceFrame)/(float)V2Take.Rate);
                foley.Play();
            }
            Playing=true;
        }
        void LateUpdate(){
            if(warmup>0 && --warmup==0){
                if(!Camera.main){Debug.LogWarning("Open a battle scene with a main camera.");Destroy(gameObject);return;}
                Begin(Camera.main,Vector3.zero);
                return;
            }
            if(!Playing)return;
            int index=(int)((Time.realtimeSinceStartupAsDouble-startTime)*V2Take.Rate);
            if(loop&&index>=V2Take.FrameCount){Replay();return;}
            int f=V2Take.SourceAt(index);
            if(!loop&&f>=V2Take.Last){Seek(V2Take.Last);return;}
            if(f!=SourceFrame)take.Draw(f,stage,drawing.Ink,Output);
        }
        void OnGUI(){
            if(!overlay||!Output)return;
            var depth=GUI.depth;GUI.depth=-3000;
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.blackTexture);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Output,ScaleMode.ScaleToFit,false);
            if(!Playing||Event.current.mousePosition.y>=Screen.height-54){
                float y=Screen.height-38;
                GUI.Box(new Rect(0,y-5,Screen.width,44),"");
                if(GUI.Button(new Rect(8,y,72,28),Playing?"暂停":"播放")){
                    if(Playing)Pause();else if(SourceFrame==V2Take.Last)Replay();else Resume();
                }
                if(GUI.Button(new Rect(84,y,60,28),"重播"))Replay();
                GUI.Label(new Rect(155,y+3,64,28),"F"+SourceFrame);
                int current=V2Take.IndexOf(SourceFrame);
                var value=GUI.HorizontalSlider(new Rect(205,y+8,Mathf.Max(10,Screen.width-365),24),current,0,V2Take.FrameCount-1);
                int next=Mathf.RoundToInt(value);
                if(next!=current)Seek(V2Take.SourceAt(next));
                if(foley&&GUI.Button(new Rect(Screen.width-145,y,60,28),foley.mute?"开声音":"静音"))foley.mute=!foley.mute;
                if(GUI.Button(new Rect(Screen.width-80,y,72,28),"退出"))StopShow();
            }
            GUI.depth=depth;
        }
        public void StopShow(){
            Playing=overlay=false;
            if(foley)foley.Stop();
            take?.Dispose();take=null;stage?.Dispose();stage=null;drawing?.Dispose();drawing=null;wide?.Dispose();wide=null;
            if(Output){Output.Release();Destroy(Output);Output=null;}
        }
        void OnDisable()=>StopShow();
#if UNITY_EDITOR
        const string Pending="BookProjectionLab.Pending";
        [MenuItem("Tools/恕不续写/播放当前地图的 V2 折页")]
        static void Launch(){
            if(!EditorApplication.isPlaying){
                if(EditorApplication.isPlayingOrWillChangePlaymode)return;
                SessionState.SetBool(Pending,true);
                EditorApplication.isPlaying=true;
            }else Create();
        }
        [InitializeOnLoadMethod]static void Watch(){
            EditorApplication.playModeStateChanged-=Entered;
            EditorApplication.playModeStateChanged+=Entered;
        }
        static void Entered(PlayModeStateChange state){
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){
                SessionState.EraseBool(Pending);
                Create();
            }else if(state==PlayModeStateChange.EnteredEditMode)SessionState.EraseBool(Pending);
        }
        public static BoundBookPreview Create(){
            var o=FindFirstObjectByType<BoundBookPreview>();
            if(!o)o=new GameObject("V2 · 立体折页预览").AddComponent<BoundBookPreview>();
            if(o.TryGetComponent<BookProjectionTest>(out var test)){
                test.Replay();
                return o;
            }
            o.StopShow();
            Shader Load(string name)=>AssetDatabase.LoadAssetAtPath<Shader>("Assets/BookProjectionProof/"+name+".shader");
            o.character=Load("BoundPortrait");o.geometry=Load("GeometricStage");o.book=Load("FolioBase");o.ink=Load("BookPage");
            o.textures=Array.ConvertAll(V2Take.TextureNames,name=>AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/EFStudio/Textures/"+name+".png"));
            o.targetActor=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/EFStudio/BigFish07.prefab");
            o.costume=Load("BookOpponent");
            o.effect=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/BookProjectionProof/Signature.wav");
            o.warmup=10;
            return o;
        }
#endif
    }
}
