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
        const int ExitFrames = 12;
        const int FilmOrder = 51;
        static readonly int Shape = Shader.PropertyToID("_DuelShape");
        readonly Camera arenaLens;
        Vector2 origin;
        int facing;
        bool anchored, contest, owner;
        static readonly int Cut = Shader.PropertyToID("_DuelCut");
        readonly Material fold, water;
        readonly Canvas canvas;
        readonly DuelVeil veil;
        readonly RipplePass ripple;
        RawImage picture;
        Camera riceLens;
        bool registered, book;
        int coveredFrame = -1;
        float exit, tail;

        internal FinisherTransition(Camera arena)
        {
            arenaLens = arena;
            var root = new GameObject("终结技 · 转场", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(root, arena.gameObject.scene);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Keep the graphic inside the overlay canvas. Its rect must cover
            // the viewport before the first camera switch, also on a resize.
            var sheet = new GameObject("金墨 · 潮汐", typeof(RectTransform), typeof(DuelVeil));
            var rect = (RectTransform)sheet.transform;
            rect.SetParent(root.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            veil = sheet.GetComponent<DuelVeil>();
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

        void Show(int order)
        {
            if (canvas.sortingOrder != order) canvas.sortingOrder = order;
            if (!canvas.enabled) canvas.enabled = true;
        }

        void Veil(float strength = 0, float line = 0, bool movie = false, Vector2 cue = default, float wash = 0)
        {
            if (!canvas) return;
            if (strength > 0 || line > 0 || cue != Vector2.zero || wash > 0)
            {
                Show(movie ? FilmOrder : -5);
                veil.Set(strength, line, book, cue, wash);
            }
            else if (canvas.enabled) canvas.enabled = false;
        }

        // Cache only a screen position, never a screenshot or a bone reference.
        // BookPlayback hides the arena before the first movie sample.
        internal void Arena(int charge, int clash, float dt, bool first, CloudeView one, CloudeView two,
            int firstFacing, int secondFacing, bool handFallback)
        {
            if (charge > 0 || clash > 0)
            {
                var caster = first ? one : two;
                var point = clash > 0 ? (one.CastPoint + two.CastPoint) * .5f : caster.CastPoint;
                Vector3 at = arenaLens.WorldToViewportPoint(point);
                Rect bounds = arenaLens.rect;
                origin = bounds.min + Vector2.Scale(bounds.size, new Vector2(at.x, at.y));
                anchored = at.z > 0 && Visible(origin);
                contest = clash > 0;
                owner = first;
                facing = first ? firstFacing : secondFacing;
                book = !caster.Fish;
            }
            else
            {
                anchored = false;
                if (exit <= 0 && (!canvas || !canvas.enabled)) return;
            }
            if (clash > 0)
            {
                exit = 0;
                Veil();
                return;
            }
            if (charge > 0) exit = 0;
            if (exit > 0)
            {
                Return(FinisherCut.Ease(0, ExitFrames, exit));
            }
            else
            {
                float gather = DuelVfxProfile.Reduced ? 0 :
                    FinisherCut.Ease(6, MatchController.ChargeDuration - 1, charge);
                Veil(.38f * gather, cue: handFallback && anchored ? origin : default, wash: .085f * gather);
            }
            exit = Mathf.Max(0, exit - dt * MatchRules.FramesPerSecond);
        }

        static bool Visible(Vector2 uv) => uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1;

        void Return(float weight)
        {
            float line = DuelVfxProfile.Reduced ? 0 : weight * .56f;
            Veil(line, line, movie: true, wash: weight);
        }

        FinisherCut ShapeAt<T>(in T action, Vector2 target) where T : IFinisherView
        {
            bool first = action.PlayerCasting;
            bool useAnchor = anchored && (contest || owner == first);
            int sign = facing;
            if (!useAnchor || contest)
            {
                var state = action.Snapshot;
                sign = first ? state.Player.Facing : state.Rival.Facing;
            }
            if (sign == 0) sign = first ? 1 : -1;
            Vector2 hand = useAnchor ? origin : new Vector2(.5f - .09f * sign, .63f);
            if (!Visible(target)) target = book ? new Vector2(.22f, .72f) : new Vector2(.68f, .28f);
            float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            return new FinisherCut(action.FinisherTick, book, hand, sign, target, aspect);
        }

        // The last live arena pose stays under the closing edges, including
        // its HUD. Submit a covered frame BEFORE either expensive Begin call.
        // A late confirmed join goes directly to its current reveal.
        internal bool CoverArena<T>(in T action) where T : IFinisherView
        {
            int tick = action.FinisherTick;
            if (tick > FinisherCut.Reveal || (coveredFrame >= 0 && Time.frameCount != coveredFrame)) return false;
            book = action.BookCasting;
            exit = tail = 0;
            if (DuelVfxProfile.Reduced)
                Veil(movie: true, wash: FinisherCut.Ease(0, FinisherCut.Seal, tick));
            else
            {
                Show(FilmOrder);
                veil.Open(ShapeAt(action, origin));
            }
            if (tick >= FinisherCut.Seal) coveredFrame = Time.frameCount;
            return true;
        }

        internal void Movie<T>(in T action, BookPlayback folio, RicePlayback rice) where T : IFinisherView
        {
            int tick = action.FinisherTick;
            book = action.BookCasting;
            int remaining = (book ? MatchController.BookDurationTicks : MatchController.RiceDurationTicks) - tick;
            exit = 0;
            tail = Mathf.Clamp(ExitFrames + 1 - remaining, 0, ExitFrames);
            if (tick >= FinisherCut.End)
            {
                Unbind();
                Return(FinisherCut.Ease(0, ExitFrames, tail));
                return;
            }
            if (DuelVfxProfile.Reduced)
            {
                Unbind();
                Veil(movie: true, wash: 1 - FinisherCut.Ease(FinisherCut.Reveal, FinisherCut.RimLight, tick));
                return;
            }
            Vector2 target = book ? folio.TipViewport : rice.RimViewport(FinisherCut.Ease(19, 32, tick));
            var opening = ShapeAt(action, target);
            Show(FilmOrder);
            veil.Open(opening);

            if (tick <= FinisherCut.Reveal || tick >= FinisherCut.Open)
            {
                Unbind();
                return;
            }
            var image = folio.Picture;
            var lens = rice.Lens;
            if (book)
            {
                if (!fold || !image) { Unbind(); return; }
                if (registered || picture != image) Unbind();
                fold.SetVector(Cut, opening.axis);
                fold.SetVector(Shape, new Vector4(opening.picture.x, opening.picture.y, opening.spread, 0));
                if (picture != image)
                {
                    picture = image;
                    picture.material = fold;
                }
            }
            else
            {
                if (!water || !lens || ripple == null || lens.cameraType != CameraType.Game ||
                    lens.GetUniversalAdditionalCameraData().scriptableRenderer == null)
                {
                    Unbind();
                    return;
                }
                if (picture || riceLens != lens) Unbind();
                water.SetVector(Cut, opening.axis);
                water.SetVector(Shape, new Vector4(opening.phase, opening.spread, opening.direction, 0));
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
            exit = natural ? tail : 0;
            anchored = contest = false;
            coveredFrame = -1;
            tail = 0;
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
