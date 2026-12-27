using Cd.Combat;
using UnityEngine;
using Fish = BigFish.Motion;
using Cloud = Cloude.Motion;
using F = BigFish.Motion.MotionId;
using C = Cloude.Motion.MotionId;
using static Cd.Combat.FighterStateType;

namespace Cd.Duel
{
    // A presentation-only adapter. Position, hit windows and damage belong to the match.
    public sealed class FighterMotion
    {
        readonly Transform actor;
        readonly bool localFootwork;
        // MatchStride cancels exactly this much root travel per walking cycle.
        const float WalkCycleDistance = .68f;
        const float FloorContact = .67f;
        const int FallTicks = 8;
        double lastX;
        float walkPhase, blendTicks, plantOffset;
        HitReaction previousReaction;
        readonly Fish.BigFishRig fish;
        readonly Cloud.CloudeRig cloud;
        Fish.FishPose fishPose, fishFrom;
        Cloud.CloudePose cloudPose, cloudFrom;
        float previousFrame, transition, turnStart, lastTick;
        int facing;
        bool valid, turning, ending;
        F lastFish;
        C lastCloud;

        public FighterMotion(Transform model, bool isFish, bool localFootwork = false)
        {
            actor = model;
            this.localFootwork = localFootwork;
            if (isFish) fish = new Fish.BigFishRig(model);
            else cloud = new Cloud.CloudeRig(model);
            model.localPosition = Vector3.up * (isFish ? fish.SoleOffset : cloud.SoleOffset);
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                skin.updateWhenOffscreen = true;
        }

        public void Reset()
        {
            valid = turning = ending = false;
            facing = 0;
            lastTick = 0;
            previousFrame = transition = 0;
            walkPhase = plantOffset = 0;
            previousReaction = HitReaction.None;
        }

        // ActionFrame already accounts for short startup on links and whiff recovery.
        // Map startup, active interval and recovery separately. Keep the extended limb
        // close to its authored peak through the last possible contact.
        public static float AttackPhase(MoveId move, float actionFrame, float accent)
        {
            var hit = Strike.Get(move);
            if (actionFrame <= hit.First)
                return accent * Mathf.InverseLerp(1, hit.First, actionFrame);
            float release = Mathf.Lerp(accent, 1, .06f);
            if (actionFrame <= hit.Last)
                return Mathf.Lerp(accent, release, Mathf.InverseLerp(hit.First, hit.Last, actionFrame));
            return Mathf.Lerp(release, 1, Mathf.InverseLerp(hit.Last, hit.Frames, actionFrame));
        }

