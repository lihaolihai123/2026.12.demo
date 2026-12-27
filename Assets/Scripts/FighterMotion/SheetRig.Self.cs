using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Cd.Duel
{
    public sealed partial class SheetRig
    {
        // Scratch space belongs to a solver, not a frame. Call once per constraint
        // sweep. Capacity is the maximum size of either group, not their sum.
        internal sealed class ParticleContacts
        {
            // During a sweep the grid holds the previously visited particles for
            // self contact, or group B for two-body contact. Only occupied
            // buckets have valid extents and a zero-based list ending at -1.
            readonly Extent[] spans;
            struct Extent
            {
                internal int head;
                float loX, hiX, loY, hiY, loZ, hiZ;

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal void Reset(in Vector3 p, float r)
                {
                    loX=p.x-r; hiX=p.x+r;
                    loY=p.y-r; hiY=p.y+r;
                    loZ=p.z-r; hiZ=p.z+r;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal void Grow(in Vector3 p, float r)
                {
                    if (p.x-r < loX) loX=p.x-r;
                    if (p.x+r > hiX) hiX=p.x+r;
                    if (p.y-r < loY) loY=p.y-r;
                    if (p.y+r > hiY) hiY=p.y+r;
                    if (p.z-r < loZ) loZ=p.z-r;
                    if (p.z+r > hiZ) hiZ=p.z+r;
                }

                // Evaluate all six cheap comparisons. Short-circuit branches
                // are particularly unpredictable as the pair moves and turns.
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal bool Outside(in Vector3 p, float r) =>
                    (p.y+r < loY) | (p.y-r > hiY) | (p.x+r < loX) |
                    (p.x-r > hiX) | (p.z+r < loZ) | (p.z-r > hiZ);
            }
            readonly Link[] links;
            struct Link
            {
                internal int x, y, z, next;
                internal float radius;
            }
            // Characters span only a few cells on each axis. Hash linearly so
            // all eight lookups share one base, in the original x/y/z order.
            const int Y = 8, Z = 64;
            // At each query origin, bit k marks its k-th nonempty bucket.
            // Bit zero also tells Insert whether the bucket needs a reset.
            readonly byte[] cover;
            static readonly byte[] FirstOffset = BuildOffsets();

            static byte[] BuildOffsets()
            {
                // The least set bit selects the first occupied cell. Encode
                // its offset directly, with the three axis bits at 0, 3, 6.
                var table = new byte[256];
                for (int bits = 1; bits < table.Length; bits++)
                {
                    int cell = 0;
                    while ((bits & (1 << cell)) == 0) cell++;
                    table[bits] = (byte)((cell & 1) + Y*((cell >> 1) & 1) + Z*(cell >> 2));
                }
                return table;
            }
            readonly int mask;
            const int DirectPairs = 256;

            public ParticleContacts(int capacity)
            {
                if (capacity < 0 || capacity > 1 << 26)
                    throw new ArgumentOutOfRangeException(nameof(capacity));
                int buckets = 128;
                while (buckets < capacity) buckets <<= 1;
                mask = buckets - 1;
                spans = new Extent[buckets];
                links = new Link[capacity];
                cover = new byte[buckets];
            }

            // Return the number of projected pairs. A fixed-fixed overlap is not
            // a constraint we can solve. The fixed endpoint of a mixed pair stays put.
            public int Project(Vector3[] p, float[] radii, float[] invMass,
                int[] chains, int[] rows, int count)
            {
                Validate(p, radii, invMass, count);
                if (chains == null || chains.Length < count || rows == null || rows.Length < count)
                    throw new ArgumentException("A chain and row are required for every particle.");
                if (count < 2) return 0;
                return Sweep(p, radii, invMass, count, p, radii, invMass, count, chains, rows);
            }

            public int Cross(Vector3[] p, float[] radii, float[] invMass, int count,
                Vector3[] q, float[] otherRadius, float[] otherMass, int otherCount)
            {
                Validate(p, radii, invMass, count);
                Validate(q, otherRadius, otherMass, otherCount);
                if (count == 0 || otherCount == 0) return 0;
                if (ReferenceEquals(p,q)) throw new ArgumentException("Use Project for a single group.");
                // Side-on battles spend much of their time separated on the X axis.
                // Test the actual extents, including loose hair and long skirt panels.
                if (count + otherCount >= 16)
                {
                    SpanX(p, radii, count, out float lo, out float hi);
                    SpanX(q, otherRadius, otherCount, out float otherLo, out float otherHi);
                    if (hi < otherLo || otherHi < lo) return 0;
                }
                return Sweep(p, radii, invMass, count, q, otherRadius, otherMass, otherCount, null, null);
            }

            static void SpanX(Vector3[] points, float[] sizes, int count, out float lo, out float hi)
            {
                lo = points[0].x - sizes[0];
                hi = points[0].x + sizes[0];
                for (int i = 1; i < count; i++)
                {
                    float l = points[i].x - sizes[i], h = points[i].x + sizes[i];
                    if (l < lo) lo = l;
                    if (h > hi) hi = h;
                }
            }

            void Validate(Vector3[] p, float[] r, float[] w, int n)
            {
                if ((uint)n > (uint)links.Length) throw new ArgumentOutOfRangeException(nameof(n));
                if (p == null || r == null || w == null || p.Length < n || r.Length < n || w.Length < n)
                    throw new ArgumentException("Insufficient particle data.");
            }

            static bool Neighbours(int a, int b, int ra, int rb)
            {
                int row = ra - rb;
                if (row < -1 || row > 1) return false;
                if (a == b) return true;
                int column = Math.Abs(a - b);
                if (a < 16 && b < 16) return column == 1 || column == 15;
                return a >= 16 && b >= 16 && a < 48 && b < 48 && column == 1;
            }

            static float Largest(float[] r, int n)
            {
                float radius = 0;
                for (int i = 0; i < n; i++) if (r[i] > radius) radius = r[i];
                return radius;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            static int Floor(float x)
            {
                // A positive bias lets truncation handle either sign without
                // a branch per coordinate. Double preserves the distance to
                // the next integer except very close to zero. Handle tiny
                // negatives, distant cells and cast overflow as before.
                // The unsigned range accepts 1 through int.MaxValue - 1.
                int biased = unchecked((int)((double)x + 64.0));
                if ((unchecked((uint)(biased - 1)) < int.MaxValue - 1u) & !((biased == 64) & (x < 0f)))
                    return biased - 64;
                int truncated = (int)x;
                return x < truncated ? truncated - 1 : truncated;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            void Insert(int j, Vector3 v, float radius, float scale)
            {
                ref var node = ref links[j];
                int x = node.x = Floor(v.x * scale);
                int y = node.y = Floor(v.y * scale);
                int z = node.z = Floor(v.z * scale);
                int bucket = unchecked(x + Y*y + Z*z) & mask;
                node.radius = radius;
                ref var bounds = ref spans[bucket];
                if ((cover[bucket] & 1) == 0)
                {
                    bounds.Reset(v, radius);
                    bounds.head = j;
                    node.next = -1;
                    // Mark the eight origins that can see this bucket once,
                    // even when many particles share it.
                    cover[bucket] |= 1;             cover[(bucket-1)&mask] |= 2;
                    cover[(bucket-Y)&mask] |= 4;    cover[(bucket-Y-1)&mask] |= 8;
                    cover[(bucket-Z)&mask] |= 16;   cover[(bucket-Z-1)&mask] |= 32;
                    cover[(bucket-Z-Y)&mask] |= 64; cover[(bucket-Z-Y-1)&mask] |= 128;
                }
                else
                {
                    node.next = bounds.head;
                    bounds.head = j;
                    bounds.Grow(v, radius);
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            static int QueryFloor(float x)
            {
                // Only used after subtracting half a cell. A float just below
                // 0.5 is at least 2^-25 away, so adding 16 in double cannot
                // round that negative difference up to a cell boundary.
                int biased = unchecked((int)((double)x + 16.0));
                if (unchecked((uint)(biased - 1)) < int.MaxValue - 1u) return biased - 16;
                return Floor(x);
            }

            int Sweep(Vector3[] p, float[] r, float[] w, int n,
                Vector3[] q, float[] s, float[] u, int m, int[] chain, int[] row)
            {
                bool self = chain != null;
                int hits = 0;
                long pairs = self ? (long)n * (n - 1) / 2 : (long)n * m;
                if (pairs <= DirectPairs)
                {
                    for (int i = 0; i < n; i++)
                    {
                        int end = self ? i : m;
                        for (int j = 0; j < end; j++)
                            if (Separate(p, r, w, i, q, s, u, j, chain, row)) hits++;
                    }
                    return hits;
                }

                float a = Largest(r, n);
                float reach = a + (self ? a : Largest(s, m));
                if (reach <= 0) return 0;
                // Cell width is just over two maximum contact distances: each
                // search interval intersects at most two cells per axis (eight
                // buckets total). Compare coordinates so hash aliases never add
                // spurious pairs. Rebuild every sweep after position corrections.
                float scale = .4999f / reach;
                Array.Clear(cover, 0, cover.Length);
                if (!self)
                    for (int j = m - 1; j >= 0; j--) Insert(j, q[j], s[j], scale);

                for (int i = 0; i < n; i++)
                {
                    ref var v = ref p[i];
                    float size = r[i];
                    int x = QueryFloor(v.x * scale - .5f);
                    int y = QueryFloor(v.y * scale - .5f);
                    int z = QueryFloor(v.z * scale - .5f);
                    int home = unchecked(x + Y*y + Z*z);
                    int active = cover[home & mask];
                    while (active != 0)
                    {
                        int cell = FirstOffset[active];
                        active &= active - 1;
                        int bucket = unchecked(home + cell) & mask;
                        ref var span = ref spans[bucket];
                        if (span.Outside(v, size + .000001f)) continue;
                        int link = span.head;
                        do
                        {
                            int j = link;
                            ref var node = ref links[j];
                            link = node.next;
                            ref var b = ref q[j];
                            float radius = size + node.radius, rr = radius * radius;
                            float dx = v.x - b.x, dy = v.y - b.y, dz = v.z - b.z;
                            float distance2 = dx*dx + dy*dy + dz*dz;
                            if (distance2 >= rr || radius <= 0) continue;
                            // Check aliases only on the small subset surviving the sphere test.
                            if (node.x != x + (cell & 1) || node.y != y + ((cell >> 3) & 1) ||
                                node.z != z + (cell >> 6)) continue;
                            if (Resolve(ref v, ref b, dx, dy, dz, distance2, radius, w, i, u, j, chain, row))
                            {
                                // Projection moves an already indexed sphere. Never shrink
                                // the bucket until the next sweep rebuilds it from scratch.
                                span.Grow(b, node.radius);
                                hits++;
                            }
                        } while (link >= 0);
                    }
                    if (self) Insert(i, v, size, scale);
                }
                return hits;
            }

            static bool Separate(Vector3[] p, float[] r, float[] w, int i,
                Vector3[] q, float[] s, float[] u, int j, int[] chain, int[] row)
            {
                ref var a = ref p[i];
                ref var b = ref q[j];
                float dx = a.x - b.x, dy = a.y - b.y, dz = a.z - b.z;
                float distance2 = dx*dx + dy*dy + dz*dz, radius = r[i] + s[j];
                if (distance2 >= radius * radius || radius <= 0) return false;
                return Resolve(ref a, ref b, dx, dy, dz, distance2, radius, w, i, u, j, chain, row);
            }

            static bool Resolve(ref Vector3 a, ref Vector3 b, float dx, float dy, float dz, float distance2,
                float radius, float[] w, int i, float[] u, int j, int[] chain, int[] row)
            {
                if (chain != null && Neighbours(chain[i], chain[j], row[i], row[j])) return false;
                float wa = w[i], wb = u[j];
                if (wa <= 0 && wb <= 0) return false;
                if (wa < 0) wa = 0;
                if (wb < 0) wb = 0;

                if (distance2 > 1e-14f)
                {
                    float scale = radius / (float)Math.Sqrt(distance2) - 1;
                    dx *= scale; dy *= scale; dz *= scale;
                }
                else
                {
                    // Identical points have no normal. A pair-specific diagonal
                    // avoids frame history, random state and a shared preferred axis.
                    uint hash = unchecked(((uint)i + 1u) * 0x9e3779b9u ^ ((uint)j + 7u) * 0x85ebca6bu);
                    hash ^= hash >> 16;
                    float d = radius * .57735026919f;
                    dx = ((hash & 1) == 0 ? d : -d) - dx;
                    dy = ((hash & 2) == 0 ? d : -d) - dy;
                    dz = ((hash & 4) == 0 ? d : -d) - dz;
                }
                float fraction = wa / (wa + wb);
                if (wa > 0) a = new Vector3(a.x + dx*fraction, a.y + dy*fraction, a.z + dz*fraction);
                if (wb > 0)
                {
                    float remaining = 1 - fraction;
                    b = new Vector3(b.x - dx*remaining, b.y - dy*remaining, b.z - dz*remaining);
                }
                return true;
            }
        }
    }
}