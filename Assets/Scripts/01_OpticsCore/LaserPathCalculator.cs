// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Lumina.OpticsCore
{
    /// <summary>通过场景中挂有 IOpticalSurface 的 Collider2D 查找最近表面，支持父对象上的光学组件。</summary>
    public sealed class LaserPathCalculator : ILaserPathCalculator
    {
        private RaycastHit2D[] hits = new RaycastHit2D[16];
        private readonly ContactFilter2D filter = new ContactFilter2D { useTriggers = true };

        public RayTraceResult TraceAll(IReadOnlyList<EmitterSpec> emitters, RayTraceSettings settings)
        {
            long start = Stopwatch.GetTimestamp();
            Physics2D.SyncTransforms();
            return new RayTraceTraversal(FindHit, settings, FindLinkedPortal).Run(emitters, start);
        }

        private static IOpticalSurface FindLinkedPortal(IOpticalSurface source)
        {
            if (!(source is IPortalSurface inPortal)) return null;
            var all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            foreach (var b in all)
            {
                if (!b || !b.isActiveAndEnabled) continue;
                if (b is IOpticalSurface s && b is IPortalSurface p &&
                    s.SurfaceType == OpticalSurfaceType.Portal &&
                    !ReferenceEquals(s, source) && p.LinkId == inPortal.LinkId)
                    return s;
            }
            return null;
        }

        private bool FindHit(Vector2 origin, Vector2 dir, float distance,
            IOpticalSurface previous, out SurfaceIntersection hit)
        {
            hit = default;
            if (distance <= 0f) return false;
            int count;
            // 透射起点可能仍在滤片/分光镜内部。跳过刚离开的表面，但保留紧随其后的其他命中。
            while ((count = Physics2D.Raycast(origin, dir, filter, hits, distance)) == hits.Length)
                Array.Resize(ref hits, hits.Length * 2);

            float nearest = distance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D candidate = hits[i];
                if (candidate.distance <= 0f || candidate.distance > nearest) continue;
                var surface = candidate.collider.GetComponentInParent<IOpticalSurface>();
                if (surface == null || ReferenceEquals(surface, previous) ||
                    (surface is Behaviour behaviour && !behaviour.isActiveAndEnabled)) continue;
                if (candidate.distance == nearest && hit.Surface != null && surface.SurfaceId >= hit.Surface.SurfaceId)
                    continue;
                hit = new SurfaceIntersection { Surface = surface, Point = candidate.point, Normal = candidate.normal };
                nearest = candidate.distance;
            }
            return hit.Surface != null;
        }
    }
}
