// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using Lumina.GameplayLogic.FluidCraft;
using Lumina.OpticsCore;
using Lumina.OpticsCore.FluidCraft;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lumina.RenderingVFX.FluidCraft
{
    /// <summary>用两个可复用的顶点色网格绘制透明介质与加法光路，无外部纹理。</summary>
    public sealed class FluidGlassRenderer : MonoBehaviour
    {
        private sealed class Batch
        {
            internal readonly Mesh Mesh;
            internal readonly Material Material;
            internal readonly GameObject Node;
            private readonly List<Vector3> verts=new List<Vector3>();
            private readonly List<Vector2> uv=new List<Vector2>();
            private readonly List<Color32> colors=new List<Color32>();
            private readonly List<int> indices=new List<int>();
            internal Batch(Transform parent,string name,Shader shader,int order)
            {
                var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
                Node=go;
                go.transform.SetParent(parent,false);
                Mesh=new Mesh { name=name,indexFormat=IndexFormat.UInt32 }; Mesh.MarkDynamic();
                Material=new Material(shader) { name=name };
                if (Material.HasProperty("_Textured")) Material.SetFloat("_Textured",1);
                go.GetComponent<MeshFilter>().sharedMesh=Mesh;
                var renderer=go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=Material; renderer.sortingOrder=order;
            }
            internal int Vertex(Vector3 p,Color c)
            {
                int index=verts.Count; verts.Add(p); colors.Add(c); uv.Add(new Vector2(p.x,.5f)); return index;
            }
            internal void Tri(int a,int b,int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
            internal void Quad(int a,int b,int c,int d) { Tri(a,b,c); Tri(a,c,d); }
            internal void Begin() { verts.Clear(); uv.Clear(); colors.Clear(); indices.Clear(); }
            internal void Upload()
            {
                Mesh.Clear(); Mesh.SetVertices(verts); Mesh.SetColors(colors); Mesh.SetUVs(0,uv);
                Mesh.SetTriangles(indices,0);
            }
            internal void Line(Vector3 a,Vector3 b,float width,Color c)
            {
                Vector2 n=CraftGeometry.Left(((Vector2)(b-a)).normalized)*(width*.5f);
                Vector3 side=n;
                int k=Vertex(a-side,c); Vertex(a+side,c); Vertex(b+side,c); Vertex(b-side,c);
                Quad(k,k+1,k+2,k+3);
            }
            internal void Ring(Vector3 p,float radius,float width,Color c,int steps=28)
            {
                Vector3 a=p+Vector3.right*radius;
                for(int j=1;j<=steps;j++)
                {
                    float angle=j*(2*Mathf.PI/steps);
                    Vector3 b=p+new Vector3(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                    Line(a,b,width,c); a=b;
                }
            }
        }

        private Batch glass,glow,ghost;
        private FluidWorkbench previous;
        private int revision=-1,previewVersion=-1;
        private bool showMath;
        private static readonly Color Aqua=new Color(.34f,.90f,.97f,.75f);
        private static readonly Color Silver=new Color(.89f,.94f,1,.98f);
        private static readonly Color Amber=new Color(1,.61f,.15f,.94f);
        private static readonly Color Leak=new Color(1,.18f,.10f,.88f);
        private readonly Dictionary<int,float[]> heights=new Dictionary<int,float[]>();

        private void Awake()
        {
            var sprite=Shader.Find("Sprites/Default");
            var beam=Shader.Find("Lumina/LaserBeam2D");
            glass=new Batch(transform,"玻璃与凝露",sprite,21);
            glow=new Batch(transform,"光路与法线",beam && beam.isSupported ? beam : sprite,22);
        }

        /// <summary>将独立参考画板的真实光纤中心线、滴核、雾区及镀银笔迹绘制到画布平面。</summary>
        public void ShowHint(FluidWorkbench reference)
        {
            if(reference==null)
            {
                if(ghost!=null) ghost.Node.SetActive(false);
                return;
            }
            if(ghost==null) ghost=new Batch(transform,"画布幽灵提示",glow.Material.shader,23);
            ghost.Begin();
            void Dash(Vector2 a,Vector2 b,Color color)
            {
                var halo=color; halo.a=.18f;
                ghost.Line(a,b,.115f,halo); ghost.Line(a,b,.045f,color);
            }
            // 跨控制点累积弧长，使长短不一的采样段仍保持连续、等距的虚线节奏。
            void Path(IReadOnlyList<Vector2> points,Color color)
            {
                float left=.22f; bool on=true;
                for(int i=1;i<points.Count;i++)
                {
                    Vector2 a=points[i-1],delta=points[i]-a;
                    float length=delta.magnitude;
                    for(float at=0;at<length;)
                    {
                        float end=Mathf.Min(length,at+left);
                        if(on) Dash(a+delta*(at/length),a+delta*(end/length),color);
                        left-=end-at; at=end;
                        if(left<.0001f) { on=!on; left=on?.22f:.12f; }
                    }
                }
            }
            void Ring(Vector2 p,float radius,Color color)
            {
                int count=Mathf.Max(16,Mathf.CeilToInt(radius*24));
                Vector2 Rim(float i)
                {
                    float a=i*2*Mathf.PI/count;
                    return p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;
                }
                for(int j=0;j<count;j++) Dash(Rim(j),Rim(j+.72f),color);
                Dash(p-Vector2.right*.09f,p+Vector2.right*.09f,color);
                Dash(p-Vector2.up*.09f,p+Vector2.up*.09f,color);
            }
            foreach(var fiber in reference.World.Fibers) Path(fiber.Center,new Color(.32f,.94f,.82f,.64f));
            foreach(var stroke in reference.Strokes)
            {
                if(stroke.Tool==CraftTool.Water) Ring(stroke.Points[0],stroke.Radius,new Color(.32f,.66f,1,.62f));
                if(stroke.Tool==CraftTool.Silver) Path(stroke.Points,new Color(1,.78f,.35f,.85f));
            }
            foreach(var fog in reference.World.Fog) Ring(fog.Center,fog.Radius,new Color(.84f,.52f,1,.65f));
            ghost.Upload(); ghost.Node.SetActive(true);
        }

        public void Paint(FluidWorkbench b,FluidBrush brush,bool overlay)
        {
            if (previous==b && revision==b.Revision && previewVersion==brush.PreviewVersion && showMath==overlay) return;
            previous=b; revision=b.Revision; previewVersion=brush.PreviewVersion; showMath=overlay;
            glass.Begin(); glow.Begin(); heights.Clear();
            var w=b.World;
            foreach (var f in w.Fog) Fog(f);
            if (overlay && w.Fog.Count>0)
                for (int i=-14;i<=14;i++) for (int j=-8;j<=8;j++)
                {
                    var p=new Vector2(i*.5f,j*.5f);
                    MirageFog.Sample(w.Fog,p,out var g);
                    if (g.sqrMagnitude>.001f) Arrow(p,g*.55f,Aqua);
                }
            for(int i=0;i<w.Fibers.Count;i++) Tube(w,i,overlay);
            Water(w,overlay);
            foreach (var barrier in w.Barriers)
            {
                var color=barrier.Gate ? (w.GateOpen ? Aqua : Amber) : new Color(.95f,.28f,.37f,.78f);
                Disc(barrier.Center,barrier.Radius,color,.18f); glass.Ring(barrier.Center,barrier.Radius,.047f,color);
                if (!barrier.Gate || !w.GateOpen)
                {
                    Vector2 v=Vector2.one*(barrier.Radius*.52f);
                    glass.Line(barrier.Center-v,barrier.Center+v,.045f,color);
                    v.x=-v.x; glass.Line(barrier.Center-v,barrier.Center+v,.045f,color);
                }
            }
            foreach (var t in w.Receivers)
            {
                Color c=t.Color.ToUnityColor();
                Disc(t.Center,t.Radius,c,t.Lit?.8f:.18f);
                glass.Ring(t.Center,t.Radius,.045f,t.Switch?Amber:c);
                glass.Ring(t.Center,t.Radius+.065f,.018f,t.Lit?Color.white:c);
            }
            foreach (var s in w.Sources)
            {
                var c=s.Color.ToUnityColor(); Disc(s.Position,.16f,c,1);
                glass.Ring(s.Position,.24f,.03f,c);
                Arrow(s.Position,s.Direction*.44f,c);
            }
            foreach(var seg in w.Beams) Beam(w,seg,overlay);
            if (brush.Preview.Count>0)
            {
                var points=brush.Preview;
                for(int i=1;i<points.Count;i++) glow.Line(points[i-1],points[i],.045f,Silver);
                glow.Ring(points[points.Count-1],brush.Radius,.028f,brush.Tool==CraftTool.Eraser?Leak:Aqua);
            }
            glass.Upload(); glow.Upload();
        }

        private void Disc(Vector2 p,float r,Color c,float alpha)
        {
            c.a=alpha; int center=glass.Vertex(p,c), prev=0;
            for(int j=0;j<=32;j++)
            {
                float a=2*Mathf.PI*j/32;
                int id=glass.Vertex(p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,c);
                if(j>0) glass.Tri(center,prev,id);
                prev=id;
            }
        }

        private void Fog(MirageFog f)
        {
            const int sides=40,rings=10;
            for(int k=0;k<=rings;k++)
            {
                float u=(float)k/rings;
                var c=new Color(.38f+.20f*u,.42f,.94f,.38f*Mathf.Pow(1-u*u,2));
                for(int j=0;j<=sides;j++)
                {
                    float a=j*2*Mathf.PI/sides;
                    int id=glass.Vertex(f.Center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*f.Radius*u,c);
                    if(k>0 && j>0) glass.Quad(id-sides-2,id-sides-1,id,id-1);
                }
            }
        }

        /// <summary>挤出环形截面；按距早先管线的距离施加余弦形拱高，交叉处保持独立层次。</summary>
        private void Tube(FluidOptics w,int index,bool overlay)
        {
            var f=w.Fibers[index];
            const int sides=12;
            var z=new float[f.Center.Count]; heights[f.Id]=z;
            for(int i=0;i<f.Center.Count;i++)
            {
                Vector2 p=f.Center[i], side=CraftGeometry.Left(f.Tangent[i]);
                for(int k=0;k<index;k++)
                {
                    var under=w.Fibers[k]; var earlier=heights[under.Id];
                    float reach=1.2f+f.Radius+under.Radius;
                    for(int j=1;j<under.Center.Count;j++)
                    {
                        float u=Vector2.Distance(p,CraftGeometry.Closest(p,under.Center[j-1],under.Center[j]))/reach;
                        if(u<1) z[i]=Mathf.Min(z[i],(.5f+.5f*Mathf.Cos(Mathf.PI*u))*
                            (earlier[j]-f.Radius-under.Radius-.12f));
                    }
                }
                int start=0;
                for(int j=0;j<=sides;j++)
                {
                    float a=2*Mathf.PI*j/sides, co=Mathf.Cos(a), si=Mathf.Sin(a);
                    Vector2 xy=p+side*(co*f.Radius);
                    var c=new Color(.18f+.64f*Mathf.Pow(Mathf.Abs(co),5),.70f+.22f*co,.98f,
                        .12f+.37f*Mathf.Pow(Mathf.Abs(co),4)+.11f*Mathf.Max(0,-si));
                    int id=glass.Vertex(new Vector3(xy.x,xy.y,z[i]+si*f.Radius),c);
                    if(j==0) start=id;
                    if(i>0 && j>0) glass.Quad(id-sides-2,id-sides-1,id,id-1);
                }
                // 端盖复用环上顶点，避免在环间插入顶点破坏挤出索引。
                if(i==0 || i==f.Center.Count-1)
                    for(int j=1;j<sides-1;j++) glass.Tri(start,start+j,start+j+1);
                if(overlay && i%6==0)
                {
                    var center=new Vector3(p.x,p.y,z[i]);
                    Arrow(center,side*(f.Radius+.22f),Aqua);
                    Arrow(center,-side*(f.Radius+.22f),Aqua);
                }
            }
            // 环间几何完成后再追加涂层弧，不打断环索引。
            for(int i=1;i<f.Center.Count;i++)
            {
                void Rim(Vector2 a,Vector2 b)
                {
                    if(w.IsSilver((a+b)*.5f,f))
                        glass.Line(new Vector3(a.x,a.y,z[i-1]),new Vector3(b.x,b.y,z[i]),.09f,Silver);
                }
                Rim(f.LeftWall[i-1],f.LeftWall[i]); Rim(f.RightWall[i-1],f.RightWall[i]);
            }
        }

        /// <summary>把等值面内的网格三角形裁剪到实测水面，顶面高度随场值连续变化。</summary>
        private void Water(FluidOptics w,bool overlay)
        {
            var field=w.Water;
            var loops=field.Contours();
            if(loops.Count==0)return;
            Vector2 lo=loops[0][0],hi=lo;
            foreach(var loop in loops) foreach(var p in loop) { lo=Vector2.Min(lo,p); hi=Vector2.Max(hi,p); }
            float h=Mathf.Max(.11f,(hi-lo).magnitude/110);
            lo-=Vector2.one*h; hi+=Vector2.one*h;
            int nx=Mathf.CeilToInt((hi.x-lo.x)/h)+1,ny=Mathf.CeilToInt((hi.y-lo.y)/h)+1;
            var values=new float[nx*ny];
            Vector2 Pos(int id)=>lo+new Vector2(id%nx,id/nx)*h;
            for(int i=0;i<values.Length;i++)values[i]=field.Field(Pos(i));
            int Vertex(Vector2 p,float v)
            {
                float depth=Mathf.Sqrt(Mathf.Max(0,1-1/Mathf.Max(v,1)));
                Vector2 n=-field.Gradient(p).normalized;
                float glint=Mathf.Pow(Mathf.Clamp01(Vector2.Dot(n,new Vector2(-.6f,.8f))),8);
                return glass.Vertex(new Vector3(p.x,p.y,-depth*.56f),
                    new Color(.19f+.62f*glint,.68f+.24f*glint,.97f,.21f+.26f*(1-depth)+.13f*glint));
            }
            var clipped=new int[4];
            void Face(int a,int b,int c)
            {
                if(values[a]<1 && values[b]<1 && values[c]<1)return;
                int count=0;
                void Side(int i,int j)
                {
                    if(values[i]>=1) clipped[count++]=Vertex(Pos(i),values[i]);
                    if((values[i]>=1)==(values[j]>=1))return;
                    float t=(1-values[i])/(values[j]-values[i]);
                    clipped[count++]=Vertex(field.Project(Vector2.Lerp(Pos(i),Pos(j),t)),1);
                }
                Side(a,b);Side(b,c);Side(c,a);
                for(int i=2;i<count;i++)glass.Tri(clipped[0],clipped[i-1],clipped[i]);
            }
            for(int y=0;y<ny-1;y++)for(int x=0;x<nx-1;x++)
            {
                int id=y*nx+x;
                Face(id,id+1,id+1+nx); Face(id,id+1+nx,id+nx);
            }
            foreach(var loop in loops)
                for(int i=0;i<loop.Count;i++)
                {
                    Vector2 p=loop[i],q=loop[(i+1)%loop.Count];
                    bool silver=w.IsSilver((p+q)*.5f);
                    glass.Line(p,q,silver?.09f:.026f,silver?Silver:Aqua);
                    if(overlay && i%5==0) Arrow(p,-field.Gradient(p).normalized*.38f,Aqua);
                }
        }

        private float Elevation(QuartzFiber f,Vector2 p)
        {
            if(f==null)return -.035f;
            var z=heights[f.Id];
            float best=float.MaxValue, level=0;
            for(int i=0;i<z.Length;i++)
            {
                float d=(p-f.Center[i]).sqrMagnitude;
                if(d<best){ best=d; level=z[i]; }
            }
            return level-.045f;
        }

        private void Beam(FluidOptics w,CraftBeam s,bool overlay)
        {
            var f=s.FiberId<0 ? null : w.Fibers.Find(item=>item.Id==s.FiberId);
            Vector3 a=s.A,b=s.B;
            a.z=Elevation(f,s.A); b.z=Elevation(f,s.B);
            Color c=s.Color.ToUnityColor();
            if((s.Path & LightPath.CriticalLeak)!=0)c=Color.Lerp(c,Amber,.32f);
            float power=Mathf.Sqrt(s.Energy);
            int steps=f!=null && w.Fibers.IndexOf(f)>0 ? Mathf.Max(1,Mathf.CeilToInt((s.B-s.A).magnitude/.15f)) : 1;
            for(int i=1;i<=steps;i++)
            {
                Vector3 next=Vector3.Lerp(a,b,1f/(steps-i+1));
                next.z=Elevation(f,next);
                glow.Line(a,next,.085f*power,new Color(c.r,c.g,c.b,.32f));
                glow.Line(a,next,.033f*power,c);
                glow.Line(a,next,.010f,Color.Lerp(c,Color.white,.7f));
                a=next;
            }
            if(s.IsCriticalLeak) { glow.Ring(b,.16f,.055f,Amber); glow.Ring(b,.23f,.022f,Leak); }
            if(s.IsTIR) glow.Ring(b,.06f,.019f,Color.Lerp(c,Color.white,.65f));
            if(overlay && (s.IsTIR || s.IsCriticalLeak))
            {
                bool nearCritical=s.IsTIR && s.Angle-QuartzFiber.CriticalAngle<6;
                if(nearCritical)glow.Ring(b,.15f,.029f,Amber);
                Arrow(b,s.Normal*.48f,s.IsCriticalLeak?Leak:(nearCritical?Amber:Aqua));
            }
        }

        private void Arrow(Vector3 p,Vector2 v,Color c)
        {
            Vector3 tip=p+(Vector3)v,n=CraftGeometry.Left(v)*.19f;
            glow.Line(p,tip,.024f,c);
            glow.Line(tip,tip-(Vector3)v*.3f+n,.018f,c); glow.Line(tip,tip-(Vector3)v*.3f-n,.018f,c);
        }

        private void OnDestroy()
        {
            void Release(Object o)
            {
                if (!o) return;
                if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
            }
            if(glass!=null) { Release(glass.Mesh);Release(glass.Material); }
            if(glow!=null) { Release(glow.Mesh);Release(glow.Material); }
            if(ghost!=null) { Release(ghost.Mesh);Release(ghost.Material); }
        }
    }
}
