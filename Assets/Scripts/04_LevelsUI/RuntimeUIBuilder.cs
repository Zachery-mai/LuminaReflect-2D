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
    /// <summary>在 1920×1080 的安全画框内排版；所有坐标相对父矩形左上角，单位为参考像素。</summary>
    public static class RuntimeUIBuilder
    {
        public static readonly Color Ink = new Color32(8,16,29,255);
        public static readonly Color Surface = new Color32(16,31,47,249);
        public static readonly Color Card = new Color32(24,43,60,255);
        public static readonly Color Line = new Color32(55,80,95,255);
        public static readonly Color White = new Color32(237,247,244,255);
        public static readonly Color Muted = new Color32(160,185,196,255);
        public static readonly Color Cyan = new Color32(113,244,215,255);
        public static readonly Color Amber = new Color32(255,204,124,255);
        private static Font font;

        /// <summary>依次尝试 Unity 内置字体和系统 Arial；缺少汉字时选用系统中文字体。</summary>
        public static Font GetDefaultFont()
        {
            if (font) return font;
            Font fallback = BuiltinFont("LegacyRuntime.ttf");
            if (!fallback) fallback = BuiltinFont("Arial.ttf");
            if (!fallback) fallback = Font.CreateDynamicFontFromOSFont("Arial",24);
            if (SupportsChinese(fallback)) return font = fallback;
            var preferred = new[] { "Microsoft YaHei", "Microsoft YaHei UI", "PingFang SC", "Noto Sans CJK SC",
                "Noto Sans CJK JP", "Source Han Sans SC", "WenQuanYi Micro Hei", "SimHei", "Arial Unicode MS" };
            var installed = new HashSet<string>(Font.GetOSInstalledFontNames(),StringComparer.OrdinalIgnoreCase);
            foreach (string name in preferred)
            {
                if (!installed.Contains(name)) continue;
                var candidate = Font.CreateDynamicFontFromOSFont(name,24);
                if (SupportsChinese(candidate)) return font = candidate;
                if (candidate) UnityEngine.Object.Destroy(candidate);
            }
            // Android 的系统字体按字形回退，有些版本不把 CJK 家族列入字体名称列表。
            return font = fallback;
        }
        private static Font BuiltinFont(string name)
        {
            try { return Resources.GetBuiltinResource<Font>(name); }
            catch (ArgumentException) { return null; }
        }
        private static bool SupportsChinese(Font candidate) => candidate && candidate.HasCharacter('光') && candidate.HasCharacter('镜');

        public static Canvas CreateCanvas(Transform owner,string name)
        {
            var go = new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            go.transform.SetParent(owner,false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            EnsureEvents(owner);
            var frame = Rect(go.transform,"Safe frame",0,0,1920,1080);
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.one*.5f;
            frame.anchoredPosition = Vector2.zero;
            return canvas;
        }
        public static RectTransform Frame(Canvas canvas) => (RectTransform)canvas.transform.Find("Safe frame");

        private static void EnsureEvents(Transform owner)
        {
            var existing = EventSystem.current ? EventSystem.current : UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (existing) return;
            var events = new GameObject("UI EventSystem",typeof(EventSystem));
            events.transform.SetParent(owner,false);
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
            return probe.Blocks(system,screen);
        }
        public static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
        {
            var r = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x,-y);
            r.sizeDelta = new Vector2(w,h);
            return r;
        }
        public static RectTransform Box(Transform parent,string name,float x,float y,float w,float h,Color color,bool blocks=true)
        {
            var r = Rect(parent,name,x,y,w,h);
            var image = r.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = blocks;
            return r;
        }
        public static RectTransform Backdrop(Canvas canvas,string name,Color color)
        {
            var r = Box(canvas.transform,name,0,0,0,0,color);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }
        internal static RectTransform Modal(Canvas canvas,string name,float w,float h)
        {
            var dim = Backdrop(canvas,name,new Color(.01f,.026f,.06f,.88f));
            dim.gameObject.AddComponent<ModalFocusScope>().Enter(Frame(canvas));
            var panel = Box(dim,"Dialog",0,0,w,h,Surface);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one*.5f;
            panel.anchoredPosition = Vector2.zero;
            Box(panel,"Accent",0,0,100,4,Cyan,false);
            return panel;
        }
        public static Text Label(Transform parent,string text,float x,float y,float w,float h,int size,
            Color color,TextAnchor align=TextAnchor.MiddleLeft,bool bold=false)
        {
            var label = Rect(parent,"Text",x,y,w,h).gameObject.AddComponent<Text>();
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
            return label;
        }
        internal static Button Clickable(RectTransform surface,UnityAction action,bool primary=false)
        {
            var image = surface.GetComponent<Image>();
            image.color = Color.white;
            var button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var palette = button.colors;
            palette.normalColor = primary ? Cyan : Card;
            palette.highlightedColor = primary ? Color.Lerp(Cyan,Color.white,.26f) : new Color32(37,66,83,255);
            palette.selectedColor = palette.highlightedColor;
            palette.pressedColor = primary ? Color.Lerp(Cyan,Ink,.20f) : Line;
            palette.disabledColor = new Color32(21,32,44,255);
            palette.fadeDuration = .08f;
            button.colors = palette;
            button.onClick.AddListener(action);
            return button;
        }
        public static Button ActionButton(Transform parent,string text,float x,float y,float w,float h,UnityAction click,bool primary=false)
        {
            var r = Box(parent,text,x,y,w,h,Color.white);
            var button = Clickable(r,click,primary);
            Label(r,text,5,0,w-10,h,24,primary ? Ink : White,TextAnchor.MiddleCenter,primary);
            return button;
        }
        internal static void ReplaceCaption(Button button,string value) => button.GetComponentInChildren<Text>().text = value;
        internal static void Remove(GameObject go)
        {
            if (!go) return;
            go.SetActive(false);
            UnityEngine.Object.Destroy(go);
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
            background=frame.GetComponent<CanvasGroup>();
            if (!background) background=frame.gameObject.AddComponent<CanvasGroup>();
            wasInteractable=background.interactable;
            background.interactable=false;
            if (EventSystem.current)
            {
                previousFocus=EventSystem.current.currentSelectedGameObject;
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
        private void LateUpdate()
        {
            var events=EventSystem.current;
            if (!events) return;
            var selected=events.currentSelectedGameObject;
            if (selected && selected.transform.IsChildOf(transform)) return;
            foreach (var control in GetComponentsInChildren<Selectable>())
                if (control.IsInteractable()) { control.Select(); break; }
        }
        private void OnDisable()
        {
            if (!background) return;
            background.interactable=wasInteractable;
            var events=EventSystem.current;
            if (events && !events.alreadySelecting)
            {
                bool valid=previousFocus && previousFocus.activeInHierarchy;
                events.SetSelectedGameObject(valid ? previousFocus : null);
            }
            background=null;
            previousFocus=null;
        }
    }

    /// <summary>重用 EventSystem 的指针命中缓冲区；仅界面图元阻止光学元件拾取。</summary>
    internal sealed class UIRaycastProbe : MonoBehaviour
    {
        private PointerEventData pointer;
        private readonly List<RaycastResult> results = new List<RaycastResult>();
        internal bool Blocks(EventSystem system,Vector2 screen)
        {
            if (pointer == null) pointer = new PointerEventData(system);
            pointer.Reset(); pointer.position = screen;
            system.RaycastAll(pointer,results);
            for (int i=0;i<results.Count;i++)
                if (results[i].module is GraphicRaycaster) return true;
            return false;
        }
    }
}
