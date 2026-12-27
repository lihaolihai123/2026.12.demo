using UnityEngine;
using UnityEngine.UI;
using static Cd.Duel.DuelStrokes;
using static Cd.Duel.DuelVfxProfile;

namespace Cd.Duel
{
    // A single, texture-free overlay. Geometry carries the cut even when a
    // refraction pass is unavailable. It never captures the arena or its HUD.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DuelVeil : MaskableGraphic
    {
        float edge, accent, wash;
        bool paper;
        Vector2 cue;
        FinisherCut cut;

        internal void Set(float vignette, float line, bool book, Vector2 hand, float shade)
        {
            if (cut.tick == 0 && vignette == edge && line == accent && book == paper && hand == cue && shade == wash) return;
            cut = default;
            edge = vignette;
            accent = line;
            wash = shade;
            paper = book;
            cue = hand;
            SetVerticesDirty();
        }

        internal void Open(in FinisherCut next)
        {
            if (cut.tick == next.tick && cut.paper == next.paper && cut.hand == next.hand &&
                cut.direction == next.direction && cut.focus == next.focus && cut.picture == next.picture) return;
            cut = next;
            paper = cut.paper;
            SetVerticesDirty();
        }

        static void Band(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 inside, Color32 outside)
        {
            int n = vh.currentVertCount;
            vh.AddVert(a, inside, Vector2.zero);
            vh.AddVert(b, inside, Vector2.zero);
            vh.AddVert(c, outside, Vector2.zero);
            vh.AddVert(d, outside, Vector2.zero);
            vh.AddTriangle(n, n + 1, n + 2);
            vh.AddTriangle(n, n + 2, n + 3);
        }

        static void Sliver(VertexHelper vh, Vector2 p, Vector2 dir, float size, float width, Color32 tint)
        {
            Vector2 d = dir * size, n = new Vector2(-dir.y, dir.x) * width;
            Band(vh, p - d, p + n, p + d, p - n, tint, tint);
        }

        void Glint(VertexHelper vh, Vector2 p, float radius, float opacity, float tilt)
        {
            if (opacity < .01f) return;
            Color32 bright = paper ? Gold : Cyan, core = paper ? Pearl : Foam;
            Vector2 a = Vector2.right * radius;
            for (int i = 1; i <= 16; i++)
            {
                Vector2 b = Axis(i * 22.5f) * radius;
                Band(vh, p, p, p+a, p+b, Fade(bright, .72f * opacity), Fade(bright, 0));
                a = b;
            }
            Vector2 dir = Axis(tilt);
            Sliver(vh, p, dir, radius*1.55f, radius*.047f, Fade(bright, opacity));
            Sliver(vh, p, dir, radius*.93f, radius*.024f, Fade(core, opacity));
            Sliver(vh, p, new Vector2(-dir.y,dir.x), radius*.54f, radius*.038f, Fade(core, opacity));
            Sliver(vh, p, dir, radius*.16f, radius*.083f, Fade(core, opacity));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            if (rect.width <= 0 || rect.height <= 0) return;
            float scale = Mathf.Min(rect.width, rect.height);
            if (cut.tick > 0)
            {
                Opening(vh, rect, scale);
                return;
            }
            Shade(vh, rect, wash, edge);
            if (cue != Vector2.zero)
                Glint(vh, rect.min + Vector2.Scale(cue,rect.size), scale * .054f, .93f, paper ? 42 : 17);
            if (accent <= 0) return;
            // Two short glancing trails exit the frame on return to combat.
            var shade = Fade(paper ? Gold : Cyan, accent);
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 point = rect.center + Vector2.Scale(rect.size, new Vector2(i*.42f, i*.26f));
                Sliver(vh, point, Axis(paper ? 46 : 18), scale * .21f, scale * .003f, shade);
            }
        }

        Color32 Deep => paper ? new Color32(12, 10, 18, 255) : new Color32(3, 18, 44, 255);

        void Shade(VertexHelper vh, Rect rect, float opacity, float vignette)
        {
            if (opacity > 0)
            {
                Color32 ink = Fade(Deep, opacity);
                Band(vh, rect.min, new Vector2(rect.xMin, rect.yMax), rect.max,
                    new Vector2(rect.xMax, rect.yMin), ink, ink);
            }
            if (vignette > 0)
            {
                var clear = Fade(Ink, 0);
                var tint = Fade(new Color32(2, 3, 9, 255), vignette);
                Vector2 p = rect.center, half = rect.size * .5f;
                Vector2 a = new(-half.x, -half.y), b = new(-half.x, half.y);
                Vector2 c = half, d = -b;
                const float inset = .46f;
                Band(vh, p+a*inset, p+b*inset, p+b, p+a, clear, tint);
                Band(vh, p+b*inset, p+c*inset, p+c, p+b, clear, tint);
                Band(vh, p+c*inset, p+d*inset, p+d, p+c, clear, tint);
                Band(vh, p+d*inset, p+a*inset, p+a, p+d, clear, tint);
            }
        }

