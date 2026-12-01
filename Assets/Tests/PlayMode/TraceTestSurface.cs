// Module 1: 激光路径计算与反射算法 (陈嘉一) — 测试场景元件
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.Tests.PlayMode
{
    /// <summary>给两个测试后端提供同一组凸多边形顶点及表面属性。</summary>
    public sealed class TraceTestSurface : MonoBehaviour, IOpticalSurface
    {
        public int SurfaceId { get; set; }
        public OpticalSurfaceType SurfaceType { get; set; }
        public LaserColor SurfaceColor { get; set; } = LaserColor.White;
        public float Reflectivity => RayTraceSettings.DefaultReflectivity;
        public float RefractiveIndex => 1.5f;
        public bool IsDoubleSided => SurfaceType == OpticalSurfaceType.BeamSplitter;
        public Vector2 ReflectiveNormal => -transform.right;
        public bool BlocksLaserOnHit { get; set; } = true;

        public Vector2[] GetWorldConvexPolygon()
        {
            var vertices = GetComponent<PolygonCollider2D>().points;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = transform.TransformPoint(vertices[i]);
            return vertices;
        }
    }
}
