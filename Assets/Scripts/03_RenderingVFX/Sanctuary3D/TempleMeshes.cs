// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.RenderingVFX.Sanctuary3D
{
    /// <summary>共享的单位低多边形模型。每个三角面烘焙独立法线与方向光顶点色。</summary>
    internal sealed class TempleMeshes
    {
        internal readonly Mesh Box, Column, Crystal, Ring;
        private readonly List<Vector3> points=new List<Vector3>(), normals=new List<Vector3>();
        private readonly List<Color32> colors=new List<Color32>();
        private readonly List<Vector2> uv=new List<Vector2>();
        private readonly List<int> indices=new List<int>();
        internal TempleMeshes()
        {
            for(int axis=0;axis<3;axis++)
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector3 n=Vector3.zero,u=Vector3.zero,v=Vector3.zero;
                    n[axis]=sign*.5f; u[(axis+1)%3]=.5f; v[(axis+2)%3]=.5f;
                    Quad(n-u-v,n+u-v,n+u+v,n-u+v,n);
                }
            Box=Finish("阶台");
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI/4,b=(i+1)*Mathf.PI/4;
                var p=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.5f;
                var q=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*.5f;
                Vector3 h=Vector3.up*.5f;
                Quad(p-h,q-h,q+h,p+h,p+q); Tri(h,p+h,q+h,h); Tri(-h,p-h,q-h,-h);
            }
            Column=Finish("八棱柱");
            for(int x=-1;x<=1;x+=2) for(int y=-1;y<=1;y+=2) for(int z=-1;z<=1;z+=2)
                Tri(Vector3.right*x*.5f,Vector3.up*y*.5f,Vector3.forward*z*.5f,new Vector3(x,y,z));
            Crystal=Finish("八面晶体");
            for(int i=0;i<32;i++) for(int j=0;j<6;j++)
            {
                Vector3 a=Torus(i,j), b=Torus(i+1,j), c=Torus(i+1,j+1), d=Torus(i,j+1);
                float angle=(i+.5f)*Mathf.PI/16;
                Vector3 mid=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*.46f;
                Quad(a,b,c,d,(a+b+c+d)*.25f-mid);
            }
            Ring=Finish("取景环");
        }
        private static Vector3 Torus(int i,int j)
        {
            float a=i*Mathf.PI/16, b=j*Mathf.PI/3, r=.46f+.04f*Mathf.Cos(b);
            return new Vector3(r*Mathf.Cos(a),r*Mathf.Sin(a),.04f*Mathf.Sin(b));
        }
        private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n)
        { Tri(a,b,c,n); Tri(a,c,d,n); }
        private void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 outward)
        {
            Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            if (Vector3.Dot(n,outward)<0) { var swap=b;b=c;c=swap;n=-n; }
            float shade=.68f+.32f*Mathf.Max(0,Vector3.Dot(n,new Vector3(-.4f,.85f,.35f).normalized));
            Color32 color=new Color(shade,shade,shade,1);
            int k=points.Count; points.Add(a);points.Add(b);points.Add(c);
            uv.Add(new Vector2(0,.5f));uv.Add(new Vector2(1,.35f));uv.Add(new Vector2(.5f,.65f));
            for(int i=0;i<3;i++) { indices.Add(k+i);normals.Add(n);colors.Add(color); }
        }
        private Mesh Finish(string name)
        {
            var mesh=new Mesh {name=name};
            mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
            points.Clear();normals.Clear();colors.Clear();uv.Clear();indices.Clear(); return mesh;
        }
        internal void Release()
        { Object.Destroy(Box);Object.Destroy(Column);Object.Destroy(Crystal);Object.Destroy(Ring); }
    }
}
