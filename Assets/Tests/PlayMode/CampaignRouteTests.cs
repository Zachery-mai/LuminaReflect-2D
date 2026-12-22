// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.IO;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lumina.Tests.PlayMode
{
    /// <summary>从同一开局逐条用玩家操作接通，核对提示切换、真实路线识别、星级、存档与画框。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        [UnityTest] public IEnumerator CampaignRoutes04() => CheckRoutes(4);
        [UnityTest] public IEnumerator CampaignRoutes05() => CheckRoutes(5);
        [UnityTest] public IEnumerator CampaignRoutes06() => CheckRoutes(6);
        [UnityTest] public IEnumerator CampaignRoutes07() => CheckRoutes(7);
        [UnityTest] public IEnumerator CampaignRoutes08() => CheckRoutes(8);
        [UnityTest] public IEnumerator CampaignRoutes09() => CheckRoutes(9);
        [UnityTest] public IEnumerator CampaignRoutes10() => CheckRoutes(10);
        [UnityTest] public IEnumerator CampaignRoutes11() => CheckRoutes(11);
        [UnityTest] public IEnumerator CampaignRoutes12() => CheckRoutes(12);

        /// <summary>从空档自然解锁十二关。连玩与单独选关使用不同的存档，验证重玩不会漏记或重复计算光路。</summary>
        [UnityTest]
        public IEnumerator CampaignRoutesFullJourney()
        {
            Click("开始游戏");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader = Object.FindFirstObjectByType<LevelLoader>();
            var sim = loader.Simulation;
            int collected=0;
            for (int id=1; id<=LevelCatalog.Count; id++)
            {
                if (flow.IsRift)
                {
                    Click("AstralList");
                    yield return null;
                    Click("EnterClassic");
                    yield return null;
                    Assert.IsFalse(flow.IsRift, $"第 {id} 关未切换回经典布局");
                }
                var level=loader.Current;
                Assert.AreEqual(id,level.id);
                Assert.IsTrue(flow.Save.IsUnlocked(id) && !flow.Save.DemoUnlock);
                int count=level.routes?.Length ?? 0;
                for (int n=0; n<Mathf.Max(1,count); n++)
                {
                    if (n>0) { Click("重玩"); yield return null; }
                    Assert.AreEqual(n,loader.HintRoute);
                    foreach (var optic in sim.Optics)
                    {
                        var pose = count==0 ? optic.SolutionPose : level.routes[n].Pose(optic.OpticId,optic.SolutionPose);
                        if (!optic.Pose.Near(pose)) DragPose(optic,pose);
                    }
                    StepSimulation(sim);
                    Assert.IsTrue(sim.Rules.IsCleared);
                    Assert.AreEqual(3,flow.Save.GetStars(id));
                    Assert.AreEqual(n==0,flow.FirstLight);
                    if (count>0) Assert.AreEqual(n,flow.CompletedRoute.Value.Index);
                    yield return null;
                }
                Assert.AreEqual((1<<count)-1,flow.Save.Discovered(id));
                collected+=count;
                if (id<LevelCatalog.Count) { Click("下一关"); yield return null; }
            }
            Assert.AreEqual(25,collected);
            Click("返回选关");
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            yield return Preview("campaign-complete");
            Click("星图模式");
            yield return Preview("campaign-constellations");
        }

        private IEnumerator CheckRoutes(int id)
        {
            flow.Save.DemoUnlock = true;
            flow.OpenGameplay(id);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader = Object.FindFirstObjectByType<LevelLoader>();
            var sim = loader.Simulation;
            var level = loader.Current;
            var routes = level.routes;
            string key = $"routes-{id:00}";
            Assert.That(routes,Has.Length.GreaterThanOrEqualTo(2),key);
            Click("Route 1");
            Assert.AreEqual(1,loader.HintRoute);
            Assert.IsFalse(sim.Rules.UsedHint);
            Assert.IsTrue(sim.Optics.All(o=>o.Pose.Near(o.InitialPose)));
            Click("幽灵提示");
            Assert.IsTrue(sim.Rules.UsedHint && sim.Selected);
            Assert.IsTrue(sim.Optics.All(o=>o.Pose.Near(o.InitialPose)));
            Assert.AreEqual(0,sim.History.MoveCount);
            Click("重置   R");
            yield return null;
            Assert.IsFalse(sim.Rules.UsedHint);
            float shortest = float.PositiveInfinity, brightest = 0;
            for (int n=0; n<routes.Length; n++)
            {
                if (n>0) { Click("重玩"); yield return null; }
                var route = routes[n];
                string label = $"{key}-{(char)('A'+n)}";
                StepSimulation(sim,55);
                Assert.IsFalse(sim.Rules.IsCleared || sim.AnyHazardTriggered,label+" 初始");
                Click("Route "+n);
                yield return null;
                CheckBoard(loader);
                if (n==0) yield return Preview(key+"-start");
                if (id==12 && n==0)
                {
                    yield return Preview(key+"-4x3",1440);
                    yield return Preview(key+"-wide",2520);
                }
                foreach (var optic in sim.Optics)
                {
                    var pose = route.Pose(optic.OpticId,optic.SolutionPose);
                    if (optic.Pose.Near(pose)) continue;
                    DragPose(optic,pose);
                    sim.Tick(.02f);
                }
                // 等开关与闸门让出通道，暂时停住充能，回读一帧无遮挡的完整光路。
                for (int i=0; i<200 && sim.Receivers.Any(r=>!r.IsLit); i++) sim.Tick(.02f);
                Assert.IsTrue(sim.Receivers.All(r=>r.IsLit),label+" 目标未全部点亮");
                Assert.IsFalse(sim.AnyHazardTriggered,label);
                Time.timeScale=0;
                try
                {
                    sim.Select(null);
                    yield return null;
                    yield return null;
                    CheckBoard(loader);
                    yield return Preview(label);
                    // 切换到另一条线索，确保记录取决于光学结果，且不会把选项当成已解锁。
                    Click("Route "+((n+1)%routes.Length));
                    Assert.AreEqual((1<<n)-1,flow.Save.Discovered(id));
                }
                finally { Time.timeScale=1; }
                StepSimulation(sim);
                Assert.IsTrue(sim.Rules.IsCleared && flow.CompletedRoute.HasValue,label);
                Assert.AreEqual(3,flow.Report.Stars,label+" 三星");
                var stats = flow.CompletedRoute.Value;
                Assert.AreEqual(n,stats.Index,label+" 识别路线");
                Assert.IsTrue(flow.NewRoute);
                Assert.Greater(stats.Length,0);
                Assert.Greater(stats.Energy,0);
                shortest=Mathf.Min(shortest,stats.Length);
                brightest=Mathf.Max(brightest,stats.Energy);
                Debug.Log($"光路实测 L{id:00} {(char)('A'+n)} {route.name} 步数 {flow.Report.Moves}/{level.parMoves} 反射 {flow.Report.ReflectionCount} 光程 {stats.Length:F2} 能量 {stats.Energy:F3}");
                yield return null;
                if (id==12 && n==routes.Length-1) yield return Preview(key+"-result");
            }
            var saved = new SaveSystem(Path.Combine(directory,"save.json"));
            Assert.AreEqual((1<<routes.Length)-1,saved.Discovered(id));
            Assert.AreEqual(shortest,saved.Shortest(id),.0001f);
            Assert.AreEqual(brightest,saved.Brightest(id),.0001f);
            if (id==12)
            {
                Click("返回选关");
                yield return WaitForScene(GameFlowManager.MainMenuScene);
                yield return Preview("routes-selection");
            }
        }
    }
}
