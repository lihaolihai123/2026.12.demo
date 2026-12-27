using UnityEngine;
using UnityEngine.UI;

namespace Cd.Duel
{
    // Pure geometry: telegraph and return never require a camera color copy.
    // This canvas has no raycaster and always sorts below the pause menu.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DuelVeil : MaskableGraphic
    {
        float edge, fill, accent;
        bool paper;

        internal void Set(float vignette, float center, float line, bool book)
        {
            if (vignette == edge && center == fill && line == accent && book == paper) return;
            edge = vignette;
            fill = center;
            accent = line;
            paper = book;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            Vector2 center = rect.center;
            Vector2 half = rect.size * .5f;
            float scale = Mathf.Min(rect.width, rect.height);
            Color32 middle = new(0, 0, 0, (byte)(255 * fill));
            Color32 outer = new(0, 0, 0, (byte)(255 * Mathf.Max(edge, fill)));
            void Band(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 inside, Color32 outside)
            {
                int n = vh.currentVertCount;
                vh.AddVert(center + a, inside, Vector2.zero);
                vh.AddVert(center + b, inside, Vector2.zero);
                vh.AddVert(center + c, outside, Vector2.zero);
                vh.AddVert(center + d, outside, Vector2.zero);
                vh.AddTriangle(n, n + 1, n + 2);
                vh.AddTriangle(n, n + 2, n + 3);
            }

            Vector2 a = new(-half.x, -half.y), b = new(-half.x, half.y);
            Vector2 c = half, d = -b;
            const float inset = .46f;
            if (fill > 0) Band(a * inset, b * inset, c * inset, d * inset, middle, middle);
            Band(a * inset, b * inset, b, a, middle, outer);
            Band(b * inset, c * inset, c, b, middle, outer);
            Band(c * inset, d * inset, d, c, middle, outer);
            Band(d * inset, a * inset, a, d, middle, outer);
            if (accent <= 0) return;
            Color32 tint = DuelStrokes.Fade(paper ? DuelVfxProfile.Gold : DuelVfxProfile.Cyan, accent);
            if (paper)
            {
                Vector2 line = new Vector2(.156f, .54f) * scale;
                Vector2 width = new Vector2(1, -.29f) * (.0023f * scale);
                Band(-line, line - width, line, -line + width, tint, tint);
            }
            else
            {
                float r = (.058f + (1 - accent) * .35f) * scale;
                Vector2 p = Vector2.right;
                for (int i = 1; i <= 48; i++)
                {
                    Vector2 q = DuelStrokes.Axis(i * 7.5f);
                    Band(p * r, q * r, q * (r + scale * .004f), p * (r + scale * .004f), tint, tint);
                    p = q;
                }
            }
        }
    }
}
