// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using Lumina.RenderingVFX;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>关卡 HUD：状态栏、清晰目标清单、世界空间微标、交互式新手教程、过载警报、遥测与暂停。</summary>
    [DefaultExecutionOrder(310), DisallowMultipleComponent, RequireComponent(typeof(LevelLoader), typeof(VictoryPanelUI))]
    public sealed class GameplayHUD : MonoBehaviour
    {
        private sealed class ObjectiveRow
        {
            public RectTransform Root;
            public Image Dot;
            public Text Caption, Status;
        }

        private sealed class WorldBadge
        {
            public RectTransform Root;
            public Image Bg, Border;
            public Text Label;
        }

        private readonly InputAdapter keys = new InputAdapter();
        private readonly List<ObjectiveRow> objectiveRows = new List<ObjectiveRow>();
        private readonly List<WorldBadge> worldBadges = new List<WorldBadge>();

        private Canvas canvas;
        private RectTransform frame, worldLayer, tutorial, tutorialAccent, telemetry, pause, objectivesPanel, hazardBanner, rotatePill, inventoryBar, modeSwitchBar;
        private Text number, title, chapterTag, reflectionText, segmentsText, movesText, chargeText;
        private Text teachingTitle, teaching, diagnostics, hazardBannerText, rotateReadout;
        private LevelEditorController editorController;
        private Image hazardBannerBg;
        private RectTransform chargeFill;
        private Button undo, redo;
        private LevelLoader loader;
        private LaserSimulationManager simulation;
        private GameFlowManager flow;
        private OpticalInputController worldInput;
        private CGMathOverlayRenderer overlay;
        private VictoryPanelUI victory;
        private Func<Vector2, bool> previousPointerBlock, blockWorld;

        private int lastReflections = -1, lastSegments = -1, lastMoves = -1, lastCharge = -1, lastTargets = -1;
        private bool suspended, wasInputActive, wasOverlayActive, wasOverlayVisible;
        private float previousTimeScale, nextTelemetryRefresh;

        // 第 1 关交互式新手教程状态
        private int onboardingStep;
        private bool onboardingDismissed;
        private float initialMirrorAngle;

        public bool IsPaused => pause;
        public bool TelemetryVisible => telemetry && telemetry.gameObject.activeSelf;

        private void Start()
        {
            flow = GameFlowManager.Instance;
            loader = GetComponent<LevelLoader>();
            simulation = loader.Simulation;
            worldInput = GetComponent<OpticalInputController>();
            overlay = GetComponent<CGMathOverlayRenderer>();
            victory = GetComponent<VictoryPanelUI>() ?? gameObject.AddComponent<VictoryPanelUI>();
            canvas = CreateCanvas(transform, "Gameplay HUD");
            frame = Frame(canvas);

            // 最底层：世界空间投影微标层（完全不拦截点击）
            worldLayer = Rect(frame, "World badges", 0, 0, 1920, 1080);

            // 顶部磨砂黑曜金状态栏
            var header = GlassPanel(frame, "Status", 36, 16, 1848, 86, Surface, new Color(Gold.r, Gold.g, Gold.b, 0.36f));
            Box(header, "Accent", 0, 14, 5, 58, Gold, false);
            number = Label(header, "", 22, 8, 168, 36, 19, Gold, TextAnchor.MiddleLeft, true);
            chapterTag = Label(header, "", 22, 44, 168, 32, 18, Muted, TextAnchor.MiddleLeft);
            title = Label(header, "", 198, 6, 388, 74, 36, White, TextAnchor.MiddleLeft, true, true);
            reflectionText = Metric(header, 608, "反射");
            segmentsText = Metric(header, 800, "光段");
            movesText = Metric(header, 992, "步数");
            Label(header, "目标充能", 1216, 6, 152, 74, 23, Muted);
            chargeText = Label(header, "", 1564, 4, 248, 46, 22, White, TextAnchor.MiddleRight, true);
            var track = Box(header, "Charge track", 1384, 58, 428, 10, Line, false);
            chargeFill = Box(track, "Charge fill", 0, 0, 0, 10, Gold, false);

            // 左上角：自适应高度关卡指引卡（自动根据文案高度延展，杜绝任何文字截断或贴边）
            tutorial = GlassPanel(frame, "Teaching", 36, 114, 656, 118, new Color32(10, 17, 34, 236), new Color(Gold.r, Gold.g, Gold.b, 0.45f), false);
            tutorialAccent = Box(tutorial, "Accent", 0, 14, 4, 90, Gold, false);
            teachingTitle = Label(tutorial, "✦ 关卡指引", 22, 10, 530, 30, 19, Gold, TextAnchor.MiddleLeft, true);
            Box(tutorial, "HeadRule", 20, 44, 536, 1, new Color(Gold.r, Gold.g, Gold.b, 0.24f), false);
            teaching = Label(tutorial, "", 22, 52, 540, 64, 19, White, TextAnchor.UpperLeft);
            teaching.lineSpacing = 1.24f;
            var closeBtn = ActionButton(tutorial, "关闭", 572, 12, 70, 36, DismissTutorial);
            closeBtn.GetComponentInChildren<Text>().fontSize = 17;

            // 顶部中央：危险核过载红光警报条（平时隐藏）
            hazardBanner = GlassPanel(frame, "Hazard alert", 706, 114, 548, 52, new Color32(82, 14, 24, 240), Crimson, false);
            hazardBannerBg = hazardBanner.GetComponent<Image>();
            hazardBannerText = Label(hazardBanner, "⚠ 激光击中危险核，目标充能已锁定", 16, 0, 516, 52, 19, White, TextAnchor.MiddleCenter, true);
            hazardBanner.gameObject.SetActive(false);

            // 右上角：宽敞清晰本关目标清单面板（不阻塞点击）
            objectivesPanel = GlassPanel(frame, "Objectives", 1468, 114, 416, 180, new Color32(10, 17, 34, 232), new Color(Gold.r, Gold.g, Gold.b, 0.40f), false);
            Box(objectivesPanel, "Accent", 0, 14, 4, 32, Gold, false);
            Label(objectivesPanel, "✦ 本关通关目标", 20, 10, 376, 34, 20, Gold, TextAnchor.MiddleLeft, true);
            Box(objectivesPanel, "ObjRule", 18, 48, 380, 1, new Color(Gold.r, Gold.g, Gold.b, 0.24f), false);

            // 左下角：性能遥测面板
            telemetry = GlassPanel(frame, "Telemetry", 36, 738, 452, 224, Surface, new Color(Gold.r, Gold.g, Gold.b, 0.38f), false);
            Box(telemetry, "Accent", 0, 14, 4, 196, Gold, false);
            Label(telemetry, "实时图形学遥测", 22, 12, 320, 42, 23, Gold, TextAnchor.MiddleLeft, true);
            Box(telemetry, "TelRule", 20, 56, 412, 1, new Color(Gold.r, Gold.g, Gold.b, 0.22f), false);
            diagnostics = Label(telemetry, "", 22, 66, 408, 142, 21, Muted, TextAnchor.UpperLeft);
            diagnostics.lineSpacing = 1.25f;
            telemetry.gameObject.SetActive(flow.Save.TelemetryEnabled);

            // 底部中央浮窗：选中可旋转元件时显示的触控板友好微调条
            rotatePill = GlassPanel(frame, "Rotate controls", 672, 912, 576, 56, new Color32(11, 18, 36, 236), new Color(Gold.r, Gold.g, Gold.b, 0.48f), true);
            ActionButton(rotatePill, "逆转5度", 10, 8, 92, 40, () => { if (worldInput) worldInput.RotateSelection(-1, false); }, false, "-5°");
            ActionButton(rotatePill, "微逆转", 110, 8, 96, 40, () => { if (worldInput) worldInput.RotateSelection(-1, true); }, false, "-0.5°");
            rotateReadout = Label(rotatePill, "0.0°", 214, 0, 148, 56, 22, Gold, TextAnchor.MiddleCenter, true);
            ActionButton(rotatePill, "微顺转", 370, 8, 96, 40, () => { if (worldInput) worldInput.RotateSelection(1, true); }, false, "+0.5°");
            ActionButton(rotatePill, "顺转5度", 474, 8, 92, 40, () => { if (worldInput) worldInput.RotateSelection(1, false); }, false, "+5°");
            rotatePill.gameObject.SetActive(false);

            // 底部左侧：开放摆放模式「星穹元件背包栏」（有背包元件时自动显现）
            inventoryBar = GlassPanel(frame, "Inventory bar", 36, 892, 620, 74, new Color32(10, 17, 34, 236), new Color(Gold.r, Gold.g, Gold.b, 0.45f), true);
            inventoryBar.gameObject.SetActive(false);

            // 右侧中下：训练营/星穹秘境/无尽模式的快捷切关条
            modeSwitchBar = GlassPanel(frame, "Mode switch bar", 1416, 892, 468, 74, new Color32(10, 17, 34, 232), new Color(Gold.r, Gold.g, Gold.b, 0.36f), true);
            modeSwitchBar.gameObject.SetActive(false);

            // 底部圆角磨砂操作栏（按钮 GameObject.name 严格保持测试兼容）
            var bar = GlassPanel(frame, "Actions", 36, 980, 1848, 82, Surface, new Color(Gold.r, Gold.g, Gold.b, 0.34f));
            undo = ActionButton(bar, "撤销", 14, 11, 138, 60, () => simulation.History.Undo(), false, "◀ 撤销");
            redo = ActionButton(bar, "重做", 164, 11, 138, 60, () => simulation.History.Redo(), false, "▶ 重做");
            ActionButton(bar, "重置   R", 314, 11, 178, 60, Replay, false, "↺ 重置  R");
            ActionButton(bar, "幽灵提示", 504, 11, 192, 60, RequestHint, false, "✦ 幽灵提示");
            ActionButton(bar, "操作指南", 708, 11, 168, 60, ReopenTutorial, false, "? 教程指引");
            ActionButton(bar, "原理视图   Tab", 944, 11, 276, 60, () => { if (overlay) overlay.Toggle(); }, false, "∠ 原理视图  Tab");
            ActionButton(bar, "遥测   F1", 1232, 11, 248, 60, ToggleTelemetry, false, "⚡ 遥测  F1");
            ActionButton(bar, "暂停   Esc", 1492, 11, 342, 60, TogglePause, false, "‖ 暂停  Esc");

            blockWorld = BlocksWorld;
            Subscribe();
            if (loader.Current != null) Loaded(loader.Current);
        }

        private static Text Metric(Transform parent, float x, string caption)
        {
            Box(parent, "Divider", x - 16, 18, 2, 50, Line, false);
            Label(parent, caption, x, 8, 76, 66, 22, Muted);
            return Label(parent, "0", x + 68, 4, 96, 74, 34, White, TextAnchor.MiddleLeft, true, true);
        }

        private bool BlocksWorld(Vector2 screen) => suspended || PointerOverUI(screen) ||
            (previousPointerBlock != null && previousPointerBlock(screen));

        private void Subscribe()
        {
            loader.LevelLoaded += Loaded;
            loader.InventoryChanged += RebuildInventoryBar;
            simulation.OnLevelCleared += Cleared;
            if (worldInput)
            {
                previousPointerBlock = worldInput.PointerBlocked;
                worldInput.PointerBlocked = blockWorld;
            }
        }

        private void OnEnable()
        {
            if (!canvas) return;
            canvas.gameObject.SetActive(true);
            Subscribe();
            if (loader.Current != null) Loaded(loader.Current);
        }

        private void OnDisable()
        {
            if (!canvas) return;
            loader.LevelLoaded -= Loaded;
            loader.InventoryChanged -= RebuildInventoryBar;
            simulation.OnLevelCleared -= Cleared;
            if (editorController) editorController.Detach();
            if (worldInput && worldInput.PointerBlocked == blockWorld) worldInput.PointerBlocked = previousPointerBlock;
            previousPointerBlock = null;
            Dismiss();
            canvas.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (canvas) Remove(canvas.gameObject);
        }

        private void DismissTutorial()
        {
            onboardingDismissed = true;
            if (tutorial) tutorial.gameObject.SetActive(false);
        }

        /// <summary>设置指引卡文案并按实际排版高度自适应卡片外框，确保任意行数都留有充足留白且绝不截断。</summary>
        private void ApplyTeachingCard(string headerText, string bodyText, bool show)
        {
            teachingTitle.text = headerText;
            teaching.text = bodyText ?? "";
            if (!show || string.IsNullOrWhiteSpace(bodyText))
            {
                tutorial.gameObject.SetActive(false);
                return;
            }
            tutorial.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            float bodyH = Mathf.Max(34f, LayoutUtility.GetPreferredHeight(teaching.rectTransform) + 6f);
            float cardH = Mathf.Clamp(52f + bodyH + 18f, 102f, 220f);
            teaching.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bodyH);
            tutorial.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, cardH);
            if (tutorialAccent) tutorialAccent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(40f, cardH - 28f));
        }

        private void RequestHint()
        {
            var target = loader.ShowHint();
            if (!target) return;
            simulation.Select(target);
            ApplyTeachingCard("✦ 幽灵提示", "已用发光虚线标出偏离最远元件的参考姿态，沿虚线对齐即可。", true);
        }

        private void ReopenTutorial()
        {
            onboardingDismissed = false;
            if (loader.Current == null) return;
            if (flow.ActiveMode == PlayModeKind.Tutorial && flow.CurrentSubIndex == 1)
            {
                onboardingStep = 0;
                RefreshOnboardingCopy();
            }
            else
            {
                ApplyTeachingCard("✦ 关卡指引 · " + loader.Current.chapter, loader.Current.tutorial, true);
            }
        }

        private void Loaded(LevelData level)
        {
            Dismiss();
            switch (flow.ActiveMode)
            {
                case PlayModeKind.Tutorial:
                    number.text = "TRAIN " + flow.CurrentSubIndex.ToString("00") + " / " + TutorialAcademyCatalog.Count;
                    break;
                case PlayModeKind.Astral:
                    number.text = "ASTRAL " + flow.CurrentSubIndex.ToString("00") + " / " + AstralModeCatalog.Count;
                    break;
                case PlayModeKind.Endless:
                    number.text = "连胜  " + flow.EndlessStreak;
                    break;
                case PlayModeKind.Editor:
                    number.text = "EDITOR";
                    break;
                default:
                    number.text = "LEVEL " + level.id.ToString("00") + " / " + LevelCatalog.Count;
                    break;
            }
            chapterTag.text = level.chapter;
            title.text = level.title;
            onboardingDismissed = false;
            onboardingStep = 0;
            initialMirrorAngle = simulation.Optics.Count > 0 ? simulation.Optics[0].Pose.AngleDeg : 0f;

            // 交互式 3 步新手引导仅在「新手训练营 T01」运行；其余关卡显示精简自适应指引卡
            if (flow.ActiveMode == PlayModeKind.Tutorial && flow.CurrentSubIndex == 1)
                RefreshOnboardingCopy();
            else
                ApplyTeachingCard("✦ 关卡指引 · " + level.chapter, level.tutorial, !string.IsNullOrWhiteSpace(level.tutorial));

            // 编辑器模式挂载可视化工具条
            if (flow.ActiveMode == PlayModeKind.Editor)
            {
                if (!editorController) editorController = gameObject.AddComponent<LevelEditorController>();
                editorController.Attach(frame, loader);
            }
            else if (editorController) editorController.Detach();

            RebuildInventoryBar();
            RebuildModeSwitchBar();
            RebuildObjectiveRows();
            telemetry.gameObject.SetActive(flow.Save.TelemetryEnabled);
            nextTelemetryRefresh = 0f;
            lastCharge = lastReflections = lastMoves = lastTargets = lastSegments = -1;
            if (simulation.Rules.LastClear is LevelClearStats result) Cleared(result);
        }

        private void RebuildInventoryBar()
        {
            if (!inventoryBar) return;
            for (int i = inventoryBar.childCount - 1; i >= 0; i--)
            {
                var child = inventoryBar.GetChild(i);
                if (child.name != "Border") Remove(child.gameObject);
            }
            var slots = loader.Inventory;
            bool show = slots.Count > 0;
            inventoryBar.gameObject.SetActive(show);
            if (!show) return;
            Label(inventoryBar, "✦ 星穹背包", 16, 0, 122, 74, 19, Gold, TextAnchor.MiddleLeft, true);
            float x = 142f;
            for (int i = 0; i < slots.Count; i++)
            {
                int idx = i;
                var slot = slots[i];
                string name = slot.Spec.type == "EnergyAmplifier" ? "放大晶体" :
                    slot.Spec.type == "BeamSplitter" ? "分光镜" :
                    slot.Spec.type == "Portal" ? "虫洞" : "平面镜";
                string cap = slot.IsPlaced ? "✓ " + name : "+ " + name;
                var btn = ActionButton(inventoryBar, "Inv_" + i, x, 13, 136, 48, () => {
                    if (slot.IsPlaced && simulation.Selected == slot.Placed) loader.RecallToInventory(slot.Placed);
                    else loader.SpawnFromInventory(idx);
                }, !slot.IsPlaced, cap);
                btn.GetComponentInChildren<Text>().fontSize = 18;
                x += 146f;
            }
            inventoryBar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(460f, x + 12f));
        }

        private void RebuildModeSwitchBar()
        {
            if (!modeSwitchBar) return;
            for (int i = modeSwitchBar.childCount - 1; i >= 0; i--)
            {
                var child = modeSwitchBar.GetChild(i);
                if (child.name != "Border") Remove(child.gameObject);
            }
            bool show = flow.ActiveMode == PlayModeKind.Tutorial || flow.ActiveMode == PlayModeKind.Astral || flow.ActiveMode == PlayModeKind.Endless;
            modeSwitchBar.gameObject.SetActive(show);
            if (!show) return;
            if (flow.ActiveMode == PlayModeKind.Endless)
            {
                ActionButton(modeSwitchBar, "NextSeed", 14, 13, 214, 48, () => flow.OpenEndless(true), false, "↺ 换一题");
                ActionButton(modeSwitchBar, "BackHome", 240, 13, 214, 48, () => flow.OpenMainMenu(), false, "← 主菜单");
                return;
            }
            int max = flow.ActiveMode == PlayModeKind.Tutorial ? TutorialAcademyCatalog.Count : AstralModeCatalog.Count;
            int cur = flow.CurrentSubIndex;
            if (flow.ActiveMode == PlayModeKind.Astral)
            {
                var prev = ActionButton(modeSwitchBar, "ModePrev", 12, 13, 138, 48, () => flow.OpenAstral(cur - 1), false, "◀ 上一关");
                prev.GetComponentInChildren<Text>().fontSize = 19;
                prev.interactable = cur > 1;
                var listBtn = ActionButton(modeSwitchBar, "AstralList", 160, 13, 148, 48, OpenAstralSelector, false, "❖ 12关选关");
                listBtn.GetComponentInChildren<Text>().fontSize = 19;
                listBtn.GetComponentInChildren<Text>().color = Gold;
                var next = ActionButton(modeSwitchBar, "ModeNext", 318, 13, 138, 48, () => flow.OpenAstral(cur + 1), false, "下一关 ▶");
                next.GetComponentInChildren<Text>().fontSize = 19;
                next.interactable = cur < max;
                return;
            }
            var tPrev = ActionButton(modeSwitchBar, "ModePrev", 14, 13, 214, 48, () => flow.OpenTutorial(cur - 1), false, "◀ 上一课");
            tPrev.interactable = cur > 1;
            var tNext = ActionButton(modeSwitchBar, "ModeNext", 240, 13, 214, 48, () => flow.OpenTutorial(cur + 1), false, "下一课 ▶");
            tNext.interactable = cur < max;
        }

        private void OpenAstralSelector()
        {
            if (victory.IsOpen) return;
            if (pause) Dismiss();
            Suspend();
            pause = Modal(canvas, "AstralSelect", 1260, 754);
            Label(pause, "星穹秘境 · 12 关高难挑战", 44, 24, 900, 58, 40, Gold, TextAnchor.MiddleLeft, true, true);
            Label(pause, "四大章节 · 虫洞折跃 / 引力透镜 / 牛顿色散 / 增能拓扑", 46, 84, 960, 32, 19, Muted, TextAnchor.MiddleLeft);
            Box(pause, "Rule", 44, 126, 1172, 1, new Color(Gold.r, Gold.g, Gold.b, 0.26f), false);
            ActionButton(pause, "关闭秘境选关", 1072, 30, 144, 52, Dismiss, false, "✕ 关闭");

            Color[] chapterTints = { Violet, Cyan, Amber, new Color32(255, 118, 152, 255) };
            for (int i = 0; i < AstralModeCatalog.Count; i++)
            {
                int idx = i + 1;
                var data = AstralModeCatalog.Read(idx);
                int row = i / 3, col = i % 3;
                float x = 44f + col * 396f, y = 148f + row * 144f;
                bool active = idx == flow.CurrentSubIndex;
                Color tint = chapterTints[row % chapterTints.Length];
                var card = Box(pause, "AstralCard_" + idx, x, y, 376, 126, active ? new Color32(34, 48, 86, 255) : Card);
                Clickable(card, () => { Dismiss(); flow.OpenAstral(idx); });
                Box(card, "Accent", 0, 14, 5, 98, active ? Gold : tint, false);
                Label(card, "ASTRAL " + idx.ToString("00") + " · " + data.chapter, 22, 12, 332, 28, 16, active ? Gold : tint, TextAnchor.MiddleLeft, true);
                Label(card, data.title, 22, 44, 332, 38, 25, White, TextAnchor.MiddleLeft, true);
                Label(card, active ? "● 当前挑战中" : "参考步数 " + data.parMoves + " 步", 22, 88, 332, 26, 16, active ? Emerald : Muted, TextAnchor.MiddleLeft);
            }
        }

        private void RefreshOnboardingCopy()
        {
            switch (onboardingStep)
            {
                case 0:
                    ApplyTeachingCard("✦ 新手教程 (1/3) · 选中平面镜",
                        "点击中央带金色光环的平面镜将其选中。\n快捷键：Tab 原理视图  |  Ctrl+Z 撤销  |  R 重置", true);
                    break;
                case 1:
                    ApplyTeachingCard("✦ 新手教程 (2/3) · 调节反射角",
                        "拖动青色手柄、滚动滚轮或点击底部 ±5° 调角，将红光反射至上方红靶（按住 Shift 精调 0.5°）。", true);
                    break;
                default:
                    ApplyTeachingCard("✦ 新手教程 (3/3) · 保持照射充能",
                        "将红色激光对准上方红靶，保持照射至外圈充能环蓄满 100% 即可通关。", true);
                    break;
            }
        }

        private void RebuildObjectiveRows()
        {
            foreach (var row in objectiveRows) if (row.Root) Remove(row.Root.gameObject);
            objectiveRows.Clear();

            int count = 0;
            for (int i = 0; i < simulation.Receivers.Count; i++)
            {
                var r = simulation.Receivers[i];
                if (!r.RequiredForClear) continue;
                AddObjectiveRow(count++, ReceiverColor(r), ReceiverTitle(r));
            }
            for (int i = 0; i < simulation.Switches.Count; i++)
            {
                var sw = simulation.Switches[i];
                Color c = sw.RequiredColor == LaserColor.None ? Cyan : sw.RequiredColor.ToUnityColor();
                string modeLabel = sw.Mode == SwitchMode.Latch ? "锁存开关 (触即开)" : "光学开关 (控闸门)";
                AddObjectiveRow(count++, c, modeLabel);
            }
            if (simulation.Hazards.Count > 0)
                AddObjectiveRow(count++, Crimson, "避开危险过载核 ×" + simulation.Hazards.Count);

            float height = 58f + count * 40f + 14f;
            objectivesPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            objectivesPanel.gameObject.SetActive(count > 0);
        }

        private void AddObjectiveRow(int index, Color dotColor, string caption)
        {
            float y = 56f + index * 40f;
            var root = Rect(objectivesPanel, "ObjRow_" + index, 16, y, 384, 34);
            var dotRect = Rect(root, "Dot", 4, 8, 18, 18);
            var dot = dotRect.gameObject.AddComponent<Image>();
            dot.sprite = DotSprite();
            dot.color = dotColor;
            dot.raycastTarget = false;
            var cap = Label(root, caption, 28, 0, 236, 34, 18, White);
            var status = Label(root, "", 266, 0, 114, 34, 17, Muted, TextAnchor.MiddleRight, true);
            objectiveRows.Add(new ObjectiveRow { Root = root, Dot = dot, Caption = cap, Status = status });
        }

        private static Color ReceiverColor(TargetReceiver r) =>
            r.RequiredColor == LaserColor.None ? Cyan : r.RequiredColor.ToUnityColor();

        private static string ReceiverTitle(TargetReceiver r)
        {
            string eng = r.MinRequiredEnergy > 0.01f ? " ≥" + Mathf.RoundToInt(r.MinRequiredEnergy * 100f) + "%" : "";
            if (r.RequiredColor == LaserColor.None) return "点亮任意光靶" + eng;
            string cname = r.RequiredColor.ToChineseName();
            string mixHint = r.RequiredColor == LaserColor.Yellow ? "(红+绿)" :
                r.RequiredColor == LaserColor.Cyan ? "(绿+蓝)" :
                r.RequiredColor == LaserColor.Magenta ? "(红+蓝)" : "";
            return (r.ExactColor ? "纯" : "") + cname + "靶" + mixHint + eng;
        }

        private void Update()
        {
            if (!canvas) return;
            var input = keys.ReadFrame();
            if (input.Escape && !victory.IsOpen) TogglePause();
            if (input.F1 && !suspended) ToggleTelemetry();
        }

        private void LateUpdate()
        {
            if (!simulation || !canvas) return;
            var stats = simulation.LastResult?.Stats;
            Counter(ref lastReflections, stats?.ReflectionCount ?? 0, reflectionText);
            Counter(ref lastSegments, stats?.TotalSegments ?? 0, segmentsText);
            Counter(ref lastMoves, simulation.History.MoveCount, movesText);
            undo.interactable = simulation.History.CanUndo;
            redo.interactable = simulation.History.CanRedo;

            // 推进「新手训练营 T01」交互式新手教程
            if (flow.ActiveMode == PlayModeKind.Tutorial && flow.CurrentSubIndex == 1 && !onboardingDismissed && tutorial.gameObject.activeSelf)
            {
                if (onboardingStep == 0 && simulation.Selected != null)
                {
                    onboardingStep = 1;
                    RefreshOnboardingCopy();
                }
                else if (onboardingStep == 1 && simulation.Optics.Count > 0 &&
                         Mathf.Abs(Mathf.DeltaAngle(simulation.Optics[0].Pose.AngleDeg, initialMirrorAngle)) > 1f)
                {
                    onboardingStep = 2;
                    RefreshOnboardingCopy();
                }
            }

            // 更新目标充能进度与清单状态
            int targets = 0, charged = 0;
            float progress = 0;
            int rowIdx = 0;
            for (int i = 0; i < simulation.Receivers.Count; i++)
            {
                var r = simulation.Receivers[i];
                if (!r.RequiredForClear) continue;
                targets++;
                if (r.IsCharged) charged++;
                progress += r.ChargeProgress;
                if (rowIdx < objectiveRows.Count)
                {
                    var row = objectiveRows[rowIdx++];
                    if (r.IsCharged) { row.Status.text = "✓ 已充满"; row.Status.color = Emerald; }
                    else if (r.IsBlockedByHazard) { row.Status.text = "⚠ 过载锁"; row.Status.color = Crimson; }
                    else if (r.IsWrongColorLit) { row.Status.text = "⚠ 光色不符"; row.Status.color = Amber; }
                    else if (r.IsUnderpowered) { row.Status.text = "⚡ 能量不足"; row.Status.color = Amber; }
                    else if (r.ChargeProgress > 0.01f) { row.Status.text = Mathf.RoundToInt(r.ChargeProgress * 100f) + "%"; row.Status.color = Cyan; }
                    else { row.Status.text = "未点亮"; row.Status.color = Muted; }
                }
            }
            for (int i = 0; i < simulation.Switches.Count && rowIdx < objectiveRows.Count; i++)
            {
                var sw = simulation.Switches[i];
                var row = objectiveRows[rowIdx++];
                row.Status.text = sw.IsActive ? "✓ 已开启" : "待照射";
                row.Status.color = sw.IsActive ? Emerald : Muted;
            }
            if (simulation.Hazards.Count > 0 && rowIdx < objectiveRows.Count)
            {
                var row = objectiveRows[rowIdx++];
                row.Status.text = simulation.AnyHazardTriggered ? "⚠ 触发过载" : "✓ 安全";
                row.Status.color = simulation.AnyHazardTriggered ? Crimson : Emerald;
            }

            // 危险核过载顶部红光脉冲横幅
            bool danger = simulation.AnyHazardTriggered;
            if (hazardBanner.gameObject.activeSelf != danger) hazardBanner.gameObject.SetActive(danger);
            if (danger)
            {
                float flash = 0.72f + 0.25f * Mathf.Sin(Time.unscaledTime * 12f);
                hazardBannerBg.color = new Color(0.45f * flash, 0.06f, 0.11f, 0.94f);
            }

            int percent = targets == 0 ? 0 : Mathf.RoundToInt(100 * progress / targets);
            int targetState = targets * 100 + charged;
            if (percent != lastCharge || targetState != lastTargets)
            {
                lastCharge = percent; lastTargets = targetState;
                chargeText.text = charged + " / " + targets + "   ·   " + percent + "%";
                chargeFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 428f * percent / 100f);
                chargeFill.GetComponent<Image>().color = danger ? Crimson : charged == targets && targets > 0 ? Emerald : Cyan;
            }

            if (TelemetryVisible && Time.unscaledTime >= nextTelemetryRefresh)
            {
                nextTelemetryRefresh = Time.unscaledTime + .17f;
                diagnostics.text = (simulation.Backend == TraceBackend.Physics2D ? "Physics2D" : "Analytical2D") +
                    "    " + simulation.LastTraceTimeUs.ToString("F1") + " µs\n缓存命中   " + simulation.CacheHitRate.ToString("P1") +
                    "\n重算帧   " + simulation.RecomputedFrames + " / " + simulation.TotalFrames;
            }

            bool showRotate = !suspended && simulation.Selected != null && simulation.Selected.Constraints.CanRotate;
            if (rotatePill)
            {
                if (rotatePill.gameObject.activeSelf != showRotate) rotatePill.gameObject.SetActive(showRotate);
                if (showRotate)
                    rotateReadout.text = "角度 " + Mathf.DeltaAngle(0f, simulation.Selected.Pose.AngleDeg).ToString("F1") + "°";
            }

            UpdateWorldBadges();
        }

        private void UpdateWorldBadges()
        {
            Camera cam = worldInput && worldInput.WorldCamera ? worldInput.WorldCamera : Camera.main;
            int used = 0;
            if (cam && !suspended)
            {
                for (int i = 0; i < simulation.Receivers.Count; i++)
                {
                    var r = simulation.Receivers[i];
                    string text = r.IsCharged ? "✓ " + ShortTargetTag(r) :
                        r.IsBlockedByHazard ? "⚠ 过载锁" :
                        r.IsWrongColorLit ? "⚠ 需" + ShortTargetTag(r) :
                        r.IsUnderpowered ? "⚡ 需增能" : ShortTargetTag(r);
                    Color accent = r.IsCharged ? Emerald : r.IsBlockedByHazard ? Crimson :
                        (r.IsWrongColorLit || r.IsUnderpowered) ? Amber : ReceiverColor(r);
                    PlaceWorldBadge(ref used, cam, (Vector2)r.transform.position + Vector2.down * 0.54f, text, accent);
                }
                for (int i = 0; i < simulation.Surfaces.Count; i++)
                {
                    var s = simulation.Surfaces[i];
                    if (s.SurfaceType == OpticalSurfaceType.Portal)
                        PlaceWorldBadge(ref used, cam, (Vector2)s.transform.position + Vector2.down * 0.45f, "虫洞 #" + s.LinkId, Violet);
                    else if (s.SurfaceType == OpticalSurfaceType.GravityWell)
                        PlaceWorldBadge(ref used, cam, (Vector2)s.transform.position + Vector2.down * 0.65f, "黑洞引力", Gold);
                    else if (s.SurfaceType == OpticalSurfaceType.EnergyAmplifier)
                        PlaceWorldBadge(ref used, cam, (Vector2)s.transform.position + Vector2.down * 0.50f, "增能 ×" + s.AmplificationFactor.ToString("F1"), Cyan);
                }
                for (int i = 0; i < simulation.Switches.Count; i++)
                {
                    var sw = simulation.Switches[i];
                    string text = sw.IsActive ? "✓ 开关已开" : (sw.Mode == SwitchMode.Latch ? "锁存开关" : "控门开关");
                    Color accent = sw.IsActive ? Emerald : Amber;
                    PlaceWorldBadge(ref used, cam, (Vector2)sw.transform.position + Vector2.down * 0.48f, text, accent);
                }
                for (int i = 0; i < simulation.Hazards.Count; i++)
                {
                    var h = simulation.Hazards[i];
                    string text = h.IsTriggered ? "⚠ 过载!" : "⚠ 危险核";
                    PlaceWorldBadge(ref used, cam, (Vector2)h.transform.position + Vector2.down * 0.48f, text, Crimson);
                }
                if (simulation.Selected != null && simulation.Selected.Constraints.CanRotate)
                {
                    var sel = simulation.Selected;
                    float deg = Mathf.DeltaAngle(0f, sel.Pose.AngleDeg);
                    PlaceWorldBadge(ref used, cam, sel.Pose.Position + Vector2.up * 0.92f, deg.ToString("F1") + "°", Cyan);
                }
            }
            for (int i = used; i < worldBadges.Count; i++)
                worldBadges[i].Root.gameObject.SetActive(false);
        }

        private static string ShortTargetTag(TargetReceiver r)
        {
            if (r.RequiredColor == LaserColor.None) return "任意靶";
            return (r.ExactColor ? "纯" : "") + r.RequiredColor.ToChineseName().Replace("色", "") + "靶";
        }

        private void PlaceWorldBadge(ref int used, Camera cam, Vector2 worldPos, string text, Color accent)
        {
            Vector3 screen = cam.WorldToScreenPoint(new Vector3(worldPos.x, worldPos.y, 0f));
            if (screen.z < 0f) return;
            Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, screen, uiCam, out Vector2 local)) return;

            if (used == worldBadges.Count)
            {
                var r = Box(worldLayer, "Badge_" + used, 0, 0, 108, 28, new Color32(8, 18, 34, 215), false);
                r.anchorMin = r.anchorMax = r.pivot = Vector2.one * 0.5f;
                var border = AddBorder(r, accent);
                var lbl = Label(r, "", 6, 0, 96, 28, 17, White, TextAnchor.MiddleCenter, true);
                lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                worldBadges.Add(new WorldBadge { Root = r, Bg = r.GetComponent<Image>(), Border = border, Label = lbl });
            }
            var badge = worldBadges[used++];
            badge.Root.gameObject.SetActive(true);
            float w = Mathf.Clamp(text.Length * 19f + 32f, 84f, 184f);
            badge.Root.sizeDelta = new Vector2(w, 30f);
            badge.Root.anchoredPosition = local;
            badge.Label.rectTransform.sizeDelta = new Vector2(w - 14f, 30f);
            badge.Label.text = text;
            badge.Label.color = Color.Lerp(accent, White, 0.52f);
            badge.Border.color = new Color(accent.r, accent.g, accent.b, 0.78f);
        }

        private static void Counter(ref int old, int value, Text label)
        {
            if (old == value) return;
            old = value; label.text = value.ToString();
        }

        public void ToggleTelemetry()
        {
            bool show = !TelemetryVisible;
            telemetry.gameObject.SetActive(show);
            flow.Save.TelemetryEnabled = show;
            nextTelemetryRefresh = 0f;
        }

        private void Suspend()
        {
            if (suspended) return;
            suspended = true;
            previousTimeScale = Time.timeScale;
            wasOverlayActive = overlay && overlay.enabled;
            wasOverlayVisible = wasOverlayActive && overlay.IsVisible;
            wasInputActive = worldInput && worldInput.enabled;
            if (wasOverlayActive) overlay.enabled = false;
            if (wasInputActive) worldInput.enabled = false;
            Time.timeScale = 0f;
        }

        private void Dismiss()
        {
            if (pause) Remove(pause.parent.gameObject);
            pause = null;
            if (victory) victory.Hide();
            if (!suspended) return;
            suspended = false;
            Time.timeScale = previousTimeScale;
            if (worldInput && wasInputActive) worldInput.enabled = true;
            if (overlay && wasOverlayActive)
            {
                overlay.enabled = true;
                if (wasOverlayVisible && overlay.isActiveAndEnabled) overlay.SetVisible(true);
            }
        }

        public void TogglePause()
        {
            if (victory.IsOpen) return;
            if (pause) { Dismiss(); return; }
            Suspend();
            pause = Modal(canvas, "Pause", 750, 526);
            Label(pause, "已暂停", 52, 28, 629, 98, 62, White, TextAnchor.MiddleLeft, true, true);
            Label(pause, "LEVEL " + (loader.Current?.id.ToString("00") ?? "") + "  ·  " + (loader.Current?.title ?? ""), 55, 138, 626, 42, 26, Cyan, TextAnchor.MiddleLeft, true);
            ActionButton(pause, "继续游戏", 54, 214, 640, 76, Dismiss, true, "▶  继续游戏");
            ActionButton(pause, "重新开始", 54, 312, 304, 70, Replay, false, "↺ 重新开始");
            ActionButton(pause, "返回选关", 374, 312, 320, 70, Chapters, false, "❖ 返回选关");
            ActionButton(pause, "主菜单", 54, 404, 640, 68, () => { Dismiss(); flow.OpenMainMenu(); }, false, "← 返回主菜单");
        }

        private void Cleared(LevelClearStats stats)
        {
            var level = loader.Current;
            if (level == null) return;
            // 关卡编辑器在「编辑态」光路连通时不弹出遮挡结算窗，允许继续自由创作！
            if (flow.ActiveMode == PlayModeKind.Editor && editorController && !editorController.IsPlayTestMode)
            {
                editorController.NotifyBeamConnected();
                return;
            }
            if (pause) Dismiss();
            Suspend();
            bool hasNext = false;
            string nextCap = "下一关  →";
            Action advance = () => { Dismiss(); flow.OpenMainMenu(); };
            Action secondaryBack = Chapters;
            switch (flow.ActiveMode)
            {
                case PlayModeKind.Campaign:
                    hasNext = level.id < LevelCatalog.Count;
                    advance = () => { Dismiss(); flow.OpenGameplay(level.id + 1); };
                    break;
                case PlayModeKind.Tutorial:
                    hasNext = true;
                    nextCap = flow.CurrentSubIndex < TutorialAcademyCatalog.Count ? "下一课  →" : "进入基础第1关 →";
                    advance = () => {
                        Dismiss();
                        if (flow.CurrentSubIndex < TutorialAcademyCatalog.Count) flow.OpenTutorial(flow.CurrentSubIndex + 1);
                        else flow.OpenGameplay(1);
                    };
                    break;
                case PlayModeKind.Astral:
                    hasNext = flow.CurrentSubIndex < AstralModeCatalog.Count;
                    advance = () => { Dismiss(); flow.OpenAstral(flow.CurrentSubIndex + 1); };
                    secondaryBack = () => { Dismiss(); OpenAstralSelector(); };
                    break;
                case PlayModeKind.Endless:
                    hasNext = true;
                    nextCap = "下一轮挑战  →";
                    advance = () => { Dismiss(); flow.OpenEndless(false); };
                    break;
                case PlayModeKind.Editor:
                    hasNext = true;
                    nextCap = "✎ 返回编辑";
                    advance = () => { Dismiss(); if (editorController) editorController.ReturnToEditMode(); };
                    secondaryBack = () => { Dismiss(); flow.OpenMainMenu(); };
                    break;
            }
            victory.Show(canvas, level, stats, stats.ReflectionCount, advance, Replay, secondaryBack, hasNext, nextCap);
        }

        private void Replay() { Dismiss(); loader.ResetLevel(); }
        private void Chapters() { Dismiss(); flow.OpenLevelSelect(); }
    }
}
