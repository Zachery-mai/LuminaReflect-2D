// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System.Collections.Generic;
using Lumina.OpticsCore.Sanctuary3D;
using UnityEngine;

namespace Lumina.GameplayLogic.Sanctuary3D
{
    /// <summary>沿 Z 线性升降的可站立矩形，平地两端高度相等。</summary>
    public struct TempleFloor
    {
        public Rect XZ;
        public float SouthY, NorthY;
        public float Height(float z) => Mathf.Lerp(SouthY,NorthY,Mathf.InverseLerp(XZ.yMin,XZ.yMax,z));
        public bool Contains(Vector3 feet) => XZ.Contains(new Vector2(feet.x,feet.z));
    }

    /// <summary>只描述一个晶桥跨度，每帧用实际光段重新裁剪可站立区间。</summary>
    public sealed class CrystalSpan
    {
        public Vector3 Start, End;
        public const float Width=2.2f;
        public readonly List<Vector2> Intervals=new List<Vector2>();
        /// <summary>沿跨度投影并裁剪两端，高度与横向走廊不符的光段不能结晶。</summary>
        public void Rebuild(RayTraceResult3D trace)
        {
            Intervals.Clear();
            Vector3 delta=End-Start, axis=delta.normalized, side=Vector3.Cross(Vector3.up,axis);
            foreach (var s in trace.Segments)
            {
                if (s.IsPerspectiveBridge || s.Energy<.25f || Mathf.Abs(Vector3.Dot(s.Direction,axis))<.995f) continue;
                Vector3 a=s.Start-Start, b=s.End-Start;
                float lo=0,hi=1;
                if (!Clip(a.y,b.y,.4f,3.8f,ref lo,ref hi) ||
                    !Clip(Vector3.Dot(a,side),Vector3.Dot(b,side),-Width/2,Width/2,ref lo,ref hi)) continue;
                float u=Vector3.Dot(Vector3.Lerp(a,b,lo),axis)/delta.magnitude;
                float v=Vector3.Dot(Vector3.Lerp(a,b,hi),axis)/delta.magnitude;
                float first=Mathf.Max(0,Mathf.Min(u,v)), last=Mathf.Min(1,Mathf.Max(u,v));
                if (last>first+.0001f) Intervals.Add(new Vector2(first,last));
            }
        }
        /// <summary>求线性坐标落在闭区间内的参数范围，并与当前可覆盖范围求交。</summary>
        private static bool Clip(float a,float b,float min,float max,ref float lo,ref float hi)
        {
            if (Mathf.Abs(b-a)<1e-6f) return a>=min && a<=max;
            float t=(min-a)/(b-a), u=(max-a)/(b-a);
            lo=Mathf.Max(lo,Mathf.Min(t,u)); hi=Mathf.Min(hi,Mathf.Max(t,u)); return hi>=lo;
        }
        public bool Supports(Vector3 feet)
        {
            Vector3 axis=End-Start, offset=feet-Start;
            if (Mathf.Abs(Vector3.Dot(offset,Vector3.Cross(Vector3.up,axis.normalized)))>Width/2) return false;
            float u=Vector3.Dot(offset,axis)/axis.sqrMagnitude;
            foreach (var interval in Intervals) if (u>=interval.x && u<=interval.y) return true;
            return false;
        }
    }

    /// <summary>沿途的转折点与需要在指定姿态执行的操作。</summary>
    public enum TempleAction { Walk, Tripod, Observe, Capture, Deploy, Polarize, Star }

    /// <summary>参考解与全息指引共用的操作。支架另存入射方向，用镜面法线求出射箭头。</summary>
    public readonly struct TempleStep
    {
        public readonly TempleAction Action;
        public readonly Vector3 Feet, Incoming;
        public readonly float Yaw, Pitch, Eyepiece;
        public Quaternion Rotation => Quaternion.Euler(-Pitch,Yaw,0);

        public TempleStep(TempleAction action,Vector3 feet,float yaw=0,float pitch=0,
            Vector3 incoming=default,float eyepiece=0)
        {
            Action=action; Feet=feet; Yaw=yaw; Pitch=pitch; Incoming=incoming; Eyepiece=eyepiece;
        }
    }

    /// <summary>圣殿的永久地形、光学元件和关卡初始条件，由关卡模块填充。</summary>
    public sealed class TempleLayout3D
    {
        public string Title, Task;
        public string Idea;
        public TempleStep[] Route;
        public Vector3 Spawn, FarRing, Output;
        public float SpawnYaw, BarrierAngle, BarrierZ;
        public bool HasBarrier;
        public Surface3D NearRing, Star;
        public CrystalSpan Span;
        public readonly List<TempleFloor> Floors=new List<TempleFloor>();
        public readonly List<Surface3D> Surfaces=new List<Surface3D>();
        public readonly List<Beam3D> Sources=new List<Beam3D>();
        public readonly List<Surface3D> Receivers=new List<Surface3D>();
    }
}
