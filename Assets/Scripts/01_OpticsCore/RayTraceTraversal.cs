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
        private readonly Func<IOpticalSurface, IOpticalSurface> findPortal;
        private int nextChain;

        internal RayTraceTraversal(FindSurface find, RayTraceSettings settings,
            Func<IOpticalSurface, IOpticalSurface> findPortal = null)
        {
            this.find = find;
            this.findPortal = findPortal;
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
                    Vector2[] polygon = hit.Polygon ?? surface.GetWorldConvexPolygon();
                    bool dispersive = surface is IDispersiveSurface disp && disp.IsDispersive;
                    float dispStrength = dispersive ? ((IDispersiveSurface)surface).DispersionStrength : 0f;
                    LaserColor[] channels = dispersive ? OpticalMath.SplitPrimaries(ray.Color) : null;
                    if (dispersive && channels.Length > 1)
                    {
                        if (polygon == null || polygon.Length < 3 || OpticalMath.Winding(polygon) == 0) return;
                        for (int c = 0; c < channels.Length; c++)
                        {
                            LaserColor ch = channels[c];
                            float n = OpticalMath.DispersionIndex(surface.RefractiveIndex, ch, dispStrength);
                            Ray branch = ray;
                            branch.Color = ch;
                            branch.Chain = -1;
                            branch.Branch = c;
                            branch.Energy = ray.Energy * 0.85f;
                            branch.Visited = new HashSet<(int, Vector2Int, Vector2Int, LaserColor, bool)>(ray.Visited);
                            if (OpticalMath.TryRefract(branch.Dir, hit.Normal, 1f, n, out Vector2 chDir, out bool chTir))
                            {
                                if (c == 0) segment.RefractedAngleDeg = OpticalMath.AngleDeg(chDir, -hit.Normal);
                                branch.Dir = chDir;
                                branch.Interior = OpticalMath.TraceInsideConvexPolygon(polygon, branch.Start, chDir,
                                    n, settings.MaxTotalSegments, settings.MaxRayDistance).GetEnumerator();
                                Enqueue(branch);
                            }
                            else if (chTir)
                            {
                                branch.Dir = OpticalMath.Reflect(branch.Dir, hit.Normal);
                                branch.Depth++;
                                ContinueOutside(branch);
                            }
                        }
                        return;
                    }
                    float effectiveIndex = dispersive && channels.Length == 1
                        ? OpticalMath.DispersionIndex(surface.RefractiveIndex, channels[0], dispStrength)
                        : surface.RefractiveIndex;
                    if (OpticalMath.TryRefract(ray.Dir, hit.Normal, 1f, effectiveIndex,
                            out Vector2 insideDir, out bool tir))
                    {
                        if (polygon == null || polygon.Length < 3 || OpticalMath.Winding(polygon) == 0) return;
                        segment.RefractedAngleDeg = OpticalMath.AngleDeg(insideDir, -hit.Normal);
                        ray.Dir = insideDir;
                        ray.Chain = -1;
                        ray.Interior = OpticalMath.TraceInsideConvexPolygon(polygon, ray.Start, insideDir,
                            effectiveIndex, settings.MaxTotalSegments, settings.MaxRayDistance).GetEnumerator();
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
                case OpticalSurfaceType.CurvedMirror:
                    Vector2 cCenter = surface is ICurvedMirrorSurface cm ? cm.MirrorCenter : hit.Point;
                    float cRadius = surface is ICurvedMirrorSurface cm2 ? cm2.CurvatureRadius : 2.6f;
                    bool concave = !(surface is ICurvedMirrorSurface cm3) || cm3.IsConcave;
                    if (!OpticalMath.TryResolveCurvedMirrorNormal(hit.Point, ray.Dir, cCenter,
                            surface.ReflectiveNormal, cRadius, concave, out Vector2 curvedNormal))
                    {
                        segment.HitSurfaceType = OpticalSurfaceType.Absorber;
                        return;
                    }
                    segment.HitNormal = curvedNormal;
                    ray.Dir = OpticalMath.Reflect(ray.Dir, curvedNormal,
                        out segment.IncidentAngleDeg, out segment.ReflectedAngleDeg);
                    ray.Depth++;
                    ray.Energy *= Mathf.Clamp01(surface.Reflectivity);
                    ContinueOutside(ray);
                    return;
                case OpticalSurfaceType.Portal:
                    if (surface is IPortalSurface inPortal && findPortal != null)
                    {
                        IOpticalSurface linked = findPortal(surface);
                        if (linked is IPortalSurface outPortal)
                        {
                            OpticalMath.TransformThroughPortal(hit.Point, ray.Dir,
                                inPortal.PortalCenter, inPortal.PortalNormal, inPortal.PortalTangent,
                                outPortal.PortalCenter, outPortal.PortalNormal, outPortal.PortalTangent,
                                out Vector2 exitOrigin, out Vector2 exitDir);
                            ray.Start = exitOrigin;
                            ray.Dir = exitDir;
                            ray.Previous = linked;
                            ray.Chain = -1;
                            ray.Depth++;
                            ContinueOutside(ray);
                        }
                    }
                    return;
                case OpticalSurfaceType.EnergyAmplifier:
                    float factor = surface is IEnergyAmplifierSurface amp ? Mathf.Max(1f, amp.AmplificationFactor) : 1.65f;
                    ray.Energy = Mathf.Min(1.5f, ray.Energy * factor);
                    ContinueOutside(ray);
                    return;
                case OpticalSurfaceType.GravityWell:
                    if (surface is IGravityWellSurface well)
                    {
                        var curve = OpticalMath.TraceGravityWellRK4(hit.Point, ray.Dir, well.WellCenter,
                            well.GravityStrength, well.EventHorizonRadius, well.InfluenceRadius,
                            44, 0.22f, out Vector2 exitDir, out bool swallowed);
                        int parentId = segment.SegmentId;
                        int chainId = segment.ChainId;
                        Vector2 lastPoint = hit.Point;
                        for (int k = 1; k < curve.Count; k++)
                        {
                            if (result.Segments.Count >= settings.MaxTotalSegments)
                            {
                                result.Stats.SegmentLimitReached = true;
                                return;
                            }
                            Vector2 p0 = curve[k - 1], p1 = curve[k];
                            Vector2 stepVec = p1 - p0;
                            float stepLen = stepVec.magnitude;
                            if (stepLen < 1e-5f) continue;
                            Vector2 stepDir = stepVec / stepLen;
                            // 若引力场内部存在其他障碍或目标，则提前命中并交回正常交互逻辑。
                            if (find(p0 + stepDir * settings.RayOriginEpsilon, stepDir, stepLen, surface, out SurfaceIntersection innerHit))
                            {
                                var hitSeg = new RaySegment {
                                    SegmentId = result.Segments.Count, ParentSegmentId = parentId,
                                    ChainId = chainId, BounceIndex = ray.Depth, EmitterIndex = ray.Emitter,
                                    BranchIndex = ray.Branch, Color = ray.Color, Energy = ray.Energy,
                                    Direction = stepDir, StartPoint = p0, EndPoint = innerHit.Point,
                                    DidHit = true, HitNormal = innerHit.Normal,
                                    IncidentAngleDeg = OpticalMath.AngleDeg(-stepDir, innerHit.Normal),
                                    HitSurfaceId = innerHit.Surface.SurfaceId,
                                    HitSurfaceType = innerHit.Surface.SurfaceType
                                };
                                result.Segments.Add(hitSeg);
                                ray.Parent = hitSeg.SegmentId;
                                ray.Chain = chainId;
                                ray.Start = innerHit.Point;
                                ray.Dir = stepDir;
                                ray.Previous = innerHit.Surface;
                                RecordHit(innerHit.Surface.SurfaceId, ray);
                                Interact(ray, innerHit, ref hitSeg);
                                result.Segments[hitSeg.SegmentId] = hitSeg;
                                return;
                            }
                            bool isLast = k == curve.Count - 1;
                            var arcSeg = new RaySegment {
                                SegmentId = result.Segments.Count, ParentSegmentId = parentId,
                                ChainId = chainId, BounceIndex = ray.Depth, EmitterIndex = ray.Emitter,
                                BranchIndex = ray.Branch, Color = ray.Color, Energy = ray.Energy,
                                Direction = stepDir, StartPoint = p0, EndPoint = p1,
                                DidHit = isLast && swallowed,
                                HitSurfaceId = isLast && swallowed ? surface.SurfaceId : -1,
                                HitSurfaceType = isLast && swallowed ? OpticalSurfaceType.GravityWell : OpticalSurfaceType.None
                            };
                            result.Segments.Add(arcSeg);
                            parentId = arcSeg.SegmentId;
                            lastPoint = p1;
                        }
                        if (!swallowed)
                        {
                            ray.Parent = parentId;
                            ray.Chain = chainId;
                            ray.Start = lastPoint;
                            ray.Dir = exitDir;
                            ray.Previous = surface;
                            ContinueOutside(ray);
                        }
                    }
                    return;
                case OpticalSurfaceType.Absorber:
                case OpticalSurfaceType.Receiver:
                case OpticalSurfaceType.OpticalSwitch:
                case OpticalSurfaceType.Hazard:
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
