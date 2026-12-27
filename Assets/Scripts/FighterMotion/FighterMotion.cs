using Cd.Combat;
using UnityEngine;
using static Cd.Combat.FighterStateType;

namespace Cd.Duel
{
    // Presentation only. The simulation owns placement, cancel windows and damage.
    // Every gesture, including recovery, resolves through the new landmark library.
    public sealed class FighterMotion
    {
        readonly SheetRig rig;
        readonly Transform model;
        readonly Quaternion restRotation;
        bool valid, ending;
        int facing, basisFacing, previousIndex, level, guardImpact, direction, previousStun;
        float previousFrame, previousTick, transition, duration, pivot, exitStart, stride, previousFinish;
        double x;
        string landing;
        float grounded;
        string lastId, exitId, strikeId, takeoff, hit;
        FighterStateType state;
        MoveId move;

        public FighterMotion(Transform model, bool isFish, bool localFootwork = false, bool pairedUpdate = false)
        {
            this.model = model;
            restRotation = model.localRotation;
            rig = new SheetRig(model, isFish) { PairedUpdate = pairedUpdate };
        }

        FighterMotion resolvedWith;
        Matrix4x4 resolvedPlacement;
        bool held;

        public void ResolvePair(FighterMotion rival)
        {
            // Only reuse a complete pair. If one player advances, the frozen
            // player still needs new contacts against the moving player.
            if (held && rival.held && resolvedWith==rival && rival.resolvedWith==this) return;
            SheetRig.ResolvePair(rig,rival.rig);
            if (rig.PairedUpdate && rival.rig.PairedUpdate)
            {
                resolvedWith=rival;
                rival.resolvedWith=this;
                resolvedPlacement=model.localToWorldMatrix;
                rival.resolvedPlacement=rival.model.localToWorldMatrix;
            }
        }

        public void Reset()
        {
            valid = ending = held = false;
            resolvedWith=null;
            exitId = lastId = strikeId = hit = landing = null;
            transition = stride = pivot = previousFinish = grounded = 0;
            model.localRotation = restRotation;
        }

        // A shortened wind-up or whiff is already reflected in ActionFrame.
        // Preserve the first hit exactly; do not compress the whole gesture.
        public static float AttackPhase(MoveId move, float actionFrame, float accent)
        {
            var strike = Strike.Get(move);
            if (actionFrame <= strike.First)
                return accent * Mathf.InverseLerp(1, strike.First, actionFrame);
            float release = Mathf.Lerp(accent, 1, .06f);
            if (actionFrame <= strike.Last)
                return Mathf.Lerp(accent, release, Mathf.InverseLerp(strike.First, strike.Last, actionFrame));
            return Mathf.Lerp(release, 1, Mathf.InverseLerp(strike.Last, strike.Frames, actionFrame));
        }

        static float Loop(string id, float t) => 1 + Mathf.Repeat(Mathf.Max(0, t), MotionSheets.Get(id).Frames - 1);
        static float Phase(string id, float t) => Mathf.Lerp(1, MotionSheets.Get(id).Frames, t);

        // Each follow-through has its own arc. Avoid parking the fist on impact
        // and then forcing the entire recovery into the last few combat ticks.
        static float StrikeFrame(MotionSheet sheet, MoveId move, float frame)
        {
            var strike = Strike.Get(move);
            float contact = sheet.Contact;
            if (frame <= strike.First)
                return Mathf.Lerp(1, contact, AttackPhase(move, frame, 1));
            float through = sheet.id switch
            {
                "A01L" or "A01R" => 8, "A02" => 15, "A02L" => 12,
                "B01" => 14, "B02" => 18, "Pulse" => 13,
                _ => Mathf.Min(contact + 2, sheet.Frames)
            };
            if (frame <= strike.Last)
                return Mathf.Lerp(contact, through, Mathf.InverseLerp(strike.First, strike.Last, frame));
            float t = Mathf.InverseLerp(strike.Last, strike.Frames, frame);
            // Give the heel time to come down, then settle into the fighting stance.
            if (sheet.id == "B02") t *= .62f + .38f * t;
            return Mathf.Lerp(through, sheet.Frames, t);
        }

