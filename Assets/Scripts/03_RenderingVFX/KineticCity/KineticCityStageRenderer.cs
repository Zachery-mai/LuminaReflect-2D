// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using UnityEngine;
using Lumina.OpticsCore;
using Lumina.OpticsCore.KineticCity;
using Lumina.GameplayLogic.KineticCity;

namespace Lumina.RenderingVFX.KineticCity
{
    /// <summary>用真实求交边界重建天文台机构，三层光束与机构轮廓各自复用笔画池。</summary>
    public sealed class KineticCityStageRenderer : MonoBehaviour
    {
        internal static readonly Color Brass=new Color(.92f,.67f,.32f), Steel=new Color(.36f,.55f,.65f),
            Aqua=new Color(.32f,.94f,.91f), Frost=new Color(.61f,.87f,1f), Ember=new Color(1f,.49f,.18f);
        private StrokePool metal, glow, beam, core, handles;
        private ProceduralSpriteFactory factory;
        private readonly List<MeshFilter> fills=new List<MeshFilter>();
        private readonly List<Mesh> meshes=new List<Mesh>();
        private int filled;
        private RayTraceResult previous;
        private KineticDevice selection;
        private GameObject hintRoot;
        private StrokePool ghostPoses, ghostPath;
        private void Awake()
        {
            factory=gameObject.AddComponent<ProceduralSpriteFactory>();
            hintRoot=VisualGeometry.Child(transform,"幽灵提示").gameObject;
            ghostPoses=new StrokePool(VisualGeometry.Child(hintRoot.transform,"参考姿态"),factory.SolidMaterial,LuminaSorting.InteractionGizmos);
            ghostPath=new StrokePool(VisualGeometry.Child(hintRoot.transform,"预期光路"),factory.SolidMaterial,LuminaSorting.InteractionGizmos);
            hintRoot.SetActive(false);
            metal=Pool(factory.SolidMaterial,LuminaSorting.Optics);
            handles=Pool(factory.SolidMaterial,LuminaSorting.InteractionGizmos);
            glow=Pool(factory.BeamMaterial,LuminaSorting.LaserGlow);
            beam=Pool(factory.BeamMaterial,LuminaSorting.LaserCore);
            core=Pool(factory.BeamMaterial,LuminaSorting.VFX);
            var grid=Pool(factory.SolidMaterial,LuminaSorting.Background);
            Color fine=new Color(.10f,.17f,.22f), major=new Color(.16f,.25f,.29f);
            for (int i=-16;i<=16;i++) grid.Segment(new Vector2(i*.5f,-3.95f),new Vector2(i*.5f,3.95f),
                i%4==0?major:fine,.009f);
            for (int j=-7;j<=7;j++) grid.Segment(new Vector2(-8.2f,j*.5f),new Vector2(8.2f,j*.5f),
                j%4==0?major:fine,.009f);
        }
        private StrokePool Pool(Material m,string layer) => new StrokePool(transform,m,layer);

        /// <summary>按独立参考棋盘的真实面顶点与光段绘制半透明轮廓和虚线。</summary>
        public void ShowHint(KineticWorld reference)
        {
            hintRoot.SetActive(reference!=null);
            if (reference==null) return;
            ghostPoses.Begin(); ghostPath.Begin();
            Color tint=new Color(.42f,1f,.93f,.52f);
            foreach (var device in reference.Devices)
            {
                if (!device.Adjustable) continue;
                foreach (var face in device.Faces)
                {
                    var v=face.GetWorldConvexPolygon();
                    for (int i=1;i<v.Length;i++) ghostPoses.Segment(v[i-1],v[i],tint,.12f);
                    if (v.Length>2) ghostPoses.Segment(v[v.Length-1],v[0],tint,.12f);
                    ghostPoses.Segment(face.MirrorCenter,face.MirrorCenter+face.ReflectiveNormal*.28f,tint,.05f);
                }
            }
            foreach (var s in reference.Trace.Segments)
            {
                var color=Color.Lerp(s.Color.ToUnityColor(),Color.white,.55f);
                color.a=.56f;
                ghostPath.Dashes(s.StartPoint,s.EndPoint,color,.034f);
            }
            ghostPoses.End(); ghostPath.End();
        }

