// Module 3: 光束渲染与场景美术 (翟子璇)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>星舰、风暴和噬星者共享的动态彩色网格。飞船在光轨上方，敌方装甲在光路和交互层后方。</summary>
    public sealed class VoyageArena : IDisposable
    {
        private readonly Transform root;
        private readonly Mesh mesh;
        private readonly List<Vector3> points = new List<Vector3>(4096);
        private readonly List<Color32> colors = new List<Color32>(4096);
        private readonly List<int> indices = new List<int>(6144);
        private static readonly Color Gold=new Color(1,.8f,.42f);
        private static readonly Color Ice=new Color(.22f,.94f,1);
        private static readonly Color Rose=new Color(1,.19f,.31f);
        private static readonly Color Navy=new Color(.021f,.048f,.13f);
        private static readonly Color Violet=new Color(.51f,.33f,.96f);
        private static readonly Color Green=new Color(.22f,1,.64f);
        private Escort support;

        /// <summary>只记录本局支援舰的飞行轨迹，不在美术层判定镜面命中。</summary>
        private struct Escort
        {
            public Vector2 Start,Port,Mirror,Position;
            public float Life;
            public bool Active,Pending,Miss;
        }

        public VoyageArena(ProceduralSpriteFactory art,bool boss)
        {
            root=VisualGeometry.Child(art.transform,boss?"Stellar devourer":"Aurora interceptor");
            root.position=Vector3.zero;
            mesh=new Mesh {name=root.name};
            mesh.MarkDynamic();
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=art.SolidMaterial;
            renderer.sortingLayerName=boss?LuminaSorting.Background:LuminaSorting.VFX;
            renderer.sortingOrder=12;
        }

        public void Dispose()
        {
            if (root)
            {
                root.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(root.gameObject);
            }
            if (mesh) UnityEngine.Object.Destroy(mesh);
        }

        private void Flush()
        {
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            points.Clear();
            colors.Clear();
            indices.Clear();
        }
        private static Color Fade(Color c,float a) => new Color(c.r,c.g,c.b,Mathf.Clamp01(a));
        private static Vector2 Unit(float angle) => VisualGeometry.Unit(angle);
        private void Shape(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color start,Color end)
        {
            int n=points.Count;
            points.Add(a);points.Add(b);points.Add(c);points.Add(d);
            colors.Add(start);colors.Add(start);colors.Add(end);colors.Add(end);
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            indices.Add(n);indices.Add(n+2);indices.Add(n+3);
        }
        private void Edge(Vector2 a,Vector2 b,float width,Color color)
        {
            var side=Vector2.Perpendicular(b-a).normalized*(width*.5f);
            Shape(a-side,a+side,b+side,b-side,color,color);
        }
        private void Band(Vector2 p,float lo,float hi,float angle,float sweep,Color inner,Color outer)
        {
            int n=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(sweep)/5f));
            var ray=Unit(angle);
            for (int i=1;i<=n;i++)
            {
                var next=Unit(angle+sweep*i/n);
                Shape(p+ray*lo,p+next*lo,p+next*hi,p+ray*hi,inner,outer);
                ray=next;
            }
        }

        /// <summary>用四枚渐变三角形组成星芒，外层柔光沿四个方向渐隐。</summary>
        private void Star(Vector2 p,float radius,float alpha)
        {
            Band(p,0,radius*1.45f,0,360,Fade(Gold,.54f*alpha),Fade(Gold,0));
            var core=Fade(Color.white,alpha);
            for (int j=0;j<4;j++)
            {
                var dir=Unit(j*90f);
                var side=Vector2.Perpendicular(dir)*(.28f*radius);
                var tip=p+dir*radius;
                Shape(p-side,p+side,tip,tip,core,Fade(Gold,alpha));
            }
        }

        /// <summary>四个金色弧段同步收短，代表实际剩余操作时间。受减速影响的仅有计时弧，星芒保持呼吸。</summary>
        private void PrecisionCue(Vector2 p,float radius,float remaining,float t)
        {
            for (int i=0;i<4;i++)
            {
                float a=45+i*90;
                Band(p,radius-.045f,radius+.045f,a-39*remaining,78*remaining,Gold,Color.white);
                Band(p,radius,radius+.17f,a-39*remaining,78*remaining,Fade(Gold,.55f),Fade(Gold,0));
                Star(p+Unit(a)*radius,.24f+.048f*Mathf.Sin(t*13),1);
            }
        }

        /// <summary>收集成功时，星砂从实际穿环点或核心沿半径散开，并随距离渐隐。</summary>
        private void Starlight(Vector2 p,float scale,float life)
        {
            float radius=scale*(1.56f-life*life);
            for (int j=0;j<12;j++)
            {
                var dir=Unit(30*j+15);
                float d=radius*(j%2==0 ? 1.14f : .88f);
                Edge(p+dir*(d*.68f),p+dir*d,.023f,Fade(Gold,life*.7f));
                Star(p+dir*d,.12f+.07f*life,Mathf.Clamp01(2*life));
            }
        }

        /// <summary>沿跃迁瞬间的光轨切线展开箭羽，转角处不连直线，避免尾迹穿墙。
        /// 起点与落点各有一圈向外扩散的蓝紫色涟漪，区别于精准开盾的金色星芒。</summary>
        private void JumpWake(Ray2D[] trail,float life)
        {
            for (int i=0;i<trail.Length;i++)
            {
                var ray=trail[i];
                if (i==0 || i==trail.Length-1)
                {
                    float r=.38f+.68f*(1-life);
                    for (int j=0;j<6;j++)
                    {
                        float a=60*j+life*90;
                        Band(ray.origin,r,r+.07f,a,49,Fade(Color.white,life),Fade(Ice,life));
                        Band(ray.origin,r+.07f,r+.29f,a,49,Fade(Violet,life*.64f),Fade(Violet,0));
                    }
                    continue;
                }
                float u=i/(float)(trail.Length-1);
                float alpha=life*(.46f+.54f*u);
                var wing=Vector2.Perpendicular(ray.direction)*(.14f+.17f*u);
                var tip=ray.GetPoint(.09f);
                var basePoint=ray.GetPoint(-.11f);
                var hue=Fade(Color.Lerp(Violet,Ice,u),alpha);
                for (int s=-1;s<=1;s+=2)
                {
                    var p=basePoint+wing*s;
                    Edge(p,tip,.065f,hue);
                    Edge(p,tip,.018f,Fade(Color.white,alpha));
                    Edge(p,ray.GetPoint(-.32f)+wing*s,.025f,Fade(Ice,.52f*alpha));
                }
            }
        }

        /// <summary>四枚青色准星沿装甲向内收拢，进度随敌方真实蓄力变化，减速时同步放缓。</summary>
        private void CounterSight(float cycle,float t)
        {
            float r=2.22f-.53f*cycle;
            for (int j=0;j<4;j++)
            {
                float angle=45+j*90;
                var axis=Unit(angle);
                var normal=Vector2.Perpendicular(axis);
                var tip=axis*(r-.17f);
                var p=axis*(r+.08f);
                Band(Vector2.zero,r-.07f,r+.31f,angle-18,36,Fade(Ice,.53f),Fade(Violet,0));
                Band(Vector2.zero,r+.13f,r+.18f,angle-18,36,Color.white,Ice);
                for (int s=-1;s<=1;s+=2)
                {
                    var outer=p+normal*(s*.22f);
                    Edge(tip,outer,.084f,Ice);
                    Edge(tip,outer,.03f,Color.white);
                    Edge(outer,outer+axis*(.14f+.06f*Mathf.Sin(t*7)),.037f,Ice);
                }
            }
        }

        /// <summary>按光段切向量构造机体局部坐标。红环内收显示剩余危险时间，绿环表示可通行。</summary>
        public void DrawFlight(float t,Vector2 ship,Vector2 dir,bool showGate,Vector2 gate,
            Vector2 tangent,float danger,bool shield,bool stopped,float burst,
            float remaining=0,bool timedShield=false,Vector2 origin=default,float sparks=0,
            Ray2D[] jumpTrail=null,float jumpLife=0)
        {
            float pulse=.5f+.5f*Mathf.Sin(9*t);
            if (jumpLife>0 && jumpTrail!=null) JumpWake(jumpTrail,jumpLife);
            if (showGate)
            {
                Color hue=danger>0?Rose:danger<0?Gold:Green;
                float r=danger>0 ? .55f+.04f*pulse : .49f;
                Band(gate,.18f,r,0,360,Fade(hue,0),Fade(hue,.3f));
                for (int i=0;i<4;i++)
                {
                    float a=90*i-t*50;
                    Band(gate,r,r+.034f,a,81,hue,Fade(hue,.6f));
                    Band(gate,r+.03f,r+.19f,a,81,Fade(hue,.36f),Fade(hue,0));
                }
                if (danger>0)
                {
                    Band(gate,r+.105f,r+.155f,90,-360*danger,Color.white,Gold);
                    if (remaining>0) PrecisionCue(gate,.92f,remaining,t);
                    var across=Vector2.Perpendicular(tangent);
                    var b=gate+across*.44f;
                    for (int i=1;i<=8;i++)
                    {
                        var c=gate+across*(.44f-i*.11f)+tangent*(.09f*Mathf.Sin(43*t+i*1.9f));
                        Edge(b,c,.06f,hue);
                        Edge(b,c,.018f,Color.white);
                        b=c;
                    }
                }
                else
                {
                    var side=Vector2.Perpendicular(tangent)*.16f;
                    Edge(gate-side,gate+tangent*.17f,.045f,hue);
                    Edge(gate+side,gate+tangent*.17f,.045f,hue);
                }
            }
            if (sparks>0) Starlight(origin,1f,sparks);
            if (burst>0) Band(ship,.41f,.45f+(.7f-burst),0,360,Fade(Rose,burst),Fade(Rose,0));
            if (shield)
            {
                Color hue=timedShield ? Gold : Ice;
                Band(ship,.37f,.77f,0,360,Fade(hue,0),Fade(hue,.42f));
                Band(ship,.77f,.8f,0,360,Color.white,hue);
            }
            DrawCraft(ship,dir,1,stopped?.48f:.97f+.16f*pulse,Ice);
            Flush();
        }

        /// <summary>航行与支援使用同一款星舰，按飞行切线定向，局部坐标统一缩放。</summary>
        private void DrawCraft(Vector2 ship,Vector2 dir,float scale,float jet,Color engine)
        {
            var normal=Vector2.Perpendicular(dir);
            Vector2 P(float x,float y) => ship+(dir*x+normal*y)*scale;
            Band(ship,0,.84f*scale,0,360,Fade(engine,.5f),Fade(engine,0));
            for (int i=-1;i<=1;i+=2)
            {
                Shape(P(-.29f,i*.18f),P(-.29f,i*.09f),P(-jet,i*.135f),P(-jet,i*.135f),engine,Fade(engine,0));
                Shape(P(.33f,0),P(-.1f,0),P(-.36f,i*.4f),P(-.16f,i*.35f),Color.white,Gold);
                Shape(P(.2f,i*.06f),P(-.28f,i*.14f),P(-.32f,i*.36f),P(-.14f,i*.3f),engine,Navy);
                Edge(P(-.33f,i*.37f),P(-.3f,i*.13f),.025f,Gold);
            }
            Shape(P(-.35f,0),P(-.24f,-.19f),P(.52f,0),P(-.24f,.19f),Navy,Color.white);
            Shape(P(-.16f,0),P(-.05f,-.102f),P(.35f,0),P(-.05f,.102f),Navy,engine);
            Edge(P(.46f,0),P(-.23f,.18f),.028f,Color.white);
            Edge(P(.46f,0),P(-.23f,-.18f),.028f,Color.white);
        }

        /// <summary>在 DrawBoss 前提交支援状态。快速改派时从当前舰位转向，停靠点向内偏移以给按钮留出空间。</summary>
        public void Support(bool active,Vector2 target,Vector2 mirror,float life,bool miss,float t)
        {
            if (!active)
            {
                support=default;
                return;
            }
            var port=Mathf.Abs(target.y)>1.2f ? new Vector2(target.x*.86f,target.y*.47f) : target;
            life=Mathf.Clamp01(life);
            if (!support.Active || life>support.Life || port!=support.Port)
                support.Start=support.Active ? support.Position : new Vector2(-3.5f,.85f);
            support.Port=port;
            support.Life=life;
            support.Miss=miss;
            support.Mirror=mirror;
            support.Active=support.Pending=true;
            float u=Mathf.Clamp01((1-life)/.4f);
            support.Position=EscortPath(u)+Vector2.up*(.043f*u*Mathf.Sin(4*t));
        }

        /// <summary>跨翼时绕过中央准星，同翼时沿短弧侧滑。正弦平方在两端斜率为零，避免离港时擦过按钮。</summary>
        private Vector2 EscortPath(float u)
        {
            var delta=support.Port-support.Start;
            var p=support.Start+delta*u;
            if (Mathf.Abs(delta.x)>3.5f)
            {
                float height=Mathf.Sign(support.Port.y)*2.13f-(support.Port.y+support.Start.y)*.5f;
                float s=Mathf.Sin(Mathf.PI*u);
                p.y+=height*s*s;
            }
            else p+=Vector2.Perpendicular(delta)*(.62f*u*(1-u));
            // 连续点击可在半途重新出发。限制两翼附近的航线高度，舰体和待机浮动均避开交互区。
            float limit=Mathf.Lerp(2.32f,.85f,Mathf.InverseLerp(1.58f,2.95f,Mathf.Abs(p.x)));
            p.y=Mathf.Clamp(p.y,-limit,limit);
            return p;
        }

        /// <summary>先绘制尾迹，再绘制光矛与机体。支援特效压在敌方装甲之上，仍处于镜面、光束和界面下方。</summary>
        private void DrawSupport(float t)
        {
            float phase=1-support.Life;
            float u=Mathf.Clamp01(phase/.4f);
            var ship=support.Position;
            var color=Color.Lerp(Ice,Rose,support.Miss ? Mathf.Clamp01(support.Life*2) : 0);
            float tail=Mathf.Clamp01((phase-.26f)/.4f);
            if (u>tail)
            {
                var prev=EscortPath(tail);
                for (int i=1;i<=16;i++)
                {
                    float w=i/16f;
                    var next=EscortPath(Mathf.Lerp(tail,u,w));
                    Edge(prev,next,.16f*w,Fade(color,.34f*w));
                    Edge(prev,next,.044f*w,Fade(Color.Lerp(Violet,color,w),w));
                    prev=next;
                }
            }
            var aim=support.Miss ? -ship : support.Mirror-ship;
            var heading=EscortPath(u)-EscortPath(Mathf.Max(0,u-.025f));
            float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,1,u));
            float angle=VisualGeometry.Angle(aim);
            if (heading.sqrMagnitude>1e-6f)
                angle=Mathf.LerpAngle(VisualGeometry.Angle(heading),angle,turn);
            var dir=Unit(angle);
            if (support.Miss && support.Life>0)
            {
                float r=.27f+.25f*phase;
                for (int j=0;j<4;j++)
                    Band(ship,r,r+.05f,90*j+phase*85,62,Fade(Rose,support.Life),Fade(Color.white,support.Life));
            }
            else if (phase>.4f && support.Life>0 && support.Mirror!=Vector2.zero)
            {
                var source=ship+dir*.22f;
                var head=Vector2.Lerp(source,support.Mirror,(phase-.4f)/.13f);
                var end=Vector2.Lerp(source,support.Mirror,(phase-.6f)/.23f);
                Edge(end,head,.15f,Fade(Ice,.36f));
                Edge(end,head,.062f,Ice);
                Edge(end,head,.025f,Color.white);
                Band(head,0,.38f,0,360,Fade(Ice,Mathf.Clamp01(support.Life*4)),Fade(Ice,0));
            }
            DrawCraft(ship,dir,.51f,u<1 ? 1.32f : .75f+.12f*Mathf.Sin(t*12),color);
        }

        /// <summary>左右翼随呼吸张合，每次击破剥离一圈装甲。中央计时扇和敌方放射环对应实际反击窗口。</summary>
        public void DrawBoss(float t,int hits,float cycle,bool open,bool locked,float flash,float remaining,float sparks,
            bool armed=false,bool autoFlash=false)
        {
            var c=Vector2.zero;
            Color hue=hits==3 ? Ice : open ? Gold : Rose;
            float breath=.5f+.5f*Mathf.Sin(t*3);
            Band(c,.4f,2.64f,0,360,Fade(hue,.34f),Fade(hue,0));
            if (hits<3)
            {
                for (int side=-1;side<=1;side+=2)
                for (int sign=-1;sign<=1;sign+=2)
                {
                    Vector2 Wing(float x,float y) => new Vector2(side*x,sign*y);
                    for (int i=0;i<4-hits;i++)
                    {
                        float f=(3-i)*.31f;
                        var a=Wing(.68f+.24f*i,.54f+.08f*i);
                        var b=Wing(1.55f+.28f*i,1.14f-.16f*i);
                        var d=Wing(1.73f+.31f*i,1.55f-.15f*i);
                        var tip=Wing(3.06f+.26f*i,1.16f+f*1.6f+f*.36f*breath+(open?.31f:0));
                        Shape(a,b,tip,d,Navy,Color.Lerp(Violet,hue,.58f));
                        Shape(a,d,tip,tip,Navy,Fade(hue,.8f));
                        Edge(a,b,.026f,Fade(hue,.55f));
                        Edge(b,tip,.022f,Fade(Gold,.74f));
                        Edge(d,tip,.032f,Fade(hue,.78f));
                        Shape(b,d,Vector2.Lerp(d,tip,.43f),b,Fade(hue,.95f),Navy);
                    }
                }
                for (int j=0;j<3-hits;j++)
                {
                    float r=1.04f+j*.23f;
                    for (int i=0;i<6;i++)
                    {
                        float a=i*60+((j&1)==0?1:-1)*t*(8+6*j);
                        Band(c,r,r+.114f,a,49,Fade(Violet,.28f),Fade(hue,.68f));
                        Band(c,r+.1f,r+.13f,a,44,Fade(hue,.94f),Gold);
                    }
                }
                for (int j=0;j<3;j++)
                {
                    var start=new Vector2(-1.57f+j*1.08f,4.12f);
                    var end=start+new Vector2(.98f,0);
                    Edge(start,end,.11f,Navy);
                    Edge(start,end,.064f,j<3-hits?hue:Fade(Gold,.24f));
                }
                for (int i=0;i<24;i++)
                {
                    float a=i*15-t*24;
                    Band(c,.74f,i%3==0?.9f:.82f,a,3,hue,Fade(hue,.23f));
                }
                Band(c,.93f,.975f,90,-360*cycle,hue,Color.white);
                if (open) Band(c,1.14f+1.5f*(1-cycle),1.45f+1.5f*(1-cycle),0,360,Fade(Gold,.26f*cycle),Fade(Gold,0));
                if (armed) CounterSight(cycle,t);
                else if (locked)
                    for (int i=0;i<4;i++) Band(c,1.63f,1.675f,90*i+29,32,Ice,Color.white);
                if (remaining>0) PrecisionCue(c,1.87f,remaining,t);
            }
            if (flash>0)
            {
                float radius=1+(.81f-flash)*3.5f;
                var accent=autoFlash?Ice:Gold;
                // 自动出击与金环开启在同一帧结算，短暂保留金环以标明触发时机。
                if (autoFlash && flash>.5f)
                    Band(c,.93f,1.02f,0,360,Fade(Gold,(flash-.5f)/.3f),Fade(Color.white,(flash-.5f)/.3f));
                Band(c,.6f,radius,0,360,Fade(Color.white,flash),Fade(accent,0));
                Band(c,radius,radius+.048f,0,360,Fade(autoFlash?Ice:hue,flash),Fade(Color.white,flash));
                for (int j=0;j<20;j++)
                {
                    var p=Unit(j*18f);
                    Edge(p*radius*.75f,p*radius,.027f,Fade(accent,flash));
                }
            }
            if (sparks>0) Starlight(c,1.94f,sparks);
            if (support.Pending)
            {
                DrawSupport(t);
                support.Pending=false;
            }
            else support=default;
            Flush();
        }
    }
}
