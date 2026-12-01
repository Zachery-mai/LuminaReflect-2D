// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>关卡美术入口。挂在仿真管理器上即可安装整套表现组件，按实时碰撞几何铺设元件。</summary>
    [DefaultExecutionOrder(210), DisallowMultipleComponent]
    [RequireComponent(typeof(LaserBeamRenderer),typeof(OpticalVFXManager),typeof(CGMathOverlayRenderer))]
    [RequireComponent(typeof(ProceduralAudioManager),typeof(ProceduralSpriteFactory),typeof(LaserSimulationManager))]
    public sealed class SceneVisualStyler : MonoBehaviour
    {
        public Vector2 GridSize=new Vector2(32,20);
        private static readonly Color Guide=new Color(.23f,.62f,.71f,.70f), Gold=new Color(1,.73f,.32f,.85f);
        private sealed class Panel
        {
            internal Mesh Mesh;
            internal MeshRenderer Renderer;
            internal LineRenderer Rim;
        }
        private readonly List<Panel> panels=new List<Panel>();
        private readonly List<SpriteRenderer> accents=new List<SpriteRenderer>();
        private readonly Dictionary<RotationHandleGizmo,bool> previousGuideSettings=new Dictionary<RotationHandleGizmo,bool>();
        private readonly List<Vector2> ghostVertices=new List<Vector2>();
        private readonly List<Vector3> vertices=new List<Vector3>();
        private readonly List<Vector2> uv=new List<Vector2>();
        private readonly List<int> triangles=new List<int>();
        private readonly List<Color32> colors=new List<Color32>();
        private LaserSimulationManager sim;
        private ProceduralSpriteFactory art;
        private Transform root;
        private SpriteRenderer grid;
        private StrokePool guides,selection,ghost;
        private InteractableOptic hint;
        private int accentCount;
        private bool dirty;

        private void OnEnable()
        {
            sim=GetComponent<LaserSimulationManager>();
            art=GetComponent<ProceduralSpriteFactory>();
            if (!root)
            {
                root=VisualGeometry.Child(transform,"Optics laboratory");
                grid=VisualGeometry.Child(root,"Coordinate grid").gameObject.AddComponent<SpriteRenderer>();
                grid.sprite=art.GetSprite(LabSprite.Grid);
                grid.drawMode=SpriteDrawMode.Tiled;
                grid.sortingLayerName=LuminaSorting.Background;
                guides=new StrokePool(root,art.SolidMaterial,LuminaSorting.Constraints);
                selection=new StrokePool(root,art.SolidMaterial,LuminaSorting.InteractionGizmos);
                ghost=new StrokePool(root,art.SolidMaterial,LuminaSorting.InteractionGizmos);
            }
            root.gameObject.SetActive(true);
            sim.OnRayTraceUpdated+=TraceChanged;
            sim.OnSelectionChanged+=SelectionChanged;
            sim.PartRegistrationChanged+=Registration;
            sim.LevelRestored+=ClearHint;
            foreach (var part in sim.Parts) Registration(part,true);
            dirty=true;
        }
        private void OnDisable()
        {
            sim.OnRayTraceUpdated-=TraceChanged;
            sim.OnSelectionChanged-=SelectionChanged;
            sim.PartRegistrationChanged-=Registration;
            sim.LevelRestored-=ClearHint;
            foreach (var entry in previousGuideSettings) if (entry.Key) entry.Key.DrawConstraintGuides=entry.Value;
            previousGuideSettings.Clear();
            ClearHint();
            root.gameObject.SetActive(false);
        }
        private void OnDestroy()
        {
            foreach (var panel in panels) if (panel.Mesh) Destroy(panel.Mesh);
            if (root) Destroy(root.gameObject);
        }
        private void OnValidate() => dirty=true;
        private void TraceChanged(RayTraceResult result) => dirty=true;
        private void SelectionChanged(InteractableOptic optic) => dirty=true;
        private void Registration(LevelPart part,bool added)
        {
            if (part is OpticalInputController && part.TryGetComponent<RotationHandleGizmo>(out var gizmo))
            {
                if (added)
                {
                    previousGuideSettings[gizmo]=gizmo.DrawConstraintGuides;
                    gizmo.DrawConstraintGuides=false;
                }
                else if (previousGuideSettings.TryGetValue(gizmo,out bool old))
                {
                    gizmo.DrawConstraintGuides=old;
                    previousGuideSettings.Remove(gizmo);
                }
            }
            if (!added && part==hint) ClearHint();
            dirty=true;
        }
        private void LateUpdate()
        {
            if (dirty)
            {
                RefreshArt();
                if (hint) CacheGhost();
                dirty=false;
            }
            if (hint) DrawGhost();
        }

        private static LabSprite ShapeArt(OpticalSurfaceBehaviour s)
        {
            switch (s.SurfaceType)
            {
                case OpticalSurfaceType.PlaneMirror: return LabSprite.Mirror;
                case OpticalSurfaceType.BeamSplitter: return LabSprite.Splitter;
                case OpticalSurfaceType.ColorFilter: return LabSprite.Filter;
                case OpticalSurfaceType.RefractiveBlock: return LabSprite.Glass;
                case OpticalSurfaceType.OpticalSwitch: return LabSprite.Switch;
                case OpticalSurfaceType.Receiver: return LabSprite.Receiver;
                default: return s.GetComponent<LaserGate>() ? LabSprite.Gate : LabSprite.Wall;
            }
        }
        private Panel AddPanel()
        {
            var t=VisualGeometry.Child(root,"Optical body");
            var mesh=new Mesh { name="Convex optic" };
            mesh.MarkDynamic();
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var p=new Panel {Mesh=mesh,Renderer=t.gameObject.AddComponent<MeshRenderer>(),
                Rim=VisualGeometry.Line(root,"Glass rim",art.SolidMaterial,LuminaSorting.Optics,1)};
            panels.Add(p);
            return p;
        }
        private void DrawPanel(Panel panel,OpticalSurfaceBehaviour surface,Vector2[] polygon)
        {
            var kind=ShapeArt(surface);
            var tint=surface.SurfaceColor;
            if (surface.TryGetComponent<TargetReceiver>(out var receiver)) tint=receiver.RequiredColor;
            if (surface.TryGetComponent<OpticalSwitch>(out var sw)) tint=sw.RequiredColor;
            var renderer=panel.Renderer;
            renderer.enabled=true;
            renderer.sortingLayerName=kind==LabSprite.Wall || kind==LabSprite.Gate ? LuminaSorting.Obstacles : LuminaSorting.Optics;
            renderer.sharedMaterial=art.SurfaceInk(kind,tint);
            // 镀膜纹理的 +V 对齐精确语义法线，镜背和镜面不会随顶点绕序颠倒。
            Vector2 up=kind==LabSprite.Mirror || kind==LabSprite.Splitter ? surface.ReflectiveNormal : (Vector2)surface.transform.up;
            if (up.sqrMagnitude<.01f) up=Vector2.up;
            Vector2 right=new Vector2(up.y,-up.x);
            vertices.Clear(); uv.Clear(); triangles.Clear(); colors.Clear();
            Vector2 min=new Vector2(float.MaxValue,float.MaxValue),max=-min;
            foreach (var p in polygon)
            {
                Vector2 mapped=new Vector2(Vector2.Dot(p-polygon[0],right),Vector2.Dot(p-polygon[0],up));
                min=Vector2.Min(min,mapped);
                max=Vector2.Max(max,mapped);
                uv.Add(mapped);
                vertices.Add(renderer.transform.InverseTransformPoint(p));
                colors.Add(new Color32(255,255,255,255));
            }
            for (int i=0;i<uv.Count;i++)
                uv[i]=new Vector2(Mathf.InverseLerp(min.x,max.x,uv[i].x),Mathf.InverseLerp(min.y,max.y,uv[i].y));
            for (int i=2;i<polygon.Length;i++) { triangles.Add(0); triangles.Add(i-1); triangles.Add(i); }
            panel.Mesh.Clear();
            panel.Mesh.SetVertices(vertices);
            panel.Mesh.SetUVs(0,uv);
            panel.Mesh.SetColors(colors);
            panel.Mesh.SetTriangles(triangles,0);
            panel.Rim.enabled=kind==LabSprite.Glass;
            if (panel.Rim.enabled)
            {
                panel.Rim.loop=true;
                panel.Rim.widthMultiplier=.026f;
                panel.Rim.startColor=panel.Rim.endColor=new Color(.55f,.91f,1f,.84f);
                Outline(panel.Rim,polygon);
            }
        }
        private static void Outline(LineRenderer line,Vector2[] polygon)
        {
            line.positionCount=polygon.Length;
            for (int i=0;i<polygon.Length;i++) line.SetPosition(i,polygon[i]);
        }
        private void Accent(Sprite sprite,Vector2 p,float rotation,Vector2 size,string layer)
        {
            if (accentCount==accents.Count)
                accents.Add(VisualGeometry.Child(root,"Lab detail").gameObject.AddComponent<SpriteRenderer>());
            var s=accents[accentCount++];
            s.sprite=sprite; s.enabled=true; s.sortingLayerName=layer; s.sortingOrder=1;
            s.transform.SetPositionAndRotation(p,Quaternion.Euler(0,0,rotation));
            s.transform.localScale=new Vector3(size.x,size.y,1);
        }
        private void RefreshArt()
        {
            accentCount=0;
            grid.size=GridSize;
            grid.transform.position=Vector3.zero;
            guides.Begin(); selection.Begin();
            guides.Segment(new Vector2(-GridSize.x*.5f,0),new Vector2(GridSize.x*.5f,0),new Color(.35f,.48f,.7f,.52f),.012f);
            guides.Segment(new Vector2(0,-GridSize.y*.5f),new Vector2(0,GridSize.y*.5f),new Color(.35f,.48f,.7f,.52f),.012f);
            int active=0;
            foreach (var s in sim.Surfaces)
            {
                var polygon=s.GetWorldConvexPolygon();
                if (polygon.Length<3) continue;
                var p=active==panels.Count ? AddPanel() : panels[active];
                active++;
                DrawPanel(p,s,polygon);
                if (sim.Selected && s.gameObject==sim.Selected.gameObject)
                {
                    var outline=selection.Take(new Color(.63f,1f,.94f,.93f),.044f);
                    outline.loop=true;
                    Outline(outline,polygon);
                }
            }
            for (int i=active;i<panels.Count;i++) panels[i].Renderer.enabled=panels[i].Rim.enabled=false;
            foreach (var e in sim.Emitters)
            {
                var spec=e.ToEmitterSpec();
                Accent(art.GetSprite(LabSprite.Emitter,spec.Color),spec.Origin-spec.Direction*.33f,
                    VisualGeometry.Angle(spec.Direction),new Vector2(.76f,.52f),LuminaSorting.Optics);
            }
            foreach (var optic in sim.Optics) DrawLimits(optic);
            for (int i=accentCount;i<accents.Count;i++) accents[i].enabled=false;
            guides.End(); selection.End();
        }
        private void DrawLimits(InteractableOptic optic)
        {
            var c=optic.Constraints;
            if (c.MoveMode==MoveConstraintMode.Rail)
            {
                guides.Dashes(c.RailStart,c.RailEnd,Guide);
                var node=art.GetSprite(LabSprite.RailNode);
                Accent(node,c.RailStart,0,Vector2.one*.17f,LuminaSorting.Constraints);
                Accent(node,c.RailEnd,0,Vector2.one*.17f,LuminaSorting.Constraints);
            }
            else if (c.MoveMode==MoveConstraintMode.Area)
            {
                Vector2 a=c.AreaMin,b=c.AreaMax,ab=new Vector2(a.x,b.y),ba=new Vector2(b.x,a.y);
                guides.Dashes(a,ba,Guide); guides.Dashes(ba,b,Guide); guides.Dashes(b,ab,Guide); guides.Dashes(ab,a,Guide);
            }
            if (c.CanRotate && c.HasLimitedArc)
            {
                Vector2 center=optic.transform.position;
                float radius=optic.Shape ? ((Vector2)optic.Shape.bounds.extents).magnitude+.13f : .55f;
                VisualGeometry.Arc(guides.Take(Gold,.022f),center,radius,c.MinAngleDeg,c.ArcDegrees,48);
                guides.Segment(center,center+radius*VisualGeometry.Unit(c.MinAngleDeg),Gold,.014f);
                guides.Segment(center,center+radius*VisualGeometry.Unit(c.MaxAngleDeg),Gold,.014f);
            }
        }

        /// <summary>选取距离参考姿态最远的元件，显示虚线轮廓并记录提示使用。</summary>
        public InteractableOptic ShowHint()
        {
            if (!isActiveAndEnabled || !sim || !sim.isActiveAndEnabled) return null;
            InteractableOptic best=null;
            float largest=.0001f;
            foreach (var optic in sim.Optics)
            {
                var goal=optic.SolutionPose;
                float radius=optic.Shape ? ((Vector2)optic.Shape.bounds.extents).magnitude : .5f;
                float error=Vector2.Distance(optic.Pose.Position,goal.Position)+radius*Mathf.Abs(Mathf.DeltaAngle(optic.Pose.AngleDeg,goal.AngleDeg))*Mathf.Deg2Rad;
                if (error>largest) { largest=error; best=optic; }
            }
            ShowHint(best);
            return best;
        }
        public void ShowHint(InteractableOptic target)
        {
            ClearHint();
            if (!isActiveAndEnabled || !sim || !sim.isActiveAndEnabled || !target || target.Simulation!=sim) return;
            hint=target;
            sim.Rules.MarkHintUsed();
            CacheGhost();
            DrawGhost();
        }
        public void ClearHint()
        {
            hint=null;
            ghostVertices.Clear();
            if (ghost!=null && root) { ghost.Begin(); ghost.End(); }
        }
        private void CacheGhost()
        {
            var p=hint.GetComponent<OpticalSurfaceBehaviour>().GetWorldConvexPolygon();
            var pose=hint.Pose;
            var goal=hint.SolutionPose;
            var rotate=Quaternion.Euler(0,0,goal.AngleDeg-pose.AngleDeg);
            ghostVertices.Clear();
            foreach (var vertex in p) ghostVertices.Add(goal.Position+(Vector2)(rotate*(vertex-pose.Position)));
        }
        private void DrawGhost()
        {
            var tint=new Color(.49f,.96f,1,.52f+.21f*Mathf.Sin(Time.unscaledTime*3));
            ghost.Begin();
            for (int i=0;i<ghostVertices.Count;i++)
            {
                ghost.Dashes(ghostVertices[i],ghostVertices[(i+1)%ghostVertices.Count],tint,.037f);
            }
            ghost.End();
        }
    }
}
