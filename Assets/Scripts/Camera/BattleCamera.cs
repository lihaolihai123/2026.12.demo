using UnityEngine;

namespace ArenaDemo
{
    [ExecuteAlways, RequireComponent(typeof(Camera))]
    public sealed class BattleCamera : MonoBehaviour
    {
        public ArenaBounds arena;
        [Range(25, 65)] public float elevation = 39;
        [Range(0, 3)] public float padding = .75f;
        Camera view;

        void LateUpdate()
        {
            if (!arena) return;
            if (!view) view = GetComponent<Camera>();
            float extent = arena.halfSize;
            var rotation = Quaternion.Euler(elevation, 0, 0);
            transform.SetPositionAndRotation(arena.transform.position + Vector3.up * .7f
                - rotation * Vector3.forward * 22f, rotation);
            view.orthographic = true;
            float vertical = Mathf.Sin(elevation * Mathf.Deg2Rad) * extent
                             + Mathf.Cos(elevation * Mathf.Deg2Rad) * 1.1f;
            view.orthographicSize = Mathf.Max(vertical + padding, (extent + padding) / view.aspect);
        }
    }
}
