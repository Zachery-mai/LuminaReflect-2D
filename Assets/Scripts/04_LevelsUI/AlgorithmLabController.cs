// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.IO;
using System.Text;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using Lumina.RenderingVFX;
using UnityEngine;
using UnityEngine.UI;

namespace Lumina.LevelsUI
{
    /// <summary>光学实验台。原理实验与实战实验共用双引擎误差对照、计时和 Markdown 报告。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LaserSimulationManager), typeof(OpticalInputController), typeof(SceneVisualStyler))]
    public sealed partial class AlgorithmLabController : MonoBehaviour
    {
        public const int ExperimentCount = 12;
        private const int PageSize = 6;
        public enum Experiment
        {
            Reflection, BounceBudget, SegmentBudget, CriticalAngle, Dispersion, GravityLens,
            Routes, Portal, Amplifier, Pulse, Aiming, Counterattack
        }

        private static readonly string[] Names = {
            "单次反射", "双镜反射上限", "分光树段数上限", "折射与临界角", "棱镜色散", "引力透镜",
            "多解光路", "虫洞折跃", "分光增能", "脉冲同步", "星点瞄准", "反击锁定"
        };
        private static readonly string[] Instructions = {
            "改变入射角，比较入射光和反射光各自与法线的夹角。",
            "光束在两面平行镜之间来回反射。调整反射次数上限，观察光路在何处停止。",
            "两面平行的分光镜不断分出透射光。本实验关闭能量剪枝，将反射上限设为 100 次，单独测试光段总数上限。",
            "光从空气射入玻璃棱镜。调节光束在棱镜斜面内侧的入射角，观察入射角大于临界角时的全反射现象。",
            "本实验用红、绿、蓝三束光模拟白光色散。玻璃对三色光的折射率依次增大。下方角度以水平向右为 0°，逆时针为正。",
            "调节入射光束与黑洞中心的垂直距离。\n用四阶龙格-库塔法（RK4）模拟光路弯曲，\n观察光束能否逃离引力场。",
            "选择上方任一路线，观察红光与绿光如何汇合。比较四种解法的有效光程和接收能量。共用光段的长度只计算一次。",
            "旋转虫洞出口，观察出射方向怎样改变。让一束青光照亮开关，另一束穿过闸门。出射角以水平向右为 0°。",
            "改变分光前的增益，找出两路都达标的最低值。蓝光还会再增能一次。单次增能后的能量上限为 1.50，接收器允许 0.01 的误差。",
            "同时平移上方两面镜子。反射点每右移 1 个单位，上路光程增加 2 个单位。试着把两路光程差缩小到 0.45 以内。",
            "点击星图上的星点或上方按钮，根据入射方向和目标位置反推镜面角度。也可手动转镜，再点同一星点重新瞄准。",
            "切换噬星者的三层装甲，观察红光从哪一侧进入核心。试着转动镜子，验证击中核心时入射方向是否也符合要求。"
        };
        private const float GlassIndex = 1.5f;
        private const float DispersionIndex = 1.54f;
        private const float DispersionStrength = 0.09f;
        private static readonly Vector2 MirrorHit = new Vector2(-2.45f, -.7f);
        private static readonly Vector2 PrismEntry = new Vector2(-4.65f, -.25f);

        private LaserSimulationManager simulation;
        private OpticalInputController input;
        private CGMathOverlayRenderer overlay;
        private LaserBeamRenderer beamRenderer;
        private Transform apparatus, screen;
        private LaserEmitter source;
        private RayTraceSettings previousSettings;
        private TraceBackend previousBackend;
        private Func<Vector2,bool> previousPointerBlock;
        private Canvas canvas;
        private readonly Button[] presets = new Button[ExperimentCount];
        private Button physics, analytical, decrement, increment, export, basics, applied, replay;
        private bool showingReplay;
        private bool IsApplied => (int)CurrentExperiment >= PageSize;
        private int lastBasic, lastApplied = PageSize;
        private Text instructions, parameter, measured, comparison, comparisonValues, title;
        private const string ExportCaption = "导出实验报告  ·  Markdown";
        private bool started;

        public Experiment CurrentExperiment { get; private set; }
        public float ParameterValue { get; private set; } = 45f;
        public EngineComparisonReport LastComparison { get; private set; }

