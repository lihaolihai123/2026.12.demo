using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace BookProjectionLab
{
    /// Independent stage viewer. No duel, HUD or network runner is required.
    [DisallowMultipleComponent, RequireComponent(typeof(BoundBookPreview))]
    public sealed class BookProjectionTest : MonoBehaviour
    {
        public const string ScenePath = "Assets/Scenes/BookProjectionTest.unity";

        [Serializable]
        public sealed class Stage
        {
            public string title;
            public GameObject group;
            public Transform environment;
            public Light sun;
            public Color sky, equator, ground, background;
        }

        public enum View { Film, Original, Ink }
        public Camera battle;
        public Stage[] stages;
        public int initialMap;
        [Range(640, 2560)] public int renderWidth = 1280;
        public bool autoPlay = true, startMuted;
        public Vector3 foot;

        public BoundBookPreview Player { get; private set; }
        public int CurrentMap { get; private set; }
        public View CurrentView { get; private set; }
        public bool Ready { get; private set; }
        public bool CleanView { get; private set; }
        public Texture Display => !Ready ? null : CurrentView == View.Original ? Player.CapturedView :
            CurrentView == View.Ink ? Player.InkView : Player.Output;

        string error;
        int environmentMask;
        bool loading;
        void Awake()
        {
            Player = GetComponent<BoundBookPreview>();
            if (battle) environmentMask = battle.cullingMask;
        }

        void OnEnable()
        {
            if (!battle || stages == null || stages.Length == 0)
            {
                error = "请指定取景相机和地图";
                return;
            }
            StartCoroutine(Capture(Mathf.Clamp(initialMap, 0, stages.Length - 1), V2Take.First, autoPlay, startMuted));
        }

        void OnDisable()
        {
            StopAllCoroutines();
            Ready = loading = false;
            if (Player) Player.StopShow();
            if (battle) battle.cullingMask = environmentMask;
        }

        // Only one arena is active. Keep the same edit frame when inspecting other maps.
        public void SelectMap(int index)
        {
            if (loading || index < 0 || index >= stages.Length || (Ready && index == CurrentMap)) return;
            int frame = Ready ? Player.SourceFrame : V2Take.First;
            bool play = Ready ? Player.Playing : autoPlay;
            if (CurrentView == View.Film && frame == V2Take.Last) { frame = V2Take.First; play = true; }
            StartCoroutine(Capture(index, frame, play, Ready ? Player.Muted : startMuted));
        }

        IEnumerator Capture(int index, int frame, bool play, bool muted)
        {
            loading = true;
            Ready = false;
            error = null;
            CurrentMap = index;
            Player.StopShow();
            Stage stage = stages[index];
            if (stage == null || !stage.group || !stage.sun || !stage.environment) {
                loading = false;
                error = "请检查地图的场景根节点、环境和主光源";
                yield break;
            }
            for (int i = 0; i < stages.Length; i++)
                if (stages[i]?.group) stages[i].group.SetActive(i == index);
            RenderSettings.sun = stage.sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = stage.sky;
            RenderSettings.ambientEquatorColor = stage.equator;
            RenderSettings.ambientGroundColor = stage.ground;
            battle.backgroundColor = stage.background;
            battle.aspect = 16f / 9f;
            battle.cullingMask = environmentMask;
            // Allow the active URP lights and volume to update before the two captures.
            yield return null;
            yield return null;
            try
            {
                int width = Mathf.Clamp(renderWidth / 16, 40, 160) * 16;
                Player.Begin(battle, foot, stage.environment, width, showOverlay:false, autoPlay:false);
                Player.Muted = muted;
                if (frame != V2Take.First) Player.Seek(frame);
            }
            catch (Exception ex)
            {
                error = "取景失败，请检查 Console 和 Git LFS 资源";
                Debug.LogException(ex, this);
            }
            // The film and the two reference views are already rendered to textures.
            battle.cullingMask = 0;
            yield return null;
            Ready = error == null;
            loading = false;
            if (Ready && play && CurrentView == View.Film) Player.Resume();
        }

        public void Show(View view)
        {
            if (!Ready) return;
            if (view != View.Film) Player.Pause();
            CurrentView = view;
        }
        public void Seek(int frame)
        {
            if (!Ready) return;
            Show(View.Film);
            Player.Seek(frame);
        }
        public void Step(int direction)
        {
            if (Ready) Seek(V2Take.SourceAt(V2Take.IndexOf(Player.SourceFrame) + direction));
        }
        public void Replay()
        {
            if (!Ready) return;
            Show(View.Film);
            Player.Replay();
        }
        public void TogglePlayback()
        {
            if (!Ready) return;
            Show(View.Film);
            if (Player.Playing) Player.Pause();
            else if (Player.SourceFrame == V2Take.Last) Player.Replay();
            else Player.Resume();
        }

        void Update()
        {
            if (!Ready) return;
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.hKey.wasPressedThisFrame) CleanView = !CleanView;
            if (keys.escapeKey.wasPressedThisFrame) CleanView = false;
            if (keys.spaceKey.wasPressedThisFrame) TogglePlayback();
            if (keys.leftArrowKey.wasPressedThisFrame) Step(-1);
            if (keys.rightArrowKey.wasPressedThisFrame) Step(1);
            if (keys.rKey.wasPressedThisFrame) Replay();
            if (keys.mKey.wasPressedThisFrame) Player.Muted = !Player.Muted;
            if (keys.digit1Key.wasPressedThisFrame) SelectMap(0);
            if (keys.digit2Key.wasPressedThisFrame) SelectMap(1);
            if (keys.digit3Key.wasPressedThisFrame) SelectMap(2);
        }

#if UNITY_EDITOR
        [MenuItem("Tools/恕不续写/打开折页测试场景")]
        static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }
        [MenuItem("Tools/恕不续写/打开折页测试场景", true)]
        static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;
