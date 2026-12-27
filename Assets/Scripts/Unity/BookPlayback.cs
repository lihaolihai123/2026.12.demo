using BookProjectionLab;
using Cd.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Cd.Duel
{
    // Both the cut and sound follow local combat time. The overlay sorts below the pause menu.
    internal sealed class BookPlayback
    {
        readonly Camera arena;
        readonly Canvas hud;
        readonly Transform environment;
        readonly CloudeBookAssets assets;
        V2Take take;
        FoldedStage stage;
        BookProjection drawing, wide;
        RenderTexture output;
        internal RawImage Picture { get; private set; }
        internal Vector2 TipViewport => take.TipViewport;
        GameObject overlay;
        AudioSource sound;
        int oldMask;
        bool hidden, hudWasEnabled;

        public BookPlayback(Camera camera, DuelHud display, Transform root)
        {
            arena = camera;
            hud = display ? display.GetComponent<Canvas>() : null;
            environment = root;
            assets = Resources.Load<CloudeBookAssets>("CloudeBook");
        }

        void Begin(GameObject target)
        {
            if (!assets) throw new System.InvalidOperationException("缺少 CloudeBook 演出资源。");
            take = new V2Take(assets.character, assets.textures, target, assets.costume);
            var root = environment ? environment : BookProjection.Discover(arena);
            var center = new Vector3(arena.transform.position.x, 0, 0);
            // The street is a camera-relative quad. The other stages use their world meshes.
            float width = arena.orthographic ? arena.orthographicSize * 16f / 9f : 13.65f;
            stage = new FoldedStage(assets.geometry, assets.book);
            // Animated GLB props are paused by CloudeDuel. Retain their meshes and
            // snapshot the transforms instead of duplicating the entire arena.
            stage.Capture(arena, center, root, width, copyDeformingMeshes: !environment);
            drawing = new BookProjection(assets.ink, 1600, 900);
            drawing.Capture(arena, root);
            if (!arena.orthographic)
            {
                wide = new BookProjection(assets.ink, 1920, 1080);
                wide.Capture(arena, root, zoom: .38f);
            }
            stage.Match(drawing, wide);
            take.StageColor = drawing.View;
            int w = Mathf.Clamp(Screen.width / 16, 60, 120) * 16;
            output = new RenderTexture(w, w * 9 / 16, 24, RenderTextureFormat.ARGB32)
                { name = "恕不续写", antiAliasing = 2 };
            if (!output.Create()) throw new System.InvalidOperationException("无法创建书页画面。");

            overlay = new GameObject("恕不续写", typeof(RectTransform), typeof(Canvas), typeof(Image));
            SceneManager.MoveGameObjectToScene(overlay, arena.gameObject.scene);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            overlay.GetComponent<Image>().color = Color.black;
            overlay.GetComponent<Image>().raycastTarget = false;
            var picture = new GameObject("折页", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            picture.transform.SetParent(overlay.transform, false);
            Picture = picture.GetComponent<RawImage>();
            Picture.texture = output;
            Picture.raycastTarget = false;
            var fit = picture.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;
            if (assets.effect)
            {
                sound = overlay.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.clip = assets.effect;
            }
            oldMask = arena.cullingMask;
            hudWasEnabled = hud && hud.enabled;
            hidden = true;
            arena.cullingMask = 0;
            if (hud) hud.enabled = false;
        }

        public void Sample(int tick, GameObject target)
        {
            bool first = take == null;
            if (first) Begin(target);
            int frame = V2Take.SourceAt(tick * V2Take.Rate / MatchRules.FramesPerSecond);
            if (frame != take.Frame) take.Draw(frame, stage, drawing.Ink, output);
            if (!sound) return;
            sound.volume = DuelEffects.Volume;
            float seconds = tick / (float)MatchRules.FramesPerSecond;
            if (seconds >= sound.clip.length) return;
            if (first || Mathf.Abs(sound.time - seconds) > .10f) sound.time = seconds;
            if (!sound.isPlaying) sound.Play();
        }

        public void SetPaused(bool paused)
        {
            if (!sound) return;
            if (paused) sound.Pause();
            else sound.UnPause();
        }

        public void Close()
        {
            if (hidden)
            {
                if (arena) arena.cullingMask = oldMask;
                if (hud) hud.enabled = hudWasEnabled;
                hidden = false;
            }
            if (overlay)
            {
                overlay.SetActive(false);
                Object.Destroy(overlay);
            }
            overlay = null;
            Picture = null;
            sound = null;
            take?.Dispose(); take = null;
            stage?.Dispose(); stage = null;
            drawing?.Dispose(); drawing = null;
            wide?.Dispose(); wide = null;
            if (output) { output.Release(); Object.Destroy(output); output = null; }
        }
    }
}
