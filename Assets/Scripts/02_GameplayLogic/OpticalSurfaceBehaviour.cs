// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>以同物体的盒或单路径凸多边形为双引擎的共同几何。局部镀膜法线默认朝上。</summary>
    [DisallowMultipleComponent]
    public sealed class OpticalSurfaceBehaviour : LevelPart, IOpticalSurface, IColorFilterMode,
        IDispersiveSurface, IPortalSurface, IGravityWellSurface, ICurvedMirrorSurface, IEnergyAmplifierSurface
    {
        [SerializeField] private int surfaceId;
        [SerializeField] private OpticalSurfaceType type = OpticalSurfaceType.PlaneMirror;
        [SerializeField] private LaserColor color = LaserColor.White;
        [SerializeField, Range(0,1)] private float reflectivity = RayTraceSettings.DefaultReflectivity;
        [SerializeField, Min(.01f)] private float refractiveIndex = 1.5f;
        [SerializeField] private bool isDispersive;
        [SerializeField, Range(0f, .35f)] private float dispersionStrength = .09f;
        [SerializeField] private int portalLinkId = 1;
        [SerializeField, Range(.05f, 12f)] private float gravityStrength = .60f;
        [SerializeField, Min(.15f)] private float eventHorizonRadius = .42f;
        [SerializeField, Min(.5f)] private float influenceRadius = 2.15f;
        [SerializeField, Min(.4f)] private float curvatureRadius = 2.4f;
        [SerializeField] private bool isConcave = true;
        [SerializeField, Range(1f, 3f)] private float amplificationFactor = 1.65f;
        [SerializeField] private bool doubleSided;
        [SerializeField] private bool blocksLaser = true;
        [SerializeField] private ColorFilterMode filterMode;
        [SerializeField] private Vector2 localReflectiveNormal = Vector2.up;
        [Tooltip("指定镀膜边的顶点索引；-1 使用局部语义法线。")]
        public int ReflectiveEdgeIndex = -1;
        private Collider2D shape;
        private bool? initialCollision;
        private Matrix4x4 lastMatrix;
        private int lastStateHash;

        public Collider2D Shape => shape ? shape : (shape = GetComponent<Collider2D>());
        public int SurfaceId => surfaceId != 0 ? surfaceId : GetInstanceID();
        public OpticalSurfaceType SurfaceType { get => type; set => type = value; }
        public LaserColor SurfaceColor { get => color; set => color = value; }
        public float Reflectivity { get => reflectivity; set => reflectivity = Mathf.Clamp01(value); }
        public float RefractiveIndex { get => refractiveIndex; set => refractiveIndex = Mathf.Max(.01f, value); }
        public bool IsDispersive { get => isDispersive; set => isDispersive = value; }
        public float DispersionStrength { get => dispersionStrength; set => dispersionStrength = Mathf.Clamp(value, 0f, .35f); }
        public int LinkId { get => portalLinkId; set => portalLinkId = value; }
        public Vector2 PortalCenter => transform.position;
        public Vector2 PortalNormal => ReflectiveNormal;
        public Vector2 PortalTangent { get { Vector2 n = ReflectiveNormal; return new Vector2(n.y, -n.x); } }
        public Vector2 WellCenter => transform.position;
        public float GravityStrength { get => gravityStrength; set => gravityStrength = Mathf.Clamp(value, .05f, 12f); }
        public float EventHorizonRadius { get => eventHorizonRadius; set => eventHorizonRadius = Mathf.Max(.15f, value); }
        public float InfluenceRadius { get => influenceRadius; set => influenceRadius = Mathf.Max(.5f, value); }
        public Vector2 MirrorCenter => transform.position;
        public float CurvatureRadius { get => curvatureRadius; set => curvatureRadius = Mathf.Max(.4f, value); }
        public bool IsConcave { get => isConcave; set => isConcave = value; }
        public float AmplificationFactor { get => amplificationFactor; set => amplificationFactor = Mathf.Clamp(value, 1f, 3f); }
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
            var h = new HashCode();
            h.Add(CollisionEnabled ? Shape.GetShapeHash() : 0u);
            h.Add(CollisionEnabled); h.Add(SurfaceId); h.Add(type); h.Add(color);
            h.Add(reflectivity); h.Add(refractiveIndex); h.Add(isDispersive); h.Add(dispersionStrength);
            h.Add(portalLinkId); h.Add(gravityStrength); h.Add(eventHorizonRadius); h.Add(influenceRadius);
            h.Add(curvatureRadius); h.Add(isConcave); h.Add(amplificationFactor);
            h.Add(doubleSided); h.Add(blocksLaser); h.Add(filterMode); h.Add(localReflectiveNormal); h.Add(ReflectiveEdgeIndex);
            int stateHash = h.ToHashCode();
            bool changed = !matrix.Equals(lastMatrix) || stateHash != lastStateHash;
            lastMatrix = matrix;
            lastStateHash = stateHash;
            return changed;
        }

        /// <summary>生成正多边形局部顶点（用于引力透镜圆形影响域）。</summary>
        public static Vector2[] RegularPolygon(int sides, float radius)
        {
            int n = Mathf.Max(6, sides);
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * (2f * Mathf.PI / n);
                pts[i] = new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
            }
            return pts;
        }

        internal void RestoreCollision()
        {
            if (initialCollision.HasValue) SetCollisionEnabled(initialCollision.Value);
        }
    }
}
