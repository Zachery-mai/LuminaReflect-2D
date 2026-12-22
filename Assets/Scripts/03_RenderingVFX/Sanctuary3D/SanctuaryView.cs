// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using Lumina.GameplayLogic.Sanctuary3D;
using Lumina.OpticsCore;
using Lumina.OpticsCore.Sanctuary3D;
using UnityEngine;

namespace Lumina.RenderingVFX.Sanctuary3D
{
    /// <summary>将解析世界绘制为黑曜石建筑与双层光柱。切换关卡时复用模型和绘制节点。</summary>
    public sealed class SanctuaryView
    {
        private readonly Transform root;
        private readonly Camera camera;
        private readonly Font font;
        private readonly TempleMeshes meshes=new TempleMeshes();
        private readonly Material stone, glow;
        private readonly bool sortStone, additive;
        private readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();
        private readonly List<MeshRenderer> nodes=new List<MeshRenderer>();
        private readonly List<MeshFilter> filters=new List<MeshFilter>();
        private readonly List<TextMesh> labels=new List<TextMesh>();
        private readonly List<int> staticTransparent=new List<int>();
        private TempleLayout3D built;
        private Transform ghosts;
        private TempleLayout3D ghostLayout;
        private readonly List<Transform> ghostLabels=new List<Transform>();
        private int count, labelCount, staticCount;
        private static readonly Color Basalt=new Color(.17f,.22f,.32f), Slate=new Color(.28f,.35f,.46f),
            Brass=new Color(.91f,.66f,.29f), Ice=new Color(.22f,.86f,.94f), Violet=new Color(.64f,.47f,.95f);
        public SanctuaryView(Transform owner,Camera camera,Font font)
        {
            root=new GameObject("Sanctuary geometry").transform; root.SetParent(owner,false);
            this.camera=camera; this.font=font;
            var solid=Shader.Find("Lumina/Sanctuary3DGeometry");
            var beam=Shader.Find("Lumina/LaserBeam2D");
            sortStone=!solid || !solid.isSupported; additive=beam && beam.isSupported;
            var fallback=Shader.Find("Sprites/Default");
            stone=new Material(sortStone?fallback:solid); glow=new Material(additive?beam:fallback);
            if (additive) { glow.SetVector("_VisibleHalfSize",Vector4.zero); glow.SetFloat("_Textured",1); }
        }
        private void Piece(Mesh mesh,Vector3 pos,Vector3 size,Quaternion rot,Color tint,bool lit=false)
        {
            if (count==nodes.Count)
            {
                var t=new GameObject("Temple surface"); t.transform.SetParent(root,false);
                filters.Add(t.AddComponent<MeshFilter>()); nodes.Add(t.AddComponent<MeshRenderer>());
            }
            var r=nodes[count]; var f=filters[count++];
            r.gameObject.SetActive(true); f.sharedMesh=mesh; r.sharedMaterial=lit?glow:stone;
            r.transform.SetPositionAndRotation(pos,rot); r.transform.localScale=size;
            properties.Clear(); properties.SetColor(lit && additive?"_RendererColor":"_Color",tint); r.SetPropertyBlock(properties);
            r.sortingOrder=(lit || sortStone)?Order(pos):0;
        }
        private int Order(Vector3 p) => 16000-Mathf.Clamp(Mathf.RoundToInt(Vector3.Distance(camera.transform.position,p)*90),0,30000);
        private void Box(Vector3 p,Vector3 size,Color c) => Piece(meshes.Box,p,size,Quaternion.identity,c);
        private void Rod(Vector3 a,Vector3 b,float width,Color color,bool lit=false)
        {
            Vector3 d=b-a;
            if (d.sqrMagnitude<1e-8f) return;
            Piece(meshes.Column,(a+b)*.5f,new Vector3(width,d.magnitude,width),
                Quaternion.FromToRotation(Vector3.up,d.normalized),color,lit);
        }
        private void Hoop(Vector3 p,Quaternion r,float diameter,Color c) => Piece(meshes.Ring,p,Vector3.one*diameter,r,c);
        private void Architecture(TempleLayout3D l)
        {
            foreach(var floor in l.Floors)
            {
                var r=floor.XZ; float z=r.center.y, y=floor.Height(z), rise=floor.NorthY-floor.SouthY;
                var tilt=Quaternion.Euler(-Mathf.Atan2(rise,r.height)*Mathf.Rad2Deg,0,0);
                Vector3 p=new Vector3(r.center.x,y,z),up=tilt*Vector3.up, forward=tilt*Vector3.forward;
                float length=Mathf.Sqrt(r.height*r.height+rise*rise);
                Piece(meshes.Box,p-up*.23f,new Vector3(r.width,.46f,length),tilt,Basalt);
                for(int side=-1;side<=1;side+=2)
                {
                    Vector3 edge=p+Vector3.right*side*(r.width*.5f-.07f);
                    Piece(meshes.Box,edge+up*.012f,new Vector3(.075f,.024f,length),tilt,Brass);
                }
                int stripes=Mathf.FloorToInt(length/(Mathf.Abs(rise)>.1f?.52f:1.6f));
                for(int i=1;i<=stripes;i++)
                    Piece(meshes.Box,p+forward*(length*(i/(stripes+1f)-.5f))+up*.012f,
                        new Vector3(r.width-.18f,.023f,.035f),tilt,Slate);
                if (r.width<3 || r.height<3 || Mathf.Abs(rise)>.1f) continue;
                for(int side=-1;side<=1;side+=2)
                {
                    Vector3 foot=new Vector3(r.center.x+side*(r.width*.5f+.35f),y,r.yMax-.5f);
                    Rod(foot-Vector3.up*2,foot+Vector3.up*3.5f,.52f,Slate);
                    for(int k=0;k<3;k++) Box(foot+Vector3.up*(3.2f+k*.14f),new Vector3(.72f,.08f,.72f),k==1?Brass:Basalt);
                    Piece(meshes.Crystal,foot+Vector3.up*3.94f,new Vector3(.42f,.83f,.42f),Quaternion.identity,Ice);
                }
            }
            foreach(var s in l.Surfaces)
            {
                switch(s.Kind)
                {
                    case Response3D.Wall: Piece(meshes.Box,s.Center,s.Half*2,s.Rotation,Slate); break;
                    case Response3D.Ring: Hoop(s.Center,s.Rotation,1.5f,Brass);
                        Hoop(l.FarRing,Quaternion.FromToRotation(Vector3.forward,l.Output),1.5f,Brass); break;
                    case Response3D.RefractiveMonolith3D:
                        Piece(meshes.Box,s.Center,s.Half*2,s.Rotation,new Color(.24f,.8f,1,.19f),true);
                        for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
                        {
                            Vector3 a=s.Center+Vector3.Scale(s.Half,new Vector3(x,-1,z));
                            Rod(a,a+Vector3.up*s.Half.y*2,.045f,Ice);
                        }
                        break;
                    case Response3D.Mirror: case Response3D.Splitter: case Response3D.Polarizer:
                        Mirror(s,s.Kind==Response3D.Mirror?Ice:Violet); break;
                    case Response3D.Receiver: Hoop(s.Center,s.Rotation,1.15f,Brass); break;
                }
            }
            foreach(var b in l.Sources)
            {
                Rod(b.Origin-b.Direction*.7f,b.Origin,.5f,Basalt);
                Hoop(b.Origin,Quaternion.FromToRotation(Vector3.forward,b.Direction),.56f,Brass);
            }
            if(l.Span!=null)
            {
                var span=l.Span; var along=(span.End-span.Start).normalized;
                var cross=Vector3.Cross(Vector3.up,along);
                // 两岸崖壁止于桥头下方，行走和光路仍由真实支撑区间决定。
                for(int bank=0;bank<2;bank++)
                {
                    Vector3 edge=bank==0?span.Start:span.End, inland=bank==0?-along:along;
                    for(int i=-3;i<=3;i++)
                    {
                        float depth=4.5f+.45f*Mathf.Abs(i%3);
                        Vector3 lip=edge+cross*i*.85f+inland*.46f;
                        Piece(meshes.Column,lip-Vector3.up*(depth*.5f+.25f),new Vector3(.98f,depth,.98f),
                            Quaternion.identity,i%2==0?Basalt:Slate);
                    }
                }
            }
        }
        private void Mirror(Surface3D s,Color tint)
        {
            Hoop(s.Center,s.Rotation,s.Half.x*2,tint);
            Piece(meshes.Column,s.Center,new Vector3(s.Half.x*1.8f,.045f,s.Half.y*1.8f),
                s.Rotation*Quaternion.Euler(90,0,0),new Color(tint.r,tint.g,tint.b,.52f),true);
        }

