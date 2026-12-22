// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.OpticsCore.ShadowTide
{
    /// <summary>真实传播线段，Parent 指向前一段，曲线以连续 RK4 弦段保存。</summary>
    public struct TideSegment
    {
        public TideRay Ray;
        public Vector2 End, Normal;
        public int Surface, Parent;
        public bool Curved;
        public float GravityDeposit;
        internal ulong State;
    }

    /// <summary>共享网格上的广度优先光路树；分支、曲线采样及回路共用同一个硬预算。</summary>
    public sealed class ShadowSpatialGridTracer
    {
        public const int MaxTotalSegments = 96;
        public const int MaxBounceDepth = 14;
        public const float MinEnergyThreshold = 0.06f;
        public const float RayOriginEpsilon = 0.004f;
        public const float MaxBeamEnergy = 4.0f;
        public readonly UniformSpatialGrid2D Grid = new UniformSpatialGrid2D();
        public readonly List<TideSegment> Segments = new List<TideSegment>(MaxTotalSegments);
        readonly HashSet<ulong> states = new HashSet<ulong>(MaxTotalSegments);
        readonly Pending[] queue = new Pending[MaxTotalSegments];
        static readonly LaserColor[][] channels = MakeChannels();
        int head, tail;
        public bool LoopDetected { get; private set; }

        struct Pending { public TideRay Ray; public int Parent, Depth; }
        static LaserColor[][] MakeChannels()
        {
            var result = new LaserColor[8][];
            for (int i = 0; i < 8; i++) result[i] = OpticalMath.SplitPrimaries((LaserColor)i);
            return result;
        }

        /// <summary>将逆时针角度映射为世界 XY 平面的单位方向。</summary>
        public static Vector2 Unit(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        /// <summary>用正交旋转矩阵偏折入射向量，保持向量长度。</summary>
        public static Vector2 Rotate(Vector2 v, float degrees)
        {
            Vector2 u = Unit(degrees);
            return new Vector2(v.x * u.x - v.y * u.y, v.x * u.y + v.y * u.x);
        }

        /// <summary>求射线离开矩形战场的第一个坐标面，平行轴方向的出射距离为无穷大。</summary>
        static float Limit(TideRay ray)
        {
            Vector2 p = ray.Origin, d = ray.Direction;
            float x = d.x == 0 ? float.PositiveInfinity : ((d.x > 0 ? 14 : -14) - p.x) / d.x;
            float y = d.y == 0 ? float.PositiveInfinity : ((d.y > 0 ? 8.2f : -8.2f) - p.y) / d.y;
            return Mathf.Max(0, Mathf.Min(x, y));
        }

        /// <summary>同一条祖先链才判为闭环，来自独立光源的同位光束可以真实叠加。</summary>
        bool Repeats(TideSegment seg)
        {
            if (!states.Add(seg.State))
                for (int p = seg.Parent; p >= 0; p = Segments[p].Parent)
                    if (Segments[p].State == seg.State) return true;
            return false;
        }

        /// <summary>量化相邻面、起点、入射方向与颜色，使浮点偏移后的周期轨迹仍能识别。</summary>
        static ulong Hash(int previous, TideHit hit, TideRay ray)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                void Add(int i) { h = (h ^ (uint)i) * 1099511628211UL; }
                Add(previous); Add(hit.Index); Add((int)ray.Color);
                Add(Mathf.RoundToInt(ray.Origin.x * 64)); Add(Mathf.RoundToInt(ray.Origin.y * 64));
                Add(Mathf.RoundToInt(ray.Direction.x * 256)); Add(Mathf.RoundToInt(ray.Direction.y * 256));
                return h;
            }
        }

        /// <summary>重新索引动态场景，按入射顺序产生可渲染、可结算的全部命中。</summary>
        public void Trace(IReadOnlyList<TideSurface> surfaces, IReadOnlyList<TideRay> sources)
        {
            Grid.Build(surfaces); Segments.Clear(); states.Clear(); head = tail = 0; LoopDetected = false;
            for (int i = 0; i < sources.Count; i++) Enqueue(sources[i], -1, 0);
            while (head < tail && Segments.Count < MaxTotalSegments)
            {
                Pending work = queue[head++];
                TideRay ray = work.Ray;
                float limit = Limit(ray);
                if (limit <= 0) continue;
                TideHit hit = Grid.Cast(ray, limit);
                int index = Record(ray, hit, work.Parent, false);
                if (hit.Index >= 0) Scatter(ray, hit, index, work.Depth);
            }
        }

        int Record(TideRay ray, TideHit hit, int parent, bool curved)
        {
            var seg = new TideSegment { Ray = ray, End = hit.Point, Surface = hit.Index, Normal = hit.Normal,
                Parent = parent, Curved = curved, State = Hash(parent < 0 ? -1 : Segments[parent].Surface, hit, ray) };
            Segments.Add(seg);
            return Segments.Count - 1;
        }

        void Enqueue(TideRay ray, int parent, int depth)
        {
            if (tail >= queue.Length || depth > MaxBounceDepth || !(ray.Energy >= MinEnergyThreshold)) return;
            ray.Direction.Normalize();
            if (ray.Direction.sqrMagnitude < .99f) return;
            ray.Energy = Mathf.Min(MaxBeamEnergy, ray.Energy);
            queue[tail++] = new Pending { Ray = ray, Parent = parent, Depth = depth };
        }

        /// <summary>将镜面、滤晶、棱镜、传送或引力命中转换为子光束；吸收图元只保留入射段。</summary>
        void Scatter(TideRay ray, TideHit hit, int index, int depth)
        {
            if (Repeats(Segments[index])) { LoopDetected = true; return; }
            var s = Grid.Surfaces[hit.Index];
            Vector2 point = hit.Point;
            void Send(Vector2 d, float energy, LaserColor color)
            {
                TideRay child = ray;
                child.Direction = d; child.Energy = energy; child.Color = color;
                child.Origin = point + d * RayOriginEpsilon;
                Enqueue(child, index, depth + 1);
            }
            float e = ray.Energy;
            Vector2 incoming = ray.Direction;
            switch (s.Kind)
            {
                case TideOptic.SilverShieldMirror:
                    ray.ReflectedByEnemyShield = true;
                    ray.IsRechargeBeam = false;
                    goto case TideOptic.SpinningBeaconMirror;
                case TideOptic.PetrifiedGargoyleMirror:
                case TideOptic.SpinningBeaconMirror:
                    Send(OpticalMath.Reflect(incoming, hit.Normal), e * .98f, ray.Color);
                    break;
                case TideOptic.ResonanceAmplifier:
                    bool amplified = false;
                    for (int p = Segments[index].Parent; p >= 0; p = Segments[p].Parent)
                        if (Segments[p].Surface == hit.Index) { amplified = true; break; }
                    Send(incoming, amplified ? e : e * 1.75f, ray.Color);
                    break;
                case TideOptic.NewtonDispersionPrism:
                    var primaries = channels[(int)ray.Color & 7];
                    foreach (var c in primaries)
                        Send(Rotate(incoming, c == LaserColor.Red ? -18 : c == LaserColor.Blue ? 18 : 0),
                            e / primaries.Length, c);
                    break;
                case TideOptic.HalfSilveredSplitter:
                    Send(OpticalMath.Reflect(incoming, hit.Normal), e * .62f, ray.Color);
                    Send(incoming, e * .62f, ray.Color);
                    break;
                case TideOptic.RedshiftScorchFilter:
                case TideOptic.EmeraldPhaseFilter:
                case TideOptic.DeepBluePierceFilter:
                    LaserColor filter = s.Kind == TideOptic.RedshiftScorchFilter ? LaserColor.Red :
                        s.Kind == TideOptic.EmeraldPhaseFilter ? LaserColor.Green : LaserColor.Blue;
                    ray.Scorch |= filter == LaserColor.Red;
                    ray.Reveal |= filter == LaserColor.Green;
                    ray.Pierce |= filter == LaserColor.Blue;
                    Send(incoming, e * ((ray.Color & filter) != 0 ? 1.05f : .65f), filter);
                    break;
                case TideOptic.QuantumWormholePair:
                    if (s.Pair < 0 || s.Pair >= Grid.Surfaces.Count) break;
                    var other = Grid.Surfaces[s.Pair];
                    OpticalMath.TransformThroughPortal(point, incoming, s.Center, s.Normal, Vector2.Perpendicular(s.Normal),
                        other.Center, other.Normal, Vector2.Perpendicular(other.Normal), out var exit, out var dir);
                    point = exit; Send(dir, e, ray.Color);
                    break;
                case TideOptic.ConcaveCannonMirror:
                    if (OpticalMath.TryResolveCurvedMirrorNormal(point, incoming, s.Center, hit.Normal, 2.2f, true, out var n))
                    {
                        var seg = Segments[index]; seg.Normal = n; Segments[index] = seg;
                        Send(OpticalMath.Reflect(incoming, n), e * 1.35f, ray.Color);
                    }
                    break;
                case TideOptic.StarburstOctaCluster:
                    for (int i = 0; i < 8; i++) Send(Rotate(s.Normal, 45 * i), Mathf.Max(.18f, e * .28f), ray.Color);
                    break;
                case TideOptic.ShieldRechargePrism:
                    ray.IsRechargeBeam = true;
                    ray.ReflectedByEnemyShield = false;
                    Send(-point.normalized, e, ray.Color);
                    break;
                case TideOptic.GravityField:
                    if (depth < MaxBounceDepth) Bend(ray, hit, index, depth);
                    break;
            }
        }

        /// <summary>逐弦查询 RK4 积分轨迹，曲线中途命中其他元件时立即终止原积分路径。</summary>
        void Bend(TideRay ray, TideHit entry, int index, int depth)
        {
            var well = Grid.Surfaces[entry.Index];
            var path = OpticalMath.TraceGravityWellRK4(entry.Point, ray.Direction, well.Center, .8f,
                well.Radius * .24f, well.Radius, 36, .17f, out var exit, out bool swallowed);
            int parent = index;
            for (int i = 1; i < path.Count && Segments.Count < MaxTotalSegments; i++)
            {
                ray.Origin = path[i - 1];
                Vector2 delta = path[i] - ray.Origin;
                ray.Direction = delta.normalized;
                float chord = delta.magnitude;
                float distance = Mathf.Min(chord, Limit(ray));
                if (distance <= 0) break;
                var hit = Grid.Cast(ray, distance, entry.Index);
                parent = Record(ray, hit, parent, true);
                if (hit.Index >= 0) { Scatter(ray, hit, parent, depth + 1); break; }
                if (distance < chord) break;
                if (i != path.Count - 1) continue;
                var segment = Segments[index];
                segment.GravityDeposit = ray.Energy * (swallowed ? 1 : .22f) * (ray.Pierce ? 2 : 1);
                Segments[index] = segment;
                if (!swallowed)
                {
                    ray.Direction = exit; ray.Origin = hit.Point + exit * RayOriginEpsilon;
                    Enqueue(ray, parent, depth + 1);
                }
            }
        }
    }
}
