using System;
using UnityEngine;
using UnityEditor;

namespace BigFish.Motion.Editor
{
    [CustomEditor(typeof(BigFishPreview))]
    public sealed class BigFishPreviewInspector : UnityEditor.Editor
    {
        readonly string[] names = Array.ConvertAll((MotionId[])Enum.GetValues(typeof(MotionId)),
            id => Choreography.Info(id).label + "   ·   " + id);

        public override bool RequiresConstantRepaint() => Application.isPlaying;
        SerializedProperty Field(string name) => serializedObject.FindProperty(name);
        void Draw(string prop,string label) => EditorGUILayout.PropertyField(Field(prop),new GUIContent(label));

        public override void OnInspectorGUI()
        {
            var player=(BigFishPreview)target;
            serializedObject.Update();
            EditorGUILayout.LabelField("大肥鱼    /    动作排练",EditorStyles.boldLabel);
            if(!Application.isPlaying)
                EditorGUILayout.HelpBox("进入播放模式查看动作。关闭整套预览后，可单独选择动作、暂停和逐帧检查。",MessageType.Info);
            Draw("sequence","整套预览");
            var seq=Field("sequence");
            var id=Field("solo");
            if(!seq.boolValue)id.enumValueIndex=EditorGUILayout.Popup("单独动作",id.enumValueIndex,names);
            Draw("faceLeft","初始面朝左侧");
            if(!seq.boolValue && id.enumValueIndex==(int)MotionId.Pivot)
                EditorGUILayout.HelpBox("单独预览会先转身，再从另一侧转回。",MessageType.Info);
            Draw("orbit","观察角度");
            Draw("viewSize","取景范围");
            EditorGUILayout.Space();
            Draw("speed","预览速度");
            Draw("paused","暂停");
            EditorGUI.BeginChangeCheck();
            Draw("progress","时间进度");
            if(EditorGUI.EndChangeCheck()) Field("paused").boolValue=true;
            serializedObject.ApplyModifiedProperties();

            if(Application.isPlaying)
            {
                void Scrub(float seconds)
                {
                    player.paused=true;
                    player.Seek(seconds);
                }

                float t=player.progress*player.Length;
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button("上一帧"))Scrub(t-1f/60);
                    if(GUILayout.Button(player.paused?"播放":"暂停"))player.paused=!player.paused;
                    if(GUILayout.Button("下一帧"))Scrub(t+1f/60);
                    if(GUILayout.Button("回到开始"))Scrub(0);
                }
                EditorGUILayout.LabelField(Choreography.Info(player.Current).label,
                    $"{t:F3} s   /   {player.Length:F3} s");
                if(!player.sequence && GUILayout.Button("定位至动作强调帧"))
                    Scrub(Choreography.Info(player.solo).accent);
            }
            EditorGUILayout.Space();
            using(new EditorGUI.DisabledScope(true))
            {
                Draw("actor","角色");
                Draw("lens","相机");
                Draw("footShadow","脚底阴影");
            }
        }
    }
}