        void Opening(VertexHelper vh, Rect rect, float scale)
        {
            int tick = cut.tick;
            var origin = rect.min + Vector2.Scale(cut.hand, rect.size);
            var target = rect.min + Vector2.Scale(cut.focus, rect.size);
            Color32 tint = paper ? Gold : Cyan;
            float gather = 1 - cut.close;
            float fade = 1 - cut.opening;
            // Cover the centre even when a rasterizer rounds the two edges
            // differently. The live camera and first film frame meet here.
            if (cut.spread == 0) Shade(vh, rect, 1, 0);
            else if (fade > 0)
                Shade(vh, rect, (.085f + .57f * cut.close) * fade, (.38f + .27f * cut.close) * fade);
            if (tick < FinisherCut.Open)
            {
                Edge(vh, rect, scale, -1);
                Edge(vh, rect, scale, 1);
            }
            // Pull the flecks toward the hand before releasing the spray or
            // paper shards. Repeated network frames have identical positions.
            float flash = (.26f + .74f * cut.close) * (1 - FinisherCut.Ease(10, 19, tick));
            float age = Mathf.Max(0, tick - FinisherCut.Seal);
            float debris = (.28f + .72f * cut.close) * (1 - FinisherCut.Ease(16, 27, tick));
            if (debris > 0)
            {
                for (int i = 0; i < 26; i++)
                {
                    float seed = Mathf.Repeat(.381966f*i + .13f, 1);
                    Vector2 v = Axis(i * 137.508f + 13);
                    float flight = (.035f + .26f*gather + age*.037f) * (.34f + seed*1.55f);
                    Vector2 p = origin + (v*flight - Vector2.up * (.00076f*age*age)) * scale;
                    float size = scale * (.003f + .008f * seed);
                    if (paper)
                    {
                        var dir = Axis(i*73 + tick*11);
                        Sliver(vh, p, dir, size*1.46f, size*.42f,
                            Fade(i % 4 == 0 ? Ink : tint, debris));
                    }
                    else
                    {
                        Sliver(vh, p, v, size, size*.62f, Fade(Blue, debris*.86f));
                        Sliver(vh, p + Vector2.up*size*.27f, v, size*.56f, size*.26f, Fade(Foam, debris));
                    }
                    if (i % 3 == 0 && flash > 0)
                        Sliver(vh, p + v * (.17f * scale), v, size*6, size*.124f, Fade(tint, flash));
                }
            }
            float tilt = (paper ? 48 : 18) * cut.direction;
            Glint(vh, origin, scale * (.067f + .16f * cut.close + .008f * age), flash, tilt);
            float land = FinisherCut.Ease(18, FinisherCut.RimLight, tick) * cut.power;
            Glint(vh, target, scale * (paper ? .051f : .07f), land, paper ? 15 : 4);
        }

        // Follow the two sides of one open seam. Paper runs bottom to top,
        // water left to right. The opaque outside lies beyond the screen even
        // at extreme aspect ratios. Only the border has translucent layers.
        void Edge(VertexHelper vh, Rect rect, float scale, int side)
        {
            Vector2 normal = (paper ? Vector2.right : Vector2.up) * side;
            Color32 dark = Deep;
            Color32 near = paper ? new Color32(49, 28, 30, 255) : new Color32(10, 75, 120, 255);
            Color32 mid = paper ? new Color32(8, 9, 16, 255) : new Color32(22, 146, 194, 255);
            Color32 light = paper ? Gold : Cyan;
            Color32 white = paper ? Pearl : Foam;
            int count = paper ? 36 : 56;
            Vector2 prev = default;
            float lastSize = 0;
            float strength = cut.power;
            float baseWidth = scale * (paper ? .023f : .052f) * (.54f + .46f * cut.close)
                * (1 - cut.opening * .63f);
            Vector2 outer = normal * (3 * Mathf.Max(rect.width, rect.height));
            for (int i = 0; i <= count; i++)
            {
                float u = i / (float)count;
                float grain = Mathf.Repeat(i*.618034f + side*.22f, 1);
                float ripple = paper ? grain - .5f : Mathf.Sin(u*31 + cut.phase*2 + side) * .66f;
                float d = cut.Centre(u) + side * (cut.spread + ripple * Mathf.Min(.016f, cut.spread * .35f) * strength);
                Vector2 p = rect.min + Vector2.Scale(rect.size, paper ? new Vector2(d,u) : new Vector2(u,d));
                float width = baseWidth * (.7f + ripple*.37f + grain*.18f);
                if (i > 0)
                {
                    Vector2 a = normal * lastSize, b = normal * width;
                    // Feather into the picture ahead of the bright lip.
                    if (cut.spread > 0)
                        Band(vh, prev, p, p-b*1.55f, prev-a*1.55f, Fade(near, .70f), Fade(near, 0));
                    Band(vh, prev, p, p+b*4, prev+a*4, near, dark);
                    if (cut.spread > 0)
                        Band(vh, prev+a*4, p+b*4, p+outer, prev+outer, dark, dark);
                    Band(vh, prev, p, p+b, prev+a, light, mid);
                    Band(vh, prev+a*.12f, p+b*.12f, p+b*.54f, prev+a*.54f, mid, mid);
                    Band(vh, prev, p, p+b*.075f, prev+a*.075f, white, light);
                    if (grain > .17f || !paper)
                        Band(vh, prev+a*1.27f, p+b*1.27f, p+b*1.36f, prev+a*1.36f, light, near);
                    if (grain > .44f)
                        Band(vh, prev+a*1.91f, p+b*1.91f, p+b*1.94f, prev+a*1.94f, light, white);
                    if (!paper && i % 4 == 1)
                    {
                        Vector2 foam = p - b * (.33f + grain);
                        Sliver(vh, foam, Axis(24*side), width*.35f, width*.14f, Cyan);
                        Sliver(vh, foam + Vector2.up*width*.07f, Vector2.right, width*.18f, width*.052f, Foam);
                    }
                }
                prev = p;
                lastSize = width;
            }
        }
    }
}