        private void OnEnable()
        {
            simulation = GetComponent<LaserSimulationManager>();
            input = GetComponent<OpticalInputController>();
            OpticalBenchFraming.Attach(input);
            overlay = GetComponent<CGMathOverlayRenderer>();
            beamRenderer = GetComponent<LaserBeamRenderer>();
            BindBench();
            previousSettings = simulation.Settings;
            previousBackend = simulation.Backend;
            previousPointerBlock = input.PointerBlocked;
            input.PointerBlocked = IsPointerBlocked;
            input.EscapeRequested += Back;
            input.ResetRequested += InstallExperiment;
            simulation.OnRayTraceUpdated += Measure;
            if (!canvas) BuildPanel();
            canvas.gameObject.SetActive(true);
            if (started) InstallExperiment();
        }

        private void Start()
        {
            if (gameObject.scene.name == GameFlowManager.LabScene) GameFlowManager.Instance.ApplySettings();
            started = true;
            InstallExperiment();
        }

        private void OnDisable()
        {
            input.EscapeRequested -= Back;
            input.ResetRequested -= InstallExperiment;
            if (input.PointerBlocked == IsPointerBlocked) input.PointerBlocked = previousPointerBlock;
            previousPointerBlock = null;
            simulation.OnRayTraceUpdated -= Measure;
            ClearApparatus();
            FrameBench(false);
            simulation.Settings = previousSettings;
            simulation.Backend = previousBackend;
            simulation.MarkDirty();
            canvas.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (canvas) Destroy(canvas.gameObject);
        }

        private bool IsPointerBlocked(Vector2 p) =>
            RuntimeUIBuilder.PointerOverUI(p) || (previousPointerBlock?.Invoke(p) ?? false);

        private void Back() => GameFlowManager.Instance.OpenMainMenu();

        /// <summary>保留原六项实验的索引，后六项按基础、试炼、远征顺序取自正式关卡。</summary>
        public void SelectPreset(int index)
        {
            if (index < 0 || index >= Names.Length) throw new ArgumentOutOfRangeException(nameof(index));
            CurrentExperiment = (Experiment)index;
            if (IsApplied) lastApplied = index;
            else lastBasic = index;
            switch (CurrentExperiment)
            {
                case Experiment.BounceBudget: ParameterValue = 20; break;
                case Experiment.SegmentBudget: ParameterValue = 64; break;
                case Experiment.Dispersion: ParameterValue = 42; break;
                case Experiment.GravityLens: ParameterValue = 1.4f; break;
                case Experiment.Routes:
                case Experiment.Aiming:
                case Experiment.Counterattack: ParameterValue = 1; break;
                case Experiment.Portal: ParameterValue = -90; break;
                case Experiment.Amplifier: ParameterValue = 1.65f; break;
                case Experiment.Pulse: ParameterValue = 3.6f; break;
                default: ParameterValue = 45; break;
            }
            if (started && isActiveAndEnabled) InstallExperiment();
        }

        public void SelectBackend(TraceBackend backend)
        {
            InvalidateMeasurement();
            simulation.Backend = backend;
            simulation.MarkDirty();
            RefreshControls();
        }

        private void ClearApparatus()
        {
            InvalidateMeasurement();
            if (apparatus)
            {
                // Destroy 在帧尾生效；立即注销旧装置，避免两个预设在同一次射线查询中共存。
                apparatus.gameObject.SetActive(false);
                Destroy(apparatus.gameObject);
                apparatus = null;
            }
            ReleaseApplied();
            source = null;
            screen = null;
        }

        private void InstallExperiment()
        {
            bool hadExperiment = apparatus;
            ClearApparatus();
            // 注销装置后先清空旧光路及充能波纹，避免切换样本时把上一组命中误读成新测量。
            if (hadExperiment) simulation.ResetAllOpticsToInitial();
            FrameBench(IsApplied);
            simulation.Settings = new RayTraceSettings();
            apparatus = new GameObject("实验装置 · " + Names[(int)CurrentExperiment]).transform;
            apparatus.SetParent(transform, false);
            apparatus.gameObject.SetActive(false);

            switch (CurrentExperiment)
            {
                case Experiment.Reflection:
                    Plate("平面镜", OpticalSurfaceType.PlaneMirror, MirrorHit, Vector2.up, 2.9f);
                    screen = Box("接收屏", OpticalSurfaceType.Absorber, Vector2.zero, new Vector2(.8f, .16f));
                    source = Emitter(LaserColor.Cyan);
                    break;
                case Experiment.BounceBudget:
                case Experiment.SegmentBudget:
                    BuildParallelPlates(CurrentExperiment == Experiment.SegmentBudget);
                    break;
                case Experiment.CriticalAngle:
                    BuildPrism(false);
                    break;
                case Experiment.Dispersion:
                    BuildPrism(true);
                    break;
                case Experiment.GravityLens:
                    BuildGravityLens();
                    break;
                default:
                    BuildApplied();
                    break;
            }
            ApplyParameter();
            apparatus.gameObject.SetActive(true);
            if (IsApplied) StartApplied();
            simulation.MarkDirty();
            comparison.text = "等待光路测量";
            comparisonValues.text = string.Empty;
            measured.text = string.Empty;
            RefreshControls();
        }

