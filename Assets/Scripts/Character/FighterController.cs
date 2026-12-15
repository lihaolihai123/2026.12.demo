using UnityEngine;

namespace ArenaDemo
{
    [RequireComponent(typeof(FighterFacing))]
    public sealed class FighterController : MonoBehaviour
    {
        [Min(.1f)] public float radius = .5f;
        public FighterMovement movement;
        public FighterFacing facing;
        public PrototypePose pose;

        public void Step(Vector2 input, float seconds, ArenaBounds arena, FighterController opponent)
        {
            Vector3 start = transform.position;
            if (movement) movement.Move(input, seconds, arena, opponent, radius);
            facing.LookAtFighter(opponent.transform);
            if (pose) pose.Animate((transform.position - start).magnitude, seconds);
        }

        public void ResetPose(FighterController opponent)
        {
            facing.LookAtFighter(opponent.transform);
            if (pose) pose.ResetPose();
        }
    }
}
