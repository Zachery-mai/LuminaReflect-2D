// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>危险过载核：被任意激光击中即触发警戒状态，抑制接收器充能并阻断通关。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(OpticalSurfaceBehaviour))]
    public sealed class HazardNode : LevelPart
    {
        public bool IsTriggered { get; private set; }
        public LaserColor HitColor { get; private set; }
        public OpticalSurfaceBehaviour Surface { get; private set; }
        public event Action<bool> TriggerStateChanged;

        private void Awake()
        {
            Surface = GetComponent<OpticalSurfaceBehaviour>();
            Surface.SurfaceType = OpticalSurfaceType.Hazard;
        }

        public void Advance(LaserColor combined)
        {
            HitColor = combined;
            SetTriggered(combined != LaserColor.None);
        }

        private void SetTriggered(bool value)
        {
            if (IsTriggered == value) return;
            IsTriggered = value;
            TriggerStateChanged?.Invoke(value);
        }

        public void ResetState()
        {
            HitColor = LaserColor.None;
            SetTriggered(false);
        }
    }
}