        private Transform Child(string label, Vector2 position)
        {
            var t = new GameObject(label).transform;
            t.SetParent(apparatus, false);
            t.position = position;
            return t;
        }

        private Transform Box(string label, OpticalSurfaceType type, Vector2 position, Vector2 size)
        {
            var t = Child(label, position);
            LuminaPhysicsLayers.Assign(t.gameObject,type);
            t.gameObject.AddComponent<BoxCollider2D>().size = size;
            t.gameObject.AddComponent<OpticalSurfaceBehaviour>().SurfaceType = type;
            return t;
        }

        /// <summary>以镀膜边而非盒中心定位，世界旋转为 atan2(N.y,N.x)−90°，使局部 +Y 与指定 N 重合。</summary>
        private void Plate(string label, OpticalSurfaceType type, Vector2 face, Vector2 normal, float width)
        {
            const float thickness = .14f;
            var t = Box(label, type, face - normal * (thickness / 2), new Vector2(width, thickness));
            t.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg - 90f);
        }

        private LaserEmitter Emitter(LaserColor color)
        {
            var emitter = Child("激光发射器", Vector2.zero).gameObject.AddComponent<LaserEmitter>();
            emitter.Color = color;
            return emitter;
        }

        private void BuildParallelPlates(bool split)
        {
            float halfGap = split ? 1.12f : 1.4f;
            var type = split ? OpticalSurfaceType.BeamSplitter : OpticalSurfaceType.PlaneMirror;
            Plate("上侧光学面", type, new Vector2(-2.75f, halfGap), Vector2.down, 10.6f);
            Plate("下侧光学面", type, new Vector2(-2.75f, -halfGap), Vector2.up, 10.6f);
            source = Emitter(split ? LaserColor.Magenta : LaserColor.Green);
            // 每次往返会平移一段明显大于哈希量化精度的距离，真正触发预算而非闭环检测。
            source.transform.position = new Vector2(-7.05f, 0);
            source.LocalDirection = new Vector2(split ? .126f : .143f, 1).normalized;
            if (split)
            {
                simulation.Settings.MaxBounces = 100;
                simulation.Settings.MinEnergyThreshold = 0;
                Box("上侧吸光屏", OpticalSurfaceType.Absorber, new Vector2(-2.75f, 2.65f), new Vector2(10.6f,.16f));
                Box("下侧吸光屏", OpticalSurfaceType.Absorber, new Vector2(-2.75f,-2.65f), new Vector2(10.6f,.16f));
            }
        }

        private void BuildPrism(bool dispersive)
        {
            if (dispersive)
            {
                // 等边三棱镜：白光从左侧斜射进入，分别追踪红、绿、蓝三束出射光。
                var t = Child("色散等边棱镜", new Vector2(-2.85f, -1.65f));
                LuminaPhysicsLayers.Assign(t.gameObject, OpticalSurfaceType.RefractiveBlock);
                t.gameObject.AddComponent<PolygonCollider2D>().points =
                    new[] { new Vector2(-2.1f, 0f), new Vector2(2.1f, 0f), new Vector2(0f, 3.6373f) };
                var glass = t.gameObject.AddComponent<OpticalSurfaceBehaviour>();
                glass.SurfaceType = OpticalSurfaceType.RefractiveBlock;
                glass.RefractiveIndex = DispersionIndex;
                glass.IsDispersive = true;
                glass.DispersionStrength = DispersionStrength;
                source = Emitter(LaserColor.White);
                Box("光谱观测屏", OpticalSurfaceType.Absorber, new Vector2(2.05f, -0.35f), new Vector2(.14f, 6.8f));
                return;
            }
            var rt = Child("等腰直角棱镜", new Vector2(PrismEntry.x, -1.65f));
            LuminaPhysicsLayers.Assign(rt.gameObject, OpticalSurfaceType.RefractiveBlock);
            rt.gameObject.AddComponent<PolygonCollider2D>().points =
                new[] { Vector2.zero, Vector2.right * 4f, Vector2.up * 4f };
            var g = rt.gameObject.AddComponent<OpticalSurfaceBehaviour>();
            g.SurfaceType = OpticalSurfaceType.RefractiveBlock;
            g.RefractiveIndex = GlassIndex;
            source = Emitter(LaserColor.Blue);
            Box("透射观测屏", OpticalSurfaceType.Absorber, new Vector2(1.25f, .05f), new Vector2(.13f, 6.2f));
            Box("反射观测屏", OpticalSurfaceType.Absorber, new Vector2(-2.65f, -3.4f), new Vector2(7.8f, .13f));
        }

