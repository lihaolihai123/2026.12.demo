using Cd.Combat;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Cd.Duel
{
    // Sample directly from the confirmed cinematic tick. No coroutines, extra
    // hit-stop, global volume changes or delays on a skipped opening.
    internal sealed class FinisherTransition
    {
        const int OpenEnd = 12, ExitFrames = 4;
        static readonly int Cut = Shader.PropertyToID("_DuelCut");
        readonly Material fold, water;
        readonly Canvas canvas;
        readonly DuelVeil veil;
        readonly RipplePass ripple;
        RawImage picture;
        Camera riceLens;
        bool registered, book, tail;
        float exit;

        internal FinisherTransition(Camera arena)
        {
            var root = new GameObject("终结技 · 暗角", typeof(RectTransform), typeof(Canvas), typeof(DuelVeil));
            SceneManager.MoveGameObjectToScene(root, arena.gameObject.scene);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            veil = root.GetComponent<DuelVeil>();
            veil.raycastTarget = false;
            veil.maskable = false;
            canvas.enabled = false;
            if (Application.isMobilePlatform || SystemInfo.graphicsShaderLevel < 35) return;
            static Material Load(string name)
            {
                var shader = Resources.Load<Shader>(name);
                return shader && shader.isSupported ? new Material(shader) { name = name } : null;
            }
            fold = Load("DuelBookFold");
            var graph = GraphicsSettings.GetRenderPipelineSettings<RenderGraphSettings>();
            if (graph == null || graph.enableRenderCompatibilityMode) return;
            water = Load("DuelRiceWave");
            if (water) ripple = new RipplePass(water);
        }

        void Veil(float strength = 0, float center = 0, float line = 0, bool movie = false)
        {
            if (!canvas) return;
            bool enabled = strength > 0 || center > 0 || line > 0;
            if (enabled)
            {
                int sorting = movie ? 51 : -5;
                if (canvas.sortingOrder != sorting) canvas.sortingOrder = sorting;
                veil.Set(strength, center, line, book);
            }
            if (canvas.enabled != enabled) canvas.enabled = enabled;
        }

        internal void Arena(int charge, int clash, float dt)
        {
            if (charge == 0 && exit <= 0 && (!canvas || !canvas.enabled)) return;
            if (DuelVfxProfile.Reduced || clash > 0)
            {
                exit = 0;
                Veil();
                return;
            }
            float strength = .15f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4, 11, charge));
            float release = exit / ExitFrames;
            Veil(Mathf.Max(strength, .18f * release), line: .13f * release);
            exit = Mathf.Max(0, exit - dt * MatchRules.FramesPerSecond);
        }

        // The first frame is solid black only after BookPlayback has finished
        // capturing the stage or RicePlayback has acquired its own camera.
        internal void Movie<T>(in T action, RawImage image, Camera lens) where T : IFinisherView
        {
            int tick = action.FinisherTick;
            book = action.BookCasting;
            int remaining = (book ? MatchController.BookDurationTicks : MatchController.RiceDurationTicks) - tick;
            exit = 0;
            tail = remaining is > 0 and <= ExitFrames;
            if (DuelVfxProfile.Reduced || tick <= 0)
            {
                Clear();
                return;
            }
            if (tick >= OpenEnd)
            {
                Unbind();
                float weight = tail ? (ExitFrames + 1 - remaining) / (float)ExitFrames : 0;
                Veil(.18f * weight, line: .13f * weight, movie: true);
                return;
            }
            if (tick == 1)
            {
                Unbind();
                Veil(1, 1, movie: true);
                return;
            }
            float progress = Mathf.InverseLerp(2, OpenEnd, tick);
            float strength = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3, OpenEnd, tick));
            bool available = book ? fold && image : water && lens && ripple != null &&
                lens.cameraType == CameraType.Game && lens.GetUniversalAdditionalCameraData().scriptableRenderer != null;
            if (!available)
            {
                Unbind();
                float cover = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1, 8, tick));
                Veil(.57f * strength, cover, strength, true);
                return;
            }
            Veil();
            var values = new Vector4(progress, strength, Mathf.SmoothStep(0, 1,
                Mathf.InverseLerp(2, 8, tick)), 0);
            if (book)
            {
                if (registered || picture != image) Unbind();
                fold.SetVector(Cut, values);
                if (picture != image)
                {
                    picture = image;
                    picture.material = fold;
                }
            }
            else
            {
                if (picture || riceLens != lens) Unbind();
                water.SetVector(Cut, values);
                if (registered) return;
                riceLens = lens;
                ripple.Lens = lens;
                RenderPipelineManager.beginCameraRendering += Enqueue;
                registered = true;
            }
        }

        void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera != riceLens || camera.cameraType != CameraType.Game || !water) return;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer?.EnqueuePass(ripple);
        }

        void Unbind()
        {
            if (registered)
            {
                RenderPipelineManager.beginCameraRendering -= Enqueue;
                registered = false;
                ripple.Lens = null;
            }
            riceLens = null;
            if (picture) picture.material = null;
            picture = null;
        }

        internal void Clear(bool natural = false)
        {
            Unbind();
            Veil();
            exit = natural && tail && !DuelVfxProfile.Reduced ? ExitFrames : 0;
            tail = false;
        }

        internal void Dispose()
        {
            Clear();
            if (canvas) Object.Destroy(canvas.gameObject);
            if (fold) Object.Destroy(fold);
            if (water) Object.Destroy(water);
        }

        // Only this film's game camera, after transparent splash geometry and
        // before post. Swap the color handle instead of copying back in-place.
        sealed class RipplePass : ScriptableRenderPass
        {
            readonly Material material;
            internal Camera Lens;
            internal RipplePass(Material overlay)
            {
                material = overlay;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer data)
            {
                if (!Lens || data.Get<UniversalCameraData>().camera != Lens) return;
                var resources = data.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;
                TextureHandle source = resources.activeColorTexture;
                if (!source.IsValid()) return;
                var desc = graph.GetTextureDesc(source);
                desc.name = "Rice • water refraction";
                desc.clearBuffer = false;
                var result = graph.CreateTexture(desc);
                var blit = new RenderGraphUtils.BlitMaterialParameters(source, result, material, 0);
                graph.AddBlitPass(blit, passName: "Rice • opening ripple");
                resources.cameraColor = result;
            }
        }
    }
}
