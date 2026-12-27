using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Cd.Duel
{
    // One transparent mesh in the arena scene, not a canvas rebuild per spark.
    // Indices never change. Only the used prefix of the vertex buffer is sent.
    internal sealed class DuelStrokes
    {
        const int MaxQuads = 3072;
        const MeshUpdateFlags UpdateFlags = MeshUpdateFlags.DontRecalculateBounds;
        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 point;
            public Color32 tint;
            public Vector2 uv;
        }

        readonly Vertex[] vertices;
        readonly MeshRenderer renderer;
        readonly Mesh mesh;
        readonly Material material;
        Vector3 origin, right, up, axis;
        int count;

        internal bool Available => material && renderer;

        internal DuelStrokes(Camera lens, bool enabled)
        {
            if (!enabled) return;
            Shader shader = Resources.Load<Shader>("DuelStrokes");
            if (!shader || !shader.isSupported) return;
            vertices = new Vertex[4 * MaxQuads];
            material = new Material(shader) { name = "Duel • ink and sparks" };
            var root = new GameObject("战斗接触与余光", typeof(MeshFilter), typeof(MeshRenderer));
            SceneManager.MoveGameObjectToScene(root, lens.gameObject.scene);
            mesh = new Mesh { name = "Duel • pooled strokes" };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            var indices = new ushort[MaxQuads * 6];
            for (int i = 0; i < MaxQuads; i++)
            {
                int k = i * 6;
                indices[k] = indices[k + 3] = (ushort)(4 * i);
                indices[k + 1] = (ushort)(4 * i + 1);
                indices[k + 2] = indices[k + 4] = (ushort)(4 * i + 2);
                indices[k + 5] = (ushort)(4 * i + 3);
            }
            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
            mesh.subMeshCount = 1;
            mesh.bounds = new Bounds(Vector3.up * 1.5f, new Vector3(128, 14, 12));
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.GetComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.sortingOrder = 90;
        }

        internal void Dispose()
        {
            if (renderer)
            {
                renderer.enabled = false;
                Object.Destroy(renderer.gameObject);
            }
            if (mesh) Object.Destroy(mesh);
            if (material) Object.Destroy(material);
        }

        internal void Hide()
        {
            if (renderer && renderer.enabled) renderer.enabled = false;
        }

        internal void Begin(Camera camera)
        {
            count = 0;
            right = camera.transform.right;
            up = camera.transform.up;
        }

        internal void Flush()
        {
            if (count == 0) { Hide(); return; }
            mesh.SetVertexBufferData(vertices, 0, 0, count, 0, UpdateFlags);
            var sub = new SubMeshDescriptor(0, count / 4 * 6) { bounds = mesh.bounds, vertexCount = count };
            mesh.SetSubMesh(0, sub, UpdateFlags);
            if (!renderer.enabled) renderer.enabled = true;
        }

        internal void At(Vector3 world, int facing = 1)
        {
            origin = world;
            axis = right * facing;
        }

        Vector3 Point(Vector2 offset) => origin + axis * offset.x + up * offset.y;
        internal Vector2 Local(Vector3 p) => new(Vector3.Dot(p - origin, axis), Vector3.Dot(p - origin, up));

        internal void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 start, Color32 end, bool glow = false)
        {
            if (count >= vertices.Length) return;
            vertices[count++] = new Vertex { point = Point(a), tint = start, uv = new Vector2(glow ? 2 : 0, -1) };
            vertices[count++] = new Vertex { point = Point(b), tint = start, uv = new Vector2(glow ? 2 : 0, 1) };
            vertices[count++] = new Vertex { point = Point(c), tint = end, uv = new Vector2(glow ? 4 : 0, 1) };
            vertices[count++] = new Vertex { point = Point(d), tint = end, uv = new Vector2(glow ? 4 : 0, -1) };
        }

        internal static Vector2 Axis(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        internal static Color32 Fade(Color32 color, float opacity)
        {
            color.a = (byte)(color.a * Mathf.Clamp01(opacity));
            return color;
        }

        internal void Halo(Vector2 p, float x, float y, Color32 c)
        {
            Quad(p + new Vector2(-x,-y), p + new Vector2(-x,y),
                p + new Vector2(x,y), p + new Vector2(x,-y), c, c, true);
        }

        // Widths are half-widths in metres. Flaring and tapered strokes share a quad.
        internal void Line(Vector2 a, Vector2 b, float w0, float w1, Color32 tint, Color32 end)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < .0000001f) return;
            Vector2 n = new Vector2(-d.y, d.x) / Mathf.Sqrt(d.sqrMagnitude);
            Quad(a - n * w0, a + n * w0, b + n * w1, b - n * w1, tint, end);
        }

        internal void Slash(Vector2 p, Vector2 d, float tail, float tip, float width, Color32 c)
        {
            Line(p - d * tail, p, 0, width, c, c);
            Line(p, p + d * tip, width, 0, c, c);
        }

        // The two sides of a crescent share edge positions. Incremental rotation
        // avoids a trigonometric call per segment and cracks at the joins.
        internal void Arc(Vector2 center, float x, float y, float start, float sweep, float width,
            Color32 color, int segments = 16, bool taper = true)
        {
            Vector2 v = Axis(start), rotation = Axis(sweep / segments);
            Vector2 edge = center + new Vector2(v.x * x, v.y * y);
            Vector2 line = taper ? Vector2.zero : v * width;
            for (int i = 1; i <= segments; i++)
            {
                v = new Vector2(v.x * rotation.x - v.y * rotation.y, v.x * rotation.y + v.y * rotation.x);
                float u = (float)i / segments;
                Vector2 next = center + new Vector2(v.x * x, v.y * y);
                Vector2 normal = v * (taper ? width * 4 * u * (1 - u) : width);
                Quad(edge - line, edge + line, next + normal, next - normal, color, color);
                edge = next;
                line = normal;
            }
        }
    }
}
