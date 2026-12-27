using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
namespace InfiniteRice
{
    public sealed class RiceClip : PlayableAsset, ITimelineClipAsset
    {
        [Tooltip("First sequence frame, one-based at 30 fps.")] public float sourceFrame=1;
        public ClipCaps clipCaps=>ClipCaps.SpeedMultiplier | ClipCaps.ClipIn;
        public override Playable CreatePlayable(PlayableGraph graph,GameObject owner)
        {
            var p=ScriptPlayable<RiceSlice>.Create(graph);
            p.GetBehaviour().start=sourceFrame;
            return p;
        }
    }
    public class RiceSlice: PlayableBehaviour { public float start; }
}
