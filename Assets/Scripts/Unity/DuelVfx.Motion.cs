using Cd.Combat;
using UnityEngine;
using static Cd.Duel.DuelVfxProfile;
using static Cd.Duel.DuelStrokes;

namespace Cd.Duel
{
    internal sealed partial class DuelVfx
    {
        void Landing(in Effect fx, float t)
        {
            if (fx.cue == Cue.Slide)
            {
                if (fx.age < DuelClash.HoldTicks) return;
                t = Mathf.InverseLerp(DuelClash.HoldTicks, fx.duration, fx.age);
            }
            bool hard = fx.cue == Cue.Fall;
            float radius = hard ? .75f : .42f;
            float r = radius * (.38f + .72f * Out(t));
            float a = 1 - t;
            if (hard)
            {
                draw.Arc(O, r, .044f + .063f * t, 0, 360, .014f * a, Fade(Dust, .9f * a), 28, false);
                draw.Arc(Y * .035f, .7f * r, .063f, 3, 174, .024f * a, Fade(Pearl, a));
            }
            for (int i = -1; i <= 1; i += 2)
            {
                if (fx.cue == Cue.Slide && i > 0) continue;
                Vector2 basePoint = X * r * .44f * i;
                draw.Line(basePoint, basePoint + X * i * r * .75f, .028f * a, 0, Fade(Dust, a), Fade(Dust, 0));
                int wisps = reduced ? 1 : hard ? 5 : 3;
                for (int j = 0; j < wisps; ++j)
                {
                    float k = Mathf.Repeat(fx.seed + .382f * j, 1);
                    var p = new Vector2(i * r * (.39f + .69f * k), radius * (.075f + k * .74f * t * a));
                    float size = radius * (.079f + .123f * k) * (.6f + Out(t));
                    draw.Halo(p, size * 1.54f, size, Fade(Dust, .49f * a));
                    if (hard && !reduced)
                        draw.Slash(p, new Vector2(i, .41f), size * .59f, .021f, .009f * a, Fade(Gold, a));
                }
            }
        }

        void Energy(in Effect fx, float t)
        {
            float r = .16f + .56f * Out(t);
            float a = 1 - t;
            bool burst = fx.cue == Cue.Burst;
            bool falling = fx.cue == Cue.Interrupt;
            if (burst)
            {
                draw.Arc(O, r, r * .23f, 0, 360, .025f * a, Fade(Cyan, a), 28, false);
                draw.Arc(Y * (.02f + .18f * t), r * .76f, r * .17f, -175, 172, .034f * a, Fade(Pearl, a));
            }
            int count = reduced ? 4 : burst ? 12 : 9;
            for (int i = 0; i < count; ++i)
            {
                float k = Mathf.Repeat(i * .688f + fx.seed, 1);
                float sign = i % 2 == 0 ? -1 : 1;
                float x = (.08f + k * .35f) * sign;
                float y = falling ? .39f - .91f * t * t :
                    (burst ? .06f : -.71f) + Out(t) * (1.06f + .66f * k);
                var v = new Vector2(.124f * sign, falling ? -1 : 1);
                Vector2 p = new(x + v.x * t, y);
                var tint = burst ? Cyan : falling ? Rose : Gold;
                draw.Slash(p, v, (.055f + .37f * k) * a, .085f * a, .016f * a, Fade(tint, a));
                if (!reduced) draw.Halo(p, .05f, .095f, Fade(Pearl, .55f * a));
            }
        }

        static void Prepare(Trail trail, in FighterSnapshot f)
        {
            if (f.Move == trail.move && f.Facing == trail.sign && f.ActionFrame >= trail.frame &&
                f.AttackIndex == trail.index) return;
            trail.Clear();
            trail.move = f.Move;
            trail.sign = f.Facing;
            trail.index = f.AttackIndex;
        }

