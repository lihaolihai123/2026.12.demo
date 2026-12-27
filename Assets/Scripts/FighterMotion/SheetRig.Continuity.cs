using UnityEngine;

namespace Cd.Duel
{
    public sealed partial class SheetRig
    {
        // A smooth hand path alone cannot disambiguate the roll of a bent
        // forearm. Solve rotations around the requested point on the clip,
        // never around the last *displayed* frame. This also works on a seek,
        // a rollback or when two fighters run at different playback rates.
        const int Radius = 6, Channels = 10, LookAhead = Radius + 2;
        const int Slots = 2 * LookAhead + 2;
        // Adjacent frames share the inner passes of the same symmetric
        // filter. One slot owns all six passes of a particular sampled pose.
        readonly Quaternion[] fitted = new Quaternion[Slots * Channels * Radius];
        readonly byte[] ready = new byte[Slots * Channels];
        // The guide and its tangent belong to the integer sample. Invalidate
        // both with the sample's slot, including on backward and cross-role seeks.
        readonly Quaternion[] guides = new Quaternion[Slots * Channels];
        readonly Quaternion[] controls = new Quaternion[Slots * Channels];
        readonly int[] guideMask = new int[Slots], controlMask = new int[Slots];
        readonly Quaternion[] outgoing = new Quaternion[Channels];
        readonly Quaternion[] incoming = new Quaternion[Channels];
        readonly int[] stamp = new int[Slots];
        readonly Quaternion[] samples = new Quaternion[Slots * Channels];
        readonly bool[] hold = new bool[Slots];
        Transform[] limbs;
        MotionSheet active, departure;
        int role, direction;
        bool stationary, probing;
        float previousBlend;

        void BindContinuity()
        {
            limbs = new[] { left.arm.t, left.elbow.t, left.wrist.t,
                right.arm.t, right.elbow.t, right.wrist.t,
                right.thigh.t, right.knee.t, left.thigh.t, left.knee.t };
        }

        void ReadRotations(Quaternion[] output, int start, int count = Channels)
        {
            var inv = Quaternion.Inverse(model.rotation);
            for (int i = 0; i < count; i++) output[start + i] = inv * limbs[i].rotation;
        }

        void BlendPose(float blend, int facing)
        {
            bool previousStep = departure?.IsShuffle == true;
            bool dash = active.id is "D_Dash" or "D_Back";
            bool stepping = (active.IsShuffle || dash) && (previousStep || departure?.id == "M01");
            bool stopping = previousStep && active.id == "M01";
            // Set the raised foot down first. On double support recover the
            // shoe furthest from its neutral position first.
            bool leftFirst = stopping && (Mathf.Abs(from[13].y - from[22].y) > .004f
                ? from[13].y > from[22].y
                : Mathf.Abs(from[13].x - pose[13].x) > Mathf.Abs(from[22].x - pose[22].x));
            for (int i = 0; i < pose.Length; ++i)
            {
                if (i is (>= 13 and <= 15) or (>= 22 and <= 24))
                {
                    if (stepping)
                    {
                        // The new curve already includes this tick's travel.
                        // Crossfading a planted ankle would drag it with the root.
                        // If a tap interrupted a recovery, fade only its offset.
                        if (dash || !previousStep)
                        {
                            // A dash has already travelled on tick one. Its
                            // unshifted stance is stored on the final frame.
                            var rest = dash ? active.keys[^1].a : active.keys[0].a;
                            int j = i * 3;
                            var neutral = new Vector3(rest[j] * facing, rest[j + 1], -rest[j + 2] * facing);
                            pose[i] += (from[i] - neutral) * (1 - blend);
                        }
                        continue;
                    }
                    if (stopping)
                    {
                        float delay = (i < 22) == leftFirst ? 0 : .23f;
                        float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(delay, delay + .77f, blend));
                        var target = pose[i];
                        pose[i] = Vector3.Lerp(from[i], target, t);
                        if (i == 13 || i == 22)
                        {
                            float lift = Mathf.Min(.024f, .13f * Mathf.Abs(target.x - from[i].x));
                            pose[i].y = Mathf.Max(pose[i].y, target.y + 4 * t * (1 - t) * lift);
                        }
                        continue;
                    }
                }
                pose[i] = Vector3.Lerp(from[i], pose[i], blend);
            }
        }

