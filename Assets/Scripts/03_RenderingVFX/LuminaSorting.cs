// Module 3: 光束渲染与场景美术 (翟子璇)
using System;
using System.Collections.Generic;

namespace Lumina.RenderingVFX
{
    /// <summary>与工程设置和一键构建器共享的自底向上绘制顺序。</summary>
    public static class LuminaSorting
    {
        public const string Background = "Background", Constraints = "Constraints", Obstacles = "Obstacles",
            Optics = "Optics", LaserGlow = "LaserGlow", LaserCore = "LaserCore", VFX = "VFX",
            MathOverlay = "MathOverlay", InteractionGizmos = "InteractionGizmos", WorldUI = "WorldUI";
        public static readonly IReadOnlyList<string> Ordered = Array.AsReadOnly(new[] {
            Background, Constraints, Obstacles, Optics, LaserGlow, LaserCore, VFX, MathOverlay, InteractionGizmos, WorldUI });
    }
}
