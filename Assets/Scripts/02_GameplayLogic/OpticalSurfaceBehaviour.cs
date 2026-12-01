// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>以同物体的盒或单路径凸多边形为双引擎的共同几何。局部镀膜法线默认朝上。</summary>
    [DisallowMultipleComponent]
    public sealed class OpticalSurfaceBehaviour : LevelPart, IOpticalSurface, IColorFilterMode
    {
        [SerializeField] private int surfaceId;
        [SerializeField] private OpticalSurfaceType type = OpticalSurfaceType.PlaneMirror;
        [SerializeField] private LaserColor color = LaserColor.White;
        [SerializeField, Range(0,1)] private float reflectivity = RayTraceSettings.DefaultReflectivity;
        [SerializeField, Min(.01f)] private float refractiveIndex = 1.5f;
        [SerializeField] private bool doubleSided;
        [SerializeField] private bool blocksLaser = true;
        [SerializeField] private ColorFilterMode filterMode;
        [SerializeField] private Vector2 localReflectiveNormal = Vector2.up;
        [Tooltip("指定镀膜边的顶点索引；-1 使用局部语义法线。")]
        public int ReflectiveEdgeIndex = -1;
        private Collider2D shape;
        private bool? initialCollision;
        private Matrix4x4 lastMatrix;
        private (uint, bool, int, OpticalSurfaceType, LaserColor, float, float, bool, bool, ColorFilterMode, Vector2, int) lastState;

        public Collider2D Shape => shape ? shape : (shape = GetComponent<Collider2D>());
        public int SurfaceId => surfaceId != 0 ? surfaceId : GetInstanceID();
        public OpticalSurfaceType SurfaceType { get => type; set => type = value; }
        public LaserColor SurfaceColor { get => color; set => color = value; }
        public float Reflectivity { get => reflectivity; set => reflectivity = Mathf.Clamp01(value); }
        public float RefractiveIndex { get => refractiveIndex; set => refractiveIndex = Mathf.Max(.01f, value); }
        public bool IsDoubleSided { get => type == OpticalSurfaceType.BeamSplitter || doubleSided; set => doubleSided = value; }
        public bool BlocksLaserOnHit { get => blocksLaser; set => blocksLaser = value; }
        public ColorFilterMode FilterMode { get => filterMode; set => filterMode = value; }
        public Vector2 LocalReflectiveNormal { get => localReflectiveNormal; set => localReflectiveNormal = value.normalized; }
        // 法线按逆转置变换，非均匀缩放、负缩放时仍与镀膜边垂直。
        public Vector2 ReflectiveNormal
        {
            get
            {
                if (ReflectiveEdgeIndex >= 0)
                {
                    var p = GetWorldConvexPolygon();
                    if (ReflectiveEdgeIndex >= p.Length) return Vector2.zero;
                    Vector2 a = p[ReflectiveEdgeIndex], edge = p[(ReflectiveEdgeIndex + 1) % p.Length] - a;
                    Vector2 n = new Vector2(edge.y,-edge.x).normalized;
                    // 凸形重心位于内部，用它校正顺/逆绕序和负缩放造成的翻转。
                    Vector2 center = Vector2.zero;
                    foreach (var vertex in p) center += vertex;
                    return Vector2.Dot(n,center / p.Length - a) > 0f ? -n : n;
                }
                return ((Vector2)transform.worldToLocalMatrix.transpose.MultiplyVector(localReflectiveNormal)).normalized;
            }
        }
        public bool CollisionEnabled => Shape && Shape.enabled;

        public void Configure(int id, OpticalSurfaceType surfaceType)
        {
            if (Simulation) Simulation.CheckSurfaceId(this, id == 0 ? GetInstanceID() : id);
            surfaceId = id;
            type = surfaceType;
            MarkDirty();
        }

        public void SetCollisionEnabled(bool active)
        {
            if (Shape && Shape.enabled != active) { Shape.enabled = active; MarkDirty(); }
        }

        /// <summary>返回含碰撞器偏移的世界空间顶点；关闭碰撞时也从解析引擎中移除。</summary>
        public Vector2[] GetWorldConvexPolygon()
        {
            if (!CollisionEnabled) return Array.Empty<Vector2>();
            Vector2[] points;
            if (Shape is BoxCollider2D box)
            {
                Vector2 h = box.size * .5f;
                points = new[] { -h, new Vector2(h.x,-h.y), h, new Vector2(-h.x,h.y) };
            }
            else if (Shape is PolygonCollider2D polygon && polygon.pathCount == 1)
                points = polygon.GetPath(0);
            else return Array.Empty<Vector2>();
            Vector2 offset = Shape.offset;
            for (int i = 0; i < points.Length; i++) points[i] = transform.TransformPoint(points[i] + offset);
            return points;
        }

        internal bool PollChanged()
        {
            if (!initialCollision.HasValue && Shape) initialCollision = CollisionEnabled;
            var matrix = transform.localToWorldMatrix;
            var state = (CollisionEnabled ? Shape.GetShapeHash() : 0u, CollisionEnabled, SurfaceId,
                type, color, reflectivity, refractiveIndex, doubleSided, blocksLaser, filterMode, localReflectiveNormal, ReflectiveEdgeIndex);
            bool changed = !matrix.Equals(lastMatrix) || !state.Equals(lastState);
            lastMatrix = matrix;
            lastState = state;
            return changed;
        }

        internal void RestoreCollision()
        {
            if (initialCollision.HasValue) SetCollisionEnabled(initialCollision.Value);
        }
    }
}