        void Evaluate(MotionSheet sheet, int actor, float frame, bool inPlace, int facing, float blend)
        {
            if (sheet != active || actor != role || inPlace != stationary || facing != direction)
            {
                active = sheet; role = actor; stationary = inPlace; direction = facing;
                for (int i = 0; i < stamp.Length; i++) stamp[i] = int.MinValue;
            }

            frame = Mathf.Clamp(frame, sheet.First, sheet.Frames);
            int first = Mathf.FloorToInt(frame), last = Mathf.CeilToInt(frame);
            // Shuffle guards are smooth periodic curves. They only need the
            // current interval, even across a loop or a direction change.
            bool walking = sheet.IsShuffle;
            int a = walking ? first : Mathf.Max(sheet.First, first - LookAhead);
            int b = walking ? last : Mathf.Min(sheet.Frames, last + LookAhead);
            // At normal speed one new pose enters the window per tick. Skip
            // fingers, face, dress and hair while sampling the guide rotations.
            probing = true;
            // A kick needs both neighbours even just outside the active window.
            // Non-kicks never use leg guides. Skip their transform reads entirely.
            int sampled = AirKick ? Channels : sheet.Roundhouse != 0 || FixedRightKick ? 8 : 6;
            for (int f = a; f <= b; ++f)
            {
                int slot = f % stamp.Length;
                if (stamp[slot] == f) continue;
                Read(sheet, actor, f, inPlace, facing);
                Solve(sheet.id, f);
                ReadRotations(samples, slot * Channels, sampled);
                System.Array.Clear(ready, slot * Channels, sampled);
                guideMask[slot] = controlMask[slot] = 0;
                stamp[slot] = f;
                hold[slot] = walking || f == sheet.First || f == sheet.Frames;
                if (walking) continue;
                foreach (var k in sheet.keys)
                    if (k.frame == f && k.stop > 0) { hold[slot] = true; break; }
            }
            probing = false;
            Read(sheet, actor, frame, inPlace, facing);
            if (blend < 1) BlendPose(blend, facing);
            // Follow the moving target from the last blended orientation.
            // Slerping from a fixed start can switch hemispheres mid-crossfade
            // when the target passes 180 degrees (jab into the opposite hand).
            float step = blend >= 1 ? 1 : Mathf.InverseLerp(previousBlend, 1, blend);
            previousBlend = blend;
            int count = AirKick ? Channels : AirborneKick() ? 8 : 6;
            for (int i = 0; i < count; ++i)
            {
                var q = Guide(first, i);
                if (last != first)
                    q = walking ? Quaternion.SlerpUnclamped(q, Guide(last, i), frame - first)
                                : Arc(first, i, q, frame - first);
                incoming[i] = blend < 1 ? Quaternion.Slerp(outgoing[i], q, step) : q;
                if (blend < 1) outgoing[i] = incoming[i];
            }
            swing = MotionSheet.Sway.Mix(oldSwing,sheet.SampleSway(actor,frame),blend);
            Solve(sheet.id, frame);
        }

        // Share a tangent on both sides of the sample. The control rotations
        // are local to the clip, so neither a seek nor a role swap has a history.
        Quaternion Arc(int f, int channel, Quaternion start, float t)
        {
            var end = Guide(f + 1, channel);
            var chord = Quaternion.SlerpUnclamped(start, end, t);
            var left = Tangent(f, channel, start);
            var right = Tangent(f + 1, channel, end);
            var guide = Quaternion.SlerpUnclamped(left, right, t);
            return Quaternion.LerpUnclamped(chord, guide, 2 * t * (1 - t));
        }

        Quaternion Tangent(int frame, int channel, Quaternion q)
        {
            if (frame == active.First || frame == active.Frames) return q;
            int slot = frame % Slots, index = slot * Channels + channel, bit = 1 << channel;
            if ((controlMask[slot] & bit) != 0) return controls[index];
            var a = Guide(frame - 1, channel);
            var b = Guide(frame + 1, channel);
            controlMask[slot] |= bit;
            // The two intervals share one turning velocity even at a pinned
            // impact. The point itself remains fixed. Retain the shorter
            // tangent for the airborne leg so it cannot swing off the strike.
            return controls[index] = channel < 6
                ? Quaternion.LerpUnclamped(q, Quaternion.LerpUnclamped(a, b, .5f), -.5f)
                : LegControl(a, q, b);
        }

        static Quaternion LegControl(Quaternion a, Quaternion q, Quaternion b)
        {
            // Ease out on a reversal. Bound the tangent by the shorter arc
            // so a stationary knee cannot be pulled by a fast turn of the thigh.
            var mid = Quaternion.LerpUnclamped(a, b, .5f);
            float offset = 1 - Mathf.Abs(Quaternion.Dot(q, mid));
            float limit = 1 - Mathf.Max(Mathf.Abs(Quaternion.Dot(q, a)), Mathf.Abs(Quaternion.Dot(q, b)));
            if (limit < 1e-7f) return q;
            float scale = Mathf.Min(1, Mathf.Sqrt(Mathf.Min(.006f, limit) / Mathf.Max(offset, 1e-7f)));
            return Quaternion.LerpUnclamped(q, mid, -.5f * scale);
        }

