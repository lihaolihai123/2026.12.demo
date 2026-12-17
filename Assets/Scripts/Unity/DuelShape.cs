using UnityEngine;
using UnityEngine.UI;

namespace Cd.Duel
{
    /// <summary>Sloped edges, a vertical tint and optional segments on a plain UGUI Image.</summary>
    [RequireComponent(typeof(Image)), DisallowMultipleComponent]
    public sealed class DuelShape : BaseMeshEffect
    {
        public Color bottom = Color.white;
        public float leftSlope, rightSlope;
        [Range(0, 1)] public float tip;
        [Min(1)] public int segments = 1;
        [Min(0)] public float gap = 3;
        public bool fromRight;
        [Range(0, 1)] public float amount = 1;

        public void Fill(float next)
        {
            next = Mathf.Clamp01(next);
            if (Mathf.Approximately(amount, next)) return;
            amount = next;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            mesh.Clear();
            var r = graphic.rectTransform.rect;
            if (amount <= 0 || r.width <= 0) return;
            float y = r.yMin + r.height * tip;
            float topL = r.xMin + Mathf.Max(0, leftSlope);
            float topR = r.xMax + Mathf.Min(0, rightSlope);
            float lowL = topL - leftSlope, lowR = topR - rightSlope;
            int count = Mathf.Max(1, segments);
            float inset = gap / (2 * r.width);
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.Max(fromRight ? 1 - amount : 0, (float)i/count + (i == 0 ? 0 : inset));
                float b = Mathf.Min(fromRight ? 1 : amount, (float)(i+1)/count - (i == count-1 ? 0 : inset));
                if (b <= a) continue;
                int n = mesh.currentVertCount;
                mesh.AddVert(new Vector2(Mathf.Lerp(lowL, lowR, a), y), bottom, Vector2.zero);
                mesh.AddVert(new Vector2(Mathf.Lerp(topL, topR, a), r.yMax), graphic.color, Vector2.up);
                mesh.AddVert(new Vector2(Mathf.Lerp(topL, topR, b), r.yMax), graphic.color, Vector2.one);
                mesh.AddVert(new Vector2(Mathf.Lerp(lowL, lowR, b), y), bottom, Vector2.right);
                mesh.AddTriangle(n, n+1, n+2);
                mesh.AddTriangle(n, n+2, n+3);
                if (tip <= 0) continue;
                mesh.AddVert(new Vector2(r.center.x, r.yMin), bottom, Vector2.zero);
                mesh.AddTriangle(n, n+3, n+4);
            }
        }
    }
}
