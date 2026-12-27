using Cd.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cd.Duel
{
    internal sealed class CloudeView
    {
        readonly Transform root;
        readonly FighterMotion motion;
        readonly Transform wristL, wristR, footL, footR, elbowL, elbowR, shoulderL, shoulderR, penTip;
        internal bool Fish { get; }
        internal bool LandingFromAirStrike => motion.CurrentSheet is "J09" or "J13";

        public CloudeView(GameObject prefab, string playerName, Scene scene, bool fish, bool localFootwork)
        {
            Fish = fish;
            root = new GameObject(playerName).transform;
            if (root.gameObject.scene != scene)
                SceneManager.MoveGameObjectToScene(root.gameObject, scene);

            var model = Object.Instantiate(prefab, root);
            motion = new FighterMotion(model.transform, fish, localFootwork, pairedUpdate: true);
            if (!localFootwork) return;
            foreach (var bone in model.GetComponentsInChildren<Transform>(true))
                switch (bone.name)
                {
                    case "人指３.L": penTip = bone; break;
                    case "手首.L": wristL = bone; break;
                    case "手首.R": wristR = bone; break;
                    case "足首.L": footL = bone; break;
                    case "足首.R": footR = bone; break;
                    case "ひじ.L": elbowL = bone; break;
                    case "ひじ.R": elbowR = bone; break;
                    case "腕.L": shoulderL = bone; break;
                    case "腕.R": shoulderR = bone; break;
                }
        }

        internal Vector3 Palms => wristL && wristR ? (wristL.position + wristR.position) * .5f
            : root.position + Vector3.up * 1.12f;
        internal Vector3 PenTip => penTip ? penTip.position : wristL ? wristL.position : Palms;
        internal Vector3 CastPoint => Fish ? Palms : PenTip;

        // This point is used for strokes only. Don't use animated bones
        // to extend the simulation's reach or to decide whether a move hit.
        internal Vector3 Leading(MoveId move, int sign)
        {
            (Transform l, Transform r) = move switch
            {
                MoveId.Kick or MoveId.Roundhouse or MoveId.AirKick or MoveId.ShinTap or MoveId.Sweep => (footL, footR),
                MoveId.BodyRush => (shoulderL, shoulderR),
                MoveId.Elbow => (elbowL, elbowR),
                _ => (wristL, wristR)
            };
            if (!l || !r) return root.position + new Vector3(sign * .35f, (float)Strike.Get(move).Height, 0);
            Vector3 a = l.position, b = r.position;
            // Track the authored limb from chamber through follow-through.
            // Choosing the furthest foot every render jumps to the support leg.
            return move switch
            {
                MoveId.Hammer or MoveId.Ultimate => (a + b) * .5f,
                MoveId.AirKick => Fish ? (a + b) * .5f : a,
                MoveId.Kick or MoveId.Roundhouse or MoveId.Sweep or MoveId.Elbow or MoveId.Lunge => b,
                MoveId.ShinTap or MoveId.AirPunch or MoveId.BodyRush => a,
                MoveId.Heavy => motion.CurrentSheet == "A02L" ? a : b,
                MoveId.Normal when motion.CurrentSheet == "D_Push" => (a + b) * .5f,
                MoveId.Normal when motion.CurrentSheet is "D_Finish" or "A01R" => b,
                MoveId.Normal when motion.CurrentSheet is "A01L" or "A01T" => a,
                _ => (a.x - b.x) * sign > 0 ? a : b
            };
        }

        Vector3 GuardPoint(Vector3 contact, int sign)
        {
            if (!elbowL || !elbowR || !wristL || !wristR) return contact;
            Vector3 Nearest(Vector3 a, Vector3 b)
            {
                Vector3 d = b - a;
                float t = Vector3.Dot(d, contact - a) / Mathf.Max(.0001f, d.sqrMagnitude);
                return a + d * Mathf.Clamp(t, .12f, .93f);
            }
            Vector3 l = Nearest(elbowL.position, wristL.position);
            Vector3 r = Nearest(elbowR.position, wristR.position);
            Vector3 arm = (l - contact).sqrMagnitude < (r - contact).sqrMagnitude ? l : r;
            arm.x -= .035f * sign;
            return Vector3.MoveTowards(contact, arm, .29f);
        }

        internal static Vector3 LogicalContact(MoveId move, in FighterSnapshot attacker, in FighterSnapshot target)
        {
            float y = (float)target.Y;
            float max = target.State == FighterStateType.Crouch ? 1.13f : 1.57f;
            float height = (float)(attacker.Y + Strike.Get(move).Height);
            return new Vector3((float)target.X - .16f * attacker.Facing, Mathf.Clamp(height, y + .09f, y + max), 0);
        }

        internal Vector3 ContactPoint(in CombatEvent hit, CloudeView defender, in FighterSnapshot attacker,
            in FighterSnapshot target)
        {
            int sign = attacker.Facing;
            var point = LogicalContact(hit.Move, attacker, target);
            if (hit.Move is not (MoveId.Ultimate or MoveId.Finisher))
            {
                Vector3 limb = Leading(hit.Move, sign);
                point.x += Mathf.Clamp(limb.x + .065f * sign - point.x, -.145f, .14f);
                point.y += Mathf.Clamp(limb.y - point.y, -.33f, .33f);
            }
            if (hit.Kind != CombatEventKind.Hit) point = defender.GuardPoint(point, sign);
            point.x = Mathf.Clamp(point.x, (float)target.X - .44f, (float)target.X + .44f);
            point.y = Mathf.Clamp(point.y, (float)target.Y + .1f,
                (float)target.Y + (target.State == FighterStateType.Crouch ? 1.13f : 1.57f));
            point.z = 0;
            return point;
        }

        public void Dispose()
        {
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }

        public void ResetMotion() => motion.Reset();
        public void ResolvePair(CloudeView rival) => motion.ResolvePair(rival.motion);

        public void Apply(FighterSnapshot fighter, float tick, bool ended, float finish, bool won, float? actionFrame = null, int chargeFrame = 0)
        {
            root.position = new Vector3((float)fighter.X, (float)fighter.Y, 0);
            motion.Apply(fighter, tick, ended, finish, won, actionFrame ?? fighter.ActionFrame, chargeFrame);
        }
    }
}