        (F, C) Select(in FighterSnapshot f, bool won, float finish)
        {
            if (f.State == Dead) return (F.Down, C.Down);
            if (won && finish >= .18f) return (F.Proud, C.Salute);
            switch (f.State)
            {
                case Dash: return (F.Rush,C.Rush);
                case Backstep: return (F.Retreat,C.Retreat);
                case Parry: return (F.GuardImpact,C.Parry);
                case Move: return f.Direction == f.Facing ? (F.StepIn,C.StepIn) : (F.StepOut,C.StepOut);
                case Jump: return (F.Hop,C.Hop);
                case Crouch: return (F.Duck,C.Duck);
                case Breakthrough: return (F.LowCover,C.LowCover);
                case Guard: return f.GuardImpactFrame is > 0 and <= 14
                    ? (F.GuardImpact,C.GuardImpact) : (F.Cover,C.Cover);
                case KnockedDown: return (F.Down,C.Down);
                case GettingUp: return (F.Recover,C.Recover);
                case HitStun:
                    if (f.Reaction is HitReaction.Knockdown or HitReaction.Slam ||
                        (f.Reaction is HitReaction.Launch or HitReaction.Air && f.ActionFrame > f.StunTicks - FallTicks))
                        return (F.Down,C.Down);
                    // Only legacy online snapshots infer guard break from duration.
                    // The local fighter stays standing and vulnerable on a broken guard.
                    if (!localFootwork && f.StunTicks > Strike.Get(MoveId.Ultimate).Stun)
                        return f.ActionFrame <= f.StunTicks * .43f ? (F.Down,C.Down) : (F.Recover,C.Recover);
                    return (F.Stagger,C.Stagger);
                case Attack:
                    return f.Move switch
                    {
                        MoveId.BodyRush or MoveId.Lunge => (F.HeadRush,C.Lunge),
                        MoveId.Hammer or MoveId.Elbow => (F.Hammer,C.Elbow),
                        MoveId.ShinTap or MoveId.Sweep => (F.ShinTap,C.Sweep),
                        MoveId.AirPunch => (F.AirPaw,C.AirPalm),
                        MoveId.AirKick => (F.AirKick,C.AirKick),
                        MoveId.Normal when f.AttackIndex == 2 => (F.Paw,C.Jab),
                        MoveId.Normal when f.AttackIndex == 3 => (F.DoublePalm,C.Palm),
                        MoveId.Normal when f.AttackIndex > 0 => (F.Answer,C.Cross),
                        MoveId.Normal => (F.Paw,C.Jab),
                        MoveId.Kick when !localFootwork && f.AttackIndex > 0 => (F.ShinTap,C.LowKick),
                        MoveId.Kick => (F.FinKick,C.SideKick),
                        MoveId.Heavy => (F.Breach,C.Rise),
                        MoveId.Roundhouse => (F.TailSweep,C.Spin),
                        MoveId.Ultimate => (F.DoublePalm,C.Palm),
                        MoveId.Finisher => (F.LowCover,C.LowCover),
                        _ => (F.Breathe,C.Breathe)
                    };
                default: return (F.Breathe,C.Breathe);
            }
        }

        // Sample the fall up to shoulder contact at Y=0. The remaining movement
        // (settling the legs and head) belongs to the first ticks on the floor.
        static float FallPhase(in FighterSnapshot f, float frame)
        {
            if (f.State == KnockedDown)
                return Mathf.Lerp(FloorContact, 1, (frame - 1) / 7f);
            float progress = Mathf.InverseLerp(1, f.StunTicks, frame);
            if (f.Reaction == HitReaction.Slam)
                return Mathf.Lerp(.29f, FloorContact, progress * progress);
            if (f.Reaction == HitReaction.Knockdown)
                return Mathf.Lerp(.11f, FloorContact, progress);
            return Mathf.Lerp(.21f, FloorContact, Mathf.InverseLerp(f.StunTicks - FallTicks, f.StunTicks, frame));
        }

        // The authored aerials include their own takeoff and landing. In a
        // chase two attacks can share one jump. Preserve their impact samples
        // and skip the extra squat between the punch and the kick.
        static float AirAttackPhase(in FighterSnapshot f, float frame, float accent)
        {
            var strike = Strike.Get(f.Move);
            if (frame < strike.First)
                return Mathf.Lerp(.176f, accent, Mathf.InverseLerp(1, strike.First, frame));
            if (frame <= strike.Last) return AttackPhase(f.Move, frame, accent);
            float release = AttackPhase(f.Move, strike.Last, accent);
            float end = Mathf.SmoothStep(1, .70f, (float)f.Y / .32f);
            return Mathf.Lerp(release, end, Mathf.InverseLerp(strike.Last, strike.Frames, frame));
        }

