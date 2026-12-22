// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>远征星砂。用一张动态网格绘制晶体、充能环和收集时的星尘，光束白芯始终位于晶体上方。</summary>
    public sealed class StardustField : System.IDisposable
    {
        private static readonly Color Gold = new Color(1f,.78f,.36f);
        private static readonly Color Ivory = new Color(1f,.97f,.84f);
        private const float BurstDuration = .72f;
        private readonly float[] bursts = new float[3];
        private readonly Transform root;
        private readonly Mesh mesh;
        private readonly List<Vector3> vertices = new List<Vector3>(2048);
        private readonly List<Color32> tints = new List<Color32>(2048);
        private readonly List<int> indices = new List<int>(3072);
        private float age;
        private int previous;

        public StardustField(ProceduralSpriteFactory art)
        {
            root = VisualGeometry.Child(art.transform,"Stardust");
            root.position = Vector3.zero;
            mesh = new Mesh { name = "Stardust" };
            mesh.MarkDynamic();
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = art.SolidMaterial;
            renderer.sortingLayerName = LuminaSorting.LaserGlow;
            renderer.sortingOrder = 10;
        }

        public void SetVisible(bool visible)
        {
            if (root && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        }

        /// <summary>顺序模式只点亮当前晶体，同时模式共享充能进度。每颗晶体独立计时，快速连续收集也能完整播放。</summary>
        public void Refresh(float dt, Vector2[] points, Color[] colors, int completed, float charge, bool simultaneous)
        {
            if (!root || !root.gameObject.activeSelf) return;
            age += dt;
            charge = Mathf.Clamp01(charge);
            vertices.Clear();
            tints.Clear();
            indices.Clear();
            for (int i = 0; i < points.Length; i++)
            {
                if (i < completed)
                {
                    bursts[i] = i >= previous ? BurstDuration : Mathf.Max(0, bursts[i] - dt);
                    if (bursts[i] > 0) Scatter(points[i], colors[i], 1 - bursts[i] / BurstDuration);
                    continue;
                }
                bool active = simultaneous || i == completed;
                Crystal(points[i], colors[i], active, active ? charge : 0);
            }
            previous = completed;
            if (vertices.Count == 0 && mesh.vertexCount == 0) return;
            mesh.Clear();
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetColors(tints);
            mesh.SetTriangles(indices,0);
        }

        private static Color Fade(Color c, float opacity) => new Color(c.r,c.g,c.b,opacity);

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color near, Color far)
        {
            int n = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            tints.Add(near); tints.Add(near); tints.Add(far); tints.Add(far);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
        }

        /// <summary>将圆环沿极角细分成梯形，内外缘颜色独立插值。负扫角对应顺时针充能。</summary>
        private void Arc(Vector2 p, float inner, float outer, float start, float sweep, Color inside, Color outside)
        {
            int steps = Mathf.CeilToInt(Mathf.Abs(sweep) / 9);
            Vector2 a = VisualGeometry.Unit(start);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 b = VisualGeometry.Unit(start + sweep * i / steps);
                Quad(p+a*inner, p+b*inner, p+b*outer, p+a*outer, inside, outside);
                a = b;
            }
        }

        private void Spark(Vector2 p, Vector2 axis, float length, float width, Color tint)
        {
            Vector2 side = Vector2.Perpendicular(axis) * width;
            Quad(p+axis*length, p+side, p-axis*length, p-side, tint, Fade(Ivory,tint.a));
        }

        /// <summary>金边标示可收集状态，晶体切面保留对应光色。充能时外圈的游星停在进度前沿。</summary>
        private void Crystal(Vector2 p, Color color, bool active, float charge)
        {
            float pulse = .5f + .5f * Mathf.Sin(age*3.4f);
            float size = active ? .93f + pulse*.07f - charge*.12f : .76f;
            float opacity = active ? 1 : .38f;
            var hue = Color.Lerp(color, Color.white, .17f);
            var rim = active ? Gold : Fade(hue, .43f);
            var x = Vector2.right * (.16f * size);
            var y = Vector2.up * (.255f * size);
            Arc(p,0,.43f,0,360,Fade(hue,opacity*(.42f+.3f*charge)),Fade(hue,0));
            Quad(p+y,p+x,p-y,p-x,rim,active ? Ivory : rim);
            x *= .8f;
            y *= .8f;
            var glint = p + x * (.27f * Mathf.Sin(age*2.5f));
            Quad(p+y,p+x,glint,glint,Fade(hue*.52f,opacity),Fade(hue,opacity));
            Quad(p-x,p+y,glint,glint,Fade(Ivory,opacity),Fade(hue,opacity));
            Quad(p-y,p-x,glint,glint,Fade(hue*.32f,opacity),Fade(hue,opacity));
            Quad(p+x,p-y,glint,glint,Fade(hue,opacity),Fade(Color.white,opacity));
            if (!active) return;

            Arc(p,.31f,.33f,0,360,Fade(rim,.52f),Fade(rim,.25f));
            float angle = charge > 0 ? 90 - 360*charge : 90 - 52*age;
            if (charge > 0)
                Arc(p,.294f,.344f,90,-360*charge,Ivory,Gold);
            else
                Arc(p,.307f,.335f,angle,62,Gold,Fade(Gold,.45f));
            var u = VisualGeometry.Unit(angle);
            Spark(p+u*.32f, u, .055f, .036f, Ivory);
            Spark(p-u*.32f, u, .037f, .024f, Gold);
        }

        /// <summary>碎光先沿不同半径散开，再旋转收束。包络的两端都回到星砂中心。</summary>
        private void Scatter(Vector2 p, Color color, float t)
        {
            float radius = Mathf.Sin(Mathf.PI * Mathf.Sqrt(t));
            float light = 1-t;
            float edge = .34f + .52f*(1-light*light);
            Arc(p,edge-.09f,edge,0,360,Fade(color,0),Fade(Gold,light*light));
            Arc(p,0,.92f*light,0,360,Fade(Ivory,light),Fade(color,0));
            for (int j = 0; j < 12; j++)
            {
                var direction = VisualGeometry.Unit(j*30 + 96*t*t);
                var position = p + radius*(.50f + (j%3)*.14f)*direction;
                Spark(position,direction,.105f*light,.036f*light,Fade(j%2 == 0 ? Gold : color,light));
            }
        }

        public void Dispose()
        {
            SetVisible(false);
            if (root) Object.Destroy(root.gameObject);
            if (mesh) Object.Destroy(mesh);
        }
    }
}