        Quaternion Guide(int frame, int channel)
        {
            int slot = frame % Slots, index = slot * Channels + channel, bit = 1 << channel;
            if ((guideMask[slot] & bit) != 0) return guides[index];
            var q = At(frame, channel);
            guideMask[slot] |= bit;
            // Where the two three-frame fades meet, a unilateral pull
            // through the midpoint would speed up the wrist on the exit.
            if (channel >= 6 || hold[slot] || active.Frames - active.First <= 6)
                return guides[index] = q;
            // A wrist and its parent can turn in opposite directions on
            // either side of a pinned strike. Spread that relative rotation
            // over three frames; leave the actual impact completely alone.
            for (int d = 1; d <= 3; ++d)
            {
                int dir = frame - d >= active.First && hold[(frame - d) % Slots] ? -1 :
                    frame + d <= active.Frames && hold[(frame + d) % Slots] ? 1 : 0;
                if (dir == 0) continue;
                int anchor = frame + dir * d;
                float angle = Quaternion.Angle(At(anchor, channel), At(anchor - dir, channel));
                float ease = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(11, 41, angle));
                float bias = d == 1 ? 0.3f : d == 2 ? 0.36f : 0.22f;
                if (ease > 0) q = Quaternion.Lerp(q, At(frame + dir, channel), bias * ease);
                break;
            }
            return guides[index] = q;
        }

        Quaternion At(int frame, int channel, int pass = Radius)
        {
            int slot = frame % Slots;
            int index = slot * Channels + channel;
            // Endpoints and hit stops split the filter. A pinned sample
            // has the same value at every pass and needs no neighbours.
            if (pass == 0 || hold[slot]) return samples[index];
            int key = index * Radius + pass - 1;
            if (ready[index] >= pass) return fitted[key];

            // Bounded by Radius. Requesting the centre at pass - 1 ensures
            // all lower passes are available before advancing the watermark.
            var q = At(frame, channel, pass - 1);
            var prev = At(frame - 1, channel, pass - 1);
            var next = At(frame + 1, channel, pass - 1);
            float left = Quaternion.Dot(prev, q), right = Quaternion.Dot(next, q);
            float leftDot = Mathf.Abs(left), rightDot = Mathf.Abs(right);
            float across = Mathf.Abs(Quaternion.Dot(prev, next));
            Quaternion result;
            if (across > .75f && Mathf.Max(leftDot, rightDot) < .6f)
                result = Quaternion.Slerp(prev, next, .5f);
            else if (channel < 6 && Mathf.Min(leftDot, rightDot) > .75f)
            {
                // Blend nearby arm orientations in a single hemisphere.
                // Normalize once. Wide arcs still use the spherical fallback.
                const float weight = 0.69f, w = .5f * weight, z = 1 - weight;
                float a = left < 0 ? -w : w;
                float b = right < 0 ? -w : w;
                result = Quaternion.Normalize(new Quaternion(
                    q.x * z + prev.x * a + next.x * b, q.y * z + prev.y * a + next.y * b,
                    q.z * z + prev.z * a + next.z * b, q.w * z + prev.w * a + next.w * b));
            }
            else
            {
                var l = Quaternion.Lerp(q, prev, .5f);
                var r = Quaternion.Lerp(q, next, .5f);
                result = Quaternion.Lerp(l, r, .5f);
            }
            ready[index] = (byte)pass;
            return fitted[key] = result;
        }

        bool AirKick => active.id is "D_Side" or "D_DoubleKick";
        bool FixedRightKick => active.id is "V07" or "K03" or "B03" or "K03_D" or "G11_P";
        bool AirborneKick() => (kickPhase > -12 && kickPhase < (longKick ? 14 : 5)) || FixedRightKick;

        void SetRotations()
        {
            // Store orientations in model space; changing a parent must not
            // compound the correction on its child. Never filter a planted foot.
            for (int i = 0; i < 6; ++i) limbs[i].rotation = space * incoming[i];
            if (AirKick)
            {
                GuideLeg(left, 8);
                GuideLeg(right, 6);
            }
            else if (AirborneKick()) GuideLeg(right, 6);
        }

        void GuideLeg(Side leg, int channel)
        {
            float weight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.20f, .51f, pose[leg.start + 5].y));
            if (weight <= 0) return;
            var thigh = leg.thigh.t.rotation;
            var knee = leg.knee.t.rotation;
            leg.thigh.t.rotation = Quaternion.Slerp(thigh, space * incoming[channel], weight);
            leg.knee.t.rotation = Quaternion.Slerp(knee, space * incoming[channel + 1], weight);
            leg.ankle.Place(leg.sole);
        }
    }
}