        float Phase(F id, in FighterSnapshot f, float frame, float duration, float accent, float finish)
        {
            float t = Mathf.Max(0, frame - 1);
            switch (id)
            {
                case F.Rush: return Mathf.Clamp01(t / 16);
                case F.Retreat: return Mathf.Clamp01(t / 18);
                case F.Breathe: return 0;
                case F.StepIn:
                case F.StepOut: return Mathf.Repeat(t / (duration * 60), 1);
                case F.Hop when localFootwork:
                    return f.Y <= 0 && frame > 1 ? .866f : Mathf.Lerp(.173f, .793f, t / 51);
                case F.Hop: return Mathf.Clamp01(t / 51);
                case F.AirKick when localFootwork:
                case F.AirPaw when localFootwork:
                    return AirAttackPhase(f, frame, accent);
                case F.LowCover when f.Move == MoveId.Finisher:
                    var shot = Strike.Get(MoveId.Finisher);
                    return Mathf.Lerp(.4f, 1, Mathf.InverseLerp(shot.Last, shot.Frames, frame));
                case F.Cover:
                case F.LowCover:
                case F.Duck: return Mathf.Min(.4f, frame * .085f);
                case F.GuardImpact when f.State == Parry: return Mathf.Lerp(.18f,1,t / 15);
                case F.GuardImpact: return Mathf.Lerp(.10f, .76f, (f.GuardImpactFrame - 1) / 13f);
                case F.Stagger when localFootwork && f.Reaction == HitReaction.GuardBreak:
                    // Break the guard quickly, hang in a stagger, then regain balance.
                    if (t < 7) return Mathf.Lerp(.1f, .31f, t / 7);
                    if (frame < f.StunTicks - 12)
                        return Mathf.Lerp(.31f, .52f, Mathf.InverseLerp(8, f.StunTicks - 12, frame));
                    return Mathf.Lerp(.52f, 1, Mathf.InverseLerp(f.StunTicks - 12, f.StunTicks, frame));
                case F.Stagger when localFootwork && (f.Reaction is HitReaction.Launch or HitReaction.Air):
                    // Never play the grounded catch step at the flight apex.
                    return Mathf.Lerp(.11f, .33f, t / Mathf.Max(1, f.StunTicks - FallTicks - 1));
                case F.Stagger:
                    return Mathf.Lerp(.08f, 1, t / Mathf.Max(1, f.StunTicks - 1));
                case F.Down when localFootwork && (f.State is HitStun or KnockedDown):
                    return FallPhase(f, frame);
                case F.Down when f.State == KnockedDown: return 1;
                case F.Down when f.Reaction is HitReaction.Slam or HitReaction.Knockdown:
                    return Mathf.Lerp(.20f, 1, t / Mathf.Max(1, f.StunTicks - 1));
                case F.Down when f.Reaction is HitReaction.Launch or HitReaction.Air:
                    return Mathf.InverseLerp(f.StunTicks - FallTicks, f.StunTicks, frame);
                case F.Down: return f.State == Dead ? Mathf.Clamp01(finish / duration)
                    : Mathf.Clamp01(t / Mathf.Max(1, Mathf.Floor(f.StunTicks * .43f) - 1));
                case F.Recover when f.State == GettingUp: return Mathf.Clamp01(t / 17);
                case F.Recover:
                    return Mathf.InverseLerp(Mathf.Floor(f.StunTicks * .43f) + 1, f.StunTicks, frame);
                case F.Proud: return Mathf.Clamp01((finish - .18f) / duration);
                default: return AttackPhase(f.Move, frame, accent);
            }
        }

