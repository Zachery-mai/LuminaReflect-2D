// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>主菜单与设置。动态实时光学台动画、星级收集总览、快捷设置与章节选择。</summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuUI : MonoBehaviour
    {
        private Canvas canvas;
        private RectTransform home, settings;
        private LevelSelectUI select;
        private GameFlowManager flow;
        private Button play;
        private Text playSubtitle;
        private Text progress, starSummary;
        private RectTransform progressFill;
        private readonly InputAdapter keys = new InputAdapter();

        private void OnEnable()
        {
            if (!canvas) return;
            canvas.gameObject.SetActive(true);
            if (home.gameObject.activeSelf) ShowHome(); else ShowSelection();
        }
        private void OnDisable()
        {
            CloseSettings();
            if (canvas) canvas.gameObject.SetActive(false);
        }
        private void OnDestroy()
        {
            if (canvas) Remove(canvas.gameObject);
        }

        private void Start()
        {
            flow = GameFlowManager.Instance;
            canvas = CreateCanvas(transform, "Main menu canvas");
            Backdrop(canvas, "Backdrop", Ink).SetAsFirstSibling();
            var frame = Frame(canvas);
            home = Rect(frame, "Home", 0, 0, 1920, 1080);

            Box(home, "Header rule", 88, 124, 1744, 2, new Color(Gold.r, Gold.g, Gold.b, 0.28f), false);
            Box(home, "Optical mark", 90, 56, 6, 34, Gold, false);
            Label(home, "LUMINA REFLECT  2D", 114, 34, 460, 74, 28, White, TextAnchor.MiddleLeft, true, true);
            var badge = GlassPanel(home, "Course badge", 448, 48, 356, 46, new Color32(18, 28, 52, 224), new Color(Gold.r, Gold.g, Gold.b, 0.42f), false);
            Label(badge, "✦ 星穹天文台 · 计算机图形学项目", 14, 0, 328, 46, 19, Gold, TextAnchor.MiddleCenter);
            ActionButton(home, "关卡选择", 1254, 40, 214, 56, ShowSelection, false, "❖ 12关选关");
            ActionButton(home, "设置", 1486, 40, 158, 56, OpenSettings, false, "⚙ 设置");
            ActionButton(home, "退出", 1662, 40, 166, 56, Application.Quit, false, "✕ 退出");

            var subtitlePill = GlassPanel(home, "Subtitle pill", 98, 164, 356, 40, new Color32(20, 28, 54, 224), new Color(Gold.r, Gold.g, Gold.b, 0.48f), false);
            Label(subtitlePill, "✦ ASTRAL OPTICS · 二维光学解谜", 12, 0, 332, 40, 18, Gold, TextAnchor.MiddleCenter, true);
            Label(home, "光迹解谜", 92, 212, 700, 134, 102, White, TextAnchor.MiddleLeft, true, true);
            Box(home, "Title glow bar", 102, 354, 196, 4, Gold, false);
            Label(home, "探索六大并列光学玩法：从入门教学、经典战役，到虫洞黑洞秘境、无尽挑战、创作工坊与算法实验。", 102, 372, 680, 68, 21, Muted);

            // 六大模式统一对称 2×3 并列卡片矩阵（同等视觉层级，直观清晰）
            const float cw = 322f, ch = 128f, gx = 20f, gy = 18f, mx = 98f, my = 462f;
            ModeCard(home, "新手训练营", "01 · 启蒙", "新手训练营", "3 关交互实操入门教学", mx, my, cw, ch, Emerald, () => flow.OpenTutorial(1));
            play = ModeCard(home, "开始游戏", "02 · 战役", "基础模式", "12 关递进光学解谜", mx + cw + gx, my, cw, ch, Gold, flow.ContinueGame, out playSubtitle);
            ModeCard(home, "星穹秘境", "03 · 秘境", "星穹秘境", "12 关高难 · 黑洞/色散/增能", mx, my + ch + gy, cw, ch, Violet, () => flow.OpenAstral(1));
            ModeCard(home, "无尽挑战", "04 · 挑战", "无尽挑战", "程序化无限随机谜题", mx + cw + gx, my + ch + gy, cw, ch, Cyan, () => flow.OpenEndless(false));
            ModeCard(home, "关卡编辑器", "05 · 创作", "关卡编辑器", "自由造关 · 试玩 · 导出", mx, my + (ch + gy) * 2f, cw, ch, Amber, flow.OpenEditor);
            ModeCard(home, "算法实验室", "06 · 实验", "算法实验室", "6 大实验 · 双引擎误差", mx + cw + gx, my + (ch + gy) * 2f, cw, ch, new Color32(120, 198, 255, 255), flow.OpenLab);

            // 右侧动态星穹天文台色散光学展示板
            var plateFrame = GlassPanel(home, "Diagram frame", 812, 168, 1020, 720, new Color32(7, 11, 24, 240), new Color(Gold.r, Gold.g, Gold.b, 0.45f), false);
            var plate = Rect(plateFrame, "Optical path diagram", 12, 12, 996, 696).gameObject.AddComponent<MenuOpticsGraphic>();
            plate.raycastTarget = false;

            Box(home, "Footer rule", 88, 932, 1744, 2, new Color(Gold.r, Gold.g, Gold.b, 0.28f), false);
            Label(home, "4 章节  ·  12 个递进解谜关卡  ·  反射 / 折射 / 色散 / 分光 / 混色 / 危险核", 98, 954, 900, 60, 21, Muted);
            starSummary = Label(home, "", 1020, 954, 340, 60, 23, Gold, TextAnchor.MiddleRight, true);
            progress = Label(home, "", 1380, 944, 444, 42, 23, White, TextAnchor.MiddleRight);
            var track = Box(home, "Progress track", 1480, 992, 344, 8, Line, false);
            progressFill = Box(track, "Progress fill", 0, 0, 0, 8, Gold, false);

            if (!TryGetComponent(out select)) select = gameObject.AddComponent<LevelSelectUI>();
            select.Build(frame, flow, ShowHome);
            if (flow.StartInLevelSelect) ShowSelection(); else ShowHome();
        }

        private static Button ModeCard(Transform parent, string objectName, string indexTag, string title, string desc,
            float x, float y, float w, float h, Color accent, UnityEngine.Events.UnityAction click) =>
            ModeCard(parent, objectName, indexTag, title, desc, x, y, w, h, accent, click, out _);

        private static Button ModeCard(Transform parent, string objectName, string indexTag, string title, string desc,
            float x, float y, float w, float h, Color accent, UnityEngine.Events.UnityAction click, out Text subtitleText)
        {
            var r = Box(parent, objectName, x, y, w, h, Color.white);
            var btn = Clickable(r, click, false);
            var palette = btn.colors;
            palette.normalColor = new Color32(16, 26, 48, 244);
            palette.highlightedColor = Color.Lerp(palette.normalColor, accent, 0.18f);
            palette.selectedColor = palette.highlightedColor;
            palette.pressedColor = Color.Lerp(palette.normalColor, accent, 0.28f);
            btn.colors = palette;
            Box(r, "Accent", 0, 14, 5, h - 28, accent, false);
            Label(r, indexTag, 22, 12, w - 34, 26, 16, accent, TextAnchor.MiddleLeft, true);
            Label(r, title, 22, 40, w - 34, 42, 29, White, TextAnchor.MiddleLeft, true, true);
            subtitleText = Label(r, desc, 22, 86, w - 34, 30, 18, Muted, TextAnchor.MiddleLeft);
            return btn;
        }

        private void ShowHome()
        {
            select.Hide();
            home.gameObject.SetActive(true);
            int done = 0, totalStars = 0;
            for (int n = 1; n <= LevelCatalog.Count; n++)
            {
                int s = flow.Save.GetStars(n);
                if (s > 0) done++;
                totalStars += s;
            }
            progress.text = "基础战役进度  " + done.ToString("00") + " / " + LevelCatalog.Count;
            starSummary.text = "★ " + totalStars.ToString("00") + " / " + (LevelCatalog.Count * 3);
            progressFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 344f * done / LevelCatalog.Count);
            if (playSubtitle) playSubtitle.text = flow.Save.HasProgress
                ? "继续第 " + flow.Save.ResumeLevel.ToString("00") + " 关 · 12 关经典战役"
                : "12 关经典递进光学解谜";
        }

        private void ShowSelection()
        {
            home.gameObject.SetActive(false);
            select.Show();
        }

        private void Update()
        {
            if (!canvas || !keys.ReadFrame().Escape) return;
            if (settings) CloseSettings();
            else if (!home.gameObject.activeSelf) ShowHome();
        }

        private void CloseSettings()
        {
            if (settings) Remove(settings.parent.gameObject);
            settings = null;
        }

        private void OpenSettings()
        {
            if (settings) return;
            settings = Modal(canvas, "Settings", 824, 696);
            var panel = settings;
            Label(panel, "系统设置", 48, 24, 500, 76, 44, White, TextAnchor.MiddleLeft, true, true);
            Label(panel, "主音量", 50, 118, 205, 58, 25, White);
            var percent = Label(panel, "", 668, 118, 104, 58, 25, Gold, TextAnchor.MiddleRight, true);
            var sliderRoot = Rect(panel, "Volume", 274, 118, 371, 60);
            sliderRoot.gameObject.AddComponent<Image>().color = Color.clear;
            var track = Box(sliderRoot, "Track", 0, 25, 371, 10, Line, false);
            var fill = Box(track, "Volume fill", 0, 0, 0, 0, Gold, false);
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
            var handleArea = Rect(sliderRoot, "Handle travel", 0, 12, 371, 36);
            var handle = Box(handleArea, "Handle", 0, 0, 18, 0, White);
            handle.pivot = Vector2.one * .5f;
            var slider = sliderRoot.gameObject.AddComponent<Slider>();
            slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Image>();
            slider.value = flow.Save.Volume;
            percent.text = Mathf.RoundToInt(slider.value * 100) + "%";
            slider.onValueChanged.AddListener(value => {
                flow.Save.Volume = value;
                percent.text = Mathf.RoundToInt(value * 100) + "%";
            });
            Box(panel, "Divider0", 50, 192, 724, 2, Line, false);
            Label(panel, "背景音乐", 50, 206, 391, 50, 25, White);
            Label(panel, "空灵水晶音乐盒分解和弦背景乐（独立于交互音效）", 50, 256, 520, 38, 19, Muted);
            Button bgm = null;
            bgm = ActionButton(panel, EnabledCaption(flow.Save.BgmEnabled), 602, 218, 170, 56, () => {
                flow.Save.BgmEnabled = !flow.Save.BgmEnabled;
                ReplaceCaption(bgm, EnabledCaption(flow.Save.BgmEnabled));
            });
            Box(panel, "Divider", 50, 312, 724, 2, Line, false);
            Label(panel, "角度吸附", 50, 326, 391, 50, 25, White);
            Label(panel, "旋转手柄默认对齐 5° 刻度（按住 Shift 可 0.5° 精调）", 50, 376, 520, 38, 19, Muted);
            Button snap = null;
            snap = ActionButton(panel, EnabledCaption(flow.Save.SnapEnabled), 602, 338, 170, 56, () => {
                flow.Save.SnapEnabled = !flow.Save.SnapEnabled;
                ReplaceCaption(snap, EnabledCaption(flow.Save.SnapEnabled));
            });
            Box(panel, "Divider2", 50, 432, 724, 2, Line, false);
            Label(panel, "性能遥测", 50, 446, 391, 50, 25, White);
            Label(panel, "游戏内实时显示光路追踪耗时与缓存命中率", 50, 496, 535, 38, 19, Muted);
            Button telemetry = null;
            telemetry = ActionButton(panel, EnabledCaption(flow.Save.TelemetryEnabled), 602, 458, 170, 56, () => {
                flow.Save.TelemetryEnabled = !flow.Save.TelemetryEnabled;
                ReplaceCaption(telemetry, EnabledCaption(flow.Save.TelemetryEnabled));
            });
            ActionButton(panel, "完成", 600, 598, 172, 64, CloseSettings, true);
        }

        private static string EnabledCaption(bool value) => value ? "已开启" : "已关闭";
    }

    /// <summary>动态 uGUI 光学台示意图：带流动光脉冲、呼吸星芒与旋转目标环，零贴图依赖。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class MenuOpticsGraphic : MaskableGraphic
    {
        public MenuOpticsGraphic() { useLegacyMeshGeneration = false; }
        private VertexHelper mesh;
        private float left, top, sx, sy, phase;

        private void Update()
        {
            phase += Time.unscaledDeltaTime;
            SetVerticesDirty();
        }

        private Vector2 P(Vector2 p) => new Vector2(left + p.x * sx, top - p.y * sy);
        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(P(a), tint, Vector2.zero); mesh.AddVert(P(b), tint, Vector2.zero);
            mesh.AddVert(P(c), tint, Vector2.zero); mesh.AddVert(P(d), tint, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2); mesh.AddTriangle(i, i + 2, i + 3);
        }
        private void Stroke(Vector2 a, Vector2 b, float width, Color tint)
        {
            Vector2 dir = (b - a).normalized;
            Vector2 n = new Vector2(-dir.y, dir.x) * width * .5f;
            Quad(a - n, b - n, b + n, a + n, tint);
        }
        private void Stroke(float x, float y, float xx, float yy, float width, Color tint) =>
            Stroke(new Vector2(x, y), new Vector2(xx, yy), width, tint);

        private void Beam(float x, float y, float xx, float yy, Color tint, float offset)
        {
            float breathe = 0.88f + 0.14f * Mathf.Sin(phase * 3.5f + offset);
            var glow = tint; glow.a = .08f * breathe;
            Stroke(x, y, xx, yy, 24, glow); glow.a = .26f * breathe; Stroke(x, y, xx, yy, 9, glow);
            Stroke(x, y, xx, yy, 3.2f, tint); Stroke(x, y, xx, yy, 1.2f, Color.Lerp(tint, White, .78f));
            // 沿程行波能量脉冲
            float t = Mathf.Repeat(phase * 0.65f + offset, 1f);
            Vector2 a = new Vector2(x, y), b = new Vector2(xx, yy);
            Vector2 p0 = Vector2.Lerp(a, b, Mathf.Max(0f, t - 0.08f));
            Vector2 p1 = Vector2.Lerp(a, b, Mathf.Min(1f, t + 0.08f));
            var pulse = Color.Lerp(tint, White, 0.72f); pulse.a = 0.78f;
            Stroke(p0, p1, 6.5f, pulse);
        }

        private void Ring(float x, float y, float radius, float width, Color tint, float startDeg = 0f, float sweepDeg = 360f, int steps = 48)
        {
            float s = startDeg * Mathf.Deg2Rad;
            Vector2 last = new Vector2(x + Mathf.Cos(s) * radius, y + Mathf.Sin(s) * radius);
            for (int n = 1; n <= steps; n++)
            {
                float a = (startDeg + sweepDeg * n / steps) * Mathf.Deg2Rad;
                Vector2 next = new Vector2(x + Mathf.Cos(a) * radius, y + Mathf.Sin(a) * radius);
                Stroke(last, next, width, tint); last = next;
            }
        }

        private void Spark(float x, float y, float radius, Color tint)
        {
            float r = radius * (0.85f + 0.25f * Mathf.Sin(phase * 5.2f + x));
            var c = Color.Lerp(tint, White, 0.65f); c.a = 0.85f;
            Stroke(x - r, y, x + r, y, 2.4f, c);
            Stroke(x, y - r, x, y + r, 2.4f, c);
            c.a = 0.35f;
            Stroke(x - r * 0.6f, y - r * 0.6f, x + r * 0.6f, y + r * 0.6f, 2f, c);
            Stroke(x - r * 0.6f, y + r * 0.6f, x + r * 0.6f, y - r * 0.6f, 2f, c);
        }

        private void Target(float x, float y, Color tint)
        {
            Ring(x, y, 36, 2.2f, new Color(tint.r, tint.g, tint.b, 0.55f), phase * 42f, 120f, 18);
            Ring(x, y, 36, 2.2f, new Color(tint.r, tint.g, tint.b, 0.55f), phase * 42f + 180f, 120f, 18);
            Ring(x, y, 28, 3, Line);
            Ring(x, y, 19, 2.5f, tint);
            Ring(x, y, 9, 3, tint);
            Stroke(x - 4, y, x + 4, y, 8, White);
        }

        private void Mirror(float x, float y, bool split)
        {
            Vector2 a = new Vector2(x - 60, y + 60), b = new Vector2(x + 60, y - 60);
            Stroke(a, b, 19, new Color32(40, 68, 88, 255));
            Stroke(a + new Vector2(-6, -6), b + new Vector2(-6, -6), 3.2f, split ? Cyan : White);
            for (int n = 0; n < 10; n++)
            {
                var p = Vector2.Lerp(a, b, (n + .5f) / 10);
                Stroke(p + Vector2.left * 5, p + Vector2.up * 6, 1.5f, Muted);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); mesh = vh;
            var rect = rectTransform.rect;
            left = rect.xMin; top = rect.yMax; sx = rect.width / 1000f; sy = rect.height / 690f;

            // 深空星穹渐变画板（告别小方格）
            Quad(new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 690), new Vector2(0, 690),
                new Color32(7, 11, 26, 255));
            // 柔和星云光晕色块
            Color nebV = new Color(0.28f, 0.16f, 0.52f, 0.10f);
            Color nebC = new Color(0.16f, 0.56f, 0.64f, 0.08f);
            Ring(500, 345, 290, 95, nebV, 0, 360, 36);
            Ring(540, 320, 175, 70, nebC, 0, 360, 32);

            // 程序化微烁星点
            for (int s = 0; s < 54; s++)
            {
                float sxp = Mathf.Repeat(s * 173.3f + 41f, 940f) + 30f;
                float syp = Mathf.Repeat(s * 293.7f + 27f, 630f) + 30f;
                float tw = 0.35f + 0.55f * (0.5f + 0.5f * Mathf.Sin(phase * (1.8f + (s % 5) * 0.6f) + s));
                Color sc = s % 5 == 0 ? new Color(Gold.r, Gold.g, Gold.b, tw) :
                           s % 3 == 0 ? new Color(Cyan.r, Cyan.g, Cyan.b, tw * 0.85f) :
                           new Color(0.88f, 0.92f, 1f, tw * 0.75f);
                float sz = s % 7 == 0 ? 3.2f : 1.8f;
                Stroke(sxp - sz, syp, sxp + sz, syp, sz * 1.4f, sc);
            }

            // 旋转香槟金天体星盘圆环
            Color astroGold = new Color(Gold.r, Gold.g, Gold.b, 0.24f);
            Color astroFaint = new Color(Gold.r, Gold.g, Gold.b, 0.12f);
            Ring(500, 345, 285, 1.8f, astroGold, phase * 4f, 360f, 64);
            Ring(500, 345, 205, 1.5f, astroFaint, -phase * 6f, 360f, 56);
            Ring(500, 345, 128, 1.3f, astroFaint, phase * 9f, 240f, 40);
            for (int k = 0; k < 24; k++)
            {
                float a = (k * 15f + phase * 4f) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Stroke(new Vector2(500, 345) + dir * 276f, new Vector2(500, 345) + dir * 290f, k % 3 == 0 ? 2.2f : 1.1f, astroGold);
            }

            // 左侧黑曜金发射器 → 射入中央水晶三棱镜 → 牛顿色散分裂出红/绿/蓝三束光谱击中三枚星靶！
            Stroke(66, 360, 146, 360, 42, Card);
            Stroke(76, 360, 138, 360, 20, new Color(Gold.r, Gold.g, Gold.b, 0.55f));
            Stroke(132, 360, 152, 360, 28, White);

            // 入射白光
            Beam(152, 360, 435, 360, White, 0.0f);
            // 棱镜内色散折射段
            var red = new Color32(255, 86, 112, 255);
            var green = new Color32(78, 245, 155, 255);
            var blue = new Color32(82, 185, 255, 255);
            Beam(435, 360, 562, 326, red, 0.25f);
            Beam(435, 360, 578, 355, green, 0.30f);
            Beam(435, 360, 594, 386, blue, 0.35f);
            // 出射三原色光谱扇面
            Beam(562, 326, 864, 178, red, 0.55f);
            Beam(578, 355, 876, 345, green, 0.65f);
            Beam(594, 386, 864, 514, blue, 0.75f);

            // 中央水晶三棱镜（冰蓝半透 + 香槟金描边）
            Vector2 pTop = new Vector2(500, 192), pLeft = new Vector2(362, 456), pRight = new Vector2(638, 456);
            Quad(pTop, pTop, pRight, pLeft, new Color(0.32f, 0.68f, 0.92f, 0.16f));
            Stroke(pTop, pLeft, 4.2f, new Color(Gold.r, Gold.g, Gold.b, 0.85f));
            Stroke(pLeft, pRight, 4.2f, new Color(Gold.r, Gold.g, Gold.b, 0.85f));
            Stroke(pRight, pTop, 4.2f, new Color(Gold.r, Gold.g, Gold.b, 0.85f));
            Stroke(pTop + new Vector2(0, 18), pLeft + new Vector2(18, -10), 1.8f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.5f));

            Spark(435, 360, 19f, White);
            Spark(562, 326, 13f, red);
            Spark(578, 355, 13f, green);
            Spark(594, 386, 13f, blue);

            Target(890, 170, red);
            Target(902, 345, green);
            Target(890, 522, blue);

            // 四角精致金色天文台角标
            for (int k = 0; k < 4; k++)
            {
                float x = k % 2 == 0 ? 6 : 994, y = k < 2 ? 6 : 684;
                Stroke(x, y, x + (x < 10 ? 34 : -34), y, 2.4f, Gold);
                Stroke(x, y, x, y + (y < 10 ? 34 : -34), 2.4f, Gold);
            }
            mesh = null;
        }
    }
}