        /// <summary>仅在第二段提示构建目标虚影，所有节点均为无碰撞的展示几何。</summary>
        public void ShowHint(TempleLayout3D layout,bool visible)
        {
            if(ghosts && ghostLayout!=layout)
            {
                ghosts.gameObject.SetActive(false); Object.Destroy(ghosts.gameObject);
                ghosts=null; ghostLabels.Clear();
            }
            if(visible && !ghosts)
            {
                ghosts=new GameObject("神殿幽灵提示").transform; ghosts.SetParent(root,false);
                ghostLayout=layout;
                foreach(var step in layout.Route)
                    if(step.Action!=TempleAction.Walk) DrawHintStep(layout,step);
            }
            if(ghosts && ghosts.gameObject.activeSelf!=visible) ghosts.gameObject.SetActive(visible);
        }

        private void DrawHintStep(TempleLayout3D layout,TempleStep step)
        {
            var action=step.Action;
            var group=new GameObject(action.ToString()).transform; group.SetParent(ghosts,false);
            Color tint=action==TempleAction.Deploy || action==TempleAction.Polarize ? Violet :
                action==TempleAction.Observe || action==TempleAction.Capture ? Brass : Ice;
            tint.a=.52f;
            void Shape(Mesh mesh,Vector3 position,Quaternion rotation,Vector3 size)
            {
                var go=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(group,false); go.transform.SetPositionAndRotation(position,rotation);
                go.transform.localScale=size; go.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.GetComponent<MeshRenderer>(); renderer.sharedMaterial=glow;
                properties.Clear(); properties.SetColor(additive?"_RendererColor":"_Color",tint);
                renderer.SetPropertyBlock(properties);
            }
            void Line(Vector3 a,Vector3 b,float width)
            {
                Vector3 d=b-a;
                Shape(meshes.Column,(a+b)*.5f,Quaternion.FromToRotation(Vector3.up,d.normalized),
                    new Vector3(width,d.magnitude,width));
            }
            void Arrow(Vector3 origin,Vector3 dir)
            {
                Vector3 end=origin+dir*1.25f,side=Vector3.Cross(dir,Vector3.up);
                if(side.sqrMagnitude<.01f) side=Vector3.right;
                side=side.normalized*.14f;
                Line(origin,end,.055f); Line(end,end-dir*.25f+side,.055f); Line(end,end-dir*.25f-side,.055f);
            }
            Vector3 feet=action==TempleAction.Star ? layout.Spawn : step.Feet;
            Vector3 eye=feet+Vector3.up*1.5f, forward=step.Rotation*Vector3.forward;
            Vector3 caption=eye+Vector3.up*.80f;
            string label;
            if(action!=TempleAction.Polarize)
                Shape(meshes.Ring,feet+Vector3.up*.065f,Quaternion.Euler(90,0,0),Vector3.one*1.1f);
            switch(action)
            {
                case TempleAction.Tripod:
                    Shape(meshes.Ring,eye,step.Rotation,Vector3.one*1.3f);
                    for(int i=0;i<3;i++) Line(eye,feet+Quaternion.Euler(0,120*i,0)*Vector3.forward*.43f,.04f);
                    Arrow(eye,Optics3D.Reflect(step.Incoming,forward)); label="架镜"; break;
                case TempleAction.Observe:
                    Shape(meshes.Ring,eye+forward*.8f,step.Rotation,Vector3.one*.45f);
                    Arrow(eye,forward); label="对齐双环"; break;
                case TempleAction.Capture:
                case TempleAction.Deploy:
                    Vector3 p=eye+forward*.8f,u=step.Rotation*Vector3.right*.55f,v=step.Rotation*Vector3.up*.42f;
                    Line(p-u-v,p+u-v,.045f); Line(p+u-v,p+u+v,.045f);
                    Line(p+u+v,p-u+v,.045f); Line(p-u+v,p-u-v,.045f);
                    label=action==TempleAction.Capture?"拍摄":"展开"; break;
                case TempleAction.Polarize:
                    var dial=new Vector3(layout.Spawn.x,1.55f,layout.BarrierZ);
                    Shape(meshes.Ring,dial,Quaternion.identity,Vector3.one*.9f);
                    var axis=Quaternion.Euler(0,0,step.Eyepiece)*Vector3.up*.43f;
                    Line(dial-axis,dial+axis,.06f); caption=dial+Vector3.up*.65f;
                    label=$"目镜 {step.Eyepiece:0}°"; break;
                case TempleAction.Star:
                    Arrow(layout.Star.Center,forward); caption=layout.Star.Center+Vector3.up*.9f; label="星枢法线"; break;
                default: return;
            }
            var text=new GameObject("操作姿态").AddComponent<TextMesh>();
            text.transform.SetParent(group,false); text.transform.position=caption;
            text.font=font; text.fontSize=42; text.characterSize=.045f; text.anchor=TextAnchor.MiddleCenter;
            text.text=action==TempleAction.Polarize ? label : $"{label}  {step.Yaw:0.#}° / {step.Pitch:0.#}°";
            text.GetComponent<MeshRenderer>().sharedMaterial=font.material; ghostLabels.Add(text.transform);
        }