        private void BuildGravityLens()
        {
            var t = Child("微型黑洞奇点", new Vector2(-2.6f, 0f));
            LuminaPhysicsLayers.Assign(t.gameObject, OpticalSurfaceType.GravityWell);
            t.gameObject.AddComponent<PolygonCollider2D>().points = OpticalSurfaceBehaviour.RegularPolygon(16, 2.35f);
            var well = t.gameObject.AddComponent<OpticalSurfaceBehaviour>();
            well.SurfaceType = OpticalSurfaceType.GravityWell;
            well.GravityStrength = 3.2f;
            well.EventHorizonRadius = .44f;
            well.InfluenceRadius = 2.35f;
            source = Emitter(LaserColor.Cyan);
            Box("引力观测屏", OpticalSurfaceType.Absorber, new Vector2(1.9f, -.3f), new Vector2(.14f, 6.8f));
        }

        private void ParameterRange(out float min, out float max, out float step)
        {
            switch (CurrentExperiment)
            {
                case Experiment.Reflection: min = 10; max = 75; step = 5; break;
                case Experiment.BounceBudget: min = 2; max = 20; step = 2; break;
                case Experiment.SegmentBudget: min = 8; max = 64; step = 8; break;
                case Experiment.Dispersion: min = 25; max = 62; step = 2; break;
                case Experiment.GravityLens: min = .3f; max = 2.2f; step = .15f; break;
                case Experiment.Routes: min = 1; max = 4; step = 1; break;
                case Experiment.Portal: min = -125; max = -55; step = 5; break;
                case Experiment.Amplifier: min = 1.05f; max = 2.65f; step = .05f; break;
                case Experiment.Pulse: min = 3.6f; max = 5.9f; step = .1f; break;
                case Experiment.Aiming: min = 1; max = 5; step = 1; break;
                case Experiment.Counterattack: min = 1; max = 3; step = 1; break;
                default: min = 30; max = 60; step = 1; break;
            }
        }

        /// <summary>调整当前实验的入射角或预算，在下一次正常仿真中更新画面及两种算法的测量结果。</summary>
        public void SetParameter(float value)
        {
            ParameterRange(out float min, out float max, out _);
            ParameterValue = Mathf.Clamp(value, min, max);
            if (CurrentExperiment == Experiment.BounceBudget || CurrentExperiment == Experiment.SegmentBudget ||
                CurrentExperiment == Experiment.Routes || CurrentExperiment == Experiment.Aiming ||
                CurrentExperiment == Experiment.Counterattack)
                ParameterValue = Mathf.Round(ParameterValue);
            if (apparatus)
            {
                if (IsApplied)
                {
                    InstallExperiment();
                    return;
                }
                InvalidateMeasurement();
                ApplyParameter();
                simulation.MarkDirty();
                RefreshControls();
            }
        }

