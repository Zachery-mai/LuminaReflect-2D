// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using Lumina.RenderingVFX;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>关卡 HUD：状态栏、清晰目标清单、世界空间微标、交互式新手教程、过载警报、遥测与暂停。</summary>
    [DefaultExecutionOrder(310), DisallowMultipleComponent, RequireComponent(typeof(LevelLoader), typeof(VictoryPanelUI))]
    public sealed partial class GameplayHUD : MonoBehaviour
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
        private RectTransform frame, worldLayer, tutorial, metrics, telemetry, pause, objectivesPanel, hazardBanner, rotatePill, inventoryBar, modeSwitchBar;
        private Text number, title, chapterTag, reflectionText, segmentsText, movesText, chargeText;
        private Text teachingTitle, teaching, diagnostics, shortHelp, rotateReadout;
        private LevelEditorController editorController;
        private Image hazardBannerBg;
        private RectTransform chargeFill;
        private Button undo, redo, guideButton, hintButton, modeBook;
        private Text mathCaption, telemetryCaption;
        private LevelLoader loader;
        private LaserSimulationManager simulation;
        private GameFlowManager flow;
        private OpticalInputController worldInput;
        private RotationHandleGizmo handle;
        private RectTransform challenge;
        private Text par;
        private int receiverCount, hazardCount;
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
            handle = GetComponent<RotationHandleGizmo>();
            overlay = GetComponent<CGMathOverlayRenderer>();
            victory = GetComponent<VictoryPanelUI>() ?? gameObject.AddComponent<VictoryPanelUI>();
            canvas = CreateCanvas(transform, "Gameplay HUD");
            frame = Frame(canvas);

            // 最底层：世界空间投影微标层（完全不拦截点击）
            worldLayer = Rect(frame, "World badges", 0, 0, 1920, 1080);

            // 光学台只在上下边缘布置工具，所有会随关卡增高的面板集中在右侧。
            var header = GlassPanel(frame, "Status", 24, 24, 1452, 80);
            AstralGraphic.Draw(header, "Compass", Motif.Compass, 21, 16, 48, 48, Gold);
            number = Label(header, "", 90, 4, 200, 38, 19, Gold, TextAnchor.MiddleLeft, true);
            chapterTag = Label(header, "", 90, 40, 196, 32, 18, Muted);
            title = Label(header, "", 280, 0, 470, 80, 32, White, TextAnchor.MiddleLeft, true);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 21;
            title.resizeTextMaxSize = 32;
            changeLayout=Tool(header,"SwitchLayout","切换布局",Motif.Orbit,532,12,198,56,OpenAstralSelector);
            modeBook=Tool(header,"ModeBook","课程目录",Motif.Book,572,11,156,58,OpenModeBook);
            modeBook.gameObject.SetActive(false);
            bossSupport = Tool(header, "BossSupport", "星舰支援", Motif.Orbit, 424, 11, 156, 58, ToggleSupport);
            bossSupport.gameObject.SetActive(false);
            voyageSkill = Tool(header, "VoyageSkill", "自动封存", Motif.Pulse, 592, 11, 156, 58, UseVoyageSkill);
            voyageSkill.gameObject.SetActive(false);
            metrics = Rect(header, "Metrics", 778, 0, 486, 80);
            reflectionText = Metric(metrics, 16, "反射");
            segmentsText = Metric(metrics, 178, "光段");
            movesText = Metric(metrics, 340, "步数");
            Tool(header, "暂停   Esc", "暂停  Esc", Motif.Pause, 1270, 11, 168, 58, TogglePause, true);
            telemetry = Rect(header, "Telemetry", 743, 0, 526, 80);
            diagnostics = Label(telemetry, "", 0, 0, 516, 80, 18, Cyan, TextAnchor.MiddleRight);
            hazardBanner = GlassPanel(header, "Hazard alert", 760, 11, 494, 58, new Color32(82, 14, 24, 246), Crimson, false);
            hazardBannerBg = hazardBanner.GetComponent<Image>();
            Label(hazardBanner, "击中危险核，移开光束后可恢复充能", 10, 0, 474, 58, 22, White, TextAnchor.MiddleCenter, true);
            hazardBanner.gameObject.SetActive(false);

            var rail = GlassPanel(frame, "Mission", 1492, 24, 404, 1032, Surface, new Color(.60f,.74f,1f,.35f));
            AstralGraphic.Draw(rail, "Seal", Motif.Laurel, 24, 25, 40, 40, Gold);
            Label(rail, "本关目标", 76, 20, 190, 50, 28, White, TextAnchor.MiddleLeft, true);
            chargeText = Label(rail, "", 210, 22, 168, 50, 20, Gold, TextAnchor.MiddleRight, true);
            var track = Box(rail, "Charge track", 26, 90, 352, 6, Line, false);
            chargeFill = Box(track, "Charge fill", 0, 0, 0, 6, Gold, false);

            // 编辑器可添加任意数量的接收器，超出视口后仅在目标清单内滚动。
            var viewport = Rect(rail, "Objectives", 18, 117, 368, 252);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            objectivesPanel = Rect(viewport, "Objective rows", 0, 0, 368, 0);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 38;
            scroll.viewport = viewport;
            scroll.content = objectivesPanel;

            tutorial = Rect(rail, "Teaching", 0, 390, 404, 238);
            Box(tutorial, "Rule", 26, 0, 352, 1, Line, false);
            teachingTitle = Label(tutorial, "", 26, 18, 310, 42, 20, Gold, TextAnchor.MiddleLeft, true);
            teaching = Label(tutorial, "", 26, 76, 352, 160, 20, Muted, TextAnchor.UpperLeft);
            teaching.lineSpacing = 1.12f;
            teaching.resizeTextForBestFit = true;
            teaching.resizeTextMinSize = 18;
            teaching.resizeTextMaxSize = 20;
            var close = Box(tutorial, "关闭", 338, 17, 44, 44, White);
            Clickable(close, DismissTutorial, false, true);
            AstralGraphic.Draw(close, "Cross", Motif.Close, 9, 9, 26, 26, Muted);
            challenge = GlassPanel(rail, "Star goal", 24, 652, 356, 148, new Color32(16,29,54,230), Line, false);
            for (int i = 0; i < 3; i++)
            {
                int size = i == 1 ? 44 : 34;
                AstralGraphic.Draw(challenge, "Par star", Motif.Star, 178 + (i - 1) * 51 - size / 2, i == 1 ? 12 : 24, size, size, Gold);
            }
            Label(challenge, "三星目标", 0, 60, 356, 36, 21, White, TextAnchor.MiddleCenter, true);
            par = Label(challenge, "", 6, 95, 344, 37, 18, Muted, TextAnchor.MiddleCenter);
            inventoryBar = Rect(rail, "Inventory bar", 24, 636, 356, 162);
            modeSwitchBar = Rect(rail, "Mode switch bar", 24, 942, 356, 62);
            guideButton = Tool(rail, "操作指南", "指引", Motif.Book, 24, 862, 134, 58, ReopenTutorial);
            hintButton = Tool(rail, "幽灵提示", "幽灵提示", Motif.Hint, 170, 862, 210, 58, RequestHint, false, true);

            var bar = GlassPanel(frame, "Actions", 24, 976, 1452, 80);
            undo = Tool(bar, "撤销", "撤销", Motif.Undo, 10, 12, 132, 56, () => simulation.History.Undo(), true);
            redo = Tool(bar, "重做", "重做", Motif.Redo, 146, 12, 132, 56, () => simulation.History.Redo(), true);
            Tool(bar, "重置   R", "重置  R", Motif.Reset, 282, 12, 156, 56, Replay, true);
            Box(bar, "Left rule", 446, 21, 1, 38, Line, false);
            Box(bar, "Right rule", 1044, 21, 1, 38, Line, false);
            shortHelp = Label(bar, "拖动元件调整位置   ·   拖动白点旋转   ·   松手计步", 456, 0, 578, 80, 19, Muted, TextAnchor.MiddleCenter);
            rotatePill = Rect(bar, "Rotate controls", 458, 12, 576, 56);
            ActionButton(rotatePill, "逆转5度", 10, 6, 92, 44, () => worldInput.RotateSelection(-1), false, "−5°");
            ActionButton(rotatePill, "微逆转", 110, 6, 96, 44, () => worldInput.RotateSelection(-1, true), false, "−0.5°");
            rotateReadout = Label(rotatePill, "", 210, 0, 156, 56, 23, Cyan, TextAnchor.MiddleCenter, true);
            ActionButton(rotatePill, "微顺转", 370, 6, 96, 44, () => worldInput.RotateSelection(1, true), false, "+0.5°");
            ActionButton(rotatePill, "顺转5度", 474, 6, 92, 44, () => worldInput.RotateSelection(1), false, "+5°");
            rotatePill.gameObject.SetActive(false);
            mathCaption = Tool(bar, "原理视图   Tab", "原理视图  Tab", Motif.Angle, 1058, 12, 208, 56,
                () => { if (overlay) overlay.Toggle(); }, true).GetComponentInChildren<Text>();
            telemetryCaption = Tool(bar, "遥测   F1", "遥测  F1", Motif.Pulse, 1274, 12, 166, 56,
                ToggleTelemetry, true).GetComponentInChildren<Text>();

            blockWorld = BlocksWorld;
            Subscribe();
            if (loader.Current != null) Loaded(loader.Current);
        }

        private static Text Metric(Transform parent, float x, string caption)
        {
            Box(parent, "Divider", x - 16, 18, 2, 50, Line, false);
            Label(parent, caption, x, 8, 76, 66, 22, Muted);
            return Label(parent, "0", x + 64, 4, 80, 72, 30, White, TextAnchor.MiddleLeft, true, true);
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
                worldInput.ResetRequested += Replay;
                worldInput.BoardPressed += AimAtBoard;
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
            if (worldInput)
            {
                worldInput.ResetRequested -= Replay;
                worldInput.BoardPressed -= AimAtBoard;
            }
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

        /// <summary>指引只在侧栏预留区域内排版，关闭后可从底部指引按钮重新打开。</summary>
        private void ApplyTeachingCard(string headerText, string bodyText, bool show)
        {
            teachingTitle.text = headerText;
            SetParagraph(teaching, bodyText);
            tutorial.gameObject.SetActive(show && !string.IsNullOrWhiteSpace(bodyText));
        }

        private void RequestHint()
        {
            if (Editing || (simulation.Challenge != null && TrialHint())) return;
            if (loader.Voyage != null && !tipGiven)
            {
                tipGiven=true;
                simulation.Rules.MarkHintUsed();
                ApplyTeachingCard("远征提示",VoyageTip(),true);
                ReplaceCaption(hintButton,"幽灵提示");
                return;
            }
            if (loader.Inventory.Count>0)
            {
                foreach (var item in loader.Inventory)
                {
                    if (item.IsPlaced) continue;
                    ApplyTeachingCard("背包指引","点击背包中带“+”的元件，将它们全部放入场景，再查看幽灵提示。",true);
                    return;
                }
            }
            var target = loader.ShowHint();
            if (!target)
            {
                if (loader.Voyage!=null) ApplyTeachingCard("任务提示",loader.Voyage.Advice,true);
                if (routePanel) ApplyTeachingCard("光路已对齐", "元件已对齐，请等待机关响应和接收器充能。", true);
                return;
            }
            simulation.Select(target);
            string header = routePanel ? "幽灵提示 · " + loader.Current.routes[loader.HintRoute].name : "幽灵提示";
            ApplyTeachingCard(header, "虚线标出了所选元件的参考位置和角度。将元件与虚线对齐。", true);
        }

        private void ReopenTutorial()
        {
            onboardingDismissed = false;
            coachingStage=0;
            if (loader.Current == null) return;
            if (loader.Voyage != null)
            {
                ApplyTeachingCard("关卡指引 · " + loader.Current.chapter, loader.Current.tutorial, true);
                OpenBriefing(true);
                return;
            }
            if (flow.ActiveMode == PlayModeKind.Tutorial && flow.CurrentSubIndex == 1)
            {
                onboardingStep = 0;
                RefreshOnboardingCopy();
            }
            else
            {
                ApplyTeachingCard("关卡指引 · " + loader.Current.chapter, loader.Current.tutorial, true);
            }
        }

        private void Loaded(LevelData level)
        {
            Dismiss();
            switch (flow.ActiveMode)
            {
                case PlayModeKind.Trial:
                    number.text = $"TRIAL {flow.CurrentSubIndex:00} / {TrialCatalog.Count:00}";
                    break;
                case PlayModeKind.Tutorial:
                    number.text = "TRAINING " + flow.CurrentSubIndex.ToString("00") + " / " + TutorialAcademyCatalog.Count.ToString("00");
                    break;
                case PlayModeKind.Voyage:
                    number.text = $"VOYAGE {flow.CurrentSubIndex:00} / {VoyageCatalog.Count:00}";
                    break;
                case PlayModeKind.Endless:
                    number.text = $"第 {level.id-299} 轮   ·   连胜 {flow.EndlessStreak}";
                    break;
                case PlayModeKind.Editor:
                    number.text = "EDITOR";
                    break;
                default:
                    number.text = "LEVEL " + level.id.ToString("00") + " / " + LevelCatalog.Count;
                    break;
            }
            chapterTag.text = level.chapter;
            if (flow.ActiveMode==PlayModeKind.Campaign)
            {
                number.text = $"LEVEL {flow.CurrentLevel:00} / {LevelCatalog.Count}";
                chapterTag.text = (flow.IsRift ? "秘境" : "经典") + " · " + level.chapter;
            }
            title.text = flow.Learning ? TutorialAcademyCatalog.ShortTitle(level) : level.title;
            bool endless=flow.ActiveMode==PlayModeKind.Endless;
            if (endless) chapterTag.text=$"挑战码  {flow.EndlessSeed:D6}";
            modeBook.gameObject.SetActive(flow.Learning || endless);
            if (flow.Learning || endless)
            {
                ReplaceCaption(modeBook,endless ? "挑战记录" : "课程目录");
                ((RectTransform)modeBook.transform).anchoredPosition=new Vector2(loader.Voyage is IVoyageSkill ? 502 : 650,-40);
            }
            coachingStage=0;
            bool basic = flow.ActiveMode==PlayModeKind.Campaign;
            changeLayout.gameObject.SetActive(basic);
            changeLayout.name=flow.IsRift ? "AstralList" : "SwitchLayout";
            title.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,basic ? 245 : flow.Learning && loader.Voyage is IVoyageSkill ? 140 : loader.Voyage != null ? 212 : 470);
            onboardingDismissed = false;
            onboardingStep = 0;
            initialMirrorAngle = simulation.Optics.Count > 0 ? simulation.Optics[0].Pose.AngleDeg : 0f;

            // 交互式 3 步新手引导仅在「新手训练营 T01」运行；其余关卡显示精简自适应指引卡
            if (flow.ActiveMode == PlayModeKind.Tutorial && flow.CurrentSubIndex == 1)
                RefreshOnboardingCopy();
            else
                ApplyTeachingCard("关卡指引 · " + level.chapter, level.tutorial, !string.IsNullOrWhiteSpace(level.tutorial));

            // 编辑器模式挂载可视化工具条
            if (flow.ActiveMode == PlayModeKind.Editor)
            {
                if (!editorController) editorController = gameObject.AddComponent<LevelEditorController>();
                editorController.Attach(frame, loader);
            }
            else if (editorController) editorController.Detach();

            RebuildInventoryBar();
            RebuildModeSwitchBar();
            // 基础战役无需切关栏，操作按钮贴齐底部。
            float y = modeSwitchBar.gameObject.activeSelf ? -862 : -948;
            foreach (var button in new[] { guideButton, hintButton })
            {
                var r = (RectTransform)button.transform;
                r.anchoredPosition = new Vector2(r.anchoredPosition.x, y - r.sizeDelta.y * .5f);
            }
            challenge.gameObject.SetActive(loader.Inventory.Count == 0 && simulation.Challenge == null);
            par.text = $"{level.parMoves} 步内完成，且不使用幽灵提示";
            RebuildObjectiveRows();
            BuildTrialControls();
            BuildRouteControls(level);
            BuildVoyageControls();
            BuildRoundProgress(level);
            if (flow.ActiveMode==PlayModeKind.Editor) challenge.gameObject.SetActive(false);
            hintButton.gameObject.SetActive(!Editing);
            telemetry.gameObject.SetActive(flow.Save.TelemetryEnabled);
            nextTelemetryRefresh = 0f;
            lastCharge = lastReflections = lastMoves = lastTargets = lastSegments = -1;
            if (simulation.Rules.LastClear is LevelClearStats result) Cleared(result);
            else if (!flow.Learning && loader.Voyage != null && !ReferenceEquals(briefedLevel,level)) OpenBriefing(false);
            briefedLevel = level;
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
            Label(inventoryBar, "星穹背包", 2, 0, 132, 38, 20, Gold, TextAnchor.MiddleLeft, true);
            Label(inventoryBar, $"三星 · {loader.Current.parMoves} 步内且不用提示",138,0,216,38,17,Gold,TextAnchor.MiddleRight);

            for (int i = 0; i < slots.Count; i++)
            {
                int idx = i;
                var slot = slots[i];
                string name = LevelEditorController.OpticName(slot.Spec);
                string cap = (slot.IsPlaced ? "✓ " : "+ ") + name;
                var btn = ActionButton(inventoryBar, "Inv_" + i, (i % 2) * 184, 46 + (i / 2) * 58, 172, 50, () => {
                    if (slot.IsPlaced && simulation.Selected == slot.Placed) loader.RecallToInventory(slot.Placed);
                    else loader.SpawnFromInventory(idx);
                }, !slot.IsPlaced, cap);
                btn.GetComponentInChildren<Text>().fontSize = 18;

            }

        }

        private void RebuildModeSwitchBar()
        {
            if (!modeSwitchBar) return;
            for (int i = modeSwitchBar.childCount - 1; i >= 0; i--)
            {
                var child = modeSwitchBar.GetChild(i);
                if (child.name != "Border") Remove(child.gameObject);
            }
            bool show = (flow.Learning && !(loader.Current.routes?.Length>0) && loader.Voyage==null) ||
                flow.IsRift || flow.ActiveMode == PlayModeKind.Trial;
            modeSwitchBar.gameObject.SetActive(show);
            if (!show) return;
            if (flow.ActiveMode == PlayModeKind.Trial)
            {
                int n = flow.CurrentSubIndex;
                ActionButton(modeSwitchBar,"TrialPrev",0,0,84,60,() => flow.OpenTrial(n-1),false,"←").interactable = n > 1;
                Tool(modeSwitchBar,"试炼星图","试炼星图",Motif.Orbit,94,0,168,60,Chapters);
                ActionButton(modeSwitchBar,"TrialNext",272,0,84,60,() => flow.OpenTrial(n+1),false,"→").interactable = n < TrialCatalog.Count;
                return;
            }
            int max = TutorialAcademyCatalog.Count;
            int cur = flow.CurrentSubIndex;
            if (flow.IsRift)
            {
                ActionButton(modeSwitchBar, "Classic",0,0,171,60,Chapters,false,"关卡选择");
                ActionButton(modeSwitchBar, "RiftHelp",183,0,173,60,ShowRiftGuide,false,"器件说明");
                return;
            }
            var tPrev = ActionButton(modeSwitchBar, "ModePrev", 0, 0, 172, 60, () => flow.OpenTutorial(cur - 1), false, "◀ 上一课");
            tPrev.interactable = cur > 1;
            var tNext = ActionButton(modeSwitchBar, "ModeNext", 184, 0, 172, 60, () => flow.OpenTutorial(cur + 1), false, "下一课 ▶");
            tNext.interactable = cur < max;
        }

        private void OpenAstralSelector()
        {
            if (victory.IsOpen || briefPanel) return;
            if (pause) Dismiss();
            Suspend();
            int id=flow.CurrentLevel;
            pause=Modal(canvas,"AstralSelect",920,474);
            Label(pause,$"基础 {id:00}   ·   选择布局",48,35,630,62,38,White,TextAnchor.MiddleLeft,true);
            ActionButton(pause,"关闭秘境选关",703,38,168,56,Dismiss,false,"返回");
            Label(pause,"任一布局通关即可。选择布局后，本关将从头开始。",50,115,810,48,23,Muted);
            for(int i=0;i<2;i++)
            {
                bool rift=i==1;
                var data=rift?CampaignLayout.Rift(id):LevelCatalog.Read(id);
                var card=Box(pause,rift?"EnterRift":"EnterClassic",48+i*422,194,400,221,White);
                Clickable(card,()=>{Dismiss(); if(rift)flow.OpenAstral(id);else flow.OpenGameplay(id);});
                Label(card,rift?"秘境":"经典",22,10,135,42,20,rift?Violet:Cyan);
                Label(card,LevelSelectUI.StarText(flow.Save.LayoutStars(id,rift)),220,10,154,42,22,Gold,TextAnchor.MiddleRight);
                Label(card,data.title,22,51,360,55,29,White,TextAnchor.MiddleLeft,true);
                var text=Label(card,data.tutorial,22,113,357,94,18,Muted,TextAnchor.UpperLeft);
                text.resizeTextForBestFit=true;
                text.resizeTextMinSize=15;
                text.resizeTextMaxSize=18;
                SetParagraph(text, data.tutorial);
            }
        }

        private void RefreshOnboardingCopy()
        {
            switch (onboardingStep)
            {
                case 0:
                    ApplyTeachingCard("第 1 步 · 选中平面镜",
                        "点击中央的平面镜，找到白色圆点。\n按 Tab 查看原理，按 R 重置。", true);
                    break;
                case 1:
                    ApplyTeachingCard("第 2 步 · 旋转平面镜",
                        "拖动白色圆点、滚动鼠标滚轮或使用底部的角度按钮，让红光射向上方的接收器。", true);
                    break;
                default:
                    ApplyTeachingCard("第 3 步 · 保持照射",
                        "让红光持续照射上方的接收器，直到充能环蓄满。按住 Shift 滚动滚轮可微调 0.5°。", true);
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
                string caption = ReceiverTitle(r);
                if (simulation.Challenge?.Synchronized == true)
                    caption = (r.Surface.SurfaceId == 80 ? "上路" : "下路") + " · 纯黄光";
                if (flow.IsCore && flow.TrialPhase == 1)
                    caption = (r.transform.position.x < 0 ? "左" : r.transform.position.x > 0 ? "右" : "上") + "侧白光封印";
                if (!flow.IsCore && simulation.Challenge?.Synchronized != true)
                    foreach (var other in simulation.Receivers)
                    {
                        if (r == other || other.RequiredColor != r.RequiredColor) continue;
                        if (flow.ActiveMode == PlayModeKind.Editor)
                            caption = $"{i + 1} 号 · " + caption;
                        else
                        {
                            var delta = r.transform.position - other.transform.position;
                            string side = Mathf.Abs(delta.x) > Mathf.Abs(delta.y)
                                ? (delta.x < 0 ? "左侧" : "右侧") : (delta.y > 0 ? "上路" : "下路");
                            caption = side + " · " + caption;
                        }
                        break;
                    }
                AddObjectiveRow(count++, ReceiverColor(r), caption);
            }
            for (int i = 0; i < simulation.Switches.Count; i++)
            {
                var sw = simulation.Switches[i];
                Color c = sw.RequiredColor == LaserColor.None ? Cyan : sw.RequiredColor.ToUnityColor();
                string modeLabel = LightName(sw.RequiredColor) + (sw.Mode == SwitchMode.Latch ? "锁存开关" : "开关");
                if (flow.IsCore && flow.TrialPhase == 4)
                    modeLabel = sw.transform.position.x < 0 ? "左侧绿光锁" : "右侧绿光锁";
                if (flow.ActiveMode == PlayModeKind.Campaign && loader.Current.routes?.Length > 0 && simulation.Switches.Count == 2)
                    modeLabel = (sw.transform.position.y > 0 ? "上路 · " : "下路 · ") + modeLabel;
                AddObjectiveRow(count++, c, modeLabel);
            }
            if (simulation.Hazards.Count > 0)
                AddObjectiveRow(count++, Crimson, "避开危险核 × " + simulation.Hazards.Count);

            receiverCount = simulation.Receivers.Count;
            hazardCount = simulation.Hazards.Count;
            float height = count * 42f;
            float viewHeight = Mathf.Clamp(height, 42f, 252f);
            ((RectTransform)objectivesPanel.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, viewHeight);
            tutorial.anchoredPosition = new Vector2(0, -153 - viewHeight);
            objectivesPanel.parent.GetComponent<ScrollRect>().StopMovement();
            objectivesPanel.anchoredPosition = Vector2.zero;
            objectivesPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            objectivesPanel.gameObject.SetActive(count > 0);
        }

        private void AddObjectiveRow(int index, Color dotColor, string caption)
        {
            float y = index * 42f;
            var root = Rect(objectivesPanel, "ObjRow_" + index, 2, y, 364, 40);
            var dotRect = Rect(root, "Dot", 2, 9, 22, 22);
            var dot = dotRect.gameObject.AddComponent<Image>();
            dot.sprite = DotSprite();
            dot.color = dotColor;
            dot.raycastTarget = false;
            var cap = Label(root, caption, 32, 0, 218, 40, 18, White);
            cap.resizeTextForBestFit = true;
            cap.resizeTextMinSize = 14;
            cap.resizeTextMaxSize = 18;
            var status = Label(root, "", 248, 0, 110, 40, 17, Muted, TextAnchor.MiddleRight, true);
            objectiveRows.Add(new ObjectiveRow { Root = root, Dot = dot, Caption = cap, Status = status });
        }

        private static Color ReceiverColor(TargetReceiver r) =>
            r.RequiredColor == LaserColor.None ? Cyan : r.RequiredColor.ToUnityColor();

        /// <summary>直接说明所需光色，避免把颜色组成误当成必须使用的光源数量。</summary>
        private static string LightName(LaserColor color) =>
            color == LaserColor.None ? "任意光色" : color.ToChineseName().Replace("色", "光");

        private static string ReceiverTitle(TargetReceiver r)
        {
            string light = ShortTargetTag(r);
            return r.MinRequiredEnergy > 0f
                ? $"{light} · 能量 ≥ {r.MinRequiredEnergy * 100f:0.#}%"
                : light + "接收器";
        }

        private void Update()
        {
            if (!canvas) return;
            var input = keys.ReadFrame();
            if (briefPanel) { if (input.Escape) Dismiss(); else TickBriefing(); return; }
            if (victory.Watching && input.Escape) { victory.EndReplay(); return; }
            if (input.Escape && !victory.IsOpen) TogglePause();
            if (input.F1 && !suspended) ToggleTelemetry();
            if (loader.Voyage is IVoyageSkill)
                showSkillHelp=!suspended && input.HasMouse && RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)voyageSkill.transform,input.MousePosition,
                    canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera);
        }

        private void LateUpdate()
        {
            if (!simulation || !canvas) return;
            if (victory.Watching) return;
            if (flow.ActiveMode==PlayModeKind.Editor && hintButton.gameObject.activeSelf==Editing)
                hintButton.gameObject.SetActive(!Editing);
            if (flow.Learning && !suspended && !onboardingDismissed && !simulation.Rules.UsedHint) CoachLesson();
            if (simulation.Challenge != null) UpdateTrialControls();
            if (routePanel) UpdateRouteMeters();
            if (voyagePanel) UpdateVoyage();
            if (receiverCount != simulation.Receivers.Count || hazardCount != simulation.Hazards.Count)
                RebuildObjectiveRows();
            var stats = simulation.LastResult?.Stats;
            bool blind = simulation.Challenge != null && (simulation.Challenge.Hidden || simulation.Challenge.InFlight);
            Counter(ref lastReflections, blind ? 0 : stats?.ReflectionCount ?? 0, reflectionText);
            Counter(ref lastSegments, blind ? 1 : stats?.TotalSegments ?? 0, segmentsText);
            Counter(ref lastMoves, simulation.History.MoveCount, movesText);
            SetHistoryState(undo, simulation.History.CanUndo);
            SetHistoryState(redo, simulation.History.CanRedo);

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
                    var trial = simulation.Challenge;
                    if (blind) { row.Status.text = trial.Hidden ? "待发射" : "传播中"; row.Status.color = Muted; }
                    else if (trial != null && trial.Synchronized && !r.IsLit && (r.Surface.SurfaceId == 80 ? trial.PathA : trial.PathB) > 0)
                    {
                        row.Status.text = trial.Aligned ? "同步中" : "已命中";
                        row.Status.color = Gold;
                    }
                    else if (loader.Voyage is VoyageClimax v && v.Linked && !r.IsLit)
                    {
                        row.Status.text = flow.CurrentSubIndex==8 ? "已锁定" : "光轨就绪";
                        row.Status.color = Gold;
                    }
                    else if (r.IsCharged) { row.Status.text = "已充满"; row.Status.color = Emerald; }
                    else if (r.IsBlockedByHazard) { row.Status.text = "过载中"; row.Status.color = Crimson; }
                    else if (r.IsWrongColorLit) { row.Status.text = "光色不符"; row.Status.color = Amber; }
                    else if (r.IsUnderpowered) { row.Status.text = "能量不足"; row.Status.color = Amber; }
                    else if (r.ChargeProgress > 0.01f) { row.Status.text = Mathf.Min(99, Mathf.RoundToInt(r.ChargeProgress * 100f)) + "%"; row.Status.color = Cyan; }
                    else { row.Status.text = "未点亮"; row.Status.color = Muted; }
                }
            }
            for (int i = 0; i < simulation.Switches.Count && rowIdx < objectiveRows.Count; i++)
            {
                var sw = simulation.Switches[i];
                var row = objectiveRows[rowIdx++];
                row.Status.text = sw.IsActive ? "已激活" : "待照射";
                row.Status.color = sw.IsActive ? Emerald : Muted;
            }
            if (simulation.Hazards.Count > 0 && rowIdx < objectiveRows.Count)
            {
                var row = objectiveRows[rowIdx++];
                row.Status.text = blind ? "待检测" : simulation.AnyHazardTriggered ? "已过载" : "安全";
                row.Status.color = blind ? Muted : simulation.AnyHazardTriggered ? Crimson : Emerald;
            }

            // 危险核过载顶部红光脉冲横幅
            bool danger = simulation.AnyHazardTriggered;
            metrics.gameObject.SetActive(!TelemetryVisible && !danger);
            diagnostics.enabled = !danger;
            mathCaption.color = simulation.Challenge?.Rule == ChallengeRule.Blind ? Muted :
                overlay && overlay.IsVisible ? Cyan : White;
            telemetryCaption.color = TelemetryVisible ? Cyan : White;
            if (hazardBanner.gameObject.activeSelf != danger) hazardBanner.gameObject.SetActive(danger);
            if (danger)
            {
                float flash = 0.72f + 0.25f * Mathf.Sin(Time.unscaledTime * 12f);
                hazardBannerBg.color = new Color(0.45f * flash, 0.06f, 0.11f, 0.94f);
            }

            int percent = targets == 0 ? 0 : charged == targets ? 100 : Mathf.Min(99, Mathf.RoundToInt(100 * progress / targets));
            int targetState = targets * 100 + charged;
            if (percent != lastCharge || targetState != lastTargets)
            {
                lastCharge = percent; lastTargets = targetState;
                chargeText.text = targets == 0 ? "请添加接收器" : charged + " / " + targets + "   ·   " + percent + "%";
                chargeFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 352f * percent / 100f);
                chargeFill.GetComponent<Image>().color = danger ? Crimson : charged == targets && targets > 0 ? Emerald : Cyan;
            }

            if (TelemetryVisible && Time.unscaledTime >= nextTelemetryRefresh)
            {
                nextTelemetryRefresh = Time.unscaledTime + .17f;
                diagnostics.text = (simulation.Backend == TraceBackend.Physics2D ? "Physics2D" : "Analytical2D") +
                    "    " + simulation.LastTraceTimeUs.ToString("F1") + " µs    ·    缓存命中率 " + simulation.CacheHitRate.ToString("P1") +
                    "\n重算帧   " + simulation.RecomputedFrames + " / " + simulation.TotalFrames;
            }

            bool showRotate = !suspended && simulation.Selected != null && simulation.Selected.Constraints.CanRotate;
            shortHelp.enabled = !showRotate;
            if (rotatePill)
            {
                if (rotatePill.gameObject.activeSelf != showRotate) rotatePill.gameObject.SetActive(showRotate);
                if (showRotate)
                    rotateReadout.text = "角度 " + Mathf.DeltaAngle(0f, simulation.Selected.Pose.AngleDeg).ToString("F1") + "°";
            }

            UpdateWorldBadges();
        }

        private static void SetHistoryState(Button button, bool available)
        {
            if (button.interactable == available) return;
            button.interactable = available;
            button.GetComponentInChildren<Text>().color = available ? White : Muted;
            button.GetComponentInChildren<AstralGraphic>().color = available ? Gold : Muted;
        }

        private void UpdateWorldBadges()
        {
            Camera cam = worldInput && worldInput.WorldCamera ? worldInput.WorldCamera : Camera.main;
            int used = 0;
            if (cam && !suspended && (!overlay || !overlay.IsVisible))
            {
                ReserveGeometry(cam);
                for (int i = 0; i < simulation.Receivers.Count; i++)
                {
                    // 第八关的接收器就是反击按钮，光色已在右侧列出，核心与装甲环内不再叠文字。
                    if (bossSupport.gameObject.activeSelf) continue;
                    var r = simulation.Receivers[i];
                    string text = r.IsCharged ? ShortTargetTag(r) + " · 已满" :
                        r.IsBlockedByHazard ? "过载中" :
                        r.IsWrongColorLit ? "需要" + ShortTargetTag(r) :
                        r.IsUnderpowered ? "能量不足" : ShortTargetTag(r);
                    Color accent = r.IsCharged ? Emerald : r.IsBlockedByHazard ? Crimson :
                        (r.IsWrongColorLit || r.IsUnderpowered) ? Amber : ReceiverColor(r);
                    PlaceWorldBadge(ref used, cam, (Vector2)r.transform.position, text, accent);
                }
                for (int i = 0; i < simulation.Surfaces.Count; i++)
                {
                    var s = simulation.Surfaces[i];
                    if (simulation.Challenge?.Rule == ChallengeRule.Coupled && (s.SurfaceId == 10 || s.SurfaceId == 11))
                        PlaceWorldBadge(ref used, cam, (Vector2)s.transform.position,
                            s.SurfaceId == 10 ? "主镜 · 可调" : "从镜 · 联动", s.SurfaceId == 10 ? Gold : Cyan, -85);
                    else if (s.SurfaceType == OpticalSurfaceType.Portal)
                        PlaceWorldBadge(ref used, cam, (Vector2)s.transform.position, "虫洞 #" + s.LinkId, Violet, -78);
                    else if (s.SurfaceType == OpticalSurfaceType.GravityWell)
                        PlaceWorldBadge(ref used, cam, (Vector2)s.transform.position, "黑洞引力", Gold, -73);
                    else if (s.SurfaceType == OpticalSurfaceType.EnergyAmplifier)
                        PlaceWorldBadge(ref used, cam, (Vector2)s.transform.position, "增能 ×" + s.AmplificationFactor.ToString("F1"), Cyan);
                    else if (routePanel && s.SurfaceType == OpticalSurfaceType.PlaneMirror &&
                        !Mathf.Approximately(s.Reflectivity,RayTraceSettings.DefaultReflectivity))
                        PlaceWorldBadge(ref used,cam,s.transform.position,"反射率 " + Mathf.RoundToInt(100*s.Reflectivity) + "%",
                            s.Reflectivity > RayTraceSettings.DefaultReflectivity ? Cyan : Gold,-81);
                }
                for (int i = 0; i < simulation.Switches.Count; i++)
                {
                    var sw = simulation.Switches[i];
                    string text = sw.IsActive ? "已激活" : (sw.Mode == SwitchMode.Latch ? "锁存开关" : LightName(sw.RequiredColor) + "开关");
                    Color accent = sw.IsActive ? Emerald : Amber;
                    PlaceWorldBadge(ref used, cam, (Vector2)sw.transform.position, text, accent);
                }
                for (int i = 0; i < simulation.Hazards.Count; i++)
                {
                    var h = simulation.Hazards[i];
                    string text = h.IsTriggered ? "已过载" : "危险核";
                    PlaceWorldBadge(ref used, cam, (Vector2)h.transform.position, text, Crimson);
                }
                if (simulation.Selected != null && simulation.Selected.Constraints.CanRotate)
                {
                    var sel = simulation.Selected;
                    float deg = Mathf.DeltaAngle(0f, sel.Pose.AngleDeg);
                    PlaceWorldBadge(ref used, cam, sel.Pose.Position, deg.ToString("F1") + "°", Cyan, 105);
                }
            }
            for (int i = used; i < worldBadges.Count; i++)
                worldBadges[i].Root.gameObject.SetActive(false);
        }

        private static string ShortTargetTag(TargetReceiver r)
        {
            if (r.RequiredColor == LaserColor.None) return "任意光色";
            return (r.ExactColor ? "纯" : "") + LightName(r.RequiredColor);
        }

        private readonly List<Rect> occupied = new List<Rect>(48);
        private Vector2 boardOrigin;
        private float worldUnitsPerPixel;
        private Rect badgeArea;

        /// <summary>将物体边界投影到安全画框的局部坐标，保留手柄和元件本体的可见区域。</summary>
        private void ReserveGeometry(Camera cam)
        {
            occupied.Clear();
            // 关卡相机是无旋转的正交投影。每帧只需测一次画框到世界坐标的缩放。
            boardOrigin = Project(cam, Vector2.zero);
            worldUnitsPerPixel = 1f / Mathf.Max(.001f, Project(cam, Vector2.right).x - boardOrigin.x);
            var area = OpticalBenchFraming.PlayArea(flow.ActiveMode == PlayModeKind.Editor);
            badgeArea = new Rect(area.x - 960, 540 - area.yMax, area.width, area.height);
            if (loader.Voyage is VoyageClimax battle && battle.ShowSupport)
            {
                for (int pad=1;pad<=4;pad++)
                    occupied.Add(new Rect(Project(cam,VoyageClimax.PadPosition(pad))-Vector2.one*50,Vector2.one*100));
            }
            foreach (var part in simulation.Surfaces)
            {
                if (!part.Shape || !part.Shape.enabled) continue;
                var bounds = part.Shape.bounds;
                // 引力场外圈是透明的，标注只需避开黑洞核心。
                if (part.SurfaceType == OpticalSurfaceType.GravityWell)
                    bounds = new Bounds(part.transform.position, Vector3.one * (2 * part.EventHorizonRadius + .16f));
                Vector2 a = Project(cam, bounds.min), b = Project(cam, bounds.max);
                occupied.Add(new Rect(a.x - 3, a.y - 3, b.x - a.x + 6, b.y - a.y + 6));
            }
            foreach (var source in simulation.Emitters)
            {
                var center = Project(cam, source.transform.position);
                occupied.Add(new Rect(center.x - 42, center.y - 27, 84, 54));
            }
            if (routePanel)
            {
                foreach (var optic in simulation.Optics)
                {
                    var c = optic.Constraints;
                    if (c.MoveMode != MoveConstraintMode.Rail) continue;
                    var a = Project(cam,c.RailStart);
                    var b = Project(cam,c.RailEnd);
                    occupied.Add(new Rect(Vector2.Min(a,b) - Vector2.one*9,Vector2.Max(a,b)-Vector2.Min(a,b)+Vector2.one*18));
                }
            }
            var sel = simulation.Selected;
            if (sel && sel.Constraints.CanRotate && handle)
            {
                var point = Project(cam, handle.HandlePosition(sel));
                occupied.Add(new Rect(point.x - 15, point.y - 15, 30, 30));
            }
        }

        private Vector2 Project(Camera cam, Vector2 position)
        {
            var point = cam.WorldToScreenPoint(position);
            Camera ui = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, point, ui, out var local);
            return local;
        }

        /// <summary>从目标附近逐次尝试下、上、左右。密集区域放不下时让出光学台，状态仍可在任务栏中查看。</summary>
        private bool TryBadgePosition(Vector2 anchor, float width, float preferredY, out Vector2 point)
        {
            point = anchor;
            for (int i = 0; i < 8; i++)
            {
                float h = Mathf.Abs(preferredY) + (i >= 4 ? 32 : 0);
                float dx = width * .5f + (i >= 4 ? 76 : 42);
                int side = i % 4;
                var delta = side < 2 ? new Vector2(0, h * Mathf.Sign(preferredY) * (side == 0 ? 1 : -1))
                                     : new Vector2(side == 2 ? dx : -dx, 0);
                var center = anchor + delta;
                var candidate = new Rect(center.x - width * .5f - 3, center.y - 18, width + 6, 36);
                if (!badgeArea.Contains(candidate.min) || !badgeArea.Contains(candidate.max)) continue;
                bool free = true;
                foreach (var other in occupied)
                    if (candidate.Overlaps(other)) { free = false; break; }
                if (!free) continue;
                var world = new Rect((candidate.min - boardOrigin) * worldUnitsPerPixel, candidate.size * worldUnitsPerPixel);
                if (loader.Voyage?.Hunt.OverlapsCrystal(world) == true) continue;
                if (simulation.Challenge?.Hidden != true && CGMathOverlayRenderer.CrossesBeam(world, simulation.LastResult)) continue;
                point = center;
                occupied.Add(candidate);
                return true;
            }
            return false;
        }

        private void PlaceWorldBadge(ref int used, Camera cam, Vector2 worldPos, string text, Color accent, float offset = -54)
        {
            float w = Mathf.Clamp(text.Length * 18f + 26f, 78f, 184f);
            if (!TryBadgePosition(Project(cam, worldPos), w, offset, out var local)) return;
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

            badge.Root.sizeDelta = new Vector2(w, 30f);
            badge.Root.anchoredPosition = new Vector2(Mathf.Round(local.x), Mathf.Round(local.y));
            badge.Label.rectTransform.sizeDelta = new Vector2(w - 14f, 30f);
            badge.Label.text = text;
            badge.Label.color = Color.Lerp(accent, White, 0.64f);
            badge.Border.color = new Color(accent.r, accent.g, accent.b, 0.56f);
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
            if (briefPanel) Remove(briefPanel.parent.gameObject);
            briefPanel = null;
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
            if (victory.IsOpen || briefPanel) return;
            if (pause) { Dismiss(); return; }
            Suspend();
            pause = Modal(canvas, "Pause", 750, 526);
            Label(pause, "已暂停", 52, 28, 629, 98, 62, White, TextAnchor.MiddleLeft, true, true);
            Label(pause, number.text + "  ·  " + title.text, 55, 138, 626, 42, 26, Cyan, TextAnchor.MiddleLeft, true);
            ActionButton(pause, "继续游戏", 54, 214, 640, 76, Dismiss, true, "▶  继续游戏");
            if (Editing)
                Label(pause,"编辑中的蓝图可通过工具栏保存。",54,312,640,70,22,Gold,TextAnchor.MiddleCenter);
            else
            {
                ActionButton(pause, "重新开始", 54, 312, 304, 70, Replay, false, flow.IsCore ? "重试本阶段" : "重新开始");
                if (flow.ActiveMode==PlayModeKind.Editor)
                    ActionButton(pause,"返回编辑",374,312,320,70,()=>{ Dismiss(); editorController.ReturnToEditMode(); });
                else
                    ActionButton(pause,"返回选关",374,312,320,70,Chapters,false,Destination);
            }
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
            simulation.Select(null);
            loader.Styler.ClearHint();
            if (routePanel && flow.CompletedRoute.HasValue)
            {
                BuildRouteControls(level);
                int actual = flow.CompletedRoute.Value.Index;
                if (actual >= 0) ChooseRoute(actual,false);
            }
            Suspend();
            bool hasNext = false;
            string nextCap = "下一关  →";
            Action advance = () => { Dismiss(); flow.OpenMainMenu(); };
            Action secondaryBack = Chapters;
            switch (flow.ActiveMode)
            {
                case PlayModeKind.Trial:
                    hasNext = flow.CurrentSubIndex < TrialCatalog.Count || flow.HasNextPhase;
                    nextCap = flow.HasNextPhase ? "下一阶段  →" : "下一试炼  →";
                    advance = () => {
                        Dismiss();
                        if (flow.HasNextPhase) flow.AdvanceTrialPhase();
                        else flow.OpenTrial(flow.CurrentSubIndex + 1);
                    };
                    break;
                case PlayModeKind.Campaign:
                    hasNext = flow.CurrentLevel < LevelCatalog.Count;
                    advance = () => { Dismiss(); flow.OpenRecommended(flow.CurrentLevel + 1); };
                    break;
                case PlayModeKind.Tutorial:
                    hasNext = true;
                    nextCap = flow.CurrentSubIndex < TutorialAcademyCatalog.Count ? "下一课  →" : "进入基础模式 →";
                    advance = () => {
                        Dismiss();
                        if (flow.CurrentSubIndex < TutorialAcademyCatalog.Count) flow.OpenTutorial(flow.CurrentSubIndex + 1);
                        else flow.ContinueGame();
                    };
                    break;
                case PlayModeKind.Voyage:
                    hasNext = flow.CurrentSubIndex < VoyageCatalog.Count;
                    nextCap = "下一航段  →";
                    advance = () => { Dismiss(); flow.OpenVoyage(flow.CurrentSubIndex + 1); };
                    break;
                case PlayModeKind.Endless:
                    hasNext = true;
                    nextCap = "下一轮挑战  →";
                    advance = () => { Dismiss(); flow.OpenEndless(false); };
                    break;
                case PlayModeKind.Editor:
                    hasNext = true;
                    nextCap = "返回编辑";
                    advance = () => { Dismiss(); if (editorController) editorController.ReturnToEditMode(); };
                    secondaryBack = () => { Dismiss(); flow.OpenMainMenu(); };
                    break;
            }
            victory.Show(canvas, level, stats, stats.ReflectionCount, advance, Replay, secondaryBack, hasNext, nextCap);
        }

        private void Replay() { Dismiss(); loader.ResetLevel(); }
        private void Chapters()
        {
            bool completed=victory.IsOpen;
            Dismiss();
            if (flow.Learning || flow.ActiveMode==PlayModeKind.Endless)
            {
                if (completed) flow.OpenPracticeMenu();
                else OpenModeBook();
            }
            else if (flow.ActiveMode == PlayModeKind.Voyage) flow.OpenVoyageMap();
            else if (flow.ActiveMode == PlayModeKind.Trial) flow.OpenTrialMap();
            else flow.OpenLevelSelect();
        }
    }
}
