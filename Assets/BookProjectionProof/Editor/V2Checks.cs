using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;
using BookProjectionLab;
using Object=UnityEngine.Object;

public class V2Checks {
    static string Folder=>Path.GetFullPath("Library/V2FilmChecks");
    public static Shader Load(string label){
        var s=AssetDatabase.LoadAssetAtPath<Shader>("Assets/BookProjectionProof/"+label+".shader");
        Assert.IsTrue(s && s.isSupported && !ShaderUtil.ShaderHasError(s),label);
        return s;
    }
    public static Texture2D[] Maps(){
        var maps=new Texture2D[V2Take.TextureNames.Length];
        for(int i=0;i<maps.Length;i++){
            string src="Assets/EFStudio/Textures/"+V2Take.TextureNames[i]+".png";
            maps[i]=AssetDatabase.LoadAssetAtPath<Texture2D>(src);Assert.IsNotNull(maps[i],src);
        }
        return maps;
    }
    [UnityTest]public IEnumerator Autumn()=>Play("AutumnGorge");
    [UnityTest]public IEnumerator Spring()=>Play("PeachWeir");
    [UnityTest]public IEnumerator Winter()=>Play("GlacierWatch");
    [Test]public void DirectCut(){
        Assert.AreEqual(295,V2Take.FrameCount);
        Assert.AreEqual(1,V2Take.SourceAt(0));
        Assert.AreEqual(47,V2Take.SourceAt(46));
        Assert.AreEqual(203,V2Take.SourceAt(47));
        Assert.AreEqual(450,V2Take.SourceAt(294));
        for(int i=0;i<V2Take.FrameCount;i++){
            int f=V2Take.SourceAt(i);
            Assert.IsTrue(f<=47||f>=203);
            Assert.AreEqual(i,V2Take.IndexOf(f));
        }
        for(int f=48;f<=202;f++)Assert.AreEqual(47,V2Take.IndexOf(f));
    }
    [UnityTest]public IEnumerator Controls(){
        EditorSceneManager.OpenScene("Assets/Scenes/PeachWeir.unity");
        yield return new EnterPlayMode();
        var p=BoundBookPreview.Create();
        for(int i=0;i<14;i++)yield return null;
        Assert.NotNull(p.Output);
        Assert.IsNotNull(p.effect);
        Assert.AreEqual(V2Take.FrameCount/(float)V2Take.Rate,p.effect.length,.002f);
        Assert.IsTrue(p.GetComponent<AudioSource>().clip==p.effect);
        Assert.IsTrue(p.Playing);
        p.Seek(47);
        Assert.AreEqual(47,p.SourceFrame);
        p.Resume();
        double cutDeadline=Time.realtimeSinceStartupAsDouble+1;
        while(p.SourceFrame==47 && Time.realtimeSinceStartupAsDouble<cutDeadline)yield return null;
        Assert.GreaterOrEqual(p.SourceFrame,203);
        p.Seek(48);
        Assert.AreEqual(203,p.SourceFrame);
        p.Seek(335);
        Assert.IsFalse(p.Playing);
        Assert.AreEqual(335,p.SourceFrame);
        p.Resume();
        double deadline=Time.realtimeSinceStartupAsDouble+1.0;
        while(p.SourceFrame==335 && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        Assert.Greater(p.SourceFrame,335);
        p.Seek(450);
        Assert.AreEqual(450,p.SourceFrame);
        p.Replay();
        Assert.AreEqual(1,p.SourceFrame);
        Assert.IsTrue(p.Playing);
        p.StopShow();
        Assert.IsNull(p.Output);Assert.IsFalse(p.Playing);
        Object.Destroy(p.gameObject);
        yield return null;
        yield return new ExitPlayMode();
    }

    static IEnumerator Play(string key){
        EditorSceneManager.OpenScene("Assets/Scenes/"+key+".unity");
        yield return new EnterPlayMode();
        for(int i=0;i<12;i++)yield return null;
        var cam=Camera.main;
        var root=BookProjection.Discover(cam);
        var pose=cam.transform.localToWorldMatrix;
        cam.aspect=16/9f;
        var targetActor=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/EFStudio/BigFish07.prefab");
        Assert.IsNotNull(targetActor);
        using(var take=new V2Take(Load("BoundPortrait"),Maps(),targetActor,Load("BookOpponent")))
        using(var ink=new BookProjection(Load("BookPage"),2048,1152))
        using(var wide=new BookProjection(Load("BookPage"),2560,1440))
        using(var scene=new FoldedStage(Load("GeometricStage"),Load("FolioBase"))){
            scene.Capture(cam,Vector3.zero);
            ink.Capture(cam);
            wide.Capture(cam,root,zoom:.38f);
            scene.Match(ink,wide);
            take.StageColor=ink.View;
            Assert.AreSame(root,scene.Environment);
            Assert.AreSame(root,ink.Source);
            Run(take,scene,ink.Ink,cam.gameObject.scene.name);
            Assert.AreEqual(pose,cam.transform.localToWorldMatrix);
        }
        yield return new ExitPlayMode();
    }
    static readonly int[] keys={1,8,18,28,39,47,203,204,210,216,221,226,235,257,276,296,301,316,327,328,335,340,344,346,349,353,357,358,360,361,362,363,364,365,366,367,368,369,370,371,372,373,374,375,376,377,378,379,380,381,382,383,384,385,386,387,388,390,405,414,430,450};
    static void Run(V2Take take,FoldedStage stage,RenderTexture ink,string key){
        Directory.CreateDirectory(Folder);
        bool movie=System.Environment.GetEnvironmentVariable("BOOK_CAPTURE")=="film";
        int w=movie?2560:1280,h=movie?1440:720;
        var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){antiAliasing=4};
        var image=new Texture2D(w,h,TextureFormat.RGB24,false);
        var prev=RenderTexture.active;
        rt.Create();
        byte[] bytes=new byte[w*h*3];
        var rect=new Rect(0,0,w,h);
        using var file=movie?File.Create(Path.Combine(Folder,key+".rgb")):null;
        using var report=File.CreateText(Path.Combine(Folder,key+".tsv"));
        report.WriteLine("frame\tactorMeshes\tactorDraws\tmapParts\tmapTriangles\tpageLift\tminiHeight\tlumaRange");
        try{
            for(int cut=0;cut<V2Take.FrameCount;cut++){
                int f=V2Take.SourceAt(cut);
                bool keep=System.Array.IndexOf(keys,f)>=0;
                if(!keep&&!movie)continue;
                take.Draw(f,stage,ink,rt);
                Assert.AreEqual(f,take.Frame);
                if(f<358||f>=382)Assert.Greater(take.Drawn,10);
                bool visible=f<=47 || f>=203&&f<=300 || f>=328&&f<358 || f>=382;
                Assert.AreEqual(visible?24:0,take.Skinned);
                RenderTexture.active=rt;
                image.ReadPixels(rect,0,0,false);RenderTexture.active=prev;
                image.GetRawTextureData<byte>().CopyTo(bytes);
                if(keep)File.WriteAllBytes(Path.Combine(Folder,key+"_"+f+".png"),image.EncodeToPNG());
                file?.Write(bytes,0,bytes.Length);
                if(f==203||f==216||f==316||f==335||f==353){
                    take.Draw(f,stage,ink,rt,false);
                    RenderTexture.active=rt;
                    image.ReadPixels(rect,0,0,false);RenderTexture.active=prev;
                    var off=image.GetRawTextureData<byte>();
                    int delta=0;
                    for(int j=0;j<bytes.Length;j+=3)if(Mathf.Abs(bytes[j]-off[j])+Mathf.Abs(bytes[j+1]-off[j+1])+Mathf.Abs(bytes[j+2]-off[j+2])>36)delta++;
                    if(f==353)Assert.AreEqual(0,delta,"No remaining stage after close");
                    else Assert.Greater(delta,w*h/400,"Stage missing at "+f);
                    Debug.Log($"BOOKAREA {key} {f} {delta} / {w*h}");
                }
                int low=765,high=0;
                for(int i=0;i<bytes.Length-3;i+=519){
                    int c=bytes[i]+bytes[i+1]+bytes[i+2];
                    low=Mathf.Min(low,c);high=Mathf.Max(high,c);
                }
                if(f<358||f>=390)Assert.Greater(high-low,160,"Blank frame "+f);
                report.WriteLine($"{f}\t{take.Skinned}\t{take.Drawn}\t{stage.Parts}\t{stage.SourceTriangles}\t{take.Points[6].m23:F6}\t{take.Points[7].GetColumn(2).magnitude:F6}\t{high-low}");
            }
            Debug.Log($"BOUND {key} / {stage.Parts} parts / {stage.SourceTriangles} triangles / motion F1-47 / F203-450 movie={movie}");
        }finally{
            RenderTexture.active=prev;rt.Release();Object.Destroy(rt);Object.Destroy(image);
        }
    }
}
