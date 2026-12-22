// Module 3: 光束渲染与场景美术 (翟子璇)
using Lumina.GameplayLogic.ShadowTide;
using Lumina.OpticsCore;
using Lumina.OpticsCore.ShadowTide;
using UnityEngine;

namespace Lumina.RenderingVFX.ShadowTide
{
    /// <summary>批绘制实体、软暗雾、光路和数学层；所有图层独占的网格及材质随模式释放。</summary>
    public sealed class ShadowTideRenderer : MonoBehaviour
    {
        static readonly Color Cyan = new Color(.24f,.94f,.96f), Gold = new Color(1,.74f,.35f),
            Violet = new Color(.69f,.4f,1), Silver = new Color(.82f,.91f,1);
        TideMeshBatch ground, figures, fog, beams, math;
        TideMeshBatch guide;
        Transform guideRoot;
        Material flat, additive;
        const int NX = 89, NY = 53;
        const float DX = 28f/(NX-1), DY = 16.4f/(NY-1);
        readonly float[] light = new float[NX*NY];
        readonly Vector2[] positions = new Vector2[NX*NY], ripple = new Vector2[NX*NY];
        readonly Color32[] fogColors = new Color32[NX*NY];

        public void Initialize()
        {
            var sprite = Shader.Find("Sprites/Default");
            var glow = Shader.Find("Lumina/LaserBeam2D");
            if (!sprite || !sprite.isSupported)
            {
                var fallback = gameObject.AddComponent<SpriteRenderer>();
                if (fallback.sharedMaterial) sprite = fallback.sharedMaterial.shader;
                fallback.enabled = false;
                Release(fallback);
            }
            if (!glow || !glow.isSupported) glow = sprite;
            if (!sprite || !sprite.isSupported) sprite = glow;
            flat = new Material(sprite); additive = new Material(glow);
            ground = new TideMeshBatch(transform,"可见性扇形",flat,10);
            figures = new TideMeshBatch(transform,"异象与光学器件",flat,11);
            fog = new TideMeshBatch(transform,"暗影浓雾",flat,12);
            beams = new TideMeshBatch(transform,"光束矩阵",additive,13);
            math = new TideMeshBatch(transform,"数学图层",flat,14);
            guideRoot=VisualGeometry.Child(transform,"战术幽灵");
            guide=new TideMeshBatch(guideRoot,"推荐摆放圈与朝向",additive,15);
            for (int y=0; y<NY; y++)
                for (int x=0; x<NX; x++)
                {
                    int cell=y*NX+x;
                    positions[cell]=new Vector2(x*DX-14,y*DY-8.2f);
                    float phase=x*.22f+y*.13f;
                    ripple[cell]=new Vector2(Mathf.Sin(phase),Mathf.Cos(phase));
                    int i=fog.Vertex(positions[cell],Color.clear);
                    if (x>0 && y>0) { fog.Triangle(i-NX-1,i-NX,i); fog.Triangle(i-NX-1,i,i-1); }
                }
            fog.Upload();
        }

