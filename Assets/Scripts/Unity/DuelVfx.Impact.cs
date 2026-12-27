using Cd.Combat;
using UnityEngine;
using static Cd.Duel.DuelVfxProfile;
using static Cd.Duel.DuelStrokes;

namespace Cd.Duel
{
    internal sealed partial class DuelVfx
    {
        static float Out(float t) => t * (2 - t);
        static readonly Vector2 O = Vector2.zero;
        static readonly Vector2 X = Vector2.right;
        static readonly Vector2 Y = Vector2.up;

        void Draw(in Effect fx)
        {
            float t = Mathf.Clamp01(fx.age / fx.duration);
            draw.At(fx.point, fx.sign);
            if (fx.move == MoveId.Finisher && fx.cue is Cue.Block or Cue.Break or Cue.Parry)
                SplitAtGuard(fx, t);
            switch (fx.cue)
            {
                case Cue.Scatter: Scatter(fx, t); break;
                case Cue.Block: Shield(fx, t); break;
                case Cue.Break: Shatter(fx, t); break;
                case Cue.Parry: Deflect(fx, t); break;
                case Cue.Clash: Lock(fx, t); break;
                case Cue.Slide: case Cue.Land: case Cue.Fall: Landing(fx, t); break;
                case Cue.Rise: case Cue.Burst: case Cue.Interrupt: Energy(fx, t); break;
                default: StrikeMark(fx, t); break;
            }
        }

        // A fixed spread per event. No random number generator is sampled
        // during rendering, so pausing and higher refresh rates cannot flicker.
        void Chips(in Effect fx, float t, float heading, float spread, float size, int count, Color32 tint)
        {
            if (reduced) return;
            float flight = Out(t), fade = 1 - t * t;
            for (int i = 0; i < count; i++)
            {
                float k = Mathf.Repeat(fx.seed + i * .618034f, 1);
                float arc = (i + k * .6f) / count - .5f;
                Vector2 v = Axis(heading + spread * arc);
                float reach = size * (.42f + .62f * k);
                Vector2 p = v * reach * (.21f + .84f * flight) - Y * (.16f * t * t);
                Color32 c = Fade(i % 3 == 0 ? Pearl : tint, fade);
                draw.Slash(p, v, (.125f + .16f * k) * reach * (1 - t), .047f * reach,
                    (.006f + .009f * k) * fade, c);
            }
        }

        void StrikeMark(in Effect fx, float t)
        {
            float tilt = Tilt(fx.move);
            float size = fx.cue == Cue.Light ? .25f : fx.cue == Cue.Drive ? .37f : .47f;
            float k = 1 - Out(t), spread = size * (.47f + Out(t));
            Vector2 direction = Axis(tilt);
            if (!reduced)
            {
                draw.Halo(O, size, size * .7f, Fade(Ember, .66f * k));
                if (fx.age < 1) draw.Halo(O, size * .55f, size * .46f, Pearl);
            }
            if (fx.cue != Cue.Light)
            {
                Vector2 push = direction * (size * .23f * Out(t));
                draw.Arc(push, spread * .69f, spread, tilt - 76, 152, .041f * k, Fade(Ember, 1 - t));
                draw.Arc(push, spread * .63f, spread * .91f, tilt - 58, 130, .015f * k, Fade(Pearl, 1 - t));
                if (fx.cue == Cue.Heavy)
                {
                    draw.Arc(O, spread * .94f, spread, tilt + 121, 119, .021f * k, Fade(Gold, 1 - t));
                    if (fx.move == MoveId.Roundhouse)
                        draw.Arc(-X * .26f, .29f + .13f * Out(t), .37f, -89, 122, .037f * k, Fade(Pearl, k));
                    if (fx.move == MoveId.Ultimate)
                        draw.Arc(O, .07f + .09f * Out(t), spread, 0, 360, .015f * k, Fade(Cyan, 1 - t), 24, false);
                }
            }
            if (t < .67f)
            {
                float flash = 1 - t / .67f;
                float r = size * (.45f + .55f * flash);
                // A dark outer edge makes the silhouette legible on daylight maps.
                draw.Slash(O, direction, r * .65f, r, .079f * flash, Fade(Ink, .64f * flash));
                draw.Slash(O, direction, r * .59f, r * 1.13f, .057f * flash, Fade(Gold, flash));
                draw.Slash(O, Axis(tilt + 74), r * .49f, r * .76f, .034f * flash, Fade(Gold, flash));
                draw.Slash(O, Axis(tilt - 48), r * .55f, r * .69f, .023f * flash, Fade(Ember, flash));
                draw.Slash(O, direction, .21f * r, .77f * r, .025f * flash, Fade(Pearl, flash));
            }
            Chips(fx, t, tilt, 192, size * 1.61f, fx.cue == Cue.Light ? 6 : 9, Gold);
        }

