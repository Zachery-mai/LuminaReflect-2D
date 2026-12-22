// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System;
using UnityEngine;

namespace Lumina.OpticsCore.KineticCity
{
    /// <summary>解析追踪器的活动光学边界。线光件只有镀膜线段，介质保存逆时针外边界。</summary>
    public sealed class DynamicKineticSurface : IOpticalSurface, ICurvedMirrorSurface, IDispersiveSurface
    {
        public int SurfaceId { get; }
        public OpticalSurfaceType SurfaceType { get; set; }
        public LaserColor SurfaceColor { get; set; } = LaserColor.White;
        public float Reflectivity { get; set; } = .96f;
        public float Absorptivity { get; set; }
        public float RefractiveIndex { get; set; } = 1f;
        public bool IsDoubleSided { get; set; }
        public bool BlocksLaserOnHit { get; set; } = true;
        public Vector2 ReflectiveNormal { get; private set; }
        public Vector2 MirrorCenter { get; private set; }
        public float CurvatureRadius { get; set; } = 24f;
        public bool IsConcave => true;
        public bool IsDispersive => false;
        public float DispersionStrength => 0f;
        private Vector2[] vertices = Array.Empty<Vector2>();

        public DynamicKineticSurface(int id, OpticalSurfaceType type)
        {
            SurfaceId = id;
            SurfaceType = type;
            Absorptivity = type == OpticalSurfaceType.PlaneMirror ? .04f :
                type == OpticalSurfaceType.RefractiveBlock ? .4f : 1f;
        }

        public Vector2[] GetWorldConvexPolygon() => vertices;

        /// <summary>用镜面切向量构建端点，法线独立记录以区分镀膜与背面。</summary>
        public void Line(Vector2 center, Vector2 normal, float halfLength)
        {
            MirrorCenter = center;
            ReflectiveNormal = normal.normalized;
            Vector2 arm = KineticOptics.Perp(ReflectiveNormal) * halfLength;
            if (vertices.Length != 2) vertices = new Vector2[2];
            vertices[0] = center - arm;
            vertices[1] = center + arm;
        }

        public void Polygon(Vector2[] ccw)
        {
            vertices = ccw;
            if (ccw.Length == 0) return;
            MirrorCenter = Vector2.zero;
            foreach (var p in ccw) MirrorCenter += p;
            MirrorCenter /= ccw.Length;
        }

        public void Hide() => vertices = Array.Empty<Vector2>();
    }

    /// <summary>辐射动量、热量和消融边界的世界坐标几何。</summary>
    public static class KineticOptics
    {
        public static Vector2 Perp(Vector2 v) => new Vector2(-v.y, v.x);
        public static Vector2 Unit(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        /// <summary>动量沿负法线传递，投影面积按入射余弦缩放，镜面再传递反射动量。</summary>
        public static Vector2 Pressure(Vector2 direction, Vector2 normal, float energy, float reflectivity)
        {
            Vector2 n = normal.normalized;
            return -n * (energy * Mathf.Max(0f, -Vector2.Dot(direction.normalized, n)) *
                (1f + Mathf.Clamp01(reflectivity)));
        }

        /// <summary>按追踪器解析后的实际表面计算反射率，镜背吸收只传递入射动量。</summary>
        public static float EffectiveReflection(OpticalSurfaceType type, float coating, float splitter = .55f)
        {
            if (type == OpticalSurfaceType.BeamSplitter) return Mathf.Clamp01(splitter);
            if (type == OpticalSurfaceType.PlaneMirror || type == OpticalSurfaceType.CurvedMirror)
                return Mathf.Clamp01(coating);
            return 0f;
        }

        /// <summary>平面叉积给出绕轴的有符号辐射力矩，逆时针为正。</summary>
        public static float Torque(Vector2 point, Vector2 pivot, Vector2 force)
        {
            Vector2 arm = point - pivot;
            return arm.x * force.y - arm.y * force.x;
        }

        /// <summary>按光谱权重和吸收率求吸收功率。</summary>
        public static float Heat(LaserColor color, float energy, float absorption)
        {
            float gain;
            switch (color)
            {
                case LaserColor.Red: gain = 1.65f; break;
                case LaserColor.White: gain = 1.5f; break;
                case LaserColor.Yellow:
                case LaserColor.Magenta: gain = 1.35f; break;
                case LaserColor.Cyan: gain = .85f; break;
                case LaserColor.Blue: gain = .65f; break;
                default: gain = 1f; break;
            }
            return energy * gain * Mathf.Clamp01(absorption);
        }

        /// <summary>背壁固定。热面中心内缩，同时绕切线倾斜至 26 度；残余厚度大于最大侧偏。</summary>
        public static Vector2[] Ice(Vector2 center, Vector2 incidentAxis, float massRatio, float tiltSign)
        {
            if (massRatio <= 0f) return Array.Empty<Vector2>();
            float loss = 1f - Mathf.Clamp01(massRatio);
            Vector2 x = incidentAxis.normalized, y = Perp(x);
            float left = -.6f + .80f * loss;
            float half = .48f - .10f * loss;
            float skew = half * Mathf.Tan((6f + 26f * loss) * Mathf.Deg2Rad) * Mathf.Sign(tiltSign);
            return new[] {center + x*(left-skew) - y*half, center + x*.65f - y*half,
                center + x*.65f + y*half, center + x*(left+skew) + y*half};
        }

        /// <summary>等截面水腔的水平自由液面，法线始终沿世界重力的反方向。</summary>
        public static void WaterSurface(DynamicKineticSurface surface, Vector2 bottom, float volume,
            float area, float halfWidth)
        {
            surface.Line(bottom + Vector2.up * (volume / area), Vector2.up, halfWidth);
        }

        /// <summary>浮筒竖向位移与镜台安装高度叠加，独立的转轴仅改变上方镀膜方向。</summary>
        public static void FloatingMirror(DynamicKineticSurface surface, Vector2 bottom, float height,
            float mounting, Vector2 normal, float halfWidth)
        {
            surface.Line(bottom + Vector2.up * (height + mounting), normal, halfWidth);
        }

        /// <summary>激活后以三次平滑插值缩短曲率半径，温度下降沿同一曲线返回。</summary>
        public static float ThermalRadius(float temperature)
        {
            float t = Mathf.Clamp01((temperature - 32f) / 40f);
            return Mathf.Lerp(24f, 2.6f, t*t*(3f-2f*t));
        }
    }
}