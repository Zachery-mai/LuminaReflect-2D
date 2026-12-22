// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using UnityEngine;

namespace Lumina.GameplayLogic.KineticCity
{
    /// <summary>世界空间拾取、轨道平移与角度环。界面遮挡通过委托注入。</summary>
    public sealed class KineticCityInput
    {
        private readonly InputAdapter adapter = new InputAdapter();
        public Func<Vector2,bool> PointerBlocked;
        public Action ResetRequested, OverlayRequested;
        public KineticDevice Selected { get; private set; }
        public int Moves { get; private set; }
        private bool dragging, rotating, changed;
        private Vector2 offset;
        private float startAngle, pointerAngle;
        private KineticWorld world;
        public const float RingRadius = .83f;
        public bool CanEdit(KineticDevice d) => d != null && (d.Adjustable ||
            (world.Sandbox && !(d is OpticalPlate) && !(d is KineticReceiver)));

        public void Bind(KineticWorld value)
        {
            world=value; Moves=0; Select(world.Devices.Find(d=>d.Adjustable));
        }
        public void Select(KineticDevice device)
        { Selected = device; dragging = rotating = changed = false; }

        public void Nudge(float degrees)
        {
            if (!CanEdit(Selected)) return;
            Selected.Angle = Mathf.Repeat(Selected.Angle+degrees+180,360)-180;
            Moves++; world.Preview();
        }

        private KineticDevice Pick(Vector2 p)
        {
            KineticDevice nearest=null;
            float best=.58f;
            foreach (var d in world.Devices)
            {
                if (!CanEdit(d)) continue;
                float dist=Vector2.Distance(p,d.Position);
                foreach (var f in d.Faces)
                {
                    var vertices=f.GetWorldConvexPolygon();
                    for (int i=0;i<vertices.Length;i++)
                    {
                        Vector2 a=vertices[i], edge=vertices[(i+1)%vertices.Length]-a;
                        float u=Mathf.Clamp01(Vector2.Dot(p-a,edge)/Mathf.Max(.00001f,edge.sqrMagnitude));
                        dist=Mathf.Min(dist,Vector2.Distance(p,a+edge*u));
                    }
                }
                if (dist<best) { best=dist; nearest=d; }
            }
            return nearest;
        }
        private static float Angle(Vector2 v) => Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg;

        /// <summary>键盘命令与指针采样独立于固定步进；一次完整拖转只计一步。</summary>
        public void Poll(Camera camera,bool locked)
        {
            var f=adapter.ReadFrame();
            if (f.Tab) OverlayRequested?.Invoke();
            if (f.R) { ResetRequested?.Invoke(); return; }
            if (locked) { dragging=rotating=false; return; }
            float increment=f.Shift ? .5f : 5f;
            if (f.Q || f.LeftArrow) Nudge(-increment);
            if (f.E || f.RightArrow) Nudge(increment);
            if (!f.HasMouse) return;
            if (f.LeftUp || f.RightUp)
            {
                if (changed) Moves++;
                dragging=rotating=changed=false;
            }
            if (PointerBlocked != null && PointerBlocked(f.MousePosition)) return;
            Vector2 p=camera.ScreenToWorldPoint(f.MousePosition);
            if (f.Scroll!=0) Nudge(Mathf.Sign(f.Scroll)*increment);
            if (f.LeftDown || f.RightDown)
            {
                bool ring=Selected!=null && Mathf.Abs(Vector2.Distance(p,Selected.Position)-RingRadius)<.14f;
                if (!ring) Select(Pick(p));
                if (Selected==null) return;
                rotating=ring || f.RightDown; dragging=!rotating;
                startAngle=Selected.Angle; pointerAngle=Angle(p-Selected.Position); offset=Selected.Position-p;
            }
            if (Selected==null || (!f.LeftHeld && !f.RightHeld)) return;
            if (rotating)
            {
                float delta=Mathf.DeltaAngle(pointerAngle,Angle(p-Selected.Position));
                float angle=startAngle+Mathf.Round(delta/increment)*increment;
                if (angle==Selected.Angle) return;
                Selected.Angle=angle;
            }
            else if (dragging)
            {
                Vector2 dest=p+offset;
                dest=world.Sandbox ? new Vector2(Mathf.Clamp(dest.x,-7.7f,7.7f),Mathf.Clamp(dest.y,-3.5f,3.5f)) :
                    new Vector2(Mathf.Clamp(dest.x,Selected.Home.x-.75f,Selected.Home.x+.75f),Selected.Home.y);
                if (dest==Selected.Position) return;
                Selected.Position=dest;
            }
            else return;
            changed=true; world.Preview();
        }
    }
}