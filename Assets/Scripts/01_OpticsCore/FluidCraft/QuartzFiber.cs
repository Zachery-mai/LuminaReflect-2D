// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.OpticsCore.FluidCraft
{
    /// <summary>共用的平面几何运算，长度单位与画板一致。</summary>
    public static class CraftGeometry
    {
        /// <summary>旋转九十度得到左法线；取负号即得到相反侧的法线。</summary>
        public static Vector2 Left(Vector2 d) => new Vector2(-d.y, d.x);

        /// <summary>将点正交投影到有限线段，并钳制到端点。</summary>
        public static Vector2 Closest(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            return a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-10f));
        }

        /// <summary>单位方向射线与圆的最近正根，起点位于圆内时返回出口。</summary>
        public static float Circle(Vector2 p, Vector2 d, Vector2 center, float radius)
        {
            Vector2 v = center - p;
            float along = Vector2.Dot(v, d);
            float cross = v.x * d.y - v.y * d.x;
            float disc = radius * radius - cross * cross;
            if (disc < 0) return float.PositiveInfinity;
            float root = Mathf.Sqrt(disc);
            if (along - root > .0001f) return along - root;
            return along + root > .0001f ? along + root : float.PositiveInfinity;
        }
    }

    /// <summary>由按弦长细分的 Catmull-Rom 分段生成的石英中心线、切线、左右管壁与端盖。</summary>
    public sealed class QuartzFiber
    {
        public const float Index = 1.52f;
        public static float CriticalAngle => Mathf.Asin(1f / Index) * Mathf.Rad2Deg;
        public readonly int Id;
        public readonly float Radius;
        public readonly List<Vector2> Center = new List<Vector2>();
        public readonly List<Vector2> Tangent = new List<Vector2>();
        public readonly List<Vector2> LeftWall = new List<Vector2>();
        public readonly List<Vector2> RightWall = new List<Vector2>();

        /// <summary>用相邻四个控制点求三次插值及解析导数，再沿单位法线向两侧偏移管半径。</summary>
        public QuartzFiber(int id, IReadOnlyList<Vector2> knots, float radius)
        {
            Id = id;
            Radius = radius;
            for (int i = 1; i < knots.Count; i++)
            {
                Vector2 a = knots[Mathf.Max(0,i-2)], b = knots[i-1];
                Vector2 c = knots[i], e = knots[Mathf.Min(i+1,knots.Count-1)];
                int count = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(b,c) / .12f));
                for (int j = i == 1 ? 0 : 1; j <= count; j++)
                {
                    float t = (float)j/count;
                    Vector2 u = -a + c, v = 2*a - 5*b + 4*c - e, w = -a + 3*b - 3*c + e;
                    Vector2 p = b + .5f*t*(u+t*(v+t*w));
                    Vector2 d = (u+t*(2*v+3*t*w)).normalized;
                    if (d.sqrMagnitude < .5f) d = (c-b).normalized;
                    Vector2 side = CraftGeometry.Left(d)*radius;
                    Center.Add(p); Tangent.Add(d);
                    LeftWall.Add(p+side); RightWall.Add(p-side);
                }
            }
        }

        /// <summary>比较两侧管壁与端盖的正向交点，只保留最近一个。</summary>
        public bool Intersect(Vector2 origin, Vector2 dir, float limit, out float distance,
                              out Vector2 normal, out bool cap)
        {
            float best = limit;
            Vector2 hitNormal = default;
            bool end = false, found = false;
            void Edge(Vector2 a, Vector2 b, bool isCap)
            {
                if (!OpticalMath.IntersectRaySegment(origin, dir, a, b, out float t, out _, .0001f) || t >= best) return;
                best = t; end = isCap; found = true;
                hitNormal = CraftGeometry.Left((b-a).normalized);
                if (Vector2.Dot(hitNormal,dir)>0) hitNormal = -hitNormal;
            }
            for (int i=1; i<Center.Count; i++)
            {
                Edge(LeftWall[i-1], LeftWall[i], false);
                Edge(RightWall[i-1], RightWall[i], false);
            }
            if (Center.Count > 1)
            {
                Edge(LeftWall[0],RightWall[0],true);
                int last = Center.Count-1;
                Edge(LeftWall[last],RightWall[last],true);
            }
            distance = best; normal = hitNormal; cap = end;
            return found;
        }
    }
}
