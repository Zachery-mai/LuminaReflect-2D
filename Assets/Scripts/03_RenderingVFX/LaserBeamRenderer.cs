// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>光路传播快照。沿父段累加世界距离，多个光源同时出发，同一分光点的各分支同时启动。</summary>
    internal sealed class BeamWavefront
    {
        internal readonly struct Step
        {
            internal readonly RaySegment Segment;
            internal readonly float Start, End;
            internal Step(RaySegment segment,float start)
            {
                Segment=segment;
                Start=start;
                End=start+Vector2.Distance(segment.StartPoint,segment.EndPoint);
            }
        }

        private readonly List<Step> steps=new List<Step>();
        internal Step this[int i] => steps[i];
        internal int Count => steps.Count;
        internal float Length { get; private set; }
        internal float Distance { get; set; }

        /// <summary>复制值类型光段，保留瞬移的不连续性。只截短逃逸射线的回放时长，不改仿真结果。</summary>
        internal void Capture(RayTraceResult result,Vector2 halfSize)
        {
            steps.Clear();
            Length=0;
            Distance=-1;
            if (result==null) return;
            foreach (var s in result.Segments)
            {
                var step=new Step(s,s.ParentSegmentId<0 ? 0f : steps[s.ParentSegmentId].End);
                steps.Add(step);
                float end=step.End;
                if (!s.DidHit && halfSize.x>0f)
                {
                    var a=s.StartPoint;
                    var d=s.EndPoint-a;
                    float fraction=1f;
                    if (Mathf.Abs(d.x)>1e-6f)
                        fraction=Mathf.Min(fraction,((d.x>0?halfSize.x:-halfSize.x)-a.x)/d.x);
                    if (Mathf.Abs(d.y)>1e-6f)
                        fraction=Mathf.Min(fraction,((d.y>0?halfSize.y:-halfSize.y)-a.y)/d.y);
                    end=Mathf.Lerp(step.Start,step.End,fraction);
                }
                Length=Mathf.Max(Length,end);
            }
        }
    }

    /// <summary>按 ChainId 和父段连接 BFS 交错输出，按真实父链光程同步驱动回放与脉冲。</summary>
    [DefaultExecutionOrder(175), DisallowMultipleComponent, RequireComponent(typeof(BeamSegmentPool),typeof(LaserSimulationManager))]
    public sealed class LaserBeamRenderer : MonoBehaviour
    {
        private readonly Dictionary<int,BeamSegmentPool.Chain> tails=new Dictionary<int,BeamSegmentPool.Chain>();
        private BeamSegmentPool pool;
        private LaserSimulationManager simulation;
        private ILaserSimulationEvents events;
        private RayTraceResult latest;
        private bool drewBlind, drewPulses;
        private float replayDuration, elapsed;
        private StarCoreDisplay starCore;
        private int phase;
        internal BeamWavefront Wave { get; }=new BeamWavefront();
        internal bool Hidden => simulation && simulation.Challenge!=null && simulation.Challenge.Hidden;
        internal bool MaskLiveHits => IsReplaying || Hidden ||
            (simulation && simulation.Challenge!=null && simulation.Challenge.InFlight);
        internal bool OnBoard(Vector2 point)
        {
            var bounds=pool.VisibleHalfSize;
            return bounds.x<=0 || Mathf.Abs(point.x)<bounds.x-.15f && Mathf.Abs(point.y)<bounds.y-.15f;
        }
        private bool Pulses => simulation && simulation.Challenge!=null && simulation.Challenge.Synchronized;
        public bool IsReplaying { get; private set; }
        public bool ReplayPaused { get; set; }
        public float ReplayProgress => replayDuration>0f ? Mathf.Clamp01(elapsed/replayDuration) : 0f;

        /// <summary>在真实反射分支开始处计数，取光程最靠近波前的一对入射、反射光段供侧栏作图。</summary>
        public int ReplayReflections(out RaySegment incident, out RaySegment reflected)
        {
            incident = reflected = default;
            int count = 0;
            float latestStart = -1f;
            for (int i=0; IsReplaying && i<Wave.Count; i++)
            {
                var step=Wave[i];
                int parent=step.Segment.ParentSegmentId;
                if (parent<0 || step.Start>Wave.Distance) continue;
                var hit=Wave[parent].Segment;
                if (step.Segment.BounceIndex <= hit.BounceIndex) continue;
                count++;
                if (step.Start<=latestStart) continue;
                latestStart=step.Start;
                incident=hit;
                reflected=step.Segment;
            }
            return count;
        }

        /// <summary>0 为普通场景，1 至 4 为星核的四个阶段，5 为复苏。</summary>
        public int StarCorePhase
        {
            get => phase;
            set
            {
                phase=Mathf.Clamp(value,0,5);
                if (isActiveAndEnabled) SetPhase(phase);
            }
        }

        private void SetPhase(int value)
        {
            if (value>0 && starCore==null)
                starCore=new StarCoreDisplay(transform,GetComponent<ProceduralSpriteFactory>());
            starCore?.SetPhase(value);
        }

        private void OnEnable()
        {
            pool=GetComponent<BeamSegmentPool>();
            simulation=GetComponent<LaserSimulationManager>();
            events=simulation;
            events.OnRayTraceUpdated+=Render;
            simulation.LevelRestored+=Clear;
            Render(simulation.LastResult);
            SetPhase(phase);
        }
        private void OnDisable()
        {
            events.OnRayTraceUpdated-=Render;
            simulation.LevelRestored-=Clear;
            Clear();
            SetPhase(0);
        }
        private void OnDestroy() => starCore?.Dispose();
        private void Clear() => Render(null);
        public void Render(RayTraceResult result)
        {
            latest=result;
            if (IsReplaying)
            {
                // 回放的路径已快照。失效、重置或盲光再次布阵时必须立即清除旧帧。
                if (result!=null && !Hidden) return;
                IsReplaying=false;
                replayDuration=0f;
            }
            if (result==null) replayDuration=0f;
            drewBlind=Hidden;
            drewPulses=!drewBlind && Pulses;
            Wave.Capture(drewPulses?result:null,pool.VisibleHalfSize);
            Draw(result,drewBlind);
        }

        private void Draw(RayTraceResult result,bool blind)
        {
            tails.Clear();
            pool.Begin();
            if (result!=null)
                foreach (var s in result.Segments)
                {
                    if (blind && s.ParentSegmentId>=0) continue;
                    if ((s.StartPoint-s.EndPoint).sqrMagnitude<=1e-12f) continue;
                    if (!tails.TryGetValue(s.ChainId,out var chain) || !chain.Connects(s))
                        tails[s.ChainId]=chain=pool.Take(s);
                    chain.Add(s);
                }
            pool.End();
        }

        /// <summary>以未缩放时间重放最后一次真实追踪，冻结的结算画面同样可播放。</summary>
        public void PlayReplay(float duration)
        {
            if (!isActiveAndEnabled || Hidden || latest==null || latest.Segments.Count==0) return;
            Wave.Capture(latest,pool.VisibleHalfSize);
            replayDuration=Mathf.Max(.01f,duration);
            elapsed=0f;
            ReplayPaused=false;
            IsReplaying=true;
            Draw(latest,false);
            Wave.Distance=0f;
            pool.Reveal(Wave);
        }

        /// <summary>停止回放并恢复最新光路，不改变关卡的物理或充能状态。</summary>
        public void StopReplay()
        {
            if (!IsReplaying) return;
            IsReplaying=false;
            ReplayPaused=false;
            Render(latest);
        }

        private void LateUpdate()
        {
            if (phase>0) starCore?.Animate();
            if (IsReplaying)
            {
                // 盲光试射随仿真暂停；结算回放则在冻结的游戏上继续播放。
                if (!ReplayPaused)
                    elapsed+=simulation.Challenge?.InFlight == true ? Time.deltaTime : Time.unscaledDeltaTime;
                if (Hidden || elapsed>=replayDuration) { StopReplay(); return; }
                // 最后八分之一停留在完整星轨，给终点的回响留出时间。
                Wave.Distance=Wave.Length*ReplayProgress*1.14f;
                pool.Reveal(Wave);
                return;
            }
            if (drewBlind!=Hidden || drewPulses!=(!Hidden && Pulses)) Render(latest);
            if (drewPulses) Wave.Distance=simulation.Challenge.PulseDistance;
        }
    }
}
