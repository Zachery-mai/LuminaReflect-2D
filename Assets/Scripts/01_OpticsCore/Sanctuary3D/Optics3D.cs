// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.OpticsCore.Sanctuary3D
{
    /// <summary>几何边界与光学行为分开描述，同一求交器可用于遮挡与追迹。</summary>
    public enum Shape3D { OrientedBox, DiskQuad, VerticalCapsule, Octahedron }
    /// <summary>命中后由追迹器执行的光学响应。</summary>
    public enum Response3D { Wall, Body, Mirror, Splitter, Polarizer, RefractiveMonolith3D, OctaPrism3D, Ring, Receiver }

    /// <summary>世界坐标光学元件。圆盘局部正面为 +Z，胶囊尺寸包含端帽。</summary>
    public sealed class Surface3D
    {
        public int Id;
        public Shape3D Shape;
        public Response3D Kind;
        public Vector3 Center, Half;
        public Quaternion Rotation = Quaternion.identity;
        public Vector3 Normal => Rotation * Vector3.forward;
        public float Index = 1.5f, Axis;
    }

    /// <summary>发射束的起点、方向、线偏振角及光谱。</summary>
    public struct Beam3D
    {
        public Vector3 Origin, Direction;
        public float Energy, Polarization;
        public LaserColor Color;
        public bool Snapshot;
        public Beam3D(Vector3 origin, Vector3 direction, float energy = 1f, LaserColor color = LaserColor.Cyan)
        {
            Origin = origin; Direction = direction.normalized; Energy = energy;
            Color = color; Polarization = 0; Snapshot = false;
        }
    }

    /// <summary>单次传播及其终点界面的光学测量值，角度均为度。</summary>
    public struct RaySegment3D
    {
        public Vector3 Start, End, Direction, Normal, Outgoing;
        public float IncidentAngle, ReflectedAngle, RefractedAngle, Polarization, Energy, Transmission;
        public LaserColor Color;
        public Surface3D Hit;
        public bool IsTotalInternalReflection, IsPerspectiveBridge, IsSnapshotEmission;
    }

    /// <summary>一帧的完整光路与按表面编号累加的入射能量。</summary>
    public sealed class RayTraceResult3D
    {
        public readonly List<RaySegment3D> Segments = new List<RaySegment3D>(64);
        public readonly Dictionary<int, float> Energy = new Dictionary<int, float>();
        public float At(int id) => Energy.TryGetValue(id, out float value) ? value : 0;
    }

    /// <summary>光学方向、偏振和取景器空间变换的统一约定。</summary>
    public static class Optics3D
    {
        /// <summary>偏航从 +Z 转向 +X，正仰角指向 +Y。</summary>
        public static Vector3 DirectionFromYawPitch(float yawDeg, float pitchUpDeg)
        {
            float y = yawDeg * Mathf.Deg2Rad, p = pitchUpDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(y)*Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(y)*Mathf.Cos(p)).normalized;
        }
        /// <summary>将单位法线翻至迎光侧，使入射角始终处于零至九十度。</summary>
        public static Vector3 Facing(Vector3 d, Vector3 n) => Vector3.Dot(d,n) > 0 ? -n.normalized : n.normalized;

        /// <summary>反转入射方向的法向分量，保留切向分量。</summary>
        public static Vector3 Reflect(Vector3 d, Vector3 n)
        {
            d = d.normalized; n = Facing(d,n);
            return (d - 2f * Vector3.Dot(d,n) * n).normalized;
        }
        /// <summary>由斯涅尔定律计算透射方向。超过临界角时返回 false 并输出反射方向。</summary>
        public static bool Refract(Vector3 d, Vector3 n, float n1, float n2, out Vector3 outgoing)
        {
            d = d.normalized; n = Facing(d,n);
            float eta = n1/n2, cosI = Mathf.Clamp01(-Vector3.Dot(d,n));
            float sin2T = eta*eta*(1f-cosI*cosI);
            if (sin2T > 1f) { outgoing = Reflect(d,n); return false; }
            outgoing = (eta*d + (eta*cosI - Mathf.Sqrt(1f-sin2T))*n).normalized;
            return true;
        }
        /// <summary>振幅投影的平方给出马吕斯能量透射率。</summary>
        public static float Malus(float polarization, float axis) =>
            Mathf.Pow(Mathf.Cos((polarization-axis)*Mathf.Deg2Rad), 2f);

        /// <summary>点以 w=1、方向以 w=0 从拍摄世界空间转换到展开世界空间。</summary>
        public static Matrix4x4 SnapshotTransform(Vector3 capture, Quaternion rotation, Vector3 deploy, Quaternion newRotation) =>
            Matrix4x4.TRS(deploy,newRotation,Vector3.one) * Matrix4x4.TRS(capture,rotation,Vector3.one).inverse;

        /// <summary>同时检查裁剪坐标、前后次序、两环夹角与准星偏差，输出两次透视除法后的坐标。</summary>
        public static bool Aligned(Matrix4x4 view, Matrix4x4 projection, Vector3 eye, Vector3 forward,
            Vector3 near, Vector3 far, out Vector2 nearNdc, out Vector2 farNdc, out float deviation)
        {
            Matrix4x4 vp = projection * view;
            Vector4 a = vp * new Vector4(near.x,near.y,near.z,1), b = vp * new Vector4(far.x,far.y,far.z,1);
            nearNdc = a.w > .1f ? new Vector2(a.x,a.y)/a.w : Vector2.zero;
            farNdc = b.w > .1f ? new Vector2(b.x,b.y)/b.w : Vector2.zero;
            Vector3 first = near-eye, second = far-eye;
            deviation = Mathf.Max(Vector3.Angle(first,second),Vector3.Angle(forward,first));
            return a.w > .1f && b.w > .1f && second.magnitude > first.magnitude+.5f && deviation < 1.8f
                && Mathf.Abs(nearNdc.x)<=1 && Mathf.Abs(nearNdc.y)<=1 && Mathf.Abs(farNdc.x)<=1 && Mathf.Abs(farNdc.y)<=1;
        }
    }
}
