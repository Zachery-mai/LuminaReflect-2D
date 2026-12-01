// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lumina.RenderingVFX
{
    /// <summary>世界空间线段、箭头和圆弧的绘图与回收。</summary>
    internal static class VisualGeometry
    {
        internal static Transform Child(Transform parent,string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }
        internal static LineRenderer Line(Transform parent,string name,Material ink,string layer,int order = 0)
        {
            var line = Child(parent,name).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = ink;
            line.useWorldSpace = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingLayerName = layer;
            line.sortingOrder = order;
            return line;
        }
        internal static Vector2 Unit(float angle)
        {
            float r = angle*Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(r),Mathf.Sin(r));
        }
        internal static float Angle(Vector2 v) => Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg;
        internal static void Arc(LineRenderer l,Vector2 center,float radius,float start,float sweep,int divisions)
        {
            l.positionCount = divisions+1;
            for (int i=0;i<=divisions;i++) l.SetPosition(i,center+radius*Unit(start+sweep*i/divisions));
        }
    }

    /// <summary>顺序租用折线，未使用的尾部关闭渲染；用于约束和图形学标注。</summary>
    internal sealed class StrokePool
    {
        private readonly List<LineRenderer> strokes = new List<LineRenderer>();
        private readonly Transform parent;
        private readonly Material material;
        private readonly string layer;
        private int used;
        internal StrokePool(Transform parent,Material material,string layer)
        { this.parent=parent; this.material=material; this.layer=layer; }
        internal void Begin() => used=0;
        internal LineRenderer Take(Color color,float width)
        {
            if (used==strokes.Count) strokes.Add(VisualGeometry.Line(parent,"Stroke",material,layer));
            var line=strokes[used++];
            line.enabled=true;
            line.loop=false;
            line.startColor=line.endColor=color;
            line.widthMultiplier=width;
            return line;
        }
        internal void Segment(Vector2 a,Vector2 b,Color color,float width)
        {
            var l=Take(color,width);
            l.positionCount=2;
            l.SetPosition(0,a);
            l.SetPosition(1,b);
        }
        internal void Dashes(Vector2 a,Vector2 b,Color color,float width=.018f)
        {
            int n=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a,b)/.24f),1,256);
            for (int i=0;i<n;i++)
                Segment(Vector2.Lerp(a,b,(float)i/n),Vector2.Lerp(a,b,(i+.56f)/n),color,width);
        }
        internal void End()
        { for (int i=used;i<strokes.Count;i++) strokes[i].enabled=false; }
    }
}