        void Track(Trail trail, CloudeView view, in FighterSnapshot f, int charge)
        {
            if (charge > 0)
            {
                trail.Clear();
                Windup(view, f, charge);
                return;
            }
            if (f.State != FighterStateType.Attack || f.Move is MoveId.None or MoveId.Finisher ||
                view.LandingFromAirStrike)
            {
                trail.Clear();
                return;
            }
            Prepare(trail, f);
            bool sample = f.ActionFrame != trail.frame;
            trail.frame = f.ActionFrame;
            if (f.Move == MoveId.Ultimate)
            {
                if (f.ActionFrame is >= PulseStart and <= PulseEnd) Pulse(trail, view, f);
                return;
            }
            if (reduced || f.Move is MoveId.Normal or MoveId.BodyRush or MoveId.ShinTap) return;
            var strike = Strike.Get(f.Move);
            if (f.ActionFrame < strike.First - 6 || f.ActionFrame > strike.Last + 5)
            {
                trail.count = 0;
                return;
            }
            Vector3 p = view.Leading(f.Move, f.Facing);
            p.z = 0;
            if (sample)
            {
                if (trail.count > 0 && (p - trail.points[0]).sqrMagnitude > .91f) trail.count = 0;
                trail.count = Mathf.Min(trail.count + 1, trail.points.Length);
                for (int i = trail.count - 1; i > 0; --i) trail.points[i] = trail.points[i - 1];
            }
            trail.points[0] = p;
            draw.At(p);
            float visibility = Mathf.InverseLerp(strike.Last + 5, strike.Last, f.ActionFrame);
            float width = f.Move is MoveId.Roundhouse or MoveId.AirKick or MoveId.Sweep ? .041f : .023f;
            for (int i = 1; i < trail.count; i++)
            {
                float u = 1 - (float)i / trail.count;
                Vector2 a = draw.Local(trail.points[i - 1]);
                Vector2 b = draw.Local(trail.points[i]);
                draw.Line(a, b, width * u, width * u * .7f, Fade(Gold, visibility * .4f * u),
                    Fade(Pearl, visibility * .29f * u));
            }
        }

        void Pulse(Trail trail, CloudeView view, in FighterSnapshot f)
        {
            Vector3 hand = view.Palms;
            hand.z = 0;
            draw.At(hand, f.Facing);
            float release = Mathf.InverseLerp(PulseStart, 18, f.ActionFrame);
            float fade = Mathf.InverseLerp(PulseEnd + 1, 22, f.ActionFrame);
            float radius = .084f + .066f * release;
            if (!reduced) draw.Halo(O, radius * 1.47f, radius * 1.47f, Fade(Cyan, .65f * fade));
            draw.Arc(O, radius * .53f, radius, 0, 360, .011f * fade, Fade(Foam, fade), 18, false);
            var tip = new Vector3((float)f.X + f.Facing * (float)Strike.Get(f.Move).Reach,
                (float)(f.Y + Strike.Get(f.Move).Height), 0);
            Vector2 end = draw.Local(trail.clipped ? trail.end : tip) * Out(release);
            // For a point-blank block the hands can already be beyond the
            // leading forearm. Let the shield own the light at that point.
            if (end.x < .025f) return;
            if (!reduced) draw.Line(O, end, .094f * fade, .044f * fade, Fade(Blue, .42f), Fade(Blue, .18f * fade));
            draw.Line(O, end, .038f * fade, .021f * fade, Fade(Cyan, fade), Fade(Cyan, .8f * fade));
            draw.Line(O, end, .017f * fade, .008f * fade, Fade(Pearl, fade), Fade(Foam, fade));
            if (!trail.clipped) draw.Slash(end, Y, .081f, .093f, .018f, Fade(Cyan, fade));
        }

        void Windup(CloudeView view, in FighterSnapshot f, int tick)
        {
            bool water = view.Fish;
            float u = Mathf.Clamp01(tick / 11f);
            float phase = tick * (water ? 7 : 4);
            float r = .064f + .076f * u;
            Vector3 p = water ? view.Palms : view.PenTip;
            p.z = 0;
            draw.At(p, f.Facing);
            if (water)
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    float v = i * phase + (i == 1 ? 0 : 180);
                    draw.Arc(O, r + .17f * (1 - u), r, v, 146, .017f * u, Cyan);
                    Vector2 drop = Axis(v) * r * 1.22f;
                    draw.Halo(drop, .036f, .047f, Foam);
                }
                draw.At(Floor(f), f.Facing);
                draw.Arc(O, .25f + .21f * u, .06f, 0, 360, .012f, Fade(Cyan, .73f * u), 24, false);
            }
            else
            {
                float line = .16f + .34f * u;
                Vector2 tip = Axis(48) * (.07f + .07f * u);
                draw.Slash(O, Axis(48), line * .55f, r * 1.2f, .031f, Ink);
                draw.Slash(O, Axis(48), line * .51f, r, .009f, Gold);
                if (u > .33f)
                {
                    Vector2 back = new(-line * 1.56f, line * .49f);
                    Vector2 corner = new(-line * .9f, -line * .19f);
                    draw.Line(back, corner, .003f, .023f * u, Ink, Ink);
                    draw.Line(corner, tip, .019f * u, .003f, Ink, Gold);
                    draw.Line(back, tip, .009f * u, 0, Fade(Pearl, .72f), Gold);
                }
            }
            if (!reduced)
            {
                draw.At(p);
                draw.Halo(O, r, r, Fade(water ? Cyan : Gold, .64f * u));
                draw.Slash(O, Axis(phase), .077f, .101f, .013f * u, Pearl);
            }
        }
    }
}
