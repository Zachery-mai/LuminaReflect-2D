// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using Lumina.OpticsCore;
using Lumina.GameplayLogic.KineticCity;

namespace Lumina.LevelsUI.KineticCity
{
    /// <summary>在实验台内选取不与现有机构相交的工位，新增冰晶接入最近的新增水池。</summary>
    internal static class KineticSandbox
    {
        internal static readonly string[] Names={"太阳帆车","风车石闸","折射冰块","连通水池","热弯镜","吊索落棱","平面镜"};
        private static readonly Rect[] Footprints={
            Rect.MinMaxRect(-.25f,-1.42f,1.22f,.98f),Rect.MinMaxRect(-.95f,-.95f,1.42f,1.2f),
            Rect.MinMaxRect(-.60f,-.50f,.65f,.50f),Rect.MinMaxRect(-.72f,-.22f,2.72f,1.23f),
            Rect.MinMaxRect(-.73f,-.1f,.73f,.1f),Rect.MinMaxRect(-.10f,-2.85f,1.66f,.1f),
            Rect.MinMaxRect(-.46f,-.46f,.46f,.46f) };

        private static bool Open(KineticWorld w,Rect box)
        {
            if (box.xMin< -8 || box.xMax>8 || box.yMin< -3.8f || box.yMax>3.8f) return false;
            foreach (var d in w.Devices)
            {
                foreach (var f in d.Faces)
                {
                    var v=f.GetWorldConvexPolygon();
                    if (v.Length==0) continue;
                    Vector2 min=v[0], max=v[0];
                    foreach (var p in v) { min=Vector2.Min(min,p); max=Vector2.Max(max,p); }
                    if (box.Overlaps(Rect.MinMaxRect(min.x-.12f,min.y-.12f,max.x+.12f,max.y+.12f))) return false;
                }
            }
            foreach (var e in w.Emitters) if (box.Contains(e.Origin)) return false;
            return true;
        }
        internal static KineticDevice Add(KineticWorld w,int kind)
        {
            if (!w.Sandbox || kind<0 || kind>=Names.Length) return null;
            for (int y=0;y<8;y++)
            for (int x=0;x<16;x++)
            {
                Vector2 p=new Vector2(-7.5f+x,3.35f-y*.92f);
                Rect space=Footprints[kind]; space.position+=p;
                if (!Open(w,space)) continue;
                KineticDevice d;
                switch (kind)
                {
                    case 0: d=new SailCart(w,p); break;
                    case 1: d=new GearMill(w,p,p+new Vector2(1.36f,0)); break;
                    case 2: d=new MeltingIce(w,p); break;
                    case 3: d=new WaterTank(w,p) { MountHeight=.4f }; break;
                    case 4: d=new ThermalMirror(w,p,-90); break;
                    case 5: d=new FusePrism(w,p); break;
                    default: d=new OpticalPlate(w,"自由平面镜",p,135,.55f,OpticalSurfaceType.PlaneMirror,true); break;
                }
                d.Added=true;
                foreach (var item in w.Devices)
                    if (item is MeltingIce ice && ice.Added)
                    {
                        float best=float.PositiveInfinity;
                        foreach (var other in w.Devices)
                            if (other is WaterTank tank && (tank.Position-ice.Position).sqrMagnitude<best)
                            { ice.Drain=tank; best=(tank.Position-ice.Position).sqrMagnitude; }
                    }
                d.Reset(); w.Preview();
                return d;
            }
            return null;
        }
    }
}