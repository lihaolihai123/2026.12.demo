using Cd.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cd.Duel
{
    internal sealed class CloudeView
    {
        readonly Transform root;
        readonly FighterMotion motion;
        readonly Transform wristL, wristR, footL, footR, elbowL, elbowR, shoulderL, shoulderR;

        public CloudeView(GameObject prefab, string playerName, Scene scene, bool fish, bool localFootwork)
        {
            root = new GameObject(playerName).transform;
            if (root.gameObject.scene != scene)
                SceneManager.MoveGameObjectToScene(root.gameObject, scene);

            var model = Object.Instantiate(prefab, root);
            motion = new FighterMotion(model.transform, fish, localFootwork, pairedUpdate: true);
            if (!localFootwork) return;
            foreach (var bone in model.GetComponentsInChildren<Transform>(true))
                switch (bone.name)
                {
                    case "手首.L": wristL = bone; break;
                    case "手首.R": wristR = bone; break;
                    case "足首.L": footL = bone; break;
                    case "足首.R": footR = bone; break;
                    case "ひじ.L": elbowL = bone; break;
                    case "ひじ.R": elbowR = bone; break;
                    case "肩.L": shoulderL = bone; break;
                    case "肩.R": shoulderR = bone; break;
                }
        }

        // Align sparks to the leading limb after posing. Gameplay remains deterministic.
        internal Vector3 ContactPoint(MoveId move, FighterSnapshot attacker, FighterSnapshot target)
        {
            int sign = attacker.Facing;
            float edge = (float)target.X - .16f * sign;
            float height = (float)(attacker.Y + Strike.Get(move).Height);
            (Transform l, Transform r) = move switch
            {
                MoveId.Kick or MoveId.AirKick or MoveId.ShinTap or MoveId.Sweep => (footL, footR),
                MoveId.BodyRush => (shoulderL, shoulderR),
                MoveId.Elbow => (elbowL, elbowR),
                MoveId.Ultimate or MoveId.Roundhouse => (null, null),
                _ => (wristL, wristR)
            };
            if (l && r)
            {
                Vector3 point = (l.position.x - r.position.x) * sign > 0 ? l.position : r.position;
                edge += Mathf.Clamp(point.x + .065f * sign - edge, -.14f, .14f);
                height += Mathf.Clamp(point.y - height, -.34f, .34f);
            }
            return new Vector3(edge, Mathf.Clamp(height, (float)target.Y + .09f,
                (float)target.Y + (target.State == FighterStateType.Crouch ? 1.13f : 1.57f)), 0);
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
