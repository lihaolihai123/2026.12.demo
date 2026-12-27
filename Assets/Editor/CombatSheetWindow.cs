using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Cd.Duel
{
    // The two instances live in the utility's preview scene, never in a battle scene.
    public sealed class CombatSheetWindow : EditorWindow
    {
        const string MenuPath = "Tools/战斗动作/双人逐帧校对";
        const int Rate = 60;
        const float Row = 32;
        static readonly float[] Speeds = { .25f, .5f, 1, 2 };
        static readonly string[] SpeedLabels = { "¼ 倍速", "½ 倍速", "1 倍速", "2 倍速" };
        static readonly Color Back = new Color32(17, 23, 33, 255), Panel = new Color32(27, 35, 48, 255),
            Button = new Color32(44, 56, 73, 255), Hover = new Color32(61, 79, 97, 255),
            Text = new Color32(241, 246, 253, 255), Sub = new Color32(179, 195, 215, 255),
            Teal = new Color32(84, 226, 201, 255), Gold = new Color32(255, 190, 95, 255);

        [SerializeField] int selected, frame, speed = 2;
        [SerializeField] bool swapped, useStops = true, loop = true;
        [SerializeField] string search = "";
        [SerializeField] Vector2 scroll;
        [SerializeField] float yaw, pitch, zoom = 1;
        [SerializeField] Vector3 pan;
        readonly List<int> matches = new();
        // Keep skinned renderers registered with the preview scene across
        // actor swaps. Disabling the renderer can leave its previous skinned
        // buffer live when seeking twice in the same editor update.
        internal sealed class PreviewGroup
        {
            readonly List<Renderer> parts = new();
            internal bool Visible { get; private set; } = true;

            internal PreviewGroup(IEnumerable<Renderer> renderers)
            {
                foreach (var part in renderers)
                    if (!part.forceRenderingOff) parts.Add(part);
            }

            internal void Show(bool visible)
            {
                if (visible == Visible) return;
                foreach (var part in parts) part.forceRenderingOff = !visible;
                Visible = visible;
            }
        }

        readonly PreviewGroup[] groups = new PreviewGroup[2];
        readonly SheetRig[] rigs = new SheetRig[2];
        readonly EFStudio.EFHeadFrame[] heads = new EFStudio.EFHeadFrame[2];
        PreviewRenderUtility preview;
        Mesh grid;
        Material surface;
        GUIStyle label, heading, centered, hint;
        bool playing, orbit;
        int held;
        double last, remainder;
        string error;

        MotionSheet Sheet => MotionSheets.All[selected];
        int StartFrame => Sheet.First;
        int EndFrame => Sheet.Frames;
        Bounds envelope;

        [MenuItem(MenuPath)]
        public static void ShowWindow()
        {
            var window = GetWindow<CombatSheetWindow>("双人逐帧校对");
            window.Show();
            window.Focus();
        }

        void OnEnable()
        {
            minSize = new Vector2(880, 570);
            wantsMouseMove = true;
            if (MotionSheets.All is { Length: > 0 })
            {
                selected = Mathf.Clamp(selected, 0, MotionSheets.All.Length - 1);
                frame = Mathf.Clamp(frame, StartFrame, EndFrame);
                FitSheet();
                Filter();
            }
            EditorApplication.update += Advance;
        }

        void OnDisable()
        {
            EditorApplication.update -= Advance;
            playing = false;
            ReleasePreview();
        }

        void OnBecameInvisible() => playing = false;

        void ReleasePreview()
        {
            preview?.Cleanup();
            preview = null;
            if (surface) DestroyImmediate(surface);
            if (grid) DestroyImmediate(grid);
            Array.Clear(rigs, 0, rigs.Length);
            Array.Clear(groups, 0, groups.Length);
            Array.Clear(heads, 0, heads.Length);
        }

        void Prepare()
        {
            preview = new PreviewRenderUtility { ambientColor = new Color(.64f, .68f, .76f) };
            var key = preview.lights[0];
            key.transform.rotation = Quaternion.Euler(42, -33, 0);
            key.intensity = 1.2f;
            var fill = preview.lights[1];
            fill.transform.rotation = Quaternion.Euler(24, 128, 0);
            fill.color = new Color(.72f, .86f, 1);
            fill.intensity = .65f;

            var stage = new GameObject("校对场地") { hideFlags = HideFlags.HideAndDontSave };
            preview.AddSingleGO(stage);
            for (int i = 0; i < 2; i++)
            {
                string path = "Assets/EFStudio/" + (i == 0 ? "Cloude07" : "BigFish07") + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) throw new InvalidOperationException("缺少预制体 " + path);
                var model = preview.InstantiatePrefabInScene(prefab);
                model.transform.SetParent(stage.transform, false);
                groups[i] = new PreviewGroup(model.GetComponentsInChildren<Renderer>(true));
                heads[i] = model.GetComponent<EFStudio.EFHeadFrame>();
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    skin.forceMatrixRecalculationPerRender = true;
                rigs[i] = new SheetRig(model.transform, i == 1);
            }

            // Quarter-metre grid. Depth testing keeps it behind the performers.
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) return;
            surface = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            surface.SetColor("_BaseColor", new Color(.37f, .46f, .55f));
            var lines = new List<Vector3>();
            const float extent = 12;
            for (float t = -extent; t <= extent; t += .25f)
            {
                lines.Add(new Vector3(t, 0, -extent));
                lines.Add(new Vector3(t, 0, extent));
                lines.Add(new Vector3(-extent, 0, t));
                lines.Add(new Vector3(extent, 0, t));
            }
            var indices = new int[lines.Count];
            for (int i = 0; i < indices.Length; ++i) indices[i] = i;
            grid = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            grid.SetVertices(lines);
            grid.SetIndices(indices, MeshTopology.Lines, 0);
        }

        // Fit the entire path once, keeping the camera still during jumps, falls and lunges.
        // The intervening vectors in the 81-float landmark record are local axes, not points.
        static readonly int[] Positions = { 0, 3, 24, 27, 30, 33, 36, 39, 51, 54, 57, 60, 63, 66 };

        void FitSheet()
        {
            envelope = new Bounds(new Vector3(0, .8f, 0), new Vector3(0, 1.6f, 0));
            foreach (var key in Sheet.keys)
                for (int actor = 0; actor < Sheet.Actors; actor++)
                {
                    float[] p = actor == 0 ? key.a : key.b;
                    foreach (int j in Positions)
                        envelope.Encapsulate(new Vector3(p[j], p[j + 1] + (j == 3 ? .4f : .12f), -p[j + 2]));
                }
            envelope.Expand(new Vector3(.8f, .42f, .65f));
        }

        float HalfHeight(Rect r)
        {
            var e = envelope.extents;
            float Project(Vector3 axis) => Mathf.Abs(axis.x) * e.x + Mathf.Abs(axis.y) * e.y + Mathf.Abs(axis.z) * e.z;
            return Mathf.Max(Project(View * Vector3.up), Project(View * Vector3.right) * r.height / r.width) / zoom;
        }
        Quaternion View => Quaternion.Euler(pitch, yaw, 0);

        void DrawScene(Rect r)
        {
            HandleCamera(r);
            if (error != null)
            {
                EditorGUI.HelpBox(new Rect(r.x + 12, r.y + 12, r.width - 24, 60), error, MessageType.Error);
                if (Press(new Rect(r.x + 12, r.y + 80, 96, 26), "重新载入")) error = null;
                return;
            }
            if (Event.current.type != EventType.Repaint) return;

            try
            {
                if (preview == null) Prepare();
                for (int i = 0; i < 2; i++)
                {
                    int actor = swapped ? 1 - i : i;
                    bool visible = actor < Sheet.Actors;
                    groups[i].Show(visible);
                    if (!visible) continue;
                    if (Sheet.Actors == 1) rigs[i].Preview(Sheet, actor, frame);
                }
                if (Sheet.Actors == 2) SheetRig.PreviewPair(rigs[0], rigs[1], Sheet, swapped ? 1 : 0, frame);
                for (int i = 0; i < 2; ++i)
                    if (groups[i].Visible && heads[i]) heads[i].Apply();

                var cam = preview.camera;
                var target = envelope.center + pan;
                cam.transform.SetPositionAndRotation(target + View * Vector3.back * 10, View);
                cam.orthographic = true;
                cam.orthographicSize = HalfHeight(r);
                cam.nearClipPlane = .04f;
                cam.farClipPlane = 35;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(.21f, .27f, .34f);
                preview.BeginPreview(r, GUIStyle.none);
                Texture image;
                try
                {
                    if (grid) preview.DrawMesh(grid, Matrix4x4.identity, surface, 0);
                    preview.Render(allowScriptableRenderPipeline: true, updatefov: false);
                }
                finally { image = preview.EndPreview(); }
                GUI.DrawTexture(r, image, ScaleMode.StretchToFill, false);
            }
            catch (Exception ex)
            {
                playing = false;
                error = "场地预览失败  " + ex.Message;
                ReleasePreview();
                Repaint();
            }
        }

        void ResetView()
        {
            yaw = pitch = 0;
            zoom = 1;
            pan = Vector3.zero;
        }

        void HandleCamera(Rect r)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive, r);
            if (r.Contains(e.mousePosition))
            {
                if (e.type == EventType.ScrollWheel)
                {
                    zoom = Mathf.Clamp(zoom * Mathf.Exp(-e.delta.y * .058f), .35f, 4);
                    e.Use();
                    Repaint();
                }
                else if (e.type == EventType.MouseDown && e.button <= 2 && error == null)
                {
                    orbit = e.button == 0 && !e.shift;
                    GUIUtility.hotControl = id;
                    GUI.FocusControl(null);
                    e.Use();
                }
            }
            if (GUIUtility.hotControl != id) return;
            if (e.type == EventType.MouseDrag)
            {
                if (orbit)
                {
                    yaw += e.delta.x * .45f;
                    pitch = Mathf.Clamp(pitch + e.delta.y * .35f, -25, 80);
                }
                else pan += View * new Vector3(-e.delta.x, e.delta.y) * (2 * HalfHeight(r) / r.height);
                e.Use();
                Repaint();
            }
            else if (e.type == EventType.MouseUp)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }
        }

        MotionKey LastKey()
        {
            var keys = Sheet.keys;
            for (int i = keys.Length - 1; i > 0; i--)
                if (keys[i].frame <= frame) return keys[i];
            return keys[0];
        }

        void Seek(int n)
        {
            playing = false;
            frame = Mathf.Clamp(n, StartFrame, EndFrame);
            held = 0;
            remainder = 0;
            GUI.FocusControl(null);
            Repaint();
        }

        void TogglePlay()
        {
            if (!playing && frame == EndFrame && held == 0) Seek(StartFrame);
            last = EditorApplication.timeSinceStartup;
            playing = !playing;
            GUI.FocusControl(null);
            Repaint();
        }

        void Advance()
        {
            if (!playing) return;
            double now = EditorApplication.timeSinceStartup;
            remainder += Math.Min(.25, now - last) * Rate * Speeds[speed];
            last = now;
            if (remainder < 1) return;
            while (remainder >= 1)
            {
                remainder--;
                var key = LastKey();
                if (useStops && key.frame == frame && held < key.stop)
                {
                    held++;
                    continue;
                }
                held = 0;
                if (frame < EndFrame) frame++;
                else if (loop) frame = StartFrame;
                else { playing = false; break; }
            }
            Repaint();
        }

        void Keys()
        {
            var e = Event.current;
            if (e.type == EventType.MouseMove) Repaint();
            if (e.type != EventType.KeyDown || EditorGUIUtility.editingTextField) return;
            switch (e.keyCode)
            {
                case KeyCode.Space: TogglePlay(); break;
                case KeyCode.LeftArrow: Seek(frame - 1); break;
                case KeyCode.RightArrow: Seek(frame + 1); break;
                case KeyCode.Home: Seek(StartFrame); break;
                case KeyCode.End: Seek(EndFrame); break;
                case KeyCode.F: ResetView(); Repaint(); break;
                default: return;
            }
            e.Use();
        }

        void Styles()
        {
            if (label != null) return;
            label = new GUIStyle(EditorStyles.label)
            {
                fontSize = 13, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(),
                clipping = TextClipping.Clip, richText = false
            };
            heading = new GUIStyle(label) { fontStyle = FontStyle.Bold, fontSize = 16 };
            centered = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            hint = new GUIStyle(label) { wordWrap = true, alignment = TextAnchor.UpperLeft };
        }

        void Write(Rect r, string value, Color color, GUIStyle style = null, string tip = null)
        {
            style ??= label;
            style.normal.textColor = color;
            GUI.Label(r, new GUIContent(value, tip), style);
        }

        bool Press(Rect r, string value, bool active = false, string tip = null, bool hit = false)
        {
            var hovered = r.Contains(Event.current.mousePosition);
            Color tint = hit ? Gold : Teal;
            EditorGUI.DrawRect(r, active ? tint : hovered ? Hover : Button);
            Write(r, value, active ? Back : hit ? Gold : Text, centered, tip);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void Filter()
        {
            matches.Clear();
            var query = search.Trim();
            for (int i = 0; i < MotionSheets.All.Length; i++)
            {
                var item = MotionSheets.All[i];
                if ((item.id + " " + item.title).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    matches.Add(i);
            }
        }

        void Library(Rect r)
        {
            EditorGUI.DrawRect(r, Panel);
            Write(new Rect(16, 8, r.width - 72, 32), "动作目录", Text, heading);
            Write(new Rect(r.width - 68, 8, 60, 32), $"{matches.Count} 条", Sub, centered);
            string query = EditorGUI.TextField(new Rect(12, 46, r.width - 54, 21), search, EditorStyles.toolbarSearchField);
            if (Press(new Rect(r.width - 38, 45, 26, 21), "×", false, "清空搜索")) query = "";
            if (query != search)
            {
                search = query;
                scroll = Vector2.zero;
                Filter();
            }
            Write(new Rect(16, 69, r.width - 24, 23), "按动作编号或名称搜索", Sub);

            var clip = new Rect(0, 100, r.width, r.height - 100);
            if (matches.Count == 0) Write(new Rect(12, 112, r.width - 24, 28), "没有匹配的动作", Sub, centered);
            scroll = GUI.BeginScrollView(clip, scroll, new Rect(0, 0, clip.width - 18, matches.Count * Row));
            try
            {
                int start = Mathf.Max(0, Mathf.FloorToInt(scroll.y / Row));
                int limit = Mathf.Min(matches.Count, Mathf.CeilToInt((scroll.y + clip.height) / Row));
                for (int i = start; i < limit; i++)
                {
                    int id = matches[i];
                    var item = MotionSheets.All[id];
                    var row = new Rect(0, i * Row, clip.width - 18, Row - 1);
                    bool active = selected == id;
                    if (active || row.Contains(Event.current.mousePosition))
                        EditorGUI.DrawRect(row, active ? Hover : Button);
                    if (active) EditorGUI.DrawRect(new Rect(0, row.y, 3, row.height), Teal);
                    float titleX = item.id.Length > 6 ? 90 : 68;
                    Write(new Rect(12, row.y, titleX - 12, row.height), item.id, active ? Teal : Sub, label, item.id);
                    Write(new Rect(titleX, row.y, row.width - titleX - 4, row.height), item.title, Text, label, item.title);
                    if (!GUI.Button(row, GUIContent.none, GUIStyle.none)) continue;
                    selected = id;
                    Seek(StartFrame);
                    FitSheet();
                    ResetView();
                }
            }
            finally { GUI.EndScrollView(); }
        }

        void Header(Rect r)
        {
            EditorGUI.DrawRect(r, Panel);
            Write(new Rect(r.x + 14, 0, r.width - 270, 46), $"{Sheet.id}   {Sheet.title}", Text, heading, Sheet.title);
            if (Press(new Rect(r.xMax - 254, 10, 84, 26), Sheet.Actors == 2 ? "互换角色" : "切换角色"))
                swapped = !swapped;
            if (Press(new Rect(r.xMax - 164, 10, 72, 26), "正侧视", yaw == 0 && pitch == 0, "重置视角与缩放  F"))
                ResetView();
            if (Press(new Rect(r.xMax - 86, 10, 72, 26), "斜侧视", yaw == -36 && pitch == 14))
            {
                ResetView();
                yaw = -36;
                pitch = 14;
            }
        }

        void Transport(Rect r)
        {
            float x = r.x + 14, y = r.y + 10;
            if (Press(new Rect(x, y, 66, 28), playing ? "暂停" : "播放", true, "空格键")) TogglePlay();
            if (Press(new Rect(x + 72, y, 52, 28), "−1 帧", false, "左方向键")) Seek(frame - 1);
            if (Press(new Rect(x + 130, y, 52, 28), "+1 帧", false, "右方向键")) Seek(frame + 1);
            speed = EditorGUI.Popup(new Rect(x + 190, y + 4, 74, 22), speed, SpeedLabels);
            if (Press(new Rect(x + 272, y, 48, 28), "循环", loop)) loop = !loop;
            if (Press(new Rect(x + 326, y, 84, 28), "播放停帧", useStops, "在命中帧额外停留标注的帧数", true))
            {
                useStops = !useStops;
                held = 0;
            }
            var status = held > 0 ? $"F{frame}  停帧 +{held}" : $"F{frame} / {EndFrame}";
            Write(new Rect(x + 422, y, r.width - 444, 28), status, held > 0 ? Gold : Teal, heading);
        }

        void Timeline(Rect r)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive, r);
            float X(int f) => Mathf.Lerp(r.x, r.xMax, Mathf.InverseLerp(StartFrame, EndFrame, f));
            EditorGUI.DrawRect(r, Back);
            int step = Mathf.Max(1, Mathf.CeilToInt((EndFrame - StartFrame) * 6 / r.width));
            for (int f = StartFrame; f <= EndFrame; f += step)
                EditorGUI.DrawRect(new Rect(X(f), r.yMax - 6, 1, 6), Hover);
            int snap = -1;
            float nearest = 6;
            int nextHit = 0;
            float previousNumber = float.NegativeInfinity;
            for (int i = 0; i < Sheet.keys.Length; i++)
            {
                var key = Sheet.keys[i];
                float x = X(key.frame);
                bool hit = key.stop > 0;
                var tick = new Rect(x - (hit ? 2 : 1), r.y + 5, hit ? 4 : 2, hit ? 22 : 12);
                EditorGUI.DrawRect(tick, hit ? Gold : Sub);
                while (nextHit < Sheet.keys.Length && (nextHit <= i || Sheet.keys[nextHit].stop <= 0)) nextHit++;
                if (hit || (x - previousNumber > 36 && (nextHit >= Sheet.keys.Length || X(Sheet.keys[nextHit].frame) - x > 36)))
                {
                    Write(new Rect(x - 20, r.yMax - 1, 40, 20), $"{key.frame}", hit ? Gold : Sub, centered);
                    previousNumber = x;
                }
                float distance = Mathf.Abs(x - e.mousePosition.x);
                if (distance < nearest && !e.shift)
                {
                    nearest = distance;
                    snap = key.frame;
                }
            }
            float cursor = X(frame);
            EditorGUI.DrawRect(new Rect(cursor - 1, r.y - 3, 2, r.height + 5), Teal);
            EditorGUI.DrawRect(new Rect(cursor - 5, r.y - 3, 10, 5), Teal);

            var area = new Rect(r.x - 6, r.y - 3, r.width + 12, r.height + 23);
            EditorGUIUtility.AddCursorRect(area, MouseCursor.SlideArrow);
            if (e.type == EventType.MouseDown && e.button == 0 && area.Contains(e.mousePosition))
                GUIUtility.hotControl = id;
            if (GUIUtility.hotControl != id) return;
            if (e.type == EventType.MouseDown || e.type == EventType.MouseDrag)
            {
                float t = Mathf.InverseLerp(r.x, r.xMax, e.mousePosition.x);
                Seek(snap >= 0 ? snap : Mathf.RoundToInt(Mathf.Lerp(StartFrame, EndFrame, t)));
                e.Use();
            }
            else if (e.type == EventType.MouseUp)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }
        }

        void Notes(Rect r)
        {
            var key = LastKey();
            Write(new Rect(r.x, r.y, 74, 24), "关键姿势", Sub);
            Write(new Rect(r.x + 78, r.y, 70, 24), "当前帧", Teal);
            Write(new Rect(r.x + 139, r.y, 52, 24), "停帧", Gold);
            float x = r.x + 186;
            foreach (var mark in Sheet.keys)
            {
                if (mark.stop <= 0) continue;
                string caption = $"F{mark.frame}  +{mark.stop}";
                if (Press(new Rect(x, r.y, 72, 24), caption, mark.frame == frame, mark.label, true))
                    Seek(mark.frame);
                x += 78;
            }
            string line = $"F{key.frame}   {key.label}";
            if (!string.IsNullOrWhiteSpace(key.note)) line += "    " + key.note;
            Write(new Rect(r.x, r.y + 36, r.width, r.height - 36), line, Text, hint, line);
        }

        void OnGUI()
        {
            if (MotionSheets.All is not { Length: > 0 })
            {
                EditorGUI.HelpBox(new Rect(12, 12, position.width - 24, 52), "没有可用的动作表。", MessageType.Warning);
                return;
            }
            Styles();
            Keys();
            float w = position.width, h = position.height;
            if (w < 815 || h < 442)
            {
                Write(new Rect(0, 0, w, h), "请放宽校对窗口，或双击标签页最大化", Sub, centered);
                return;
            }
            float side = Mathf.Clamp(w * .236f, 202, 304);
            var view = new Rect(side + 6, 46, w - side - 6, h - 46 - 239);
            var controls = new Rect(view.x, h - 211, view.width, 211);
            EditorGUI.DrawRect(new Rect(0, 0, w, h), Back);
            Library(new Rect(0, 0, side, h));
            Header(new Rect(view.x, 0, view.width, 46));
            DrawScene(view);

            string actors = swapped ? "大肥鱼" : "克劳德";
            if (Sheet.Actors == 2) actors += swapped ? "    /    克劳德" : "    /    大肥鱼";
            Write(new Rect(view.x + 14, view.yMax, 160, 28), actors, Text);
            Write(new Rect(view.x + 174, view.yMax, view.width - 186, 28),
                "左拖旋转   右拖平移   滚轮缩放    ·    地面 0.25 m    ·    60 帧/秒", Sub);
            EditorGUI.DrawRect(controls, Panel);
            Transport(controls);
            Timeline(new Rect(controls.x + 25, controls.y + 52, controls.width - 50, 32));
            Notes(new Rect(controls.x + 14, controls.y + 113, controls.width - 28, 91));
        }
    }
}
