// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using Lumina.OpticsCore;
using UnityEditor;
using UnityEngine;

namespace Lumina.Editor
{
    /// <summary>在内存中重建 JSON 的表面快照，用正式解析追踪器及机关规则验证两个独立的启动状态。</summary>
    public static class LevelSolvabilityValidator
    {
        private const float FrameTime = 1f / 60f;
        // 反馈门可能永远振荡。预算耗尽返回“未收敛”，不能将暂时亮起视为稳定参考解。
        private const int MaxFrames = 18000;

        /// <summary>目标中心与光线实际命中点独立保存；未命中时可查最近的真实分支终点。</summary>
        public sealed class TargetReport
        {
            public int Id { get; internal set; }
            public Vector2 Position { get; internal set; }
            public LaserColor RequiredColor { get; internal set; }
            public bool ExactColor { get; internal set; }
            public float MinRequiredEnergy { get; internal set; }
            public LaserColor HitColor { get; internal set; }
            public float HitEnergy { get; internal set; }
            public float Charge { get; internal set; }
            public bool Satisfied => Charge >= 1f && HitColor.MatchesRequirement(RequiredColor, ExactColor) &&
                (MinRequiredEnergy <= 0f || HitEnergy >= MinRequiredEnergy - 0.01f);
            public Vector2[] HitPoints { get; internal set; }
            public RaySegment? NearestTerminal { get; internal set; }
        }

        /// <summary>保留稳态判定、整个时间区间内是否曾通关，以及最后一帧的完整光路树。</summary>
        public sealed class PoseReport
        {
            public bool Settled { get; internal set; }
            public bool EverCleared { get; internal set; }
            public bool AnyHazardTriggered { get; internal set; }
            public int FirstClearFrame { get; internal set; }
            public RayTraceResult FirstClearTrace { get; internal set; }
            public int Frames { get; internal set; }
            public RayTraceResult Trace { get; internal set; }
            public RaySegment[] Terminals { get; internal set; }
            public TargetReport[] Targets { get; internal set; }
            public Dictionary<int, bool> ActiveSwitches { get; } = new Dictionary<int, bool>();
            public Dictionary<int, Vector2> GatePositions { get; } = new Dictionary<int, Vector2>();
        }

        /// <summary>初始态任何一帧通关或参考解不能持续点亮所有目标或触发危险核都判为失败。</summary>
        public sealed class LevelValidationReport
        {
            public PoseReport Initial { get; internal set; }
            public PoseReport Solution { get; internal set; }
            public bool Passed => Initial.Settled && !Initial.EverCleared && !Initial.AnyHazardTriggered &&
                Solution.Settled && Solution.EverCleared && !Solution.AnyHazardTriggered &&
                Solution.Targets.All(target => target.Satisfied);
        }

        /// <summary>从中性开关、关闭门和零充能分别推进开局与参考解。调用者可以直接传入测试关卡。</summary>
        public static LevelValidationReport Evaluate(LevelData level, int routeIndex = 0)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            var route = level.routes != null && level.routes.Length > 0 ? level.routes[routeIndex] : null;
            return new LevelValidationReport { Initial = TracePose(level, false), Solution = TracePose(level, true, route) };
        }