        /// <summary>同一追踪结果只重绘一次。每个网格由本组件持有并在离场时释放。</summary>
        public void Draw(KineticWorld world,KineticDevice selected)
        {
            if (previous==world.Trace && selected==selection) return;
            previous=world.Trace; selection=selected;
            metal.Begin(); glow.Begin(); beam.Begin(); core.Begin(); handles.Begin(); filled=0;
            foreach (var e in world.Emitters)
            {
                Ring(metal,e.Origin,.12f,Brass,.04f);
                metal.Segment(e.Origin-e.Direction*.23f,e.Origin,Steel,.16f);
            }
            foreach (var d in world.Devices) DrawDevice(d,world);
            for (int i=filled;i<fills.Count;i++) fills[i].gameObject.SetActive(false);
            foreach (var s in world.Trace.Segments)
            {
                Color c=Color.Lerp(s.Color.ToUnityColor(),Color.white,.12f);
                float width=Mathf.Sqrt(s.Energy);
                glow.Segment(s.StartPoint,s.EndPoint,new Color(c.r,c.g,c.b,.22f),.20f*width);
                beam.Segment(s.StartPoint,s.EndPoint,c,.067f*width);
                core.Segment(s.StartPoint,s.EndPoint,Color.Lerp(c,Color.white,.80f),.022f*width);
            }
            if (selected!=null)
            {
                var p=selected.Position;
                if (!world.Sandbox) handles.Dashes(selected.Home+Vector2.left*.75f,selected.Home+Vector2.right*.75f,Steel);
                Ring(handles,p,KineticCityInput.RingRadius,Aqua,.019f);
                Ring(handles,p+selected.Dir(Vector2.right)*KineticCityInput.RingRadius,.077f,Brass,.038f);
            }
            metal.End(); handles.End(); glow.End(); beam.End(); core.End();
        }

        internal static void Ring(StrokePool pool,Vector2 p,float r,Color color,float width,float sweep=360f)
            => VisualGeometry.Arc(pool.Take(color,width),p,r,0,sweep,32);

        private void Gear(Vector2 p,float r,float angle,int teeth)
        {
            var line=metal.Take(Brass,.028f);
            line.positionCount=teeth*4; line.loop=true;
            for (int j=0;j<line.positionCount;j++)
                line.SetPosition(j,p+KineticOptics.Unit(angle+j*360f/line.positionCount)*
                    (j%4<2?r:r*.83f));
            Ring(metal,p,r*.53f,Steel,.025f);
        }

