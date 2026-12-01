// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Lumina.OpticsCore
{
    /// <summary>两个求交后端返回的最近命中。解析后端可复用本次的顶点快照。</summary>
    internal struct SurfaceIntersection
    {
        public IOpticalSurface Surface;
        public Vector2 Point, Normal;
        public Vector2[] Polygon;
    }

    internal delegate bool FindSurface(Vector2 origin, Vector2 direction, float distance,
        IOpticalSurface previous, out SurfaceIntersection hit);

    /// <summary>两种引擎共用的广度优先光学规则。每次出队至多产生一段，玻璃内部同样参与调度。</summary>
    internal sealed class RayTraceTraversal
    {
        // 同一位置和方向在不同颜色、内外介质或独立分支上仍是不同的路径状态。
        private struct Ray
        {
            public Vector2 Start, Origin, Dir;
            public LaserColor Color;
            public float Energy;
            public int Emitter, Parent, Chain, Branch, Depth;
            public IOpticalSurface Previous;
            public IEnumerator<InternalRayStep> Interior;
            public HashSet<(int, Vector2Int, Vector2Int, LaserColor, bool)> Visited;
        }

        private readonly Queue<Ray> queue = new Queue<Ray>();
        private readonly RayTraceResult result = new RayTraceResult();
        private readonly RayTraceSettings settings;
        private readonly FindSurface find;
        private int nextChain;

        internal RayTraceTraversal(FindSurface find, RayTraceSettings settings)
        {
            this.find = find;
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (settings.MaxBounces < 0 || settings.MaxTotalSegments < 0 ||
                !OpticalMath.IsFinite(settings.MaxRayDistance) || settings.MaxRayDistance <= 0f ||
                !OpticalMath.IsFinite(settings.RayOriginEpsilon) || settings.RayOriginEpsilon < 0f ||
                !OpticalMath.IsFinite(settings.MinEnergyThreshold) || settings.MinEnergyThreshold < 0f ||
                !OpticalMath.IsFinite(settings.SplitterEnergyFactor) ||
                settings.SplitterEnergyFactor < 0f || settings.SplitterEnergyFactor > 1f)
                throw new ArgumentOutOfRangeException(nameof(settings), "光路预算或光学参数超出有效范围。");
        }

        internal RayTraceResult Run(IReadOnlyList<EmitterSpec> emitters, long startTime)
        {
            if (emitters == null) throw new ArgumentNullException(nameof(emitters));
            for (int i = 0; i < emitters.Count; i++)
            {
                EmitterSpec emitter = emitters[i];
                if (!OpticalMath.IsFinite(emitter.Origin)) continue;
                Enqueue(new Ray { Start = emitter.Origin, Origin = emitter.Origin,
                    Dir = emitter.Direction.normalized, Color = emitter.Color, Energy = emitter.Energy,
                    Emitter = i, Parent = -1, Chain = -1 });
            }
            while (queue.Count > 0)
                TraceOne(queue.Dequeue());

            result.Stats.TotalSegments = result.Segments.Count;
            result.Stats.ElapsedMicroseconds = (Stopwatch.GetTimestamp() - startTime) *
                (1000000.0 / Stopwatch.Frequency);
            return result;
        }

        private void Enqueue(Ray ray)
        {
            if (ray.Dir == Vector2.zero || !OpticalMath.IsFinite(ray.Dir) || ray.Color == LaserColor.None) return;
            if (!OpticalMath.IsFinite(ray.Energy) || ray.Energy <= 0f || ray.Energy < settings.MinEnergyThreshold)
            {
                result.Stats.EnergyPrunedCount++;
                return;
            }
            if (ray.Depth > settings.MaxBounces)
            {
                result.Stats.BounceLimitReached = true;
                return;
            }
            // 已排队的段具有 BFS 优先权，预算用尽后不再扩张队列。
            if (queue.Count >= settings.MaxTotalSegments - result.Segments.Count)
            {
                result.Stats.SegmentLimitReached = true;
                return;
            }
            queue.Enqueue(ray);
        }

        private void TraceOne(Ray ray)
        {
            result.Stats.QueryCount++;
            SurfaceIntersection hit;
            InternalRayStep step = default;
            bool inside = ray.Interior != null;
            bool didHit;
            if (inside)
            {
                if (!ray.Interior.MoveNext()) return;
                step = ray.Interior.Current;
                didHit = step.DidHit;
                hit = new SurfaceIntersection { Surface = ray.Previous, Point = step.EndPoint, Normal = step.Normal };
            }
            else
            {
                float remaining = settings.MaxRayDistance - Vector2.Dot(ray.Origin - ray.Start, ray.Dir);
                didHit = find(ray.Origin, ray.Dir, remaining, ray.Previous, out hit);
            }

            var segment = new RaySegment {
                SegmentId = result.Segments.Count, ParentSegmentId = ray.Parent,
                ChainId = ray.Chain < 0 ? nextChain++ : ray.Chain, BounceIndex = ray.Depth,
                EmitterIndex = ray.Emitter, BranchIndex = ray.Branch, Color = ray.Color, Energy = ray.Energy,
                Direction = ray.Dir, StartPoint = ray.Start,
                EndPoint = didHit ? hit.Point : ray.Start + ray.Dir * settings.MaxRayDistance,
                DidHit = didHit, HitSurfaceId = didHit ? hit.Surface.SurfaceId : -1,
                HitSurfaceType = didHit ? hit.Surface.SurfaceType : OpticalSurfaceType.None,
                IsInternalRefraction = inside, IsTotalInternalReflection = inside && step.IsTIR
            };
            result.Segments.Add(segment);
            if (segment.ParentSegmentId>=0 && segment.BounceIndex>result.Segments[segment.ParentSegmentId].BounceIndex)
                result.Stats.ReflectionCount++;
            result.Stats.MaxBounceDepth = Math.Max(result.Stats.MaxBounceDepth, ray.Depth);
            if (!didHit) return;

            ray.Parent = segment.SegmentId;
            ray.Chain = segment.ChainId;
            ray.Start = hit.Point;
            ray.Previous = hit.Surface;
            ray.Branch = 0;
            segment.HitNormal = hit.Normal;
            segment.IncidentAngleDeg = OpticalMath.AngleDeg(-ray.Dir, hit.Normal);
            RecordHit(hit.Surface.SurfaceId, ray);
            if (ray.Visited == null) ray.Visited = new HashSet<(int, Vector2Int, Vector2Int, LaserColor, bool)>();
            var key = (hit.Surface.SurfaceId, Vector2Int.RoundToInt(hit.Point * 100f),
                Vector2Int.RoundToInt(ray.Dir * 1000f), ray.Color, inside);
            if (!ray.Visited.Add(key))
                result.Stats.LoopDetected = true;
            else if (inside)
                ContinueInside(ray, step, ref segment);
            else
                Interact(ray, hit, ref segment);
            result.Segments[segment.SegmentId] = segment;
        }

        private void RecordHit(int surfaceId, Ray ray)
        {
            result.HitSummaries.TryGetValue(surfaceId, out SurfaceHitSummary summary);
            summary.SurfaceId = surfaceId;
            summary.HitCount++;
            summary.CombinedColor |= ray.Color;
            summary.TotalEnergy += ray.Energy;
            result.HitSummaries[surfaceId] = summary;
        }

        private void ContinueInside(Ray ray, InternalRayStep step, ref RaySegment segment)
        {
            ray.Dir = step.NextDirection;
            if (step.IsTIR)
            {
                segment.ReflectedAngleDeg = OpticalMath.AngleDeg(ray.Dir, step.Normal);
                ray.Depth++;
                Enqueue(ray);
            }
            else
            {
                segment.RefractedAngleDeg = OpticalMath.AngleDeg(ray.Dir, -step.Normal);
                ray.Interior = null;
                ray.Chain = -1;
                ContinueOutside(ray);
            }
        }

        private void Interact(Ray ray, SurfaceIntersection hit, ref RaySegment segment)
        {
            IOpticalSurface surface = hit.Surface;
            switch (surface.SurfaceType)
            {
                case OpticalSurfaceType.PlaneMirror:
                case OpticalSurfaceType.BeamSplitter:
                    if (!OpticalMath.TryResolveMirrorNormal(ray.Dir, hit.Normal, surface.ReflectiveNormal,
                            surface.IsDoubleSided, out Vector2 mirrorNormal))
                    {
                        segment.HitSurfaceType = OpticalSurfaceType.Absorber;
                        return;
                    }
                    segment.HitNormal = mirrorNormal;
                    Vector2 reflected = OpticalMath.Reflect(ray.Dir, mirrorNormal,
                        out segment.IncidentAngleDeg, out segment.ReflectedAngleDeg);
                    bool split = surface.SurfaceType == OpticalSurfaceType.BeamSplitter;
                    Ray transmitted = ray;
                    ray.Depth++;
                    ray.Dir = reflected;
                    if (split)
                    {
                        ray.Chain = transmitted.Chain = -1;
                        ray.Energy = transmitted.Energy = ray.Energy * settings.SplitterEnergyFactor;
                        // 在分叉点复制祖先历史，兄弟分支在同一接收器会合不构成闭环。
                        transmitted.Visited = new HashSet<(int, Vector2Int, Vector2Int, LaserColor, bool)>(ray.Visited);
                        transmitted.Branch = 1;
                    }
                    else ray.Energy *= Mathf.Clamp01(surface.Reflectivity);
                    ContinueOutside(ray);
                    if (split) ContinueOutside(transmitted);
                    return;
                case OpticalSurfaceType.ColorFilter:
                    LaserColor filtered = surface is IColorFilterMode filter && filter.FilterMode == ColorFilterMode.TintReplace
                        ? surface.SurfaceColor : ray.Color.Filter(surface.SurfaceColor);
                    if (filtered != ray.Color) ray.Chain = -1;
                    ray.Color = filtered;
                    ContinueOutside(ray);
                    return;
                case OpticalSurfaceType.RefractiveBlock:
                    if (OpticalMath.TryRefract(ray.Dir, hit.Normal, 1f, surface.RefractiveIndex,
                            out Vector2 insideDir, out bool tir))
                    {
                        Vector2[] polygon = hit.Polygon ?? surface.GetWorldConvexPolygon();
                        if (polygon == null || polygon.Length < 3 || OpticalMath.Winding(polygon) == 0) return;
                        segment.RefractedAngleDeg = OpticalMath.AngleDeg(insideDir, -hit.Normal);
                        ray.Dir = insideDir;
                        ray.Chain = -1;
                        ray.Interior = OpticalMath.TraceInsideConvexPolygon(polygon, ray.Start, insideDir,
                            surface.RefractiveIndex, settings.MaxTotalSegments, settings.MaxRayDistance).GetEnumerator();
                        Enqueue(ray);
                    }
                    else if (tir)
                    {
                        segment.IsTotalInternalReflection = true;
                        ray.Dir = OpticalMath.Reflect(ray.Dir, hit.Normal,
                            out segment.IncidentAngleDeg, out segment.ReflectedAngleDeg);
                        ray.Depth++;
                        ContinueOutside(ray);
                    }
                    return;
                case OpticalSurfaceType.Absorber:
                case OpticalSurfaceType.Receiver:
                case OpticalSurfaceType.OpticalSwitch:
                    if (!surface.BlocksLaserOnHit) ContinueOutside(ray);
                    return;
            }
        }

        private void ContinueOutside(Ray ray)
        {
            // 沿出射直线前进 ε；沿表面法线偏移会将斜反射的整条后续射线平移。
            // 查询继续排除刚离开的表面，显示端点仍使用真实交点。
            ray.Origin = ray.Start + ray.Dir * settings.RayOriginEpsilon;
            Enqueue(ray);
        }
    }
}
