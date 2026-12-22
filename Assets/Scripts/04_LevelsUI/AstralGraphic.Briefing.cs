// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>远征演练星图。以同一套图元表现真实关卡中的光束、镜面、开关和风暴环。</summary>
    internal sealed partial class AstralGraphic
    {
        internal int LessonId, Beat;
        internal bool Ready, Shielded;
        private static readonly Color Rose=new Color32(255,104,213,255);
        private static readonly Color Azure=new Color32(90,156,255,255);
        private static readonly Vector2[] Pattern={V(287,83),V(365,233),V(420,129),V(488,211),V(575,80)};
        internal Vector2 Hotspot => LessonId==1 && Beat==1 ? V(215,263) :
            LessonId==2 && Beat==0 ? Pattern[0] : LessonId==8 && Beat<2 ? (Beat==0 ? V(219,258) : V(414,192)) : Vector2.zero;

        private void DrawBrief()
        {
            TrailGlow(V(225,162),162,Alpha(Azure,.16f));
            TrailGlow(V(460,154),151,Alpha(Violet,.15f));
            for(int j=1;j<=6;j++) LineTo(V(26,45*j+10),V(634,45*j+10),1,Alpha(Line,.29f));
            for(int j=1;j<13;j++) LineTo(V(j*50+5,26),V(j*50+5,316),1,Alpha(Line,.29f));
            for(int j=1;j<48;j++)
                TrailSpark(V(29+(159*j)%603,25+(j*89)%286),j%5==0 ? 4 : 2,Alpha(Ice,.5f+.22f*Mathf.Sin(phase+j)));
            switch(LessonId)
            {
                case 1:
                case 2: DrawSurvey(); break;
                case 3:
                case 4: DrawEcho(); break;
                case 5: DrawLinked(); break;
                case 6: DrawFold(); break;
                case 7: DrawVoyage(); break;
                case 8: DrawBattle(); break;
            }
        }

        private void Node(Vector2 p,Color c,bool focus=false)
        {
            TrailGlow(p,42,Alpha(c,.37f));
            OrbitArc(p,17,c,2);
            TrailSpark(p,14,c);
            if (!focus) return;
            float r=30+Mathf.Sin(phase*3)*3;
            OrbitArc(p,r,c,3);
            for(int i=0;i<4;i++) OrbitArc(p,r+6,Alpha(c,.8f),2,phase*46+i*90,34,6);
        }

        private void Glass(Vector2 center,float degrees,Color tint)
        {
            var edge=Polar(degrees)*32;
            OrbitArc(center,37,Alpha(tint,.3f),1.6f);
            LineTo(center-edge,center+edge,13,Alpha(tint,.35f));
            LineTo(center-edge,center+edge,6,tint);
            LineTo(center-edge,center+edge,2,White);
            TrailSpark(center,10,White);
        }

        private void DrawSurvey()
        {
            bool dark=LessonId==1;
            var p=dark ? V(215,159) : V(150,240);
            var start=V(56,p.y);
            Beam(start,p,Cyan,3,0);
            Node(start,Cyan);
            if (dark)
            {
                var beacon=V(215,263);
                var upper=V(215,61);
                var target=V(566,61);
                LineTo(p,upper,2,Alpha(Cyan,.47f));
                LineTo(upper,target,2,Alpha(Cyan,.47f));
                Glass(upper,-45,Ice);
                Node(target,Ice);
                Beam(p,Beat==2 ? beacon : V(489,230),Cyan,3,.65f);
                Glass(p,Beat==2 ? 45 : 7,Ice);
                if (Beat==0)
                {
                    for(int i=0;i<12;i++)
                        TrailGlow(V(80+44*i+13*Mathf.Sin(phase+i),247+14*Mathf.Cos(i)),76,Alpha(Violet,.46f));
                }
                else Node(beacon,Beat==1 ? Gold : Emerald,true);
                return;
            }
            Beam(p,Beat==0 ? V(210,56) : Pattern[0],Cyan,3,.5f);
            Glass(p,Beat==0 ? -36 : -24,Ice);
            for(int i=0;i<Pattern.Length;i++)
            {
                bool current=i==(Beat==2 ? 1 : 0);
                if (i>0) LineTo(Pattern[i-1],Pattern[i],2,Alpha(Ice,.38f));
                Node(Pattern[i],i==0 && Beat>0 ? Emerald : current ? Gold : Alpha(Ice,.54f),current);
            }
        }

        private void DrawEcho()
        {
            bool dual=LessonId==4;
            int count=dual ? 2 : 1;
            var red=V(82,136);
            Beam(V(32,136),red,Crimson,3,.2f);
            bool pass=!dual && Beat==3;
            Beam(red,pass ? V(82,267) : V(165,43),Crimson,3,0);
            Glass(red,pass ? 45 : -24,White);
            if (pass)
            {
                Beam(V(82,267),V(589,267),Crimson,3,.5f);
                Glass(V(82,267),-45,Ice);
            }
            else LineTo(V(82,267),V(589,267),2,Alpha(Crimson,.48f));
            Node(V(589,267),pass ? Crimson : Ice);
            for(int i=0;i<count;i++)
            {
                bool lit=dual ? i==0 || Beat>=2 : Beat>0;
                bool sealedGate=dual ? Beat<=i*2 : Beat<2;
                float x=dual ? 250+i*224 : 358;
                var c=i==0 ? Cyan : Rose;
                var p=V(x,161);
                Beam(V(x-78,161),p,c,2.5f,.2f);
                Beam(p,V(x+(lit ? 0 : 92),64),c,3,.5f);
                Glass(p,lit ? -45 : -23,c);
                Node(V(x,64),lit ? c : Muted,lit && sealedGate);
                LineTo(V(x,198),V(x,218),2,Alpha(c,.55f));
                for(int side=-1;side<=1;side+=2)
                {
                    var end=V(x,267+side*46);
                    LineTo(end,V(x,267+(sealedGate ? 0 : side*28)),11,c);
                    TrailSpark(end,10,White);
                }
            }
        }

        private void DrawLinked()
        {
            LineTo(V(330,35),V(330,300),2,Alpha(Violet,.65f));
            for(int i=0;i<=1;i++)
            {
                var color=i==0 ? Cyan : Rose;
                int sign=i==0 ? 1 : -1;
                var p=V(330-sign*159,201);
                var source=V(330-sign*274,201);
                Beam(source,p,color,3,.1f);
                Node(source,color);
                var delta=Beat==2 ? V(0,-126) : V(sign*65,i==0 || Beat==1 ? -116 : 98);
                Beam(p,p+delta,color,3,.4f);
                Glass(p,Beat==0 ? -30 : -sign*(Beat==1 ? 30 : 45),color);
                Node(V(p.x,75),Beat==2 ? color : Ice);
                OrbitArc(p,46,Gold,3,sign*10,Beat==0 ? 107 : sign*107,15);
            }
        }

        /// <summary>先以竖轴镜像，再在屏幕坐标中顺时针旋转，镜面与障碍使用同一变换。</summary>
        private void DrawFold()
        {
            Vector2 Map(float x,float y) => V(330,173)+(Beat==0 ? V(x,y) : Beat==1 ? V(-x,y) : V(-y,-x));
            for(int i=0;i<4;i++)
                LineTo(V(330,173)+Polar(45+90*i)*191,V(330,173)+Polar(135+90*i)*191,2,Gold);
            LineTo(Map(68,-117),Map(68,-17),13,Muted);
            var p=Map(68,68);
            var q=Map(-68,68);
            Beam(V(60,105),Beat==2 ? p : V(Beat==0 ? 398 : 262,105),Azure,3,0);
            Node(V(60,105),Azure);
            if (Beat==2)
            {
                Beam(p,q,Azure,3,.38f);
                Beam(q,V(584,241),Azure,3,.68f);
            }
            else TrailSpark(V(Beat==0 ? 398 : 262,105),21,Crimson);
            Glass(p,Beat==1 ? -45 : 45,Ice);
            Glass(q,Beat==1 ? -45 : 45,Ice);
            Node(V(584,241),Beat==2 ? Azure : Muted);
        }

        private void DrawVoyage()
        {
            var gate=V(395,173);
            var ship=V(Beat==0 ? 110 : Beat==3 ? 515 : 266,173+Mathf.Sin(phase*3)*3);
            var c=Beat==0 ? Ice : Ready || Beat==3 && !Shielded ? Emerald : Crimson;
            Beam(V(57,173),V(596,173),Cyan,3,.3f);
            Node(V(596,173),Cyan);
            TrailGlow(gate,120,Alpha(c,.34f));
            OrbitArc(gate,78,c,4,0,360,64);
            for(int i=0;i<8;i++)
            {
                OrbitArc(gate,90,c,2,phase*45+i*45,26,8);
                TrailSpark(gate+Polar(i*45-phase*32)*69,9,c);
            }
            Beam(ship-V(67,0),ship,Cyan,6,0);
            Tri(ship+V(42,0),ship-V(30,27),ship-V(12,0),White,Ice,Azure);
            Tri(ship+V(42,0),ship-V(30,-27),ship-V(12,0),Gold,Azure,Ice);
            TrailSpark(ship+V(4,0),9,White);
            if (Shielded)
            {
                OrbitArc(ship,53,Cyan,4);
                OrbitArc(ship,60,Ice,2,phase*35,236);
            }
        }

        private void DrawBattle()
        {
            var center=V(414,192);
            var tint=Ready ? Gold : Beat==2 ? Cyan : Crimson;
            Beam(center,V(104,192),Crimson,3,.1f);
            Beam(V(104,192),V(104,58),Crimson,3,.36f);
            Beam(V(104,58),V(414,58),Crimson,3,.6f);
            Beam(V(414,58),Beat>0 ? center : V(561,125),Crimson,3,.83f);
            Glass(V(104,192),45,Ice);
            Glass(V(104,58),-45,Ice);
            Glass(V(414,58),Beat>0 ? 45 : 12,Ice);
            if (Beat==0)
            {
                var mine=Hotspot;
                Node(mine,Crimson,true);
                for(int i=0;i<4;i++)
                    LineTo(mine+Polar(90*i)*24,mine+Polar(90*i)*42,3,White);
            }
            TrailGlow(center,106,Alpha(tint,.61f));
            OrbitArc(center,69,tint,4,0,360,60);
            for(int j=0;j<(Beat==2 ? 2 : 3);j++)
                OrbitArc(center,88,tint,9,phase*19+120*j,104,20);
            for(int j=0;j<6;j++)
            {
                float a=phase*30+60*j;
                Tri(center+Polar(a)*54,center+Polar(a+42)*25,center+Polar(a-5)*21,tint,Ink,Ink);
            }
            TrailSpark(center,Ready ? 36 : 23,White);
        }
    }
}
