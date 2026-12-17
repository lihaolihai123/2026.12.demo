using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>给裙摆和飘带叠加轻量惯性，仅修改显示骨骼，不参与战斗或网络同步。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class CharacterClothSway : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float strength = 1f;
    [Tooltip("Cloude 的裙摆和飘带已有烘焙动画，降低叠加强度")]
    [SerializeField, Range(0f, 1f)] float bakedMotionMix = 0.3f;
    [SerializeField, Range(1f, 5f)] float frequencyHz = 2.4f;
    [Tooltip("整条链的最大惯性转角（度），不含抬腿避让")]
    [SerializeField, Range(0f, 16f)] float maxAngle = 10f;

    sealed class Chain
    {
        public Transform[] bones;
        public Quaternion[] pose, result;
        public Vector3 previous, angle, rate;
        public bool baked, applied;
        public int panel;
        public Chain driver;
    }

    readonly List<Chain> chains = new List<Chain>();
    readonly List<Transform> feet = new List<Transform>(2);
    Quaternion previousRotation;
    public int ChainCount => chains.Count;
    public int BoneCount { get; private set; }

    static bool IsCloth(Transform t) => t &&
        (t.name.StartsWith("Cloth_", StringComparison.Ordinal) ||
         t.name.StartsWith("Skirt_", StringComparison.Ordinal) ||
         t.name.StartsWith("Ribbon_", StringComparison.Ordinal));

    void OnEnable() => ResetMotion();
    void OnDisable() => RestorePose();
    void Update() => RestorePose();
    void LateUpdate() => Simulate(Time.deltaTime);

    // 换装或更换模型后可以调用。只在初始化时搜索骨骼。
    public void ResetMotion()
    {
        RestorePose();
        chains.Clear();
        feet.Clear();
        BoneCount = 0;
        previousRotation = transform.rotation;
        foreach (var root in GetComponentsInChildren<Transform>(true))
        {
            if (root.name is "LeftFoot" or "RightFoot") feet.Add(root);
            if (!IsCloth(root) || IsCloth(root.parent)) continue;
            var bones = Array.FindAll(root.GetComponentsInChildren<Transform>(true), IsCloth);
            var chain = new Chain
            {
                bones = bones, previous = root.position,
                pose = new Quaternion[bones.Length], result = new Quaternion[bones.Length],
                baked = !root.name.StartsWith("Cloth_", StringComparison.Ordinal),
                panel = root.name switch
                {
                    "Cloth_Skirt_00_01" or "Cloth_Skirt_01_01" or "Cloth_Skirt_07_01" => -1,
                    "Cloth_Skirt_03_01" or "Cloth_Skirt_04_01" or "Cloth_Skirt_05_01" => 1,
                    _ => 0
                }
            };
            chain.driver = chain;
            chains.Add(chain);
            BoneCount += bones.Length;
        }
        if (chains.TrueForAll(chain => chain.panel == 0)) feet.Clear();

        // 围裙贴着前裙，使用最近裙链的同一组弹簧参数和前两段转角。
        foreach (var apron in chains)
        {
            if (!apron.bones[0].name.StartsWith("Cloth_Apron_", StringComparison.Ordinal)) continue;
            float nearest = float.PositiveInfinity;
            foreach (var skirt in chains)
            {
                if (!skirt.bones[0].name.StartsWith("Cloth_Skirt_", StringComparison.Ordinal)) continue;
                float distance = (skirt.previous - apron.previous).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                apron.driver = skirt;
            }
        }
    }

    // BigFish 的脚踝、膝盖和髋关节依次相连，估算膝部及小腿中点需要的前后空间。
    void LegClearance(out float front, out float back)
    {
        front = back = 0f;
        foreach (var foot in feet)
        {
            if (!foot || !foot.parent || !foot.parent.parent) continue;
            Vector3 knee = foot.parent.position, hip = foot.parent.parent.position;
            Vector3 thigh = transform.InverseTransformDirection(knee - hip);
            Vector3 mid = transform.InverseTransformDirection((foot.position + knee) * 0.5f - hip);
            float a = Mathf.Atan2(thigh.z, -thigh.y) * Mathf.Rad2Deg;
            float b = Mathf.Atan2(mid.z, -mid.y) * Mathf.Rad2Deg;
            front = Mathf.Max(front, Mathf.Max(a, b) - 6f);
            back = Mathf.Max(back, -Mathf.Min(a, b) - 6f);
        }
        front = -Mathf.Min(front, 30f) * strength;
        back = Mathf.Min(back, 30f) * strength;
    }

    // 没有动画曲线的骨骼也要恢复。如果 Animator 已经写入新姿势，则保留新值。
    void RestorePose()
    {
        foreach (var chain in chains)
        {
            if (!chain.applied) continue;
            for (int i = 0; i < chain.bones.Length; i++)
            {
                var bone = chain.bones[i];
                if (bone && bone.localRotation.Equals(chain.result[i]))
                    bone.localRotation = chain.pose[i];
            }
            chain.applied = false;
        }
    }

    public void Simulate(float dt)
    {
        RestorePose();
        float scale = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.y));
        bool reset = dt > 0.15f || Quaternion.Angle(previousRotation, transform.rotation) > 75f;
        previousRotation = transform.rotation;

        // 线性阻尼弹簧的解析解，阻尼比 0.6。每帧只计算一次公共系数。
        float omega = 2f * Mathf.PI * frequencyHz;
        float damping = 0.6f * omega, oscillation = 0.8f * omega;
        float decay = Mathf.Exp(-damping * dt);
        float c = decay * Mathf.Cos(oscillation * dt);
        float s = decay * Mathf.Sin(oscillation * dt) / oscillation;
        foreach (var chain in chains)
        {
            Transform anchor = chain.bones[0];
            if (!anchor || chain.driver != chain) continue;
            Vector3 delta = (anchor.position - chain.previous) / scale;
            chain.previous = anchor.position;
            if (reset || delta.sqrMagnitude > 0.75f * 0.75f)
            {
                chain.angle = chain.rate = Vector3.zero;
                continue;
            }
            if (dt <= 0f) continue;
            Vector3 velocity = delta / dt;
            Vector3 outward = Vector3.ProjectOnPlane(anchor.position - anchor.parent.position, Vector3.up);
            velocity += outward.normalized * (0.3f * velocity.y);
            Vector3 target = Vector3.ClampMagnitude(Vector3.Cross(velocity, Vector3.down) * 3f, maxAngle);
            Vector3 offset = chain.angle - target;
            chain.angle = target + c * offset + s * (chain.rate + damping * offset);
            chain.rate = c * chain.rate - s * (damping * chain.rate + omega * omega * offset);
        }

        LegClearance(out float front, out float back);
        foreach (var chain in chains)
        {
            Vector3 axis = chain.driver.angle;
            float angle = Mathf.Min(axis.magnitude, maxAngle) * strength * (chain.baked ? bakedMotionMix : 1f);
            float lift = chain.driver.panel switch { -1 => front, 1 => back, _ => 0f };
            if (angle < 0.001f && lift == 0f) continue;
            int n = chain.driver.bones.Length;
            float step = 2f * angle / (n * (n + 1));
            for (int i = 0; i < chain.bones.Length; i++)
            {
                Transform bone = chain.bones[i];
                if (!bone) continue;
                chain.pose[i] = bone.localRotation;
                Quaternion sway = angle < 0.001f ? Quaternion.identity : Quaternion.AngleAxis(step * (i + 1), axis);
                if (i == 0 && lift != 0f) sway = Quaternion.AngleAxis(lift, transform.right) * sway;
                bone.rotation = sway * bone.rotation;
                chain.result[i] = bone.localRotation;
            }
            chain.applied = true;
        }
    }
}