        /// <summary>先采样母核径向扇，再仅在每条走廊及波环的包围盒内合成照度，避开全屏逐束查询。</summary>
        void Fog(ShadowVisibility2DSolver solver,float time)
        {
            System.Array.Clear(light,0,light.Length);
            Vector2 sight=Vector2.one*ShadowVisibility2DSolver.SightRadius;
            Range(-sight,sight,out int left,out int right,out int bottom,out int top);
            for (int y=bottom; y<=top; y++)
                for (int x=left; x<=right; x++) light[y*NX+x]=solver.CoreIntensity(positions[y*NX+x]);
            foreach (var c in solver.Corridors)
            {
                Vector2 margin=Vector2.one*c.HalfWidth;
                Range(Vector2.Min(c.Start,c.End)-margin, Vector2.Max(c.Start,c.End)+margin,
                    out int x0,out int x1,out int y0,out int y1);
                for (int y=y0;y<=y1;y++)
                    for (int x=x0;x<=x1;x++) light[y*NX+x]=Mathf.Max(light[y*NX+x],c.Intensity(positions[y*NX+x]));
            }
            foreach (var p in solver.Pulses)
            {
                Vector2 margin=Vector2.one*(p.Radius+.5f);
                Range(p.Center-margin,p.Center+margin,out int x0,out int x1,out int y0,out int y1);
                for (int y=y0;y<=y1;y++)
                    for (int x=x0;x<=x1;x++) light[y*NX+x]=Mathf.Max(light[y*NX+x],p.Intensity(positions[y*NX+x]));
            }
            Vector2 phaseOffset=new Vector2(Mathf.Cos(time*.6f),Mathf.Sin(time*.6f));
            for (int y=0;y<NY;y++)
            {
                float wave=Mathf.Sin(y*.26f-time*.8f);
                for (int x=0;x<NX;x++)
                {
                    int i=y*NX+x;
                    byte mist=(byte)(14+5*wave+3*Vector2.Dot(ripple[i],phaseOffset));
                    fogColors[i]=new Color32(8,11,mist,(byte)(220*(1-Mathf.SmoothStep(0,1,light[i]))));
                }
            }
            fog.Mesh.colors32=fogColors;
        }

        static void Range(Vector2 lo,Vector2 hi,out int x0,out int x1,out int y0,out int y1)
        {
            x0=Mathf.Max(0,Mathf.CeilToInt((lo.x+14)/DX)); x1=Mathf.Min(NX-1,Mathf.FloorToInt((hi.x+14)/DX));
            y0=Mathf.Max(0,Mathf.CeilToInt((lo.y+8.2f)/DY)); y1=Mathf.Min(NY-1,Mathf.FloorToInt((hi.y+8.2f)/DY));
        }

        public void Draw(ShadowTideCampaign sim,bool overlay,int selected)
        {
            var field=sim.Field;
            ground.Clear(); figures.Clear(); beams.Clear(); math.Clear();
            var polygon=field.Visibility.Polygon;
            int center=ground.Vertex(Vector2.zero,new Color(.06f,.21f,.29f));
            for (int i=0;i<polygon.Count;i++) ground.Vertex(polygon[i],new Color(.022f,.047f,.09f));
            for (int i=0;i<polygon.Count;i++) ground.Triangle(center,i+1,1+(i+1)%polygon.Count);
            foreach (var s in field.Surfaces)
                if (s.Kind==TideOptic.Pillar) figures.Line(s.A,s.B,.24f,Silver*.65f);
            figures.Ring(Vector2.zero,.54f,28,.08f,Cyan);
            figures.Ring(Vector2.zero,.78f,32,.035f,Gold,sim.Time*15,285);
            figures.Ring(Vector2.zero,.26f,6,.04f,Silver,sim.Aim,360,true);
            foreach (var ray in sim.Sources)
                figures.Line(ray.Direction*.38f,ray.Direction*.83f,.15f,ray.Color.ToUnityColor());
            for (int i=0;i<field.Relics.Count;i++) DrawRelic(field.Relics[i],i==selected);
            foreach (var a in field.Anomalies) DrawEnemy(a,sim.Time);
            foreach (var p in field.Pulses) figures.Ring(p.Center,p.Radius,52,.12f,Cyan);
            foreach (var burst in field.Bursts)
                for (int k=0;k<8;k++)
                {
                    var d=TideMeshBatch.Dir(k*45+17);
                    figures.Line(burst.Position+d*(.2f+burst.Age*2),burst.Position+d*(.42f+burst.Age*2),
                        .08f*(1-burst.Age/.61f),Gold);
                }
            foreach (var s in field.Tracer.Segments)
            {
                Color color=s.Ray.Color.ToUnityColor();
                color.a=.5f; beams.Line(s.Ray.Origin,s.End,.19f+.06f*s.Ray.Energy,color);
                beams.Line(s.Ray.Origin,s.End,.055f,Color.Lerp(color,Color.white,.7f));
            }
            if (overlay) MathLayer(field);
            Fog(field.Visibility,sim.Time);
            ground.Upload(); figures.Upload(); beams.Upload(); math.Upload();
        }