        private void ApplyParameter()
        {
            switch (CurrentExperiment)
            {
                case Experiment.Reflection:
                    float i = ParameterValue * Mathf.Deg2Rad;
                    Vector2 incoming = new Vector2(Mathf.Sin(i), -Mathf.Cos(i));
                    Vector2 reflected = new Vector2(incoming.x, -incoming.y);
                    source.transform.position = MirrorHit - incoming * 3.25f;
                    source.LocalDirection = incoming;
                    screen.position = MirrorHit + reflected * 3.25f;
                    screen.rotation = Quaternion.Euler(0, 0, -ParameterValue);
                    break;
                case Experiment.BounceBudget:
                    simulation.Settings.MaxBounces = (int)ParameterValue;
                    break;
                case Experiment.SegmentBudget:
                    simulation.Settings.MaxTotalSegments = (int)ParameterValue;
                    break;
                case Experiment.CriticalAngle:
                    // 斜面外法线与 x 轴夹角 45°。先选定内部角 β，再用入射面的斯涅尔定律反推出空气侧角度。
                    float internalAngle = (45f - ParameterValue) * Mathf.Deg2Rad;
                    float airAngle = Mathf.Asin(GlassIndex * Mathf.Sin(internalAngle));
                    Vector2 airDir = new Vector2(Mathf.Cos(airAngle), Mathf.Sin(airAngle));
                    source.transform.position = PrismEntry - 2.05f * airDir;
                    source.LocalDirection = airDir;
                    break;
                case Experiment.Dispersion:
                    // 左斜边外法线朝向 150°（方向 (-0.866, 0.5)）；入射方向与 -外法线（-30°）夹角为 ParameterValue。
                    Vector2 hitPoint = new Vector2(-3.90f, 0.1686f);
                    float dirDeg = -30f + ParameterValue;
                    Vector2 dispDir = new Vector2(Mathf.Cos(dirDeg * Mathf.Deg2Rad), Mathf.Sin(dirDeg * Mathf.Deg2Rad));
                    source.transform.position = hitPoint - dispDir * 2.45f;
                    source.LocalDirection = dispDir;
                    break;
                case Experiment.GravityLens:
                    source.transform.position = new Vector2(-6.75f, ParameterValue);
                    source.LocalDirection = Vector2.right;
                    break;
            }
        }

        private void Step(int sign)
        {
            ParameterRange(out _, out _, out float step);
            SetParameter(ParameterValue + sign * step);
        }

        private void Measure(RayTraceResult result)
        {
            // 手动转镜、开门或调整参数会产生新光路，避免继续回放旧光段。
            if (beamRenderer && beamRenderer.IsReplaying) beamRenderer.StopReplay();
            if (export) export.interactable = result != null;
            if (replay) replay.interactable = beamRenderer && result != null && result.Segments.Count > 0;
            if (result == null)
            {
                LastComparison = null;
                if (comparison) comparison.text = string.Empty;
                if (comparisonValues) comparisonValues.text = string.Empty;
                if (measured) measured.text = string.Empty;
                return;
            }
            if (!apparatus) return;
            LastComparison = simulation.CompareEngines();
            var stats = result.Stats;
            var report = LastComparison;
            comparison.text = "最大交点偏差\n最大角度偏差\nPhysics2D 耗时\nAnalytical2D 耗时\n光段总数\n" +
                (report.TopologyMatches ? "匹配交点数" : "未匹配光段数");
            comparisonValues.text = $"{report.MaxPositionError:G4} u\n{report.MaxAngleErrorDeg:G4}°\n" +
                $"{report.PhysicsTimeUs:F1} µs\n{report.AnalyticalTimeUs:F1} µs\n{stats.TotalSegments}\n" +
                (report.TopologyMatches ? $"{report.ComparedHitCount} 个" :
                 $"物理 {report.UnmatchedPhysicsSegments} / 解析 {report.UnmatchedAnalyticalSegments}");
            switch (CurrentExperiment)
            {
                case Experiment.Reflection:
                    var first = result.Segments.Count > 0 ? result.Segments[0] : default;
                    measured.text = first.DidHit && first.HitSurfaceType == OpticalSurfaceType.PlaneMirror ?
                        $"入射角 {first.IncidentAngleDeg:F1}°   /   反射角 {first.ReflectedAngleDeg:F1}°" : "光束未命中镜面";
                    break;
                case Experiment.BounceBudget:
                    measured.text = $"最多反射 {stats.MaxBounceDepth} 次\n" +
                        (stats.BounceLimitReached ? "已达单条光路的反射次数上限" : "光路已结束");
                    break;
                case Experiment.SegmentBudget:
                    measured.text = $"已生成 {stats.TotalSegments} 段\n" +
                        (stats.SegmentLimitReached ? "已达光段总数上限" : "光路已结束");
                    break;
                case Experiment.CriticalAngle:
                    measured.text = "光束未命中棱镜斜面";
                    foreach (var segment in result.Segments)
                    {
                        if (!segment.IsInternalRefraction || !segment.DidHit) continue;
                        float critical = Mathf.Asin(1f / GlassIndex) * Mathf.Rad2Deg;
                        measured.text = $"入射角 {segment.IncidentAngleDeg:F1}°   /   临界角 {critical:F2}°\n" +
                            (segment.IsTotalInternalReflection ? "斜面发生全内反射" : $"斜面处的折射角为 {segment.RefractedAngleDeg:F1}°");
                        break;
                    }
                    break;
                case Experiment.Dispersion:
                    float? redDeg = null, greenDeg = null, blueDeg = null;
                    foreach (var s in result.Segments)
                    {
                        if (s.IsInternalRefraction || s.ParentSegmentId < 0) continue;
                        float a = Mathf.Atan2(s.Direction.y, s.Direction.x) * Mathf.Rad2Deg;
                        if (s.Color == LaserColor.Red) redDeg = a;
                        else if (s.Color == LaserColor.Green) greenDeg = a;
                        else if (s.Color == LaserColor.Blue) blueDeg = a;
                    }
                    if (redDeg.HasValue && greenDeg.HasValue && blueDeg.HasValue)
                    {
                        float spread = Mathf.Abs(Mathf.DeltaAngle(redDeg.Value, blueDeg.Value));
                        measured.text = $"R {redDeg.Value:F1}°  |  G {greenDeg.Value:F1}°  |  B {blueDeg.Value:F1}°\n红蓝出射光夹角 Δθ = {spread:F2}°";
                    }
                    else measured.text = "未检测到全部三色出射光，请调整入射角。";
                    break;
                case Experiment.GravityLens:
                    if (result.Segments.Count > 0)
                    {
                        var last = result.Segments[result.Segments.Count - 1];
                        if (last.DidHit && last.HitSurfaceType == OpticalSurfaceType.GravityWell)
                            measured.text = "光束已被黑洞捕获。\n试着增大入射光束的偏移量。";
                        else
                        {
                            float bend = Vector2.Angle(Vector2.right, last.Direction);
                            measured.text = $"入射与出射方向夹角 Δθ = {bend:F2}°\n光段总数 {result.Segments.Count}";
                        }
                    }
                    break;
                default:
                    measured.text = MeasureApplied(result);
                    break;
            }
        }