        string StrikeId(in FighterSnapshot f) => f.Move switch
        {
            MoveId.Normal when f.AttackIndex >= 2 => "A01T",
            MoveId.Normal when f.AttackIndex == 1 => "A01R",
            MoveId.Normal => "A01L",
            MoveId.Heavy when f.AttackIndex == 2 && lastId == "A01R" => "A02L",
            MoveId.Heavy => "A02",
            MoveId.Kick => "B01",
            MoveId.Roundhouse => "B02",
            MoveId.Ultimate => "Pulse",
            _ => null
        };

        // The battle root already follows a parabola. Use its height only to
        // time the tuck and reach, never to add a second vertical translation.
        (string id, float time, int actor) Air(in FighterSnapshot f, float frame)
        {
            float height = Mathf.Clamp01((float)f.Y / 1.57f);
            if (frame < 9) return (takeoff, Mathf.Lerp(3, 8, (frame - 1) / 8), 0);
            if (frame < 24)
            {
                float rise = Mathf.Lerp(Mathf.InverseLerp(9, 24, frame),
                    Mathf.InverseLerp(.573f, .994f, height), .55f);
                return ("J05", Mathf.Lerp(8, 16.5f, rise), 0);
            }
            // The end of J06 and the start of J07 both extend the lead leg.
            // Join at the same knee height so it does not tuck a second time.
            if (frame < 30)
                return ("J06", frame <= 26 ? frame - 23 : 3 + (frame - 26) * .50f, 0);
            float fall = Mathf.Lerp(Mathf.InverseLerp(30, 51, frame),
                Mathf.InverseLerp(.976f, .075f, height), .40f);
            return ("J07", Mathf.Lerp(8, 19, fall), 0);
        }

        static string Reaction(in FighterSnapshot f, bool low)
        {
            if (f.StunTicks > 56) return "H08";
            // A delayed first packet can arrive *after* a grounded uppercut
            // has launched its victim. Distinguish it from a jump interception.
            if (f.StunTicks == 23)
            {
                float u = Mathf.Clamp01((f.ActionFrame - 1) / 22f);
                float launch = 4 * .64f * u * (1 - u);
                if (f.Y < .1 || Mathf.Abs((float)f.Y - launch) < .1f) return "H05A";
            }
            if (f.Y > .01) return "H09";
            if (f.StunTicks >= 30) return "H03_B";
            if (f.StunTicks > 14) return low ? "H02_L" : "H02";
            return low ? "H01_L" : "H01";
        }

        float ReactionFrame(in FighterSnapshot f, float t)
        {
            float span = Mathf.Max(1, f.StunTicks - 1);
            if (hit == "H05A")
            {
                // The hip peaks at tick 12. Let the shoulders and arms trail
                // before reaching for the floor. H13 owns the actual contact.
                if (t < 4) return Mathf.Lerp(1, 8, t / 4);
                if (t < 11) return Mathf.Lerp(8, 15, (t - 4) / 7);
                return Mathf.Lerp(15, 28, Mathf.InverseLerp(11, span - 1, t));
            }
            // Keep the initial chest snap short even during extended stun.
            // Spend the remaining ticks on loss of balance and recovery.
            (float start, float peak, float ticks) = hit switch
            {
                "H09" => (1, 5, 4),
                "H08" => (2, 5, 5),
                "H03_B" => (1, 6, 4),
                "H02" or "H02_L" => (1, 4, 3),
                _ => (1, 3, 2)
            };
            if (t <= ticks) return Mathf.Lerp(start, peak, t / ticks);
            if (hit == "H09") return Mathf.Lerp(peak, 13, Mathf.InverseLerp(ticks, span - 1, t));
            float recovery = Mathf.InverseLerp(ticks, span, t);
            if (hit == "H08") recovery *= 1.5f - .5f * recovery;
            return Mathf.Lerp(peak, MotionSheets.Get(hit).Frames, recovery);
        }

        // The last jump tick or stun tick is already on the ground. Carry this
        // single clock through Jump → Idle/Move and any held final stun frames.
        // A guard, strike or fresh hit can always interrupt on its first tick.
        void UpdateLanding(in FighterSnapshot f, float frame, float delta)
        {
            if (f.State is Idle or Move)
            {
                if (landing == null && valid && state is (Jump or HitStun))
                {
                    if (state == Jump) landing = "J08";
                    else if (state == HitStun && hit is ("H05A" or "H09")) landing = "H13";
                    grounded = 0;
                }
                if (landing != null)
                {
                    grounded += delta;
                    float end = f.State == Move ? 2 : landing == "J08" ? 9 : 12;
                    if (grounded > end) landing = null;
                }
                return;
            }
            landing = null;
            if (f.Y > .005) return;
            if (f.State == Jump && frame >= 52)
            {
                landing = "J08";
                grounded = frame - 52;
            }
            if (f.State == HitStun && hit is ("H05A" or "H09") && frame >= f.StunTicks)
            {
                landing = "H13";
                grounded = frame - f.StunTicks;
            }
        }