        [MenuItem("Tools/LuminaReflect/2. Validate All 12 Levels (Math & Constraints)")]
        public static void ValidateAllLevels()
        {
            var table = new StringBuilder("LuminaReflect | 12 关可解性校验\n关卡 | 结果 | 初始曾通关 | 参考解充满 | 光段 | 反射 | 目标实收颜色");
            var diagnostics = new List<string>();
            int failures = 0;
            for (int id = 1; id <= LevelCatalog.Count; id++)
            {
                string name = "Level_" + id.ToString("00", CultureInfo.InvariantCulture);
                try
                {
                    LevelData data = LevelJsonValidator.Read(id);
                    int count = data.routes?.Length ?? 0;
                    bool failed = false;
                    for (int route = 0; route < Math.Max(1,count); route++)
                    {
                        var report = Evaluate(data,route);
                        var trace = report.Solution.Trace;
                        string caption = name + " " + data.title + (count > 0 ? " · " + data.routes[route].name : "");
                        bool identified = count == 0 || RouteResult.Measure(data,trace).Index == route;
                        bool passed = report.Passed && identified && !trace.Stats.WasTruncated;
                        table.AppendLine().Append($"{caption} | {(passed ? "PASS" : "FAIL")} | " +
                            $"{report.Initial.EverCleared} | {report.Solution.Targets.Count(t => t.Satisfied)}/{report.Solution.Targets.Length} | " +
                            $"{trace.Stats.TotalSegments} | {trace.Stats.ReflectionCount} | " +
                            string.Join(", ", report.Solution.Targets.Select(t => $"#{t.Id} {t.HitColor}")));
                        if (passed) continue;
                        failed = true;
                        var details = new StringBuilder(caption);
                        if (!identified) details.AppendLine(" 光路识别条件与到靶分支不一致");
                        if (trace.Stats.WasTruncated) details.AppendLine(" 光路超出追踪预算");
                        AppendPose(details, "参考解", report.Solution);
                        AppendPose(details, "初始态", report.Initial);
                        if (report.Initial.EverCleared) AppendFirstClear(details, "初始态误通关", report.Initial);
                        if (report.Solution.EverCleared && !report.Solution.Targets.All(t => t.Satisfied))
                            AppendFirstClear(details, "参考解暂态通关", report.Solution);
                        diagnostics.Add(details.ToString());
                    }
                    if (failed) failures++;
                }
                catch (Exception error)
                {
                    failures++;
                    table.AppendLine().Append($"{name} | FAIL | {error.Message}");
                }
            }
            table.AppendLine().Append($"总计 {LevelCatalog.Count - failures}/{LevelCatalog.Count} 关通过。");
            if (failures == 0) Debug.Log(table.ToString());
            else
            {
                Debug.LogError(table.ToString());
                foreach (string detail in diagnostics) Debug.LogError(detail);
                // Unity 的 -executeMethod 对未处理异常返回非零退出码；保留全部关卡的表格再报告失败。
                if (Application.isBatchMode)
                    throw new InvalidDataException($"{failures} 关校验失败，详见目标坐标、分支终点和机关状态。");
            }
        }

        private static string Point(Vector2 point) => string.Format(CultureInfo.InvariantCulture,
            "({0:0.000}, {1:0.000})", point.x, point.y);

        private static void AppendFirstClear(StringBuilder text, string label, PoseReport pose)
        {
            text.AppendLine().Append($"  {label}发生在第 {pose.FirstClearFrame} 帧");
            foreach (var target in pose.Targets)
            {
                var hits = TargetHits(pose.FirstClearTrace, target.Id).Select(s => $"{s.Color} {Point(s.EndPoint)}");
                text.AppendLine().Append($"    目标 #{target.Id} 中心 {Point(target.Position)} | 首次充满同时实际命中 " +
                    string.Join(", ", hits));
            }
        }

        private static IEnumerable<RaySegment> TargetHits(RayTraceResult trace, int id) =>
            trace.Segments.Where(s => s.DidHit && s.HitSurfaceType == OpticalSurfaceType.Receiver && s.HitSurfaceId == id);

        private static void AppendPose(StringBuilder text, string label, PoseReport pose)
        {
            text.AppendLine().Append($"  {label} | {(pose.Settled ? "已收敛" : "未收敛")} | " +
                $"{pose.Frames} 帧 | 曾通关={pose.EverCleared}");
            foreach (var target in pose.Targets)
            {
                text.AppendLine().Append($"    目标 #{target.Id} 中心 {Point(target.Position)} | " +
                    $"要求 {target.RequiredColor} / 实收 {target.HitColor} | 充能 {target.Charge:P0} | " +
                    $"实际命中 {(target.HitPoints.Length == 0 ? "无" : string.Join(", ", target.HitPoints.Select(Point)))}");
                if (!target.Satisfied && target.NearestTerminal.HasValue)
                {
                    var end = target.NearestTerminal.Value;
                    string kind = end.DidHit ? $"{end.HitSurfaceType} #{end.HitSurfaceId}" : "射程终点";
                    text.Append($" | 最近分支终点 {Point(end.EndPoint)}，{kind}，段 #{end.SegmentId}，{end.Color}");
                }
                else if (!target.Satisfied && !target.NearestTerminal.HasValue) text.Append(" | 无光段终点");
            }
            foreach (var item in pose.ActiveSwitches) text.Append($" | 开关 #{item.Key}={item.Value}");
            foreach (var item in pose.GatePositions) text.Append($" | 门 #{item.Key}={Point(item.Value)}");
            foreach (var end in pose.Terminals)
            {
                string stop = end.DidHit ? $"{end.HitSurfaceType} #{end.HitSurfaceId}" : "达到射程";
                text.AppendLine().Append($"    光路末段 #{end.SegmentId}（发射源 {end.EmitterIndex}，{end.Color}）" +
                    $" → {Point(end.EndPoint)}，{stop}");
            }
        }

