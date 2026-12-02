// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem.UI;
#endif

namespace Lumina.LevelsUI
{
    /// <summary>在 1920×1080 的安全画框内排版；提供圆角磨砂玻璃面板、发光描边、清晰中文字体与微动效。</summary>
    public static class RuntimeUIBuilder
    {
        public static readonly Color Ink = new Color32(5, 8, 18, 255);
        public static readonly Color Surface = new Color32(11, 18, 36, 236);
        public static readonly Color Card = new Color32(19, 30, 56, 244);
        public static readonly Color Line = new Color32(52, 74, 112, 255);
        public static readonly Color White = new Color32(244, 247, 252, 255);
        public static readonly Color Muted = new Color32(162, 180, 208, 255);
        public static readonly Color Cyan = new Color32(92, 238, 232, 255);
        public static readonly Color Gold = new Color32(232, 192, 122, 255);
        public static readonly Color Violet = new Color32(167, 139, 250, 255);
        public static readonly Color Amber = new Color32(255, 200, 96, 255);
        public static readonly Color Crimson = new Color32(255, 82, 110, 255);
        public static readonly Color Emerald = new Color32(74, 242, 162, 255);

        private static Font font;
        private static Sprite roundedSprite;
        private static Sprite borderSprite;
        private static Sprite dotSprite;

        /// <summary>优先选用清晰现代中文字体，再回退至 Unity 内置 LegacyRuntime/Arial，确保中英文与数学符号锐利。</summary>
        public static Font GetDefaultFont()
        {
            if (font) return font;
            var preferred = new[] {
                "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC",
                "Source Han Sans SC", "WenQuanYi Micro Hei", "SimHei", "Arial Unicode MS"
            };
            try
            {
                var installed = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
                foreach (string name in preferred)
                {
                    if (!installed.Contains(name)) continue;
                    var candidate = Font.CreateDynamicFontFromOSFont(name, 26);
                    if (SupportsChinese(candidate)) return font = candidate;
                    if (candidate) UnityEngine.Object.Destroy(candidate);
                }
            }
            catch { /* 某些无头测试环境可能无 OS 字体枚举，继续回退内置字体 */ }

            Font fallback = BuiltinFont("LegacyRuntime.ttf");
            if (!fallback) fallback = BuiltinFont("Arial.ttf");
            if (!fallback) fallback = Font.CreateDynamicFontFromOSFont("Arial", 24);
            return font = fallback;
        }

        private static Font BuiltinFont(string name)
        {
            try { return Resources.GetBuiltinResource<Font>(name); }
            catch (ArgumentException) { return null; }
        }

        private static bool SupportsChinese(Font candidate) =>
            candidate && candidate.HasCharacter('光') && candidate.HasCharacter('镜');

        /// <summary>程序化生成抗锯齿 9-Slice 圆角矩形贴图，彻底消除硬直角面板感。</summary>
        public static Sprite RoundedSprite()
        {
            if (roundedSprite) return roundedSprite;
            const int size = 64, radius = 14;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) {
                name = "UI_RoundedRect", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float alpha = Mathf.Clamp01(0.5f - d);
                    // 顶部极淡高光渐变增强玻璃质感
                    float topSheen = Mathf.Lerp(0.95f, 1.0f, (float)y / (size - 1));
                    byte c = (byte)Mathf.RoundToInt(255f * topSheen);
                    pixels[y * size + x] = new Color32(c, c, c, (byte)Mathf.RoundToInt(255f * alpha));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            return roundedSprite;
        }

