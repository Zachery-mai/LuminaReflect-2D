// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>复苏星系的轨道投影、黄道刻度、星际航线与行星光照，在单个 uGUI 网格内完成绘制。</summary>
    internal sealed partial class AstralGraphic
    {
        internal RevivalView Revival { get; set; }

        /// <summary>用共享比例缩放整个星系，星位选框仍落在 1920 × 1080 的固定画框上。</summary>
        private void DrawRevival()
        {
            var saved = origin;
            var rect = rectTransform.rect;
            bool chart = Revival.Nodes != null;
            origin += chart ? V(684, -568) : V(rect.width * .5f, -rect.height * .5f);
            scale = chart ? .65f : Mathf.Min(rect.width / 1200, rect.height / 628) * Revival.Zoom;
            if (scale > 0) SolarSystem();
            origin = saved;
            scale = 1;
            if (!chart) return;

            for (int i = 0; i < 8; i++)
            {
                var a = Revival.Nodes[i];
                var b = Revival.Nodes[(i + 1) % 8];
                bool lit = a.Stars > 0 && (i < 7 || b.Stars > 0);
                if (i == 7 && !lit) continue;
                var from = a.Position;
                var to = b.Position;
                var mid = (from + to) * .5f;
                var control = mid + (mid - V(685, 568)) * .173f;
                Vector2 Point(float t) => Vector2.Lerp(Vector2.Lerp(from,control,t),Vector2.Lerp(control,to,t),t);
                var last = from;
                for (int j = 1; j <= 32; j++)
                {
                    var next = Point(j / 32f);
                    if (lit || j % 2 == 0) LineTo(last, next, lit ? 2.8f : 2f, lit ? Honey : Alpha(Ice,.5f));
                    last = next;
                }
                if (lit) Spark(Point(Mathf.Repeat(phase * .25f - i * .15f, 1f)), 12, White);
            }
            for (int i = 0; i < 8; i++) Destination(i);
        }

        /// <summary>以太阳为原点，把圆轨道绕视线倾斜后正交投影。自转角也由指针的水平拖动调整。</summary>
        private Vector2 OrbitAt(float radius, float angle)
        {
            var d = Polar(angle + Revival.Yaw);
            float y = d.y * Revival.Tilt;
            return V(.986f * d.x + .167f * y, -.167f * d.x + .986f * y) * radius;
        }

        private void SolarSystem()
        {
            int lit = Revival.Lit;
            bool dark = lit == 0;
            var o = Vector2.zero;
            var blue = new Color(.24f,.45f,1f);
            var rose = new Color(.94f,.26f,.55f);
            Glow(o, 580, Alpha(blue,.6f), .5f, 40);
            if (lit >= 6)
            {
                // 螺旋星云由中心向边缘逐渐稀疏，两条旋臂与行星运动方向一致。
                for (int j = 0; j < 60; j++)
                {
                    float t = (j / 2) / 30f;
                    var p = OrbitAt(140 + t*302, (j % 2)*180 + 156*t + phase*2);
                    Glow(p, 132, Alpha(j % 2 == 0 ? Violet : Cyan,(1-t*.8f)*.23f), .61f, 8);
                }
            }
            Color orbitColor = dark ? Ice : Honey;
            for (int ring = 0; ring < 5; ring++)
            {
                float radius = 188 + ring * 80;
                var last = OrbitAt(radius, 0);
                for (int j = 1; j <= 132; j++)
                {
                    var p = OrbitAt(radius, j*360f/132);
                    LineTo(last, p, ring==4 ? 1.9f : 1.4f, Alpha(orbitColor, ring==4 ? .54f : .26f));
                    last = p;
                }
            }
            for (int j = 0; j < 200; j++)
            {
                float t = Mathf.Repeat(j*.618034f,1f);
                var p = OrbitAt(352 + 55 * t, j * 77.751f + phase * 2);
                float s = (1 + Mathf.Repeat(j*.794f,1f) * 2) / scale;
                var c = Alpha(j % 4 == 0 ? orbitColor : Ice,.28f + .46f*t);
                Tri(p-V(s*.5f,0),p+V(0,s*.77f),p+V(s*.66f,-s*.45f),c,c,c);
            }
            // 用最外一圈二十六颗星表现每次首次通关，里程碑之间也能感知变化。
            for (int j = 0; j < 26; j++)
            {
                float angle = 360f*j/26 - 180;
                var p = OrbitAt(508,angle);
                if (j < lit) Spark(p,13 + 3*Mathf.Cos(phase*2 + j),Honey);
                else Arc(p, 3.6f, Alpha(Ice,.64f), 1.8f, 0,360,10);
            }
            if (lit >= 22)
            {
                for (int i = 0; i < 7; i++)
                {
                    float t = Mathf.Repeat(i * .357f + phase * .18f, 1);
                    var point = V(484 - t * 748 + Mathf.Sin(i*2)*90, -224 + t*404 + Mathf.Cos(i*3)*60);
                    var tail = V(123,-66);
                    Color c = Alpha(Ice, .7f * Mathf.Sin(t * Mathf.PI));
                    Tri(point-V(2,3),point+tail,point+V(2,3),c,Alpha(c,0),c);
                    Glow(point, 14, c, 1, 8);
                }
            }

            var core = dark ? Ice : Honey;
            float pulse = Mathf.Sin(phase*2f);
            Glow(o, 290, Alpha(dark ? blue : rose,.95f), .92f, 36);
            Glow(o, 365 + pulse * 24, Alpha(core,.86f), .16f, 36);
            if (lit == 26)
                for (int i = 0; i < 12; i++)
                {
                    var d = Polar(phase * 4 + i * 30);
                    var n = V(-d.y,d.x);
                    Tri(d*43-n*18, d*(i%2==0 ? 239 : 166),d*43+n*18, Honey,Alpha(White,0),Honey);
                }
            for (int i=0;i<3;i++)
                Arc(o, 83+i*8, Alpha(core,.73f),2,phase*(i==1?-12:8)+i*113,135,42);
            float r = (dark ? 48 : 51 + lit * .64f) + pulse;
            Glow(o, r*2.8f, core, 1, 36);
            Disc(o,r,dark ? Ink : White,dark ? new Color(.07f,.1f,.24f) : Amber);
            Arc(o, r+1, core, 2.8f,0,360,60);
            if (dark) Spark(Polar(-132+phase*4)*r,26,White);
            else
            {
                Glow(o,r*1.12f,White,1,32);
                Spark(o,115,Honey);
                Glow(o,207,White,.036f,24);
            }

            if (lit >= 3)
            {
                for (int i=0; i<5; i++)
                {
                    if (i >= 2 && lit < i*3) break;
                    float speed = 15f * Mathf.Pow(188f/(188+i*80),1.5f);
                    var p = OrbitAt(188+i*80, 143+i*133 + speed*phase);
                    float radius = i==1 ? 34f : 13+i*3;
                    Planet(p,radius,RevivalView.Tints[(i+4)%8],lit>=18 && (i==1 || i==3));
                    if (i==1) Disc(p+Polar(phase*17)*51,6,Ice,Muted);
                }
            }
            if (lit >= 9) Station(OrbitAt(348,112+phase*4));
            if (lit >= 12)
            {
                int ships = lit==26 ? 5 : 2;
                for (int i=0;i<ships;i++)
                {
                    float radius = 228 + (i%4)*80;
                    float angle = 36 + 149*i + phase * (22 - i);
                    var p = OrbitAt(radius,angle);
                    var d = (OrbitAt(radius,angle+.5f)-p).normalized;
                    var n = V(-d.y,d.x);
                    for (int j=0; j<18; j++)
                        LineTo(OrbitAt(radius,angle-j),OrbitAt(radius,angle-j-1),2.3f,Alpha(Cyan,1-j/18f));
                    Tri(p+d*17,p-d*10+n*8,p-d*5,White,Ice,Muted);
                    Tri(p+d*17,p-d*10-n*8,p-d*5,White,Cyan,Line);
                    Glow(p-d*9,15,Cyan,1,10);
                }
            }
        }

        private void Station(Vector2 p)
        {
            var axis = Polar(-32 + phase*2);
            var n = V(-axis.y,axis.x);
            LineTo(p-axis*29,p+axis*29,3.8f,White);
            for (int i=-1;i<=1;i+=2)
            {
                var a = p+axis*i*13;
                var b = p+axis*i*37;
                var wing = n*10;
                Strip(a+wing,a-wing,b-wing,b+wing,Ice,Violet,Line,Cyan);
                for (int j=1;j<5;j++)
                {
                    var q = Vector2.Lerp(a,b,j/5f);
                    LineTo(q-wing,q+wing,1,Ink);
                }
            }
            Arc(p,10,Gold,4,0,360,22);
            LineTo(p-n*18,p+n*18,4,White);
            Spark(p+n*18,7,Crimson);
        }

        /// <summary>从朝光面的偏心亮斑到背光边界插值，投影成具有明暗交界的球面。</summary>
        private void Disc(Vector2 p, float r, Color light, Color dim)
        {
            Vector2 focus = p + V(-.39f,-.39f) * r;
            var prev = V(1,0);
            for (int j = 1; j <= 52; j++)
            {
                var d = Polar(j * (360f/52));
                Tri(focus,p+prev*r,p+d*r,light,dim,dim);
                prev = d;
            }
        }

        private void Planet(Vector2 p, float r, Color tint, bool rings)
        {
            Glow(p,r*2.8f,Alpha(tint,.72f),1,18);
            Disc(p,r,Color.Lerp(tint,White,.28f),Color.Lerp(tint,Ink,.87f));
            Arc(p,r,Alpha(tint,.72f),1.6f);
            Arc(p,r-.8f,Alpha(White,.84f),1.8f,162,112,23);
            Glow(p-V(.42f,.42f)*r,r*.92f,Alpha(tint,.57f),1,15);
            if (!rings) return;
            var axis = Polar(-25);
            var n = V(-axis.y,axis.x);
            var last = p + axis*r*1.66f;
            for (int i = 1; i <= 48; i++)
            {
                var d = Polar(i*7.5f);
                var next = p + axis*(r*1.66f*d.x) + n*(r*.34f*d.y);
                if (i<=24 || Mathf.Abs(d.x)>.58f)
                    LineTo(last,next,r*.083f,Alpha(Honey,.9f));
                last = next;
            }
        }

        private void Destination(int index)
        {
            var node = Revival.Nodes[index];
            var p = node.Position;
            bool lit = node.Stars > 0;
            bool chosen = Revival.Selected == index+1;
            var rim = chosen || lit ? Honey : node.Tint;
            var tint = node.Open ? node.Tint : Color.Lerp(Line,node.Tint,.27f);
            Glow(p,chosen?114:86,Alpha(node.Tint,chosen ? .83f : .35f),1,18);
            if (index==7)
            {
                Disc(p,31, Ink, Ink);
                Glow(p,68,Alpha(node.Tint,.7f),.13f,24);
                Arc(p,30,node.Tint,3.4f);
                Arc(p,23,Alpha(Honey,.74f),2.5f,phase*27,206,31);
                if (lit) Spark(p,22,White);
            }
            else Planet(p,30,tint,index==1 || index==4);
            if (lit) Spark(p-V(20,20),14,Honey);
            Arc(p,40,Alpha(rim,chosen ? .92f : .53f),1.6f);
            if (!chosen) return;
            for (int k=0;k<4;k++)
            {
                float a=90*k+phase*10;
                var d=Polar(a);
                var n=V(-d.y,d.x);
                Tri(p+d*42,p+d*52-n*4,p+d*52+n*4,White,Honey,Honey);
                Arc(p,46,Honey,2.4f,a+12,66,18);
            }
        }
    }
}
