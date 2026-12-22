// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.OpticsCore.ShadowTide
{
    /// <summary>十二种光路器件以及参与同一次求交的场景图元。</summary>
    public enum TideOptic
    {
        SpinningBeaconMirror, ResonanceAmplifier, NewtonDispersionPrism, HalfSilveredSplitter,
        PulseCapacitorTower, RedshiftScorchFilter, EmeraldPhaseFilter, DeepBluePierceFilter,
        QuantumWormholePair, ConcaveCannonMirror, StarburstOctaCluster, ShieldRechargePrism,
        Pillar, PetrifiedGargoyleMirror, SilverShieldMirror, AnomalyBody, GravityField, PhaseBody, CorePort
    }

    /// <summary>有限线段或圆形碰撞截面；Owner 标识仿真实体，Pair 指向配对图元。</summary>
    public struct TideSurface
    {
        public TideOptic Kind;
        public Vector2 Center, Normal, A, B;
        public float Radius;
        public int Owner, Pair;
        public bool BlocksVisibility;
        public LaserColor Phase;

        public static TideSurface Face(TideOptic kind, int owner, Vector2 center, Vector2 normal,
            float halfLength, bool opaque = false)
        {
            normal.Normalize();
            Vector2 tangent = Vector2.Perpendicular(normal) * halfLength;
            return new TideSurface { Kind = kind, Owner = owner, Center = center, Normal = normal,
                A = center - tangent, B = center + tangent, BlocksVisibility = opaque, Pair = -1 };
        }

        public static TideSurface Disc(TideOptic kind, int owner, Vector2 center, float radius, LaserColor phase = LaserColor.None)
        {
            return new TideSurface { Kind = kind, Owner = owner, Center = center, Radius = radius, Phase = phase, Pair = -1 };
        }
    }

    /// <summary>每条射线携带光谱、能量与沿光链传递的特殊效应。</summary>
    public struct TideRay
    {
        public Vector2 Origin, Direction;
        public LaserColor Color;
        public float Energy;
        public bool IsRechargeBeam, ReflectedByEnemyShield, Scorch, Reveal, Pierce;
        public TideRay(Vector2 origin, Vector2 direction, LaserColor color, float energy) : this()
        {
            Origin = origin; Direction = direction.normalized; Color = color; Energy = energy;
        }
    }

    /// <summary>网格内命中距离最小的图元及其入射侧法线。</summary>
    public struct TideHit
    {
        public int Index;
        public float Distance;
        public Vector2 Point, Normal;
    }

    /// <summary>预分配桶与访问戳；二维 DDA 按穿越顺序查询，命中早于下一边界时提前结束。</summary>
    public sealed class UniformSpatialGrid2D
    {
        public const int Columns = 15, Rows = 9;
        public const float CellSize = 2f;
        public static readonly Vector2 Min = new Vector2(-15, -9);
        readonly List<int>[] cells = new List<int>[Columns * Rows];
        int[] visitStamp = new int[128];
        readonly bool[] traversed = new bool[Columns * Rows];
        int stamp;
        public IReadOnlyList<TideSurface> Surfaces { get; private set; }
        public bool Occupied(int cell) => cells[cell].Count != 0;
        public bool Traversed(int cell) => traversed[cell];

        public UniformSpatialGrid2D()
        {
            for (int i = 0; i < cells.Length; i++) cells[i] = new List<int>(12);
        }

        static int Cell(float v, float min, int n) => Mathf.Clamp(Mathf.FloorToInt((v - min) / CellSize), 0, n - 1);

        /// <summary>重建动态包围盒索引，保留桶容量，常规帧无需分配。</summary>
        public void Build(IReadOnlyList<TideSurface> surfaces)
        {
            Surfaces = surfaces;
            if (surfaces.Count > visitStamp.Length) Array.Resize(ref visitStamp, Mathf.NextPowerOfTwo(surfaces.Count));
            for (int i = 0; i < cells.Length; i++) { cells[i].Clear(); traversed[i] = false; }
            for (int i = 0; i < surfaces.Count; i++)
            {
                var s = surfaces[i];
                Vector2 lo = s.Radius > 0 ? s.Center - Vector2.one * s.Radius : Vector2.Min(s.A, s.B);
                Vector2 hi = s.Radius > 0 ? s.Center + Vector2.one * s.Radius : Vector2.Max(s.A, s.B);
                for (int y = Cell(lo.y, Min.y, Rows); y <= Cell(hi.y, Min.y, Rows); y++)
                    for (int x = Cell(lo.x, Min.x, Columns); x <= Cell(hi.x, Min.x, Columns); x++)
                        cells[y * Columns + x].Add(i);
            }
        }

        /// <summary>以圆的二次方程或叉积射线线段求交筛选候选，幽灵和单向盾从查询阶段即透明。</summary>
        public TideHit Cast(TideRay ray, float limit, int ignore = -1)
        {
            var hit = new TideHit { Index = -1, Distance = limit, Point = ray.Origin + ray.Direction * limit };
            if (++stamp == int.MaxValue) { Array.Clear(visitStamp, 0, visitStamp.Length); stamp = 1; }
            Vector2 o = ray.Origin, d = ray.Direction;
            int x = Cell(o.x, Min.x, Columns), y = Cell(o.y, Min.y, Rows);
            int sx = d.x >= 0 ? 1 : -1, sy = d.y >= 0 ? 1 : -1;
            float dx = d.x == 0 ? float.PositiveInfinity : Mathf.Abs(CellSize / d.x);
            float dy = d.y == 0 ? float.PositiveInfinity : Mathf.Abs(CellSize / d.y);
            float tx = d.x == 0 ? dx : (Min.x + (x + (sx > 0 ? 1 : 0)) * CellSize - o.x) / d.x;
            float ty = d.y == 0 ? dy : (Min.y + (y + (sy > 0 ? 1 : 0)) * CellSize - o.y) / d.y;
            while (x >= 0 && x < Columns && y >= 0 && y < Rows)
            {
                int cell = y * Columns + x;
                traversed[cell] = true;
                var candidates = cells[cell];
                for (int j = 0; j < candidates.Count; j++)
                {
                    int i = candidates[j];
                    if (i == ignore || visitStamp[i] == stamp) continue;
                    visitStamp[i] = stamp;
                    var s = Surfaces[i];
                    if (s.Kind == TideOptic.PhaseBody && !ray.Color.MatchesRequirement(s.Phase, exact: true)) continue;
                    if (s.Kind == TideOptic.SilverShieldMirror && Vector2.Dot(d, s.Normal) >= 0) continue;
                    if (s.Kind == TideOptic.CorePort && !ray.ReflectedByEnemyShield && !ray.IsRechargeBeam) continue;
                    Vector2 p, n;
                    float t;
                    if (s.Radius > 0)
                    {
                        Vector2 delta = o - s.Center;
                        float b = Vector2.Dot(delta, d);
                        float disc = b * b - delta.sqrMagnitude + s.Radius * s.Radius;
                        if (disc < 0) continue;
                        t = -b - Mathf.Sqrt(disc);
                        if (t <= .00001f) continue;
                        p = o + t * d; n = (p - s.Center).normalized;
                    }
                    else
                    {
                        if (!OpticalMath.IntersectRaySegment(o, d, s.A, s.B, out t, out p, .00001f)) continue;
                        n = Vector2.Dot(d, s.Normal) > 0 ? -s.Normal : s.Normal;
                    }
                    if (t < hit.Distance) hit = new TideHit { Index = i, Distance = t, Point = p, Normal = n };
                }
                if (hit.Distance < Mathf.Min(tx, ty)) break;
                if (tx < ty) { x += sx; tx += dx; }
                else { y += sy; ty += dy; }
            }
            return hit;
        }
    }
}
