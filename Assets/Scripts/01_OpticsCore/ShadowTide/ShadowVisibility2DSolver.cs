// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.OpticsCore.ShadowTide
{
    /// <summary>有限光束的横向辐照分布；束端平切以免穿透被击中的不透明面。</summary>
    public struct IlluminationCorridor
    {
        public Vector2 Start, End, Direction;
        public float Length, HalfWidth, Energy;
        /// <summary>点积限制轴向照射范围，二维叉积给出横向距离，束心到边缘线性衰减。</summary>
        public float Intensity(Vector2 p, float radius = 0)
        {
            Vector2 v = p - Start;
            float t = Vector2.Dot(v, Direction);
            if (t < -radius || t > Length + radius) return 0;
            float lateral = Mathf.Abs(v.x * Direction.y - v.y * Direction.x);
            return Mathf.Clamp01((HalfWidth + radius - lateral) / HalfWidth) * Mathf.Clamp01(Energy);
        }
    }

    /// <summary>电容塔释放的有限宽度扩张波前。</summary>
    public struct TidePulse
    {
        public Vector2 Center;
        public float Radius, Energy;
        /// <summary>由采样点到当前环形波前的距离计算衰减。</summary>
        public float Intensity(Vector2 p, float margin = 0) =>
            Mathf.Clamp01((.48f + margin - Mathf.Abs((p - Center).magnitude - Radius)) / .48f) * Mathf.Clamp01(Energy);
    }

    /// <summary>母核极角扫描与照明走廊的并集。多边形按逆时针保存，末点隐式连接首点。</summary>
    public sealed class ShadowVisibility2DSolver
    {
        public const float SightRadius = 4.6f;
        public readonly List<Vector2> Polygon = new List<Vector2>(192);
        public readonly List<IlluminationCorridor> Corridors = new List<IlluminationCorridor>(96);
        public readonly List<TidePulse> Pulses = new List<TidePulse>();
        readonly List<float> angles = new List<float>(192);
        readonly List<TideSurface> blockers = new List<TideSurface>(24);
        static readonly Vector2[] corners = { new Vector2(-14,-8.2f), new Vector2(14,-8.2f),
            new Vector2(14,8.2f), new Vector2(-14,8.2f) };

        void Endpoint(Vector2 p)
        {
            float a = Mathf.Atan2(p.y, p.x);
            for (int i = -1; i <= 1; i++) angles.Add(Mathf.Repeat(a + i * .0006f, 2 * Mathf.PI));
        }

        /// <summary>同时采样端点左右的射线，保留遮挡轮廓处的深度跃变。</summary>
        public void Solve(IReadOnlyList<TideSurface> surfaces, IReadOnlyList<TideSegment> beams, IReadOnlyList<TidePulse> pulses)
        {
            angles.Clear(); blockers.Clear(); Polygon.Clear(); Corridors.Clear(); Pulses.Clear();
            for (int i = 0; i < 64; i++) angles.Add(i * (2 * Mathf.PI / 64));
            foreach (Vector2 corner in corners) Endpoint(corner);
            for (int i = 0; i < surfaces.Count; i++)
            {
                var s = surfaces[i];
                if (!s.BlocksVisibility) continue;
                blockers.Add(s); Endpoint(s.A); Endpoint(s.B);
            }
            angles.Sort();
            for (int i = 0; i < angles.Count; i++)
            {
                Vector2 dir = new Vector2(Mathf.Cos(angles[i]), Mathf.Sin(angles[i]));
                float t = SightRadius;
                for (int j = 0; j < blockers.Count; j++)
                {
                    var s = blockers[j];
                    if (OpticalMath.IntersectRaySegment(Vector2.zero, dir, s.A, s.B, out float d, out _) && d < t) t = d;
                }
                Polygon.Add(dir * t);
            }
            for (int i = 0; i < beams.Count; i++)
            {
                var b = beams[i];
                Vector2 delta = b.End - b.Ray.Origin;
                if (delta.sqrMagnitude < 1e-10f) continue;
                Corridors.Add(new IlluminationCorridor { Start = b.Ray.Origin, End = b.End, Direction = delta.normalized,
                    Length = delta.magnitude, Energy = b.Ray.Energy, HalfWidth = Mathf.Lerp(.65f, 1.15f, b.Ray.Energy / 2) });
            }
            for (int i = 0; i < pulses.Count; i++) Pulses.Add(pulses[i]);
        }

        /// <summary>二分定位极角扇区，再以射线和该扇区外弦的交点求边缘渐变。</summary>
        public float CoreIntensity(Vector2 point, float radius = 0)
        {
            float r = point.magnitude;
            if (r > SightRadius + radius || Polygon.Count == 0) return 0;
            if (r < .0001f) return 1;
            float angle = Mathf.Atan2(point.y, point.x);
            if (angle < 0) angle += Mathf.PI * 2;
            int lo = 0, hi = angles.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (angles[mid] <= angle) lo = mid + 1; else hi = mid;
            }
            Vector2 a = Polygon[(lo + Polygon.Count - 1) % Polygon.Count], b = Polygon[lo % Polygon.Count];
            if (!OpticalMath.IntersectRaySegment(Vector2.zero, point, a, b, out float edge, out _))
                edge = Mathf.Min(a.magnitude, b.magnitude);
            return Mathf.Clamp01((edge + radius - r) * 3);
        }

        float Sample(Vector2 point, float radius)
        {
            float light = CoreIntensity(point, radius);
            for (int i = 0; i < Corridors.Count && light < 1; i++) light = Mathf.Max(light, Corridors[i].Intensity(point, radius));
            for (int i = 0; i < Pulses.Count && light < 1; i++) light = Mathf.Max(light, Pulses[i].Intensity(point, radius));
            return light;
        }

        /// <summary>采样母核、走廊和波环的最大局部光照度，返回零至一。</summary>
        public float SampleLightIntensity(Vector2 point) => Sample(point, 0);
        /// <summary>将目标截面半径纳入照度查询，判定其是否接触照明区域。</summary>
        public bool IsPointIlluminated(Vector2 point, float radius = 0f) => Sample(point, Mathf.Max(0, radius)) > .001f;
    }
}
