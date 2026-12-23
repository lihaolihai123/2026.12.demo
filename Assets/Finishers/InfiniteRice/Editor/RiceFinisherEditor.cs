using UnityEngine;
using UnityEditor;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using System.Linq;

namespace InfiniteRice.Editor
{
    [CustomEditor(typeof(RiceFinisher))]
    public sealed class RiceFinisherEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint()=>Application.isPlaying;
        public override void OnInspectorGUI(){
            var r=(RiceFinisher)target;
            DrawDefaultInspector();
            if(!Application.isPlaying){
                EditorGUILayout.HelpBox("进入 Play 后可预览 28 个动作节点、暂停并逐帧检查。圆盘中心的 TargetAnchor 留给受击角色。",MessageType.Info);return;
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(r.ShotName,EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"{r.Seconds:F3} s     /     F {r.Frame:F1}     /     60 fps");
            EditorGUI.BeginChangeCheck();
            float now=EditorGUILayout.Slider(r.Seconds,0,RiceFinisher.Duration);
            if(EditorGUI.EndChangeCheck()){r.Pause();r.Seek(now);}
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("重播"))r.Play();
            if(GUILayout.Button(r.Playing?"暂停":"继续")){if(r.Playing)r.Pause();else r.Resume();}
            if(GUILayout.Button("− 1/60")){r.Pause();r.Seek(r.Seconds-1f/60);}
            if(GUILayout.Button("+ 1/60")){r.Pause();r.Seek(r.Seconds+1f/60);}
            EditorGUILayout.EndHorizontal();
            var timeline=r.GetComponent<PlayableDirector>().playableAsset as TimelineAsset;
            if(!timeline||!timeline.markerTrack)return;
            var cues=timeline.markerTrack.GetMarkers().OfType<RiceCue>().OrderBy(x=>x.time).ToArray();
            if(EditorGUILayout.DropdownButton(new GUIContent("定位到关键动作"),FocusType.Passive)){
                var menu=new GenericMenu();
                foreach(var e in cues)menu.AddItem(new GUIContent(e.shot),false,()=>{r.Pause();r.Seek((float)e.time);});
                menu.ShowAsContext();
            }
        }
    }
}
