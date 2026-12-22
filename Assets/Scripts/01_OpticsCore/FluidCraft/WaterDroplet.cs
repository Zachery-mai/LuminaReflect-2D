// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.OpticsCore.FluidCraft
{
    /// <summary>一个凝露核，参与同一隐式等值面以及固定步长重力碰撞。</summary>
    public sealed class WaterDroplet
    {
        public const float RedIndex = 1.331f, GreenIndex = 1.335f, BlueIndex = 1.340f;
        public Vector2 Center, Velocity;
        public readonly float Radius;
        public WaterDroplet(Vector2 center, float radius) { Center = center; Radius = radius; }

        public static float Index(LaserColor color, float dispersionScale)
        {
            float n = color == LaserColor.Red ? RedIndex : color == LaserColor.Blue ? BlueIndex : GreenIndex;
            return GreenIndex + (n-GreenIndex)*dispersionScale;
        }
    }

    /// <summary>光学追踪和水面网格共享的二维 Metaball 标量场。</summary>
    public sealed class WaterField
    {
        public readonly List<WaterDroplet> Drops = new List<WaterDroplet>();
        public float DispersionScale = 1f;
        public bool Disperse;

        /// <summary>累加 r²/距离²。中心小圆内取常值，避免奇点。</summary>
        public float Field(Vector2 p)
        {
            float f=0;
            foreach (var drop in Drops)
                f += drop.Radius*drop.Radius / Mathf.Max((p-drop.Center).sqrMagnitude,.0001f);
            return f;
        }

        /// <summary>对每一项显式微分：梯度为 -2r²(p-c)/|p-c|⁴，指向液体内部。</summary>
        public Vector2 Gradient(Vector2 p)
        {
            Vector2 g=Vector2.zero;
            foreach (var drop in Drops)
            {
                Vector2 v=p-drop.Center;
                float q=v.sqrMagnitude;
                if (q>.0001f) g-=2*drop.Radius*drop.Radius*v/(q*q);
            }
            return g;
        }

        /// <summary>在等值面的局部法线上作牛顿投影。</summary>
        public Vector2 Project(Vector2 p)
        {
            for (int i=0;i<4;i++)
            {
                Vector2 g=Gradient(p);
                if (g.sqrMagnitude<1e-8f) break;
                p -= (Field(p)-1)*g/g.sqrMagnitude;
            }
            return p;
        }

        /// <summary>检验入射处所属水核与相邻核间的场鞍点是否达到等值面，分辨融合滴与分离滴。</summary>
        public bool IsFused(Vector2 p)
        {
            if (Drops.Count<2) return false;
            var owner=Owner(p);
            return Connected(owner);
        }

        /// <summary>选取对局部场值贡献最大的水核，以便随体追踪镀膜。</summary>
        public WaterDroplet Owner(Vector2 p)
        {
            WaterDroplet owner=null;
            float strongest=0;
            foreach (var d in Drops)
            {
                float weight=d.Radius*d.Radius/Mathf.Max((p-d.Center).sqrMagnitude,.0001f);
                if (weight>strongest) { strongest=weight; owner=d; }
            }
            return owner;
        }

        private bool Connected(WaterDroplet owner)
        {
            foreach (var d in Drops)
            {
                if (d==owner) continue;
                // 沿两核中心连线极小化 r1²/x²+r2²/(L-x)²。
                float sum=Mathf.Pow(owner.Radius,2f/3f)+Mathf.Pow(d.Radius,2f/3f);
                if ((owner.Center-d.Center).sqrMagnitude<=sum*sum*sum) return true;
            }
            return false;
        }

        private void Bounds(out Vector2 low,out Vector2 high,out float smallest)
        {
            low=high=Drops[0].Center;
            float squares=0; smallest=float.MaxValue;
            foreach (var d in Drops)
            {
                low=Vector2.Min(low,d.Center); high=Vector2.Max(high,d.Center);
                squares+=d.Radius*d.Radius; smallest=Mathf.Min(smallest,d.Radius);
            }
            Vector2 pad=Vector2.one*(Mathf.Sqrt(squares)+.02f);
            low-=pad; high+=pad;
        }

        private static bool Slab(float p,float d,float lo,float hi,ref float a,ref float b)
        {
            if (Mathf.Abs(d)<1e-8f) return p>=lo && p<=hi;
            float x=(lo-p)/d, y=(hi-p)/d;
            a=Mathf.Max(a,Mathf.Min(x,y)); b=Mathf.Min(b,Mathf.Max(x,y));
            return a<=b;
        }

        /// <summary>先裁剪到液体包围盒，再搜索符号变化并二分精化入射或出射点。</summary>
        public bool Intersect(Vector2 p,Vector2 d,float limit,out float t,out Vector2 outward)
        {
            t=0; outward=default;
            if (Drops.Count==0) return false;
            Bounds(out var lo,out var hi,out float radius);
            float a=.0001f,b=limit;
            if (!Slab(p.x,d.x,lo.x,hi.x,ref a,ref b) || !Slab(p.y,d.y,lo.y,hi.y,ref a,ref b)) return false;
            bool inside=Field(p+d*a)>=1;
            float step=Mathf.Clamp(radius*.12f,.015f,.12f);
            while (a<b)
            {
                float next=Mathf.Min(b,a+step);
                if ((Field(p+d*next)>=1)!=inside)
                {
                    b=next;
                    for (int i=0;i<16;i++)
                    {
                        float mid=(a+b)*.5f;
                        if ((Field(p+d*mid)>=1)==inside) a=mid; else b=mid;
                    }
                    t=(a+b)*.5f; outward=-Gradient(p+d*t).normalized;
                    return true;
                }
                a=next;
            }
            return false;
        }

        /// <summary>Marching Squares 按共享网格边编号拼接闭环；鞍点用中心场值判连通。</summary>
        public List<List<Vector2>> Contours()
        {
            var loops=new List<List<Vector2>>();
            if (Drops.Count==0) return loops;
            Bounds(out var lo,out var hi,out float radius);
            float spacing=Mathf.Max(.05f,radius*.19f, (hi-lo).magnitude/240);
            int nx=Mathf.CeilToInt((hi.x-lo.x)/spacing)+1, ny=Mathf.CeilToInt((hi.y-lo.y)/spacing)+1;
            var values=new float[nx*ny];
            Vector2 Point(int id)=>lo+new Vector2(id%nx,id/nx)*spacing;
            for (int i=0;i<values.Length;i++) values[i]=Field(Point(i))-1;
            var positions=new Dictionary<int,Vector2>();
            var links=new Dictionary<int,List<int>>();
            var crossed=new int[4];
            void Connect(int a,int b)
            {
                links[a].Add(b); links[b].Add(a);
            }
            for (int y=0;y<ny-1;y++) for (int x=0;x<nx-1;x++)
            {
                int k=y*nx+x, count=0;
                void Side(int a,int b,int id)
                {
                    if ((values[a]>=0)==(values[b]>=0)) return;
                    crossed[count++]=id;
                    if (positions.ContainsKey(id)) return;
                    positions[id]=Project(Vector2.Lerp(Point(a),Point(b),values[a]/(values[a]-values[b])));
                    links[id]=new List<int>(2);
                }
                Side(k,k+1,2*k); Side(k+1,k+1+nx,2*(k+1)+1);
                Side(k+nx,k+nx+1,2*(k+nx)); Side(k,k+nx,2*k+1);
                if (count==2) Connect(crossed[0],crossed[1]);
                if (count==4)
                {
                    bool pair=(Field(Point(k)+Vector2.one*(spacing*.5f))>=1)==(values[k]>=0);
                    Connect(crossed[0],crossed[pair?1:3]); Connect(crossed[2],crossed[pair?3:1]);
                }
            }
            var visited=new HashSet<int>();
            foreach (int seed in links.Keys)
            {
                if (visited.Contains(seed)) continue;
                var loop=new List<Vector2>();
                int previous=-1, current=seed;
                while (visited.Add(current))
                {
                    loop.Add(positions[current]);
                    var pair=links[current];
                    if (pair.Count!=2) break;
                    int next=pair[0]==previous?pair[1]:pair[0];
                    previous=current; current=next;
                }
                if (current==seed && loop.Count>=3) loops.Add(loop);
            }
            return loops;
        }
    }
}
