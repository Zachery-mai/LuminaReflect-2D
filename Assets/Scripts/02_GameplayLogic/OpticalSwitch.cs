// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    public enum SwitchMode { Hold, Latch }

    /// <summary>颜色满足即激活。Hold 在连续失光后释放，Latch 保持至关卡重置。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(OpticalSurfaceBehaviour))]
    public sealed class OpticalSwitch : LevelPart
    {
        public LaserColor RequiredColor;
        public SwitchMode Mode;
        [Min(0)] public float ReleaseDelay = .15f;
        public bool IsActive { get; private set; }
        public OpticalSurfaceBehaviour Surface { get; private set; }
        public int SwitchId => Surface.SurfaceId;
        public event Action<bool> ActiveChanged;
        private float darkTime;

        private void Awake()
        {
            Surface = GetComponent<OpticalSurfaceBehaviour>();
            Surface.SurfaceType = OpticalSurfaceType.OpticalSwitch;
        }
        public void Advance(LaserColor combined,float dt)
        {
            SetActive(NextActive(IsActive,ref darkTime,combined,RequiredColor,Mode,ReleaseDelay,dt));
        }
        /// <summary>根据当前光色推进一次开关定时器，供游戏帧与离线关卡校验共用。</summary>
        public static bool NextActive(bool active, ref float darkTime, LaserColor light, LaserColor required,
            SwitchMode mode, float releaseDelay, float dt)
        {
            if (light.MatchesRequirement(required)) { darkTime = 0f; return true; }
            if (!active || mode == SwitchMode.Latch) return active;
            darkTime += Mathf.Max(0f,dt);
            return darkTime < releaseDelay;
        }
        private void SetActive(bool value)
        {
            if (IsActive == value) return;
            IsActive = value;
            MarkDirty();
            ActiveChanged?.Invoke(value);
        }
        public void ResetState() { darkTime = 0f; SetActive(false); }
    }
}