        /// <summary>在推荐位姿叠画光晕、镀膜方向箭头及安装圈。</summary>
        public void DrawGuide(ShadowTideCampaign sim,bool visible,int selected,int choice)
        {
            guideRoot.gameObject.SetActive(visible && !sim.Victory && !sim.Defeated);
            if (!guideRoot.gameObject.activeSelf) return;
            sim.GuidePose(selected,choice,out var center,out float angle);
            Vector2 n=TideMeshBatch.Dir(angle), t=Vector2.Perpendicular(n);
            guide.Clear();
            guide.Ring(center,.93f,36,.19f,new Color(.25f,.94f,1,.25f));
            guide.Ring(center,.93f,36,.045f,Cyan);
            Vector2 tip=center+n*.82f;
            guide.Line(center,tip,.065f,Gold);
            guide.Line(tip,tip-n*.28f+t*.18f,.065f,Gold);
            guide.Line(tip,tip-n*.28f-t*.18f,.065f,Gold);
            guide.Upload();
        }

        void DrawRelic(TideRelic r,bool selected)
        {
            Vector2 p=r.Position,n=TideMeshBatch.Dir(r.Angle),t=Vector2.Perpendicular(n);
            if (selected) figures.Ring(p,.98f,32,.055f,Gold);
            figures.Line(p-t*.82f,p+t*.82f,.06f,Silver);
            switch (r.Kind)
            {
                case TideOptic.SpinningBeaconMirror:
                    figures.Ring(p,.39f,14,.06f,Cyan,r.Angle,255); figures.Line(p,p+n*.55f,.08f,Cyan); break;
                case TideOptic.ResonanceAmplifier:
                    for(int i=-1;i<=1;i++) figures.Line(p+n*i*.18f-t*.32f,p+n*i*.18f+t*.32f,.08f,Gold);
                    break;
                case TideOptic.NewtonDispersionPrism:
                    figures.Ring(p,.53f,3,.07f,Silver,r.Angle);
                    for(int i=0;i<3;i++) figures.Line(p,p+ShadowSpatialGridTracer.Rotate(n,(i-1)*18)*.64f,.05f,((LaserColor)(1<<i)).ToUnityColor());
                    break;
                case TideOptic.HalfSilveredSplitter:
                    figures.Line(p,p+n*.49f,.09f,Cyan); figures.Line(p,p-n*.49f,.045f,Gold); break;
                case TideOptic.PulseCapacitorTower:
                    figures.Ring(p,.45f,22,.06f,Cyan); figures.Ring(p,.16f+.16f*Mathf.Clamp01(r.Charge),16,.05f,Gold); break;
                case TideOptic.RedshiftScorchFilter:
                case TideOptic.EmeraldPhaseFilter:
                case TideOptic.DeepBluePierceFilter:
                    int channel=(int)r.Kind-(int)TideOptic.RedshiftScorchFilter;
                    var tint=((LaserColor)(1<<channel)).ToUnityColor();
                    figures.Ring(p,.48f,4,.075f,tint,r.Angle);
                    for (int k=0;k<=channel;k++) figures.Line(p+t*((k-channel*.5f)*.14f)-n*.16f,p+t*((k-channel*.5f)*.14f)+n*.16f,.055f,tint);
                    break;
                case TideOptic.QuantumWormholePair:
                    figures.Ring(p,.48f,24,.075f,Violet); figures.Ring(p,.3f,16,.05f,Cyan,r.Angle,255); break;
                case TideOptic.ConcaveCannonMirror:
                    figures.Ring(p+n*.65f,.72f,16,.10f,Gold,r.Angle+132,96); break;
                case TideOptic.StarburstOctaCluster:
                    for(int i=0;i<8;i++) figures.Line(p,p+TideMeshBatch.Dir(r.Angle+45*i)*.5f,.065f,Violet);
                    break;
                case TideOptic.ShieldRechargePrism:
                    figures.Ring(p,.47f,6,.07f,Cyan,r.Angle); figures.Line(p-n*.23f,p+n*.23f,.10f,Gold);
                    figures.Line(p-t*.23f,p+t*.23f,.10f,Gold); break;
            }
        }

