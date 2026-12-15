using UnityEngine;

namespace ArenaDemo
{
    public sealed class FighterMovement : MonoBehaviour
    {
        [Min(0f)] public float speed = 4f;

        // 分段推进防止低帧率时跨过假人。在接触面上保留切向移动。
        public void Move(Vector2 input, float seconds, ArenaBounds arena, FighterController opponent, float radius)
        {
            Vector3 delta = Vector3.ClampMagnitude(new Vector3(input.x, 0, input.y), 1f) * (speed * seconds);
            float separation = Mathf.Max(.01f, radius + opponent.radius);
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / (separation * .25f)));
            Vector3 position = transform.position;
            Vector3 center = opponent.transform.position;
            for (int i = 0; i < steps; i++)
            {
                Vector3 next = arena.Constrain(position + delta / steps, radius);
                Vector3 away = next - center;
                if (away.sqrMagnitude < separation * separation)
                {
                    if (away.sqrMagnitude < .000001f) away = Vector3.left;
                    next = arena.Constrain(center + away.normalized * separation, radius);
                    if ((next - center).sqrMagnitude < separation * separation - .00001f)
                        break;
                }
                position = next;
            }
            transform.position = position;
        }
    }
}
