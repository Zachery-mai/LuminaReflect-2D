// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>预制体、关卡加载器和实验室共用的物理层名称；运行时按名称解析项目中的实际槽位。</summary>
    public static class LuminaPhysicsLayers
    {
        public const string OpticalSurface = "OpticalSurface";
        public const string Obstacle = "Obstacle";
        public const string Interactable = "Interactable";

        public static void Assign(GameObject body, OpticalSurfaceType type, bool interactive = false)
        {
            string name = interactive ? Interactable : type == OpticalSurfaceType.Absorber ? Obstacle : OpticalSurface;
            int layer = LayerMask.NameToLayer(name);
            if (layer >= 0) body.layer = layer;
        }
    }
}
