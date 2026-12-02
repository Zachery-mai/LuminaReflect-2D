// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Lumina.OpticsCore
{
    /// <summary>从光学表面获取世界空间多边形，每次仿真重新快照，无需物理碰撞体。</summary>
    public sealed class AnalyticalRayTracer2D : ILaserPathCalculator
    {
        private readonly IReadOnlyList<IOpticalSurface> surfaces;

        /// <summary>默认自动发现已加载场景中的光学组件；传入表面集合可进行无场景的数学实验。</summary>
        public AnalyticalRayTracer2D(IReadOnlyList<IOpticalSurface> surfaces = null)
        {
            this.surfaces = surfaces;
        }

        public RayTraceResult TraceAll(IReadOnlyList<EmitterSpec> emitters, RayTraceSettings settings)
        {
            long start = Stopwatch.GetTimestamp();
            var geometry = new List<(IOpticalSurface surface, Vector2[] polygon, int winding)>();
            if (surfaces == null)
            {
                var behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
                foreach (var behaviour in behaviours)
                    if (behaviour is IOpticalSurface surface) AddSurface(surface);
            }
            else
            {
                foreach (var surface in surfaces) AddSurface(surface);
            }
            return new RayTraceTraversal(FindHit, settings, FindLinkedPortal).Run(emitters, start);

            IOpticalSurface FindLinkedPortal(IOpticalSurface source)
            {
                if (!(source is IPortalSurface inPortal)) return null;
                foreach (var item in geometry)
                {
                    if (item.surface.SurfaceType == OpticalSurfaceType.Portal &&
                        !ReferenceEquals(item.surface, source) &&
                        item.surface is IPortalSurface outPortal &&
                        outPortal.LinkId == inPortal.LinkId)
                        return item.surface;
                }
                return null;
            }

            void AddSurface(IOpticalSurface surface)
            {
                if (surface == null || (surface is Behaviour b && (!b || !b.isActiveAndEnabled))) return;
                Vector2[] polygon = surface.GetWorldConvexPolygon();
                if (polygon == null || polygon.Length < 2) return;
                geometry.Add((surface, polygon, OpticalMath.Winding(polygon)));
            }

            bool FindHit(Vector2 origin, Vector2 dir, float distance,
                IOpticalSurface previous, out SurfaceIntersection hit)
            {
                hit = default;
                foreach (var item in geometry)
                {
                    if (ReferenceEquals(item.surface, previous)) continue;
                    if (!OpticalMath.TryPolygonHit(item.polygon, item.winding, origin, dir, false, distance,
                            out Vector2 point, out Vector2 normal, out float t)) continue;
                    if (t == distance && hit.Surface != null && item.surface.SurfaceId >= hit.Surface.SurfaceId)
                        continue;
                    hit = new SurfaceIntersection { Surface = item.surface, Point = point, Normal = normal,
                        Polygon = item.polygon };
                    distance = t;
                }
                return hit.Surface != null;
            }
        }

        /// <summary>按发射器、父段与分光方向对齐光树。只在对应命中上统计误差，单列未匹配段数。</summary>
        public static EngineComparisonReport CompareResults(RayTraceResult physicsRes, RayTraceResult analyticalRes)
        {
            if (physicsRes == null) throw new ArgumentNullException(nameof(physicsRes));
            if (analyticalRes == null) throw new ArgumentNullException(nameof(analyticalRes));
            var report = new EngineComparisonReport {
                PhysicsTimeUs = physicsRes.Stats.ElapsedMicroseconds,
                AnalyticalTimeUs = analyticalRes.Stats.ElapsedMicroseconds,
                UnmatchedPhysicsSegments = physicsRes.Segments.Count,
                UnmatchedAnalyticalSegments = analyticalRes.Segments.Count
            };
            var candidates = new Dictionary<(int emitter, int parent, int branch), RaySegment>();
            foreach (var s in analyticalRes.Segments)
                candidates.Add((s.EmitterIndex, s.ParentSegmentId, s.BranchIndex), s);

            var pairedParents = new Dictionary<int, int> { [-1] = -1 };
            double positionSum = 0.0, angleSum = 0.0;
            foreach (var p in physicsRes.Segments)
            {
                if (!pairedParents.TryGetValue(p.ParentSegmentId, out int parent) ||
                    !candidates.TryGetValue((p.EmitterIndex, parent, p.BranchIndex), out RaySegment a)) continue;
                if (p.DidHit != a.DidHit || p.HitSurfaceId != a.HitSurfaceId || p.HitSurfaceType != a.HitSurfaceType ||
                    p.IsInternalRefraction != a.IsInternalRefraction || p.IsTotalInternalReflection != a.IsTotalInternalReflection)
                    continue;
                pairedParents.Add(p.SegmentId, a.SegmentId);
                report.UnmatchedPhysicsSegments--;
                report.UnmatchedAnalyticalSegments--;
                if (!p.DidHit) continue;
                float position = Vector2.Distance(p.EndPoint, a.EndPoint);
                // 单次命中的角误差取传播方向、入射角及出射角差的最大值。
                float angle = Mathf.Max(OpticalMath.AngleDeg(p.Direction, a.Direction),
                    Mathf.Abs(p.IncidentAngleDeg - a.IncidentAngleDeg));
                angle = Mathf.Max(angle, Mathf.Abs(p.ReflectedAngleDeg - a.ReflectedAngleDeg));
                angle = Mathf.Max(angle, Mathf.Abs(p.RefractedAngleDeg - a.RefractedAngleDeg));
                report.MaxPositionError = Mathf.Max(report.MaxPositionError, position);
                report.MaxAngleErrorDeg = Mathf.Max(report.MaxAngleErrorDeg, angle);
                positionSum += position;
                angleSum += angle;
                report.ComparedHitCount++;
            }
            if (report.ComparedHitCount > 0)
            {
                report.MeanPositionError = (float)(positionSum / report.ComparedHitCount);
                report.MeanAngleErrorDeg = (float)(angleSum / report.ComparedHitCount);
            }
            return report;
        }
    }
}
