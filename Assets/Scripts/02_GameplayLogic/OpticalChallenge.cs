// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>试炼对光路施加的附加规则，普通关卡无需创建对象。</summary>
    public enum ChallengeRule { Energy, Coupled, Latch, Blind, Synchronize, Core }

    /// <summary>试炼的物理状态。按仿真时钟推进，渲染和 HUD 只读同一份光程、发射及开关状态。</summary>
    public sealed class OpticalChallenge
    {
        public const float Speed = 8f, MaxDifference = .45f, ShotDuration = 1.6f;
        public ChallengeRule Rule { get; }
        public bool Hidden => Rule == ChallengeRule.Blind && !revealed;
        public bool Synchronized => Rule == ChallengeRule.Synchronize;
        public bool KeyActive => latch && latch.IsActive;
        public int Shots { get; private set; }
        public bool InFlight => revealed && shotTime < ShotDuration;
        public float PulseDistance { get; private set; }
        public float PathA { get; private set; }
        public float PathB { get; private set; }
        public bool BothHit => PathA > 0 && PathB > 0;
        public float Difference => Mathf.Abs(PathA - PathB);
        public bool Aligned => BothHit && Difference <= MaxDifference;
        public float MasterAngle => master ? Mathf.DeltaAngle(0,master.Pose.AngleDeg) : 0;
        public float SlaveAngle => slave ? Mathf.DeltaAngle(0,slave.eulerAngles.z) : 0;

        private readonly LaserSimulationManager sim;
        private readonly OpticalInputController input;
        private readonly InteractableOptic master;
        private readonly Transform slave;
        private readonly OpticalSwitch latch;
        private readonly float baseAngle;
        private bool revealed, requested, arrived;
        private int latchStep;
        private float shotTime;
        private float[] lengths = Array.Empty<float>();

        public OpticalChallenge(LaserSimulationManager manager, ChallengeRule rule)
        {
            sim = manager;
            Rule = rule;
            input = sim.GetComponent<OpticalInputController>();
            if (rule == ChallengeRule.Coupled)
            {
                foreach (var optic in sim.Optics) if (optic.OpticId == 10) master = optic;
                foreach (var surface in sim.Surfaces) if (surface.SurfaceId == 11) slave = surface.transform;
                if (!master || !slave) throw new InvalidOperationException("联动镜组缺少主镜或从镜。");
                baseAngle = slave.eulerAngles.z;
            }
            if (rule == ChallengeRule.Latch)
            {
                foreach (var sw in sim.Switches) if (sw.Mode == SwitchMode.Latch) latch = sw;
                if (!latch) throw new InvalidOperationException("星门缺少锁存开关。");
            }
            Reset();
        }

        internal void Reset()
        {
            revealed = requested = arrived = false;
            Shots = 0;
            latchStep = -1;
            PathA = PathB = PulseDistance = shotTime = 0;
            Prepare();
        }

        /// <summary>联动镜与主镜反向等角旋转。每次取绝对姿态，撤销和重置不会积累浮点误差。</summary>
        internal void Prepare()
        {
            if (master && slave)
            {
                float angle = baseAngle - Mathf.DeltaAngle(master.InitialPose.AngleDeg,master.Pose.AngleDeg);
                if (Mathf.Abs(Mathf.DeltaAngle(slave.eulerAngles.z,angle)) > .0001f)
                {
                    slave.rotation = Quaternion.Euler(0,0,angle);
                    Physics2D.SyncTransforms();
                    sim.MarkDirty();
                }
            }
            if (latch && latch.IsActive && sim.History.MoveCount < latchStep)
            {
                latch.ResetState();
                foreach (var gate in sim.Gates) gate.ResetState();
                Physics2D.SyncTransforms();
                latchStep = -1;
            }
        }

        /// <summary>试射仅揭示本次布局，修改、撤销或重置后必须重新发射。</summary>
        public bool Fire()
        {
            if (Rule != ChallengeRule.Blind || requested || InFlight || sim.Rules.IsCleared) return false;
            requested = true;
            sim.MarkDirty();
            return true;
        }

        internal bool Committed => !input || !input.HasGesture;

        internal bool AllowWin
        {
            get
            {
                if (KeyActive && latchStep < 0) latchStep = sim.History.MoveCount;
                return Committed && (!latch || KeyActive) && !Hidden && !InFlight && (!Synchronized || arrived && Aligned);
            }
        }

        /// <summary>按分光父段累计真实路径长度。各支路各自计入共享前缀，禁止相加整棵树的长度。</summary>
        private void Measure(RayTraceResult trace)
        {
            if (lengths.Length < trace.Segments.Count)
                Array.Resize(ref lengths, Mathf.NextPowerOfTwo(trace.Segments.Count));
            PathA = PathB = 0f;
            for (int i = 0; i < trace.Segments.Count; i++)
            {
                var s = trace.Segments[i];
                float start = s.ParentSegmentId < 0 ? 0 : lengths[s.ParentSegmentId];
                lengths[i] = start + Vector2.Distance(s.StartPoint,s.EndPoint);
                if (!s.DidHit || s.HitSurfaceType != OpticalSurfaceType.Receiver) continue;
                if (s.HitSurfaceId == 80 && (PathA == 0 || PathA > lengths[i])) PathA = lengths[i];
                if (s.HitSurfaceId == 81 && (PathB == 0 || PathB > lengths[i])) PathB = lengths[i];
            }
        }

        /// <summary>决定接收器能否开始充能。盲光等待发射，双脉冲等待第二路抵达且两路光程差达标。</summary>
        internal bool Advance(RayTraceResult trace, bool changed, float dt)
        {
            if (Rule == ChallengeRule.Blind)
            {
                if (changed)
                {
                    revealed = requested;
                    if (requested) Shots++;
                    requested = false;
                    shotTime = 0;
                }
                if (revealed) shotTime += dt;
                return revealed && !InFlight;
            }
            if (!Synchronized) return true;
            if (changed)
            {
                Measure(trace);
                arrived = false;
                PulseDistance = 0;
            }
            float last = Mathf.Max(PathA,PathB);
            PulseDistance += Speed * dt;
            if (BothHit && PulseDistance >= last) arrived = true;
            float cycle = (BothHit ? last : Mathf.Max(20f,last)) + Speed * .55f;
            if (PulseDistance >= cycle) PulseDistance %= cycle;
            return arrived && Aligned;
        }
    }
}