        void Shield(in Effect fx, float t)
        {
            float a = 1 - t, wave = Out(t);
            float h = .24f + .16f * wave;
            float width = .17f - .084f * Mathf.Sin(Mathf.PI * t);
            Vector2 back = X * (width + .047f * Mathf.Sin(Mathf.PI * t));
            if (!reduced) draw.Halo(back * .55f, width * 1.6f, h, Fade(Blue, .65f * a));
            draw.Arc(back, width, h, 99, 162, .052f * a, Fade(Ink, .86f * a));
            draw.Arc(back, width, h, 102, 156, .036f * a, Fade(Cyan, a));
            draw.Arc(back, width + .018f, h, 118, 124, .012f * a, Fade(Foam, a));
            if (!reduced)
            {
                draw.Arc(back, width + wave * .17f, h * 1.24f, 107, 146, .015f * a, Fade(Cyan, .83f * a));
                draw.Arc(back + X * .058f, width, h * .87f, 125, 110, .018f * a, Fade(Blue, a));
            }
            if (fx.move == MoveId.Ultimate)
                for (int i = -1; i <= 1; i += 2)
                {
                    var v = new Vector2(-.24f, i * .42f);
                    draw.Line(O, v * (.68f + wave), .045f * a, 0, Fade(Foam, a), Fade(Cyan, 0));
                    draw.Arc(-X * .24f, .24f, .47f, 0, i * 89, .023f * a, Fade(Cyan, a));
                }
            Chips(fx, t, 180, 134, .43f, 6, Cyan);
        }

        void Deflect(in Effect fx, float t)
        {
            float k = 1 - Out(t);
            float r = .102f + .25f * k;
            if (!reduced) draw.Halo(O, r, r, Fade(Gold, .31f * k));
            draw.Arc(O, r, r, 0, 360, .017f * (1 - t), Fade(Gold, 1 - t), 24, false);
            if (t < .5f)
            {
                float u = 1 - t * 2;
                for (int i = -1; i <= 1; i += 2)
                {
                    var v = Axis(44 * i);
                    draw.Slash(O, v, .37f * u, .29f * u, .05f * u, Fade(Ink, u));
                    draw.Slash(O, v, .39f * u, .32f * u, .031f * u, Fade(Gold, u));
                    draw.Slash(O, v, .3f * u, .21f * u, .014f * u, Fade(Pearl, u));
                }
            }
            draw.Slash(-X * (.052f + .49f * Out(t)), -X, .17f * k, .04f, .024f * (1 - t), Fade(Pearl, 1 - t));
            Chips(fx, t, 180, 78, .62f, 5, Gold);
        }

        void Shatter(in Effect fx, float t)
        {
            float fly = Mathf.InverseLerp(.1f, 1, t);
            if (t < .33f)
            {
                float u = 1 - t * 3;
                draw.Arc(X * .13f, .16f, .355f, 98, 164, .047f, Fade(Cyan, u));
                if (!reduced) draw.Halo(O, .37f, .45f, Fade(Rose, .7f * u));
            }
            int shards = reduced ? 5 : 8;
            for (int i = 0; i < shards; i++)
            {
                float angle = 360f * i / shards + fx.seed * 20;
                var v = Axis(angle);
                var skew = Axis(angle + (i % 2 == 0 ? 34 : -32));
                float reach = .32f + .32f * Mathf.Repeat(.601f * i + fx.seed, 1);
                if (t < .33f)
                {
                    Vector2 corner = v * .107f;
                    draw.Line(O, corner, .014f, .009f, Pearl, Rose);
                    draw.Line(corner, corner + .13f * skew, .01f, .002f, Rose, Rose);
                }
                float fade = 1 - fly * fly;
                Vector2 point = v * (.095f + reach * Out(fly)) + new Vector2(.14f, -.31f * fly) * fly;
                Vector2 spin = Axis(angle + fly * (i % 2 == 0 ? -99 : 151));
                draw.Slash(point, spin, .097f * fade, .038f * fade, .039f * fade, Fade(Ink, fade));
                draw.Slash(point, spin, .089f * fade, .034f * fade, .031f * fade, Fade(i % 3 == 1 ? Cyan : Rose, fade));
                draw.Line(point, point + .078f * spin, .014f * fade, 0, Fade(Pearl, fade), Fade(Rose, fade));
            }
            Chips(fx, t, 0, 350, .71f, 7, Rose);
        }

        void Lock(in Effect fx, float t)
        {
            float release = Mathf.InverseLerp(DuelClash.HoldTicks, fx.duration, fx.age);
            float alpha = 1 - release;
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 p = X * i * (.135f + Out(release) * .295f);
                var color = i == 1 ? Cyan : Gold;
                draw.Arc(p, .16f, .268f, i == 1 ? 108 : -72, 144, .043f * alpha, Fade(color, alpha));
                draw.Arc(p, .148f, .196f, i == 1 ? 120 : -60, 120, .014f * alpha, Fade(Pearl, alpha));
                Chips(fx, t, i * 90, 116, .46f, 4, color);
            }
            if (!reduced && release == 0)
                draw.Slash(O, Y, .22f, .24f, .032f * (1 - t), Pearl);
        }
    }
}
