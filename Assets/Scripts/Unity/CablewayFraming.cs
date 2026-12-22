using UnityEngine;

namespace Cd.Duel
{
    // Only used by AutumnCableway. Keep the combat bounds independent of framing.
    [RequireComponent(typeof(Camera), typeof(CloudeDuel))]
    [DisallowMultipleComponent]
    public sealed class CablewayFraming : MonoBehaviour
    {
        Camera lens;
        CloudeDuel duel;

        void Awake()
        {
            lens = GetComponent<Camera>();
            duel = GetComponent<CloudeDuel>();
        }

        void LateUpdate()
        {
            var state = duel.State;
            var a = state.Player;
            var b = state.Rival;
            float x = Mathf.Max(Mathf.Abs((float)a.X), Mathf.Abs((float)b.X));
            float height = Mathf.Max((float)a.Y, (float)b.Y);
            float halfWidth = lens.orthographicSize * lens.aspect;
            // Leave room for the tail at the wall and the overhead HUD at jump apex.
            float wall = Mathf.InverseLerp(1.6f, .70f, halfWidth - x);
            float air = Mathf.InverseLerp(.06f, 1.57f, height);
            float extra = Mathf.Max(Mathf.SmoothStep(0, .065f, wall),
                                    Mathf.SmoothStep(0, .38f, air));
            if (extra <= 0)
            {
                lens.ResetProjectionMatrix();
                return;
            }

            // Widen the perspective about the ground line, keeping grounded feet
            // at the same screen height even when only the opponent is airborne.
            var p = Matrix4x4.Perspective(lens.fieldOfView, lens.aspect,
                                          lens.nearClipPlane, lens.farClipPlane);
            Vector3 floor = lens.transform.InverseTransformPoint(Vector3.zero);
            float floorNdc = p.m11 * floor.y / floor.z;
            float scale = 1f / (1f + extra);
            p.m00 *= scale;
            p.m11 *= scale;
            p.m12 = (scale - 1f) * floorNdc;
            lens.projectionMatrix = p;
        }

        void OnDisable()
        {
            if (lens) lens.ResetProjectionMatrix();
        }
    }
}

