// Module 1: 激光路径计算与反射算法 (陈嘉一)
using UnityEngine;

namespace Lumina.OpticsCore.Sanctuary3D
{
    /// <summary>正距离解析求交，内部发出的射线取第一个出口。</summary>
    public static class Intersections3D
    {
        public const float Epsilon = .0005f;
        // 八面体局部 (+++) 面的重心为光学枢轴，旋转后镀膜中心始终不动。
        public static readonly Quaternion FacetFrame = Quaternion.FromToRotation(Vector3.one.normalized, Vector3.forward);
        /// <summary>把八面体 (+++) 镀膜面的局部法线转为器件的视线法线。</summary>
        public static Quaternion SolidRotation(Surface3D s) => s.Shape == Shape3D.Octahedron ? s.Rotation * FacetFrame : s.Rotation;
        /// <summary>从镀膜面重心反推几何中心，使求交与可视网格共享同一旋转枢轴。</summary>
        public static Vector3 SolidCenter(Surface3D s) => s.Shape == Shape3D.Octahedron
            ? s.Center - SolidRotation(s)*(s.Half/3f) : s.Center;

        /// <summary>用逆刚体变换保留射线的世界距离参数，再把表面法线转回世界。</summary>
        public static bool Hit(Surface3D s, Vector3 origin, Vector3 direction, out float distance, out Vector3 normal)
        {
            Quaternion rotation = SolidRotation(s), inv = Quaternion.Inverse(rotation);
            Vector3 o = inv * (origin-SolidCenter(s)), d = inv * direction.normalized, h = s.Half;
            normal = Vector3.zero; distance = float.PositiveInfinity;
            if (s.Shape == Shape3D.DiskQuad)
            {
                if (Mathf.Abs(d.z)<1e-7f) return false;
                distance = -o.z/d.z;
                Vector3 p = o+d*distance;
                if (distance<=Epsilon || p.x*p.x/(h.x*h.x)+p.y*p.y/(h.y*h.y)>1f) return false;
                normal = s.Normal; return true;
            }
            if (s.Shape == Shape3D.VerticalCapsule)
            {
                if (!Capsule(o,d,h.x,h.y,out distance,out normal)) return false;
                normal = rotation * normal; return true;
            }
            float enter = float.NegativeInfinity, leave = float.PositiveInfinity;
            Vector3 nEnter = Vector3.zero, nLeave = Vector3.zero;
            int count = s.Shape == Shape3D.Octahedron ? 8 : 6;
            for (int i=0;i<count;i++)
            {
                Vector3 n; float limit;
                if (count == 8)
                {
                    n = new Vector3(((i&1)==0?1:-1)/h.x, ((i&2)==0?1:-1)/h.y, ((i&4)==0?1:-1)/h.z);
                    limit = 1;
                }
                else
                {
                    int axis = i/2;
                    n = Vector3.zero; n[axis] = (i&1)==0 ? 1 : -1; limit = h[axis];
                }
                // 凸多面体为若干 n·p <= limit 半空间的交集。
                float room = limit-Vector3.Dot(n,o), rate = Vector3.Dot(n,d);
                if (Mathf.Abs(rate)<1e-7f) { if (room<0) return false; continue; }
                float t = room/rate;
                if (rate<0 && t>enter) { enter=t; nEnter=n; }
                if (rate>0 && t<leave) { leave=t; nLeave=n; }
                if (enter>leave) return false;
            }
            if (leave<=Epsilon) return false;
            bool entering = enter>Epsilon;
            distance = entering ? enter : leave;
            normal = rotation*(entering ? nEnter.normalized : nLeave.normalized);
            return true;
        }

        /// <summary>圆柱侧面与上下半球分别求根，只保留各自所属高度区间内的最近正根。</summary>
        private static bool Capsule(Vector3 o, Vector3 d, float r, float halfHeight, out float t, out Vector3 normal)
        {
            float stem = Mathf.Max(0,halfHeight-r), best = float.PositiveInfinity;
            Vector3 bestNormal = Vector3.zero;
            for (int part=-1;part<=1;part++)
            {
                Vector3 q = o-Vector3.up*(part*stem), v = d;
                if (part==0) { q.y=0; v.y=0; }
                float a = v.sqrMagnitude, b = Vector3.Dot(q,v), c = q.sqrMagnitude-r*r;
                float disc = b*b-a*c;
                if (a<1e-9f || disc<0) continue;
                for (int sign=-1;sign<=1;sign+=2)
                {
                    float root = (-b+sign*Mathf.Sqrt(disc))/a;
                    if (root<=Epsilon || root>=best) continue;
                    float y = o.y+d.y*root;
                    if (part==0 ? Mathf.Abs(y)>stem : part*y<stem) continue;
                    best=root; bestNormal=(q+v*root).normalized;
                }
            }
            t=best; normal=bestNormal; return !float.IsInfinity(best);
        }
    }
}