        // 由 LevelLoader 的单位缩放、零偏移 BoxCollider2D/PolygonCollider2D 构造规则得到同一组世界坐标顶点。
        private sealed class Surface : IOpticalSurface, IDispersiveSurface, IPortalSurface,
            IGravityWellSurface, ICurvedMirrorSurface, IEnergyAmplifierSurface
        {
            public int SurfaceId { get; }
            public OpticalSurfaceType SurfaceType { get; }
            public LaserColor SurfaceColor { get; }
            public float Reflectivity { get; set; } = RayTraceSettings.DefaultReflectivity;
            public float RefractiveIndex { get; }
            public bool IsDoubleSided => SurfaceType == OpticalSurfaceType.BeamSplitter;
            public Vector2 ReflectiveNormal { get; }
            public bool BlocksLaserOnHit { get; }
            public bool IsDispersive { get; }
            public float DispersionStrength { get; }
            public int LinkId { get; }
            public Vector2 PortalCenter => Position;
            public Vector2 PortalNormal => ReflectiveNormal;
            public Vector2 PortalTangent => new Vector2(ReflectiveNormal.y, -ReflectiveNormal.x);
            public Vector2 WellCenter => Position;
            public float GravityStrength { get; }
            public float EventHorizonRadius { get; }
            public float InfluenceRadius { get; }
            public Vector2 MirrorCenter => Position;
            public float CurvatureRadius { get; }
            public bool IsConcave { get; }
            public float AmplificationFactor { get; }
            internal Vector2 Position;
            private readonly Vector2[] offsets, points;

            internal Surface(int id, OpticalSurfaceType type, Vector2 center, float angle, Vector2 size,
                Vector2[] polygon = null, LaserColor color = LaserColor.White, float index = 1.5f, bool blocks = true,
                bool dispersive = false, float dispStrength = .09f, int linkId = 1,
                float gravStrength = .60f, float horizonR = .42f, float inflR = 2.15f,
                float curvR = 2.4f, bool concave = true, float ampFactor = 1.65f)
            {
                SurfaceId = id;
                SurfaceType = type;
                SurfaceColor = color;
                RefractiveIndex = Mathf.Max(.01f, index);
                BlocksLaserOnHit = blocks;
                IsDispersive = dispersive;
                DispersionStrength = Mathf.Clamp(dispStrength, 0f, .35f);
                LinkId = linkId != 0 ? linkId : 1;
                GravityStrength = Mathf.Clamp(gravStrength > 0f ? gravStrength : .60f, .05f, 12f);
                EventHorizonRadius = Mathf.Max(.15f, horizonR > 0f ? horizonR : .42f);
                InfluenceRadius = Mathf.Max(.5f, inflR > 0f ? inflR : 2.15f);
                CurvatureRadius = Mathf.Max(.4f, curvR > 0f ? curvR : 2.4f);
                IsConcave = concave;
                AmplificationFactor = Mathf.Clamp(ampFactor > 1f ? ampFactor : 1.65f, 1f, 3f);
                Position = center;
                Vector2 h = size * .5f;
                Vector2[] local;
                if (polygon != null && polygon.Length >= 3) local = polygon;
                else if (type == OpticalSurfaceType.GravityWell) local = OpticalSurfaceBehaviour.RegularPolygon(16, InfluenceRadius);
                else local = new[] { -h, new Vector2(h.x, -h.y), h, new Vector2(-h.x, h.y) };
                var rotation = Quaternion.Euler(0f, 0f, angle);
                ReflectiveNormal = ((Vector2)(rotation * Vector2.up)).normalized;
                offsets = local.Select(vertex => (Vector2)(rotation * vertex)).ToArray();
                points = new Vector2[offsets.Length];
            }

            public Vector2[] GetWorldConvexPolygon()
            {
                for (int i = 0; i < points.Length; i++) points[i] = Position + offsets[i];
                return points;
            }
        }