        /// <summary>程序化生成抗锯齿 9-Slice 圆角细发光边框贴图。</summary>
        public static Sprite BorderSprite()
        {
            if (borderSprite) return borderSprite;
            const int size = 64, radius = 14;
            const float thickness = 2.0f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) {
                name = "UI_RoundedBorder", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float outer = Mathf.Clamp01(0.5f - d);
                    float inner = Mathf.Clamp01(0.5f - (d + thickness));
                    float alpha = Mathf.Clamp01(outer - inner);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * alpha));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            borderSprite = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            return borderSprite;
        }

        /// <summary>程序化发光圆点精灵，用于目标清单色彩指示灯。</summary>
        public static Sprite DotSprite()
        {
            if (dotSprite) return dotSprite;
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) {
                name = "UI_GlowDot", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) * 2f / size - 1f;
                    float ny = (y + 0.5f) * 2f / size - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float core = Mathf.Clamp01((0.68f - r) * 8f);
                    float halo = Mathf.Exp(-3.8f * r * r) * 0.55f;
                    float a = Mathf.Clamp01(Mathf.Max(core, halo) * Mathf.Clamp01((1f - r) * 4f));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * a));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            dotSprite = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100f);
            return dotSprite;
        }

        public static Canvas CreateCanvas(Transform owner, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(owner, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            EnsureEvents(owner);
            var frame = Rect(go.transform, "Safe frame", 0, 0, 1920, 1080);
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.one * .5f;
            frame.anchoredPosition = Vector2.zero;
            return canvas;
        }

        public static RectTransform Frame(Canvas canvas) => (RectTransform)canvas.transform.Find("Safe frame");

        private static void EnsureEvents(Transform owner)
        {
            var existing = EventSystem.current ? EventSystem.current : UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (existing) return;
            var events = new GameObject("UI EventSystem", typeof(EventSystem));
            events.transform.SetParent(owner, false);
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            events.AddComponent<InputSystemUIInputModule>();
#else
            events.AddComponent<StandaloneInputModule>();
#endif
        }

        /// <summary>在本帧指针位置直接命中 uGUI，与各输入模块的 Update 执行顺序无关。</summary>
        public static bool PointerOverUI(Vector2 screen)
        {
            var system = EventSystem.current;
            if (!system) return false;
            var probe = system.GetComponent<UIRaycastProbe>();
            if (!probe) probe = system.gameObject.AddComponent<UIRaycastProbe>();
            return probe.Blocks(system, screen);
        }

        public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color, bool blocks = true)
        {
            var r = Rect(parent, name, x, y, w, h);
            var image = r.gameObject.AddComponent<Image>();
            bool useRounded = w >= 28f && h >= 28f;
            if (useRounded)
            {
                image.sprite = RoundedSprite();
                image.type = Image.Type.Sliced;
            }
            image.color = color;
            image.raycastTarget = blocks;
            return r;
        }

        /// <summary>在圆角容器上叠加精致细描边（不影响点击）。</summary>
        public static Image AddBorder(RectTransform parent, Color color)
        {
            var border = Rect(parent, "Border", 0, 0, 0, 0);
            border.anchorMin = Vector2.zero;
            border.anchorMax = Vector2.one;
            border.offsetMin = Vector2.zero;
            border.offsetMax = Vector2.zero;
            var img = border.gameObject.AddComponent<Image>();
            img.sprite = BorderSprite();
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>创建带圆角与微光描边的磨砂玻璃卡片。</summary>
        public static RectTransform GlassPanel(Transform parent, string name, float x, float y, float w, float h,
            Color? fill = null, Color? border = null, bool blocks = true)
        {
            var panel = Box(parent, name, x, y, w, h, fill ?? Surface, blocks);
            AddBorder(panel, border ?? new Color(Line.r, Line.g, Line.b, 0.78f));
            return panel;
        }

        public static RectTransform Backdrop(Canvas canvas, string name, Color color)
        {
            var r = Rect(canvas.transform, name, 0, 0, 0, 0);
            var image = r.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        internal static RectTransform Modal(Canvas canvas, string name, float w, float h)
        {
            var dim = Backdrop(canvas, name, new Color(.01f, .016f, .044f, .86f));
            dim.gameObject.AddComponent<ModalFocusScope>().Enter(Frame(canvas));
            var panel = GlassPanel(dim, "Dialog", 0, 0, w, h, Surface, new Color(Gold.r, Gold.g, Gold.b, 0.55f), true);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one * .5f;
            panel.anchoredPosition = Vector2.zero;
            Box(panel, "Accent", 32, 0, 156, 4, Gold, false);
            return panel;
        }

        public static Text Label(Transform parent, string text, float x, float y, float w, float h, int size,
            Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false, bool shadow = false)
        {
            var label = Rect(parent, "Text", x, y, w, h).gameObject.AddComponent<Text>();
            label.font = GetDefaultFont();
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.color = color;
            label.text = text;
            label.alignment = align;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            if (shadow)
            {
                var sh = label.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
                sh.effectDistance = new Vector2(0f, -2f);
            }
            return label;
        }

        internal static Button Clickable(RectTransform surface, UnityAction action, bool primary = false)
        {
            var image = surface.GetComponent<Image>();
            image.color = Color.white;
            var button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var palette = button.colors;
            palette.normalColor = primary ? Gold : Card;
            palette.highlightedColor = primary ? Color.Lerp(Gold, Color.white, .26f) : new Color32(34, 52, 92, 255);
            palette.selectedColor = palette.highlightedColor;
            palette.pressedColor = primary ? Color.Lerp(Gold, Ink, .20f) : new Color32(25, 39, 72, 255);
            palette.disabledColor = new Color32(16, 24, 42, 190);
            palette.fadeDuration = .08f;
            button.colors = palette;
            button.onClick.AddListener(action);
            var borderColor = primary ? new Color(1f, 0.96f, 0.84f, 0.55f) : new Color(Gold.r, Gold.g, Gold.b, 0.30f);
            AddBorder(surface, borderColor);
            surface.gameObject.AddComponent<UIButtonPolish>();
            return button;
        }

        public static Button ActionButton(Transform parent, string text, float x, float y, float w, float h,
            UnityAction click, bool primary = false, string displayCaption = null)
        {
            var r = Box(parent, text, x, y, w, h, Color.white);
            var button = Clickable(r, click, primary);
            Label(r, displayCaption ?? text, 8, 0, w - 16, h, 23, primary ? Ink : White, TextAnchor.MiddleCenter, primary);
            return button;
        }

        internal static void ReplaceCaption(Button button, string value) => button.GetComponentInChildren<Text>().text = value;

        internal static void Remove(GameObject go)
        {
            if (!go) return;
            go.SetActive(false);
            UnityEngine.Object.Destroy(go);
        }
    }

    /// <summary>轻量化悬停与按压平滑微缩放动效，使用 unscaledDeltaTime 兼容暂停状态。</summary>
    internal sealed class UIButtonPolish : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private Button button;
        private bool hovered, pressed;
        private float current = 1f;

        private void Awake() => button = GetComponent<Button>();
        public void OnPointerEnter(PointerEventData e) => hovered = true;
        public void OnPointerExit(PointerEventData e) { hovered = false; pressed = false; }
        public void OnPointerDown(PointerEventData e) => pressed = true;
        public void OnPointerUp(PointerEventData e) => pressed = false;

        private void OnDisable()
        {
            hovered = pressed = false;
            current = 1f;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            bool active = !button || button.IsInteractable();
            float target = !active ? 1f : pressed ? 0.975f : hovered ? 1.022f : 1f;
            if (Mathf.Approximately(current, target)) return;
            current = Mathf.MoveTowards(current, target, Time.unscaledDeltaTime * 0.25f);
            transform.localScale = new Vector3(current, current, 1f);
        }
    }

    /// <summary>打开对话框时暂停下层控件的导航与提交，关闭时恢复对应画面的焦点。</summary>
    internal sealed class ModalFocusScope : MonoBehaviour
    {
        private CanvasGroup background;
        private bool wasInteractable;
        private GameObject previousFocus;
        internal void Enter(RectTransform frame)
        {
            background = frame.GetComponent<CanvasGroup>();
            if (!background) background = frame.gameObject.AddComponent<CanvasGroup>();
            wasInteractable = background.interactable;
            background.interactable = false;
            if (EventSystem.current)
            {
                previousFocus = EventSystem.current.currentSelectedGameObject;
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
        private void LateUpdate()
        {
            var events = EventSystem.current;
            if (!events) return;
            var selected = events.currentSelectedGameObject;
            if (selected && selected.transform.IsChildOf(transform)) return;
            foreach (var control in GetComponentsInChildren<Selectable>())
                if (control.IsInteractable()) { control.Select(); break; }
        }
        private void OnDisable()
        {
            if (!background) return;
            background.interactable = wasInteractable;
            var events = EventSystem.current;
            if (events && !events.alreadySelecting)
            {
                bool valid = previousFocus && previousFocus.activeInHierarchy;
                events.SetSelectedGameObject(valid ? previousFocus : null);
            }
            background = null;
            previousFocus = null;
        }
    }

    /// <summary>重用 EventSystem 的指针命中缓冲区；仅界面图元阻止光学元件拾取。</summary>
    internal sealed class UIRaycastProbe : MonoBehaviour
    {
        private PointerEventData pointer;
        private readonly List<RaycastResult> results = new List<RaycastResult>();
        internal bool Blocks(EventSystem system, Vector2 screen)
        {
            if (pointer == null) pointer = new PointerEventData(system);
            pointer.Reset(); pointer.position = screen;
            system.RaycastAll(pointer, results);
            for (int i = 0; i < results.Count; i++)
                if (results[i].module is GraphicRaycaster) return true;
            return false;
        }
    }
}
