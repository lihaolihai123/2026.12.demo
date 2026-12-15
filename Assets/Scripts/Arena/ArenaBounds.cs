using UnityEngine;

namespace ArenaDemo
{
    // 角色在水平面上移动。根节点位于脚底，边距按角色中心计算。
    public sealed class ArenaBounds : MonoBehaviour
    {
        [Min(1f)] public float halfSize = 5f;
        [Min(0f)] public float margin = .5f;

        public Vector3 Constrain(Vector3 position, float radius)
        {
            float limit = Mathf.Max(0, halfSize - Mathf.Max(margin, radius));
            Vector3 offset = position - transform.position;
            return transform.position + new Vector3(
                Mathf.Clamp(offset.x, -limit, limit), 0, Mathf.Clamp(offset.z, -limit, limit));
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            float width = 2f * Mathf.Max(0, halfSize - margin);
            Gizmos.DrawWireCube(transform.position, new Vector3(width, .02f, width));
        }
    }
}
