// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic.Sanctuary3D;
using Lumina.OpticsCore.Sanctuary3D;
using UnityEngine;
using UnityEngine.UI;

namespace Lumina.LevelsUI.Sanctuary3D
{
    /// <summary>用单个 uGUI 网格绘制等比例 XZ 投影，射线裁至地图边界。</summary>
    public sealed class SanctuaryMap : MaskableGraphic
    {
        public SanctuarySimulation World;
        private Vector2 center;
        private float scale;
        private Rect bounds;
        public static Rect Extent(TempleLayout3D layout)
        {
            Rect r=layout.Floors[0].XZ;
            foreach(var f in layout.Floors) { r.min=Vector2.Min(r.min,f.XZ.min); r.max=Vector2.Max(r.max,f.XZ.max); }
            return Rect.MinMaxRect(r.xMin-1,r.yMin-1,r.xMax+1,r.yMax+1);
        }
        private Vector2 Project(Vector3 p) => rectTransform.rect.center+(new Vector2(p.x,p.z)-center)*scale;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if(World==null) return;
            var l=World.Layout; bounds=rectTransform.rect; Rect extent=Extent(l);
            center=extent.center; scale=Mathf.Min(bounds.width/extent.width,bounds.height/extent.height);
            foreach(var f in l.Floors)
            {
                var r=f.XZ; var a=Project(new Vector3(r.xMin,0,r.yMin)); var b=Project(new Vector3(r.xMax,0,r.yMax));
                Quad(vh,a,new Vector2(a.x,b.y),b,new Vector2(b.x,a.y),
                    Color.Lerp(new Color(.16f,.22f,.3f),new Color(.32f,.4f,.5f),Mathf.Clamp01(f.NorthY/4)));
            }
            if(l.Span!=null) foreach(var interval in l.Span.Intervals)
                Line(vh,Project(Vector3.Lerp(l.Span.Start,l.Span.End,interval.x)),Project(Vector3.Lerp(l.Span.Start,l.Span.End,interval.y)),
                    CrystalSpan.Width*scale,new Color(.15f,.58f,.68f));
            foreach(var s in World.Trace.Segments)
                Line(vh,Project(s.Start),Project(s.End),2,s.IsPerspectiveBridge?RuntimeUIBuilder.Gold:RuntimeUIBuilder.Cyan);
            foreach(var b in l.Sources) Dot(vh,Project(b.Origin),4,RuntimeUIBuilder.Gold);
            foreach(var s in l.Surfaces)
                if(s.Kind==Response3D.Wall) Line(vh,Project(s.Center-Vector3.forward*s.Half.z),Project(s.Center+Vector3.forward*s.Half.z),
                    Mathf.Max(3,s.Half.x*2*scale),RuntimeUIBuilder.Muted);
            for(int i=0;i<l.Receivers.Count;i++) Dot(vh,Project(l.Receivers[i].Center),5,
                Color.Lerp(RuntimeUIBuilder.Crimson,RuntimeUIBuilder.Emerald,World.Charge[i]/.35f));
            foreach(var t in World.Tripods) Dot(vh,Project(t.Center),4,RuntimeUIBuilder.White);
            if(World.HasPortal) Dot(vh,Project(World.Portal.Origin),5,RuntimeUIBuilder.Violet);
            var p=Project(World.FeetPos); Vector2 fwd=new Vector2(World.Forward.x,World.Forward.z).normalized;
            Vector2 tip=p+fwd*21,side=new Vector2(-fwd.y,fwd.x)*9;
            Quad(vh,p,tip+side,tip-side,p,new Color(.93f,.8f,.44f,.7f)); Dot(vh,p,4,Color.white);
        }
        private void Line(VertexHelper vh,Vector2 a,Vector2 b,float width,Color c)
        {
            // Liang–Barsky 裁剪，避免超长未命中光线越出面板。
            Vector2 d=b-a; float lo=0,hi=1;
            for(int i=0;i<2;i++)
            {
                if(Mathf.Abs(d[i])<1e-6f) { if(a[i]<bounds.min[i] || a[i]>bounds.max[i]) return; continue; }
                float u=(bounds.min[i]-a[i])/d[i], v=(bounds.max[i]-a[i])/d[i];
                lo=Mathf.Max(lo,Mathf.Min(u,v));hi=Mathf.Min(hi,Mathf.Max(u,v));
            }
            if(hi<=lo) return;
            b=a+d*hi;a+=d*lo;
            if(d.sqrMagnitude<1e-6f) { Dot(vh,a,2,c);return; }
            Vector2 n=new Vector2(-d.y,d.x).normalized*width*.5f; Quad(vh,a-n,a+n,b+n,b-n,c);
        }
        private static void Dot(VertexHelper vh,Vector2 p,float r,Color c) =>
            Quad(vh,p+Vector2.left*r,p+Vector2.up*r,p+Vector2.right*r,p+Vector2.down*r,c);
        private static void Quad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
        {
            int k=vh.currentVertCount;
            vh.AddVert(a,tint,Vector2.zero);vh.AddVert(b,tint,Vector2.zero);vh.AddVert(c,tint,Vector2.zero);vh.AddVert(d,tint,Vector2.zero);
            vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);
        }
    }
}
