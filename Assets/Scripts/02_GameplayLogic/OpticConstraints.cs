// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    public enum MoveConstraintMode { Locked, Rail, Area }

    /// <summary>以世界坐标保存姿态，角度绕世界 Z 轴。</summary>
    [Serializable]
    public struct OpticPose
    {
        public Vector2 Position;
        public float AngleDeg;
        public OpticPose(Vector2 position, float angle) { Position = position; AngleDeg = angle; }
        public bool Near(OpticPose other) => (other.Position - Position).sqrMagnitude < 1e-10f &&
            Mathf.Abs(Mathf.DeltaAngle(AngleDeg, other.AngleDeg)) < .0001f;
    }

    /// <summary>世界空间位置约束和从 Min 向正角方向走到 Max 的合法扇区。</summary>
    [Serializable]
    public sealed class OpticConstraints
    {
        public MoveConstraintMode MoveMode = MoveConstraintMode.Locked;
        public Vector2 RailStart, RailEnd = Vector2.right;
        public Vector2 AreaMin = new Vector2(-8,-4.5f), AreaMax = new Vector2(8,4.5f);
        public bool CanRotate = true, UseAngleLimit;
        public float MinAngleDeg = -180f, MaxAngleDeg = 180f;

        /// <summary>将期望点正交投影到有限轨道或矩形内；零长轨道退化为单点。</summary>
        public Vector2 ClampPosition(Vector2 target, Vector2 anchor)
        {
            switch (MoveMode)
            {
                case MoveConstraintMode.Rail:
                    Vector2 rail = RailEnd - RailStart;
                    float t = rail.sqrMagnitude > 0 ? Vector2.Dot(target - RailStart, rail) / rail.sqrMagnitude : 0f;
                    return RailStart + rail * Mathf.Clamp01(t);
                case MoveConstraintMode.Area:
                    return Vector2.Max(Vector2.Min(AreaMin,AreaMax), Vector2.Min(Vector2.Max(AreaMin,AreaMax),target));
                default: return anchor;
            }
        }

        public bool HasLimitedArc => UseAngleLimit && Mathf.Abs(MaxAngleDeg - MinAngleDeg) < 360f;
        public float ArcDegrees => Mathf.Repeat(MaxAngleDeg - MinAngleDeg, 360f);

        /// <summary>在圆周上比较端点距离，可表示 170° 至 -170° 的窄扇区。</summary>
        public float ClampAngle(float requested, float lockedAngle)
        {
            if (!CanRotate) return lockedAngle;
            float angle = Mathf.DeltaAngle(0f,requested);
            if (!HasLimitedArc || Mathf.Repeat(angle - MinAngleDeg,360f) <= ArcDegrees) return angle;
            return Mathf.Abs(Mathf.DeltaAngle(angle,MinAngleDeg)) <= Mathf.Abs(Mathf.DeltaAngle(angle,MaxAngleDeg))
                ? MinAngleDeg : MaxAngleDeg;
        }

        internal float RotationTravel(float from, float to)
        {
            if (!HasLimitedArc) return Mathf.DeltaAngle(from,to);
            float start = ClampAngle(from,from);
            return Mathf.DeltaAngle(from,start) + Coordinate(to) - Coordinate(start);

            // 四元数转欧拉角可能让下边界略小于 Min，避免取模后误走近一整圈。
            float Coordinate(float angle) => Mathf.Abs(Mathf.DeltaAngle(MinAngleDeg,angle)) < .0001f
                ? 0f : Mathf.Min(ArcDegrees,Mathf.Repeat(angle-MinAngleDeg,360f));
        }
    }
}
