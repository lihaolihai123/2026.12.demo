using UnityEngine;

namespace Cd.Duel
{
    /// <summary>
    /// 挂在 GLB 场景根节点。按同一时钟播放各物体的独立动作，只更新背景表现。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArenaAnimationPlayer : MonoBehaviour
    {
        [System.Serializable]
        struct Loop
        {
            [Tooltip("从首帧到循环终点的帧数，不重复播放末尾的衔接帧。")]
            [Min(1)] public int frameCount;
            [Tooltip("同一时长、控制不同物体或属性的动画片段。")]
            public AnimationClip[] clips;
        }

        [SerializeField, Min(1)] int sourceFps = 24;
        [SerializeField, Min(0)] int firstFrame = 1;
        [SerializeField] Loop[] loops = System.Array.Empty<Loop>();

        internal CloudeDuel Duel { private get; set; }
        double elapsed;
        long lastFrame;

        void OnEnable()
        {
            elapsed = 0;
            lastFrame = -1;
        }

        void LateUpdate()
        {
            // 本地暂停及终结技期间停在采样帧，回到对战后从原处续播。
            if (lastFrame >= 0 && Duel && Duel.FreezeScenery) return;
            if (lastFrame >= 0) elapsed += Time.deltaTime;
            long frame = (long)(elapsed * sourceFps);
            if (frame == lastFrame) return;
            lastFrame = frame;

            var root = gameObject;
            foreach (var loop in loops)
            {
                if (loop.frameCount <= 0 || loop.clips == null) continue;

                // Blender 从第 1 帧开始导出。各组独立循环，避免短动画等长动画播完。
                float time = (firstFrame + frame % loop.frameCount) / (float)sourceFps;
                foreach (var clip in loop.clips)
                {
                    if (clip) clip.SampleAnimation(root, time);
                }
            }
        }
    }
}