        void DrawEnemy(TideAnomaly a,float time)
        {
            Vector2 p=a.Position,f=a.FacingDir;
            float angle=Mathf.Atan2(f.y,f.x)*Mathf.Rad2Deg;
            switch(a.Kind)
            {
                case AnomalyKind.StatueGargoyle:
                    figures.Ring(p,.52f,4,.08f,a.IsPetrified?Silver:Violet,angle);
                    if (a.IsPetrified)
                    {
                        Vector2 tangent=Vector2.Perpendicular(a.CrystalNormal)*.59f;
                        figures.Line(p-tangent,p+tangent,.10f,Cyan);
                    }
                    else
                        for(int side=-1;side<=1;side+=2)
                            figures.Line(p+f*.12f,p-f*.48f+Vector2.Perpendicular(f)*side*.6f,.16f,Violet);
                    break;
                case AnomalyKind.SilverShieldGuard:
                    figures.Ring(p-f*.19f,.28f,6,.06f,Gold,angle,360,true);
                    figures.Ring(p,.7f,16,.11f,Silver,angle-67,134); break;
                case AnomalyKind.GravityDevourer:
                    figures.Ring(p,.34f,20,.02f,Color.black,0,360,true);
                    figures.Ring(p,.59f,22,.09f,Violet,time*50,300);
                    figures.Ring(p,.83f,24,.06f,Gold,90,360*Mathf.Clamp01(a.Overload/a.OverloadThreshold)); break;
                case AnomalyKind.SpectralPhaseGhost:
                    Color c=a.PhaseColor.ToUnityColor(); c.a=a.Manifest?1:.62f;
                    p.y+=.08f*Mathf.Sin(time*4+p.x);
                    figures.Ring(p,.43f,18,.09f,c,0,180);
                    for(int k=-1;k<=1;k++) figures.Line(p+Vector2.right*k*.28f,p+new Vector2(k*.32f,-.35f+.09f*Mathf.Sin(time*5+k)),.09f,c);
                    break;
            }
        }

        void MathLayer(ShadowTideBattlefield field)
        {
            var grid=field.Tracer.Grid;
            for(int i=0;i<UniformSpatialGrid2D.Rows*UniformSpatialGrid2D.Columns;i++)
            {
                Vector2 p=UniformSpatialGrid2D.Min+new Vector2(i%15,i/15)*2;
                Color c=grid.Traversed(i)?new Color(.15f,.94f,.7f,.6f):grid.Occupied(i)?Gold:new Color(.35f,.5f,.7f,.32f);
                math.Line(p,p+Vector2.right*2,.018f,c); math.Line(p,p+Vector2.up*2,.018f,c);
                if(grid.Occupied(i)) math.Ring(p+Vector2.one,.08f,4,.025f,Gold);
            }
            foreach(var p in field.Visibility.Polygon)
            {
                math.Line(Vector2.zero,p,.012f,new Color(.2f,.9f,1,.3f));
                math.Ring(p,.034f,4,.02f,Cyan);
            }
            foreach(var s in field.Tracer.Segments)
                if(s.Surface>=0) math.Line(s.End,s.End+s.Normal*.66f,.054f,Gold);
        }

        static void Release(Object resource)
        {
            if (!resource) return;
            if (Application.isPlaying) Destroy(resource); else DestroyImmediate(resource);
        }
        public void Dispose()
        {
            Release(ground?.Mesh); Release(figures?.Mesh); Release(fog?.Mesh); Release(beams?.Mesh); Release(math?.Mesh);
            Release(guide?.Mesh); guide=null;
            Release(flat); Release(additive); ground=figures=fog=beams=math=null; flat=additive=null;
        }
        void OnDestroy() => Dispose();
    }
}
