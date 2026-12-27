using Cd.Combat;
using UnityEngine;
using static Cd.Duel.DuelStrokes;
using static Cd.Duel.DuelVfxProfile;

namespace Cd.Duel
{
    internal sealed partial class DuelVfx
    {
        struct CastTrace
        {
            internal Vector3 point;
            internal int frame, sign;
            internal bool first, water;
        }

        CastTrace cast;
        bool contestActive;

        // A confirmed stop persists in the checkpoint. Only the edge from a
        // visible cast may shed particles, including when render ticks skip.
        void ObserveCast(int frame, CloudeView one, CloudeView two, in FighterSnapshot a,
            in FighterSnapshot b, int chargeA, int chargeB, FinisherStop stopped)
        {
            if (chargeA > 0 && chargeB > 0)
            {
                // Simultaneous inputs can enter the contest without a single-player windup.
                if (!contestActive && chargeA <= MatchRules.FinisherChargeFrames + 4)
                    Emit(Cue.Clash, (one.CastPoint + two.CastPoint) * .5f, a.Facing, frame);
                contestActive = true;
                cast = default;
                return;
            }
            contestActive = false;
            if (chargeA > 0 || chargeB > 0)
            {
                bool left = chargeA > 0;
                var view = left ? one : two;
                cast = new CastTrace { point = view.CastPoint, frame = frame, first = left,
                    water = view.Fish, sign = left ? a.Facing : b.Facing };
                return;
            }
            if (cast.sign == 0) return;
            if (stopped is FinisherStop.Evaded or FinisherStop.OutOfReach or FinisherStop.Interrupted)
            {
                int age = Mathf.Max(0, frame - cast.frame - 1);
                int sign = stopped == FinisherStop.Interrupted ? -cast.sign : cast.sign;
                Emit(Cue.Scatter, cast.point, sign, frame, age: age, water: cast.water);
            }
            cast = default;
        }

        // Three joined strips share a centreline. The broken narrow edge is
        // the light caught by the water or the dry bristles of the pen.
        void Brush(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float width, float alpha, bool water)
        {
            if (alpha < .015f || width < .001f) return;
            Color32 baseColor = Fade(water ? Blue : Ink, (water ? .68f : .94f) * alpha);
            Color32 edge = Fade(water ? Cyan : Gold, alpha);
            Color32 fine = Fade(water ? Foam : Pearl, .92f * alpha);
            Vector2 prev = a, old = O;
            const int steps = 19;
            for (int k = 1; k <= steps; k++)
            {
                float t = k / (float)steps, v = 1 - t;
                Vector2 p = a * (v*v*v) + b * (3*v*v*t) + c * (3*v*t*t) + d * (t*t*t);
                Vector2 slope = (b-a) * (v*v) + (c-b) * (2*v*t) + (d-c) * (t*t);
                Vector2 n = new Vector2(-slope.y, slope.x).normalized * (4 * width * t * v);
                draw.Quad(prev-old, prev+old, p+n, p-n, baseColor, baseColor);
                draw.Quad(prev+old*.64f, prev+old, p+n, p+n*.64f, edge, edge);
                if (k % 6 != 2)
                    draw.Quad(prev-old*.75f, prev-old*.57f, p-n*.57f, p-n*.75f, fine, fine);
                prev = p;
                old = n;
            }
        }