        float LandingFrame()
        {
            // Approaching the floor, the rear foot is already low. Start part
            // way into the touch pose to avoid lifting that foot on impact.
            float bottom = landing == "J08" ? 3 : 4;
            if (grounded < bottom)
            {
                float u = grounded / bottom;
                return Mathf.Lerp(1.55f, bottom, u * (2 - u));
            }
            float end = landing == "J08" ? 6 : 12;
            float rise = Mathf.InverseLerp(bottom, landing == "J08" ? 9 : 12, grounded);
            return Mathf.Lerp(bottom, end, Mathf.Lerp(rise, Mathf.SmoothStep(0, 1, rise), .32f));
        }

        (string id, float time, int actor) Select(in FighterSnapshot f, float frame, bool ended, float finish, bool won)
        {
            float t = Mathf.Max(0, frame - 1);
            if (f.State == Dead)
            {
                float progress = Mathf.Max(t, finish * 60);
                return progress < 12 ? ("H07", progress + 1, 0) : ("X03", progress - 11, 0);
            }
            if (ended && won && finish >= .18f) return ("X04", 1 + (finish - .18f) * 60, 0);
            if (landing != null) return (landing, LandingFrame(), 0);
            switch (f.State)
            {
                case Attack when strikeId != null:
                    return (strikeId, StrikeFrame(MotionSheets.Get(strikeId), f.Move, frame), 0);
                case Move:
                    string walk = f.Direction == f.Facing ? "M02" : "M03";
                    return (walk, Phase(walk, Mathf.Repeat(stride, 1)), 0);
                case Jump:
                    return Air(f, frame);
                case Crouch:
                    if (exitId == "M06") return ("M06", Loop("M06", t), 0);
                    return t < 6 ? ("M05", t + 1, 0) : ("M06", Loop("M06", t - 6), 0);
                case Guard:
                    if (f.GuardImpactFrame is > 0 and <= 6) return ("G10", 2 + f.GuardImpactFrame, 1);
                    return t < 4 ? ("G01", t + 2, 0) : ("G02", Loop("G02", t - 4), 0);
                case HitStun:
                    return (hit, ReactionFrame(f, t), 0);
                case Breakthrough:
                    if (t < 10) return ("E04", t + 1, 0);
                    if (t < 20) return ("E04_T", t - 9, 0);
                    return ("E05", Loop("E05", t - 20), 0);
                default:
                    if (exitId != null && frame >= exitStart && frame - exitStart < MotionSheets.Get(exitId).Frames)
                        return (exitId, frame - exitStart + 1, 0);
                    return ("M01", Loop("M01", t), 0);
            }
        }

        float BlendTicks(string id, FighterStateType next)
        {
            if (id == "X04") return 9;
            if (next == Attack) return state == Attack ? 4.25f : 3.5f;
            if (id is "J08" or "H13") return 1.7f;
            if (id == "J05" && lastId is ("J03" or "J04")) return 6;
            if (next == HitStun || id == "H07") return state == Attack ? 3.5f : 3;
            if (id == "G10") return 2;
            // The long step back ends behind the neutral stance. Spread its
            // last transfer of weight over the first fraction of idle.
            if (id == "M01" && lastId is ("H03_B" or "H02")) return 6;
            if (id == "M01" && state == Move) return 5;
            if (next == Move && state == Idle && lastId == "M01") return 1;
            if (next == Move && state == Move && lastId is not ("J08" or "H13")) return 2;
            if ((state == Crouch && id != "M07") || state == Breakthrough || lastId is ("J08" or "H13")) return 5;
            return 3;
        }