        private sealed class SwitchState
        {
            internal int Id;
            internal SwitchMode Mode;
            internal LaserColor Required;
            internal float Delay, DarkTime;
            internal bool Active;
        }

        private sealed class GateState
        {
            internal GateData Data;
            internal GateLogic Logic;
            internal Surface Shape;
            internal Vector2 Destination(Func<int, bool> active) =>
                LaserGate.ShouldOpen(Data.switchIds, Logic, active) ?
                    Data.position + (Data.openPosition - Data.position) : Data.position;
        }

        private static T EnumName<T>(string text) where T : struct, Enum => (T)Enum.Parse(typeof(T), text, true);
        private static LaserColor ColorOf(string text, LaserColor fallback) =>
            string.IsNullOrEmpty(text) ? fallback : EnumName<LaserColor>(text);

        private static PoseReport TracePose(LevelData level, bool solution, CampaignRoute route = null)
        {
            var shapes = new List<IOpticalSurface>();
            foreach (var o in level.optics)
            {
                if (o.fromInventory && !solution) continue;
                var pose = new OpticPose(o.initialPos,o.initialAngleDeg);
                if (solution && o.interactive)
                {
                    pose = new OpticPose(o.solutionPos,o.solutionAngleDeg);
                    if (route != null) pose = route.Pose(o.id,pose);
                }
                shapes.Add(new Surface(o.id, EnumName<OpticalSurfaceType>(o.type),
                    pose.Position, pose.AngleDeg, o.size, o.polygon,
                    ColorOf(o.color, LaserColor.White), o.refractiveIndex > 0f ? o.refractiveIndex : 1.5f, true,
                    o.isDispersive, o.dispersionStrength > 0f ? o.dispersionStrength : .09f, o.linkId,
                    o.gravityStrength, o.eventHorizonRadius, o.influenceRadius, o.curvatureRadius, o.isConcave, o.amplificationFactor)
                    { Reflectivity = o.reflectivity });
            }
            Surface AddBody(ObstacleData item, OpticalSurfaceType type, bool blocks = true)
            {
                var shape = new Surface(item.id, type, item.position, item.angleDeg, item.size, blocks: blocks);
                shapes.Add(shape);
                return shape;
            }
            foreach (var wall in level.obstacles) AddBody(wall, OpticalSurfaceType.Absorber);
            var switches = new Dictionary<int, SwitchState>();
            foreach (var s in level.switches)
            {
                AddBody(s, OpticalSurfaceType.OpticalSwitch, s.blocksLaser);
                switches.Add(s.id, new SwitchState { Id = s.id, Mode = EnumName<SwitchMode>(s.mode),
                    Required = ColorOf(s.requiredColor, LaserColor.None), Delay = s.releaseDelay });
            }
            var gates = level.gates.Select(g => new GateState { Data = g, Logic = EnumName<GateLogic>(g.logic),
                Shape = AddBody(g, OpticalSurfaceType.Absorber) }).ToArray();
            var hazardIds = (level.hazards ?? Array.Empty<HazardData>()).Select(h => {
                AddBody(h, OpticalSurfaceType.Hazard, h.blocksLaser);
                return h.id;
            }).ToArray();
            var targets = level.receivers.Select(r => {
                AddBody(r, OpticalSurfaceType.Receiver, r.blocksLaser);
                return new TargetReport { Id = r.id, Position = r.position, RequiredColor = ColorOf(r.requiredColor, LaserColor.None), ExactColor = r.exactColor, MinRequiredEnergy = r.minRequiredEnergy };
            }).ToArray();
            var report = new PoseReport { Targets = targets };
            var sources = level.emitters.Select(e => new EmitterSpec(e.position, e.direction.normalized,
                EnumName<LaserColor>(e.color), e.energy)).ToArray();
            var engine = new AnalyticalRayTracer2D(shapes);
            var settings = new RayTraceSettings();
            Func<int, bool> active = id => switches[id].Active;

            for (int frame = 1; frame <= MaxFrames; frame++)
            {
                bool moved = false;
                foreach (var g in gates)
                {
                    var data = g.Data;
                    Vector2 next = LaserGate.NextPosition(g.Shape.Position, g.Destination(active),
                        data.speed > 0f ? data.speed : 3f, FrameTime);
                    moved |= !next.Equals(g.Shape.Position);
                    g.Shape.Position = next;
                }
                if (moved || report.Trace == null) report.Trace = engine.TraceAll(sources, settings);
                LaserColor LightAt(int id) => report.Trace.HitSummaries.TryGetValue(id, out var hit) ? hit.CombinedColor : LaserColor.None;
                float EnergyAt(int id) => report.Trace.HitSummaries.TryGetValue(id, out var hit) ? hit.TotalEnergy : 0f;
                bool anyHazard = false;
                for (int i = 0; i < hazardIds.Length; i++)
                    if (LightAt(hazardIds[i]) != LaserColor.None) { anyHazard = true; break; }
                report.AnyHazardTriggered = anyHazard;
                bool stable = true, allFull = targets.Length > 0 && !anyHazard;
                for (int i = 0; i < targets.Length; i++)
                {
                    var target = targets[i];
                    target.HitColor = LightAt(target.Id);
                    target.HitEnergy = EnergyAt(target.Id);
                    bool energyOk = target.MinRequiredEnergy <= 0f || target.HitEnergy >= target.MinRequiredEnergy - 0.01f;
                    bool lit = !anyHazard && target.HitColor.MatchesRequirement(target.RequiredColor, target.ExactColor) && energyOk;
                    float duration = level.receivers[i].chargeDuration;
                    target.Charge = TargetReceiver.NextCharge(target.Charge, lit, duration > 0f ? duration : .55f, FrameTime);
                    stable &= target.Charge == (lit ? 1f : 0f);
                    allFull &= target.Charge >= 1f;
                }
                if (!report.EverCleared && allFull)
                {
                    report.EverCleared = true;
                    report.FirstClearFrame = frame;
                    report.FirstClearTrace = report.Trace;
                }
                foreach (var s in switches.Values)
                {
                    LaserColor light = LightAt(s.Id);
                    s.Active = OpticalSwitch.NextActive(s.Active, ref s.DarkTime, light, s.Required, s.Mode, s.Delay, FrameTime);
                    if (s.Mode == SwitchMode.Hold && s.Active && !light.MatchesRequirement(s.Required)) stable = false;
                }
                // 用本帧刚更新的开关预判下一帧的门位，避免在第一束光触发机关时提前收敛。
                foreach (var g in gates) stable &= g.Shape.Position.Equals(g.Destination(active));
                report.Frames = frame;
                if (stable) { report.Settled = true; break; }
            }

            foreach (var s in switches.Values) report.ActiveSwitches.Add(s.Id, s.Active);
            foreach (var g in gates) report.GatePositions.Add(g.Data.id, g.Shape.Position);
            var segments = report.Trace.Segments;
            var parents = new HashSet<int>(segments.Select(segment => segment.ParentSegmentId));
            report.Terminals = segments.Where(segment => !parents.Contains(segment.SegmentId)).ToArray();
            foreach (var target in targets)
            {
                target.HitPoints = TargetHits(report.Trace, target.Id).Select(s => s.EndPoint).ToArray();
                if (report.Terminals.Length > 0)
                    target.NearestTerminal = report.Terminals.OrderBy(s => (s.EndPoint - target.Position).sqrMagnitude).First();
            }
            return report;
        }
    }
}
