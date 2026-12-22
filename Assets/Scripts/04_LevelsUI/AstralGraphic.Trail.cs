// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>图鉴中的动态光束示意图。沿折线弧长移动星芒，与关卡中使用的四种尾迹对应。</summary>
    internal sealed partial class AstralGraphic
    {
        internal int TrailStyle;
        private static readonly Vector2[] PreviewPath = {
            new Vector2(70,256), new Vector2(320,256), new Vector2(500,76),
            new Vector2(648,76), new Vector2(832,260), new Vector2(1082,260)
        };

        /// <summary>相邻弧段共用内缘、中线和外缘顶点，保留两侧透明度渐变，避免每帧重复构建大量四边形。</summary>
        private void OrbitArc(Vector2 p, float radius, Color tint, float width=1, float start=0, float span=360, int count=32)
        {
            var clear=Alpha(tint,0);
            float half=width*.6f+.45f;
            for (int j=0;j<=count;j++)
            {
                var d=Polar(start+span*j/count);
                int v=mesh.currentVertCount;
                Vertex(p+d*(radius-half),clear);
                Vertex(p+d*radius,tint);
                Vertex(p+d*(radius+half),clear);
                if (j==0) continue;
                for (int i=v-3;i<v-1;i++)
                {
                    mesh.AddTriangle(i,i+1,i+4);
                    mesh.AddTriangle(i,i+4,i+3);
                }
            }
        }

        /// <summary>小光点用共享中心的扇形渐隐，星雨在最密集时也只需要一张轻量网格。</summary>
        private void TrailGlow(Vector2 p, float radius, Color tint)
        {
            int v=mesh.currentVertCount;
            Vertex(p,tint);
            for (int i=0;i<10;i++)
            {
                Vertex(p+Polar(i*36)*radius,Alpha(tint,0));
                if (i>0) mesh.AddTriangle(v,v+i,v+i+1);
            }
            mesh.AddTriangle(v,v+10,v+1);
        }

        private void TrailSpark(Vector2 p, float size, Color tint)
        {
            TrailGlow(p,size*1.35f,Alpha(tint,.45f));
            for (int i=0;i<4;i++)
            {
                Vector2 axis=Polar(i*90)*size, normal=V(-axis.y,axis.x)*.14f;
                Tri(p-normal,p+axis,p+normal,tint,Alpha(tint,.2f),tint);
            }
        }

        private void DrawTrail()
        {
            var center=V(576,196);
            Glow(center,360,Alpha(Violet,.33f),.6f);
            for (int k=0;k<3;k++)
            {
                float r=121+26*k;
                OrbitArc(center,r,Alpha(Ice,.18f),1,0,360,96);
                for (int i=0;i<4;i++)
                    OrbitArc(center,r,Alpha(Honey,.65f),2,i*90+phase*(k==1 ? -12 : 10),19,12);
            }
            for (int j=0;j<60;j++)
            {
                var axis=Polar(j*6+phase*3);
                LineTo(center+169*axis,center+(j%5==0 ? 180 : 174)*axis,1.5f,Alpha(Ice,.5f));
            }
            Glow(center,88,Alpha(Cyan,.56f));
            Spark(center,45,White);
            OrbitArc(center,36,Alpha(Gold,.64f),1.4f);
            float length=0;
            for (int j=0;j<PreviewPath.Length;j++)
            {
                Vector2 a=PreviewPath[j];
                if (j+1<PreviewPath.Length)
                {
                    Vector2 b=PreviewPath[j+1];
                    Beam(a,b,Cyan,3.5f,j*.22f);
                    if (TrailStyle>0) TrailSection(a,b,length);
                    length+=Vector2.Distance(a,b);
                }
                bool end=j==0 || j==PreviewPath.Length-1;
                Glow(a,62,Alpha(Cyan,.46f),1,12);
                OrbitArc(a,end ? 25 : 17,Gold,2,35+phase*15,285);
                OrbitArc(a,end ? 32 : 23,Alpha(Ice,.46f),1);
                TrailSpark(a,end ? 15 : 10,White);
            }
        }

        private void TrailSection(Vector2 a, Vector2 b, float offset)
        {
            Vector2 dir=(b-a).normalized, side=V(-dir.y,dir.x);
            float length=Vector2.Distance(a,b);
            float gap=TrailStyle==4 ? 40 : TrailStyle==1 ? 46 : 79;
            float front=phase*112-offset;
            int serial=Mathf.FloorToInt(front/gap);
            for (float t=Mathf.Repeat(front,gap); t<length; t+=gap,serial--)
            {
                float fade=Mathf.Clamp01(Mathf.Min(t,length-t)/32);
                float sign=(serial&1)==0 ? 1 : -1;
                float turn=phase*3+serial*2.4f;
                Vector2 p=a+dir*t;
                if (TrailStyle==2)
                {
                    var arm=side*(19*Mathf.Sin(turn))+dir*(10*Mathf.Cos(turn));
                    TrailSpark(p+arm,9*fade,Ice);
                    TrailSpark(p-arm,9*fade,White);
                    continue;
                }
                p+=side*(sign*(TrailStyle==3 ? 12 : 18+8*Mathf.Sin(turn)));
                TrailGlow(p,14,Alpha(Cyan,.32f*fade));
                if (TrailStyle==1) TrailGlow(p,6*fade,White);
                else
                {
                    float d=Mathf.Min(t,TrailStyle==3 ? 67 : 34);
                    var tail=p-dir*d+sign*side*(TrailStyle==3 ? 5 : 16);
                    var h=side*(2.1f*fade);
                    Tri(tail,p+h,p-h,Alpha(Cyan,0),White,White);
                    TrailSpark(p,10*fade,White);
                }
            }
        }
    }
}
