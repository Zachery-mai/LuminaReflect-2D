// Module 3: 光束渲染与场景美术 (翟子璇)
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>探索雾幕保留光束经过的区域。描星时用星芒、虚线和金环区分已刻星点、下一笔与预览。</summary>
    public sealed class SurveyField : System.IDisposable
    {
        private const int W=112,H=60;
        private readonly Transform root;
        private readonly StrokePool ink;
        private readonly Vector2[] stars;
        private readonly SpriteRenderer[] rays,glows;
        private readonly Mesh veil;
        private readonly Vector3[] grid;
        private readonly float[] fog, opacity;
        private readonly Color32[] colors;
        private static readonly Color Amber=new Color(1,.77f,.32f);
        private static readonly Color Cyan=new Color(.31f,.94f,1);
        private static readonly Color Teal=new Color(.39f,1,.62f);
        private static readonly Color Lilac=new Color(.71f,.62f,1);

        public SurveyField(ProceduralSpriteFactory art, Vector2[] points,bool night)
        {
            stars=points;
            root=VisualGeometry.Child(art.transform,"Starlight survey");
            root.position=Vector3.zero;
            ink=new StrokePool(root,art.SolidMaterial,LuminaSorting.VFX);
            rays=new SpriteRenderer[stars.Length];
            glows=new SpriteRenderer[stars.Length];
            SpriteRenderer Gem(int i, LabSprite kind)
            {
                var node=VisualGeometry.Child(root,"Survey star "+(i+1));
                var sprite=node.gameObject.AddComponent<SpriteRenderer>();
                sprite.sprite=art.GetSprite(kind);
                sprite.sharedMaterial=art.AdditiveMaterial;
                sprite.sortingLayerName=LuminaSorting.VFX;
                node.position=stars[i];
                return sprite;
            }
            for(int i=0;i<stars.Length;i++)
            {
                rays[i]=Gem(i,LabSprite.Star);
                glows[i]=Gem(i,LabSprite.Glow);
            }
            if (!night) return;
            var screen=VisualGeometry.Child(root,"Night");
            veil=new Mesh{name="Revealed corridors"};
            veil.MarkDynamic();
            screen.gameObject.AddComponent<MeshFilter>().sharedMesh=veil;
            var renderer=screen.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=art.SolidMaterial;
            renderer.sortingLayerName=LuminaSorting.Optics;
            renderer.sortingOrder=100;
            grid=new Vector3[(W+1)*(H+1)];
            colors=new Color32[grid.Length];
            fog=new float[grid.Length];
            opacity=new float[grid.Length];
            var tri=new int[W*H*6];
            int cursor=0;
            for(int y=0;y<=H;y++)
            for(int x=0;x<=W;x++)
            {
                int v=y*(W+1)+x;
                var p=new Vector2((x-W/2)*.15f,(y-H/2)*.15f);
                grid[v]=p;
                fog[v]=Mathf.Clamp01((Vector2.Distance(p,new Vector2(-3.8f,0))-.88f)*1.55f);
                // 用两层连续噪声刻出星云边缘，边界渐隐避免出现遮挡黑框。
                float clouds=Mathf.PerlinNoise(11+p.x*.64f,27+p.y*.61f);
                float mist=Mathf.PerlinNoise(p.x*1.65f+21,p.y*1.6f+35);
                float edge=Mathf.Min(8.35f-Mathf.Abs(p.x),4.48f-Mathf.Abs(p.y));
                opacity[v]=Mathf.SmoothStep(0,1,(edge+clouds*.5f-.18f)/.94f)*
                    Mathf.Clamp01(.55f+clouds*.48f+mist*.18f);
                if (x==W || y==H) continue;
                tri[cursor++]=v;tri[cursor++]=v+W+1;tri[cursor++]=v+1;
                tri[cursor++]=v+1;tri[cursor++]=v+W+1;tri[cursor++]=v+W+2;
            }
            veil.vertices=grid;
            veil.triangles=tri;
        }

        /// <summary>每个采样点保留与历次光段的最小距离，扫描波临时降低雾幕的不透明度。</summary>
        private void Explore(RayTraceResult trace,float wave,int found)
        {
            float scan=Mathf.Clamp01(wave*1.25f);
            for(int i=0;i<grid.Length;i++)
            {
                Vector2 p=grid[i];
                if(fog[i]>0)
                foreach(var s in trace.Segments)
                {
                    Vector2 u=p-s.StartPoint;
                    float length=Vector2.Dot(s.EndPoint-s.StartPoint,s.Direction);
                    float d=(u-s.Direction*Mathf.Clamp(Vector2.Dot(u,s.Direction),0,length)).sqrMagnitude;
                    fog[i]=Mathf.Min(fog[i],Mathf.Clamp01((d-.36f)*.65f));
                }
                float shadow=opacity[i]*fog[i]*(found>0?.32f:.99f)*(1-.96f*scan);
                colors[i]=new Color32(0,1,5,(byte)(255*shadow));
            }
            veil.colors32=colors;
        }

        private static void Tint(SpriteRenderer renderer,Color tint,float size)
        {
            renderer.color=tint;
            renderer.transform.localScale=Vector3.one*size/renderer.sprite.bounds.size.x;
        }

        public void Refresh(RayTraceResult trace,float t,float wave,int found,bool preview,bool aiming)
        {
            ink.Begin();
            if (veil)
            {
                Explore(trace,wave,found);
                if (wave>2.65f) VisualGeometry.Arc(ink.Take(new Color(.3f,1,1,.35f),.025f),
                    new Vector2(-3.8f,0),10f*(3.8f-wave),0,360,96);
            }
            for (int i=0;i<stars.Length;i++)
            {
                var p=stars[i];
                bool done=i<found, active=i==found;
                var color=done?Cyan:active?(aiming?Teal:Amber):Lilac;
                float pulse=.5f+.5f*Mathf.Sin(3*t+i);
                float opacity=!active&&!done?.58f:1;
                if (veil && active && !aiming && wave<=0) opacity=.22f+.12f*pulse;
                Tint(rays[i],color*opacity,(active?.98f:.69f)+pulse*.15f);
                Tint(glows[i],color*(active?.53f:.28f),active?1.9f:1.28f);
                if (active && (!veil || wave>0 || aiming))
                {
                    for(int k=0;k<4;k++) VisualGeometry.Arc(ink.Take(color,.024f),p,.43f,30*t+k*90,61,16);
                }
                else if(done) VisualGeometry.Arc(ink.Take(color,.018f),p,.26f,0,360,36);
                if (i==0) continue;
                var a=stars[i-1];
                if (done || (active && aiming) || (i==4 && found==4 && trace.HitSummaries.ContainsKey(80)))
                {
                    ink.Segment(a,p,new Color(.12f,.73f,1,.16f),.12f);
                    ink.Segment(a,p,Cyan,.025f);
                }
                else if (preview || active)
                    ink.Dashes(a,p,new Color(.95f,.79f,.54f,active?.67f:.31f));
            }
            ink.End();
        }

        public void Dispose()
        {
            if (root) { root.gameObject.SetActive(false); Object.Destroy(root.gameObject); }
            if (veil) Object.Destroy(veil);
        }
    }
}
