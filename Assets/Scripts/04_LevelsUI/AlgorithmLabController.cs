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
    /// <summary>可调的光学实验台。支持 6 大图形学实验、双引擎实时误差对照与一键导出 Markdown 实验报告。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LaserSimulationManager), typeof(OpticalInputController), typeof(SceneVisualStyler))]
    public sealed class AlgorithmLabController : MonoBehaviour
    {
        public enum Experiment { Reflection, BounceBudget, SegmentBudget, CriticalAngle, Dispersion, GravityLens }

        private static readonly string[] Names = {
            "单次反射", "双镜反射上限", "分光树段数上限", "折射与临界角", "棱镜色散", "引力透镜"
        };
        private static readonly string[] Instructions = {
            "改变入射角，观察镜面法线两侧的角度。",
            "平行镜之间略微倾斜的光束逐次前进。调整反射上限，比较实际达到的深度。",
            "两个平行分光镜不断分出透射支路。此实验关闭能量剪枝，将反射预算提高至 100，单独测量总段数上限。",
            "空气射入玻璃后，调节光束在斜面内侧的入射角。跨过临界角时，透射光转为全内反射。",
            "牛顿三棱镜色散：白光按 RGB 波长不同折射率（nR < nG < nB）分裂成红、绿、蓝三束独立光谱！",
            "广义相对论类比引力透镜：调节光线瞄准距，观察 RK4 数值积分下的弧形弯曲偏折与黑洞事件视界吞噬！"
        };
        private const float GlassIndex = 1.5f;
        private const float DispersionIndex = 1.54f;
        private const float DispersionStrength = 0.09f;
        private static readonly Vector2 MirrorHit = new Vector2(-2.45f, -.7f);
        private static readonly Vector2 PrismEntry = new Vector2(-4.65f, -.25f);

        private LaserSimulationManager simulation;
        private OpticalInputController input;
        private CGMathOverlayRenderer overlay;
        private Transform apparatus, screen;
        private LaserEmitter source;
        private RayTraceSettings previousSettings;
        private TraceBackend previousBackend;
        private Func<Vector2,bool> previousPointerBlock;
        private Canvas canvas;
        private readonly Button[] presets = new Button[6];
        private Button physics, analytical, decrement, increment;
        private Text instructions, parameter, measured, comparison, title;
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
            previousSettings = simulation.Settings;
            previousBackend = simulation.Backend;
            previousPointerBlock = input.PointerBlocked;
            input.PointerBlocked = IsPointerBlocked;
            input.EscapeRequested += Back;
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
            if (input.PointerBlocked == IsPointerBlocked) input.PointerBlocked = previousPointerBlock;
            previousPointerBlock = null;
            simulation.OnRayTraceUpdated -= Measure;
            ClearApparatus();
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

        /// <summary>实验顺序为单镜、平行双镜、双分光镜和三角棱镜。</summary>
        public void SelectPreset(int index)
        {
            if (index < 0 || index >= Names.Length) throw new ArgumentOutOfRangeException(nameof(index));
            CurrentExperiment = (Experiment)index;
            switch (CurrentExperiment)
            {
                case Experiment.BounceBudget: ParameterValue = 20; break;
                case Experiment.SegmentBudget: ParameterValue = 64; break;
                case Experiment.Dispersion: ParameterValue = 42; break;
                case Experiment.GravityLens: ParameterValue = 1.4f; break;
                default: ParameterValue = 45; break;
            }
            if (started && isActiveAndEnabled) InstallExperiment();
        }

        public void SelectBackend(TraceBackend backend)
        {
            simulation.Backend = backend;
            simulation.MarkDirty();
            RefreshControls();
        }

        private void ClearApparatus()
        {
            if (apparatus)
            {
                // Destroy 在帧尾生效；立即注销旧装置，避免两个预设在同一次射线查询中共存。
                apparatus.gameObject.SetActive(false);
                Destroy(apparatus.gameObject);
                apparatus = null;
            }
            source = null;
            screen = null;
            LastComparison = null;
        }

        private void InstallExperiment()
        {
            ClearApparatus();
            simulation.Settings = new RayTraceSettings();
            apparatus = new GameObject(Names[(int)CurrentExperiment]).transform;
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
            }
            ApplyParameter();
            apparatus.gameObject.SetActive(true);
            simulation.MarkDirty();
            comparison.text = "等待光路测量";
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
                // 等边三棱镜：白光从左侧斜射进入，色散分裂为红、绿、蓝三束独立出射光谱。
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
                default: min = 30; max = 60; step = 1; break;
            }
        }

        /// <summary>调整当前实验的入射角或预算，在下一次正常仿真中更新画面及双引擎测量。</summary>
        public void SetParameter(float value)
        {
            ParameterRange(out float min, out float max, out _);
            ParameterValue = Mathf.Clamp(value, min, max);
            if (CurrentExperiment == Experiment.BounceBudget || CurrentExperiment == Experiment.SegmentBudget)
                ParameterValue = Mathf.Round(ParameterValue);
            if (apparatus)
            {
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
            if (result == null)
            {
                LastComparison = null;
                if (comparison) comparison.text = string.Empty;
                if (measured) measured.text = string.Empty;
                return;
            }
            if (!apparatus) return;
            LastComparison = simulation.CompareEngines();
            var stats = result.Stats;
            var report = LastComparison;
            comparison.text = $"最大交点偏差    {report.MaxPositionError:G4} u\n" +
                $"最大角度偏差    {report.MaxAngleErrorDeg:G4}°\n" +
                $"Physics2D       {report.PhysicsTimeUs:F1} µs\n" +
                $"Analytical2D    {report.AnalyticalTimeUs:F1} µs\n" +
                $"射线总段数        {stats.TotalSegments}\n" +
                (report.TopologyMatches ? $"拓扑匹配           {report.ComparedHitCount} 个命中" :
                 $"未配对段           物理 {report.UnmatchedPhysicsSegments} / 解析 {report.UnmatchedAnalyticalSegments}");
            switch (CurrentExperiment)
            {
                case Experiment.Reflection:
                    var first = result.Segments.Count > 0 ? result.Segments[0] : default;
                    measured.text = first.DidHit && first.HitSurfaceType == OpticalSurfaceType.PlaneMirror ?
                        $"入射 {first.IncidentAngleDeg:F1}°   /   反射 {first.ReflectedAngleDeg:F1}°" : "光束未命中镜面";
                    break;
                case Experiment.BounceBudget:
                    measured.text = $"最大反射深度  {stats.MaxBounceDepth}\n" +
                        (stats.BounceLimitReached ? "已触发单路反射上限" : "光路已结束");
                    break;
                case Experiment.SegmentBudget:
                    measured.text = $"已生成 {stats.TotalSegments} 段\n" +
                        (stats.SegmentLimitReached ? "已触发全图段数上限" : "光路已结束");
                    break;
                case Experiment.CriticalAngle:
                    measured.text = "光束未命中棱镜斜面";
                    foreach (var segment in result.Segments)
                    {
                        if (!segment.IsInternalRefraction || !segment.DidHit) continue;
                        float critical = Mathf.Asin(1f / GlassIndex) * Mathf.Rad2Deg;
                        measured.text = $"斜面入射 {segment.IncidentAngleDeg:F1}°   /   临界 {critical:F2}°\n" +
                            (segment.IsTotalInternalReflection ? "斜面发生全内反射" : $"斜面折射出射 {segment.RefractedAngleDeg:F1}°");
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
                    if (redDeg.HasValue && blueDeg.HasValue)
                    {
                        float spread = Mathf.Abs(Mathf.DeltaAngle(redDeg.Value, blueDeg.Value));
                        measured.text = $"R {redDeg.Value:F1}°  |  G {(greenDeg ?? 0f):F1}°  |  B {blueDeg.Value:F1}°\n总色散角 Δθ = {spread:F2}°";
                    }
                    else measured.text = "调节入射角观察三原色色散光谱";
                    break;
                case Experiment.GravityLens:
                    if (result.Segments.Count > 0)
                    {
                        var last = result.Segments[result.Segments.Count - 1];
                        if (last.DidHit && last.HitSurfaceType == OpticalSurfaceType.GravityWell)
                            measured.text = "⚠ 光束落入黑洞事件视界被吞噬！\n增大瞄准距可形成引力弹弓弧线";
                        else
                        {
                            float bend = Vector2.Angle(Vector2.right, last.Direction);
                            measured.text = $"RK4 引力弯曲总偏折角 Δθ = {bend:F2}°\n采样弧段数 {result.Segments.Count}";
                        }
                    }
                    break;
            }
        }

        private void BuildPanel()
        {
            canvas = RuntimeUIBuilder.CreateCanvas(transform, "图形学实验室");
            var frame = RuntimeUIBuilder.Frame(canvas);
            var header = RuntimeUIBuilder.GlassPanel(frame, "实验名称", 42, 36, 570, 84, RuntimeUIBuilder.Surface, new Color(RuntimeUIBuilder.Gold.r, RuntimeUIBuilder.Gold.g, RuntimeUIBuilder.Gold.b, 0.42f), false);
            RuntimeUIBuilder.Box(header, "Accent", 0, 14, 5, 56, RuntimeUIBuilder.Gold, false);
            title = RuntimeUIBuilder.Label(header, string.Empty, 24, 8, 525, 68, 32, RuntimeUIBuilder.White, TextAnchor.MiddleLeft, true, true);
            var panel = RuntimeUIBuilder.GlassPanel(frame, "实验控制台", 1342, 24, 548, 1032, RuntimeUIBuilder.Surface, new Color(RuntimeUIBuilder.Gold.r, RuntimeUIBuilder.Gold.g, RuntimeUIBuilder.Gold.b, 0.42f));
            RuntimeUIBuilder.Label(panel, "✦ 算法实验室", 28, 16, 480, 50, 34, RuntimeUIBuilder.Gold, TextAnchor.MiddleLeft, true, true);
            for (int i = 0; i < Names.Length; i++)
            {
                int index = i;
                presets[i] = RuntimeUIBuilder.ActionButton(panel, Names[i],
                    28 + (i % 2) * 250,
                    78 + (i / 2) * 52,
                    240, 44, () => SelectPreset(index));
            }
            instructions = RuntimeUIBuilder.Label(panel, string.Empty, 28, 238, 492, 92, 20, RuntimeUIBuilder.Muted, TextAnchor.UpperLeft);
            RuntimeUIBuilder.Box(panel, "参数分隔", 28, 338, 492, 2, RuntimeUIBuilder.Line, false);
            parameter = RuntimeUIBuilder.Label(panel, string.Empty, 28, 352, 339, 52, 25, RuntimeUIBuilder.White, TextAnchor.MiddleLeft, true);
            decrement = RuntimeUIBuilder.ActionButton(panel, "−", 372, 353, 66, 48, () => Step(-1));
            increment = RuntimeUIBuilder.ActionButton(panel, "+", 452, 353, 66, 48, () => Step(1));
            measured = RuntimeUIBuilder.Label(panel, string.Empty, 28, 416, 492, 74, 23, RuntimeUIBuilder.Cyan, TextAnchor.UpperLeft);
            RuntimeUIBuilder.Label(panel, "追踪后端", 28, 504, 492, 40, 24, RuntimeUIBuilder.White, TextAnchor.MiddleLeft, true);
            physics = RuntimeUIBuilder.ActionButton(panel, "Physics2D", 28, 554, 240, 52, () => SelectBackend(TraceBackend.Physics2D));
            analytical = RuntimeUIBuilder.ActionButton(panel, "Analytical2D", 278, 554, 240, 52, () => SelectBackend(TraceBackend.Analytical2D));
            RuntimeUIBuilder.Label(panel, "双引擎测量", 28, 630, 492, 42, 24, RuntimeUIBuilder.White, TextAnchor.MiddleLeft, true);
            comparison = RuntimeUIBuilder.Label(panel, string.Empty, 28, 682, 492, 198, 22, RuntimeUIBuilder.Muted, TextAnchor.UpperLeft);
            RuntimeUIBuilder.ActionButton(panel, "导出实验数据", 28, 886, 490, 48, ExportReport, false, "✦ 导出实验测量报告 (Markdown)");
            RuntimeUIBuilder.ActionButton(panel, "角度标注  Tab", 28, 946, 240, 56, () => overlay.Toggle());
            RuntimeUIBuilder.ActionButton(panel, "返回主菜单", 278, 946, 240, 56, Back);
        }

        private void ExportReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# LuminaReflect 2D 计算机图形学算法实验报告");
            sb.AppendLine();
            sb.AppendLine($"- 生成时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"- 当前实验：{Names[(int)CurrentExperiment]}（参数 = {ParameterValue:F2}）");
            sb.AppendLine($"- 实测结论：{measured.text.Replace("\n", " / ")}");
            if (LastComparison != null)
            {
                sb.AppendLine($"- 最大交点偏差：`{LastComparison.MaxPositionError:G4} u`");
                sb.AppendLine($"- 最大角度偏差：`{LastComparison.MaxAngleErrorDeg:G4}°`");
                sb.AppendLine($"- Physics2D 耗时：`{LastComparison.PhysicsTimeUs:F1} µs`");
                sb.AppendLine($"- Analytical2D 耗时：`{LastComparison.AnalyticalTimeUs:F1} µs`");
            }
            string dir = Path.Combine(Application.persistentDataPath, "Reports");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "AlgorithmLab_Report.md");
            File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
            comparison.text += "\n✓ 已导出至 Reports/AlgorithmLab_Report.md";
        }

        private void RefreshControls()
        {
            title.text = Names[(int)CurrentExperiment];
            instructions.text = Instructions[(int)CurrentExperiment];
            switch (CurrentExperiment)
            {
                case Experiment.Reflection: parameter.text = $"镜面入射角   {ParameterValue:F0}°"; break;
                case Experiment.BounceBudget: parameter.text = $"反射上限   {ParameterValue:F0}"; break;
                case Experiment.SegmentBudget: parameter.text = $"总段数上限   {ParameterValue:F0}"; break;
                case Experiment.Dispersion: parameter.text = $"白光入射角   {ParameterValue:F0}°"; break;
                case Experiment.GravityLens: parameter.text = $"引力瞄准距   {ParameterValue:F2} u"; break;
                default: parameter.text = $"斜面入射角   {ParameterValue:F1}°"; break;
            }
            ParameterRange(out float min, out float max, out _);
            decrement.interactable = ParameterValue > min;
            increment.interactable = ParameterValue < max;
            for (int i = 0; i < presets.Length; i++)
                SetHighlight(presets[i], i == (int)CurrentExperiment);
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