        private void BuildPanel()
        {
            canvas = RuntimeUIBuilder.CreateCanvas(transform, "图形学实验室");
            var frame = RuntimeUIBuilder.Frame(canvas);
            var header = RuntimeUIBuilder.GlassPanel(frame, "实验名称", 24, 24, 460, 80, blocks: false);
            AstralGraphic.Draw(header, "Emblem", AstralGraphic.Motif.Compass, 24, 18, 44, 44, RuntimeUIBuilder.Gold);
            title = RuntimeUIBuilder.Label(header, string.Empty, 90, 0, 356, 80, 32, RuntimeUIBuilder.White, TextAnchor.MiddleLeft, true);
            BuildAppliedControls(frame, header);
            var panel = RuntimeUIBuilder.GlassPanel(frame, "实验控制台", 1348, 24, 548, 1032);
            AstralGraphic.Draw(panel, "Lab icon", AstralGraphic.Motif.Lab, 28, 21, 36, 36, RuntimeUIBuilder.Gold);
            RuntimeUIBuilder.Label(panel, "算法实验室", 76, 12, 164, 52, 29, RuntimeUIBuilder.White, TextAnchor.MiddleLeft, true);
            basics = RuntimeUIBuilder.ActionButton(panel, "原理实验", 246, 16, 132, 44, () => SelectPreset(lastBasic));
            applied = RuntimeUIBuilder.ActionButton(panel, "实战实验", 388, 16, 132, 44, () => SelectPreset(lastApplied));
            for (int i = 0; i < Names.Length; i++)
            {
                int index = i;
                presets[i] = RuntimeUIBuilder.ActionButton(panel, Names[i],
                    28 + (i % 2) * 250,
                    78 + (i % PageSize / 2) * 52,
                    240, 44, () => SelectPreset(index));
            }
            instructions = RuntimeUIBuilder.Label(panel, string.Empty, 28, 238, 492, 92, 20, RuntimeUIBuilder.Muted, TextAnchor.UpperLeft);
            instructions.resizeTextForBestFit = true;
            instructions.resizeTextMinSize = 17;
            instructions.resizeTextMaxSize = 20;
            RuntimeUIBuilder.Box(panel, "参数分隔", 28, 338, 492, 2, RuntimeUIBuilder.Line, false);
            parameter = RuntimeUIBuilder.Label(panel, string.Empty, 28, 352, 339, 52, 25, RuntimeUIBuilder.White, TextAnchor.MiddleLeft, true);
            decrement = RuntimeUIBuilder.ActionButton(panel, "−", 372, 353, 66, 48, () => Step(-1));
            increment = RuntimeUIBuilder.ActionButton(panel, "+", 452, 353, 66, 48, () => Step(1));
            measured = RuntimeUIBuilder.Label(panel, string.Empty, 28, 416, 492, 74, 23, RuntimeUIBuilder.Cyan, TextAnchor.UpperLeft);
            measured.resizeTextForBestFit = true;
            measured.resizeTextMinSize = 18;
            measured.resizeTextMaxSize = 23;
            RuntimeUIBuilder.Label(panel, "光线追踪算法", 28, 504, 492, 40, 24, RuntimeUIBuilder.White, TextAnchor.MiddleLeft, true);
            physics = RuntimeUIBuilder.ActionButton(panel, "Physics2D", 28, 554, 240, 52, () => SelectBackend(TraceBackend.Physics2D));
            analytical = RuntimeUIBuilder.ActionButton(panel, "Analytical2D", 278, 554, 240, 52, () => SelectBackend(TraceBackend.Analytical2D));
            RuntimeUIBuilder.Label(panel, "两种算法的测量结果", 28, 630, 492, 42, 24, RuntimeUIBuilder.White, TextAnchor.MiddleLeft, true);
            comparison = RuntimeUIBuilder.Label(panel, string.Empty, 28, 682, 212, 198, 21, RuntimeUIBuilder.Muted, TextAnchor.UpperLeft);
            comparisonValues = RuntimeUIBuilder.Label(panel, string.Empty, 244, 682, 274, 198, 21, RuntimeUIBuilder.White, TextAnchor.UpperRight);
            export = RuntimeUIBuilder.ActionButton(panel, "导出实验数据", 28, 886, 490, 48, ExportReport, false, ExportCaption);
            export.GetComponentInChildren<Text>().fontSize = 20;
            var angles = RuntimeUIBuilder.ActionButton(panel, "角度标注  Tab", 28, 946, 172, 56, () => overlay.Toggle());
            angles.GetComponentInChildren<Text>().fontSize = 21;
            replay = RuntimeUIBuilder.ActionButton(panel, "光路回放", 210, 946, 142, 56, ToggleReplay);
            RuntimeUIBuilder.ActionButton(panel, "返回主菜单", 362, 946, 156, 56, Back);
        }

