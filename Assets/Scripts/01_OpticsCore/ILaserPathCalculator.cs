// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System.Collections.Generic;

namespace Lumina.OpticsCore
{
    /// <summary>两种引擎通过同一入口计算本次仿真的全部发射器。</summary>
    public interface ILaserPathCalculator
    {
        RayTraceResult TraceAll(IReadOnlyList<EmitterSpec> emitters, RayTraceSettings settings);
    }
}