#endif

        static readonly int[] Stops = { 1, 47, 203, 221, 268, 301, 335, 353, 382, 450 };
        static readonly string[] Chapters = { "指尖划过", "显墨", "入书", "立体折页", "闭眼", "夹击", "合拢", "合紧", "收书", "落纸" };
        static readonly string[] Views = { "演出", "原景", "墨稿" };
        static readonly Color Night = new Color32(10, 15, 24, 255);
        static readonly Color Bar = new Color32(22, 30, 43, 255);
        static readonly Color Raised = new Color32(43, 55, 72, 255);
        static readonly Color Gold = new Color32(244, 201, 134, 255);
        static readonly Color Soft = new Color32(186, 201, 221, 255);
        GUIStyle label;
        Font face;

        void OnDestroy() { if (face) Destroy(face); }

        static void Fill(Rect area, Color tint)
        {
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void Text(Rect area, string text, Color tint, int size = 15, TextAnchor align = TextAnchor.MiddleCenter)
        {
            if (label == null)
            {
                face = Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC"}, 16);
                label = new GUIStyle(GUI.skin.label) { padding = new RectOffset(), wordWrap = false };
                if (face) label.font = face;
            }
            label.fontSize = size;
            label.alignment = align;
            label.normal.textColor = tint;
            GUI.Label(area, text, label);
        }

        bool Button(Rect rect, string text, bool selected = false, int size = 15)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            Fill(rect, selected ? Gold : hover ? Raised : Bar);
            Text(rect, text, selected ? Night : hover ? Color.white : Soft, size);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        void Scrub(Rect rect)
        {
            int id = GUIUtility.GetControlID(37524, FocusType.Passive, rect);
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && rect.Contains(ev.mousePosition))
                GUIUtility.hotControl = id;
            if (GUIUtility.hotControl == id && (ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag || ev.type == EventType.MouseUp))
            {
                float t = Mathf.InverseLerp(rect.x, rect.xMax, ev.mousePosition.x);
                int frame = V2Take.SourceAt(Mathf.RoundToInt(t * (V2Take.FrameCount - 1)));
                if (Player.Playing || Player.SourceFrame != frame || CurrentView != View.Film) Seek(frame);
                if (ev.type == EventType.MouseUp) GUIUtility.hotControl = 0;
                ev.Use();
            }
            float unit = rect.width / (V2Take.FrameCount - 1);
            float pos = V2Take.IndexOf(Player.SourceFrame) * unit;
            float mid = rect.center.y;
            Fill(new Rect(rect.x, mid-2, rect.width, 4), Raised);
            Fill(new Rect(rect.x, mid-2, pos, 4), Gold);
            foreach (int f in Stops)
                Fill(new Rect(rect.x + unit*V2Take.IndexOf(f), mid-4, 1, 8), Soft);
            Fill(new Rect(rect.x+pos-3, mid-7, 6, 14), Gold);
        }

        void OnGUI()
        {
            int depth = GUI.depth;
            Matrix4x4 saved = GUI.matrix;
            GUI.depth = -3100;
            try
            {
                float scale = Mathf.Max(.1f, Mathf.Min(Screen.width / 1120f, Screen.height / 610f));
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
                float w = Screen.width / scale, h = Screen.height / scale;
                var full = new Rect(0, 0, w, h);
                Fill(full, Night);
                if (!Ready)
                {
                    Text(full, error ?? "正在采集当前地图…", Gold, 19);
                    return;
                }
                var content = CleanView ? full : new Rect(0, 54, w, h-177);
                GUI.DrawTexture(content, Display, ScaleMode.ScaleToFit, false);
                if (CleanView)
                {
                    if (GUI.Button(full, GUIContent.none, GUIStyle.none)) CleanView = false;
                    return;
                }
                Fill(new Rect(20, 17, 3, 20), Gold);
                Text(new Rect(34, 0, 110, 54), "恕不续写", Gold, 21, TextAnchor.MiddleLeft);
                Text(new Rect(145, 0, 110, 54), "折页测试", Soft, 14, TextAnchor.MiddleLeft);
                float mapWidth = Mathf.Min(146, (w-515)/stages.Length);
                for (int i=0; i<stages.Length; i++)
                {
                    var rect = new Rect(238+i*mapWidth, 10, mapWidth-6, 34);
                    if (Button(rect, $"{i+1}   {stages[i]?.title}", i == CurrentMap))
                    {
                        SelectMap(i);
                        return;
                    }
                }
                for (int i=0; i<Views.Length; i++)
                    if (Button(new Rect(w-269+i*84,10,79,34),Views[i],(int)CurrentView == i)) Show((View)i);

                float y = h - 122;
                Scrub(new Rect(21, y, w-42, 24));
                int frame = Player.SourceFrame;
                float slot = (w-34)/Stops.Length;
                for (int i=0; i<Stops.Length; i++)
                {
                    bool here = frame>=Stops[i] && (i == Stops.Length-1 || frame<Stops[i+1]);
                    var rect = new Rect(20+i*slot,y+28,slot-6,31);
                    if (Button(rect, Chapters[i], here, 14)) Seek(Stops[i]);
                }
                y = h-49;
                if (Button(new Rect(20,y,106,34),Player.Playing ? "暂停  Space" : "播放  Space",true,14)) TogglePlayback();
                if (Button(new Rect(132,y,80,34),"重播  R",false,14)) Replay();
                if (Button(new Rect(218,y,80,34),"上一帧",false,14)) Step(-1);
                if (Button(new Rect(304,y,80,34),"下一帧",false,14)) Step(1);
                int index = V2Take.IndexOf(Player.SourceFrame);
                Text(new Rect(395,y,325,34), $"F{Player.SourceFrame:000}   ·   第 {index+1} / {V2Take.FrameCount} 帧    {index/(float)V2Take.Rate:0.00} s", Gold, 15);
                if (Button(new Rect(w-340,y,86,34),"循环",Player.loop,14)) Player.loop = !Player.loop;
                if (Button(new Rect(w-248,y,108,34),Player.Muted ? "开声音  M" : "静音  M",false,14)) Player.Muted = !Player.Muted;
                if (Button(new Rect(w-134,y,114,34),"净画面  H",false,14)) CleanView = true;
            }
            finally
            {
                GUI.matrix = saved;
                GUI.depth = depth;
            }
        }
    }
}
