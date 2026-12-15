using UnityEngine;

namespace ArenaDemo
{
    // 仅驱动临时机体。换用美术预制体时可连同外观一起删除。
    public sealed class PrototypePose : MonoBehaviour
    {
        public Transform torso, leftLeg, rightLeg, leftArm, rightArm;
        float step, idle, weight;

        public void ResetPose()
        {
            step = idle = weight = 0;
            Animate(0, 0);
        }

        public void Animate(float distance, float seconds)
        {
            idle += seconds * 3.2f;
            step += distance * 5.6f;
            weight = Mathf.MoveTowards(weight, distance > .00001f ? 1f : 0f, seconds * 12f);
            float swing = Mathf.Sin(step) * weight;
            torso.localPosition = Vector3.up * (.02f * Mathf.Sin(idle) + .04f * Mathf.Abs(swing));
            leftLeg.localRotation = Quaternion.Euler(23f * swing, 0, 0);
            rightLeg.localRotation = Quaternion.Euler(-23f * swing, 0, 0);
            leftArm.localRotation = Quaternion.Euler(-17f * swing, 0, 0);
            rightArm.localRotation = Quaternion.Euler(17f * swing, 0, 0);
        }
    }
}
