using Cd.Combat;
using UnityEngine;

namespace Cd.Duel
{
    // Perspective duel cameras keep the combat bounds independent of framing.
    [RequireComponent(typeof(Camera), typeof(CloudeDuel))]
    [DisallowMultipleComponent]
    public sealed class CablewayFraming : MonoBehaviour
    {
        Camera lens;

        void Awake()
        {
            lens = GetComponent<Camera>();
        }

        internal static float WallMargin(float halfWidth, in MatchSnapshot state, float centerX = 0)
        {
            float x = Mathf.Max(Mathf.Abs((float)state.Player.X - centerX), Mathf.Abs((float)state.Rival.X - centerX));
            return Mathf.SmoothStep(0, .065f, Mathf.InverseLerp(1.6f, .70f, halfWidth - x));
        }

        internal static void Apply(Camera lens, float extra)
        {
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
