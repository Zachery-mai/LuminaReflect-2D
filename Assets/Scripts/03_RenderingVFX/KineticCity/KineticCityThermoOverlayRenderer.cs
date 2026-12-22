// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using UnityEngine;
using Lumina.OpticsCore.KineticCity;
using Lumina.GameplayLogic.KineticCity;

namespace Lumina.RenderingVFX.KineticCity
{
    /// <summary>从当前外载荷和机械状态读取工程标注，世界文字与矢量均在 MathOverlay 层。</summary>
    public sealed class KineticCityThermoOverlayRenderer : MonoBehaviour
    {
        private readonly List<TextMesh> labels=new List<TextMesh>();
        private StrokePool strokes;
        private Font font;
        private bool ownedFont;
        private int used;
        private object previous;

        public void Initialize(ProceduralSpriteFactory factory)
        {
            strokes=new StrokePool(transform,factory.SolidMaterial,LuminaSorting.MathOverlay);
            foreach (string name in new[]{"LegacyRuntime.ttf","Arial.ttf"})
            {
                try { font=Resources.GetBuiltinResource<Font>(name); }
                catch (System.ArgumentException) { continue; }
                if (font) break;
            }
            if (!font) { font=Font.CreateDynamicFontFromOSFont("Arial",24); ownedFont=true; }
        }

        private void Label(Vector2 p,string value,Color color)
        {
            if (used==labels.Count)
            {
                var text=VisualGeometry.Child(transform,"遥测").gameObject.AddComponent<TextMesh>();
                text.font=font; text.fontSize=48; text.characterSize=.031f;
                var renderer=text.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=font.material; renderer.sortingLayerName=LuminaSorting.MathOverlay;
                renderer.sortingOrder=2; labels.Add(text);
            }
            var label=labels[used++]; label.gameObject.SetActive(true);
            label.transform.position=p; label.color=color; label.text=value;
        }

        private void Arrow(Vector2 start,Vector2 end,Color color)
        {
            Vector2 d=(end-start).normalized, wing=KineticOptics.Perp(d)*.058f;
            strokes.Segment(start,end,color,.027f);
            strokes.Segment(end,end-d*.14f+wing,color,.023f);
            strokes.Segment(end,end-d*.14f-wing,color,.023f);
        }

        public void Draw(KineticWorld w)
        {
            if (!gameObject.activeSelf || previous==w.Trace) return;
            previous=w.Trace; used=0; strokes.Begin();
            foreach (var d in w.Devices)
            {
                for (int i=0;i<d.Faces.Count;i++)
                {
                    var face=d.Faces[i]; var load=d.Load(i);
                    if (load.Force.sqrMagnitude<.00001f) continue;
                    // 长墙的标注定位在命中点；多束共面时使用能量加权中心。
                    Vector2 p=Vector2.zero;
                    foreach (var s in w.Trace.Segments)
                        if (s.DidHit && !s.IsInternalRefraction && s.HitSurfaceId==face.SurfaceId)
                            p+=s.EndPoint*s.Energy;
                    p/=load.Energy;
                    Vector2 tip=p+load.Force.normalized*Mathf.Clamp(load.Force.magnitude*.44f,.18f,1f);
                    Arrow(p,tip,KineticCityStageRenderer.Aqua);
                    Label(tip+new Vector2(.05f,.17f),$"F={load.Force.magnitude:F2}",Color.white);
                }
                Color gold=KineticCityStageRenderer.Brass;
                Vector2 tag=d.Position+new Vector2(-.45f,.83f);
                if (d is GearMill mill)
                {
                    float sweep=mill.Torque<0?-115:115;
                    VisualGeometry.Arc(strokes.Take(gold,.027f),d.Position,1.03f,20,sweep,22);
                    Vector2 radial=KineticOptics.Unit(20+sweep);
                    Vector2 end=d.Position+radial*1.03f;
                    Arrow(end-.16f*KineticOptics.Perp(radial)*Mathf.Sign(sweep),end,gold);
                    Label(tag,$"τ={mill.Torque:F2}  ω={mill.Omega:F2}",gold);
                }
                else if (d is ThermalMirror hot)
                    Label(tag,$"T={hot.Temperature:F1}°C  R={hot.Faces[0].CurvatureRadius:F2}m",gold);
                else if (d is MeltingIce ice)
                {
                    var v=ice.Faces[0].GetWorldConvexPolygon();
                    if (v.Length==4)
                    {
                        Vector2 p=(v[0]+v[3])*.5f;
                        Vector2 tip=p+KineticOptics.Perp(v[3]-v[0]).normalized*.56f;
                        Arrow(p,tip,gold); Label(tip,"N",gold);
                    }
                    Label(tag,$"Ice {ice.CurrentMass/ice.InitialMass:P0}",gold);
                }
                else if (d is WaterTank tank)
                    Label(tag,$"H={tank.LeftVolume:F2} / {tank.RightVolume:F2}m",gold);
                else if (d is FusePrism fuse)
                    Label(tag,$"E={fuse.Load().Energy:F2} / 1.15",gold);
            }
            for (int i=used;i<labels.Count;i++) labels[i].gameObject.SetActive(false);
            strokes.End();
        }
        private void OnEnable() => previous=null;
        private void OnDestroy()
        {
            if (ownedFont && font) { if (Application.isPlaying) Destroy(font); else DestroyImmediate(font); }
        }
    }
}