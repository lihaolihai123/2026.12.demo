using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;
using BookProjectionLab;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Object=UnityEngine.Object;

public sealed class BookSceneChecks
{
    const BindingFlags Any=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static string Dir=>Path.GetFullPath("Library/FolioChecks");
    [UnityTest] public IEnumerator Gorge()=>Inspect("AutumnGorge");
    [UnityTest] public IEnumerator Weir()=>Inspect("PeachWeir");
    [UnityTest] public IEnumerator Ice()=>Inspect("GlacierWatch");
    [Test] public void UnregisteredStage(){
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        try {
            var go=new GameObject("Lens",typeof(Camera));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
            var lens=go.GetComponent<Camera>();
            var environment=new GameObject("Procedural level");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(environment,scene);
            Assert.Throws<System.InvalidOperationException>(()=>BookProjection.Discover(lens));
            for(int n=0;n<6;n++)GameObject.CreatePrimitive(PrimitiveType.Cube).transform.SetParent(environment.transform);
            Assert.AreSame(environment.transform,BookProjection.Discover(lens));
            var group=environment.AddComponent<LODGroup>();
            var parts=environment.GetComponentsInChildren<Renderer>();
            group.SetLODs(new[]{new LOD(.45f,new[]{parts[0]}),new LOD(.08f,new[]{parts[1]})});
            using(var stage=new FoldedStage(GetShader("GeometricStage"),GetShader("FolioBase"))){
                stage.Capture(lens,Vector3.zero);
                Assert.AreEqual(5,stage.Parts);
                Assert.AreEqual(60,stage.SourceTriangles);
                Assert.AreEqual(5,stage.SharedAcrossSpine);
                var rt=new RenderTexture(480,300,24,RenderTextureFormat.ARGB32);
                var prev=RenderTexture.active;
                var img=new Texture2D(480,300,TextureFormat.RGB24,false);
                Color32[] Pixels(float height){
                    Frame(stage,rt,12,0,27,1,height);
                    RenderTexture.active=rt;
                    img.ReadPixels(new Rect(0,0,480,300),0,0,false);RenderTexture.active=prev;
                    return img.GetPixels32();
                }
                try {
                    rt.Create();
                    var full=Pixels(1);
                    var blank=Pixels(0);
                    Assert.Greater(full.Where((p,i)=>!p.Equals(blank[i])).Count(),200);
                }finally{RenderTexture.active=prev;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(img);}
            }
            var sibling=new GameObject("Streaming scenery");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sibling,scene);
            var one=environment.AddComponent<BookEnvironmentRoot>();
            var two=sibling.AddComponent<BookEnvironmentRoot>();
            Assert.Throws<System.InvalidOperationException>(()=>BookProjection.Discover(lens));
            two.enabled=false;
            Assert.AreSame(one.transform,BookProjection.Discover(lens));
        } finally { EditorSceneManager.CloseScene(scene,true); }
    }
    static Color32[] Save(RenderTexture t,string id){
        var prev=RenderTexture.active;
        var im=new Texture2D(t.width,t.height,TextureFormat.RGB24,false);
        try{
            RenderTexture.active=t;
            im.ReadPixels(new Rect(0,0,t.width,t.height),0,0);im.Apply();
            File.WriteAllBytes(Path.Combine(Dir,id+".png"),im.EncodeToPNG());
            return im.GetPixels32();
        }finally{RenderTexture.active=prev;Object.Destroy(im);}
    }
    static IEnumerator Inspect(string key)
    {
        EditorSceneManager.OpenScene("Assets/Scenes/"+key+".unity");
        yield return new EnterPlayMode();
        yield return CaptureStage();
        yield return new ExitPlayMode();
    }
    public static void Frame(FoldedStage live,RenderTexture target,float angle,float yaw=0,float tilt=27f,float zoom=1f,float height=-1f){
        var center=new Vector3(0,.185f+Mathf.Sin(angle*Mathf.Deg2Rad)*.62f,.01f);
        var look=Quaternion.Euler(tilt,yaw,0);
        var eye=center-look*Vector3.forward*((5.05f+Mathf.Sin(angle*Mathf.Deg2Rad)*.85f)/zoom);
        var view=Matrix4x4.TRS(eye,look,new Vector3(1,1,-1)).inverse;
        var proj=Matrix4x4.Perspective(27,(float)target.width/target.height,.15f,26);
        live.Render(target,view,proj,angle,height);
    }
    static Shader GetShader(string id){
        var s=AssetDatabase.LoadAssetAtPath<Shader>("Assets/BookProjectionProof/"+id+".shader");
        Assert.IsNotNull(s);
        Assert.IsFalse(ShaderUtil.ShaderHasError(s));
        return s;
    }
    static void Prove(Camera cam,string prefix,Transform source){
        using(var live=new FoldedStage(GetShader("GeometricStage"),GetShader("FolioBase"))){
            live.Capture(cam,Vector3.zero);
            Assert.AreSame(source,live.Environment);
            Assert.Greater(live.SharedAcrossSpine,0);
            Assert.Greater(live.SourceTriangles,0);
            Debug.Log($"FOLIO {prefix} {live.Parts} parts {live.MeshDrawsPerPass} stage draws/pass {live.SourceTriangles} tris {live.SharedAcrossSpine} span");
            var target=new RenderTexture(2000,1250,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            target.Create();
            try {
                int occupied=0;
                foreach(int angle in new[]{12,36,61})foreach(int side in new[]{-35,0,35}) {
                    float tilt=side==0?28:22;
                    float scale=side==0?1:.95f;
                    Frame(live,target,angle,side,tilt,scale);
                    var sample=Save(target,prefix+"_"+angle+"_"+side);
                    if(angle==36 && side==0){
                        Frame(live,target,angle,side,tilt,scale,0);
                        var blank=Save(target,prefix+"_binding");
                        for(int n=0;n<sample.Length;n++)
                            if(Mathf.Abs(sample[n].r-blank[n].r)+Mathf.Abs(sample[n].g-blank[n].g)+Mathf.Abs(sample[n].b-blank[n].b)>38)occupied++;
                        Assert.Greater(occupied,sample.Length/12,"Missing arena geometry");
                    }
                }
                Assert.AreEqual(1f,FoldedStage.Retraction(36));
                Assert.AreEqual(0f,FoldedStage.Retraction(89));
                File.WriteAllText(Path.Combine(Dir,prefix+"_geo.tsv"),$"{prefix}\t{live.Parts}\t{live.MeshDrawsPerPass}\t{live.SourceTriangles}\t{live.SharedAcrossSpine}\t{occupied}\n");
                if(prefix.EndsWith("_12") && System.Environment.GetEnvironmentVariable("FOLIO_MOVIE")=="1")Movie(live,prefix);
            }finally{target.Release();Object.Destroy(target);}
        }
    }

    static void Movie(FoldedStage live,string prefix){
        const int W=1600,H=1000,N=180;
        var rt=new RenderTexture(W,H,24,RenderTextureFormat.ARGB32){antiAliasing=4};
        var im=new Texture2D(W,H,TextureFormat.RGB24,false);
        rt.Create();var prev=RenderTexture.active;
        try {
            using(var file=File.Open(Path.Combine(Dir,prefix+".rgb"),FileMode.Create,FileAccess.Write)){
                var rect=new Rect(0,0,W,H);
                for(int i=0;i<N;i++){
                    float t=(float)i/(N-1);
                    float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
                    float fold=9+27*Ease(.08f,.5f)+54*Ease(.64f,.974f);
                    float yaw=-37+74*Ease(-.04f,.76f)+18*Ease(.73f,.99f);
                    float pitch=18+12*Ease(0,.42f)-10*Ease(.50f,.95f);
                    float zoom=.935f+.078f*Ease(.19f,.45f)-.078f*Ease(.47f,.71f)+.09f*Ease(.75f,.99f);
                    Frame(live,rt,fold,yaw,pitch,zoom);
                    RenderTexture.active=rt;
                    im.ReadPixels(rect,0,0,false);
                    RenderTexture.active=prev;
                    var bytes=im.GetRawTextureData();
                    file.Write(bytes,0,bytes.Length);
                }
            }
        }finally{ RenderTexture.active=prev;rt.Release();Object.Destroy(rt);Object.Destroy(im); }
    }

    static IEnumerator CaptureStage(){
        var key=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        Directory.CreateDirectory(Dir);
        for(int i=0;i<12;i++)yield return null;
        var cam=Camera.main;
        Assert.IsTrue(cam && cam.GetComponent("CloudeDuel"));
        var source=BookProjection.Discover(cam);
        var driver=source.GetComponents<MonoBehaviour>().First(r=>r.GetType().GetField("duel",Any)!=null);
        var timer=driver.GetType().GetField("seconds",Any)??driver.GetType().GetField("clock",Any);
        Assert.IsNotNull(timer);
        var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/BookProjectionProof/BookPage.shader");
        Assert.IsNotNull(shader);
        Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
        string label=source.name;
        source.name="Unnamed arena";
        // Fix test framing only; the general capture path reads the supplied camera.
        cam.aspect=16f/9;
        var renderers=source.GetComponentsInChildren<MeshRenderer>();
        var layers=renderers.Select(r=>r.gameObject.layer).ToArray();
        Color32[] first=null;
        Matrix4x4[] previous=null;
        using(var book=new BookProjection(shader)){
            foreach(int phase in new[]{2,12}) {
                timer.SetValue(driver,(float)phase);
                yield return null;
                var matrices=renderers.Select(r=>r.localToWorldMatrix).ToArray();
                var prefix=key+"_"+phase;
                var location=cam.transform.position;
                var target=cam.targetTexture;
                book.Capture(cam);
                Assert.AreSame(source,book.Source);
                Assert.AreEqual(location,cam.transform.position);
                Assert.AreEqual(target,cam.targetTexture);
                Assert.IsTrue(layers.SequenceEqual(renderers.Select(r=>r.gameObject.layer)));
                Assert.IsTrue(matrices.SequenceEqual(renderers.Select(r=>r.localToWorldMatrix)));
                Assert.Greater(book.DrawCount,0);
                Save(book.View,prefix+"_rgb");
                var ink=Save(book.Ink,prefix+"_ink");

                int dark=ink.Count(c=>c.r<150);
                Assert.Greater(dark,500);Assert.Less(dark,ink.Length*0.85);
                Prove(cam,prefix,source);
                Assert.IsTrue(layers.SequenceEqual(renderers.Select(r=>r.gameObject.layer)));
                Assert.IsTrue(matrices.SequenceEqual(renderers.Select(r=>r.localToWorldMatrix)));
                int different=0, changed=0;
                if (first!=null){
                    for(int j=0;j<first.Length;j++)if(Mathf.Abs(first[j].r-ink[j].r)>28)different++;
                    changed=matrices.Where((p,i)=>p!=previous[i]).Count();
                    Assert.Greater(different,400);Assert.Greater(changed,0);
                }
                first=ink;previous=matrices;
                string msg=$"{key}\t{phase}\t{label}\t{book.PartCount}\t{book.DrawCount}\t{dark}\t{different}\t{changed}\t{Application.unityVersion}";
                Debug.Log("BOOKTAP "+msg); File.WriteAllText(Path.Combine(Dir,prefix+".tsv"),msg+"\n");
            }
            // Prove safe behavior in an unregistered, ambiguous arrangement.
            var dummy=new GameObject("Decoy stage");
            for(int n=0;n<5;n++){
                var o=new GameObject("Second root",typeof(MeshRenderer));
                o.transform.SetParent(dummy.transform);
            }
            try {
                Assert.Throws<System.InvalidOperationException>(()=>BookProjection.Discover(cam));
                source.gameObject.AddComponent<BookEnvironmentRoot>();
                Assert.AreSame(source,BookProjection.Discover(cam));
                cam.aspect=32f/9;cam.ResetProjectionMatrix();
                book.Capture(cam,null,.75f);
                Assert.AreSame(source,book.Source);
                Assert.IsTrue(layers.SequenceEqual(renderers.Select(r=>r.gameObject.layer)));
                var edge=Save(book.Ink,key+"_wide_right");
                Assert.Greater(edge.Count(c=>c.r<150),500);
            }finally{ Object.Destroy(dummy); }
        }
        source.name=label;
        yield return null;
    }
}
