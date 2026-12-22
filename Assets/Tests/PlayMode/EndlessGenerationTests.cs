// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lumina.Tests.PlayMode
{
    /// <summary>用真实拾取、拖动及旋转手柄验证三组无尽题目，双路线从同一开局分别通关。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        [UnityTest]
        public IEnumerator EndlessGeneratedRoutes()
        {
            flow.OpenChallengeCode(261218);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            for (int round=0;round<3*EndlessLevelGenerator.CycleSize;round++)
            {
                sim.Backend=round/EndlessLevelGenerator.CycleSize==1 ? TraceBackend.Analytical2D : TraceBackend.Physics2D;
                if (round>0) flow.OpenEndless(false);
                var data=loader.Current;
                Assert.AreEqual(300+round,data.id);
                for (int route=0;route<Mathf.Max(1,data.routes.Length);route++)
                {
                    string label=$"无尽第 {round+1} 轮 {data.title} 路线 {route+1}";
                    if (route>0) loader.LoadLevelData(data);
                    StepSimulation(sim,60);
                    yield return null;
                    if (route>0) Click("Route "+route);
                    Assert.AreEqual(route,loader.HintRoute,label);
                    Assert.IsFalse(sim.Rules.IsCleared,label);
                    Assert.IsFalse(sim.AnyHazardTriggered,label);
                    CheckBoard(loader);
                    foreach (var optic in sim.Optics)
                    {
                        var pose=optic.SolutionPose;
                        if (data.routes.Length>0) pose=data.routes[route].Pose(optic.OpticId,pose);
                        if (optic.Pose.Near(pose)) continue;
                        sim.Select(null);
                        DragPose(optic,pose);
                    }
                    sim.Select(null);
                    for (int i=0;i<60 && !sim.Receivers.All(target=>target.IsLit);i++) sim.Tick(.02f);
                    Assert.IsTrue(sim.Receivers.All(target=>target.IsLit),label);
                    if (round<EndlessLevelGenerator.CycleSize && route==0)
                        yield return FrozenMoment($"endless-gen-{round+1:00}");
                    StepSimulation(sim);
                    Assert.IsTrue(sim.Rules.IsCleared,label);
                    Assert.AreEqual(3,sim.Rules.LastClear.Value.Stars,label);
                    Assert.AreEqual(round+1,flow.EndlessStreak,label);
                    Assert.AreEqual(3*(round+1),flow.Save.RunStars,label);
                    Assert.IsFalse(sim.AnyHazardTriggered,label);
                    Assert.IsFalse(sim.LastResult.Stats.WasTruncated,label);
                    Assert.That(sim.History.MoveCount,Is.InRange(1,data.parMoves),label);
                    if (data.routes.Length>0) Assert.AreEqual(route,RouteResult.Measure(data,sim.LastResult).Index,label);
                }
            }
        }
    }
}
