using UnityEngine;

namespace ArenaDemo
{
    public sealed class FighterFacing : MonoBehaviour
    {
        public void LookAtFighter(Transform target)
        {
            Vector3 direction = target.position - transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude > .00001f)
                transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }
    }
}
