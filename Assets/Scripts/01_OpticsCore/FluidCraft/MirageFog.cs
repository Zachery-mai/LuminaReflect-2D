// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.OpticsCore.FluidCraft
{
    /// <summary>紧支撑四次径向核，折射率及其梯度在圆周连续。</summary>
    public sealed class MirageFog
    {
        public readonly Vector2 Center;
        public readonly float Radius, DeltaN;
        public MirageFog(Vector2 center,float radius,float deltaN)
        { Center=center; Radius=radius; DeltaN=deltaN; }

        /// <summary>累加 n=1+ΣΔn(1-u²)² 及其解析导数。</summary>
        public static float Sample(IReadOnlyList<MirageFog> fog,Vector2 p,out Vector2 gradient)
        {
            float n=1; gradient=Vector2.zero;
            for (int i=0;i<fog.Count;i++)
            {
                var f=fog[i]; Vector2 v=p-f.Center;
                float rr=f.Radius*f.Radius, k=1-v.sqrMagnitude/rr;
                if (k<=0) continue;
                n+=f.DeltaN*k*k;
                gradient-=4*f.DeltaN*k*v/rr;
            }
            return n;
        }

        private static Vector2 Bend(IReadOnlyList<MirageFog> fog,Vector2 p,Vector2 d)
        {
            float n=Sample(fog,p,out var g);
            d.Normalize();
            return (g-d*Vector2.Dot(d,g))/n;
        }

        /// <summary>以弧长积分位置和方向的耦合程函方程，末端切向重新归一化。</summary>
        public static void Step(IReadOnlyList<MirageFog> fog,Vector2 p,Vector2 d,float h,
                                out Vector2 end,out Vector2 tangent)
        {
            Vector2 a=Bend(fog,p,d);
            Vector2 d2=(d+h*.5f*a).normalized, b=Bend(fog,p+h*.5f*d,d2);
            Vector2 d3=(d+h*.5f*b).normalized, c=Bend(fog,p+h*.5f*d2,d3);
            Vector2 d4=(d+h*c).normalized, e=Bend(fog,p+h*d3,d4);
            end=p+h/6*(d+2*d2+2*d3+d4);
            tangent=(d+h/6*(a+2*b+2*c+e)).normalized;
        }
    }
}