        private void DrawDevice(KineticDevice d,KineticWorld w)
        {
            for (int i=0;i<d.Faces.Count;i++)
            {
                var f=d.Faces[i]; var v=f.GetWorldConvexPolygon();
                if (v.Length==0) continue;
                Color c=Steel; float width=.055f;
                if (d is ThermalMirror m)
                {
                    c=Color.Lerp(Steel,Ember,Mathf.InverseLerp(20,75,m.Temperature));
                    var line=metal.Take(c,.085f); line.positionCount=25;
                    Vector2 n=f.ReflectiveNormal, tangent=KineticOptics.Perp(n);
                    for (int j=0;j<25;j++)
                    {
                        float u=(j/12f-1)*.72f,r=f.CurvatureRadius;
                        float sag=f.SurfaceType==OpticalSurfaceType.CurvedMirror ? r-Mathf.Sqrt(r*r-u*u):0;
                        line.SetPosition(j,f.MirrorCenter+u*tangent+sag*n);
                    }
                    continue;
                }
                if (d is SailCart cart && i==0) { c=Color.Lerp(Steel,Aqua,cart.Load().Force.magnitude); width=.10f; }
                if (d is OpticalPlate plate) c=plate.Adjustable?Aqua:Brass;
                if (d is WaterTank) c=i==2?Brass:Aqua;
                if (d is GearMill) { c=i==6?Steel:Brass; width=i==6?.16f:.055f; }
                if (d is FusePrism fuse && i==0) c=Color.Lerp(Brass,Ember,fuse.Burn/.26f);
                if (v.Length==2) metal.Segment(v[0],v[1],c,width);
                else
                {
                    Fill(v,new Color(.29f,.65f,.86f,.46f));
                    for (int j=0;j<v.Length;j++) metal.Segment(v[j],v[(j+1)%v.Length],Frost,.035f);
                    metal.Segment(v[0],v[2],new Color(.65f,.88f,1,.55f),.018f);
                }
            }
            if (d is SailCart car)
            {
                Vector2 axis=car.Dir(car.Rail.normalized), off=-KineticOptics.Perp(axis)*.17f;
                metal.Segment(car.Position+off,car.Position+axis*car.Travel+off,Steel,.054f);
                for (int j=0;j<=8;j++)
                {
                    Vector2 p=car.Position+off+axis*(car.Travel*j/8);
                    metal.Segment(p,p+off*.35f,Brass,.02f);
                }
                Ring(metal,car.Body+off,.10f,Brass,.036f);
                Vector2 pulley=car.Position+off-axis*.25f, weight=pulley+Vector2.down*(.36f+car.Distance*.36f);
                Ring(metal,pulley,.12f,Steel,.038f);
                metal.Segment(pulley,weight,Brass,.018f); metal.Segment(weight,weight+Vector2.down*.18f,Steel,.14f);
                metal.Segment(car.Body,car.Faces[1].MirrorCenter,Steel,.024f);
            }
            else if (d is GearMill wheel)
            {
                Gear(wheel.Position,.26f,wheel.Phase*Mathf.Rad2Deg,12);
                Gear(wheel.At(new Vector2(.40f,0)),.17f,-wheel.Phase*Mathf.Rad2Deg*1.5f,8);
                metal.Dashes(wheel.Position,wheel.Faces[6].MirrorCenter,Steel,.015f);
            }
            else if (d is MeltingIce ice && ice.CurrentMass>0 && ice.Load().Heat>0)
            {
                var v=ice.Faces[0].GetWorldConvexPolygon();
                metal.Segment(v[0],v[3],Color.Lerp(Ember,Color.white,.58f),.06f);
                Vector2 outlet=(v[0]+v[1])*.5f;
                Vector2 basin=ice.Drain!=null?ice.Drain.Faces[0].MirrorCenter:outlet+Vector2.down*.68f;
                for (int j=0;j<3;j++)
                {
                    float t=Mathf.Repeat(w.Tick*.017f+j/3f,1);
                    Vector2 drop=Vector2.Lerp(outlet,basin,t*t);
                    metal.Segment(drop,drop+Vector2.up*.052f,Aqua,.027f);
                }
            }
            else if (d is WaterTank water)
            {
                for (int j=0;j<2;j++)
                {
                    float x=j*water.Separation;
                    Vector2 a=(water.Position+new Vector2(x-.72f,-.13f)), b=(water.Position+new Vector2(x+.72f,-.13f));
                    metal.Segment(a,b,Steel,.045f);
                    metal.Segment(a,a+Vector2.up*1.28f,Steel,.037f);
                    metal.Segment(b,b+Vector2.up*1.28f,Steel,.037f);
                    var f=water.Faces[j]; var line=metal.Take(Aqua,.018f); line.positionCount=18;
                    for (int k=0;k<18;k++)
                        line.SetPosition(k,f.MirrorCenter+(new Vector2((k/17f-.5f)*1.26f,
                            -.065f+.018f*Mathf.Sin(k*.8f+w.Tick*.08f))));
                }
                metal.Segment((water.Position+new Vector2(0,-.18f)),(water.Position+new Vector2(water.Separation,-.18f)),Steel,.09f);
                metal.Segment(water.Faces[1].MirrorCenter,water.Faces[2].MirrorCenter,Brass,.045f);
            }
            else if (d is FusePrism cord)
            {
                Vector2 p=cord.PrismPosition, seat=cord.LandedPosition;
                metal.Segment(seat+cord.Dir(new Vector2(-.44f,-.39f)),seat+cord.Dir(new Vector2(.42f,-.39f)),Steel,.095f);
                if (!cord.Broken)
                {
                    var pulley=cord.At(new Vector2(cord.RestOffset.x,0));
                    metal.Segment(cord.Position,pulley,Brass,.018f); metal.Segment(pulley,p,Brass,.018f);
                    if (cord.Burn>0) Gear(cord.Position,.065f+cord.Burn*.35f,w.Tick*17,6);
                }
            }
            else if (d is KineticReceiver receiver)
            {
                Ring(metal,d.Position,.23f,Steel,.05f);
                float fraction=receiver.Lit?1:receiver.Charge/receiver.Hold;
                if (fraction>0) Ring(metal,d.Position,.28f,Aqua,.047f,360*fraction);
                if (receiver.Rule==ReceiverRule.AlternatingPulse)
                    for (int j=0;j<5;j++) Ring(metal,d.Position+new Vector2((j-2)*.11f,.38f),.032f,
                        j<w.Pulses?Aqua:Steel,.026f);
            }
        }

        private void Fill(Vector2[] polygon,Color tint)
        {
            if (filled==fills.Count)
            {
                var go=VisualGeometry.Child(transform,"晶体截面").gameObject;
                var filter=go.AddComponent<MeshFilter>();
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=factory.SolidMaterial; renderer.sortingLayerName=LuminaSorting.Optics;
                renderer.sortingOrder=-1;
                var mesh=new Mesh { name="动力机关截面" }; mesh.MarkDynamic(); filter.sharedMesh=mesh;
                fills.Add(filter); meshes.Add(mesh);
            }
            fills[filled].gameObject.SetActive(true);
            Mesh target=meshes[filled++];
            var vertices=new Vector3[polygon.Length]; var colors=new Color[vertices.Length];
            for (int i=0;i<vertices.Length;i++) { vertices[i]=polygon[i]; colors[i]=tint; }
            target.Clear(); target.vertices=vertices; target.colors=colors;
            target.triangles=vertices.Length==3 ? new[]{0,2,1}:new[]{0,2,1,0,3,2};
            target.RecalculateBounds();
        }
        private void OnDestroy()
        {
            foreach (var mesh in meshes)
                if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        }
    }
}
