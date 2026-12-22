// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.OpticsCore
{
    /// <summary>光束可能遇到的光学表面。含平面/曲面镜、分光、滤色、折射/色散、虫洞、引力透镜、能量放大与危险核。</summary>
    public enum OpticalSurfaceType
    {
        None, PlaneMirror, BeamSplitter, ColorFilter, RefractiveBlock, Absorber, Receiver, OpticalSwitch, Hazard,
        Portal, GravityWell, CurvedMirror, EnergyAmplifier
    }

    /// <summary>一次求解的世界空间发射位置、方向、颜色和初始能量。</summary>
    [Serializable]
    public struct EmitterSpec
    {
        public Vector2 Origin, Direction;
        public LaserColor Color;
        public float Energy;

        public EmitterSpec(Vector2 origin, Vector2 direction, LaserColor color, float energy = 1f)
        {
            Origin = origin;
            Direction = direction;
            Color = color;
            Energy = energy;
        }
    }

    /// <summary>单段射程、每路反射预算与整棵光路树的资源预算。</summary>
    [Serializable]
    public sealed class RayTraceSettings
    {
        public float RayOriginEpsilon = 0.0025f;
        public int MaxBounces = 20;
        // 保持新建求解器与三个场景、课程实验的全图光段预算一致。
        public int MaxTotalSegments = 64;
        public float MaxRayDistance = 40f;
        public float MinEnergyThreshold = 0.05f;
        public float SplitterEnergyFactor = 0.55f;
        public const float DefaultReflectivity = 0.96f;
    }

    /// <summary>一段连续传播；父段为 -1 表示根。BounceIndex 是本段开始前的实际反射次数。</summary>
    public struct RaySegment
    {
        public int SegmentId, ParentSegmentId, ChainId, BounceIndex;
        // 分支索引用于跨引擎配对：分光时 0 为反射、1 为透射。
        public int EmitterIndex, BranchIndex;
        public Vector2 StartPoint, EndPoint, Direction, HitNormal;
        public float IncidentAngleDeg, ReflectedAngleDeg, RefractedAngleDeg, Energy;
        public LaserColor Color;
        public bool DidHit, IsInternalRefraction, IsTotalInternalReflection;
        public OpticalSurfaceType HitSurfaceType;
        public int HitSurfaceId;
    }

    /// <summary>同一表面在本轮被照射的次数、叠加颜色和入射能量之和。</summary>
    public struct SurfaceHitSummary
    {
        public int SurfaceId, HitCount;
        public LaserColor CombinedColor;
        public float TotalEnergy;
    }

    /// <summary>查询次数包括外部射线与内部解析步。截断标志只在实际放弃光路时置位。</summary>
    public sealed class RayTraceStats
    {
        public int TotalSegments, ReflectionCount, MaxBounceDepth, QueryCount, EnergyPrunedCount;
        public double ElapsedMicroseconds;
        public bool SegmentLimitReached, BounceLimitReached, LoopDetected;
        public bool WasTruncated => SegmentLimitReached || BounceLimitReached;
    }

    /// <summary>一帧完整的光路森林，段号即 Segments 的索引。</summary>
    public sealed class RayTraceResult
    {
        public readonly List<RaySegment> Segments = new List<RaySegment>();
        public readonly Dictionary<int, SurfaceHitSummary> HitSummaries = new Dictionary<int, SurfaceHitSummary>();
        public readonly RayTraceStats Stats = new RayTraceStats();
    }

    /// <summary>相同发射器和分支上可配对的命中误差，以及无法配对的段数。</summary>
    public sealed class EngineComparisonReport
    {
        public float MaxPositionError, MeanPositionError, MaxAngleErrorDeg, MeanAngleErrorDeg;
        public double PhysicsTimeUs, AnalyticalTimeUs;
        public int ComparedHitCount, UnmatchedPhysicsSegments, UnmatchedAnalyticalSegments;
        public bool TopologyMatches => UnmatchedPhysicsSegments == 0 && UnmatchedAnalyticalSegments == 0;
    }
}
