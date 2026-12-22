// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using System.Collections.Generic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>设计第 5 节的跨模块事件契约。</summary>
    public interface ILaserSimulationEvents
    {
        /// <summary>新光路就绪时发送结果，已有光路因重置或停用失效时发送 null。</summary>
        event Action<RayTraceResult> OnRayTraceUpdated;
        event Action<int> OnMoveCountChanged;
        event Action<LevelClearStats> OnLevelCleared;
        event Action<InteractableOptic> OnSelectionChanged;
    }
    /// <summary>在光线生成前驱动机关，追踪后核验特殊任务是否允许目标充能。</summary>
    public interface IOpticalMission
    {
        void Before(float dt);
        bool Advance(RayTraceResult result,float dt);
    }

    public enum TraceBackend { Physics2D, Analytical2D }

    /// <summary>关卡光路与机关时钟。在 LateUpdate 中移动门、按需重算，再用本帧结果推进机关。</summary>
    [DefaultExecutionOrder(100), DisallowMultipleComponent, RequireComponent(typeof(LevelRuleEvaluator))]
    public sealed class LaserSimulationManager : MonoBehaviour, ILaserSimulationEvents
    {
        public TraceBackend Backend;
        public RayTraceSettings Settings = new RayTraceSettings();
        private readonly List<LevelPart> parts = new List<LevelPart>();
        private readonly List<LaserEmitter> emitters = new List<LaserEmitter>();
        private readonly List<OpticalSurfaceBehaviour> surfaces = new List<OpticalSurfaceBehaviour>();
        private readonly List<TargetReceiver> receivers = new List<TargetReceiver>();
        private readonly List<OpticalSwitch> switches = new List<OpticalSwitch>();
        private readonly List<LaserGate> gates = new List<LaserGate>();
        private readonly List<HazardNode> hazards = new List<HazardNode>();
        private readonly List<InteractableOptic> optics = new List<InteractableOptic>();
        private readonly List<EmitterSpec> sources = new List<EmitterSpec>();
        private readonly Queue<(LevelPart part, bool added)> registrationEvents = new Queue<(LevelPart, bool)>();
        private bool notifyingParts, notifyingTrace;
        private readonly LaserPathCalculator physics = new LaserPathCalculator();
        private AnalyticalRayTracer2D analytical;
        private bool dirty = true;
        private (TraceBackend, int, int, float, float, float, float) lastSettings;
        public IReadOnlyList<InteractableOptic> Optics => optics;
        public IReadOnlyList<LevelPart> Parts => parts;
        public IReadOnlyList<LaserEmitter> Emitters => emitters;
        public IReadOnlyList<OpticalSurfaceBehaviour> Surfaces => surfaces;
        public event Action<LevelPart, bool> PartRegistrationChanged;
        public event Action LevelRestored;
        public IReadOnlyList<TargetReceiver> Receivers => receivers;
        public IReadOnlyList<OpticalSwitch> Switches => switches;
        public IReadOnlyList<LaserGate> Gates => gates;
        public IReadOnlyList<HazardNode> Hazards => hazards;
        public bool AnyHazardTriggered { get; private set; }
        public CommandHistory History { get; } = new CommandHistory();
        public LevelRuleEvaluator Rules { get; private set; }
        public OpticalChallenge Challenge { get; set; }
        public IOpticalMission Mission { get; set; }
        public InteractableOptic Selected { get; private set; }
        public RayTraceResult LastResult { get; private set; }
        public int TotalFrames { get; private set; }
        public int RecomputedFrames { get; private set; }
        public float CacheHitRate => TotalFrames == 0 ? 0f : 1f - (float)RecomputedFrames / TotalFrames;
        public double LastTraceTimeUs => LastResult?.Stats.ElapsedMicroseconds ?? 0;
        public event Action<RayTraceResult> OnRayTraceUpdated;
        public event Action<int> OnMoveCountChanged;
        public event Action<LevelClearStats> OnLevelCleared;
        public event Action<InteractableOptic> OnSelectionChanged;

        private void Awake()
        {
            Rules = GetComponent<LevelRuleEvaluator>();
            analytical = new AnalyticalRayTracer2D(surfaces);
        }
        private void OnEnable()
        {
            History.Changed += ForwardMoves;
            Rules.OnLevelCleared += ForwardClear;
            foreach (var part in FindObjectsByType<LevelPart>(FindObjectsSortMode.InstanceID))
            {
                if (!part.isActiveAndEnabled || part.Simulation || part.gameObject.scene != gameObject.scene) continue;
                var parent = part.GetComponentInParent<LaserSimulationManager>();
                if (!parent || parent == this) part.Bind(this);
            }
            MarkDirty();
        }
        private void OnDisable()
        {
            History.Changed -= ForwardMoves;
            Rules.OnLevelCleared -= ForwardClear;
            Select(null);
            while (parts.Count > 0) parts[parts.Count - 1].Bind(null);
            History.Clear();
            ClearTrace();
        }
        private void ForwardMoves(int count) => OnMoveCountChanged?.Invoke(count);
        private void ForwardClear(LevelClearStats stats) => OnLevelCleared?.Invoke(stats);

        internal void CheckSurfaceId(OpticalSurfaceBehaviour candidate,int id)
        {
            foreach (var s in surfaces)
                if (s != candidate && s.SurfaceId == id) throw new InvalidOperationException("重复的光学表面 ID " + id);
        }
        internal void CheckOpticId(InteractableOptic candidate,int id)
        {
            foreach (var optic in optics)
                if (optic != candidate && optic.OpticId == id) throw new InvalidOperationException("重复的交互元件 ID " + id);
        }
        internal void Add(LevelPart part)
        {
            switch (part)
            {
                case OpticalSurfaceBehaviour s: CheckSurfaceId(s,s.SurfaceId); surfaces.Add(s); break;
                case LaserEmitter e: emitters.Add(e); break;
                case TargetReceiver r: receivers.Add(r); break;
                case OpticalSwitch sw: switches.Add(sw); break;
                case LaserGate g: gates.Add(g); break;
                case HazardNode h: hazards.Add(h); break;
                case InteractableOptic o: CheckOpticId(o,o.OpticId); optics.Add(o); break;
            }
            parts.Add(part);
            // 暂停和结算只改变输入组件的可用状态，不改变光学布局或撤销已发射的盲光。
            if (!(part is OpticalInputController)) MarkDirty();
        }
        internal void Remove(LevelPart part)
        {
            parts.Remove(part);
            switch (part)
            {
                case OpticalSurfaceBehaviour s: surfaces.Remove(s); break;
                case LaserEmitter e: emitters.Remove(e); break;
                case TargetReceiver r: receivers.Remove(r); break;
                case OpticalSwitch sw: switches.Remove(sw); break;
                case LaserGate g: gates.Remove(g); break;
                case HazardNode h: hazards.Remove(h); break;
                case InteractableOptic o:
                    if (Selected == o) Select(null);
                    o.IsHovered = false;
                    History.Forget(o);
                    optics.Remove(o);
                    break;
            }
            if (!(part is OpticalInputController)) MarkDirty();
        }
        /// <summary>登记通知按提交次序分发。观察者在 added 回调内立即停用对象时，其他观察者也先见 added 再见 removed。</summary>
        internal void NotifyRegistration(LevelPart part, bool added)
        {
            registrationEvents.Enqueue((part,added));
            if (notifyingParts) return;
            notifyingParts = true;
            try
            {
                while (registrationEvents.Count > 0)
                {
                    var change = registrationEvents.Dequeue();
                    PartRegistrationChanged?.Invoke(change.part,change.added);
                }
            }
            finally { notifyingParts = false; }
        }
        public void Select(InteractableOptic optic)
        {
            if ((optic && optic.Simulation != this) || Selected == optic) return;
            if (Selected) Selected.IsSelected = false;
            Selected = optic;
            if (optic) optic.IsSelected = true;
            OnSelectionChanged?.Invoke(optic);
        }
        public void MarkDirty() => dirty = true;
        public bool IsSwitchActive(int id)
        {
            foreach (var sw in switches) if (sw.SwitchId == id) return sw.IsActive;
            return false;
        }
        private void CollectEmitters()
        {
            sources.Clear();
            foreach (var emitter in emitters) if (emitter.IsOn) sources.Add(emitter.ToEmitterSpec());
        }
        private void LateUpdate() => Tick(Time.deltaTime);

        /// <summary>推进一个仿真帧。可显式传入固定 dt 供关卡验证使用。</summary>
        public void Tick(float dt)
        {
            if (!isActiveAndEnabled) return;
            if (Mission != null && (dt <= 0 || Rules.IsCleared)) return;
            Mission?.Before(dt);
            Challenge?.Prepare();
            foreach (var gate in gates) gate.Advance(dt);
            foreach (var surface in surfaces) dirty |= surface.PollChanged();
            foreach (var emitter in emitters) dirty |= emitter.PollChanged();
            var config = (Backend,Settings.MaxBounces,Settings.MaxTotalSegments,Settings.MaxRayDistance,
                Settings.RayOriginEpsilon,Settings.MinEnergyThreshold,Settings.SplitterEnergyFactor);
            dirty |= !config.Equals(lastSettings);
            lastSettings = config;
            TotalFrames++;
            bool traced = dirty;
            if (traced)
            {
                CollectEmitters();
                LastResult = Backend == TraceBackend.Physics2D ? physics.TraceAll(sources,Settings) :
                    analytical.TraceAll(sources,Settings);
                dirty = false;
                RecomputedFrames++;
            }
            var result = LastResult;
            bool canCharge = Challenge == null || Challenge.Advance(result, traced, dt);
            if (Mission != null) canCharge &= Mission.Advance(result,dt);
            bool anyHazard = false;
            for (int i = hazards.Count - 1; i >= 0 && i < hazards.Count; i--)
            {
                var h = hazards[i];
                h.Advance(Challenge != null && (Challenge.Hidden || Challenge.InFlight) ? LaserColor.None : HitColor(h.Surface));
                anyHazard |= h.IsTriggered;
                if (!ReferenceEquals(result,LastResult)) return;
            }
            AnyHazardTriggered = anyHazard;
            for (int i = receivers.Count - 1; i >= 0 && i < receivers.Count; i--)
            {
                var r = receivers[i];
                var summary = HitSummary(r.Surface);
                if (canCharge) r.Advance(summary.CombinedColor, summary.TotalEnergy, dt, anyHazard);
                else if (r.IsLit || r.ChargeProgress > 0 || r.IsWrongColorLit || r.IsUnderpowered) r.ResetState();
                if (!ReferenceEquals(result,LastResult)) return;
            }
            for (int i = switches.Count - 1; i >= 0 && i < switches.Count; i--)
            {
                var sw = switches[i];
                if (sw.Mode == SwitchMode.Latch && Challenge != null && !Challenge.Committed) continue;
                sw.Advance(HitColor(sw.Surface),dt);
                if (!ReferenceEquals(result,LastResult)) return;
            }
            if (traced) PublishTrace();
            if (isActiveAndEnabled && ReferenceEquals(result,LastResult))
                Rules.Advance(receivers,History.MoveCount,result.Stats.MaxBounceDepth,result.Stats.ReflectionCount,dt,
                    anyHazard || !canCharge || (Challenge != null && !Challenge.AllowWin));

            SurfaceHitSummary HitSummary(OpticalSurfaceBehaviour s) => s && s.isActiveAndEnabled &&
                result.HitSummaries.TryGetValue(s.SurfaceId, out var hit) ? hit : default;
            LaserColor HitColor(OpticalSurfaceBehaviour s) => HitSummary(s).CombinedColor;
        }

        /// <summary>在相同发射器、几何和预算下比较后端；不推进游戏时钟或改动当前后端。</summary>
        public EngineComparisonReport CompareEngines()
        {
            CollectEmitters();
            return AnalyticalRayTracer2D.CompareResults(physics.TraceAll(sources,Settings),analytical.TraceAll(sources,Settings));
        }

        public void ApplySolutionForValidation() => RestoreLevel(true);
        public void ResetAllOpticsToInitial() => RestoreLevel(false);
        private void ClearTrace()
        {
            if (LastResult == null) return;
            LastResult = null;
            PublishTrace();
        }

        // 若订阅者在收到光路的过程中执行重置，先结束当前通知，再让所有订阅者依次看到失效结果。
        private void PublishTrace()
        {
            if (notifyingTrace) return;
            notifyingTrace = true;
            try
            {
                RayTraceResult sent;
                do { sent = LastResult; OnRayTraceUpdated?.Invoke(sent); }
                while (!ReferenceEquals(sent,LastResult));
            }
            finally { notifyingTrace = false; }
        }

        private void RestoreLevel(bool solution)
        {
            Select(null);
            History.Clear();
            Rules.ResetState();
            foreach (var optic in optics) optic.Restore(solution ? optic.SolutionPose : optic.InitialPose);
            foreach (var emitter in emitters) emitter.RestorePower();
            foreach (var surface in surfaces) surface.RestoreCollision();
            foreach (var gate in gates) gate.ResetState();
            // 状态事件可注销当前元件；逆序推进仍可安全完成其余元件的重置。
            for (int i = switches.Count - 1; i >= 0; i--) if (i < switches.Count) switches[i].ResetState();
            for (int i = hazards.Count - 1; i >= 0; i--) if (i < hazards.Count) hazards[i].ResetState();
            AnyHazardTriggered = false;
            for (int i = receivers.Count - 1; i >= 0; i--) if (i < receivers.Count) receivers[i].ResetState();
            Challenge?.Reset();
            MarkDirty();
            ClearTrace();
            LevelRestored?.Invoke();
        }
    }
}
