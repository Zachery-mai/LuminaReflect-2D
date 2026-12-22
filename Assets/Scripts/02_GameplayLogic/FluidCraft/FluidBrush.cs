// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using System.Collections.Generic;
using Lumina.OpticsCore.FluidCraft;
using UnityEngine;

namespace Lumina.GameplayLogic.FluidCraft
{
    /// <summary>把输入适配器采样转换成一笔事务；界面命中通过外部委托注入。</summary>
    public sealed class FluidBrush
    {
        private readonly InputAdapter input=new InputAdapter();
        private readonly List<Vector2> points=new List<Vector2>();
        public IReadOnlyList<Vector2> Preview=>points;
        public CraftTool Tool { get; private set; }
        public float Radius { get; private set; }=FluidWorkbench.DefaultRadius(CraftTool.Quartz);
        public int PreviewVersion { get; private set; }
        public float ReservedInk => points.Count==0 || Tool==CraftTool.Eraser ? 0 : (.4f+length)*(.55f+Radius);
        private float length;
        private CraftSource dragging;

        public void Select(CraftTool tool) { Cancel(); Tool=tool; Radius=FluidWorkbench.DefaultRadius(tool); }
        public void Resize(float change) { Cancel(); Radius=Mathf.Clamp(Radius+change,.1f,3.5f); }
        public void Cancel() { points.Clear(); length=0; dragging=null; PreviewVersion++; }

        /// <summary>相机射线与 z=0 平面求交，同一手势适配正交和微距透视两种视角。</summary>
        public void Poll(FluidWorkbench b,Camera camera,Func<Vector2,bool> overUI,Action reset,Action overlay)
        {
            Handle(input.ReadFrame(),b,camera,overUI,reset,overlay);
        }

        /// <summary>处理一次输入边沿；绘制预览与整笔提交共用同一屏幕坐标。</summary>
        public void Handle(OpticalInputFrame f,FluidWorkbench b,Camera camera,Func<Vector2,bool> overUI,Action reset,Action overlay)
        {
            if (f.R) { Cancel(); reset(); return; }
            if (f.Tab) overlay();
            if (f.Undo || f.Redo) { Cancel(); if (f.Undo) b.Undo(); else b.Redo(); }
            if (!f.HasMouse) { if (points.Count>0 || dragging!=null) Cancel(); return; }
            if (overUI!=null && overUI(f.MousePosition))
            { if (dragging!=null || points.Count>0) Finish(b); return; }
            if (Mathf.Abs(f.Scroll)>.001f && !f.LeftHeld) Resize(Mathf.Sign(f.Scroll)*.05f);
            var ray=camera.ScreenPointToRay(f.MousePosition);
            if (Mathf.Abs(ray.direction.z)<.0001f) return;
            Vector2 p=ray.GetPoint(-ray.origin.z/ray.direction.z);
            if (Mathf.Abs(p.x)>7.9f || Mathf.Abs(p.y)>4.5f)
            { if (points.Count>0 || dragging!=null) Finish(b); return; }
            if (f.LeftDown)
            {
                Cancel();
                if (b.Sandbox) dragging=b.World.Sources.Find(s=>(s.Position-p).sqrMagnitude<.16f);
                if (dragging==null && (Tool==CraftTool.Eraser || b.Sandbox || (.4f*(.55f+Radius)<=b.Budget-b.Spent)))
                { points.Add(p); PreviewVersion++; }
            }
            if (f.LeftHeld || f.LeftUp)
            {
                if (dragging!=null) { dragging.Position=p; b.Invalidate(); }
                else if (points.Count>0)
                {
                    Vector2 prev=points[points.Count-1],v=p-prev;
                    float available=b.Sandbox || Tool==CraftTool.Eraser ? float.PositiveInfinity :
                        Mathf.Max(0,(b.Budget-b.Spent)/(.55f+Radius)-.4f-length);
                    float step=Mathf.Min(v.magnitude,available);
                    if (step>=(f.LeftUp?.035f:.10f))
                    { points.Add(prev+v.normalized*step); length+=step; PreviewVersion++; }
                }
            }
            if (f.LeftUp) Finish(b);
        }

        private void Finish(FluidWorkbench b)
        {
            if (points.Count>0) b.Draw(Tool,points,Radius);
            Cancel();
        }
    }
}