        // Reconstruct the two footfalls from the clip's authored root travel.
        // Our controller moves at a steady speed. Keep the stance within leg reach.
        static void MatchStride(ref float lead, ref float rear, ref float dip, float stride, float travel, float phase)
        {
            float scale = WalkCycleDistance / Mathf.Abs(stride);
            float offset = (travel - phase) * stride * scale;
            lead = .175f + (lead - .175f) * scale + offset;
            rear = -.19f + (rear + .19f) * scale + offset;
            dip += .055f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.63f, 1.02f, lead - rear));
        }

        // The two rigs share pose units. Layer a short impulse over their original
        // stagger, then return exactly to that clip before control is restored.
        void React(in FighterSnapshot f, float phase, ref float lean, ref float nod,
            ref float dip, ref float tilt, ref float open, ref float leadUp, ref float rearUp, ref float handUp)
        {
            float k = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, .83f, phase));
            switch (f.Reaction)
            {
                case HitReaction.GuardBreak when localFootwork:
                    float collapse = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.16f, .38f, phase)) * k;
                    open += 24*k; handUp -= .27f*collapse;
                    dip += .095f*collapse; lean += 33*collapse; nod += 19*collapse;
                    break;
                case HitReaction.High:
                    nod -= 7*k; open += 12*k; break;
                case HitReaction.Body:
                    lean += 34*k; nod += 29*k; dip += .045f*k; break;
                case HitReaction.Low:
                    tilt -= 18*k; dip += .10f*k; lean += 14*k; nod += 19*k; break;
                case HitReaction.Launch:
                    lean -= 17*k; nod -= 5*k; dip -= .035f*k;
                    if (localFootwork)
                    {
                        // The lead knee trails the rising chest. Keep the rear leg long.
                        float lift = Mathf.SmoothStep(0, 1, (float)f.Y / .55f);
                        leadUp += .16f*lift; rearUp += .045f*lift; handUp += .14f*lift;
                        open += 14*lift;
                    }
                    break;
                case HitReaction.Air:
                    lean += 20*k; tilt += 8*k; open -= 18*k;
                    if (localFootwork)
                    {
                        // Fold in the opposite direction on an aerial follow-up.
                        float tuck = Mathf.SmoothStep(0, 1, (float)f.Y / .35f);
                        leadUp += .095f*tuck; rearUp += .18f*tuck; handUp -= .14f*tuck;
                        lean += 13*tuck; nod += 18*tuck;
                    }
                    break;
            }
        }

        // A walk-in or a confirmed link can move the combat root while we are
        // blending from a planted stance. Compensate only the outgoing stance.
        void BlendFootwork(ref float lead, ref float back, ref float heading, float nextHeading)
        {
            lead -= plantOffset;
            back -= plantOffset;
            // A completed spin ends at +/-360. Don't unwind it into the next pose.
            heading = nextHeading + Mathf.DeltaAngle(nextHeading, heading);
        }

        public void Apply(in FighterSnapshot f, float tick, bool ended, float finish, bool won, float frame)
        {
            if (ending && !ended) Reset();
            bool flip = valid && facing != f.Facing;
            bool canTurn = !ended && f.State is Idle or Move;
            if (flip && canTurn) { turning = true; turnStart = tick; }
            if (!canTurn || tick < turnStart || tick - turnStart >= 10) turning = false;
            int sign = turning ? -f.Facing : f.Facing;
            var (a,b) = turning ? (F.Pivot,C.Pivot) : Select(f, ended && won, finish);
            bool change = !valid || ending != ended || flip || lastFish != a || lastCloud != b ||
                          (f.State == Attack && previousFrame > frame + 1) ||
                          (localFootwork && f.State == HitStun && (previousFrame > frame || previousReaction != f.Reaction));
            // Repeated renders and hit stop must not advance the performance.
            if (!change && !ended && !turning && previousFrame == frame &&
                !(localFootwork && f.State == Move && f.X != lastX)) return;
            var info = fish != null ? Fish.Choreography.Info(a) : Cloud.Choreography.Info(b);
            float phase = turning ? (tick - turnStart) / 10f :
                Phase(a, f, frame, info.duration, info.accent / info.duration, finish);
            bool walking = localFootwork && (a == F.StepIn || a == F.StepOut);
            bool wasWalking = valid && !flip && (lastFish is F.StepIn or F.StepOut);
            float travel = valid && !flip ? (float)(f.X - lastX) * f.Facing : 0;
            if (walking)
            {
                // On a direct reversal the second foot of the new step is the
                // first foot of the old one. Mirror its progress instead of resetting.
                if (change) walkPhase = wasWalking ? 1 - walkPhase : 0;
                walkPhase = Mathf.Repeat(walkPhase + Mathf.Abs(travel) / WalkCycleDistance, 1);
                phase = walkPhase;
            }
            lastX = f.X;
            float clock = tick / 60f + (ended ? finish : 0);
            if (change)
            {
                fishFrom = fishPose;
                cloudFrom = cloudPose;
                plantOffset = 0;
                transition = !valid || flip || turning || lastFish == F.Pivot || a == F.Recover ? 3 : 0;
            }
            transition += change ? 1 : Mathf.Max(0, tick - lastTick);
            if (change) blendTicks = !localFootwork ? 3f :
                f.State == HitStun ? 1.6f :
                f.State == Attack && f.AttackIndex > 0 ? 3f :
                f.State == Attack && wasWalking ? 3.5f :
                f.State == Idle && (lastFish == F.Stagger || lastFish == F.Hop) ? 4f : 3f;
            float weight = Mathf.SmoothStep(0, 1, transition / blendTicks);
            if (f.State == Attack && a != F.Proud)
                weight = Mathf.Max(weight, Mathf.InverseLerp(1, Strike.Get(f.Move).First - 1, frame));
            if (ended && valid) weight = a == F.Proud ? Mathf.Clamp01((finish - .18f) * 8) : Mathf.Clamp01(finish * 16);
            if (localFootwork && weight < 1 && (walking || (f.State == Attack && f.Y <= 0)))
                plantOffset = Mathf.Clamp(plantOffset + travel, -.14f, .14f);
            bool thirdPunch = localFootwork && f.State == Attack && f.Move == MoveId.Normal && f.AttackIndex == 2 && a == F.Paw;
            actor.localRotation = Quaternion.Euler(0, -85f * sign, 0);
            if (fish != null)
            {
                var pose = Fish.Choreography.Read(a, phase, clock);
                if (walking) MatchStride(ref pose.lead.reach, ref pose.back.reach, ref pose.dip,
                    Fish.Choreography.Stride(a), Fish.Choreography.Advance(a, phase), phase);
                if (thirdPunch) Fish.Choreography.LeadHook(ref pose, phase);
                if (a == F.Stagger) React(f, phase, ref pose.lean, ref pose.nod, ref pose.dip, ref pose.tilt,
                    ref pose.open, ref pose.lead.up, ref pose.back.up, ref pose.far.up);
                var from = fishFrom;
                if (localFootwork && weight < 1)
                    BlendFootwork(ref from.lead.reach, ref from.back.reach, ref from.heading, pose.heading);
                fishPose = weight < 1 ? Fish.FishPose.Blend(from, pose, weight) : pose;
                fish.Apply(fishPose, sign);
            }
            else
            {
                var pose = Cloud.Choreography.Read(b, phase, clock);
                if (walking) MatchStride(ref pose.lead.reach, ref pose.back.reach, ref pose.dip,
                    Cloud.Choreography.Stride(b), Cloud.Choreography.Advance(b, phase), phase);
                if (thirdPunch) Cloud.Choreography.RisingJab(ref pose, phase);
                if (a == F.Stagger) React(f, phase, ref pose.lean, ref pose.nod, ref pose.dip, ref pose.tilt,
                    ref pose.open, ref pose.lead.up, ref pose.back.up, ref pose.far.up);
                var from = cloudFrom;
                if (localFootwork && weight < 1)
                    BlendFootwork(ref from.lead.reach, ref from.back.reach, ref from.heading, pose.heading);
                cloudPose = weight < 1 ? Cloud.CloudePose.Blend(from, pose, weight) : pose;
                cloud.Apply(cloudPose, sign);
            }
            valid = true;
            ending = ended;
            lastFish = a;
            lastCloud = b;
            previousFrame = frame;
            previousReaction = f.Reaction;
            facing = f.Facing;
            lastTick = tick;
        }
    }
}
