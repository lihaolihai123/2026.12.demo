using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Cd.Duel
{
    // Bake only on request. The source model always lives in a disposable preview scene.
    public sealed class SheetClipBaker : EditorWindow
    {
        const int Rate = 60;
        const string Output = "Assets/SheetClips";
        static readonly string[] Characters = { "BigFish07", "Cloude07", "两个角色" };
        static readonly string[] Roles = { "攻方 / 单人", "受方", "双方 / 单人" };
        static readonly HashSet<string> Loops = new()
        {
            "M01", "M02", "M03", "M06", "M08", "M09", "G02", "G03",
            "G04", "G06", "G07", "G08", "H11", "E02", "E05"
        };

        [SerializeField] int selected, character, role;
        [SerializeField] bool paired, allSheets;
        string[] titles;

        [MenuItem("Tools/战斗动作/导出可编辑动画…")]
        public static void Open()
        {
            var window = GetWindow<SheetClipBaker>("导出战斗动画");
            window.minSize = new Vector2(390, 285);
            window.Show();
        }

        void OnGUI()
        {
            var sheets = MotionSheets.All;
            if (sheets == null || sheets.Length == 0)
            {
                EditorGUILayout.HelpBox("没有可用的动作表。", MessageType.Warning);
                return;
            }
            titles ??= sheets.Select(s => s.id + "    " + s.title).ToArray();
            selected = Mathf.Clamp(selected, 0, sheets.Length - 1);
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("可编辑动画    /    60 帧每秒", EditorStyles.boldLabel);
            allSheets = EditorGUILayout.Toggle("批量导出全部动作", allSheets);
            using (new EditorGUI.DisabledScope(allSheets))
                selected = EditorGUILayout.Popup("动作", selected, titles);
            character = EditorGUILayout.Popup("角色", character, Characters);
            bool solo = !allSheets && sheets[selected].Actors == 1;
            using (new EditorGUI.DisabledScope(solo))
                role = EditorGUILayout.Popup("动作方", solo ? 0 : role, Roles);
            paired = EditorGUILayout.Toggle("保留校对时的站位与移动", paired);
            EditorGUILayout.HelpBox((paired
                    ? "用于双人对位。将两份片段挂在同位置、同朝向的预制体根对象上。"
                    : "原地动作。移动和跳跃高度由战斗逻辑控制。")
                + "\n击停只写入同名 CSV 表。每次导出都会在 " + Output + " 新建目录。", MessageType.Info);
            EditorGUILayout.Space(6);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (!GUILayout.Button("导出 .anim 和帧标记表", GUILayout.Height(32))) return;
            }

            var tasks = new List<(MotionSheet sheet, bool fish, int actor)>();
            foreach (var sheet in allSheets ? sheets : new[] { sheets[selected] })
            for (int c = 0; c < 2; ++c)
            for (int a = 0; a < sheet.Actors; ++a)
                if ((character == 2 || c == character) && (solo || role == 2 || a == role))
                    tasks.Add((sheet, c == 0, a));

            if (tasks.Count == 0 || (allSheets && !EditorUtility.DisplayDialog("批量导出",
                    $"将新建 {tasks.Count} 个片段及对应的帧标记表。", "开始", "取消"))) return;
            var folder = CreateFolder();
            int done = 0;
            try
            {
                foreach (var task in tasks)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("导出战斗动画",
                        $"{task.sheet.id}    {done} / {tasks.Count}", (float)done / tasks.Count)) break;
                    Bake(task.sheet, task.fish, task.actor, paired, folder);
                    ++done;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<DefaultAsset>(folder));
                Debug.Log($"已导出 {done} / {tasks.Count} 个动画片段至 {folder}");
            }
        }

        // -executeMethod Cd.Duel.SheetClipBaker.ExportSample [-sheet C07 -character Cloude07 -actor 1 -paired]
        public static void ExportSample()
        {
            string[] args = Environment.GetCommandLineArgs();
            string Option(string flag, string fallback)
            {
                int i = Array.IndexOf(args, flag);
                if (i < 0) return fallback;
                if (i + 1 >= args.Length) throw new ArgumentException(flag);
                return args[i + 1];
            }
            string name = Option("-character", "BigFish07");
            if (name != Characters[0] && name != Characters[1]) throw new ArgumentException(name);
            var path = Export(Option("-sheet", "C01"), name == Characters[0],
                int.Parse(Option("-actor", "0"), CultureInfo.InvariantCulture), args.Contains("-paired"));
            Debug.Log("战斗动作导出成功  " + path);
        }

        public static string Export(string sheetId, bool fish, int actor = 0, bool paired = false)
        {
            var sheets = MotionSheets.All;
            int i = Array.FindIndex(sheets, s => s.id == sheetId);
            if (i < 0) throw new ArgumentException("未知动作 " + sheetId);
            if (actor < 0 || actor >= sheets[i].Actors) throw new ArgumentOutOfRangeException(nameof(actor));
            return Bake(sheets[i], fish, actor, paired, CreateFolder());
        }

        static string CreateFolder()
        {
            // At batch startup there may be no active scene. Unity imports a
            // new asset in a preview context that expects valid render settings.
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (Application.isBatchMode && (!active.IsValid() || !active.isLoaded))
            {
                var empty = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(empty);
            }
            if (!AssetDatabase.IsValidFolder(Output))
                AssetDatabase.CreateFolder("Assets", "SheetClips");
            string unique = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            string guid = AssetDatabase.CreateFolder(Output, unique);
            if (string.IsNullOrEmpty(guid)) throw new IOException("无法创建导出目录 " + Output);
            return AssetDatabase.GUIDToAssetPath(guid);
        }

        static string Bake(MotionSheet sheet, bool fish, int actor, bool paired, string folder)
        {
            string character = Characters[fish ? 0 : 1];
            string source = $"Assets/EFStudio/{character}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(source);
            if (!prefab) throw new FileNotFoundException(source);
            string role = sheet.Actors == 1 ? "Solo" : actor == 0 ? "Attack" : "Receive";
            string name = $"{character}_{sheet.id}_{role}_{(paired ? "Paired" : "InPlace")}";
            string path = $"{folder}/{name}.anim";
            string table = $"{folder}/{name}.csv";
            if (sheet.id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                File.Exists(path) || File.Exists(table) || AssetDatabase.LoadMainAssetAtPath(path))
                throw new IOException("文件名无效或已存在 " + path);

            int first = sheet.keys[0].frame;
            int count = sheet.keys[^1].frame - first + 1;
            // A pass that keeps forward travel ends at a different world
            // position. Closing that curve on the first pose teleports it.
            var begin = sheet.keys[0].a;
            var end = sheet.keys[^1].a;
            bool travels = Mathf.Abs(end[78] - begin[78]) + Mathf.Abs(end[79] - begin[79]) > .001f
                || Mathf.Abs(end[0] - begin[0]) > .05f;
            bool loop = Loops.Contains(sheet.id) && !(paired && travels);
            var scene = EditorSceneManager.NewPreviewScene();
            var clip = new AnimationClip { name = name, frameRate = Rate };
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var root = model.transform;
                var tracks = CollectTracks(root, count);
                var rig = new SheetRig(root, fish);
                // A paired clip records the same skirt contact as the review
                // window. Keep the solver order independent of the exported role.
                SheetRig opponent = null;
                if (paired && sheet.Actors == 2)
                {
                    string peer = $"Assets/EFStudio/{Characters[fish ? 1 : 0]}.prefab";
                    var sourcePeer = AssetDatabase.LoadAssetAtPath<GameObject>(peer);
                    if (!sourcePeer) throw new FileNotFoundException(peer);
                    var second = (GameObject)PrefabUtility.InstantiatePrefab(sourcePeer,scene);
                    opponent = new SheetRig(second.transform,!fish);
                }
                for (int i = 0; i < count; ++i)
                {
                    if (opponent != null)
                    {
                        // Keep the same solver order when the second role is exported independently.
                        if (fish) SheetRig.PreviewPair(opponent, rig, sheet, 1 - actor, first + i);
                        else SheetRig.PreviewPair(rig, opponent, sheet, actor, first + i);
                    }
                    else if (paired) rig.Preview(sheet, actor, first + i);
                    else rig.InPlace(sheet, actor, first + i);
                    foreach (var track in tracks) track.Record(i);
                }

                var bindings = new List<EditorCurveBinding>();
                var curves = new List<AnimationCurve>();
                foreach (var track in tracks)
                    if (track.changed) track.Append(bindings, curves, loop);
                if (curves.Count == 0) throw new InvalidOperationException(name + " 没有可导出的骨架变化");
                AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
                clip.EnsureQuaternionContinuity();
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AssetDatabase.CreateAsset(clip, path);
                AssetDatabase.SaveAssetIfDirty(clip);
                var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (!saved || AnimationUtility.GetCurveBindings(saved).Length == 0 ||
                    Mathf.Abs(saved.length * Rate - count) > .01f)
                    throw new IOException("导出片段长度或曲线异常 " + path);
                using (var writer = new StreamWriter(new FileStream(table, FileMode.CreateNew), new UTF8Encoding(true)))
                {
                    writer.WriteLine("动作编号,名称,角色,动作方,逻辑帧,片段帧(从0起),秒,额外停顿帧,动作标记,说明");
                    foreach (var key in sheet.keys)
                    {
                        int offset = key.frame - first;
                        string seconds = (offset / (double)Rate).ToString("F6", CultureInfo.InvariantCulture);
                        writer.WriteLine($"{Csv(sheet.id)},{Csv(sheet.title)},{character},{role},{key.frame}," +
                            $"{offset},{seconds},{key.stop},{Csv(key.label)},{Csv(key.note)}");
                    }
                }
                AssetDatabase.ImportAsset(table);
                return path;
            }
            finally
            {
                if (clip && !AssetDatabase.Contains(clip)) DestroyImmediate(clip);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static string Csv(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";

        // Capture the untouched prefab before the rig applies its first pose. A constant
        // guard arm differs from the bind pose and still needs its own rotation curves.
        static List<Track> CollectTracks(Transform root, int count)
        {
            var tracks = new List<Track>();
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
            {
                if (bone == root) continue;
                string path = AnimationUtility.CalculateTransformPath(bone, root);
                tracks.Add(new Track(path, "m_LocalRotation", 4, count, () =>
                {
                    Quaternion q = bone.localRotation;
                    return new Vector4(q.x, q.y, q.z, q.w);
                }));
                if (bone.name == "センター")
                    tracks.Add(new Track(path, "m_LocalPosition", 3, count, () => bone.localPosition));
            }
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!skin.sharedMesh) continue;
                string path = AnimationUtility.CalculateTransformPath(skin.transform, root);
                for (int i = 0; i < skin.sharedMesh.blendShapeCount; ++i)
                {
                    int index = i;
                    string property = "blendShape." + skin.sharedMesh.GetBlendShapeName(index);
                    tracks.Add(new Track(path, property, 1, count,
                        () => new Vector4(skin.GetBlendShapeWeight(index), 0, 0, 0)));
                }
            }
            return tracks;
        }

        sealed class Track
        {
            readonly string path, property;
            readonly int channels;
            readonly Func<Vector4> sample;
            readonly Vector4 rest;
            readonly Vector4[] values;
            public bool changed { get; private set; }

            public Track(string path, string property, int channels, int count, Func<Vector4> sample)
            {
                this.path = path;
                this.property = property;
                this.channels = channels;
                this.sample = sample;
                values = new Vector4[count + 1];
                rest = sample();
            }

            public void Record(int i)
            {
                var value = sample();
                if (channels == 4 && Vector4.Dot(i == 0 ? rest : values[i - 1], value) < 0)
                    value = -value;
                values[i] = value;
                changed |= (value - rest).sqrMagnitude > 1e-12f;
            }

            public void Append(List<EditorCurveBinding> bindings, List<AnimationCurve> curves, bool loop)
            {
                // A logical frame occupies 1/60 s. Close the interval at N/60, not (N-1)/60.
                values[^1] = loop ? values[0] : values[^2];
                var type = channels == 1 ? typeof(SkinnedMeshRenderer) : typeof(Transform);
                for (int channel = 0; channel < channels; ++channel)
                {
                    var keys = new Keyframe[values.Length];
                    for (int i = 0; i < keys.Length; ++i)
                    {
                        float v = values[i][channel];
                        float before = i == 0 ? 0 : (v - values[i - 1][channel]) * Rate;
                        float after = i + 1 == keys.Length ? 0 : (values[i + 1][channel] - v) * Rate;
                        keys[i] = new Keyframe(i / (float)Rate, v, before, after);
                    }
                    string axis = channels == 1 ? "" : "." + "xyzw"[channel];
                    bindings.Add(EditorCurveBinding.FloatCurve(path, type, property + axis));
                    curves.Add(new AnimationCurve(keys));
                }
            }
        }
    }
}
