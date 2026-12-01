// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>按 ChainId 和父段连接 BFS 交错输出；一次追踪只向池提交一次。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(BeamSegmentPool),typeof(LaserSimulationManager))]
    public sealed class LaserBeamRenderer : MonoBehaviour
    {
        private readonly Dictionary<int,BeamSegmentPool.Chain> tails=new Dictionary<int,BeamSegmentPool.Chain>();
        private BeamSegmentPool pool;
        private LaserSimulationManager simulation;
        private ILaserSimulationEvents events;
        private void OnEnable()
        {
            pool=GetComponent<BeamSegmentPool>();
            simulation=GetComponent<LaserSimulationManager>();
            events=simulation;
            events.OnRayTraceUpdated+=Render;
            simulation.LevelRestored+=Clear;
            Render(simulation.LastResult);
        }
        private void OnDisable()
        {
            events.OnRayTraceUpdated-=Render;
            simulation.LevelRestored-=Clear;
            Clear();
        }
        private void Clear() => Render(null);
        public void Render(RayTraceResult result)
        {
            tails.Clear();
            pool.Begin();
            if (result!=null)
                foreach (var s in result.Segments)
                {
                    if ((s.StartPoint-s.EndPoint).sqrMagnitude<=1e-12f) continue;
                    if (!tails.TryGetValue(s.ChainId,out var chain) || !chain.Connects(s))
                        tails[s.ChainId]=chain=pool.Take(s);
                    chain.Add(s);
                }
            pool.End();
        }
    }
}
