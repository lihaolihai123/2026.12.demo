using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cd.Duel
{
    // Each key is authored in metres in the reference camera's space, before
    // skeleton retargeting. Hit stop belongs to the clock, never to the spline.
    [Serializable]
    public sealed class MotionKey
    {
        public int frame, stop;
        public string label, note;
        public float[] a, b;
        [NonSerialized] internal float[] da, db;
        internal float[] Data(int actor) => actor == 0 ? a : b;
        internal float[] Tangent(int actor) => actor == 0 ? da : db;
    }

    [Serializable]
    public sealed partial class MotionSheet
    {
        public string id, title;
        public MotionKey[] keys;
        public int Frames => keys[keys.Length - 1].frame;
        public int Actors => keys[0].b is { Length: > 0 } ? 2 : 1;
        public int First => keys[0].frame;
        public int Contact
        {
            get
            {
                foreach (var k in keys) if (k.stop > 0) return k.frame;
                return First;
            }
        }

        // Per-axis monotone Hermite interpolation. Constant planted coordinates
        // stay constant even between a fast stride and an abrupt foot plant.
        internal void Prepare()
        {
            if (IsShuffle)
            {
                PrepareShuffle();
                return;
            }
            Tangents(keys);
            PreparePath();
        }

        void Tangents(MotionKey[] keys)
        {
            for (int i = 0; i < keys.Length; ++i)
            {
                var key = keys[i];
                if (i > 0 && keys[i - 1].frame >= key.frame)
                    throw new FormatException($"Non-increasing frame in {id} at {i}");
                for (int j = 0; j < Actors; ++j)
                {
                    var samples = key.Data(j);
                    if (samples == null || samples.Length != 81)
                        throw new FormatException($"Invalid landmarks in {id} F{key.frame} actor {j}");
                    var d = new float[samples.Length];
                    if (j == 0) key.da = d; else key.db = d;
                    if (i == 0 || i == keys.Length - 1) continue;
                    var prev = keys[i - 1];
                    var next = keys[i + 1];
                    float left = key.frame - prev.frame, right = next.frame - key.frame;
                    for (int k = 0; k < d.Length; ++k)
                    {
                        float l = (samples[k] - prev.Data(j)[k]) / left;
                        float r = (next.Data(j)[k] - samples[k]) / right;
                        if (l * r > 0)
                            d[k] = 3 * (left + right) / ((left + 2 * right) / l + (2 * left + right) / r);
                    }
                }
            }
        }

        // The reference deliberately puts some extremes a single frame apart.
        // Fit a time-symmetric trajectory once, so backward scrubbing, live play
        // and baking all see the same curve. No low-pass delay at a strike.
        [NonSerialized] MotionKey[] path;

        internal int Roundhouse => id switch
        {
            "B02" or "K02" or "C18" or "C19" or "C19_alt" or "C19_alt_L" => 15,
            "C20" => 19, "C21" => 30, "C22" or "C22_alt" or "C22_alt_L" => 37,
            "V08" => 11, _ => 0
        };

        void PreparePath()
        {
            int n = Frames - First + 1;
            path = new MotionKey[n];
            var stop = new bool[n];
            foreach (var k in keys) stop[k.frame - First] = k.stop > 0;
            var turning = id == "J08_C" || id == "M04";
            for (int j = 0; j < n; ++j)
            {
                var k = path[j] = new MotionKey { frame = First + j, a = new float[81] };
                if (Actors == 2) k.b = new float[81];
                for (int a = 0; a < Actors; ++a)
                {
                    var p = k.Data(a);
                    Interpolate(keys, a, k.frame, p);
                    if (turning && a == 0) TurnSample(k.frame, p);
                    if (a == 0)
                    {
                        if (id == "B02" || id == "K02") HeelArc(k.frame, p);
                        // Recover into a second take-off without dragging
                        // the ankle through the pelvis on the short link.
                        float t = k.frame - Roundhouse;
                        if (Roundhouse != 0 && id[0] == 'C' && t > 0 && t < 5)
                        {
                            var arc = Mathf.Sin(Mathf.PI * t / 5);
                            p[66] += .34f * arc * arc;
                            p[68] -= .08f * arc * arc;
                        }
                    }
                }
            }
            WeightAndImpact();
            if (n >= 3)
            {
                var fitter = new CurveFit(n);
                for (int actor = 0; actor < Actors; ++actor)
                {
                    // A receiver must not anticipate the first impact.
                    int start = actor == 1 ? Math.Max(0, Contact - First - 1) : 0;
                    for (int d = 0; d < 81; ++d)
                        fitter.Filter(path, actor, d, stop, start, turning);
                }
            }
            // This six-frame landing has a narrow compression trough. Restore
            // part of the authored hip drop without shifting either planted sole.
            if (id == "J08")
            {
                float delta = Mathf.Min(0,keys[2].a[1] - AtPose(0,3)[1]) * .57f;
                Shift(AtPose(0,2),0,delta*.49f);
                Shift(AtPose(0,3),0,delta);
                Shift(AtPose(0,4),0,delta*.65f);
                Shift(AtPose(0,5),0,delta*.21f);
            }
            // The fitter can push an ankle briefly below its sole height.
            // When the roundhouse returns to double support, keep the rear
            // foot at that first plant until the heel actually lifts.
            if (id[0] == 'C' && Roundhouse > 0)
            {
                int plant = Roundhouse + 5;
                var anchor = AtPose(0, plant);
                for (int f = plant + 1; f <= plant + 4; ++f)
                {
                    var p = AtPose(0, f);
                    float lift = Mathf.InverseLerp(.086f, .32f, p[67]);
                    p[66] = Mathf.SmoothStep(anchor[66], p[66], lift);
                    p[68] = Mathf.SmoothStep(anchor[68], p[68], lift);
                }
            }

            Tangents(path);
            PrepareSway();
        }


        // Fit the flight on the logical timeline. The preview carries this
        // translation; SheetRig.Read removes the flight height in live play.
        // No retiming of the attack, stop, support or recovery markers.
        void WeightAndImpact()
        {
            if (id is "H01" or "H02" or "H03_B" or "H08")
            {
                Recoil(0, First, Frames, id == "H01" ? .65f : id == "H03_B" ? 1.25f : 1);
                return;
            }
            if (id is "H10" or "H10_L")
            {
                Descent(0, First, Frames, id == "H10" ? .08f : .095f);
                return;
            }
            if (Actors != 2 || id.Length < 3 || id[0] != 'C') return;
            int route = (id[1]-'0')*10 + id[2]-'0';
            int previous = -1;
            foreach (var k in keys)
            {
                if (k.stop == 0) continue;
                if (previous >= First) HitInterval(previous, k.frame);
                previous = k.frame;
            }
            if (previous < First) return;
            bool aerial = route is >= 12 and <= 22 or 26;
            bool slam = route is 14 or 16 or 19 or 22;
            if (aerial)
            {
                // The alternate missed stomp has the same approach but
                // does not generate an impulse on the defender.
                bool miss = id.Length > 3;
                int strike = miss ? previous + 18 : previous;
                int launch = strike - (slam ? 18 : route == 12 ? 14 : 16);
                if (strike > Frames || launch < First) return;
                if (miss) HitInterval(launch, strike);
                bool hop = Roundhouse != 0;
                int push = launch + (hop ? 5 : 0);
                Flight(0, push, strike, hop ? .012f : slam ? .138f : .084f,
                    slam ? -.112f : -.013f, hop);
                if (miss) return;
                int plant = strike + (slam ? 8 : 13);
                Land(strike, plant, slam);
                Descent(1, strike, slam ? plant - 2 : plant, slam ? .076f : .31f);
            }
            else if (previous < Frames)
            {
                if (route is 5 or 6 or 7 or 8 or 9 or 24)
                    Descent(1, previous, previous + 10, .092f);
                else if (route == 11)
                    Descent(1, previous, previous + 12, .22f);
                else if (route is 4 or 10 or 25)
                    Descent(1, previous + 3, previous + 12, .075f);
                else
                    Recoil(1, previous, Frames, 1.1f);
            }
        }

        float[] AtPose(int actor, int f) => path[f - First].Data(actor);

        void HitInterval(int hit, int next)
        {
            float rise = AtPose(1, next)[1] - AtPose(1, hit)[1];
            if (rise > .085f || (next - hit == 18 && Roundhouse == hit))
            {
                // Give the receiver the upward impulse at impact. Gravity
                // then takes speed away through the apex, even on short lifts.
                float arc = next - hit == 18 ? .64f : rise < .22f ? .057f : rise < .6f ? .335f : .51f;
                float h = AtPose(1, hit)[1];
                for (int f = hit + 1; f < next; ++f)
                {
                    float t = (f - hit) / (float)(next - hit);
                    var v = AtPose(1, f);
                    float target = h + rise * t + 4 * t * (1 - t) * arc;
                    Shift(v, 0, (target - v[1]) * .84f);
                }
            }
            else Recoil(1, hit, next, .82f);
        }

        void Flight(int actor, int from, int to, float startRate, float endRate, bool hop)
        {
            var a = AtPose(actor, from);
            var b = AtPose(actor, to);
            for (int f = from + 1; f < to; ++f)
            {
                var v = AtPose(actor, f);
                float t = (f - from) / (float)(to - from);
                float u = t * (1 - t) * (to - from);
                float height = Mathf.SmoothStep(a[1], b[1], t)
                    + u * ((1 - t) * startRate - t * endRate);
                // Spread the displacement over the whole launch instead
                // of teleporting from the crouch into the new attack.
                float side = Mathf.SmoothStep(a[0], b[0], Mathf.Clamp01(t * 1.25f));
                Shift(v, (side - v[0]) * (hop ? .72f : .3f), (height - v[1]) * .88f);
            }
        }

        void Land(int strike, int plant, bool slam)
        {
            if (plant >= Frames) return;
            float h = AtPose(0, strike)[1];
            float contact = slam ? .705f : .766f;
            for (int f = strike + 1; f <= plant; ++f)
            {
                var v = AtPose(0, f);
                float t = (f-strike) / (float)(plant-strike);
                float target = Mathf.Lerp(h, contact, t) + (slam ? .15f : .186f) * 4 * t * (1-t);
                Shift(v, 0, (target - v[1]) * .91f);
            }
            // The hips continue down after the shoes touch. Release through
            // the knees before coming upright. Foot anchors stay stationary.
            float start = AtPose(0, plant)[1], end = AtPose(0, Frames)[1];
            for (int f = plant + 1; f < Frames; ++f)
            {
                var v = AtPose(0, f);
                int dt = f - plant;
                float low = slam ? .552f : .647f;
                float target = dt <= 2 ? Mathf.Lerp(start, low, dt * .5f) :
                    Mathf.SmoothStep(low, end, (dt - 2f) / (Frames - plant - 2));
                Shift(v, 0, target - v[1]);
            }
        }

        void Descent(int actor, int hit, int ground, float arc)
        {
            if (ground > Frames || hit >= ground) return;
            var a = AtPose(actor, hit);
            var b = AtPose(actor, ground);
            for (int f = hit + 1; f < ground; ++f)
            {
                var v = AtPose(actor, f);
                float t = (f-hit) / (float)(ground-hit);
                float height = Mathf.Lerp(a[1], b[1], t) + arc * 4 * t * (1-t);
                float drift = Mathf.Lerp(a[0], b[0], t);
                Shift(v, (drift - v[0]) * .51f, (height - v[1]) * .75f);
            }
            // A short, dissipating reaction at the shoulders and heels. The
            // back never falls below the authored supine support height.
            for (int f = ground; f < Mathf.Min(Frames,ground+7); ++f)
            {
                var v = AtPose(actor, f);
                float pulse = Mathf.Sin(Mathf.PI * (f-ground) / 7f);
                Shift(v, 0, Mathf.Max(.137f - v[1], 0) + pulse * pulse * .016f);
                v[40] += pulse * pulse * .028f;
                v[67] += pulse * pulse * .017f;
            }
        }

        static void Shift(float[] v, float dx, float dy)
        {
            for (int j = 0; j < 26; ++j)
            {
                if (j >= 2 && j < 8 || j >= 8 && (j-8)%9 >= 6) continue;
                int i = 3*j;
                float weight = 1;
                if (j is 12 or 13 or 21 or 22)
                {
                    int ankle = j < 17 ? 40 : 67;
                    weight = Mathf.InverseLerp(.086f, .275f, v[ankle]);
                    if (j is 12 or 21) weight = .5f + .5f * weight;
                }
                v[i] += dx * weight;
                v[i+1] += dy * weight;
                if (j is 13 or 22) v[i+1] = Mathf.Max(.085f, v[i+1]);
            }
        }

        // All receivers face screen left in the supplied coordinates. Keep
        // force local to the upper body, with a later, softer neck response.
        void Recoil(int actor, int hit, int next, float strength)
        {
            int span = Mathf.Min(next - hit, 10);
            for (int i = 1; i < span; ++i)
            {
                var v = AtPose(actor, hit + i);
                float wave = Mathf.Sin(Mathf.PI * i / span);
                float chest = -strength * 7.5f * wave * (1-i/(float)span);
                float neck = -strength * 6.5f * wave * Mathf.SmoothStep(0,1,i/3f);
                var tilt = Quaternion.AngleAxis(chest, Vector3.forward);
                var lag = Quaternion.AngleAxis(neck, Vector3.forward);
                var root = new Vector3(v[0],v[1],v[2]);
                for (int j = 1; j <= 19; ++j)
                {
                    if (j is 6 or 7 or >= 11 and <= 16) continue;
                    int k = j * 3;
                    var p = new Vector3(v[k], v[k+1], v[k+2]);
                    if (j is 2 or 3) p = tilt * p;
                    else if (j is 4 or 5) p = lag * p;
                    else p = root + tilt * (p-root);
                    v[k] = p.x; v[k+1] = p.y; v[k+2] = p.z;
                }
            }
        }

        // Lead with the knee, then sweep the heel back outside the thigh.
        // The original straight return from above the hip to behind the leg
        // passed through the hip socket at F23. Use a C1 offset, zero at both
        // ends and outside the contact window, also on the standalone release.
        static void HeelArc(int frame, float[] p)
        {
            if (frame <= 20 || frame >= 28) return;
            float lift = Mathf.Sin((frame - 20) * Mathf.PI / 8);
            lift *= lift;
            p[66] += .46f * lift;
            p[68] += .12f * lift;
            p[63] += .215f * lift;
            p[64] += .135f * lift;
        }

        // Work in a frame rotating with the fighter. During a half turn,
        // averaging two opposite world vectors would collapse the guard and
        // make LookRotation flip the head at the middle of the move.
        void TurnSample(int frame, float[] p)
        {
            int left = 0;
            while (left + 1 < keys.Length && keys[left + 1].frame < frame) ++left;
            if (left + 1 >= keys.Length) return;
            var lo = keys[left];
            var hi = keys[left + 1];
            float t = (frame - lo.frame) / (float)(hi.frame - lo.frame);
            if (t <= 0 || t >= 1 || lo.a[80] == hi.a[80]) return;
            if (id == "J08_C") t = t * t * (3 - 2 * t);
            float yaw = Mathf.Lerp(lo.a[80], hi.a[80], t);
            var a = Quaternion.Euler(0, lo.a[80] - yaw, 0);
            var b = Quaternion.Euler(0, hi.a[80] - yaw, 0);
            for (int i = 0; i < 26; ++i)
            {
                int k = i * 3;
                bool point = i < 2 || (i >= 8 && (i - 8) % 9 < 6);
                Vector3 Local(float[] v) => new(v[k] - (point ? v[78] : 0),
                    v[k+1], v[k+2] - (point ? v[79] : 0));
                var v = Vector3.Lerp(a * Local(lo.a), b * Local(hi.a), t);
                p[k] = v.x + (point ? p[78] : 0);
                p[k+1] = v.y;
                p[k+2] = v.z + (point ? p[79] : 0);
            }
            p[80] = yaw;
        }

        // Minimise sum w_i (x_i - target_i)^2 + lambda sum (D2 x_i)^2.
        // The symmetric matrix has just two off-diagonals per side. Factor
        // it in linear time with double precision. Pins are restored exactly.
        sealed class CurveFit
        {
            readonly double[] diag, one, two, rhs;
            readonly bool[] pin;

            internal CurveFit(int count)
            {
                diag = new double[count]; one = new double[count];
                two = new double[count]; rhs = new double[count]; pin = new bool[count];
            }

            internal void Filter(MotionKey[] samples, int actor, int d, bool[] stops, int start, bool turn)
            {
                int n = samples.Length;
                int ankle = d >= 39 && d < 42 ? 39 : d >= 66 && d < 69 ? 66 : -1;
                double lambda = turn ? .54 : d < 6 || ankle >= 0 ? 3.6 : 2.25;
                for (int i = 0; i < n; ++i)
                {
                    var v = samples[i].Data(actor);
                    bool grounded = !turn && ankle >= 0 && v[ankle + 1] <= .086f;
                    bool fixedPoint = pin[i] = i <= start || i == n - 1 || stops[i] || grounded;
                    double w = fixedPoint ? 1e8 : 1;
                    diag[i] = w; rhs[i] = w * v[d]; one[i] = two[i] = 0;
                }
                for (int i = 2; i < n; ++i)
                {
                    // The reversal at a strike is intentional, especially in a
                    // jab. Keep a sharp apex rather than flattening that arc.
                    double l = stops[i - 1] ? .055 : lambda;
                    diag[i - 2] += l; diag[i - 1] += 4 * l; diag[i] += l;
                    one[i] -= 2 * l; one[i - 1] -= 2 * l; two[i] += l;
                }
                for (int i = 0; i < n; ++i)
                {
                    if (i > 1)
                    {
                        two[i] /= diag[i - 2];
                        one[i] -= two[i] * one[i - 1];
                        rhs[i] -= two[i] * rhs[i - 2];
                    }
                    if (i > 0)
                    {
                        one[i] /= diag[i - 1];
                        rhs[i] -= one[i] * rhs[i - 1];
                    }
                    diag[i] = Math.Sqrt(diag[i] - one[i] * one[i] - two[i] * two[i]);
                    rhs[i] /= diag[i];
                }
                for (int i = n - 1; i >= 0; --i)
                {
                    if (i + 1 < n) rhs[i] -= one[i + 1] * rhs[i + 1];
                    if (i + 2 < n) rhs[i] -= two[i + 2] * rhs[i + 2];
                    rhs[i] /= diag[i];
                    if (pin[i]) continue;
                    float value = (float)rhs[i];
                    if (ankle >= 0 && d == ankle + 1) value = Mathf.Max(.085f, value);
                    samples[i].Data(actor)[d] = value;
                }
            }
        }

        internal void Sample(int actor, float frame, float[] output) =>
            Interpolate(path, actor, frame, output);

        void Interpolate(MotionKey[] keys, int actor, float frame, float[] output)
        {
            if (actor < 0 || actor >= Actors) throw new ArgumentOutOfRangeException(nameof(actor));
            int i = keys == path ? Mathf.Clamp(Mathf.FloorToInt(frame) - First, 0, keys.Length - 1) : 0;
            while (i < keys.Length - 1 && keys[i + 1].frame <= frame) ++i;
            MotionKey lo = keys[i];
            var x = lo.Data(actor);
            if (i == keys.Length - 1 || frame <= lo.frame)
            {
                Array.Copy(x, output, output.Length);
                return;
            }
            MotionKey hi = keys[i + 1];
            float dt = hi.frame - lo.frame, t = (frame - lo.frame) / dt;
            float s = t * t * (3 - 2 * t), u = t * (1 - t) * dt;
            var y = hi.Data(actor);
            var a = lo.Tangent(actor);
            var b = hi.Tangent(actor);
            for (int k = 0; k < output.Length; ++k)
                output[k] = x[k] + (y[k] - x[k]) * s + u * ((1 - t) * a[k] - t * b[k]);
        }
    }

    public static class MotionSheets
    {
        [Serializable] sealed class Library { public MotionSheet[] sheets = null; }
        static Dictionary<string, MotionSheet> lookup;
        static MotionSheet[] sheets;
        public static MotionSheet[] All
        {
            get
            {
                if (sheets != null) return sheets;
                var library = Load("CombatSheets");
                var techniques = Load("DuelTechniques");
                var tracks = new MotionSheet[library.Length + techniques.Length];
                library.CopyTo(tracks, 0);
                techniques.CopyTo(tracks, library.Length);
                lookup = new Dictionary<string, MotionSheet>(StringComparer.Ordinal);
                foreach (var sheet in tracks)
                {
                    sheet.Prepare();
                    lookup.Add(sheet.id, sheet);
                }
                return sheets = tracks;
            }
        }

        static MotionSheet[] Load(string name)
        {
            var asset = Resources.Load<TextAsset>(name);
            if (!asset) throw new InvalidOperationException(name + ".json is missing");
            return JsonUtility.FromJson<Library>(asset.text).sheets;
        }

        public static MotionSheet Get(string id)
        {
            _ = All;
            return lookup[id];
        }
    }
}
