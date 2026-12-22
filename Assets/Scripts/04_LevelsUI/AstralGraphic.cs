// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>星图、刻度、棱镜与导航图标的矢量绘制。使用画框左上角坐标，不占用射线点击。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed partial class AstralGraphic : MaskableGraphic
    {
        internal enum Motif { Sky, Prism, Compass, Book, Orbit, Infinity, Build, Lab, Star, Play, Lock, Forward, Chapters, Settings, Exit, Pause, Undo, Redo, Reset, Hint, Angle, Pulse, Close, Laurel, Atlas, Reflection, Trail, Brief, Support }
        private Motif motif;
        private VertexHelper mesh;
        private Vector2 origin;
        private float phase, scale;
        private static Texture2D nebula;
        private static readonly Color Ice = new Color32(169, 228, 255, 255);
        private static readonly Color Honey = new Color32(255, 212, 143, 255);

        public AstralGraphic() { useLegacyMeshGeneration = false; }

        internal static AstralGraphic Draw(Transform parent, string label, Motif kind, float x, float y, float w, float h, Color tint)
        {
            var g = RuntimeUIBuilder.Rect(parent, label, x, y, w, h).gameObject.AddComponent<AstralGraphic>();
            g.motif = kind;
            g.color = tint;
            g.raycastTarget = false;
            return g;
        }

        /// <summary>以低分辨率分形噪声生成远景星云。静态纹理跨菜单共用，星光和棱镜由独立网格绘制。</summary>
        internal static void Sky(Canvas canvas)
        {
            var sky = RuntimeUIBuilder.Rect(canvas.transform, "Backdrop", 0, 0, 0, 0);
            sky.anchorMin = Vector2.zero;
            sky.anchorMax = Vector2.one;
            sky.SetAsFirstSibling();
            const int w = 768, h = 432;
            if (!nebula)
            {
                var pixels = new Color32[w * h];
                for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float u = i / (float)w, v = j / (float)h;
                    float x = u * 7.2f, y = v * 4f;
                    float warp = Mathf.PerlinNoise(x + 12, y);
                    float dust = 0, gain = .49f;
                    for (int k = 0; k < 6; k++)
                    {
                        dust += gain * Mathf.PerlinNoise(x + warp + 2, y + 2 * warp);
                        float next = 1.64f * x + 1.28f * y;
                        y = 1.64f * y - 1.28f * x;
                        x = next; gain *= .56f;
                    }
                    float band = v - u * .84f + .09f + .46f * (warp - .5f) + .18f * (dust - .5f);
                    float t = Mathf.Exp(-band * band * 15f);
                    float haze = (.18f + t) * Mathf.Pow(dust, 2.7f) * (.15f + .85f * Mathf.SmoothStep(0, 1, u * 1.35f));
                    Color tint = Color.Lerp(new Color(.48f, .29f, .84f), new Color(.06f, .56f, .92f), Mathf.Clamp01(warp + v - .55f));
                    var c = new Color(.018f, .034f, .092f) + tint * haze + new Color(.036f,.08f,.16f) * t;
                    c.a = 1;
                    pixels[j * w + i] = c;
                }
                nebula = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Astral sky", wrapMode = TextureWrapMode.Clamp };
                nebula.SetPixels32(pixels);
                nebula.Apply(false, true);
            }
            var clouds = sky.gameObject.AddComponent<AspectRatioFitter>();
            clouds.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            clouds.aspectRatio = 16f / 9f;
            sky.pivot = Vector2.one * .5f;
            sky.gameObject.AddComponent<RawImage>().texture = nebula;
            Draw(Frame(canvas), "Star atlas", Motif.Sky, 0, 0, 1920, 1080, White);
        }

        private void Update()
        {
            if (motif != Motif.Prism && motif != Motif.Atlas && motif != Motif.Trail && motif != Motif.Brief) return;
            phase += Time.unscaledDeltaTime;
            SetVerticesDirty();
        }

        private static Color Alpha(Color c, float a) { c.a *= a; return c; }
        private static Vector2 V(float x, float y) => new Vector2(x, y);
        private static Vector2 Polar(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return V(Mathf.Cos(r), Mathf.Sin(r));
        }

        private void Vertex(Vector2 p, Color tint)
        {
            mesh.AddVert(new Vector3(origin.x + p.x * scale, origin.y - p.y * scale, 0), tint, Vector2.zero);
        }

        private void Tri(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
        {
            int start = mesh.currentVertCount;
            Vertex(a, ca); Vertex(b, cb); Vertex(c, cc);
            mesh.AddTriangle(start, start+1, start+2);
        }

        private void Strip(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            int start = mesh.currentVertCount;
            Vertex(a, ca); Vertex(b, cb); Vertex(c, cc); Vertex(d, cd);
            mesh.AddTriangle(start, start+1, start+2); mesh.AddTriangle(start, start+2, start+3);
        }

        // 两侧渐隐的窄边在非整数缩放下保持细线平滑。
        private void LineTo(Vector2 a, Vector2 b, float width, Color c)
        {
            var v = (b-a).normalized;
            var n = V(-v.y, v.x);
            float half = Mathf.Max(0, width * .5f - .55f);
            var inner = n * half; var outer = n * (half + 1.1f);
            if (half > 0) Strip(a-inner, a+inner, b+inner, b-inner, c,c,c,c);
            var clear = Alpha(c, 0);
            Strip(a+inner, a+outer, b+outer, b+inner, c,clear,clear,c);
            Strip(a-inner, a-outer, b-outer, b-inner, c,clear,clear,c);
        }

        private void Arc(Vector2 p, float radius, Color c, float width = 1, float from = 0, float span = 360, int count = 48)
        {
            Vector2 prev = p + Polar(from) * radius;
            for (int i = 1; i <= count; i++)
            {
                Vector2 next = p + Polar(from + span * i / count) * radius;
                LineTo(prev, next, width, c);
                prev = next;
            }
        }

        private void Glow(Vector2 p, float r, Color c, float aspect = 1, int count = 24)
        {
            var prev = p + V(r, 0);
            var edge = Alpha(c, 0);
            var falloff = Alpha(c, .22f);
            var halo = Alpha(c, .035f);
            for (int i = 1; i <= count; i++)
            {
                var direction = Polar(i * 360f / count);
                Vector2 next = p + V(r*direction.x, r*aspect*direction.y);
                if (r < 8) Tri(p, prev, next, c,edge,edge);
                else
                {
                    var a = Vector2.Lerp(p,prev,.28f); var b = Vector2.Lerp(p,next,.28f);
                    var d = Vector2.Lerp(p,prev,.6f); var e = Vector2.Lerp(p,next,.6f);
                    Tri(p,a,b,c,falloff,falloff);
                    Strip(a,d,e,b,falloff,halo,halo,falloff);
                    Strip(d,prev,next,e,halo,edge,edge,halo);
                }
                prev = next;
            }
        }

        private void Spark(Vector2 p, float r, Color c)
        {
            Glow(p, r * 2.1f, Alpha(c, .16f), 1, 12);
            for (int k = 0; k < 4; k++)
            {
                Vector2 d = Polar(90*k), n = V(-d.y,d.x);
                Tri(p-n*r*.14f, p+d*r, p+n*r*.14f, c,Alpha(c,.18f),c);
            }
        }

        private void Stars()
        {
            var random = new System.Random(1973);
            for (int k = 0; k < 1540; k++)
            {
                var p = V(random.Next(1920),random.Next(1080));
                float strength = (.18f + .76f * (float)random.NextDouble()) * (p.x < 700 ? .46f : 1);
                Color c = Alpha(k % 6 == 0 ? Honey : k % 3 == 1 ? Ice : White, strength);
                float r = k % 13 == 0 ? 2 : 1;
                if (k % 49 == 0) Spark(p, random.Next(4,13), p.x < 710 ? Alpha(c,.08f) : c);
                else Strip(p, p+V(r,0), p+V(r,r), p+V(0,r), c,c,c,c);
            }
        }

        private void Beam(Vector2 a, Vector2 b, Color c, float width, float offset)
        {
            var d = (b-a).normalized;
            var n = V(-d.y,d.x);
            for (int i = 1; i <= 3; i++)
            {
                var h = n * (i*i*width*1.56f);
                var mid = Alpha(c, .56f / i); var clear = Alpha(c, 0);
                // 晕光在起点逐渐展开，避免发射点出现平直的截面。
                var start = a + d * (width * i * 4);
                Strip(a, start+h, b+h, b, mid,clear,clear,mid);
                Strip(a, start-h, b-h, b, mid,clear,clear,mid);
            }
            LineTo(a,b,width,c);
            LineTo(a,b,width*.39f,Color.Lerp(c, White, .78f));
            float t = Mathf.Repeat(phase*.31f + offset, 1);
            Glow(Vector2.Lerp(a,b,t), 22, Alpha(White, .6f * Mathf.Sin(Mathf.PI*t)), .18f);
        }

        /// <summary>星盘上叠加切割水晶与七色扇形光谱，慢速公转的星芒作为菜单的视觉焦点。</summary>
        private void Prism()
        {
            var o = V(1260,540);
            Glow(o, 610, Alpha(new Color(.06f,.18f,.48f),.48f), 1, 64);
            var faint = Alpha(Honey,.36f);
            Arc(o, 394, faint, 1,0,360,240);
            Arc(o, 389, Alpha(Honey,.23f),1,0,360,240);
            Arc(o, 354, Alpha(Ice,.32f),1,0,360,212);
            Arc(o, 306, Alpha(Honey,.42f),1,0,360,180);
            for (int k=0; k<180; k++)
            {
                var d = Polar(2*k+phase*.93f);
                bool major = k%15==0;
                LineTo(o+d*361, o+d*(major?387:k%5==0?377:368), major?2:1, Alpha(Honey, major?.92f:.49f));
                if (!major) continue;
                var p = o+d*394;
                Glow(p, 5, Honey);
                Arc(o, 318, Alpha(Honey,.55f), 2, k*2+phase*.93f+3, 12, 12);
            }
            for (int k=0; k<4; k++)
            {
                var d = Polar(90*k); var n = V(-d.y,d.x);
                var p = o+d*394;
                Tri(p+n*9, p+d*42, p-n*9, faint,Honey,faint);
                Spark(p, 16,Honey);
                LineTo(o+d*445,o+d*478,1,faint);
            }
            var prev = Vector2.zero;
            for (int k=0;k<=200;k++)
            {
                var d = Polar(1.8f*k);
                var q = o + Polar(-28)*d.x*570 + Polar(62)*d.y*210;
                if (k>0) LineTo(prev,q,1,Alpha(Ice,.33f));
                prev = q;
            }
            for (int k=0;k<3;k++)
            {
                var p = o + Polar(224 + k*115 + phase*2)*354;
                Spark(p, 16+3*Mathf.Sin(phase+k),Honey);
                Arc(p,8,Alpha(Honey,.8f),1,0,360,16);
            }

            Vector2 tip = V(1260,285), l=V(989,730), r=V(1531,730), ridge=V(1260,620);
            Vector2 shift = V(62,-33);
            var blue = new Color32(43,98,204,255);
            var purple = new Color32(131,99,241,255);
            Tri(tip+shift,l+shift,r+shift,Alpha(Ice,.49f),Alpha(blue,.24f),Alpha(purple,.56f));
            Strip(tip,tip+shift,r+shift,r,Alpha(White,.82f),Alpha(Ice,.31f),Alpha(purple,.74f),Alpha(blue,.84f));
            Tri(tip,l,ridge,Alpha(White,.72f),Alpha(Cyan,.54f),Alpha(blue,.13f));
            Tri(tip,ridge,r,Alpha(Ice,.58f),Alpha(blue,.17f),Alpha(purple,.6f));
            Tri(l,ridge,r,Alpha(Ice,.86f),Alpha(blue,.24f),Alpha(Ice,.68f));
            var center = V(1260,512);
            for (int k=0;k<3;k++)
            {
                var a = k==0?tip:k==1?l:r;
                var b = k==0?l:k==1?r:tip;
                var inner = Vector2.Lerp(a,center,.105f);
                var innerB = Vector2.Lerp(b,center,.105f);
                Strip(a,b,innerB,inner,Alpha(White,.62f), Alpha(Ice,.29f),Alpha(blue,.03f),Alpha(Cyan,.28f));
                Tri(a, Vector2.Lerp(b,a,.54f), ridge,Alpha(White,.45f),Alpha(Ice,.03f),Alpha(Cyan,.08f));
                LineTo(a+shift,b+shift,1.6f,Alpha(Ice,.65f));
                LineTo(a,a+shift,2,Ice);
                LineTo(a,ridge,1.3f,Alpha(White,.7f));
                LineTo(inner,innerB,1.4f,Alpha(White,.89f));
                LineTo(a,b,7,Alpha(Ice,.3f));
                LineTo(a,b,2.6f,White);
                Glow(a,78,Alpha(Cyan,.27f));
                Spark(a,27,White);
            }
            var entry = V(1105,540);
            Beam(V(736,540), entry, Ice, 4.4f,0);
            Spark(V(736,540),20,Honey);
            for (int k=0;k<7;k++)
            {
                float delta = k-3;
                var tint = Color.HSVToRGB(k*.122f,.75f,1);
                var exit = V(1415+delta*7.3f,540+delta*12);
                var dest = V(1920,540+delta*108);
                dest = Vector2.LerpUnclamped(exit,dest,1.86f);
                if (k>0)
                {
                    var last = Color.HSVToRGB((k-1)*.122f,.75f,1);
                    Strip(exit-V(7.3f,12), exit, dest, dest-V(-6.28f,190.56f), Alpha(last,.36f),Alpha(tint,.36f),Alpha(tint,0),Alpha(last,0));
                }
                Beam(entry,exit,tint,2.8f,.3f);
                Beam(exit,dest,tint,3.6f,.58f);
                Glow(exit,64,Alpha(tint,.5f));
                Spark(exit,14,White);
            }
            Glow(entry,132,Alpha(Ice,.53f));
            Spark(entry,60,White);
            Glow(ridge+V(0,152), 284,Alpha(blue,.56f),.12f);
            Glow(ridge+V(0,152), 218,Alpha(Ice,.45f),.016f);
        }

        private void Icon()
        {
            var c = color;
            var m = V(20,20);
            void Stroke(float x,float y,float xx,float yy) => LineTo(V(x,y),V(xx,yy),2.15f,c);
            void Diamond(Vector2 p,float r)
            {
                for (int i=0;i<4;i++) LineTo(p+Polar(i*90)*r,p+Polar((i+1)*90)*r,2,c);
            }
            switch (motif)
            {
                case Motif.Compass:
                    Arc(m,15,c,1.4f);
                    Diamond(m,10);
                    for (int j=0;j<4;j++)
                    {
                        var d = Polar(90*j); var n = V(-d.y,d.x);
                        Tri(m+n*3,m+d*20,m-n*3,c,c,c);
                    }
                    break;
                case Motif.Book:
                    Stroke(3,7,20,11); Stroke(37,7,20,11); Stroke(20,11,20,34);
                    Stroke(3,30,20,34); Stroke(37,30,20,34); Stroke(3,7,3,30); Stroke(37,7,37,30);
                    break;
                case Motif.Orbit:
                    Arc(m,13,c,2); Spark(m,10,c);
                    Stroke(1,32,39,8); Glow(V(33,11),5,c);
                    break;
                case Motif.Infinity:
                    var prev = m;
                    for(int k=1;k<=56;k++)
                    {
                        float a=k*Mathf.PI/28;
                        var p=m+V(18*Mathf.Sin(a),9*Mathf.Sin(2*a));
                        LineTo(prev,p,2.3f,c); prev=p;
                    }
                    break;
                case Motif.Build:
                    Stroke(4,26,25,5); Stroke(25,5,35,15); Stroke(35,15,14,36);
                    Stroke(4,26,3,37); Stroke(3,37,14,36); Stroke(21,9,31,19); Stroke(4,26,14,36);
                    break;
                case Motif.Lab:
                    Stroke(12,5,28,5); Stroke(15,5,15,16); Stroke(25,5,25,16);
                    Stroke(15,16,4,35); Stroke(25,16,36,35); Stroke(4,35,36,35); Stroke(10,25,30,25);
                    break;
                case Motif.Play: Tri(V(10,3),V(10,37),V(37,20),c,c,c); break;
                case Motif.Lock:
                    Arc(V(20,17),9,c,2.5f,180,180,20);
                    Stroke(8,17,32,17); Stroke(8,17,8,35); Stroke(32,17,32,35); Stroke(8,35,32,35); Stroke(20,23,20,29);
                    break;
                case Motif.Forward: Stroke(14,8,26,20); Stroke(26,20,14,32); break;
                case Motif.Chapters:
                    Diamond(V(20,10),7); Diamond(V(20,30),7); Diamond(V(10,20),7); Diamond(V(30,20),7);
                    break;
                case Motif.Settings:
                    Arc(m,6,c,2.6f); Arc(m,13,c,2.5f);
                    for(int j=0;j<8;j++) LineTo(m+Polar(j*45)*13,m+Polar(j*45)*18,3.8f,c);
                    break;
                case Motif.Exit: Arc(m,15,c,2.6f,-62,304); Stroke(20,1,20,20); break;
                case Motif.Pause: LineTo(V(14,6),V(14,34),4,c); LineTo(V(26,6),V(26,34),4,c); break;
                case Motif.Undo: case Motif.Redo:
                    float sign = motif==Motif.Undo?1:-1;
                    Arc(m,14,c,2.5f,sign>0?195:-15,212*sign);
                    Stroke(20-16*sign,4,20-14*sign,17); Stroke(20-14*sign,17,20-3*sign,14);
                    break;
                case Motif.Reset:
                    Arc(m,14,c,2.5f,190,302); Stroke(4,4,6,17); Stroke(6,17,18,15); break;
                case Motif.Hint:
                    Arc(V(20,16),12,c,2.4f,126,288); Stroke(13,25,15,30); Stroke(27,25,25,30);
                    Stroke(14,30,26,30); Stroke(16,35,24,35); break;
                case Motif.Angle: Stroke(35,6,5,33); Stroke(5,33,37,33); Arc(V(5,33),18,c,2,-42,42,12); break;
                case Motif.Pulse: Stroke(1,21,10,21); Stroke(10,21,16,7); Stroke(16,7,23,33); Stroke(23,33,30,21); Stroke(30,21,39,21); break;
                case Motif.Close: Stroke(8,8,32,32); Stroke(8,32,32,8); break;
                case Motif.Star:
                    for(int j=0;j<10;j++)
                        Tri(m,m+Polar(36*j-90)*(j%2==0?19:9),m+Polar(36*j-54)*(j%2==0?9:19),c,c,c);
                    Glow(m,26,Alpha(c,.18f)); break;
                case Motif.Laurel:
                    Arc(m,18,Alpha(c,.45f),1,12,156); Arc(m,18,Alpha(c,.45f),1,192,156);
                    Spark(m,16,c); break;
            }
        }

        private Vector2 incoming, outgoing, normal;

        /// <summary>光路回放的局部放大镜。图形与光学台同向，只将世界 Y 轴翻转到画框坐标系。</summary>
        internal void SetReflection(Vector2 incident, Vector2 reflected, Vector2 hitNormal)
        {
            incoming = V(-incident.x, incident.y).normalized;
            outgoing = V(reflected.x, -reflected.y).normalized;
            normal = V(hitNormal.x, -hitNormal.y).normalized;
            if (Vector2.Dot(normal,incoming) < 0) normal = -normal;
            SetVerticesDirty();
        }

        private void ReflectionDiagram()
        {
            var p = V(150,150);
            Glow(p,170,Alpha(Ice,.15f));
            Arc(p,141,Line,2);
            Arc(p,125,Alpha(Ice,.32f));
            for (int i=0; i<72; i++)
            {
                var v=Polar(i*5);
                LineTo(p+v*130,p+v*(i%9==0?145:136),i%9==0?2:1,i%9==0?Gold:Muted);
            }
            if (normal == Vector2.zero) { Spark(p,32,Gold); return; }
            var edge=V(-normal.y,normal.x);
            LineTo(p-edge*113,p+edge*113,5,White);
            for (int i=-9; i<=9; i++)
                LineTo(p+edge*(i*11),p+edge*(i*11+7)-normal*13,2,Muted);
            for (int i=0; i<10; i++)
                LineTo(p+normal*(12*i),p+normal*(12*i+7),2,White);
            void Direction(Vector2 ray, bool inward, Color tint)
            {
                var tip = p + ray*(inward?62:95);
                var side = V(-ray.y,ray.x)*6;
                var tail = tip+ray*(inward?14:-14);
                LineTo(p,p+ray*116,10,Alpha(tint,.18f));
                LineTo(p,p+ray*116,3.5f,tint);
                Tri(tip,tail+side,tail-side,tint,tint,tint);
                Arc(p,40,tint,2,Mathf.Atan2(normal.y,normal.x)*Mathf.Rad2Deg,Vector2.SignedAngle(normal,ray),16);
            }
            Direction(incoming,true,Cyan);
            Direction(outgoing,false,Gold);
            Spark(p,13,White);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            mesh=vh; mesh.Clear();
            var rect = rectTransform.rect;
            origin=V(rect.xMin,rect.yMax);
            scale = motif==Motif.Sky || motif==Motif.Prism || motif==Motif.Atlas ? 1f : rect.width / 40f;
            if (motif==Motif.Prism) Prism();
            else if (motif==Motif.Sky) Stars();
            else if (motif==Motif.Atlas) DrawAtlas();
            else if (motif==Motif.Trail) { scale=1; DrawTrail(); }
            else if (motif==Motif.Support) { scale=1; DrawSupportPad(); }
            else if (motif==Motif.Brief) { scale=1; DrawBrief(); }
            else if (motif==Motif.Reflection) { scale = rect.width/300f; ReflectionDiagram(); }
            else Icon();
            mesh=null;
        }
    }
}
