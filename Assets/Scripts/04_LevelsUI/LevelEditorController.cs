// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Linq;
using UnityEngine.Events;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>游戏内可视化星穹关卡编辑器：自由拖放所有光学元件、实时试玩验证与自定义 JSON 导出/导入。</summary>
    [DisallowMultipleComponent]
    public sealed partial class LevelEditorController : MonoBehaviour
    {
        private LevelLoader loader;
        private LaserSimulationManager simulation;
        private RectTransform toolbar;
        private Text statusText;
        private Button modeButton;
        private RectTransform parts, blueprints, inspector, testSummary;
        private Button partsTab, blueprintsTab, saveButton, loadButton, undoSwap, versionButton;
        private Text testInfo, versionHint;
        private LevelData previousDraft, testDraft;
        private bool showingBlueprints;
        private bool playTestMode;

        /// <summary>当前是否处于试玩结算态；编辑态下光路连通不会弹出遮挡弹窗。</summary>
        public bool IsPlayTestMode => playTestMode;
        internal bool IsTest(LevelData data) => data != null && ReferenceEquals(testDraft, data);

        public static LevelData CreateBlankStarter() => new LevelData {
            id = 900, parMoves = 3, chapter = "星穹工坊", title = "自定义光学台",
            tutorial = "编辑时可以添加元件或载入蓝图，在右侧设置参数。试玩时调整光路，让全部接收器同时充满能量。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.2f, 0f), direction = Vector2.right, color = "White", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "PlaneMirror", color = "White", interactive = true,
                    size = new Vector2(1.3f, .14f), initialPos = new Vector2(0f, 0f), solutionPos = new Vector2(0f, 0f),
                    initialAngleDeg = 15f, solutionAngleDeg = 45f,
                    constraints = FullBenchConstraints()
                }
            },
            obstacles = Array.Empty<ObstacleData>(), switches = Array.Empty<SwitchData>(),
            gates = Array.Empty<GateData>(), hazards = Array.Empty<HazardData>(),
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(0f, 2.8f), size = new Vector2(.62f, .62f), requiredColor = "None", blocksLaser = true }
            }
        };

        private static MovementData FullBenchConstraints(bool canRotate = true) => new MovementData {
            moveMode = "Area", areaMin = new Vector2(-7.2f, -3.5f), areaMax = new Vector2(7.2f, 3.5f),
            canRotate = canRotate
        };

        /// <summary>重新载入、重试与试玩都经过同一加载器。仅为编辑态的固定物体临时安装拖动手柄。</summary>
        public void Attach(RectTransform hudFrame, LevelLoader levelLoader)
        {
            loader = levelLoader;
            simulation = levelLoader.Simulation;
            playTestMode = IsTest(loader.Current);
            if (!playTestMode) EnsureBenchEditable();
            if (!toolbar)
            {
                BuildPalette(hudFrame);
                BuildInspector(hudFrame.Find("Mission"));
                simulation.OnSelectionChanged += ShowProperties;
                SetStatus("拖动元件调整位置，滚轮调角度。切换到蓝图可载入现成的光路。");
            }
            RefreshMode();
        }

        private static Button Control(Transform parent, string key, string caption, float x, float y,
            float width, UnityAction action, int size = 17, bool primary = false)
        {
            var b = ActionButton(parent, "Ed_" + key, x, y, width, 46, action, primary, caption);
            b.GetComponentInChildren<Text>(true).fontSize = size;
            return b;
        }

        private void BuildPalette(RectTransform hudFrame)
        {
            toolbar = GlassPanel(hudFrame, "Editor Palette", 24, 120, 252, 840, Surface, Line);
            AstralGraphic.Draw(toolbar, "Palette icon", AstralGraphic.Motif.Build, 16, 15, 34, 34, Gold);
            Label(toolbar, "星穹工坊", 62, 6, 172, 52, 24, White, TextAnchor.MiddleLeft, true);
            partsTab = Control(toolbar, "Parts", "元件", 14, 66, 108, () => SwitchTab(false), 19);
            blueprintsTab = Control(toolbar, "Blueprints", "蓝图", 130, 66, 108, () => SwitchTab(true), 19);
            parts = Rect(toolbar, "Components", 14, 128, 224, 472);
            blueprints = Rect(toolbar, "Blueprints", 14, 128, 224, 472);
            int slot = 0;
            void Add(string name, UnityAction action)
            {
                Control(parts, name, name, slot % 2 * 116, slot / 2 * 52, 108, action);
                slot++;
            }
            Add("+ 平面镜", () => AddOptic("PlaneMirror", new Vector2(1.3f, .14f), 15));
            Add("+ 曲面镜", () => AddOptic("CurvedMirror", new Vector2(2.1f, .16f), 90));
            Add("+ 分光镜", () => AddOptic("BeamSplitter", new Vector2(1.3f, .12f), 45));
            Add("+ 棱镜", () => AddOptic("RefractiveBlock", new Vector2(2.8f, 2.42f), 0));
            foreach (var color in new[] { LaserColor.Red, LaserColor.Green, LaserColor.Blue })
                Add("+ " + color.ToChineseName().Substring(0, 1) + "滤片",
                    () => AddOptic("ColorFilter", new Vector2(1.25f, .12f), 90, color));
            Add("+ 虫洞对", () => AddOptic("Portal", new Vector2(1.3f, .18f), 90));
            Add("+ 引力井", () => AddOptic("GravityWell", new Vector2(4.3f, 4.3f), 0));
            Add("+ 放大晶体", () => AddOptic("EnergyAmplifier", new Vector2(.72f, .72f), 0));
            Add("+ 光控门", () => AddBody("开关与闸门", new Vector2(1.5f, .28f)));
            Add("+ 危险核", () => AddBody("危险核", Vector2.one * .58f));
            Add("+ 黑曜墙", () => AddBody("黑曜墙", new Vector2(.36f, 2.2f)));
            Add("+ 接收器", () => AddBody("接收器", Vector2.one * .62f));
            Add("光源换色", () => ChangeSource(false));
            Add("光源 +15°", () => ChangeSource(true));
            Control(parts, "Delete", "删除选中元件", 0, 416, 224, DeleteSelected);

            Label(blueprints, "从关卡提取光学布局", 0, 0, 224, 38, 18, Gold, TextAnchor.MiddleCenter, true);
            Control(blueprints, "Starter", "工坊  ·  自定义光学台", 0, 36, 224, () => SwapLayout(CreateBlankStarter()));
            Control(blueprints, "Portal", "秘境  ·  虫洞折跃", 0, 86, 224, () => SwapLayout(CampaignLayout.Rift(5)));
            Control(blueprints, "Gravity", "秘境  ·  双星引力峡谷", 0, 136, 224, () => SwapLayout(CampaignLayout.Rift(3)));
            Control(blueprints, "Spectrum", "试炼  ·  光谱重构", 0, 186, 224, () => SwapLayout(TrialCatalog.Read(6, 2)));
            Control(blueprints, "Inventory", "秘境  ·  增能拓扑", 0, 236, 224, () => SwapLayout(CampaignLayout.Rift(8)));
            Control(blueprints, "Voyage", "远征  ·  星舰光轨", 0, 286, 224, () => {
                var d = VoyageCatalog.Read(7);
                d.title = "星舰光轨";
                d.tutorial = "这是远征第七关的光路布局。依次调整六面镜子，从隔墙的上方和下方绕行，让青光到达右上方的接收器。";
                SwapLayout(d);
            });
            undoSwap = Control(blueprints, "Restore", "换回上一份布局", 0, 336, 224, () => SwapLayout(previousDraft));
            Box(blueprints, "Archive rule", 0, 389, 224, 1, Line, false);
            versionButton = Control(blueprints, "Version", "选择存档", 0, 397, 224, NextVersion);
            versionHint = Label(blueprints, "", 0, 444, 224, 28, 16, Muted, TextAnchor.MiddleCenter);

            testSummary = Rect(toolbar, "Playtest", 14, 105, 224, 475);
            AstralGraphic.Draw(testSummary, "Star", AstralGraphic.Motif.Star, 85, 0, 54, 54, Gold);
            Label(testSummary, "光路验证", 0, 68, 224, 44, 24, White, TextAnchor.MiddleCenter, true);
            testInfo = Label(testSummary, "", 10, 130, 204, 315, 18, Muted, TextAnchor.UpperLeft);
            testInfo.lineSpacing = 1.16f;
            Box(toolbar, "Actions rule", 14, 609, 224, 1, Line, false);
            modeButton = Control(toolbar, "Mode", "试玩验证", 14, 626, 224, TogglePlayTest, 20, true);
            saveButton = Control(toolbar, "导出 JSON", "导出 JSON", 14, 683, 108, ExportJson);
            loadButton = Control(toolbar, "载入 JSON", "载入 JSON", 130, 683, 108, ImportJson);
            statusText = Label(toolbar, "", 17, 744, 218, 88, 17, Muted, TextAnchor.UpperLeft);
            statusText.lineSpacing = 1.08f;
        }

        private void SwitchTab(bool showBlueprints)
        {
            showingBlueprints = showBlueprints;
            if (showBlueprints)
            {
                ReadVersions();
                SetStatus("蓝图只包含光学布局。可随时换回上一份布局。");
            }
            else SetStatus("选中元件后，在右侧调整它的光学属性和试玩权限。");
            RefreshMode();
        }

        /// <summary>保持按钮已注册到 Canvas。切换蓝图或返回编辑的同一帧就能命中目标，隐藏页不接收任何射线。</summary>
        private static void ShowPage(Component page, bool visible)
        {
            if (!page.TryGetComponent<CanvasGroup>(out var group)) group = page.gameObject.AddComponent<CanvasGroup>();
            group.alpha = visible ? 1 : 0;
            group.interactable = group.blocksRaycasts = visible;
        }

        private void RefreshMode()
        {
            ShowPage(partsTab, !playTestMode);
            ShowPage(blueprintsTab, !playTestMode);
            partsTab.GetComponentInChildren<Text>(true).color = showingBlueprints ? Muted : Gold;
            blueprintsTab.GetComponentInChildren<Text>(true).color = showingBlueprints ? Gold : Muted;
            ShowPage(parts, !playTestMode && !showingBlueprints);
            ShowPage(blueprints, !playTestMode && showingBlueprints);
            undoSwap.interactable = previousDraft != null;
            testSummary.gameObject.SetActive(playTestMode);
            inspector.gameObject.SetActive(!playTestMode || loader.Inventory.Count == 0);
            saveButton.interactable = loadButton.interactable = !playTestMode;
            ReplaceCaption(modeButton, playTestMode ? "返回编辑" : "试玩验证");
            if (playTestMode)
            {
                var d = loader.Current;
                int pairs = d.optics.Count(o => o.type == "Portal") / 2;
                testInfo.text = $"{d.optics.Count(o => o.interactive)} 个可操控元件\n{d.receivers.Length} 个接收器\n"
                    + (loader.Inventory.Count > 0 ? $"{loader.Inventory.Count} 件背包元件\n" : "")
                    + (pairs > 0 ? $"{pairs} 对虫洞\n" : "")
                    + (d.switches.Length > 0 ? $"{d.switches.Length} 个光学开关\n" : "")
                    + (d.gates.Length > 0 ? $"{d.gates.Length} 道闸门\n" : "")
                    + "\n重试会还原起始布局。\n通关后返回编辑，工坊会记录本次解法，保留原有的起始布局。";
                SetStatus(simulation.Hazards.Count > 0 ? "避开危险核，让全部接收器同时充满能量。" : "让全部接收器同时充满能量。");
            }
            ShowProperties(simulation.Selected);
        }

        private void EnsureBenchEditable()
        {
            foreach (var s in simulation.Surfaces)
            {
                if (s.TryGetComponent<LaserGate>(out var gate)) gate.Speed = 0;
                if (s.TryGetComponent<InteractableOptic>(out _)) continue;
                LuminaPhysicsLayers.Assign(s.gameObject, s.SurfaceType, true);
                var optic = s.gameObject.AddComponent<InteractableOptic>();
                var pose = new OpticPose(s.transform.position, s.transform.eulerAngles.z);
                bool rotate = s.SurfaceType != OpticalSurfaceType.GravityWell && s.SurfaceType != OpticalSurfaceType.EnergyAmplifier &&
                    s.SurfaceType != OpticalSurfaceType.Hazard && s.SurfaceType != OpticalSurfaceType.Receiver &&
                    s.SurfaceType != OpticalSurfaceType.OpticalSwitch;
                optic.Configure(s.SurfaceId, pose, pose, FullBenchConstraints(rotate).ToConstraints());
            }
        }

        public void NotifyBeamConnected() => SetStatus("初始光路已连通。若要设计谜题，请先打乱可操作元件。");

        private void TogglePlayTest()
        {
            if (playTestMode) { ReturnToEditMode(); return; }
            var snapshot = SnapshotCurrentLevel();
            if (!CheckLayout(snapshot)) return;
            testDraft = snapshot;
            loader.LoadLevelData(snapshot);
        }

        /// <summary>仅将通关后的解法写回参考姿态。起始姿态、可动范围和闸门开闭端点始终来自试玩前的快照。</summary>
        public void ReturnToEditMode()
        {
            if (!playTestMode) return;
            var d = testDraft;
            bool solved = simulation.Rules.IsCleared;
            if (solved)
            {
                foreach (var optic in simulation.Optics)
                {
                    var item = d.optics.First(o => o.id == optic.OpticId);
                    item.solutionPos = optic.Pose.Position;
                    item.solutionAngleDeg = optic.Pose.AngleDeg;
                }
            }
            testDraft = null;
            loader.LoadLevelData(d);
            SetStatus(solved ? "已记录通关解法。起始布局已还原，可导出 JSON。" : "已还原试玩前的布局。");
        }

        public void Detach()
        {
            if (simulation) simulation.OnSelectionChanged -= ShowProperties;
            if (toolbar) Remove(toolbar.gameObject);
            if (inspector) Remove(inspector.gameObject);
            toolbar = inspector = null;
            testDraft = previousDraft = null;
            showingBlueprints = playTestMode = false;
        }

        private void SetStatus(string msg) { if (statusText) SetParagraph(statusText, msg); }
    }
}