        public void Draw(SanctuarySimulation sim,bool math,bool blueprint)
        {
            var l=sim.Layout;
            if(ghosts && ghosts.gameObject.activeSelf)
                foreach(var label in ghostLabels) label.rotation=camera.transform.rotation;
            if (built!=l)
            {
                built=l; count=0; Architecture(l); staticCount=count; staticTransparent.Clear();
                for(int i=0;i<count;i++) if(sortStone || nodes[i].sharedMaterial==glow) staticTransparent.Add(i);
            }
            foreach(int i in staticTransparent) nodes[i].sortingOrder=Order(nodes[i].transform.position);
            count=staticCount; labelCount=0;
            if(l.Star!=null) Piece(meshes.Crystal,Intersections3D.SolidCenter(l.Star),l.Star.Half*2,Intersections3D.SolidRotation(l.Star),Violet);
            for(int i=0;i<l.Receivers.Count;i++)
                Piece(meshes.Crystal,l.Receivers[i].Center,Vector3.one*.51f,l.Receivers[i].Rotation,
                    Color.Lerp(Slate,Ice,sim.Charge[i]/.35f));
            if(l.HasBarrier)
            {
                Color tint=Violet; tint.a=Mathf.Lerp(.025f,.43f,sim.BarrierTransmission);
                Piece(meshes.Box,new Vector3(0,1.5f,l.BarrierZ),new Vector3(13,3,.06f),Quaternion.identity,tint,true);
                for(int i=-6;i<=6;i++) Rod(new Vector3(i,0,l.BarrierZ),new Vector3(i,3,l.BarrierZ),.06f,tint,true);
            }
            if(l.Span!=null) foreach(var interval in l.Span.Intervals)
            {
                var span=l.Span; Vector3 a=Vector3.Lerp(span.Start,span.End,interval.x), b=Vector3.Lerp(span.Start,span.End,interval.y);
                var d=b-a; var rot=Quaternion.LookRotation(d);
                Piece(meshes.Box,(a+b)*.5f-Vector3.up*.08f,new Vector3(CrystalSpan.Width,.16f,d.magnitude),rot,new Color(.16f,.55f,.66f));
                for(int k=-1;k<=1;k+=2) { Vector3 shift=rot*Vector3.right*k*1.02f; Rod(a+shift,b+shift,.045f,Ice,true); }
                for(float u=.125f;u<1;u+=.125f)
                {
                    if(u<=interval.x || u>=interval.y) continue;
                    Vector3 p=Vector3.Lerp(span.Start,span.End,u), side=rot*Vector3.right;
                    Rod(p-side,p+side,.022f,Ice,true);
                }
            }
            foreach(var t in sim.Tripods)
            {
                Mirror(t,Ice);
                for(int j=0;j<3;j++) Rod(t.Center-Vector3.up*.16f,t.Center-Vector3.up*1.5f+
                    Quaternion.Euler(0,j*120,0)*Vector3.forward*.43f,.055f,Brass);
            }
            if(sim.HasPortal)
            {
                Quaternion q=sim.PortalRotation;
                Vector3 u=q*Vector3.right*.55f,v=q*Vector3.up*.42f,p=sim.Portal.Origin;
                Rod(p-u-v,p+u-v,.07f,Violet); Rod(p+u-v,p+u+v,.07f,Violet);
                Rod(p+u+v,p-u+v,.07f,Violet); Rod(p-u+v,p-u-v,.07f,Violet);
            }
            if(sim.Holding && !blueprint)
                Piece(meshes.Crystal,sim.OpticalEyePos+sim.ViewRotation*new Vector3(.26f,-.18f,.5f),
                    Vector3.one*.13f,sim.ViewRotation,Ice);
            if(blueprint)
            {
                Piece(meshes.Column,sim.FeetPos+Vector3.up*.62f,new Vector3(.66f,1.2f,.66f),Quaternion.identity,Brass);
                Rod(sim.OpticalEyePos,sim.OpticalEyePos+sim.Forward*.8f,.09f,Ice);
                if(sim.Holding) Mirror(sim.HeldPrism,Ice);
            }
            else
            {
                Vector3 lens=sim.OpticalEyePos+sim.ViewRotation*new Vector3(-.29f,-.16f,.54f);
                Quaternion axis=sim.ViewRotation*Quaternion.Euler(0,0,sim.Eyepiece);
                Hoop(lens,axis,.15f,Brass);
                Vector3 mark=axis*Vector3.up;
                Rod(lens+mark*.046f,lens+mark*.076f,.009f,Violet,true);
            }
            foreach(var s in sim.Trace.Segments)
            {
                Color c=s.IsPerspectiveBridge?Brass:s.Color.ToUnityColor();
                c.a=.13f*Mathf.Clamp01(s.Energy); Rod(s.Start,s.End,.14f,c,true);
                c.a=.88f; Rod(s.Start,s.End,.042f,Color.Lerp(c,Color.white,.35f),true);
                if(s.Hit==null) continue;
                Piece(meshes.Crystal,s.End,Vector3.one*.13f,Quaternion.identity,c,true);
                if(math) DrawMeasurement(s);
            }
            for(int i=count;i<nodes.Count && nodes[i].gameObject.activeSelf;i++) nodes[i].gameObject.SetActive(false);
            for(int i=labelCount;i<labels.Count && labels[i].gameObject.activeSelf;i++) labels[i].gameObject.SetActive(false);
        }
        private void DrawMeasurement(RaySegment3D s)
        {
            Vector3 tip=s.End+s.Normal*.8f;
            Rod(s.End,tip,.035f,Color.green,true);
            Vector3 side=Vector3.Cross(s.Normal,Vector3.up);
            if(side.sqrMagnitude<.01f) side=Vector3.right;
            for(int j=-1;j<=1;j+=2) Rod(tip,tip-s.Normal*.14f+side.normalized*.07f*j,.03f,Color.green,true);
            Arc(s.End,s.Normal,-s.Direction,.4f,Ice);
            bool refract=s.Hit.Kind==Response3D.RefractiveMonolith3D && !s.IsTotalInternalReflection;
            if(s.Outgoing.sqrMagnitude>.5f) Arc(s.End,refract || s.Hit.Kind==Response3D.Polarizer?-s.Normal:s.Normal,s.Outgoing,.55f,Brass);
            if(labelCount==labels.Count)
            {
                var go=new GameObject("光学测量"); go.transform.SetParent(root,false);
                var t=go.AddComponent<TextMesh>(); t.font=font; t.fontSize=42; t.characterSize=.047f;
                t.anchor=TextAnchor.MiddleCenter; t.color=Color.white;
                t.GetComponent<MeshRenderer>().sharedMaterial=font.material; labels.Add(t);
            }
            var label=labels[labelCount++]; label.gameObject.SetActive(true);
            label.transform.SetPositionAndRotation(tip+Vector3.up*.17f,camera.transform.rotation);
            string value=s.IsTotalInternalReflection?"TIR 全反射":s.Hit.Kind==Response3D.Polarizer?
                $"cos² {s.Transmission:F2} · {s.Polarization:F0}° → {s.Hit.Axis:F0}°":refract?$"折 {s.RefractedAngle:F1}°":
                s.Outgoing.sqrMagnitude>.5f?$"反 {s.ReflectedAngle:F1}°":"吸收";
            label.text=$"N   入 {s.IncidentAngle:F1}°   {value}";
        }
        private void Arc(Vector3 p,Vector3 a,Vector3 b,float radius,Color c)
        {
            Vector3 prev=p+a*radius;
            for(int j=1;j<=8;j++)
            {
                Vector3 next=p+Vector3.Slerp(a,b,j/8f)*radius; Rod(prev,next,.022f,c,true); prev=next;
            }
        }
        public void Release()
        {
            if(root) Object.Destroy(root.gameObject);
            meshes.Release(); Object.Destroy(stone); Object.Destroy(glow);
        }
    }
}
