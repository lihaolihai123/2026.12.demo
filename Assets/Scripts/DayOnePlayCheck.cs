#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using ArenaDemo;

[DefaultExecutionOrder(-100)]
public sealed class DayOnePlayCheck : MonoBehaviour
{
    const string RunKey="ArenaDemo.PlayCheck";
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run in batch mode.");
        EditorSceneManager.OpenScene("Assets/Scenes/Prototype.unity");
        SessionState.SetBool(RunKey,true);
        EditorApplication.delayCall += () => EditorApplication.delayCall += EditorApplication.EnterPlaymode;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Attach()
    {
        if (Application.isBatchMode && SessionState.GetBool(RunKey,false))
        {
            SessionState.EraseBool(RunKey);
            new GameObject("Smoke check").AddComponent<DayOnePlayCheck>();
        }
    }

    GameManager game;
    PrototypeHUD hud;
    Camera view;
    Keyboard keyboard;
    int frame;
    Vector3 initial;
    RenderTexture rt;
    Texture2D image;
    bool error;

    void Start()
    {
        game=FindFirstObjectByType<GameManager>();
        hud=FindFirstObjectByType<PrototypeHUD>();
        view=Camera.main;
        // Batch mode has no focused Game view. Route the test device to the player only in this process.
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
        keyboard=Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
        Time.captureFramerate=30;
        Application.logMessageReceived+=Record;
    }

    void Record(string message,string trace,LogType type)
    {
        if(type==LogType.Exception || type==LogType.Error || type==LogType.Assert) error=true;
    }

    void Assert(bool condition,string title)
    {
        if(!condition) throw new Exception("FAIL: "+title);
        Debug.Log("PASS: "+title);
    }

    void Capture(string file,int w=1280,int h=720)
    {
        if(!rt || rt.width!=w || rt.height!=h)
        {
            if(rt) {rt.Release();Destroy(rt);Destroy(image);}
            rt=new RenderTexture(w,h,24);
            image=new Texture2D(w,h,TextureFormat.RGB24,false);
        }
        var old=RenderTexture.active;
        view.targetTexture=rt;
        view.GetComponent<BattleCamera>().SendMessage("LateUpdate");
        foreach (int signX in new[] {-1,1})
        foreach (int signZ in new[] {-1,1})
        {
            var corner = view.WorldToViewportPoint(new Vector3(5*signX,0,5*signZ));
            if (corner.x<0 || corner.x>1 || corner.y<0 || corner.y>1)
                throw new Exception("Camera cropped arena at "+w+"x"+h);
        }
        Canvas.ForceUpdateCanvases();
        view.Render();
        RenderTexture.active=rt;
        image.ReadPixels(new Rect(0,0,w,h),0,0);
        image.Apply();
        File.WriteAllBytes("Logs/"+file+".png",image.EncodeToPNG());
        view.targetTexture=null;
        RenderTexture.active=old;
    }

    KeyboardState queued;
    void Press(params Key[] keys) => queued = new KeyboardState(keys);

    void Update()
    {
        InputSystem.QueueStateEvent(keyboard,queued);
        InputSystem.Update();
    }

    void LateUpdate()
    {
        try
        {
            var p=game.player.transform;
            var d=game.dummy.transform;
            switch(frame)
            {
                case 5:
                    initial=p.position;
                    Assert(initial==new Vector3(-2,0,0) && d.position==new Vector3(2,0,0),"spawn");
                    Assert(hud.DummyHealth==100,"initial HP");
                    Capture("arena");
                    Capture("aspect43",960,720);
                    Press(Key.W,Key.D);
                    break;
                case 35:
                    Assert(Mathf.Abs(Vector3.Distance(initial,p.position)-4)<.025f,"W+D speed 4m/s at "+p.position);
                    Press();
                    initial=p.position;
                    break;
                case 39:
                    Assert(initial==p.position,"stop");
                    Assert(Vector3.Dot(p.forward,(d.position-p.position).normalized)>.999f &&
                           Vector3.Dot(p.forward,d.forward)<-.999f,"facing");
                    Press(Key.K);
                    break;
                case 44:
                    Assert(hud.DummyHealth==90,"hold K once: "+hud.DummyHealth);
                    Press();
                    break;
                case 69:
                    Assert(hud.DummyHealth==0,"zero clamp");
                    Capture("zero");
                    Press(Key.R);
                    break;
                case 70:
                    Assert(hud.DummyHealth==100 && p.position==game.playerSpawn && d.position==game.dummySpawn,"R reset");
                    Press(Key.D);
                    break;
                case 105:
                    Assert(Mathf.Abs(p.position.x-1)<.001f,"D blocked at dummy "+p.position);
                    Press(Key.A);
                    break;
                case 155:
                    Assert(Mathf.Abs(p.position.x+4.5f)<.001f,"A left bound");
                    Press(Key.S);
                    break;
                case 200:
                    Assert(Mathf.Abs(p.position.z+4.5f)<.001f,"S bottom bound");
                    Press();
                    game.Simulate(Vector2.one,5f);
                    Assert((p.position-new Vector3(4.5f,0,4.5f)).magnitude<.001f,"top/right bounds");
                    game.ResetRound();
                    game.Simulate(Vector2.right,10f);
                    Assert(Mathf.Abs(p.position.x-1)<.001f,"no tunneling");
                    game.ResetRound();
                    var rng=new System.Random(2026);
                    for(int i=0;i<2500;i++)
                    {
                        game.Simulate(new Vector2((float)rng.NextDouble()*2-1,(float)rng.NextDouble()*2-1),.13f);
                        if(Mathf.Max(Mathf.Abs(p.position.x),Mathf.Abs(p.position.z))>4.501f ||
                            Vector3.Distance(p.position,d.position)<.999f) throw new Exception("invalid position "+p.position);
                    }
                    Assert(!error,"2500 steps and no runtime errors");
                    Debug.Log("ARENA PASS");
                    EditorApplication.Exit(0);
                    break;
            }
            if(frame>=45 && frame<=67) { if(frame%2==1) Press(Key.K); else Press(); }
            frame++;
        }
        catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
    }
}
#endif
