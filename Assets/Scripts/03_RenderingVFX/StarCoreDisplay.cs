// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>星核的三层机械星盘。刻度、扇形和指针在首次进入时合批，转动仅改变变换矩阵。</summary>
    internal sealed class StarCoreDisplay
    {
        private static readonly Color Gold = new Color(1f,.76f,.40f);
        private static readonly Color Ice = new Color(.33f,.85f,1f);
        private readonly Transform root, iris, dial, rim;
        private readonly SpriteRenderer shine, star;
        private readonly Mesh[] meshes = new Mesh[3];
        private readonly ProceduralSpriteFactory art;
        private int phase;
        private float age;

        internal StarCoreDisplay(Transform parent,ProceduralSpriteFactory factory)
        {
            art=factory;
            root=VisualGeometry.Child(parent,"Mechanical star core");
            root.position=Vector3.zero;
            iris=Layer("Iris",0);
            dial=Layer("Astrolabe",1);
            rim=Layer("Orbit",2);
            shine=Light(LabSprite.Glow);
            star=Light(LabSprite.Star);
        }

        internal void Dispose()
        {
            foreach (var m in meshes) if (m) Object.Destroy(m);
            if (root) Object.Destroy(root.gameObject);
        }

        private SpriteRenderer Light(LabSprite sprite)
        {
            var s=VisualGeometry.Child(root,sprite.ToString()).gameObject.AddComponent<SpriteRenderer>();
            s.sharedMaterial=art.AdditiveMaterial;
            s.sprite=art.GetSprite(sprite);
            s.sortingLayerName=LuminaSorting.Background;
            s.sortingOrder=5;
            return s;
        }

        private static Color Fade(Color c,float a) => new Color(c.r,c.g,c.b,a);

        private Transform Layer(string name,int index)
        {
            var t=VisualGeometry.Child(root,name);
            var mesh=meshes[index]=new Mesh { name=name };
            var points=new List<Vector3>();
            var colors=new List<Color32>();
            var indices=new List<int>();
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color near,Color far)
            {
                int n=points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                colors.Add(near); colors.Add(near); colors.Add(far); colors.Add(far);
                indices.Add(n); indices.Add(n+1); indices.Add(n+2);
                indices.Add(n); indices.Add(n+2); indices.Add(n+3);
            }
            void Band(float inner,float outer,float from,float span,Color near,Color far)
            {
                int count=Mathf.Max(1,Mathf.CeilToInt(span/3f));
                var a=VisualGeometry.Unit(from);
                for (int i=1;i<=count;i++)
                {
                    var b=VisualGeometry.Unit(from+span*i/count);
                    Quad(a*inner,b*inner,b*outer,a*outer,near,far);
                    a=b;
                }
            }
            if (index==0)
            {
                Band(0,.48f,0,360,new Color(.044f,.07f,.22f),new Color(.015f,.021f,.09f));
                Band(.44f,.49f,0,360,Gold,Fade(Gold,.08f));
                for (int j=0;j<8;j++)
                {
                    var u=VisualGeometry.Unit(j*45);
                    var v=Vector2.Perpendicular(u);
                    Quad(u*.09f,u*.25f+v*.07f,u*(j%2==0?.49f:.34f),u*.25f-v*.07f,Fade(Gold,.96f),Ice);
                    Band(.52f,.68f,j*45+1,39,Fade(Ice,.04f),Fade(Ice,.28f));
                    Band(.67f,.69f,j*45+1,39,Gold,Fade(Gold,.38f));
                }
            }
            else if (index==1)
            {
                Band(.78f,.80f,0,360,Fade(Gold,.68f),Fade(Gold,.5f));
                Band(.94f,.956f,0,360,Fade(Gold,.86f),Fade(Gold,.34f));
                for (int j=0;j<72;j++)
                {
                    bool major=j%6==0;
                    Band(.82f,major?1.04f:.90f,j*5,major?2.5f:1.1f,Fade(Gold,major?.9f:.38f),Fade(Gold,.16f));
                    if (major)
                    {
                        float a=j*5;
                        Band(.96f,1.06f,a+4,21,Fade(Ice,.25f),Fade(Ice,.02f));
                        Band(1.052f,1.066f,a+4,21,Fade(Ice,.62f),Fade(Ice,.23f));
                    }
                }
            }
            else
            {
                Band(1.31f,1.325f,0,360,Fade(Ice,.42f),Fade(Ice,.16f));
                Band(1.37f,1.384f,0,360,Fade(Gold,.34f),Fade(Gold,.17f));
                for (int j=0;j<6;j++)
                {
                    var u=VisualGeometry.Unit(j*60);
                    var v=Vector2.Perpendicular(u);
                    Quad(u*1.14f,u*1.32f+v*.07f,u*1.59f,u*1.32f-v*.07f,Gold,Fade(Gold,.18f));
                    Band(1.19f,1.218f,j*60+5,24,Fade(Ice,.57f),Fade(Ice,.34f));
                    Band(1.19f,1.204f,j*60+31,24,Fade(Ice,.23f),Fade(Ice,.09f));
                }
            }
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=art.SolidMaterial;
            r.sortingLayerName=LuminaSorting.Background;
            r.sortingOrder=1+index;
            return t;
        }

        internal void SetPhase(int value)
        {
            root.gameObject.SetActive(value>0);
            if (value==phase) return;
            phase=value;
            age=0;
            // 第三、四阶段中心留给实体黑洞和白光接收器。
            iris.gameObject.SetActive(value<=2 || value==5);
            star.enabled=iris.gameObject.activeSelf;
        }

        internal void Animate()
        {
            age+=Time.unscaledDeltaTime;
            float t=Time.unscaledTime;
            float breath=.5f+.5f*Mathf.Sin(t*2.4f);
            float bloom=phase==5?Mathf.SmoothStep(0,1,age):0;
            iris.localRotation=Quaternion.Euler(0,0,t*8);
            dial.localRotation=Quaternion.Euler(0,0,-t*(6+phase*3)+bloom*65);
            rim.localRotation=Quaternion.Euler(0,0,t*(4+phase*2)-bloom*42);
            dial.localScale=Vector3.one*(1+bloom*.61f);
            rim.localScale=Vector3.one*(1+bloom*1.13f);
            star.color=Color.Lerp(Ice,Gold,bloom);
            star.transform.localScale=Vector3.one*(.63f+.21f*breath+3.35f*bloom);
            shine.color=Fade(phase==3 ? new Color(.62f,.34f,1f) : phase==2 ? Ice : Gold,.11f+.06f*breath+.35f*bloom);
            shine.transform.localScale=Vector3.one*(3.48f+breath*.32f+3.5f*bloom);
        }
    }
}