        private void InvalidateMeasurement()
        {
            if (beamRenderer && beamRenderer.IsReplaying) beamRenderer.StopReplay();
            if (export) export.interactable = false;
            if (replay) replay.interactable = false;
            LastComparison = null;
        }

        private void ToggleReplay()
        {
            if (!beamRenderer) return;
            if (beamRenderer.IsReplaying) beamRenderer.StopReplay();
            else beamRenderer.PlayReplay(3f);
            RefreshReplayButton();
        }

        private void Update() => RefreshReplayButton();

        private void RefreshReplayButton()
        {
            bool playing = beamRenderer && beamRenderer.IsReplaying;
            if (playing == showingReplay) return;
            showingReplay = playing;
            RuntimeUIBuilder.ReplaceCaption(replay, playing ? "停止回放" : "光路回放");
            SetHighlight(replay, playing);
        }

        /// <summary>从当前追踪结果生成可复核的 Markdown 快照。父段标识保留分光分支和虫洞前后的对应关系。</summary>
        public string BuildReport()
        {
            if (LastComparison == null || simulation.LastResult == null) return string.Empty;
            var sb = new StringBuilder();
            sb.AppendLine("# LuminaReflect 2D 计算机图形学算法实验报告");
            sb.AppendLine();
            sb.AppendLine($"- 生成时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"- 当前实验：{Names[(int)CurrentExperiment]}（{parameter.text.Trim()}）");
            if (IsApplied) sb.AppendLine($"- 关卡来源：{origin.text}");
            sb.AppendLine($"- 光路引擎：{simulation.Backend}");
            sb.AppendLine($"- 测量结果：{measured.text.Replace("\n", " / ")}");
            sb.AppendLine($"- 匹配交点数：{LastComparison.ComparedHitCount}");
            sb.AppendLine($"- 光段拓扑：{(LastComparison.TopologyMatches ? "一致" : "不一致")}");
            sb.AppendLine($"- 最大交点偏差：`{LastComparison.MaxPositionError:G4} u`");
            sb.AppendLine($"- 最大角度偏差：`{LastComparison.MaxAngleErrorDeg:G4}°`");
            sb.AppendLine($"- Physics2D 耗时：`{LastComparison.PhysicsTimeUs:F1} µs`");
            sb.AppendLine($"- Analytical2D 耗时：`{LastComparison.AnalyticalTimeUs:F1} µs`");
            sb.AppendLine();
            sb.AppendLine("## 光段明细");
            sb.AppendLine();
            sb.AppendLine("| 光段 | 父段 | 起点 (u) | 终点 (u) | 光色 | 能量 | 命中表面 |");
            sb.AppendLine("|---:|---:|:---|:---|:---|---:|:---|");
            foreach (var ray in simulation.LastResult.Segments)
            {
                string parent = ray.ParentSegmentId < 0 ? "光源" : ray.ParentSegmentId.ToString();
                string hit = ray.DidHit ? $"{ray.HitSurfaceType} #{ray.HitSurfaceId}" : "未命中";
                sb.AppendLine($"| {ray.SegmentId} | {parent} | {ray.StartPoint:F4} | {ray.EndPoint:F4} | " +
                    $"{ray.Color} | {ray.Energy:G5} | {hit} |");
            }
            return sb.ToString();
        }

        private void ExportReport()
        {
            string report = BuildReport();
            if (string.IsNullOrEmpty(report)) return;
            string dir = Path.Combine(Application.persistentDataPath, "Reports");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "AlgorithmLab_Report.md");
            File.WriteAllText(file, report, Encoding.UTF8);
            RuntimeUIBuilder.ReplaceCaption(export, "已导出至 Reports/AlgorithmLab_Report.md");
        }

