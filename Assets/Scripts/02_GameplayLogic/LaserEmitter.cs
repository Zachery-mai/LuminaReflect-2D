// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>将局部出射口和方向转换为追踪引擎使用的世界空间发射参数。</summary>
    [DisallowMultipleComponent]
    public sealed class LaserEmitter : LevelPart
    {
        public Vector2 LocalDirection = Vector2.right;
        public Vector2 MuzzleOffset;
        public LaserColor Color = LaserColor.Red;
        [Min(0)] public float InitialEnergy = 1f;
        public bool IsOn = true;
        public Vector2 Direction => ((Vector2)transform.TransformVector(LocalDirection)).normalized;
        public EmitterSpec ToEmitterSpec() => new EmitterSpec(transform.TransformPoint(MuzzleOffset),
            Direction, Color, InitialEnergy);
        private (Vector2, Vector2, LaserColor, float, bool) previous;
        private bool? initialOn;
        internal void RestorePower() { if (initialOn.HasValue) IsOn = initialOn.Value; }

        internal bool PollChanged()
        {
            if (!initialOn.HasValue) initialOn = IsOn;
            var s = ToEmitterSpec();
            var current = (s.Origin, s.Direction, s.Color, s.Energy, IsOn);
            bool changed = !current.Equals(previous);
            previous = current;
            return changed;
        }
    }
}
