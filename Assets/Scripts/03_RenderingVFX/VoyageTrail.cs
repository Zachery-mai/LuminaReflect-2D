// Module 3: 光束渲染与场景美术 (翟子璇)
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>远征光束装饰。各光点共享一张动态网格与已有的柔光贴图，不改变光路或命中判定。</summary>
    public sealed class VoyageTrail : System.IDisposable
    {
        private const int Capacity = 288;
        private readonly int style;
        private readonly Transform root;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly Vector2 bounds;
        private readonly Vector3[] vertices = new Vector3[Capacity * 4];
        private readonly Color32[] colors = new Color32[Capacity * 4];
        private readonly float[] pathEnds = new float[64];
        private float age;
        private int used;

        /// <summary>样式依次为流萤、双星、彗尾和星雨。提前分配四边形及固定的纹理坐标和索引。</summary>
        public VoyageTrail(ProceduralSpriteFactory art, int style)
        {
            if (style < 1 || style > 4) return;
            this.style = style;
            root = VisualGeometry.Child(art.transform, "Voyage beam trail");
            root.position = Vector3.zero;
            mesh = new Mesh { name = "Voyage sparks" };
            mesh.MarkDynamic();
            var uv = new Vector2[vertices.Length];
            var indices = new int[Capacity * 6];
            for (int i = 0; i < Capacity; i++)
            {
                int v = i * 4, k = i * 6;
                uv[v] = Vector2.zero;
                uv[v + 1] = Vector2.right;
                uv[v + 2] = Vector2.one;
                uv[v + 3] = Vector2.up;
                indices[k] = indices[k + 3] = v;
                indices[k + 1] = v + 1;
                indices[k + 2] = indices[k + 4] = v + 2;
                indices[k + 5] = v + 3;
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = indices;
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.gameObject.AddComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.sharedMaterial = art.AdditiveMaterial;
            renderer.sortingLayerName = LuminaSorting.VFX;
            renderer.sortingOrder = -1;
            var pool = art.GetComponent<BeamSegmentPool>();
            bounds = pool && pool.VisibleHalfSize.x > 0 ? pool.VisibleHalfSize : new Vector2(8, 4.5f);
            var block = new MaterialPropertyBlock();
            block.SetTexture("_MainTex", art.GetTexture(LabSprite.Glow));
            block.SetVector("_VisibleHalfSize", new Vector4(bounds.x, bounds.y, 0, 0));
            renderer.SetPropertyBlock(block);
        }

        public void SetVisible(bool value)
        {
            if (root && root.gameObject.activeSelf != value) root.gameObject.SetActive(value);
        }

        /// <summary>沿父段累加光程，同一光点在反射后延续相位。虫洞仅传递相位，两端之间不插值。</summary>
        public void Refresh(RayTraceResult result, float dt)
        {
            if (!root || !root.gameObject.activeSelf) return;
            age += Mathf.Max(0, dt);
            int previous = used;
            used = 0;
            int count = result == null ? 0 : Mathf.Min(result.Segments.Count, pathEnds.Length);
            for (int i = 0; i < count && used < vertices.Length; i++)
            {
                var s = result.Segments[i];
                float start = s.ParentSegmentId < 0 ? 0 : pathEnds[s.ParentSegmentId];
                Vector2 delta = s.EndPoint - s.StartPoint;
                float length = delta.magnitude;
                pathEnds[i] = start + length;
                if (length < .2f || s.Color == LaserColor.None) continue;
                Vector2 dir = delta / length;
                // 逃逸射线只画到光学台边缘，避免在面板背后继续发射粒子。
                if (Mathf.Abs(dir.x) > .00001f)
                    length = Mathf.Min(length, (Mathf.Sign(dir.x) * bounds.x - s.StartPoint.x) / dir.x);
                if (Mathf.Abs(dir.y) > .00001f)
                    length = Mathf.Min(length, (Mathf.Sign(dir.y) * bounds.y - s.StartPoint.y) / dir.y);
                DrawSegment(s, start, dir, length);
            }
            renderer.enabled = used > 0;
            if (used < previous) System.Array.Clear(vertices, used, previous - used);
            if (used == 0) return;
            mesh.vertices = vertices;
            mesh.colors32 = colors;
        }

        /// <summary>以等光程间距排列光点，序号决定摇曳相位。靠近元件时逐渐收束，保留命中闪光的辨识度。</summary>
        private void DrawSegment(RaySegment segment, float start, Vector2 dir, float length)
        {
            float spacing = style == 1 ? 1.04f : style == 2 ? 1.65f : style == 3 ? 3.05f : 1.27f;
            float speed = style == 1 ? 1.12f : style == 2 ? 1.68f : style == 3 ? 3.08f : 2.44f;
            float offset = age * speed + .73f * segment.EmitterIndex + .57f - start;
            int serial = Mathf.FloorToInt(offset / spacing);
            Vector2 normal = new Vector2(-dir.y, dir.x);
            Color tint = Color.Lerp(segment.Color.ToUnityColor(), Color.white, .41f);
            float strength = Mathf.Lerp(.4f, 1, segment.Energy);
            for (float s = offset - serial * spacing; s < length && used < vertices.Length; s += spacing, serial--)
            {
                float fade = Mathf.Clamp01((Mathf.Min(s, length - s) - .13f) / .28f);
                if (fade <= 0) continue;
                float phase = serial * 2.4f + age * 3.2f;
                float brightness = strength * fade;
                var p = segment.StartPoint + s * dir;
                if (style == 1)
                {
                    // 流萤沿光束两侧错落漂移，明暗起伏与前进速度相互独立。
                    float side = (serial & 1) == 0 ? 1 : -1;
                    p += normal * (side * (.15f + .07f * Mathf.Sin(phase)) * fade);
                    float pulse = brightness * (.68f + .25f * Mathf.Cos(phase * 1.5f));
                    Spot(p, dir, .15f, .13f, tint, pulse);
                    Spot(p, dir, .36f * fade, .32f, tint, .26f * pulse);
                }
                else if (style == 2)
                {
                    // 双星沿椭圆轨道绕行，交替增强靠近观察者的一颗。
                    float depth = Mathf.Cos(phase);
                    Vector2 arm = (dir * (.11f * depth) + normal * (.2f * Mathf.Sin(phase))) * fade;
                    Spark(p + arm, dir, tint, brightness * (.75f + .2f * depth), fade);
                    Spark(p - arm, dir, tint, brightness * (.75f - .2f * depth), fade);
                }
                else
                {
                    bool shower = style == 4;
                    float side = (serial & 1) == 0 ? 1 : -1;
                    float spread = shower ? .17f + .09f * Mathf.Sin(phase) : .12f;
                    p += side * spread * fade * normal;
                    Spark(p, dir, tint, brightness, fade);
                    // 彗尾紧贴主光束，星雨则向两侧散开。尾段按本段已走距离裁剪，不能越过镜面或虫洞。
                    float tail = Mathf.Min(s - .08f, shower ? .56f : .96f);
                    int steps = shower ? 4 : 7;
                    for (int j = 1; j <= steps; j++)
                    {
                        float t = (float)j / steps;
                        float width = .088f - .054f * t;
                        var point = p - dir * (tail * t) + normal * (side * t * t * (shower ? .18f : .06f));
                        float span = Mathf.Min(tail * .42f, 2 * (s - tail * t));
                        Spot(point, dir, span, width, tint, brightness * (.7f - .6f * t));
                    }
                }
            }
        }

        private void Spark(Vector2 point, Vector2 dir, Color tint, float alpha, float fade)
        {
            Spot(point, dir, .17f, .17f, tint, alpha);
            Spot(point, dir, .56f * fade, .038f, tint, .82f * alpha);
            Spot(point, dir, .038f, .38f, tint, .72f * alpha);
        }

        /// <summary>将柔光纹理沿光束切向和法向分别缩放。多个光斑合批绘制，共用材质和顶点缓冲。</summary>
        private void Spot(Vector2 p, Vector2 dir, float width, float height, Color tint, float alpha)
        {
            if (used >= vertices.Length) return;
            Vector2 x = dir * (.5f * width);
            Vector2 y = new Vector2(-dir.y, dir.x) * (.5f * height);
            vertices[used] = p - x - y;
            vertices[used + 1] = p + x - y;
            vertices[used + 2] = p + x + y;
            vertices[used + 3] = p - x + y;
            tint.a = alpha;
            colors[used] = colors[used + 1] = colors[used + 2] = colors[used + 3] = (Color32)tint;
            used += 4;
        }

        public void Dispose()
        {
            SetVisible(false);
            if (mesh) Object.Destroy(mesh);
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
