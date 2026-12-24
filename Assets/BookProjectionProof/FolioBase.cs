using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BookProjectionLab
{
    // The inside face lies on Y = 0. The two leaves use the same mesh;
    // its curved binding is extended to the bisector by the vertex shader.
    public sealed class FolioBase : IDisposable
    {
        readonly Material material;
        readonly Mesh half;
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        static readonly int Angle = Shader.PropertyToID("_FolioAngle");

        public FolioBase(Shader shader)
        {
            if (!shader || !shader.isSupported) throw new NotSupportedException("Folio shader unavailable");
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            half = new Binding().Create();
        }

        public void Background(CommandBuffer cmd) =>
            cmd.DrawProcedural(Matrix4x4.identity,material,1,MeshTopology.Triangles,3,1);

        public void Draw(CommandBuffer cmd, float angleDeg)
        {
            float angle = Mathf.Clamp(angleDeg, 0f, 90f);
            properties.SetFloat(Angle, angle * Mathf.Deg2Rad);
            for (int side = -1; side <= 1; side += 2) {
                var transform = Matrix4x4.TRS(Vector3.zero,
                    Quaternion.AngleAxis(side * angle, Vector3.forward), new Vector3(side, 1, 1));
                cmd.DrawMesh(half, transform, material, 0, 0, properties);
            }
        }

        public void Dispose()
        {
            if (Application.isPlaying) { Object.Destroy(material); Object.Destroy(half); }
            else { Object.DestroyImmediate(material); Object.DestroyImmediate(half); }
        }

        sealed class Binding
        {
            enum Finish { Paper, Leaves, Hide, Brass, Endpaper, Headband }
            const int CornerSteps = 7, ArcSteps = 24;
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<Vector2> channels = new List<Vector2>();
            readonly List<int> indices = new List<int>();

            int Vertex(Vector3 p, Vector3 n, Finish kind, float arc = -1f)
            {
                int i = vertices.Count;
                vertices.Add(p);
                normals.Add(n);
                channels.Add(new Vector2((float)kind, arc));
                return i;
            }

            void Tri(int a, int b, int c)
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
            }

            // Open at the spine. The only rounded corners are the two on the fore-edge.
            int Edge(float width, float depth, float radius, float y, float dy, Finish finish)
            {
                int start = vertices.Count;
                for (int sign = -1; sign <= 1; sign += 2) {
                    if (sign < 0) Vertex(new Vector3(0, y, -depth),
                        new Vector3(0, dy, -1).normalized, finish);
                    for (int j = 0; j <= CornerSteps; ++j) {
                        float a = (j / (float)CornerSteps + (sign < 0 ? -1 : 0)) * (Mathf.PI * .5f);
                        float x = Mathf.Cos(a), z = Mathf.Sin(a);
                        Vertex(new Vector3(width - radius + radius * x, y,
                            sign * (depth - radius) + radius * z), new Vector3(x, dy, z).normalized, finish);
                    }
                    if (sign > 0) Vertex(new Vector3(0, y, depth),
                        new Vector3(0, dy, 1).normalized, finish);
                }
                return start;
            }

            void Join(int a, int b, int steps)
            {
                for (int i = 0; i < steps; ++i) {
                    Tri(a+i, b+i, a+i+1);
                    Tri(a+i+1, b+i, b+i+1);
                }
            }

            void Face(int index, float y, bool top, Finish kind)
            {
                var n = top ? Vector3.up : Vector3.down;
                int pivot = Vertex(new Vector3(.69f, y, 0), n, kind);
                int count = 2 * (CornerSteps + 2);
                for (int i = 0; i < count; ++i) Vertex(vertices[index + i], n, kind);
                for (int i = 0; i < count; ++i) {
                    int a = pivot + 1 + i, b = pivot + 1 + ((i + 1) % count);
                    if (top) Tri(pivot, b, a); else Tri(pivot, a, b);
                }
            }

            void Board(float w, float d, float r, float y0, float y1, float bevel,
                Finish side, Finish top, Finish bottom)
            {
                int a = Edge(w-bevel, d-bevel, r-bevel, y0, -1.4f, side);
                int b = Edge(w, d, r, y0+bevel, 0, side);
                int c = Edge(w, d, r, y1-bevel, 0, side);
                int e = Edge(w-bevel, d-bevel, r-bevel, y1, 1.4f, side);
                int steps = 2 * (CornerSteps + 2) - 1;
                Join(a, b, steps); Join(b, c, steps); Join(c, e, steps);
                Face(e, y1, true, top); Face(a, y0, false, bottom);
            }

            // Vertex channel Y stores a normalized angle for the fan joining the two
            // halves. Positions begin at the hinge. The shader sweeps them about Z.
            void Arc(float r0, float z0, float r1, float z1, Vector3 n, Finish kind)
            {
                int start = vertices.Count;
                for (int row = 0; row < 2; ++row) {
                    var p = new Vector3(0, row == 0 ? -r0 : -r1, row == 0 ? z0 : z1);
                    for (int i = 0; i <= ArcSteps; ++i) Vertex(p, n, kind, i / (float)ArcSteps);
                }
                Join(start, start + ArcSteps + 1, ArcSteps);
            }

            public Mesh Create()
            {
                Board(1.43f, 1.04f, .054f, -.158f, -.115f, .008f, Finish.Hide, Finish.Hide, Finish.Hide);
                Board(1.409f, 1.019f, .033f, -.115f, -.109f, .0018f, Finish.Brass, Finish.Endpaper, Finish.Hide);
                Board(1.386f, .996f, .021f, -.109f, -.006f, .003f, Finish.Leaves, Finish.Endpaper, Finish.Endpaper);
                Board(1.39f, 1f, .022f, -.006f, 0, .0014f, Finish.Brass, Finish.Paper, Finish.Endpaper);
                // Rigid leather sleeve, gilt endbands and the paper at each end of the spine.
                Arc(.158f, -1.032f, .158f, 1.032f, Vector3.down, Finish.Hide);
                for (int sign = -1; sign <= 1; sign += 2) {
                    Vector3 end = sign * Vector3.forward;
                    Arc(.158f, sign*1.032f, .150f, sign*1.04f, (end+Vector3.down).normalized, Finish.Hide);
                    Arc(.150f, sign*1.04f, .115f, sign*1.04f, end, Finish.Hide);
                    Arc(.115f, sign*1.04f, .115f, sign*1.018f, Vector3.up, Finish.Hide);
                    Arc(.115f, sign*1.018f, .109f, sign*1.018f, end, Finish.Brass);
                    Arc(.109f, sign*1.018f, .109f, sign*.996f, Vector3.up, Finish.Endpaper);
                    Arc(.109f, sign*.996f, 0, sign*.996f, end, Finish.Headband);
                }
                // Raised cords on the rounded spine.
                for (int k = -2; k <= 2; ++k) {
                    float z = k * .438f;
                    Arc(.158f, z-.019f, .165f, z-.011f, (Vector3.down+Vector3.back).normalized, Finish.Brass);
                    Arc(.165f, z-.011f, .165f, z+.011f, Vector3.down, Finish.Hide);
                    Arc(.165f, z+.011f, .158f, z+.019f, (Vector3.down+Vector3.forward).normalized, Finish.Brass);
                }
                var m = new Mesh { name = "Folio | bevelled binding", hideFlags = HideFlags.HideAndDontSave };
                m.SetVertices(vertices); m.SetNormals(normals); m.SetUVs(0, channels);
                m.SetTriangles(indices, 0);
                m.bounds = new Bounds(new Vector3(.63f, -.08f, 0), new Vector3(1.63f, .2f, 2.1f));
                return m;
            }
        }
    }
}
