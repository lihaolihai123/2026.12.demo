using System.Collections;
using System.IO;
using System.Linq;
using BookProjectionLab;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

public class BookProjectionTestChecks
{
    static IEnumerator WaitForCapture(BookProjectionTest viewer)
    {
        for (int i=0; i<60 && !viewer.Ready; ++i) yield return null;
        Assert.IsTrue(viewer.Ready, "The test stage did not finish its map capture.");
    }

    static Color32[] Read(RenderTexture source, string name)
    {
        Assert.IsTrue(source && source.IsCreated());
        var prev = RenderTexture.active;
        var frame = new Texture2D(source.width, source.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = source;
            frame.ReadPixels(new Rect(0,0,source.width,source.height),0,0,false);
            var folder = Directory.CreateDirectory("Library/BookTestScene");
            File.WriteAllBytes(Path.Combine(folder.FullName,name+".png"), frame.EncodeToPNG());
            return frame.GetPixels32();
        }
        finally { RenderTexture.active = prev; Object.Destroy(frame); }
    }

    [UnityTest]
    public IEnumerator StandalonePreview()
    {
        EditorSceneManager.OpenScene(BookProjectionTest.ScenePath);
        yield return new EnterPlayMode();
        var viewer = Object.FindFirstObjectByType<BookProjectionTest>();
        Assert.IsNotNull(viewer);
        yield return WaitForCapture(viewer);
        Assert.AreEqual(0,viewer.CurrentMap);
        Assert.IsTrue(viewer.Player.Playing);
        double firstDeadline = Time.realtimeSinceStartupAsDouble + 2;
        while(viewer.Player.SourceFrame == 1 && Time.realtimeSinceStartupAsDouble < firstDeadline) yield return null;
        Assert.Greater(viewer.Player.SourceFrame,1);
        Assert.AreEqual(3,viewer.stages.Length);
        Assert.AreEqual(1,Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length);
        Assert.AreEqual(viewer.battle,Camera.main);
        Assert.IsFalse(viewer.battle.GetComponents<MonoBehaviour>().Any(b=>b.GetType().Name=="CloudeDuel"));
        viewer.Seek(47);
        viewer.Step(1);
        Assert.AreEqual(203,viewer.Player.SourceFrame);
        viewer.Step(-1);
        Assert.AreEqual(47,viewer.Player.SourceFrame);
        Assert.IsFalse(viewer.Player.Playing);
        viewer.Player.Muted=true;
        viewer.Seek(221);
        Color32[] previous=null;
        for (int i=0;i<viewer.stages.Length;++i)
        {
            viewer.SelectMap(i);
            yield return WaitForCapture(viewer);
            Assert.AreEqual(i,viewer.CurrentMap);
            Assert.AreEqual(1,viewer.stages.Count(s=>s.environment.gameObject.activeInHierarchy));
            Assert.AreSame(viewer.stages[i].sun,RenderSettings.sun);
            Assert.IsTrue(viewer.Player.Muted);
            Assert.IsFalse(viewer.Player.Playing);
            Assert.AreEqual(221,viewer.Player.SourceFrame);
            viewer.Show(BookProjectionTest.View.Original);
            Assert.AreSame(viewer.Player.CapturedView,viewer.Display);
            Read(viewer.Player.CapturedView,"Original"+i);
            viewer.Show(BookProjectionTest.View.Ink);
            Assert.AreSame(viewer.Player.InkView,viewer.Display);
            viewer.Show(BookProjectionTest.View.Film);
            Assert.AreSame(viewer.Player.Output,viewer.Display);
            var pixels=Read(viewer.Player.Output,"Film"+i);
            if (previous!=null)
            {
                int changed=0;
                for(int j=0;j<pixels.Length;j++)
                    if(Mathf.Abs(pixels[j].r-previous[j].r)+Mathf.Abs(pixels[j].g-previous[j].g)+Mathf.Abs(pixels[j].b-previous[j].b)>45)
                        ++changed;
                Assert.Greater(changed,pixels.Length/100,"Map content did not change");
            }
            previous=pixels;
        }
        viewer.Replay();
        Assert.AreEqual(1,viewer.Player.SourceFrame);
        Assert.IsTrue(viewer.Player.Playing);
        viewer.SelectMap(0);
        yield return WaitForCapture(viewer);
        Assert.IsTrue(viewer.Player.Playing);
        viewer.Show(BookProjectionTest.View.Original);
        Assert.IsFalse(viewer.Player.Playing);
        viewer.Seek(V2Take.Last);
        viewer.Player.loop=true;
        viewer.Player.Resume();
        double deadline=Time.realtimeSinceStartupAsDouble+2;
        while(viewer.Player.SourceFrame==V2Take.Last && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
        Assert.Less(viewer.Player.SourceFrame, V2Take.Last);
        Assert.IsTrue(viewer.Player.Playing);
        viewer.enabled = false;
        Assert.IsNull(viewer.Player.Output);
        yield return new ExitPlayMode();
    }
}
