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
        readonly bool fish;
        bool valid, ending, casting;
        HitReaction previousReaction;
        string airLanding;
        double lastY;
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
            fish = isFish;
            restRotation = model.localRotation;
            rig = new SheetRig(model, isFish) { PairedUpdate = pairedUpdate };
        }

        FighterMotion resolvedWith;
        Matrix4x4 resolvedPlacement;
        bool held;

        // The live track disambiguates the striking side throughout a trail.
        public string CurrentSheet => lastId;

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
            valid = ending = held = casting = false;
            previousReaction = HitReaction.None;
            airLanding = null;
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
                "D_Sweep" => 16, "D_Dive" or "D_Palm" => 9,
                "D_Side" => 13, "D_DoubleKick" => 12,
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
            MoveId.Normal when f.AttackIndex >= 3 => fish ? "D_Push" : "D_Finish",
            MoveId.Normal when f.AttackIndex == 2 => "A01T",
            MoveId.Normal when f.AttackIndex == 1 => "A01R",
            MoveId.Normal => "A01L",
            MoveId.Heavy when f.AttackIndex == 2 && lastId == "A01R" => "A02L",
            MoveId.Heavy => "A02",
            MoveId.Kick => "B01",
            MoveId.Roundhouse => "B02",
            MoveId.Ultimate => "Pulse",
            MoveId.BodyRush => "D_Rush",
            MoveId.Lunge => "D_Lunge",
            MoveId.Hammer => "D_Hammer",
            MoveId.Elbow => "D_Elbow",
            MoveId.Sweep => "D_Sweep",
            MoveId.ShinTap => "D_Tap",
            MoveId.AirPunch => fish ? "D_Dive" : "D_Palm",
            MoveId.AirKick => fish ? "D_DoubleKick" : "D_Side",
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

        // Reaction is part of the snapshot. A parried attacker can have
        // exactly the same stun length as a launcher but never leaves the floor.
        static string Reaction(in FighterSnapshot f, bool low)
        {
            switch (f.Reaction)
            {
                case HitReaction.GuardBreak: return "H08";
                case HitReaction.Knockdown: return "H07";
                case HitReaction.Slam:
                    float u = Mathf.InverseLerp(1, f.StunTicks, f.ActionFrame);
                    return f.Y >= .75 * (1 - u * u) ? "H10" : "H10_L";
                case HitReaction.Launch: return "H05A";
                case HitReaction.Air: return "H09";
                case HitReaction.Low: return "H_Shin";
                case HitReaction.Body: return low ? "H02_L" : "H02";
                case HitReaction.High: return f.StunTicks >= 30 ? "H03_B" : low ? "H01_L" : "H01";
                default:
                    if (f.StunTicks > 56) return "H08";
                    if (f.Y > .01) return "H09";
                    return f.StunTicks > 14 ? "H02" : "H01";
            }
        }

        (string id, float time, int actor) React(in FighterSnapshot f, float t)
        {
            float span = Mathf.Max(1, f.StunTicks - 1);
            float u = Mathf.Clamp01(t / span);
            if (hit == "H07") return (hit, Mathf.Lerp(1, 9, u), 0);
            if (hit is "H10" or "H10_L")
                return (hit, Phase(hit, u * (.67f + .33f * u)), 0);
            if (hit == "H09" && f.Reaction == HitReaction.None)
                return ("H09", Phase("H09", u), 0);
            if (hit is "H05A" or "H09")
            {
                // Rotate into the fall during the last seven simulation ticks.
                // H07 F9 is shoulder contact, H11 keeps that same floor pose.
                float drop = Mathf.Max(4, span - 7);
                if (t >= drop) return ("H07", Mathf.Lerp(2, 9, Mathf.InverseLerp(drop, span, t)), 0);
                if (hit == "H09") return (hit, Mathf.Lerp(1, 8, t / drop), 0);
                float lift = t < 4 ? Mathf.Lerp(1, 8, t / 4) :
                    t < 11 ? Mathf.Lerp(8, 15, (t - 4) / 7) :
                    Mathf.Lerp(15, 23, Mathf.InverseLerp(11, drop, t));
                return (hit, lift, 0);
            }
            if (hit == "H08")
            {
                // The guard has broken. Keep the exposed pose until the last
                // twelve ticks instead of stretching the initial recoil over 72.
                float stagger = t <= 5 ? 1 + t : t < span - 12 ?
                    Mathf.Lerp(6, 18, Mathf.InverseLerp(5, span - 12, t)) :
                    Mathf.Lerp(18, 30, Mathf.InverseLerp(span - 12, span, t));
                return (hit, stagger, 0);
            }
            (float peak, float ticks) = hit switch
            {
                "H03_B" => (6, 4),
                "H02" or "H02_L" => (4, 3),
                _ => (3, 2)
            };
            float time = t <= ticks ? Mathf.Lerp(1, peak, t / ticks)
                : Mathf.Lerp(peak, MotionSheets.Get(hit).Frames, Mathf.InverseLerp(ticks, span, t));
            return (hit, time, 0);
        }

        // An aerial strike can end before touchdown, or stay an Attack during
        // recovery on the ground. Neither transition should restart absorption.
        void UpdateLanding(in FighterSnapshot f, float frame, float delta, bool enter)
        {
            bool aerial = f.State == Attack && f.Move is MoveId.AirPunch or MoveId.AirKick;
            if (aerial && enter)
            {
                landing = null;
                airLanding = f.Move == MoveId.AirKick ? "J13" : "J09";
            }
            if (f.State == Jump && enter && (state != Attack || !valid || lastY <= .001))
                airLanding = null;
            if (casting || !aerial && f.State is not (Jump or Idle or Move))
            {
                airLanding = landing = null;
                return;
            }
            // The last flight step can still hit. The next step closes the hit
            // box but retains Attack through recovery, even if ActionFrame is
            // still in the nominal active range. Freeze only the contact sample.
            bool touchStrike = aerial && (enter || lastY > .001) && frame <= Strike.Get(f.Move).Last;
            if (f.Y > .001 || touchStrike)
            {
                landing = null;
                return;
            }
            bool airborneParry = valid && state == HitStun && previousReaction == HitReaction.None &&
                hit == "H09" && f.State is Idle or Move;
            bool down = airborneParry || f.State == Jump && frame > 1 || aerial && airLanding != null ||
                valid && (state == Jump || state == Attack && airLanding != null);
            if (landing == null && down)
            {
                landing = airborneParry ? "H13" : airLanding ?? "J08";
                grounded = f.State is Idle or Move ? delta : 0;
                airLanding = null;
            }
            else if (landing != null) grounded += delta;
            if (grounded > (f.State == Move ? 2 : landing == "H13" ? 11 : 9)) landing = null;
        }

        float LandingFrame()
        {
            if (landing != "J08") return 1 + grounded;
            if (grounded < 3)
            {
                float u = grounded / 3;
                return Mathf.Lerp(1.55f, 3, u * (2 - u));
            }
            float rise = Mathf.InverseLerp(3, 9, grounded);
            return Mathf.Lerp(3, 6, Mathf.Lerp(rise, Mathf.SmoothStep(0, 1, rise), .32f));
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
            if (casting)
            {
                // Keys 1, 4, 7, 11 draw in and extend once. Only an actual
                // timing contest enters the breathing loop between keys 11 and 23.
                float pose;
                if (frame > MatchRules.FinisherChargeFrames)
                    pose = 11 + Mathf.Repeat((frame - MatchRules.FinisherChargeFrames - 1) * .5f, 12);
                else
                {
                    float u = Mathf.InverseLerp(1, MatchRules.FinisherChargeFrames - 1, frame);
                    // Hold weight a little longer at the bottom, then flick out.
                    pose = 1 + 10 * (u + .04f * Mathf.Sin(2 * Mathf.PI * u));
                }
                return (fish ? "D_Tide" : "D_Ink", pose, 0);
            }
            if (landing != null) return (landing, LandingFrame(), 0);
            switch (f.State)
            {
                case Dash: return ("D_Dash", frame, 0);
                case Backstep: return ("D_Back", frame, 0);
                case Parry: return ("D_Parry", frame, 0);
                case KnockedDown:
                    return frame <= 4 ? ("H07", 8 + frame, 0) : ("H11", 1 + (frame - 5) * 4, 0);
                case GettingUp: return ("H12", Phase("H12", t / 17), 0);
                case Attack when f.Move == MoveId.Finisher:
                    var shot = Strike.Get(f.Move);
                    string recover = fish ? "D_TideOut" : "D_InkOut";
                    return (recover, Phase(recover, Mathf.InverseLerp(shot.Last, shot.Frames, frame)), 0);
                case Attack when strikeId != null:
                    if (f.Y <= .001 && f.Move is (MoveId.AirPunch or MoveId.AirKick) &&
                        frame > Strike.Get(f.Move).Last)
                        return ("M01", 1, 0);
                    return (strikeId, StrikeFrame(MotionSheets.Get(strikeId), f.Move, frame), 0);
                case Move:
                    // Both sheets share one spatial phase, with opposite timelines.
                    return f.Direction == f.Facing
                        ? ("M02", Phase("M02", stride), 0)
                        : ("M03", Phase("M03", 1 - stride), 0);
                case Jump:
                    return Air(f, frame);
                case Crouch:
                    if (exitId == "M06") return ("M06", Loop("M06", t), 0);
                    return t < 6 ? ("M05", t + 1, 0) : ("M06", Loop("M06", t - 6), 0);
                case Guard:
                    if (f.GuardImpactFrame is > 0 and <= 6) return ("G10", 2 + f.GuardImpactFrame, 1);
                    return t < 4 ? ("G01", t + 2, 0) : ("G02", Loop("G02", t - 4), 0);
                case HitStun:
                    return React(f, t);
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
            if (id == "D_Parry") return 1.5f;
            if (id is "H11" or "H12" || next == KnockedDown) return 2;
            if (id == "H07" && state == HitStun) return 3;
            if (id is "J08" or "J09" or "J13" or "H13") return 1.7f;
            if (next == Attack) return state == Attack ? 4.25f : 3.5f;
            if (id == "J05" && lastId is ("J03" or "J04")) return 6;
            if (next == HitStun || id == "H07") return state == Attack ? 3.5f : 3;
            if (id == "G10") return 2;
            // The long step back ends behind the neutral stance. Spread its
            // last transfer of weight over the first fraction of idle.
            if (id == "M01" && lastId is ("H03_B" or "H02")) return 6;
            if (id == "M01" && lastId is ("M02" or "M03")) return 7;
            if (next == Move && lastId is ("M01" or "M02" or "M03")) return 4;
            if ((state == Crouch && id != "M07") || state == Breakthrough || lastId is ("J08" or "J09" or "J13" or "H13")) return 5;
            return 3;
        }

        public void Apply(in FighterSnapshot f, float tick, bool ended, float finish, bool won, float frame) =>
            Apply(f, tick, ended, finish, won, frame, 0);

        public void Apply(in FighterSnapshot f, float tick, bool ended, float finish, bool won, float frame, int chargeFrame)
        {
            if (valid && ((ending && !ended) || tick < previousTick)) Reset();
            bool flip = valid && facing != f.Facing;
            bool chargeChanged = casting != (chargeFrame > 0) ||
                casting && chargeFrame > MatchRules.FinisherChargeFrames && previousFrame <= MatchRules.FinisherChargeFrames;
            casting = chargeFrame > 0;
            if (casting) frame = chargeFrame;
            bool enter = !valid || chargeChanged || f.State != state || frame < previousFrame || f.Move != move ||
                         f.AttackIndex != previousIndex || f.State == Move && f.Direction != direction ||
                         f.State == HitStun && (previousStun != f.StunTicks || previousReaction != f.Reaction);
            // Hit stop can advance the network tick while the pose is frozen.
            // Neither blending nor rotation should catch up when the stop ends.
            if (!ended && !enter && !flip && previousFrame == frame && f.GuardImpactFrame == guardImpact &&
                lastY == f.Y && (f.State != Move || f.X == x))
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
                exitId = !valid || chargeChanged ? null : (state, f.State) switch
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
            UpdateLanding(f, frame, delta, enter);
            if (f.State == Move)
            {
                // Distance already includes burst, walls and fractional network
                // samples. Only the visual cadence changes, never world velocity.
                if (!valid || state != Move) stride = 0;
                stride = Mathf.Repeat(stride + travel * f.Facing / MotionSheet.ShuffleDistance, 1);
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
            previousReaction = f.Reaction;
            lastY = f.Y;
            lastId = id;
            ending = ended;
            facing = f.Facing;
            valid = true;
            x = f.X;
        }
    }
}
