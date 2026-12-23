using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
namespace InfiniteRice
{
    public enum Part { Body, Lens, Vessel, Set, Spray, Lighting }
    [TrackColor(.13f,.72f,.79f),TrackClipType(typeof(RiceClip)),TrackBindingType(typeof(RiceFinisher))]
    public sealed class RiceTrack : TrackAsset
    {
        public Part channel;
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go,int inputCount)
        {
            var node=ScriptPlayable<RiceMix>.Create(graph,inputCount);
            node.GetBehaviour().channel=channel;
            return node;
        }
    }
    public class RiceMix : PlayableBehaviour
    {
        public Part channel;
        public override void ProcessFrame(Playable playable,FrameData info,object playerData)
        {
            if(playerData is not RiceFinisher actor)return;
            for(int i=0;i<playable.GetInputCount();i++){
                if(playable.GetInputWeight(i)<.001f)continue;
                var p=(ScriptPlayable<RiceSlice>)playable.GetInput(i);
                actor.TrackTime(channel,p.GetBehaviour().start+30f*(float)p.GetTime());
            }
        }
    }
}