        void Windup(CloudeView view, in FighterSnapshot fighter, int tick)
        {
            bool water = view.Fish;
            float u = Mathf.InverseLerp(1, MatchRules.FinisherChargeFrames - 1, tick);
            float gather = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.03f, .65f, u));
            float snap = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.58f, .98f, u));
            float r = .044f + .055f * gather + .045f * snap;
            draw.At(view.CastPoint, fighter.Facing);
            if (!reduced)
            {
                Vector2 feet = draw.Local(Floor(fighter));
                if (water) LiftWater(feet, u, gather, snap);
                else DrawInk(feet, u, gather, snap);
            }

            // This compact silhouette remains visible in reduced mode.
            if (water)
            {
                float angle = 216 * u;
                for (int i = 0; i < 2; i++, angle += 180)
                {
                    draw.Arc(O, r * 1.36f, r, angle, 132, .008f + .012f * gather, Cyan);
                    var drop = Axis(angle) * (r * 1.38f);
                    draw.Halo(drop, .029f, .043f, Foam);
                }
            }
            else
            {
                draw.Slash(O, Axis(43), 1.83f * r, r * 1.41f, .035f, Ink);
                draw.Slash(O, Axis(43), 1.74f * r, r * 1.36f, .012f, Gold);
            }
            var tint = water ? Cyan : Gold;
            draw.Halo(O, r * 1.9f, r * 1.48f, Fade(tint, reduced ? .44f : .82f));
            draw.Halo(O, r * .73f, r * .73f, Pearl);
            draw.Slash(O, Axis(water ? 29 : 43), r, r * 1.2f, .012f, Pearl);
            if (!reduced) draw.Slash(O, Axis(water ? 119 : 133), r*.7f, r*.74f, .007f, Pearl);
        }

        void DrawInk(Vector2 feet, float u, float gather, float snap)
        {
            var back = feet + new Vector2(-.58f, .28f);
            var tip = new Vector2(.075f + .1f * snap, .09f + .12f * snap);
            var bend = new Vector2(-.29f - .14f * snap, -.53f + .22f * u);
            var start = Vector2.Lerp(new Vector2(-.18f, -.17f), back, gather);
            Brush(start, start + new Vector2(.43f, -.17f), bend, tip,
                .022f + .067f * gather - .028f * snap, .96f * gather, false);
            Brush(start + Y*.14f, start + X*.46f, bend - Y*.11f, tip + X*.094f,
                .014f + .009f * gather, .76f * gather, false);
            for (int j = 0; j < 9; j++)
            {
                float t = Mathf.Repeat(j * .618f + u * .91f, 1);
                float spread = .15f * Mathf.Sin(j * 2.4f + u * 3);
                Vector2 p = Vector2.Lerp(start, tip, t) + Y * (spread * (1-t) - .09f);
                float a = 4 * t * (1 - t) * gather;
                draw.Slash(p, Axis(28 + 48 * t), .035f + .073f * t, .024f,
                    j % 3 == 0 ? .011f : .003f, Fade(j % 3 == 0 ? Ink : Gold, a));
            }
        }

        void LiftWater(Vector2 feet, float u, float gather, float snap)
        {
            float flow = u * 4.8f;
            for (int i = -1; i <= 1; i += 2)
            {
                float spread = .44f + i * .23f * Mathf.Cos(flow);
                var start = feet + X * (.16f + i * .39f);
                var curl = new Vector2(spread, -.37f + i * .11f);
                var control = new Vector2(i * .34f, feet.y * .44f);
                var end = Axis(162 * u + i * 90) * (.13f + .07f * snap);
                Brush(start, control, curl, end, .032f + .025f * gather, gather * .9f, true);
                draw.Arc(feet, .44f, .074f, u * 92 + i * 90, 111, .013f, Fade(Cyan, .76f * gather), 14);
            }
            for (int j = 0; j < 13; j++)
            {
                float t = Mathf.Repeat(j * .387f + u * 1.48f, 1);
                Vector2 p = Vector2.Lerp(feet, O, t);
                p.x += (.52f - .28f*t) * Mathf.Sin(j * 5.2f + t * 4);
                float life = 4 * t * (1 - t) * gather;
                float size = .012f + .009f * (j % 4);
                draw.Halo(p, size, size * 1.53f, Fade(Cyan, life));
                draw.Halo(p + Y * size * .3f, size * .59f, size * .64f, Fade(Foam, life));
            }
        }

        void SplitAtGuard(in Effect fx, float t)
        {
            float a = 1 - t;
            Vector2 from = draw.Local(fx.castPoint);
            if (!reduced && from.x < -.04f && from.sqrMagnitude < 12 && t < .68f)
            {
                from *= 1 - Mathf.SmoothStep(0, 1, t / .68f);
                Brush(from, from * .67f + Y * .15f, from * .28f + Y * .067f,
                    O, .033f * a, a, fx.water);
            }
            for (int i = -1; i <= 1; i += 2)
            {
                var end = new Vector2(-.19f - Out(t) * .3f, i * (.27f + .27f * Out(t)));
                if (reduced) draw.Line(O, end, .016f*a, 0, fx.water ? Cyan : Gold, Fade(Pearl, 0));
                else Brush(O, new Vector2(-.14f, i * .07f), end + X * .24f, end, .038f * a, a, fx.water);
            }
        }

        void Scatter(in Effect fx, float t)
        {
            float fade = (1 - t) * (1 - t);
            int count = reduced ? 3 : 9;
            for (int i = 0; i < count; i++)
            {
                float seed = Mathf.Repeat(fx.seed + i * .618f, 1);
                Vector2 v = Axis(144 * seed - 60);
                Vector2 p = v * ((.06f + .42f * Out(t)) * (.51f + seed));
                p.y -= t*t * (fx.water ? .51f : .23f);
                if (fx.water) draw.Halo(p, .033f, .048f, Fade(i % 2 == 0 ? Cyan : Foam, fade));
                else draw.Slash(p, v, .062f, .016f, .012f, Fade(i % 3 == 0 ? Ink : Gold, fade));
            }
        }
    }
}
