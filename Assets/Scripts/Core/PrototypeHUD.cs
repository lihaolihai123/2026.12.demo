using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ArenaDemo
{
    // 独立的联调界面，正式 HUD 接入时整体移除即可。
    public sealed class PrototypeHUD : MonoBehaviour
    {
        [Min(1)] public int maxHealth = 100;
        [Min(1)] public int testDamage = 10;
        public GameManager game;
        public Camera battleCamera;
        public int DummyHealth { get; private set; }
        Text count;
        RectTransform fill;
        Font font;

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = battleCamera;
            canvas.planeDistance = 1f;
            var scale = gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1600, 900);
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Bar(false, "PLAYER   01", "#38E2FF");
            Bar(true, "DUMMY   02", "#FF8351");
            var title = Panel(transform, "Mode", .5f, 1, 0, -54, 204, 54, "#101E30");
            Label(title, "T R A I N I N G", 20, TextAnchor.MiddleCenter);
            var keys = Panel(transform, "Controls", .5f, 0, 0, 39, 502, 44, "#101E30");
            Label(keys, "W A S D    MOVE       /       K    TEST HP       /       R    RESET", 16, TextAnchor.MiddleCenter);
            ResetHealth();
        }

        void OnEnable() => game.onRoundReset.AddListener(ResetHealth);
        void OnDisable() => game.onRoundReset.RemoveListener(ResetHealth);

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.kKey.wasPressedThisFrame && !keyboard.rKey.wasPressedThisFrame)
                SetHealth(DummyHealth - testDamage);
        }

        public void ResetHealth() => SetHealth(maxHealth);

        void SetHealth(int value)
        {
            DummyHealth = Mathf.Clamp(value, 0, maxHealth);
            count.text = DummyHealth.ToString();
            fill.sizeDelta = new Vector2(596f * DummyHealth / maxHealth, 12f);
        }

        void Bar(bool right, string name, string color)
        {
            var panel = Panel(transform, name, .5f, 1, right ? 430 : -430, -54, 620, 54, "#101E30");
            var bar = Panel(panel, "Health", .5f, .5f, 0, -11, 596, 12, "#3C5062");
            var line = Panel(bar, "Value", right ? 1 : 0, .5f, 0, 0, 596, 12, color);
            line.pivot = new Vector2(right ? 1 : 0, .5f);
            Label(panel, name, 18, right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
            var hp = Label(panel, maxHealth.ToString(), 20, right ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            if (right) { count = hp; fill = line; }
        }

        static RectTransform Panel(Transform parent, string name, float ax, float ay, float x, float y,
                                   float w, float h, string hex)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(ax, ay);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            ColorUtility.TryParseHtmlString(hex, out var color);
            image.color = color;
            return rect;
        }

        Text Label(RectTransform parent, string caption, int size, TextAnchor alignment)
        {
            var label = new GameObject(caption, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            var rect = label.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(12, alignment == TextAnchor.MiddleCenter ? 0 : 16);
            rect.offsetMax = new Vector2(-12, 0);
            label.font = font;
            label.fontStyle = FontStyle.Bold;
            label.fontSize = size;
            label.alignment = alignment;
            label.text = caption;
            return label;
        }
    }
}
