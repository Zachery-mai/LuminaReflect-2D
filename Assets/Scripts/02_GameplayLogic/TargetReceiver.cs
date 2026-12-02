// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>按帧消费混色命中，即使复用光路缓存也连续充能或失光回落。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(OpticalSurfaceBehaviour))]
    public sealed class TargetReceiver : LevelPart
    {
        public LaserColor RequiredColor = LaserColor.None;
        public bool ExactColor;
        [Min(0f)] public float MinRequiredEnergy;
        [Min(.001f)] public float ChargeDuration = .55f;
        public bool RequiredForClear = true;
        public float ChargeProgress { get; private set; }
        public bool IsCharged => ChargeProgress >= 1f;
        public bool IsLit { get; private set; }
        public bool IsWrongColorLit { get; private set; }
        public bool IsUnderpowered { get; private set; }
        public bool IsBlockedByHazard { get; private set; }
        public LaserColor LastHitColor { get; private set; }
        public float LastHitEnergy { get; private set; }
        public OpticalSurfaceBehaviour Surface { get; private set; }
        public event Action<bool> ChargeStateChanged;

        private void Awake()
        {
            Surface = GetComponent<OpticalSurfaceBehaviour>();
            Surface.SurfaceType = OpticalSurfaceType.Receiver;
        }
        public void Advance(LaserColor combined, float dt) => Advance(combined, 1f, dt, false);
        public void Advance(LaserColor combined, float dt, bool blockedByHazard) => Advance(combined, 1f, dt, blockedByHazard);

        public void Advance(LaserColor combined, float energy, float dt, bool blockedByHazard)
        {
            LastHitColor = combined;
            LastHitEnergy = energy;
            IsBlockedByHazard = blockedByHazard;
            bool colorMatched = combined.MatchesRequirement(RequiredColor, ExactColor);
            bool energyMatched = MinRequiredEnergy <= 0f || energy >= MinRequiredEnergy - 0.01f;
            IsWrongColorLit = combined != LaserColor.None && !colorMatched;
            IsUnderpowered = colorMatched && !energyMatched;
            IsLit = !blockedByHazard && colorMatched && energyMatched;
            SetCharge(NextCharge(ChargeProgress, IsLit, ChargeDuration, dt));
        }
        /// <summary>按同一帧时长推进充能或失光回落，供游戏与离线校验共用。</summary>
        public static float NextCharge(float charge, bool lit, float duration, float dt)
        {
            float delta = Mathf.Max(0f,dt) / Mathf.Max(.001f,duration);
            return Mathf.MoveTowards(charge,lit ? 1f : 0f,lit ? delta : delta * 1.8f);
        }
        private void SetCharge(float value)
        {
            bool old = IsCharged;
            ChargeProgress = value;
            if (old != IsCharged) ChargeStateChanged?.Invoke(IsCharged);
        }
        public void ResetState()
        {
            IsLit = false;
            IsWrongColorLit = false;
            IsUnderpowered = false;
            IsBlockedByHazard = false;
            LastHitColor = LaserColor.None;
            LastHitEnergy = 0f;
            SetCharge(0f);
        }
    }
}
