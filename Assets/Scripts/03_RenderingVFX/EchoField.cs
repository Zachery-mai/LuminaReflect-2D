// Module 3: 光束渲染与场景美术 (翟子璇)
using Lumina.GameplayLogic;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>位于器件下方的星盘、镜界与空间折痕。只取运行时的角度与变换基，装饰不参与射线碰撞。</summary>
    public sealed class EchoField
    {
        private static readonly Color Gold=new Color(1f,.79f,.45f);
        private static readonly Color Cyan=new Color(.25f,.92f,1f);
        private static readonly Color Pink=new Color(1f,.42f,.95f);
        private static readonly Color Violet=new Color(.61f,.56f,1f);
        private readonly Transform root;
        private readonly StrokePool ink;
        private readonly SpriteRenderer[] lights;
        private readonly SpriteRenderer[] stars;
        private static Color Fade(Color color,float opacity) => new Color(color.r,color.g,color.b,opacity);

        public EchoField(ProceduralSpriteFactory art,int index)
        {
            root=VisualGeometry.Child(art.transform,"Echo observatory");
            ink=new StrokePool(root,art.SolidMaterial,LuminaSorting.Constraints);
            int count=index==3 ? 1 : index==4 ? 2 : index==5 ? 2 : 1;
            lights=new SpriteRenderer[count];
            stars=new SpriteRenderer[count];
            SpriteRenderer Light(LabSprite sprite)
            {
                var s=VisualGeometry.Child(root,"Orbit").gameObject.AddComponent<SpriteRenderer>();
                s.sprite=art.GetSprite(sprite);
                s.sharedMaterial=art.AdditiveMaterial;
                s.sortingLayerName=LuminaSorting.Background;
                s.sortingOrder=4;
                return s;
            }
            for (int i=0;i<count;i++)
            {
                lights[i]=Light(LabSprite.Glow);
                stars[i]=Light(LabSprite.Star);
            }
        }

        private void Shine(int i,Vector2 p,Color color,Vector2 star,float size,float glow)
        {
            var l=lights[i];
            l.transform.position=p;
            l.transform.localScale=Vector3.one*glow;
            l.color=Fade(color,.24f);
            var s=stars[i];
            s.transform.position=star;
            s.transform.localScale=Vector3.one*size;
            s.color=color;
        }

        private void Arc(Vector2 p,float r,float start,float span,Color color,float width)
        {
            VisualGeometry.Arc(ink.Take(color,width),p,r,start,span,Mathf.CeilToInt(Mathf.Abs(span)/6)+1);
        }

        /// <summary>回响镜显示真实录制角度与重演进度。开启自动封存后，主镜双翼跟随当前分身变色。</summary>
        public void Echoes(float age,Vector2 master,Vector2[] p,EchoTrack[] tapes,int count,bool autoSeal)
        {
            ink.Begin();
            float pulse=(1+Mathf.Sin(age*3.5f))*.5f;
            var wing=autoSeal ? (count==0 ? Cyan : Pink) : Gold;
            for (int sign=-1;sign<=1;sign+=2)
            {
                var anchor=master+Vector2.up*sign*1.03f;
                var tip=anchor+Vector2.up*sign*.14f;
                ink.Segment(anchor+Vector2.left*.21f,tip,wing,.027f);
                ink.Segment(anchor+Vector2.right*.21f,tip,wing,.027f);
                if (autoSeal)
                    Arc(master,.95f,sign*90-22,44,Fade(wing,.48f+.5f*pulse),.032f);
            }
            for (int i=0;i<tapes.Length;i++)
            {
                Color c=i==0 ? Cyan : Pink;
                bool stored=i<count;
                float cursor=stored ? 90-360*tapes[i].Position : tapes[i].Angle;
                float opacity=i>count ? .29f : 1;
                Shine(i,p[i],Fade(c,opacity),p[i]+VisualGeometry.Unit(cursor)*.94f,.31f+.12f*pulse,3.4f);
                Arc(p[i],.85f,0,360,Fade(c,.28f*opacity),.015f);
                Arc(p[i],.91f,0,360,Fade(c,.18f*opacity),.041f);
                for (int tick=0;tick<24;tick++)
                {
                    Vector2 d=VisualGeometry.Unit(tick*15f);
                    ink.Segment(p[i]+d*.85f,p[i]+d*(tick%3==0 ? .99f : .91f),Fade(c,opacity*.60f),.017f);
                }
                if (stored) Arc(p[i],.945f,90,-360*tapes[i].Position,Fade(Gold,.78f),.029f);
                else for (int k=0;k<2;k++)
                    Arc(p[i],.945f,cursor+180*k-27,54,Fade(c,(.53f+.4f*pulse)*opacity),.028f);
            }
            ink.End();
        }

        /// <summary>金色止动环的四个刻度固定在世界坐标轴上，区分冻结镜与仍可旋转的主镜。</summary>
        private void Brake(Vector2 pivot)
        {
            for (int i=0;i<4;i++)
            {
                var d=VisualGeometry.Unit(i*90);
                Arc(pivot,.87f,i*90+6,78,Gold,.025f);
                ink.Segment(pivot+d*.80f,pivot+d*.94f,Gold,.04f);
            }
        }

        /// <summary>两色平行星界与联动转向环。方向随当前联动方式实时切换。</summary>
        public void Twins(float age,Vector2 left,Vector2 right,Vector2 high,Vector2 low,bool mirror,bool frozen)
        {
            ink.Begin();
            for (int i=0;i<2;i++)
            {
                float sign=2*i-1;
                var color=i==0 ? Cyan : Pink;
                var seam=Vector2.right*sign*.23f;
                float t=age*.18f;
                float y=3.14f*Mathf.Sin(i==0 || !mirror ? t : -t);
                Shine(i,Vector2.right*sign*3.7f,color,seam+Vector2.up*y,.4f,10f);
                ink.Segment(seam+Vector2.up*3.32f,seam-Vector2.up*3.32f,Fade(color,.85f),.018f);
                if (frozen) Brake(i==0 ? low : right);
                float spin=i==1 && mirror ? -1 : 1;
                var pivot=i==0 ? left : frozen ? high : right;
                for (int a=0;a<3;a++)
                {
                    float angle=spin*age*29+120*a;
                    Arc(pivot,.9f,angle,78*spin,Fade(color,.53f),.022f);
                    var d=VisualGeometry.Unit(angle+78*spin);
                    ink.Segment(pivot+.90f*d,pivot+.80f*d-.09f*spin*Vector2.Perpendicular(d),color,.026f);
                }
                if (!frozen) Arc(i==0 ? low : high,.88f,i==0 ? 5 : -175,170,Fade(color,.68f),.02f);
            }
            ink.End();
        }

        /// <summary>金色短边标记碎片局部的北向，双面对角线映射出翻折前后的手性。</summary>
        public void Fold(float age,Vector2 x,Vector2 y,bool back)
        {
            ink.Begin();
            var hue=back ? Cyan : Violet;
            float pulse=.5f+.5f*Mathf.Sin(age*3);
            Shine(0,Vector2.zero,hue,2.32f*y,.42f+.14f*pulse,7.4f);
            for (int i=0;i<4;i++)
            {
                Vector2 a=i==0 ? x : i==1 ? y : i==2 ? -x : -y;
                Vector2 b=i==0 ? y : i==1 ? -x : i==2 ? -y : x;
                var start=2.14f*a;
                ink.Segment(start-b*2.14f,start+b*2.14f,Fade(Gold,.75f),.020f);
                ink.Segment(2.07f*a-b*2.07f,2.07f*a+b*2.07f,Fade(hue,.69f),.012f);
                ink.Segment(start+b*1.69f,1.69f*a+b*2.14f,Gold,.032f);
                ink.Segment(start+b*1.54f,1.54f*a+b*2.14f,Fade(hue,.78f),.016f);
                for (int j=0;j<9;j++)
                {
                    float z=(j-4)*.35f;
                    ink.Segment(start+b*z,start+b*z+a*(j==4 ? .19f : .07f),Fade(Gold,.63f),.018f);
                }
                ink.Segment(a*1.98f,b*1.98f,Fade(hue,.23f),.018f);
            }
            ink.Segment(y*2.42f,y*2.14f-x*.23f,Gold,.035f);
            ink.Segment(y*2.42f,y*2.14f+x*.23f,Gold,.035f);
            ink.End();
        }

        public void Dispose()
        {
            if (!root) return;
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }
    }
}
