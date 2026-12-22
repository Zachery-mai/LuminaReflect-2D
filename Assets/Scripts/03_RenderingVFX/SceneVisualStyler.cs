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
        public Vector2 GridSize=new Vector2(36,22);
        private static readonly Color Guide=new Color(.91f,.76f,.47f,.62f), Gold=new Color(1,.78f,.38f,.88f);
        private static readonly int LightCountId=Shader.PropertyToID("_LightCount");
        private static readonly int LightPosId=Shader.PropertyToID("_LightPos");
        private static readonly int LightColorId=Shader.PropertyToID("_LightColor");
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
        private readonly Vector4[] lightPositions=new Vector4[16];
        private readonly Vector4[] lightColors=new Vector4[16];
        private MaterialPropertyBlock backdropBlock;
        private LaserSimulationManager sim;
        private LaserBeamRenderer beams;
        private ProceduralSpriteFactory art;
        private Transform root;
        private SpriteRenderer grid;
        private StrokePool guides,selection,ghost,auras;
        private InteractableOptic hint;
        private OpticPose hintPose;
        private int accentCount;
        private bool dirty;

        private void OnEnable()
        {
            sim=GetComponent<LaserSimulationManager>();
            beams=GetComponent<LaserBeamRenderer>();
            art=GetComponent<ProceduralSpriteFactory>();
            if (!root)
            {
                root=VisualGeometry.Child(transform,"Optics laboratory");
                grid=VisualGeometry.Child(root,"Astral backdrop").gameObject.AddComponent<SpriteRenderer>();
                grid.sprite=art.GetSprite(LabSprite.Grid);
                grid.sharedMaterial=art.BackdropMaterial;
                grid.drawMode=SpriteDrawMode.Simple;
                grid.sortingLayerName=LuminaSorting.Background;
                backdropBlock=new MaterialPropertyBlock();
                guides=new StrokePool(root,art.SolidMaterial,LuminaSorting.Constraints);
                auras=new StrokePool(root,art.BeamMaterial,LuminaSorting.Constraints);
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
            UpdateInteractiveAuras();
            UpdateBackdropLights();
        }

        private static LabSprite ShapeArt(OpticalSurfaceBehaviour s)
        {
            switch (s.SurfaceType)
            {
                case OpticalSurfaceType.PlaneMirror: return LabSprite.Mirror;
                case OpticalSurfaceType.CurvedMirror: return LabSprite.CurvedMirror;
                case OpticalSurfaceType.BeamSplitter: return LabSprite.Splitter;
                case OpticalSurfaceType.ColorFilter: return LabSprite.Filter;
                case OpticalSurfaceType.RefractiveBlock: return LabSprite.Glass;
                case OpticalSurfaceType.OpticalSwitch: return LabSprite.Switch;
                case OpticalSurfaceType.Receiver: return LabSprite.Receiver;
                case OpticalSurfaceType.Hazard: return LabSprite.Hazard;
                case OpticalSurfaceType.Portal: return LabSprite.Portal;
                case OpticalSurfaceType.GravityWell: return LabSprite.GravityWell;
                case OpticalSurfaceType.EnergyAmplifier: return LabSprite.Amplifier;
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
            Vector2 up=kind==LabSprite.Mirror || kind==LabSprite.Splitter || kind==LabSprite.CurvedMirror || kind==LabSprite.Portal
                ? surface.ReflectiveNormal : (Vector2)surface.transform.up;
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
            panel.Rim.enabled=kind==LabSprite.Glass || kind==LabSprite.Hazard;
            if (panel.Rim.enabled)
            {
                panel.Rim.loop=true;
                panel.Rim.widthMultiplier=kind==LabSprite.Hazard ? .032f : .026f;
                panel.Rim.startColor=panel.Rim.endColor=kind==LabSprite.Hazard ?
                    new Color(1f,.26f,.32f,.90f) : new Color(.55f,.91f,1f,.84f);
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
            grid.transform.position=Vector3.zero;
            grid.transform.localScale=new Vector3(GridSize.x,GridSize.y,1f);
            guides.Begin(); selection.Begin();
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
            DrawSwitchGateLinks();
            DrawPortalLinks();
            for (int i=accentCount;i<accents.Count;i++) accents[i].enabled=false;
            guides.End(); selection.End();
        }
        private void DrawPortalLinks()
        {
            for (int i=0;i<sim.Surfaces.Count;i++)
            {
                var a=sim.Surfaces[i];
                if (a.SurfaceType!=OpticalSurfaceType.Portal) continue;
                for (int j=i+1;j<sim.Surfaces.Count;j++)
                {
                    var b=sim.Surfaces[j];
                    if (b.SurfaceType!=OpticalSurfaceType.Portal || b.LinkId!=a.LinkId) continue;
                    guides.Dashes(a.transform.position,b.transform.position,new Color(.68f,.48f,1f,.45f),.022f);
                }
            }
        }
        private void DrawSwitchGateLinks()
        {
            if (sim.Gates.Count==0 || sim.Switches.Count==0) return;
            foreach (var gate in sim.Gates)
            {
                if (gate.SwitchIds==null) continue;
                Vector2 gatePos=gate.transform.position;
                foreach (int id in gate.SwitchIds)
                {
                    OpticalSwitch found=null;
                    foreach (var sw in sim.Switches) if (sw.SwitchId==id) { found=sw; break; }
                    if (!found) continue;
                    Vector2 swPos=found.transform.position;
                    Vector2 elbow=new Vector2(gatePos.x,swPos.y);
                    Color tint=found.IsActive ? new Color(.35f,1f,.86f,.72f) : new Color(1f,.68f,.24f,.38f);
                    float w=found.IsActive ? .026f : .016f;
                    if ((elbow-swPos).sqrMagnitude>.04f && (gatePos-elbow).sqrMagnitude>.04f)
                    {
                        guides.Dashes(swPos,elbow,tint,w);
                        guides.Dashes(elbow,gatePos,tint,w);
                    }
                    else guides.Dashes(swPos,gatePos,tint,w);
                }
            }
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
        public InteractableOptic ShowHint() => ShowHintFor(null);

        /// <summary>允许上层按所选路线提供候选姿态，不改动当前布局或默认解。</summary>
        public InteractableOptic ShowHintFor(System.Func<InteractableOptic,OpticPose> resolve)
        {
            if (!isActiveAndEnabled || !sim || !sim.isActiveAndEnabled) return null;
            InteractableOptic best=null;
            OpticPose pose=default;
            float largest=.0001f;
            foreach (var optic in sim.Optics)
            {
                var goal=resolve == null ? optic.SolutionPose : resolve(optic);
                float radius=optic.Shape ? ((Vector2)optic.Shape.bounds.extents).magnitude : .5f;
                float error=Vector2.Distance(optic.Pose.Position,goal.Position)+radius*Mathf.Abs(Mathf.DeltaAngle(optic.Pose.AngleDeg,goal.AngleDeg))*Mathf.Deg2Rad;
                if (error>largest) { largest=error; best=optic; pose=goal; }
            }
            ShowHint(best,pose);
            return best;
        }
        public void ShowHint(InteractableOptic target) => ShowHint(target,target ? target.SolutionPose : default);

        /// <summary>按照当前阶段指定姿态显示提示，不改变元件原有参考解。</summary>
        public void ShowHint(InteractableOptic target,OpticPose pose)
        {
            ClearHint();
            if (!isActiveAndEnabled || !sim || !sim.isActiveAndEnabled || !target || target.Simulation!=sim) return;
            hint=target;
            hintPose=pose;
            sim.Rules.MarkHintUsed();
            CacheGhost();
            DrawGhost();
        }
        public void ClearHint()
        {
            hint=null;
            hintPose=default;
            ghostVertices.Clear();
            if (ghost!=null && root) { ghost.Begin(); ghost.End(); }
        }
        private void CacheGhost()
        {
            var p=hint.GetComponent<OpticalSurfaceBehaviour>().GetWorldConvexPolygon();
            var pose=hint.Pose;
            var goal=hintPose;
            var rotate=Quaternion.Euler(0,0,goal.AngleDeg-pose.AngleDeg);
            ghostVertices.Clear();
            foreach (var vertex in p) ghostVertices.Add(goal.Position+(Vector2)(rotate*(vertex-pose.Position)));
        }
        private void UpdateInteractiveAuras()
        {
            if (auras==null) return;
            auras.Begin();
            if (sim && sim.isActiveAndEnabled)
            {
                float t=Time.unscaledTime;
                foreach (var optic in sim.Optics)
                {
                    if (!optic || !optic.isActiveAndEnabled) continue;
                    bool sel=optic==sim.Selected;
                    bool hov=optic.IsHovered;
                    float breathe=.20f+.12f*Mathf.Sin(t*2.6f+optic.OpticId);
                    Vector2 center=optic.transform.position;
                    float baseR=optic.Shape ? Mathf.Max(.48f,((Vector2)optic.Shape.bounds.extents).magnitude+.10f) : .55f;
                    Color tint=sel ? new Color(.36f,.96f,.92f,.52f) : hov ? new Color(1f,.85f,.52f,.46f) : new Color(.92f,.76f,.46f,breathe);
                    var ring=auras.Take(tint,sel ? .038f : .024f);
                    ring.loop=true;
                    VisualGeometry.Arc(ring,center,baseR+(sel ? .04f*Mathf.Sin(t*5f) : 0f),0,360,36);
                }
            }
            auras.End();
        }
        private void UpdateBackdropLights()
        {
            if (!grid || backdropBlock==null) return;
            int n=0;
            void AddLight(Vector2 p,Color c,float radius,float intensity)
            {
                if (n>=16) return;
                lightPositions[n]=new Vector4(p.x,p.y,radius,intensity);
                lightColors[n]=new Vector4(c.r,c.g,c.b,1f);
                n++;
            }
            if (sim && sim.isActiveAndEnabled)
            {
                for (int i=0;i<sim.Emitters.Count;i++)
                {
                    var e=sim.Emitters[i];
                    if (!e.IsOn || e.Color==LaserColor.None) continue;
                    AddLight(e.ToEmitterSpec().Origin,e.Color.ToUnityColor(),2.1f,0.95f);
                }
                bool mask=beams && beams.MaskLiveHits;
                var trace=mask ? null : sim.LastResult;
                if (trace!=null)
                {
                    for (int i=0;i<trace.Segments.Count && n<14;i++)
                    {
                        var s=trace.Segments[i];
                        if (!s.DidHit) continue;
                        bool bright=s.HitSurfaceType==OpticalSurfaceType.PlaneMirror || s.HitSurfaceType==OpticalSurfaceType.BeamSplitter ||
                            s.HitSurfaceType==OpticalSurfaceType.Receiver || s.HitSurfaceType==OpticalSurfaceType.Hazard;
                        if (!bright) continue;
                        Color c=s.HitSurfaceType==OpticalSurfaceType.Hazard ? new Color(1f,.18f,.26f) : s.Color.ToUnityColor();
                        AddLight(s.EndPoint,c,s.HitSurfaceType==OpticalSurfaceType.Hazard ? 2.4f : 1.75f,
                            s.HitSurfaceType==OpticalSurfaceType.Hazard ? 1.25f : 0.72f*Mathf.Clamp01(s.Energy+.25f));
                    }
                }
                for (int i=0;!mask && i<sim.Receivers.Count && n<16;i++)
                {
                    var r=sim.Receivers[i];
                    if (r.ChargeProgress>.05f)
                        AddLight(r.transform.position,r.RequiredColor==LaserColor.None ? Color.cyan : r.RequiredColor.ToUnityColor(),
                            2.5f,0.65f+0.75f*r.ChargeProgress);
                }
            }
            backdropBlock.SetFloat(LightCountId,n);
            backdropBlock.SetVectorArray(LightPosId,lightPositions);
            backdropBlock.SetVectorArray(LightColorId,lightColors);
            grid.SetPropertyBlock(backdropBlock);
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
