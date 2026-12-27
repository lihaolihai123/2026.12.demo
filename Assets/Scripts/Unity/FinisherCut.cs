using UnityEngine;

namespace Cd.Duel
{
    // The live arena and the film share one seam in bottom-left viewport space.
    // All times are confirmed film ticks. No change to simulation or damage timing.
    internal readonly struct FinisherCut
    {
        // Six fully covered ticks span even a 100 ms local catch-up step.
        internal const int Seal = 8, Reveal = 13, Open = 29, End = 34;
        internal const int RimLight = 24;
        internal readonly int tick;
        internal readonly bool paper;
        internal readonly Vector2 hand, focus, picture;
        internal readonly float direction, spread, power, phase, close, opening;
        internal readonly Vector4 axis;

        internal static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        internal FinisherCut(int frame, bool book, Vector2 start, float sign, Vector2 target, float aspect)
        {
            tick = frame;
            paper = book;
            hand = start;
            direction = sign;
            float fit = Mathf.Max(.01f, aspect) * (9f / 16);
            picture = new Vector2(Mathf.Min(1, 1 / fit), Mathf.Min(1, fit));
            var mid = new Vector2(.5f, .5f);
            focus = paper ? mid + Vector2.Scale(target - mid, picture) : target;
            close = Ease(0, Seal, tick);
            opening = Ease(Reveal, Open, tick);
            power = 1 - Ease(RimLight, End, tick);
            phase = (tick - Seal) * .23f;

            // Open the page toward the writing finger. First reveal the face
            // over the bowl, then let the lower crest meet its gold rim.
            Vector2 destination = paper ? focus : new Vector2(.5f, .61f);
            float startSlope = sign * (paper ? .51f : .44f), endSlope = sign * (paper ? .105f : .12f);
            Vector2 pivot = Vector2.Lerp(hand, destination, opening);
            axis = new Vector4(pivot.x, pivot.y, Mathf.Lerp(startSlope, endSlope, opening), power);
            // Size each sweep once from its OWN endpoint. Re-fitting the width
            // every tick can pull an opening edge back across the face on a side swap.
            spread = Radius(hand, startSlope, paper) * (1 - close) + Radius(destination, endSlope, paper) * opening;
        }

        static float Radius(Vector2 point, float slope, bool paper)
        {
            float a = paper ? point.x - point.y * slope : point.y - point.x * slope;
            float b = a + slope;
            return Mathf.Max(Mathf.Max(a, b), 1 - Mathf.Min(a, b)) + (paper ? .035f : .15f);
        }

        internal float Centre(float along)
        {
            if (paper) return axis.x + (along - axis.y) * axis.z;
            float x = (along - axis.x) * direction;
            // Keep the same front as DuelRiceWave, including the mirrored side.
            return axis.y + x * direction * axis.z + .068f * Mathf.Sin(8.1f*x - phase)
                + .027f * Mathf.Sin(18*x + 1.3f*phase);
        }
    }
}
