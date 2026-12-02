// Module 1: 激光路径计算与反射算法 (陈嘉一)
using UnityEngine;

namespace Lumina.OpticsCore
{
    /// <summary>滤片默认筛选入射 RGB 分量；染色模式用指定光色替换入射光色。</summary>
    public enum ColorFilterMode { FilterMask, TintReplace }

    /// <summary>需要染色的滤片可额外实现此接口；普通滤片只需实现 IOpticalSurface。</summary>
    public interface IColorFilterMode
    {
        ColorFilterMode FilterMode { get; }
    }

    /// <summary>支持牛顿三棱镜物理色散的折射体可实现此接口，按 RGB 波长分别计算折射率。</summary>
    public interface IDispersiveSurface
    {
        bool IsDispersive { get; }
        float DispersionStrength { get; }
    }

    /// <summary>空间虫洞传送门契约：成对 Portal 通过 LinkId 绑定，实现 2D 刚体仿射矩阵折跃。</summary>
    public interface IPortalSurface
    {
        int LinkId { get; }
        Vector2 PortalCenter { get; }
        Vector2 PortalNormal { get; }
        Vector2 PortalTangent { get; }
    }

    /// <summary>微型黑洞 / 引力透镜契约：光线在引力影响半径内按 RK4 数值积分弯曲偏折，落入事件视界则被吞噬。</summary>
    public interface IGravityWellSurface
    {
        Vector2 WellCenter { get; }
        float GravityStrength { get; }
        float EventHorizonRadius { get; }
        float InfluenceRadius { get; }
    }

    /// <summary>曲面反射镜（凹面/凸面圆弧镜）契约：反射法线随击中位置沿圆心方向连续变化。</summary>
    public interface ICurvedMirrorSurface
    {
        Vector2 MirrorCenter { get; }
        float CurvatureRadius { get; }
        bool IsConcave { get; }
    }

    /// <summary>星能放大晶体契约：光束穿过时按倍数补足能量（上限 1.5），用于应对高能星靶。</summary>
    public interface IEnergyAmplifierSurface
    {
        float AmplificationFactor { get; }
    }

    /// <summary>场景提供的光学表面契约。顶点按边界顺序排列，顺、逆时针均可。</summary>
    public interface IOpticalSurface
    {
        int SurfaceId { get; }
        OpticalSurfaceType SurfaceType { get; }
        LaserColor SurfaceColor { get; }
        float Reflectivity { get; }
        float RefractiveIndex { get; }
        bool IsDoubleSided { get; }
        Vector2 ReflectiveNormal { get; }
        bool BlocksLaserOnHit { get; }
        Vector2[] GetWorldConvexPolygon();
    }
}
