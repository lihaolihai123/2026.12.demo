using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Cd.Duel.Editor
{
    internal static class RefreshArenaThumbnails
    {
        const string Menu = "Tools/场景/更新三张对战地图预览图";
        const string SeasonalMenu = "Tools/场景/更新季节场地预览图";
        // The stage picker also uses this texture as its full 1280×720 backdrop.
        const int Width = 1280, Height = 720;
        static readonly string[] Stages = { "SunsetShrine", "CyberSakura", "RomanColosseum" };
        static readonly string[] SeasonalStages = { "PeachWeir", "GlacierWatch" };

        [MenuItem(Menu, true)]
        [MenuItem(SeasonalMenu, true)]
        static bool CanRefresh() => !EditorApplication.isPlayingOrWillChangePlaymode &&
                                    !EditorApplication.isCompiling && !EditorApplication.isUpdating;

        [MenuItem(Menu)]
        static void Refresh() => RefreshStages(Stages);

        [MenuItem(SeasonalMenu)]
        public static void RefreshSeasonal() => RefreshStages(SeasonalStages);

        static void RefreshStages(string[] stages)
        {
            if (!CanRefresh()) return;
            const string title = "更新对战地图预览图";
            try
            {
                var paths = stages.Select(name => $"Assets/Art/UI/Lobby/{name}.jpg").ToArray();
                var originals = paths.Select(File.ReadAllBytes).ToArray();
                var images = new byte[stages.Length][];
                for (int i = 0; i < stages.Length; i++)
                {
                    string path = $"Assets/Scenes/{stages[i]}.unity";
                    var open = SceneManager.GetSceneByPath(path);
                    if (open.IsValid() && open.isDirty)
                        throw new InvalidOperationException($"{stages[i]} 有未保存的修改，请先保存或撤销后再更新预览图。");
                    if (!File.Exists(paths[i] + ".meta") || new FileInfo(paths[i]).IsReadOnly)
                        throw new IOException($"图片只读或缺少 .meta 文件：{paths[i]}");
                    if (!Application.isBatchMode) EditorUtility.DisplayProgressBar(title, stages[i], i / (float)stages.Length);
                    images[i] = Capture(path);
                }

                // Render the whole set first. Preserve existing GUIDs on a refresh.
                int writing = 0;
                try
                {
                    for (; writing < paths.Length; writing++)
                        File.WriteAllBytes(paths[writing], images[writing]);
                }
                catch
                {
                    for (int i = 0; i <= writing; i++)
                        File.WriteAllBytes(paths[i], originals[i]);
                    throw;
                }
                foreach (string path in paths) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                Debug.Log($"已更新 {stages.Length} 张 {Width}×{Height} 对战地图预览图，位于 Assets/Art/UI/Lobby。");
            }
            catch (Exception error)
            {
                if (Application.isBatchMode) throw;
                Debug.LogException(error);
                EditorUtility.DisplayDialog(title, error.Message, "确定");
            }
            finally { if (!Application.isBatchMode) EditorUtility.ClearProgressBar(); }
        }

        static byte[] Capture(string path)
        {
            // This opens a disposable copy, even when the source scene is already open.
            var preview = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var roots = preview.GetRootGameObjects();
                var duel = roots.SelectMany(go => go.GetComponentsInChildren<CloudeDuel>()).SingleOrDefault();
                var scenery = roots.SelectMany(go => go.GetComponentsInChildren<ArenaAnimationPlayer>()).SingleOrDefault();
                var seasonal = roots.SelectMany(go => go.GetComponentsInChildren<WatershedMotion>()).SingleOrDefault();
                Component stage = scenery ? (Component)scenery : seasonal;
                if (!duel || !duel.TryGetComponent<Camera>(out var camera) || !stage ||
                    !stage.GetComponentsInChildren<Renderer>().Any(r => r.enabled))
                    throw new InvalidOperationException($"{path} 缺少对战相机或可渲染的场景，请检查场景模型导入。");

                foreach (var root in roots)
                {
                    if (root.name == "Player Markers") root.SetActive(false);
                    foreach (var canvas in root.GetComponentsInChildren<Canvas>()) canvas.enabled = false;
                }
                if (scenery) SampleOpeningFrame(scenery);
                // Both gates start closed. WatershedMotion normally hides these streams in Awake.
                if (seasonal && !seasonal.winter)
                    foreach (var r in seasonal.GetComponentsInChildren<MeshRenderer>())
                        if (r.name.StartsWith("Chute", StringComparison.Ordinal)) r.enabled = false;
                camera.enabled = false;
                camera.scene = preview;
                camera.aspect = Width / (float)Height;
                if (!Unsupported.SetOverrideLightingSettings(preview))
                    throw new InvalidOperationException($"无法切换到 {path} 的场景光照。");
                try { return Render(camera); }
                finally { Unsupported.RestoreOverrideLightingSettings(); }
            }
            finally
            {
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        // The regular ArenaAnimationPlayer clock only runs in Play Mode.
        static void SampleOpeningFrame(ArenaAnimationPlayer scenery)
        {
            using var data = new SerializedObject(scenery);
            int fps = data.FindProperty("sourceFps").intValue;
            var loops = data.FindProperty("loops");
            if (fps <= 0 || loops.arraySize == 0)
                throw new InvalidOperationException($"{scenery.name} 场景动画设置不完整。");
            float time = data.FindProperty("firstFrame").intValue / (float)fps;
            for (int i = 0; i < loops.arraySize; i++)
            {
                var clips = loops.GetArrayElementAtIndex(i).FindPropertyRelative("clips");
                for (int j = 0; j < clips.arraySize; j++)
                {
                    var clip = clips.GetArrayElementAtIndex(j).objectReferenceValue as AnimationClip;
                    if (!clip) throw new InvalidOperationException($"{scenery.name} 有缺失的背景动画。");
                    clip.SampleAnimation(scenery.gameObject, time);
                }
            }
        }

        static byte[] Render(Camera camera)
        {
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Width * 2, Height * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture preview = null;
            bool previousWrite = GL.sRGBWrite;
            Texture2D image = null;
            try
            {
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(camera, request))
                    throw new InvalidOperationException("当前渲染管线不支持相机渲染请求，请检查项目的 URP 设置。");
                RenderPipeline.SubmitRenderRequest(camera, request);
                // One bilinear sample at the midpoint averages each 2×2 block.
                preview = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                target.filterMode = FilterMode.Bilinear;
                GL.sRGBWrite = preview.sRGB;
                Graphics.Blit(target, preview);
                RenderTexture.active = preview;
                image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                var pixels = image.GetPixels32();
                var first = pixels[0];
                if (pixels.All(p => p.r == first.r && p.g == first.g && p.b == first.b))
                    throw new InvalidOperationException($"{camera.gameObject.scene.name} 渲染结果为空。");
                return image.EncodeToJPG(95);
            }
            finally
            {
                camera.targetTexture = null;
                GL.sRGBWrite = previousWrite;
                RenderTexture.active = previous;
                if (preview) RenderTexture.ReleaseTemporary(preview);
                RenderTexture.ReleaseTemporary(target);
                if (image) UnityEngine.Object.DestroyImmediate(image);
            }
        }
    }
}
