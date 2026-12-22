using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using Object = UnityEngine.Object;

namespace Cd.Duel
{
    // Reference art and hit targets share one 16:9 canvas, including in windowed builds.
    internal sealed class MenuCanvas : IDisposable
    {
        public static readonly Color Ink = Hex("08172C"), Panel = Hex("102844"), Ivory = Hex("FFF0CE"),
            Gold = Hex("F4CD82"), Soft = Hex("BAD2E9"), Cyan = Hex("89F1F7"), Coral = Hex("FFC097");
        public static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out Color c); return c; }
        public static Color Alpha(Color c, float a) { c.a = a; return c; }
        readonly RectTransform board;
        readonly GameObject cover;
        readonly Font display, sans;
        readonly Texture2D gilt, steel, vertical, horizontal, medallion;
        readonly List<GameObject> layers = new();
        public MenuCanvas(Transform parent)
        {
            var c = new GameObject("Adventure UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            c.transform.SetParent(parent, false);
            var cv = c.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 200;
            var scaler = c.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var bg = new GameObject("Letterbox", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)bg.transform; rect.SetParent(c.transform, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.sizeDelta = Vector2.zero;
            bg.GetComponent<Image>().color = Ink; cover = bg;
            board = new GameObject("Layout", typeof(RectTransform)).GetComponent<RectTransform>();
            board.SetParent(c.transform, false); board.sizeDelta = new Vector2(1280, 720);
            if (!EventSystem.current)
            {
                var events = new GameObject("Menu Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(parent, false); events.GetComponent<EventSystem>().sendNavigationEvents = false;
            }
            display = Font.CreateDynamicFontFromOSFont(new[] { "STZhongsong", "SimSun", "Microsoft YaHei", "Noto Serif CJK SC", "Arial" }, 40);
            sans = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 24);
            gilt = Ramp(false, Hex("FFE4A2"), Hex("E6B461"), Hex("FFE5A4"), Hex("FFF6D6"));
            steel = Ramp(false, Hex("213F5D"), Hex("102747"), Hex("183657"), Hex("284B6E"));
            vertical = Ramp(false, Color.white, Color.clear);
            horizontal = Ramp(true, Color.white, Color.clear);
            medallion = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
            {
                float r = new Vector2(x - 127.5f, y - 127.5f).magnitude;
                medallion.SetPixel(x, y, r > 127 ? Color.clear : r > 124 || r > 114 && r < 116 ? Gold : Color.Lerp(Panel, Ink, r / 127));
            }
            medallion.Apply(false, true);
        }
        static Texture2D Ramp(bool alongX, params Color[] stops)
        {
            var t = new Texture2D(alongX ? 128 : 1, alongX ? 1 : 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 128; i++)
            {
                float u = i / 127f * (stops.Length - 1);
                int s = Mathf.Min((int)u, stops.Length - 2);
                t.SetPixel(alongX ? i : 0, alongX ? 0 : i, Color.Lerp(stops[s], stops[s + 1], u - s));
            }
            t.Apply(false, true); return t;
        }
        public void Clear(bool full)
        {
            foreach (var layer in layers) { layer.SetActive(false); Object.Destroy(layer); }
            layers.Clear(); cover.SetActive(full);
        }
        RectTransform Rect(string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            layers.Add(go);
            var t = (RectTransform)go.transform; t.SetParent(board, false);
            t.anchorMin = t.anchorMax = t.pivot = new Vector2(0, 1); t.anchoredPosition = new Vector2(x, -y);
            t.sizeDelta = new Vector2(w, h); return t;
        }
        public RawImage Art(Texture texture, float x, float y, float w, float h, float u = 0, float v = 0, float du = 1, float dv = 1)
        {
            var image = Rect(texture ? texture.name : "Panel", x, y, w, h).gameObject.AddComponent<RawImage>();
            image.texture = texture; image.raycastTarget = false;
            image.uvRect = new Rect(u, 1 - v - dv, du, dv); return image;
        }
        public RawImage Fill(float x, float y, float w, float h, Color color)
        {
            var image = Art(null, x, y, w, h); image.color = color; return image;
        }
        public void Fade(float x, float y, float w, float h, Color color, bool sideways = false)
        { Art(sideways ? horizontal : vertical, x, y, w, h).color = color; }
        public Text Label(string s, float x, float y, float w, float h, int size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, bool title = false)
        {
            var l = Rect(s.Length > 32 ? "Text" : s, x, y, w, h).gameObject.AddComponent<Text>();
            l.raycastTarget = false; l.font = (title ? display : sans) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            l.fontSize = size; l.alignment = align; l.color = color; l.supportRichText = false;
            l.resizeTextForBestFit = true; l.resizeTextMinSize = Math.Min(12, size); l.resizeTextMaxSize = size;
            l.fontStyle = title ? FontStyle.Bold : FontStyle.Normal;
            l.horizontalOverflow = HorizontalWrapMode.Wrap; l.verticalOverflow = VerticalWrapMode.Truncate; l.text = s;
            return l;
        }
        public void Frame(float x, float y, float w, float h, Color c, int s = 1)
        {
            Fill(x, y, w, s, c); Fill(x, y + h - s, w, s, c); Fill(x, y, s, h, c); Fill(x + w - s, y, s, h, c);
        }
        public void Vs(float x, float y, float size)
        {
            Art(medallion, x - size / 2, y - size / 2, size, size);
            Label("VS", x - size / 2, y - size / 2, size, size, (int)(size * .47f), Gold, TextAnchor.MiddleCenter, true).fontStyle = FontStyle.BoldAndItalic;
        }
        public void Hit(string name, float x, float y, float w, float h, Action click)
        {
            var shade = Fill(x, y, w, h, Color.white); shade.name = name; shade.raycastTarget = true;
            var b = shade.gameObject.AddComponent<Button>(); b.targetGraphic = shade; b.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = b.colors; colors.normalColor = colors.selectedColor = Color.clear;
            colors.highlightedColor = Alpha(Gold, .18f); colors.pressedColor = Alpha(Gold, .32f); colors.fadeDuration = 0;
            b.colors = colors; b.onClick.AddListener(() => click());
        }
        public void Button(string s, float x, float y, float w, float h, Action click, bool primary = false, int size = 23)
        {
            Art(primary ? gilt : steel, x, y, w, h);
            Frame(x, y, w, h, primary ? Gold : Hex("BCA478"), 2);
            Frame(x + 4, y + 4, w - 8, h - 8, primary ? Hex("FFF1BD") : Alpha(Soft, .28f));
            if (size > 1) Label(s, x + 6, y, w - 12, h, size, primary ? Hex("2D2234") : Ivory, TextAnchor.MiddleCenter, true);
            if (click != null) Hit(s, x, y, w, h, click);
        }
        public void Header(string title, string subtitle, string info)
        {
            Fill(0, 0, 1280, 82, Panel); Fill(0, 81, 1280, 2, Gold); Fill(26, 75, 1228, 1, Alpha(Gold, .4f));
            Label("✦", 29, 9, 41, 60, 32, Gold);
            Label(title, 78, 4, 318, 67, 39, Ivory, TextAnchor.MiddleLeft, true);
            int dx = 88 + title.Length * 43;
            Label(subtitle, dx, 9, 330, 61, 20, Soft, TextAnchor.MiddleLeft, true).fontStyle = FontStyle.Italic;
            Label(info, 665, 9, 572, 61, 20, Ivory, TextAnchor.MiddleRight);
        }
        public void Footer(string info, Action back, string name = "返回")
        {
            Fill(0, 662, 1280, 58, Panel); Fill(0, 662, 1280, 2, Gold);
            Label(info, 32, 667, 975, 47, 19, Soft, TextAnchor.MiddleLeft);
            if (back != null) Button("Esc   " + name, 1055, 671, 190, 39, back, false, 18);
        }
        public void Dispose()
        {
            foreach (Object o in new Object[] { display, sans, steel, gilt, vertical, horizontal, medallion }) if (o) Object.Destroy(o);
        }
    }
}
