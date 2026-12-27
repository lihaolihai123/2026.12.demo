using UnityEngine;

namespace Cd.Duel
{
    public sealed partial class MotionSheet
    {
        // One two-foot cycle used to cover 0.52 m. Retiming both the phase
        // and the authored travel keeps a planted shoe still at any speed.
        const float ShuffleRate = .8f;
        internal const float ShuffleDistance = .52f / ShuffleRate;
        internal bool IsShuffle => id is "M02" or "M03";

        // Build the two directions once. Preview, in-place baking and actual
        // play all sample the same curves, including their sub-frame tangents.
        void PrepareShuffle()
        {
            // Review and baking count both endpoint frames at 60 Hz. Live
            // play uses normalized distance, so this is not a second slowdown.
            int length = Mathf.RoundToInt((Frames - First + 1) / ShuffleRate) - 1;
            bool advance = id == "M02";
            path = new MotionKey[length + 1];
            for (int j = 0; j <= length; ++j)
            {
                float t = (float)j / length;
                var pose = new float[81];
                ShufflePose(pose, advance ? t : 1 - t, advance);
                path[j] = new MotionKey { frame = First + j, a = pose };
            }
            Tangents(path);
            // Match velocities across the loop, accounting for the full
            // stride between endpoints. This also keeps the root linear.
            var first = path[0];
            var last = path[length];
            for (int i = 0; i < first.a.Length; ++i)
                first.da[i] = last.da[i] = .5f * ((path[1].a[i] - first.a[i]) +
                                                  (last.a[i] - path[length - 1].a[i]));

            MotionKey Mark(float t, string label, string note)
            {
                var key = path[Mathf.RoundToInt(t * length)];
                key.label = label;
                key.note = note;
                return key;
            }

            // Publish the new support markers to the scrubber and baked CSV.
            keys = new[]
            {
                Mark(0, "双足支撑", "屈膝压住重心，双拳护住下颌"),
                Mark(.16f, "蹬地", advance ? "前脚稳住，后脚蹬地跟进" : "后脚稳住，前脚蹬地收回"),
                Mark(.4f, "收步", "髋部移向支撑侧，脚尖贴近地面"),
                Mark(.6f, "送步", "保持侧身，两膝沿各自脚尖方向展开"),
                Mark(.8f, "承重", advance ? "后脚落稳，前脚向前送出" : "前脚落稳，后脚向后送出"),
                Mark(1, "复架", "两脚回到战斗站距，膝部缓冲")
            };
            PrepareSway();
        }

        // Shared spatial phase p runs backwards on retreat. A foot follows
        // exactly the same arc on a reversal, even if the other arm leads.
        static void ShufflePose(float[] a, float p, bool advance)
        {
            void Set(int i, float x, float y, float z)
            {
                a[i * 3] = x;
                a[i * 3 + 1] = y;
                a[i * 3 + 2] = z;
            }
            void Axes(int forward, int up, float yaw, float lean)
            {
                float h = yaw * Mathf.Deg2Rad, v = lean * Mathf.Deg2Rad;
                Set(forward, Mathf.Cos(h) * Mathf.Cos(v), -Mathf.Cos(h) * Mathf.Sin(v), Mathf.Sin(h));
                Set(up, Mathf.Sin(v), Mathf.Cos(v), 0);
            }

            float angle = p == 1 ? 0 : 2 * Mathf.PI * p;
            float load = Mathf.Sin(angle);
            float rise = .5f - .5f * Mathf.Cos(angle);
            float travel = ShuffleDistance * (advance ? p : p - 1);
            float hip = travel + (advance ? .012f : -.009f) + .004f * load;
            float height = .801f + .016f * rise;
            float side = -.011f * load;
            float lean = (advance ? 11.5f : 7.5f) + .65f * load;
            float twist = 30 + 2.6f * load;
            float turn = twist * Mathf.Deg2Rad;
            float chest = hip + .522f * Mathf.Sin(lean * Mathf.Deg2Rad);
            float ribs = height + .522f * Mathf.Cos(lean * Mathf.Deg2Rad);
            Set(26, travel, 0, 0);
            Set(0, hip, height, side);
            Set(1, chest, ribs, side * .55f);
            Axes(2, 3, twist, lean);
            Axes(5, 4, 0, 8.5f + .3f * load);
            Axes(6, 7, 22 - 2.2f * load, 2.5f);

            for (int s = 1; s >= -1; s -= 2)
            {
                bool lead = s == 1;
                int i = lead ? 8 : 17;
                // Gather first, then send the other shoe out. The two
                // transfer windows overlap so the legs never form a split.
                float u = Mathf.InverseLerp(lead ? .26f : .06f, lead ? .94f : .74f, p);
                float arc = 4 * u * (1 - u);
                float lift = arc * arc;
                float shoe = lead ? .288f : -.311f;
                float foot = shoe + ShuffleDistance * (Mathf.SmoothStep(0, 1, u) - (advance ? 0 : 1));
                Set(i + 5, foot, .085f + (lead ? .041f : .034f) * lift, -.158f * s);
                Axes(i + 6, i + 7, lead ? -8 : 25, (lead ? 8 - 13 * u : 11 - 9 * u) * lift);
                Set(i + 3, hip + .039f * s, height - .009f, side - .097f * s);
                Set(i + 4, hip + (lead ? .34f : .012f) + .52f * (foot - hip - shoe) + .02f * lift,
                    (lead ? .495f : .395f) + .033f * lift, side * .5f - .183f * s);

                // Counter the hip turn at the shoulders. Elbows stay close
                // to the ribs and the rear hand tracks the jaw.
                float carry = s * (.013f * load + .006f * (1 - 2 * rise));
                Set(i, chest + s * .182f * Mathf.Sin(turn), ribs - .015f * s,
                    side * .55f - s * .182f * Mathf.Cos(turn));
                Set(i + 1, chest + (lead ? .225f : .106f) + carry, ribs - (lead ? .219f : .184f),
                    side * .6f - s * (lead ? .249f : .222f));
                Set(i + 2, chest + (lead ? .289f : .169f) + carry * .7f,
                    ribs + (lead ? .077f : .123f) - .007f * rise, side * .45f - s * (lead ? .154f : .134f));
            }
        }
    }
}
