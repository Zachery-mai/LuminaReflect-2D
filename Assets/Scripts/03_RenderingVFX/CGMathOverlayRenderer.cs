// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using System.Globalization;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>Tab 打开时显示光学测量图。关闭后断开光路订阅并停用全部绘图对象。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(LaserSimulationManager),typeof(ProceduralSpriteFactory))]
    public sealed class CGMathOverlayRenderer : MonoBehaviour
    {
        private static readonly Color NormalColor=new Color(.37f,1,.32f), IncidentColor=new Color(.1f,.88f,1),
            OutgoingColor=new Color(1,.73f,.18f);
        private readonly List<TextMesh> labels=new List<TextMesh>();
        private readonly List<Rect> occupied=new List<Rect>();
        private readonly Dictionary<int,RaySegment> transmitted=new Dictionary<int,RaySegment>();
        private LaserSimulationManager simulation;
        private OpticalInputController input;
        private InputAdapter standaloneInput;
        private Transform root;
        private StrokePool strokes;
        private Font font;
        private int used;
        public bool IsVisible { get; private set; }
        /// <summary>可用于绘制标注和坐标轴的世界区域，由关卡或实验室设置。</summary>
        public Rect MeasurementArea { get; set; } = Rect.MinMaxRect(-12f, -7f, 12f, 7f);

        private void OnEnable()
        {
            simulation=GetComponent<LaserSimulationManager>();
            standaloneInput=new InputAdapter();
            simulation.PartRegistrationChanged+=PartsChanged;
            simulation.LevelRestored+=Clear;
            BindInput();
        }
        private void OnDisable()
        {
            SetVisible(false);
            simulation.PartRegistrationChanged-=PartsChanged;
            simulation.LevelRestored-=Clear;
            if (input) input.OverlayToggleRequested-=Toggle;
            input=null; standaloneInput=null;
        }
        private void OnDestroy() { if (root) Destroy(root.gameObject); }
        private void PartsChanged(LevelPart part,bool added)
        { if (part is OpticalInputController) BindInput(); }
        private void BindInput()
        {
            if (input) input.OverlayToggleRequested-=Toggle;
            input=null;
            foreach (var part in simulation.Parts)
                if (part is OpticalInputController controller) { input=controller; break; }
            if (input) input.OverlayToggleRequested+=Toggle;
        }
        private void Update()
        { if (!input && simulation.isActiveAndEnabled && standaloneInput.ReadFrame().Tab) Toggle(); }
        public void Toggle() => SetVisible(!IsVisible);
        private void Clear() { if (IsVisible) Draw(null); }
        public void SetVisible(bool value)
        {
            if (value && simulation && simulation.Challenge?.Rule == ChallengeRule.Blind) return;
            if (value==IsVisible || (value && !isActiveAndEnabled)) return;
            IsVisible=value;
            if (!value)
            {
                simulation.OnRayTraceUpdated-=Draw;
                if (root) root.gameObject.SetActive(false);
                return;
            }
            if (!root)
            {
                root=VisualGeometry.Child(transform,"Math overlay");
                strokes=new StrokePool(root,GetComponent<ProceduralSpriteFactory>().SolidMaterial,LuminaSorting.MathOverlay);
                font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            root.gameObject.SetActive(true);
            simulation.OnRayTraceUpdated+=Draw;
            Draw(simulation.LastResult);
        }
        private void Arrow(Vector2 origin,Vector2 dir,float length,Color color)
        {
            Vector2 tip=origin+dir*length;
            Vector2 side=new Vector2(-dir.y,dir.x);
            float head=length*.27f;
            strokes.Segment(origin,tip,color,.025f);
            var l=strokes.Take(color,.025f);
            l.positionCount=3;
            l.SetPosition(0,tip-head*dir+head*.5f*side);
            l.SetPosition(1,tip);
            l.SetPosition(2,tip-head*dir-head*.5f*side);
        }
        private void AngleArc(Vector2 p,Vector2 normal,Vector2 direction,float radius,Color color)
        {
            float start=VisualGeometry.Angle(normal);
            float sweep=Mathf.DeltaAngle(start,VisualGeometry.Angle(direction));
            VisualGeometry.Arc(strokes.Take(color,.021f),p,radius,start,sweep,Mathf.Max(2,Mathf.CeilToInt(Mathf.Abs(sweep)/6f)));
        }
        /// <summary>分离轴判定。先检查横纵轴，再比较线段法线上的投影，避免标注切断斜射光路。</summary>
        public static bool CrossesBeam(Rect box, RayTraceResult path)
        {
            if (path == null) return false;
            for (int i = 0; i < path.Segments.Count; i++)
            {
                var segment = path.Segments[i];
                Vector2 a = segment.StartPoint, b = segment.EndPoint;
                if (Mathf.Max(a.x, b.x) < box.xMin || Mathf.Min(a.x, b.x) > box.xMax ||
                    Mathf.Max(a.y, b.y) < box.yMin || Mathf.Min(a.y, b.y) > box.yMax) continue;
                Vector2 normal = Vector2.Perpendicular(b - a);
                float radius = (box.width * Mathf.Abs(normal.x) + box.height * Mathf.Abs(normal.y)) * .5f;
                if (Mathf.Abs(Vector2.Dot(normal, box.center - a)) <= radius) return true;
            }
            return false;
        }

        private void Label(Vector2 p,string text,Color color,RayTraceResult result)
        {
            if (used==labels.Count)
            {
                var t=VisualGeometry.Child(root,"Measurement").gameObject.AddComponent<TextMesh>();
                t.font=font;
                t.fontSize=48;
                t.characterSize=.043f;
                t.anchor=TextAnchor.MiddleCenter;
                var renderer=t.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=font.material;
                renderer.sortingLayerName=LuminaSorting.MathOverlay;
                renderer.sortingOrder=2;
                labels.Add(t);
            }
            var label=labels[used++];
            label.gameObject.SetActive(true);
            label.transform.position=p;
            label.text=text; label.color=color;
            // 优先尝试测量点附近的空行，拥挤时仍保留逐段读数，避免偏移到控制台下方。
            var size=label.GetComponent<MeshRenderer>().bounds.size;
            float w=(size.x>.01f ? size.x : text.Length*.11f)+.12f;
            float h=Mathf.Max(.21f,size.y)+.10f;
            p.x=Mathf.Clamp(p.x,MeasurementArea.xMin+w*.5f,MeasurementArea.xMax-w*.5f);
            p.y=Mathf.Clamp(p.y,MeasurementArea.yMin+h*.5f,MeasurementArea.yMax-h*.5f);
            Rect best = new Rect(p.x-w*.5f,p.y-h*.5f,w,h);
            int cost = int.MaxValue;
            for (int attempt=0;attempt<30;attempt++)
            {
                int row=(attempt+1)/2;
                float y=p.y+(attempt%2==1 ? row : -row)*h;
                var bounds=new Rect(p.x-w*.5f,y-h*.5f,w,h-.001f);
                if (bounds.yMin<MeasurementArea.yMin || bounds.yMax>MeasurementArea.yMax) continue;
                int score=attempt;
                foreach (var prior in occupied) if (prior.Overlaps(bounds)) score+=40;
                if (score>=cost) continue;
                if (CrossesBeam(bounds,result)) score+=10;
                if (score<cost) { best=bounds; cost=score; }
                if (cost<=attempt) break;
            }
            label.transform.position=best.center;
            occupied.Add(best);
        }

        /// <summary>出射光的远端可能远在画布之外，只取可见部分的中点放置能量读数。</summary>
        private Vector2 VisibleMidpoint(RaySegment s)
        {
            var p=s.StartPoint;
            var d=s.EndPoint-p;
            float t=1f;
            if (Mathf.Abs(d.x)>1e-6f)
                t=Mathf.Min(t,((d.x>0 ? MeasurementArea.xMax : MeasurementArea.xMin)-p.x)/d.x);
            if (Mathf.Abs(d.y)>1e-6f)
                t=Mathf.Min(t,((d.y>0 ? MeasurementArea.yMax : MeasurementArea.yMin)-p.y)/d.y);
            return p + d * (.5f * Mathf.Clamp01(t));
        }
        private static string Degrees(float angle) => angle.ToString("F1",CultureInfo.InvariantCulture)+"°";
        private void Draw(RayTraceResult result)
        {
            strokes.Begin();
            used=0; transmitted.Clear(); occupied.Clear();
            // X/Y 参考坐标轴仅在 Tab 图形学原理视图下显示，保持常规游戏画面纯净。
            var axisColor=new Color(.88f,.74f,.46f,.19f);
            strokes.Segment(new Vector2(MeasurementArea.xMin,0f),new Vector2(MeasurementArea.xMax,0f),axisColor,.012f);
            strokes.Segment(new Vector2(0f,MeasurementArea.yMin),new Vector2(0f,MeasurementArea.yMax),axisColor,.012f);
            if (result!=null)
            {
                if (simulation.Selected)
                    occupied.Add(new Rect(simulation.Selected.Pose.Position-Vector2.one*.92f,Vector2.one*1.84f));
                // 色散时追踪器在父段记录首个色光的折射角。弧线和标注必须使用同一条子光线。
                foreach (var child in result.Segments)
                    if (child.ParentSegmentId>=0 && child.BranchIndex==0)
                        transmitted[child.ParentSegmentId]=child;
                foreach (var s in result.Segments)
                {
                    Vector2 mid=VisibleMidpoint(s);
                    Arrow(mid-s.Direction*.13f,s.Direction,.26f,IncidentColor);
                    string energy = s.Energy > 0f && s.Energy < .01f ? "<1%" : Mathf.RoundToInt(100*s.Energy)+"%";
                    Label(mid+new Vector2(0,.29f),"#"+s.BounceIndex+"  "+energy,IncidentColor,result);
                    if (!s.DidHit || s.HitNormal.sqrMagnitude < 1e-8f) continue;
                    Vector2 p=s.EndPoint,n=s.HitNormal.normalized;
                    Arrow(p,n,.50f,NormalColor);
                    AngleArc(p,n,-s.Direction,.28f,IncidentColor);
                    string angles="θi="+Degrees(s.IncidentAngleDeg);
                    bool reflects=s.IsTotalInternalReflection || s.HitSurfaceType==OpticalSurfaceType.PlaneMirror ||
                        s.HitSurfaceType==OpticalSurfaceType.BeamSplitter || s.HitSurfaceType==OpticalSurfaceType.CurvedMirror;
                    if (reflects)
                    {
                        AngleArc(p,n,OpticalMath.Reflect(s.Direction,n),.37f,OutgoingColor);
                        angles+=" | θr="+Degrees(s.ReflectedAngleDeg);
                        if (s.IsTotalInternalReflection) angles+="  TIR!";
                    }
                    else if (s.HitSurfaceType==OpticalSurfaceType.RefractiveBlock)
                    {
                        string channel = "";
                        if (transmitted.TryGetValue(s.SegmentId,out var outgoing))
                        {
                            AngleArc(p,-n,outgoing.Direction,.37f,OutgoingColor);
                            if (outgoing.Color != s.Color)
                                channel = outgoing.Color == LaserColor.Red ? "(R)" :
                                    outgoing.Color == LaserColor.Green ? "(G)" : "(B)";
                        }
                        angles+=" | θt"+channel+"="+Degrees(s.RefractedAngleDeg);
                    }
                    Label(p+n*.83f,angles,Color.white,result);
                }
            }
            strokes.End();
            for (int i=used;i<labels.Count;i++) labels[i].gameObject.SetActive(false);
        }
    }
}