        public void Apply(in FighterSnapshot f, float tick, bool ended, float finish, bool won, float frame)
        {
            if (valid && ((ending && !ended) || tick < previousTick)) Reset();
            bool flip = valid && facing != f.Facing;
            bool enter = !valid || f.State != state || frame < previousFrame || f.Move != move ||
                         f.AttackIndex != previousIndex || f.State == Move && f.Direction != direction ||
                         f.State == HitStun && previousStun != f.StunTicks;
            // Hit stop can advance the network tick while the pose is frozen.
            // Neither blending nor rotation should catch up when the stop ends.
            if (!ended && !enter && !flip && previousFrame == frame && f.GuardImpactFrame == guardImpact)
            {
                held=resolvedWith!=null && resolvedPlacement.Equals(model.localToWorldMatrix) &&
                     rig.BodyUnchanged();
                if (!held)
                {
                    resolvedWith=null;
                    rig.SyncPose();
                }
                previousTick = tick;
                return;
            }
            resolvedWith=null;
            held=false;
            float delta = ended ? Mathf.Max(0, finish - previousFinish) * 60 : Mathf.Max(0, tick - previousTick);
            if (!valid) basisFacing = f.Facing;
            float travel = valid ? (float)(f.X - x) : 0;
            if (enter)
            {
                exitStart = frame;
                exitId = !valid ? null : (state, f.State) switch
                {
                    (Crouch, Idle) => "M07",
                    (Guard, Idle) => "G12",
                    (HitStun, Idle) when hit is "H01_L" or "H02_L" => "M07",
                    (HitStun, Crouch) when hit is "H01_L" or "H02_L" => "M06",
                    (Breakthrough, Idle) => f.Level > level ? "E06" : "E07",
                    _ => null
                };
                strikeId = f.State == Attack ? StrikeId(f) : null;
                if (f.State == HitStun)
                {
                    bool low = valid && (state == Crouch || state == HitStun && hit is ("H01_L" or "H02_L"));
                    hit = Reaction(f, low);
                }
                float advance = travel * f.Facing;
                takeoff = advance > .002f ? "J03" : advance < -.002f ? "J04" : "J02";
            }
            UpdateLanding(f, frame, delta);
            if (f.State == Move)
            {
                // Reversing a shuffle reverses its phase. Keep the airborne leg
                // in motion and the supporting shoe under the same world point.
                if (!valid || state != Move) stride = 0;
                else if ((lastId == "M02" || lastId == "M03") &&
                         (lastId == "M02") != (f.Direction == f.Facing)) stride = 1 - stride;
                stride = Mathf.Repeat(stride + Mathf.Abs(travel) / SheetRig.StepLength, 1);
            }
            var (id,time,actor) = Select(f, frame, ended, finish, won);
            // Keep the landmarks in one basis. Blending opposing vectors directly
            // would collapse both arms, the stance and the torso at half weight.
            // Only the model child pivots, never the simulation's placement root.
            float target = basisFacing == f.Facing ? 0 : 1;
            pivot = Mathf.MoveTowards(pivot, target, delta / 8);
            if (f.State == Attack && id == strikeId)
            {
                float progress = Mathf.InverseLerp(1, Strike.Get(f.Move).First, frame);
                pivot = target == 1 ? Mathf.Max(pivot, progress) : Mathf.Min(pivot, 1 - progress);
            }
            model.localRotation = restRotation * Quaternion.Euler(0, Mathf.SmoothStep(0, 180, pivot), 0);
            bool change = id != lastId || (enter && landing == null);
            if (change)
            {
                if (valid) rig.SavePose();
                duration = BlendTicks(id, f.State);
                transition = !valid ? duration : ended ? Mathf.Max(delta, .01f) : 1;
            }
            else transition += delta;
            float u = Mathf.Clamp01(transition / duration);
            float weight = Mathf.SmoothStep(0, 1, u);
            if (f.State == HitStun && landing == null)
                weight = Mathf.Lerp(weight, u * (1 + .42f * (1 - u)), .78f);
            if (f.State == Attack && id == strikeId)
            {
                // A cancelled windup can start at tick 6 or 10. Start blending
                // from that tick, reaching the target exactly at first contact.
                float first = Strike.Get(f.Move).First;
                weight = Mathf.Max(weight, Mathf.InverseLerp(Mathf.Min(exitStart - 1, first - 1), first, frame));
            }
            rig.Play(MotionSheets.Get(id), actor, time, basisFacing, weight);
            previousFinish = finish;
            previousTick = tick;
            previousFrame = frame;
            direction = f.Direction;
            state = f.State;
            move = f.Move;
            level = f.Level;
            guardImpact = f.GuardImpactFrame;
            previousIndex = f.AttackIndex;
            previousStun = f.StunTicks;
            lastId = id;
            ending = ended;
            facing = f.Facing;
            valid = true;
            x = f.X;
        }
    }
}
