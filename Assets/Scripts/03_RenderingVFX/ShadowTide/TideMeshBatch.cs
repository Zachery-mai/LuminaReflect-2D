// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.RenderingVFX.ShadowTide
{
    /// <summary>同材质图元共享动态网格；线宽、环弧和填充全部由顶点几何描述。</summary>
    internal sealed class TideMeshBatch
    {
        readonly List<Vector3> points = new List<Vector3>(4096);
        readonly List<Color32> colors = new List<Color32>(4096);
        readonly List<Vector2> uv = new List<Vector2>(4096);
        readonly List<int> indices = new List<int>(8192);
        internal readonly Mesh Mesh;

        internal TideMeshBatch(Transform root, string name, Material material, int order)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root,false);
            Mesh = new Mesh { name = name }; Mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = Mesh;
            var renderer = go.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material; renderer.sortingOrder = order;
        }

        internal void Clear() { points.Clear(); colors.Clear(); uv.Clear(); indices.Clear(); }
        internal int Vertex(Vector2 p, Color c, Vector2 tex = default)
        {
            int i = points.Count; points.Add(p); colors.Add(c); uv.Add(tex); return i;
        }
        internal void Triangle(int a, int b, int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
        internal void Line(Vector2 a, Vector2 b, float width, Color c)
        {
            Vector2 n = Vector2.Perpendicular((b-a).normalized) * (.5f * width);
            int i = Vertex(a-n,c,Vector2.zero);
            Vertex(b-n,c,Vector2.right); Vertex(b+n,c,Vector2.one); Vertex(a+n,c,Vector2.up);
            Triangle(i,i+1,i+2); Triangle(i,i+2,i+3);
        }

        internal void Ring(Vector2 center, float radius, int sides, float width, Color c,
            float angle = 0, float sweep = 360, bool fill = false)
        {
            Vector2 step = Dir(sweep/sides), arm = Dir(angle)*radius;
            int middle = fill ? Vertex(center,c) : 0;
            int last = fill ? Vertex(center+arm,c) : 0;
            for (int i = 0; i < sides; i++)
            {
                Vector2 next = new Vector2(arm.x*step.x-arm.y*step.y,arm.x*step.y+arm.y*step.x);
                if (fill) { int end = Vertex(center+next,c); Triangle(middle,last,end); last=end; }
                else Line(center+arm,center+next,width,c);
                arm = next;
            }
        }

        internal static Vector2 Dir(float deg) => Lumina.OpticsCore.ShadowTide.ShadowSpatialGridTracer.Unit(deg);
        internal void Upload()
        {
            Mesh.Clear(false); Mesh.SetVertices(points); Mesh.SetColors(colors); Mesh.SetUVs(0,uv);
            Mesh.SetTriangles(indices,0,false); Mesh.bounds = new Bounds(Vector3.zero,new Vector3(32,20,2));
        }
    }
}
