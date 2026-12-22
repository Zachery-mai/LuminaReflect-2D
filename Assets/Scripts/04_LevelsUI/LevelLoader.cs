// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using Lumina.RenderingVFX;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>先在停用的根节点组装光学元件，再整体交换；支持双布局基础关、试炼、远征、训练营、无尽与背包自由摆放。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(SceneVisualStyler), typeof(OpticalInputController))]
    public sealed class LevelLoader : MonoBehaviour
    {
        public sealed class InventorySlot
        {
            public OpticData Spec;
            public InteractableOptic Placed;
            public bool IsPlaced => Placed != null;
        }

        public LevelData Current { get; private set; }
        public IVoyage Voyage { get; private set; }
        public int HintRoute { get; private set; }
        public LaserSimulationManager Simulation => GetComponent<LaserSimulationManager>();
        public SceneVisualStyler Styler => GetComponent<SceneVisualStyler>();
        public IReadOnlyList<InventorySlot> Inventory => inventory;
        public event Action<LevelData> LevelLoaded;
        public event Action InventoryChanged;

        private readonly List<InventorySlot> inventory = new List<InventorySlot>();
        private GameObject layout;
        private GameFlowManager flow;

        private void Start()
        {
            if (gameObject.scene.name != GameFlowManager.GameplayScene) return;
            OpticalBenchFraming.Attach(GetComponent<OpticalInputController>());
            if (!TryGetComponent<CameraJuiceController>(out _)) gameObject.AddComponent<CameraJuiceController>();
            flow = GameFlowManager.Instance;
            flow.AttachGameplay(this);
            if (Current == null) LoadFromFlow();
        }

        public void LoadFromFlow()
        {
            flow = flow ? flow : GameFlowManager.Instance;
            switch (flow.ActiveMode)
            {
                case PlayModeKind.Tutorial:
                    LoadLevelData(TutorialAcademyCatalog.Read(flow.CurrentSubIndex));
                    break;
                case PlayModeKind.Voyage:
                    LoadLevelData(VoyageCatalog.Read(flow.CurrentSubIndex));
                    break;
                case PlayModeKind.Trial:
                    LoadLevelData(TrialCatalog.Read(flow.CurrentSubIndex, flow.TrialPhase));
                    break;
                case PlayModeKind.Endless:
                    LoadLevelData(EndlessLevelGenerator.Generate(flow.EndlessStreak, flow.EndlessSeed));
                    break;
                case PlayModeKind.Editor:
                    LoadLevelData(flow.CustomEditorLevel ?? LevelEditorController.CreateBlankStarter());
                    break;
                default:
                    if (flow.IsRift) LoadLevelData(CampaignLayout.Rift(flow.CurrentLevel));
                    else LoadLevel(flow.CurrentLevel);
                    break;
            }
        }

        private void OnDestroy()
        {
            if (flow) flow.DetachGameplay(this);
            ReleaseLayout();
        }

        private void ReleaseLayout()
        {
            EndMission();
            if (TryGetComponent<LaserSimulationManager>(out var sim)) sim.Challenge = null;
            inventory.Clear();
            if (!layout) return;
            var old = layout;
            layout = null;
            if (old.activeInHierarchy) old.SetActive(false);
            Destroy(old);
        }

        public void LoadLevel(int id) => LoadLevelData(LevelCatalog.Read(id));

        public void LoadLevelData(LevelData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var next = new GameObject("Level " + data.id.ToString("00") + " · " + data.title);
            next.SetActive(false);
            next.transform.SetParent(transform, false);
            var slots = new List<InventorySlot>();
            // 编辑时展示背包元件的投放点，允许直接拖动。试玩时仍由玩家从背包取出。
            bool draft=flow && flow.ActiveMode==PlayModeKind.Editor &&
                (!TryGetComponent<LevelEditorController>(out var editor) || !editor.IsTest(data));
            try { Assemble(next.transform, data, slots, draft); }
            catch { Destroy(next); throw; }

            ReleaseLayout();
            layout = next;
            Current = data;
            HintRoute = 0;
            inventory.AddRange(slots);
            layout.SetActive(true);
            bool trial = flow && flow.ActiveMode == PlayModeKind.Trial;
            if (flow && flow.Learning && flow.CurrentSubIndex==TutorialAcademyCatalog.BlindLesson)
                Simulation.Challenge=new OpticalChallenge(Simulation,ChallengeRule.Blind);
            if (trial) Simulation.Challenge = new OpticalChallenge(Simulation, TrialCatalog.Rule(flow.CurrentSubIndex));
            if (flow && TryGetComponent<CameraJuiceController>(out var juice))
            {
                var input = GetComponent<OpticalInputController>();
                var cam = input.WorldCamera ? input.WorldCamera : Camera.main;
                if (cam && cam.TryGetComponent<OpticalBenchFraming>(out var framing))
                {
                    var halfSize = framing.FrameBoard(flow.ActiveMode == PlayModeKind.Editor, juice);
                    if (TryGetComponent<BeamSegmentPool>(out var beams)) beams.VisibleHalfSize = halfSize;
                    if (TryGetComponent<CGMathOverlayRenderer>(out var overlay))
                        overlay.MeasurementArea = new Rect(-halfSize, 2f * halfSize);
                }
            }
            ResetLevel();
        }

        private void EndMission()
        {
            if (Voyage == null) return;
            if (TryGetComponent<LaserSimulationManager>(out var sim)) sim.Mission=null;
            Voyage.Dispose();
            Voyage=null;
        }

        public void ResetLevel()
        {
            if (Current == null) return;
            EndMission();
            if (TryGetComponent<LaserBeamRenderer>(out var renderer))
            {
                renderer.StopReplay();
                renderer.StarCorePhase = flow && flow.IsCore ? flow.TrialPhase : 0;
            }
            // 将所有从背包摆出的元件回收回背包，保持自由摆放关卡的初始干净态。
            foreach (var slot in inventory)
            {
                if (!slot.Placed) continue;
                var go = slot.Placed.gameObject;
                slot.Placed = null;
                go.SetActive(false);
                Destroy(go);
            }
            Simulation.Rules.ParMoves = Mathf.Max(1, Current.parMoves);
            Simulation.ResetAllOpticsToInitial();
            if (flow && flow.VoyageIndex>0)
            {
                Voyage = VoyageCatalog.Start(flow.VoyageIndex, Simulation, flow.Save.VoyageTrailStyle);
                Simulation.Mission = Voyage;
            }
            Physics2D.SyncTransforms();
            InventoryChanged?.Invoke();
            LevelLoaded?.Invoke(Current);
        }

        /// <summary>从星穹元件背包将指定元件投放到光学台（自动避开已有物体），供自由摆放模式使用。</summary>
        public InteractableOptic SpawnFromInventory(int index)
        {
            if (layout == null || index < 0 || index >= inventory.Count) return null;
            var slot = inventory[index];
            if (slot.IsPlaced)
            {
                Simulation.Select(slot.Placed);
                return slot.Placed;
            }
            var spec = slot.Spec;
            Vector2 spawnPos = spec.initialPos;
            // 若默认投放点已有物体，沿微网格寻找附近空位。
            for (int k = 0; k < 12; k++)
            {
                if (!Physics2D.OverlapCircle(spawnPos, 0.35f)) break;
                float angle = k * 52f * Mathf.Deg2Rad;
                spawnPos = spec.initialPos + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (0.85f + k * 0.2f);
            }
            var optic = BuildOptic(layout.transform, spec, spawnPos);
            slot.Placed = optic;
            Physics2D.SyncTransforms();
            Simulation.Select(optic);
            Simulation.MarkDirty();
            InventoryChanged?.Invoke();
            return optic;
        }

        /// <summary>将已摆放的背包元件收回背包槽。</summary>
        public bool RecallToInventory(InteractableOptic target)
        {
            if (!target) return false;
            for (int i = 0; i < inventory.Count; i++)
            {
                if (inventory[i].Placed != target) continue;
                inventory[i].Placed = null;
                var go = target.gameObject;
                go.SetActive(false);
                Destroy(go);
                Simulation.MarkDirty();
                InventoryChanged?.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>切换提示时保留全部光学状态、撤销记录和通关资格。</summary>
        public void SelectHintRoute(int index)
        {
            if (Current?.routes == null || index < 0 || index >= Current.routes.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            HintRoute = index;
            Styler.ClearHint();
        }

        /// <summary>复用美术模块的位移加边缘转动距离度量，只显示一个最偏离选定解的元件。</summary>
        public InteractableOptic ShowHint()
        {
            if (Current == null) return null;
            if (Voyage is VoyageSurvey survey) return Styler.ShowHintFor(survey.Guide);
            if (Voyage is VoyageEcho echo) return echo.Hint(this);
            if (Voyage is VoyageClimax climax) return Styler.ShowHintFor(climax.Guide);
            if (Current.routes == null || Current.routes.Length == 0) return Styler.ShowHint();
            var route = Current.routes[HintRoute];
            return Styler.ShowHintFor(optic => route.Pose(optic.OpticId,optic.SolutionPose));
        }

        internal static GameObject Element(Transform parent, string name, Vector2 world, float angle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(world, Quaternion.Euler(0, 0, angle));
            return go;
        }

        internal static OpticalSurfaceBehaviour Surface(Transform parent, int id, OpticalSurfaceType type, Vector2 center,
            float angle, Vector2 size, Vector2[] polygon = null, bool interactive = false)
        {
            var go = Element(parent, type + " " + id, center, angle);
            LuminaPhysicsLayers.Assign(go, type, interactive);
            if (polygon != null && polygon.Length >= 3) go.AddComponent<PolygonCollider2D>().points = polygon;
            else go.AddComponent<BoxCollider2D>().size = size;
            var s = go.AddComponent<OpticalSurfaceBehaviour>();
            s.Configure(id, type);
            return s;
        }

        internal static InteractableOptic BuildOptic(Transform root, OpticData o, Vector2? overridePos = null)
        {
            var type = LevelCatalog.Named<OpticalSurfaceType>(o.type);
            Vector2[] poly = o.polygon;
            if ((poly == null || poly.Length < 3) && type == OpticalSurfaceType.GravityWell)
                poly = OpticalSurfaceBehaviour.RegularPolygon(16, o.influenceRadius > 0.4f ? o.influenceRadius : 2.15f);
            Vector2 pos = overridePos ?? o.initialPos;
            var s = Surface(root, o.id, type, pos, o.initialAngleDeg, o.size, poly, o.interactive);
            s.SurfaceColor = LevelCatalog.ColorOf(o.color, LaserColor.White);
            s.Reflectivity = o.reflectivity;
            if (type == OpticalSurfaceType.RefractiveBlock)
            {
                s.RefractiveIndex = o.refractiveIndex > 0 ? o.refractiveIndex : 1.5f;
                s.IsDispersive = o.isDispersive;
                s.DispersionStrength = o.dispersionStrength > 0 ? o.dispersionStrength : 0.09f;
            }
            else if (type == OpticalSurfaceType.Portal)
            {
                s.LinkId = o.linkId != 0 ? o.linkId : 1;
            }
            else if (type == OpticalSurfaceType.GravityWell)
            {
                s.GravityStrength = o.gravityStrength > 0 ? o.gravityStrength : 0.60f;
                s.EventHorizonRadius = o.eventHorizonRadius > 0 ? o.eventHorizonRadius : 0.42f;
                s.InfluenceRadius = o.influenceRadius > 0 ? o.influenceRadius : 2.15f;
            }
            else if (type == OpticalSurfaceType.CurvedMirror)
            {
                s.CurvatureRadius = o.curvatureRadius > 0 ? o.curvatureRadius : 2.4f;
                s.IsConcave = o.isConcave;
            }
            else if (type == OpticalSurfaceType.EnergyAmplifier)
            {
                s.AmplificationFactor = o.amplificationFactor > 1f ? o.amplificationFactor : 1.65f;
            }
            if (!o.interactive) return null;
            var optic = s.gameObject.AddComponent<InteractableOptic>();
            optic.Configure(o.id, new OpticPose(pos, o.initialAngleDeg),
                new OpticPose(o.solutionPos, o.solutionAngleDeg),
                o.constraints != null ? o.constraints.ToConstraints() : new OpticConstraints { MoveMode = MoveConstraintMode.Area, AreaMin = new Vector2(-7.2f, -3.7f), AreaMax = new Vector2(7.2f, 3.7f), CanRotate = true });
            return optic;
        }

        internal static void Assemble(Transform root, LevelData data, List<InventorySlot> slots, bool draft=false)
        {
            if (data.emitters != null)
            {
                foreach (var e in data.emitters)
                {
                    var go = Element(root, "Emitter " + e.id, e.position, 0);
                    var emitter = go.AddComponent<LaserEmitter>();
                    emitter.LocalDirection = e.direction.normalized;
                    emitter.Color = LevelCatalog.Named<LaserColor>(e.color);
                    emitter.InitialEnergy = e.energy > 0 ? e.energy : 1f;
                }
            }
            if (data.optics != null)
            {
                foreach (var o in data.optics)
                {
                    if (o.fromInventory && !draft)
                    {
                        slots.Add(new InventorySlot { Spec = o });
                        continue;
                    }
                    BuildOptic(root, o);
                }
            }
            if (data.obstacles != null)
            {
                foreach (var wall in data.obstacles)
                    Surface(root, wall.id, OpticalSurfaceType.Absorber, wall.position, wall.angleDeg, wall.size);
            }
            if (data.switches != null)
            {
                foreach (var item in data.switches)
                {
                    var s = Surface(root, item.id, OpticalSurfaceType.OpticalSwitch, item.position, item.angleDeg, item.size);
                    s.BlocksLaserOnHit = item.blocksLaser;
                    var sw = s.gameObject.AddComponent<OpticalSwitch>();
                    sw.RequiredColor = LevelCatalog.ColorOf(item.requiredColor, LaserColor.None);
                    sw.Mode = LevelCatalog.Named<SwitchMode>(item.mode);
                    sw.ReleaseDelay = item.releaseDelay;
                }
            }
            if (data.gates != null)
            {
                foreach (var item in data.gates)
                {
                    var gate = Surface(root, item.id, OpticalSurfaceType.Absorber, item.position, item.angleDeg, item.size).gameObject.AddComponent<LaserGate>();
                    gate.SwitchIds = item.switchIds;
                    gate.Logic = LevelCatalog.Named<GateLogic>(item.logic);
                    gate.Speed = item.speed > 0 ? item.speed : 3f;
                    gate.ConfigureTravel(item.position, item.openPosition);
                }
            }
            if (data.hazards != null)
            {
                foreach (var item in data.hazards)
                {
                    var s = Surface(root, item.id, OpticalSurfaceType.Hazard, item.position, item.angleDeg, item.size);
                    s.BlocksLaserOnHit = item.blocksLaser;
                    s.gameObject.AddComponent<HazardNode>();
                }
            }
            if (data.receivers != null)
            {
                foreach (var item in data.receivers)
                {
                    var s = Surface(root, item.id, OpticalSurfaceType.Receiver, item.position, item.angleDeg, item.size);
                    s.BlocksLaserOnHit = item.blocksLaser;
                    var r = s.gameObject.AddComponent<TargetReceiver>();
                    r.RequiredColor = LevelCatalog.ColorOf(item.requiredColor, LaserColor.None);
                    r.ExactColor = item.exactColor;
                    r.MinRequiredEnergy = item.minRequiredEnergy;
                    r.ChargeDuration = item.chargeDuration > 0 ? item.chargeDuration : .55f;
                }
            }
        }
    }
}