        private void RefreshControls()
        {
            RuntimeUIBuilder.ReplaceCaption(export, ExportCaption);
            title.text = Names[(int)CurrentExperiment];
            RuntimeUIBuilder.SetParagraph(instructions, Instructions[(int)CurrentExperiment]);
            switch (CurrentExperiment)
            {
                case Experiment.Reflection: parameter.text = $"镜面入射角   {ParameterValue:F0}°"; break;
                case Experiment.BounceBudget: parameter.text = $"反射上限   {ParameterValue:F0} 次"; break;
                case Experiment.SegmentBudget: parameter.text = $"光段总数上限   {ParameterValue:F0}"; break;
                case Experiment.Dispersion: parameter.text = $"白光入射角   {ParameterValue:F0}°"; break;
                case Experiment.GravityLens: parameter.text = $"入射光束偏移量   {ParameterValue:F2} u"; break;
                case Experiment.CriticalAngle: parameter.text = $"斜面入射角   {ParameterValue:F1}°"; break;
                default: RefreshApplied(); break;
            }
            ParameterRange(out float min, out float max, out _);
            decrement.interactable = ParameterValue > min;
            increment.interactable = ParameterValue < max;
            SetHighlight(basics, !IsApplied);
            SetHighlight(applied, IsApplied);
            for (int i = 0; i < presets.Length; i++)
            {
                bool shown = (i >= PageSize) == IsApplied;
                presets[i].gameObject.SetActive(shown);
                if (shown) SetHighlight(presets[i], i == (int)CurrentExperiment);
            }
            SetHighlight(physics, simulation.Backend == TraceBackend.Physics2D);
            SetHighlight(analytical, simulation.Backend == TraceBackend.Analytical2D);
        }

        private static void SetHighlight(Button button, bool active)
        {
            var palette = button.colors;
            palette.normalColor = active ? RuntimeUIBuilder.Gold : RuntimeUIBuilder.Card;
            palette.highlightedColor = active ? Color.Lerp(RuntimeUIBuilder.Gold, Color.white, .24f)
                : Color.Lerp(RuntimeUIBuilder.Card, RuntimeUIBuilder.Line, .65f);
            palette.selectedColor = active ? palette.normalColor : palette.highlightedColor;
            button.colors = palette;
            if (button.targetGraphic) button.targetGraphic.CrossFadeColor(palette.normalColor, 0f, true, true);
            button.GetComponentInChildren<Text>().color = active ? RuntimeUIBuilder.Ink : RuntimeUIBuilder.White;
        }
    }
}
