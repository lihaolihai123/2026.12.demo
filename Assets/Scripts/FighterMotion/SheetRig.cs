using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cd.Duel
{
    // A new instance must receive an unposed EFStudio prefab. Its own rest transforms
    // and limb lengths are the only model-specific input to the solve.
    public sealed partial class SheetRig
    {
        internal const float StepLength = .52f;
        readonly Transform model, centre;
        readonly Bone pelvis, spine, chest, neck, head;
        readonly Side left, right;
        readonly bool fish;
        readonly Vector3 bindCentre;
        readonly float[] raw = new float[81];
        readonly Vector3[] pose = new Vector3[26], from = new Vector3[26];
        readonly Dictionary<string, Transform> bones = new();
        Quaternion space;
        Vector3 origin;
        internal Vector3 Hip => (left.thigh.t.position + right.thigh.t.position) * .5f;

        readonly struct Bone
        {
            public readonly Transform t;
            public readonly Quaternion rot, local;
            public readonly Vector3 pos;
            public Bone(Transform t, Transform root)
            {
                this.t = t;
                rot = Quaternion.Inverse(root.rotation) * t.rotation;
                local = t.localRotation;
                pos = root.InverseTransformPoint(t.position);
            }
            public void Place(Quaternion delta) => t.rotation = delta * rot;
            public void Aim(Quaternion basis, Vector3 rest, Vector3 goal)
            {
                Place(Quaternion.FromToRotation(basis * rest, goal) * basis);
            }
        }

        Bone Bind(string name) => new(bones[name], model);

        sealed class Side
        {
            public readonly int start;
            public readonly int sign;
            public readonly Bone clavicle, arm, elbow, wrist, thigh, knee, ankle, middle, index, pinky;
            public readonly float femur, shin, humerus, radius, palm;
            public readonly Finger[] fingers;
            public readonly Vector3 inner;
            public Vector3 foot;
            public Quaternion sole;
            public Side(SheetRig rig, bool l)
            {
                start = l ? 8 : 17;
                sign = l ? 1 : -1;
                string suffix = l ? ".L" : ".R";
                Bone Get(string n) => rig.Bind(n + suffix);
                clavicle = Get("肩"); arm = Get("腕"); elbow = Get("ひじ"); wrist = Get("手首");
                thigh = Get("足"); knee = Get("ひざ"); ankle = Get("足首");
                middle = Get("中指１"); index = Get("人指１"); pinky = Get("小指１");
                femur = (knee.pos - thigh.pos).magnitude;
                shin = (ankle.pos - knee.pos).magnitude;
                humerus = (elbow.pos - arm.pos).magnitude;
                radius = (wrist.pos - elbow.pos).magnitude;
                palm = (middle.pos - wrist.pos).magnitude;
                inner = Vector3.Cross(index.pos - pinky.pos, middle.pos - wrist.pos).normalized * sign;
                var list = new List<Finger>();
                foreach (string digit in new[] { "人指", "中指", "薬指", "小指", "親指" })
                {
                    bool thumb = digit == "親指";
                    string ids = thumb ? "０１２" : "１２３";
                    for (int j = 0; j < 3; ++j)
                    {
                        Bone b = Get(digit + ids[j]);
                        Vector3 aim = j < 2 ? Get(digit + ids[j+1]).pos - b.pos : b.pos - Get(digit + ids[j-1]).pos;
                        Vector3 curl = thumb ? inner * .86f + (pinky.pos - index.pos).normalized * .75f : inner;
                        float angle = thumb ? (j == 0 ? 39 : j == 1 ? 38 : 51) : (j == 0 ? 82 : j == 1 ? 104 : 79);
                        list.Add(new Finger(b, Vector3.Cross(aim, curl).normalized, angle));
                    }
                }
                fingers = list.ToArray();
            }
        }

        readonly struct Finger
        {
            readonly Bone bone;
            readonly Quaternion closed;
            public Finger(Bone b, Vector3 axis, float angle)
            {
                bone = b;
                closed = b.local * Quaternion.AngleAxis(angle, Quaternion.Inverse(b.rot) * axis);
            }
            public void Set(float curl) => bone.t.localRotation = Quaternion.Slerp(bone.local, closed, curl);
        }

        public SheetRig(Transform model, bool fish)
        {
            this.model = model;
            this.fish = fish;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                bones.TryAdd(t.name, t);
            centre = bones["センター"];
            bindCentre = centre.localPosition;
            pelvis = Bind("下半身"); spine = Bind("上半身"); chest = Bind("上半身2");
            neck = Bind("首"); head = Bind("頭");
            left = new Side(this, true);
            right = new Side(this, false);
            BindDetails();
            cloth = new ClothCage(this);
            BindContinuity();
        }

        public void Preview(MotionSheet sheet, int actorIndex, float frame) =>
            Evaluate(sheet, actorIndex, frame, false, 1, 1);

        public void InPlace(MotionSheet sheet, int actorIndex, float frame) =>
            Evaluate(sheet, actorIndex, frame, true, 1, 1);

        internal void SavePose()
        {
            oldSwing = swing;
            Array.Copy(pose, from, pose.Length);
            ReadRotations(outgoing, 0);
            previousBlend = 0;
        }

        internal void Play(MotionSheet sheet, int actor, float frame, int facing, float blend) =>
            Evaluate(sheet, actor, frame, true, facing, blend);

        static bool Point(int i) => i < 2 || (i >= 8 && (i - 8) % 9 < 6);
        float kickPhase;
        bool longKick;
        void Read(MotionSheet sheet, int actor, float frame, bool inPlace, int facing)
        {
            sheet.Sample(actor, frame, raw);
            longKick = sheet.id is "B02" or "K02";
            int kick = sheet.Roundhouse;
            kickPhase = actor == 0 && kick != 0 ? frame - kick : -100;
            // Three.js Z points out of the screen. In Unity the side camera looks
            // along +Z. Switch sides with a half turn, never swap hands or bones.
            Vector3 remove = default;
            // The reference dummies have longer arms. Set one constant pair
            // spacing for an entire take. Never move a target on a hit frame.
            if (!inPlace && actor == 1)
                remove.x = sheet.id switch
                {
                    "G10" or "X01_P" => .102f,
                    "C01" or "C05" or "C06" or "C07" or "C08" or "C09" or "C24" => .126f,
                    "C02" or "C03" or "C10" or "C11" or "C15" or "C16" or "C20" or "C21" or "C22"
                        or "C23" or "C26" or "G11" or "G11_E" or "V04" or "V06" or "X02" => .087f,
                    _ => 0
                };
            if (inPlace)
            {
                var first = sheet.keys[0].Data(actor);
                if (Mathf.Cos(first[80] * Mathf.Deg2Rad) < 0) facing = -facing;
                remove = new Vector3(raw[78], 0, -raw[79]);
                string id = sheet.id;
                if (id[0] == 'C' || id == "K03_D" || id == "H02" || id == "H10" || id == "H10_L")
                    remove.x = raw[0] - Mathf.Clamp(raw[0] - first[0], -.115f, .115f);
                if (id is "M02" or "M03" or "M08" or "M09" or "G03" or "G04" or "G07" or "G08")
                {
                    // Match the foot plant to distance travelled. Preserve the
                    // neutral stance width; only the step displacement scales.
                    float source = sheet.keys[^1].Data(actor)[0] - first[0];
                    float step = id is "M02" or "M03" ? Mathf.Sign(source) * StepLength : source;
                    float t = Mathf.InverseLerp(sheet.First, sheet.Frames, frame);
                    float adjust = step / source - 1;
                    raw[39] += (raw[39] - first[39]) * adjust;
                    raw[66] += (raw[66] - first[66]) * adjust;
                    remove.x = step * t;
                    float body = remove.x - raw[0];
                    for (int j = 0; j < 26; ++j)
                        if (Point(j) && j != 13 && j != 22) raw[3*j] += body;
                }
                // The jump/launch trajectory belongs to FighterSnapshot.Y.
                bool airborne = id is "J02" or "J03" or "J04" or "J05" or "J06" or "J07" or "J08_C"
                    or "H05A" or "H05B" or "H06_W" or "H09" or "H10" or "H10_L"
                    or "A04" or "A06" or "B04" or "B06" or "R02" or "P04" or "P06" or "K04" or "V06"
                    || id[0] == 'C';
                if (airborne)
                {
                    float clearance = Mathf.Max(0, Mathf.Min(raw[40], raw[67]) - .085f);
                    remove.y = Mathf.Min(clearance, Mathf.Max(0, raw[1] - .803f));
                    if (id is "J02" or "J03" or "J04" or "J05" or "J06" or "J07" or "A04" or "B04" or "B06" or "A06")
                        remove.x = Mathf.Clamp(raw[0] - first[0], -.085f, .085f) * -1 + raw[0];
                }
            }
            for (int i = 0; i < pose.Length; ++i)
            {
                int k = i * 3;
                var v = new Vector3(raw[k], raw[k+1], -raw[k+2]);
                if (Point(i)) v -= remove;
                pose[i] = new Vector3(v.x * facing, v.y, v.z * facing);
            }
        }

        static Quaternion Basis(Vector3 forward, Vector3 up)
        {
            if (forward.sqrMagnitude < .00001f) forward = Vector3.right;
            if (Vector3.Cross(forward, up).sqrMagnitude < .00001f)
                up = Mathf.Abs(forward.normalized.y) > .9f ? Vector3.right : Vector3.up;
            return Quaternion.LookRotation(-forward, up);
        }

        Vector3 World(int i) => origin + space * pose[i];
        void Solve(string id, float frame)
        {
            origin = model.position;
            space = model.rotation;
            // A short-armed rig must carry the chest through the punch. Drive
            // this from the authored shoulder / elbow lead, not the opponent.
            var front = space * Vector3.ProjectOnPlane(pose[5], Vector3.up).normalized;
            var drive = Mathf.Max(Reach(8), Reach(17));
            var fold = Mathf.Max(ElbowLead(8), ElbowLead(17));
            var extension = Mathf.Max(drive, fold);
            var lean = Quaternion.AngleAxis((fish ? 12 : 15) * extension - fold * 5, Vector3.Cross(space * Vector3.up, front));
            var hipRot = Quaternion.Slerp(Quaternion.identity, lean, .43f) * space * Basis(pose[6], pose[7]);
            var chestRot = lean * space * Basis(pose[2], pose[3]);
            var skull = space * Basis(pose[5], pose[4]);
            centre.localPosition = bindCentre;
            pelvis.Place(hipRot);
            spine.Place(Quaternion.Slerp(hipRot, chestRot, .72f));
            chest.Place(chestRot);
            neck.Place(Quaternion.Slerp(chestRot, skull, .55f));
            head.Place(skull);

            // Both shoes use their own measured neutral heel and sole heights.
            Vector3 desired = World(0) + space * Vector3.up * (fish ? .018f : .037f);
            desired += front * ((fish ? .079f : .103f) * extension + .022f * fold);
            Vector3 shift = desired - Hip;
            float lower = Mathf.Max(Plant(left, shift), Plant(right, shift));
            centre.position += shift - space * Vector3.up * Mathf.Min(.18f, lower);
            // Both plant solves contribute to pelvis height. Only airborne kicks
            // need both leg orientations in the interpolation window.
            if (!probing || AirKick) Leg(left, hipRot);
            if (!probing || AirKick || active.Roundhouse != 0 || FixedRightKick) Leg(right, hipRot);
            relax = id is "X03" or "X04" ? Mathf.InverseLerp(1, 25, frame) : Mathf.InverseLerp(.34f, .15f, pose[0].y);
            Arm(left, chestRot); Arm(right, chestRot);
            if (probing) return;
            SetRotations();
            Articulate(left); Articulate(right);
            CaptureBody();
            Details(id, frame, hipRot, chestRot, skull);
            if (!PairedUpdate) ApplyContacts(null);
        }

        // Resolve flexion on the finished pose, including fractional samples.
        // Measure the hinge from the two segment axes, ignoring forearm roll.
        static void EaseHinge(Transform hinge, Vector3 upper, Vector3 lower, float limit, float weight = 1f)
        {
            float dot = Vector3.Dot(upper, lower);
            // Skip the angle and rotation for normal movement.
            float size = upper.sqrMagnitude * lower.sqrMagnitude;
            if (limit >= 90)
            {
                if (dot >= 0 || dot * dot < .66f * size) return;
            }
            else if (dot > 0 && dot * dot > .44f * size) return;
            float angle = Vector3.Angle(upper, lower);
            float excess = angle - limit;
            if (excess <= 0) return;
            float release = excess * (excess / (excess + 5f));
            hinge.rotation = Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(lower, upper), weight * release / angle) * hinge.rotation;
        }

        void Articulate(Side s)
        {
            var up = space * Vector3.up;
            var ankle = s.ankle.t;
            float height = Vector3.Dot(ankle.position - origin, up);
            if (height > .225f)
            {
                var knee = s.knee.t;
                float air = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.225f, .51f, height));
                EaseHinge(knee, knee.position - s.thigh.t.position, ankle.position - knee.position, 145f, air);
                // A free boot follows the shin. Fade out before contact so the
                // authored sole, heel height and toe pivot are exact on the floor.
                var shin = knee.rotation * Quaternion.Inverse(s.knee.rot);
                float angle = Quaternion.Angle(shin, s.sole);
                if (angle > 24f)
                {
                    float excess = angle - 24f;
                    s.sole = Quaternion.Slerp(s.sole, shin, air * excess / angle * (excess / (excess + 22f)));
                }
                s.ankle.Place(s.sole);
            }

            var elbow = s.elbow.t;
            var wrist = s.wrist.t;
            EaseHinge(elbow, elbow.position - s.arm.t.position, wrist.position - elbow.position, 150f);
            EaseHinge(wrist, wrist.position - elbow.position, s.middle.t.position - wrist.position, 49f);
        }

        float Plant(Side s, Vector3 shift)
        {
            int i = s.start;
            var up = space * Vector3.up;
            s.sole = space * Basis(pose[i+6], pose[i+7]);
            var local = pose[i+5];
            float ankleHeight = fish ? .1332f : .144f;
            float pitch = Vector3.Dot(s.sole * Vector3.back, up);
            float flat = Vector3.Dot(s.sole * Vector3.up, up);
            // On toe pivots the ball of the foot, not the ankle, is the support.
            float clearance = ankleHeight * flat + Mathf.Max(-.150f * pitch, .038f * pitch);
            float near = 1 - Mathf.InverseLerp(.115f, .32f, local.y);
            local.y += (ankleHeight - .085f) * near;
            local.y = Mathf.Max(local.y, clearance);
            s.foot = origin + space * local;
            Vector3 d = s.thigh.t.position + shift - s.foot;
            float height = Vector3.Dot(d, up);
            float reach = s.femur + s.shin - .006f;
            float room = reach * reach - (d.sqrMagnitude - height * height);
            float available = Mathf.Sqrt(Mathf.Max(0, room));
            float lower = Mathf.Max(0, height - available);
            // As a sweeping leg reaches horizontal, its remaining vertical
            // reach has an unbounded slope. Transfer support to the planted
            // leg and follow the toe roll to the original strike height.
            // A prone torso and a flat or airborne foot retain normal support.
            if (near > 0 && height > 0 && height < .23f && pitch > .16f &&
                pose[3].y > .78f && room < .52f && pose[i+5].y > .09f)
            {
                float support = Mathf.InverseLerp(.23f, .14f, height)
                    * Mathf.InverseLerp(.78f, .94f, pose[3].y)
                    * Mathf.InverseLerp(.09f, .11f, pose[i+5].y)
                    * Mathf.InverseLerp(.52f, .37f, room)
                    * Mathf.InverseLerp(.16f, .48f, pitch);
                float roll = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.28f, .895f, pitch));
                lower = Mathf.Lerp(lower, height * roll * roll, Mathf.SmoothStep(0, 1, support));
            }
            return lower * near;
        }

        // Two-link solve with an anatomical pole. Keep lengths exactly as bound
        // and retain a small bend even at full extension.
        static Vector3 Joint(Vector3 a, Vector3 b, Vector3 pole, Vector3 fallback, float l1, float l2)
        {
            Vector3 v = b - a;
            float length = v.magnitude;
            var line = length > .0001f ? v / length : Vector3.down;
            float d = Mathf.Clamp(length, Mathf.Abs(l1-l2) + .006f, l1 + l2 - .0007f);
            float u = (l1*l1 - l2*l2 + d*d) / (2*d);
            var bend = Vector3.ProjectOnPlane(pole - a, line);
            // A nearly straight reference limb has an ill-conditioned pole.
            // Blend to the anatomical flexion plane *before* it crosses the
            // axis. A binary fallback at zero makes the joint pop to the rear.
            var safe = Vector3.ProjectOnPlane(fallback, line);
            float confidence = Mathf.InverseLerp(.035f, .185f, bend.magnitude);
            float opposed = Mathf.InverseLerp(-.2f, -.92f, Vector3.Dot(bend.normalized, safe.normalized));
            bend += safe.normalized * ((1 - confidence) * .093f + opposed * .065f);
            if (bend.sqrMagnitude < .000001f) bend = safe;
            return a + line * u + bend.normalized * Mathf.Sqrt(Mathf.Max(0, l1*l1 - u*u));
        }

        void Leg(Side s, Quaternion hip)
        {
            int i = s.start;
            var root = s.thigh.t.position;
            var hint = World(i+4);
            var up = space * Vector3.up;
            var front = hip * Vector3.back;
            var outward = hip * Vector3.right * s.sign;
            var forward = (front + outward * .32f + s.sole * Vector3.back * .24f).normalized;
            var high = Mathf.InverseLerp(-.35f, -.025f, Vector3.Dot(s.foot - root, up));
            // On a high chamber the lifted knee leads the ankle. When the
            // heel passes under the hip, a hint behind the shin folds it
            // backwards, particularly during the roundhouse recovery.
            var guard = root + front * .32f + outward * .24f + up * .08f;
            float behind = Mathf.InverseLerp(.19f, -.05f, Vector3.Dot(hint - root, front));
            hint = Vector3.Lerp(hint, guard, behind * Mathf.Lerp(.32f, .88f, high));
            if (s == right && kickPhase > -12 && kickPhase < 14)
            {
                // Define the knee plane in the fighter's facing frame. The
                // ankle can pass either side of the authored pole on a kick.
                var fwd = space * Vector3.ProjectOnPlane(pose[5], Vector3.up).normalized;
                var side = Vector3.Cross(up, fwd);
                var line = (s.foot - root).normalized;
                var liftPole = fwd + up * .55f - side * .3f;
                var retract = Vector3.Cross(line, side);
                var outPole = retract + side * .54f + up * .25f;
                float release = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(longKick ? 4 : 0, longKick ? 10 : 4, kickPhase));
                outPole = Vector3.Slerp(outPole, fwd + side * .28f + up * .49f, release);
                float extend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-7, -1, kickPhase));
                var pole = Vector3.Slerp(liftPole, outPole, extend);
                float strength = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-12, -8, kickPhase)) *
                                 Mathf.SmoothStep(0, 1, Mathf.InverseLerp(longKick ? 14 : 5, longKick ? 10 : 3, kickPhase));
                hint = Vector3.Lerp(hint, root + pole.normalized * .45f, strength);
                forward = Vector3.Lerp(forward, pole, strength);
            }
            var knee = Joint(root, s.foot, hint, forward, s.femur, s.shin);
            // Follow the foot azimuth on kicks, preserving the bone's bind roll.
            var legFrame = Quaternion.Slerp(hip, s.sole, .42f);
            // Put the swing singularity behind the hips, away from high kicks.
            var facing = Vector3.ProjectOnPlane(pose[5], Vector3.up).normalized;
            if (facing.sqrMagnitude > .1f)
            {
                var kickFrame = space * Basis(facing, Vector3.up) * Quaternion.AngleAxis(77, Vector3.right);
                legFrame = Quaternion.Slerp(legFrame, kickFrame, high);
            }
            s.thigh.Aim(legFrame, s.knee.pos - s.thigh.pos, knee - root);
            s.knee.Aim(hip, s.ankle.pos - s.knee.pos, s.foot - s.knee.t.position);
            s.ankle.Place(s.sole);
        }

        float Forward(Vector3 direction) => Vector3.Dot(direction, Vector3.ProjectOnPlane(pose[5], Vector3.up).normalized);
        float Reach(int i)
        {
            float advance = Forward(pose[i+2] - pose[0]);
            float high = Mathf.InverseLerp(.17f, .33f, pose[i+2].y - pose[0].y);
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.45f, .754f, advance)) * high;
        }
        float ElbowLead(int i)
        {
            float lead = Forward(pose[i+1] - pose[i+2]);
            return Mathf.InverseLerp(.02f, .16f, lead) * Mathf.InverseLerp(.28f, .53f, Forward(pose[i+1] - pose[0]));
        }

        void Arm(Side s, Quaternion torso)
        {
            int i = s.start;
            Vector3 outward = torso * Vector3.right * s.sign;
            var front = torso * Vector3.back;
            var up = space * Vector3.up;
            Vector3 punch = World(i+2);
            Vector3 hint = World(i+1);
            var stretch = Mathf.InverseLerp(.39f, .60f, (pose[i+2] - pose[i]).magnitude);
            var clav = s.clavicle.t.position;
            var reachDir = (punch - clav).normalized;
            var lift = Vector3.Dot(reachDir, up);
            var lead = (World(i) - World(1)).normalized;
            float fold = ElbowLead(i);
            float strike = Reach(i);
            reachDir = Vector3.Slerp(reachDir, (hint - clav).normalized, fold);
            var goal = (lead + outward * .24f + reachDir * (.19f + .95f * stretch + fold) + up * (.08f + .2f * lift)).normalized;
            goal = Vector3.Slerp(goal, (hint - clav).normalized, fold * .9f);
            s.clavicle.Aim(torso, s.arm.pos - s.clavicle.pos, goal);
            // On display samples SetRotations supplies the entire arm
            // chain from the fitted guides. Only the clavicle and hand
            // curl depend on the interpolated pose at this point.
            float open = Mathf.Clamp01(pose[i+8].magnitude);
            if (!probing)
            {
                float curl = Mathf.Lerp(.98f, .08f, open);
                if (relax > 0) curl = Mathf.Lerp(curl, .33f, relax);
                foreach (var finger in s.fingers) finger.Set(curl);
                return;
            }
            var shoulder = s.arm.t.position;
            // Fit a wrist behind the knuckle target. Hold the elbow on the supplied
            // arc through hooks and elbow strikes instead of mirroring the other arm.
            var fist = (punch - hint).normalized;
            float extra = s.palm * Mathf.Lerp(.85f, 1f, open);
            // With the other hand guarding, keep the fist by the actual jaw.
            // A rising hook and a straight use different elbow arcs.
            float keep = Mathf.InverseLerp(.49f, .62f, pose[i+2].y - pose[0].y)
                * (1 - Mathf.InverseLerp(.41f, .53f, Forward(pose[i+2] - pose[0])))
                * (1 - Mathf.InverseLerp(.69f, .81f, pose[i+2].y - pose[0].y))
                * (1 - open) * (1 - fold);
            if (keep > 0)
            {
                var guard = head.t.position + space * pose[5] * .162f + outward * .121f + up * .023f;
                punch = Vector3.Lerp(punch, guard, keep * .46f);
            }
            punch += space * Vector3.ProjectOnPlane(pose[5], Vector3.up).normalized * (.06f * strike);
            float straight = stretch * strike * (1 - Mathf.InverseLerp(.13f, .26f, Mathf.Abs(fist.y)));
            punch -= up * (.047f * straight);
            var wristTarget = punch - fist * extra;
            Vector3 guide = hint + outward * .018f;
            var safeElbow = outward * .91f - up - front * .28f;
            float crossing = Mathf.InverseLerp(.33f, .08f, (wristTarget - shoulder).magnitude);
            // Keep the pole on the outer side when a slack forearm sweeps
            // across the rib cage after a hit. Do not pull a leading elbow
            // away from the strike or shorten a straight punch.
            float free = (1 - fold) * (1 - strike);
            guide = Vector3.Lerp(guide, shoulder + safeElbow * .23f,
                Mathf.Clamp01(.32f * free + .56f * crossing));
            var elbow = Joint(shoulder, wristTarget, guide, safeElbow, s.humerus, s.radius);
            // Fold the forearm over the high elbow. An IK with the hand as
            // its sole effector loses the elbow strike on short upper arms.
            var hook = Mathf.InverseLerp(.13f, .28f, pose[i+2].y - pose[i+1].y) * strike;
            var upperArc = space * (pose[i+1] - pose[i]).normalized;
            upperArc = Vector3.Slerp(upperArc, (hint - shoulder).normalized, .76f * fold);
            var arm = Vector3.Slerp((elbow - shoulder).normalized, upperArc, Mathf.Max(fold, .68f * hook));
            var fore = Vector3.Slerp((wristTarget - elbow).normalized, fist, Mathf.Max(fold, .75f * hook));
            var neutral = Quaternion.Slerp(torso, space * Basis(pose[5], pose[4]), .28f);
            s.arm.Aim(neutral, s.elbow.pos - s.arm.pos, arm);
            // The forearm crosses the chest during guard and recoil. Orient
            // its bind vector toward the working range before swinging it.
            var bent = neutral * Quaternion.FromToRotation(
                s.wrist.pos - s.elbow.pos, Vector3.back * .52f + Vector3.down * .2f + Vector3.right * s.sign);
            s.elbow.Aim(bent, s.wrist.pos - s.elbow.pos, fore);
            var dir = Vector3.Slerp(fore.normalized, fist, .27f);
            if (open > .001f) dir = Vector3.Slerp(dir, space * pose[i+8].normalized, open * .7f);
            var palm = Vector3.Lerp(-outward + front * .17f, -up + front * .12f, stretch * .85f);
            if (open > 0) palm = Vector3.Lerp(palm, -outward + front * .37f, open);
            var across = Vector3.Dot(palm.normalized, dir.normalized);
            palm += front * (.45f * Mathf.InverseLerp(.73f, .97f, Mathf.Abs(across)));
            var grip = Basis(-dir, palm) * Quaternion.Inverse(Basis(s.wrist.pos - s.middle.pos, s.inner));
            s.wrist.Place(grip);
        }
    }
}
