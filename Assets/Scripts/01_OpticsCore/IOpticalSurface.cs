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
