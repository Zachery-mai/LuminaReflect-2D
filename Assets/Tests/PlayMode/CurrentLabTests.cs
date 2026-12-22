// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using Lumina.RenderingVFX;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Lumina.Tests.PlayMode
{
    /// <summary>从正式场景点击实验台的两个分页，核对实测光段、显示读数和双引擎交点。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        [UnityTest]
        public IEnumerator CurrentLabUsesCampaignTrialAndVoyageOptics()
        {
            Click("算法实验室");
            yield return WaitForScene(GameFlowManager.LabScene);
            var lab = Object.FindFirstObjectByType<AlgorithmLabController>();
            var simulation = lab.GetComponent<LaserSimulationManager>();
            var beams = lab.GetComponent<LaserBeamRenderer>();
            var canvas = lab.GetComponentInChildren<Canvas>();
            var camera = Camera.main;
            var startPosition = camera.transform.position;
            float startSize = camera.orthographicSize;
            Assert.AreEqual(12, AlgorithmLabController.ExperimentCount);

            void Measure(string button)
            {
                Click(button);
                // 让虫洞实验里的真实闸门走完全程，同时排除只测初始瞬间导致的偶然命中。
                for (int i = 0; i < 48; i++) simulation.Tick(.02f);
                var report = lab.LastComparison;
                string label = $"{lab.CurrentExperiment} / {lab.ParameterValue} / {button}";
                Assert.IsNotNull(report, label);
                Assert.IsTrue(report.TopologyMatches, label);
                Assert.Greater(report.ComparedHitCount, 0, label);
                Assert.Less(report.MaxPositionError, .02f, label);
                Assert.IsFalse(simulation.Rules.IsCleared, "实验台不应产生关卡结算");
            }
            void Reads(string value)
            {
                Assert.IsTrue(Array.Exists(canvas.GetComponentsInChildren<Text>(), t => t.text.Contains(value)),
                    "实验缺少实测提示 " + value);
            }

            Measure("实战实验");
            // 激活另一组控件后等画布完成一次渲染，再从真实射线命中列表选择样本。
            yield return null;
            var level = LevelCatalog.Read(8);
            Assert.AreEqual(4, level.routes.Length);
            for (int i = 0; i < level.routes.Length; i++)
            {
                Measure("LabSample" + (i + 1));
                var route = RouteResult.Measure(level, simulation.LastResult);
                Assert.AreEqual(i, route.Index);
                Assert.IsTrue(simulation.Receivers[0].IsLit);
                Assert.Greater(route.Length, 0);
                Reads($"{route.Length:F2} u");
                yield return null;
            }
            string report = lab.BuildReport();
            StringAssert.Contains(level.title, report);
            StringAssert.Contains("## 光段明细", report);
            foreach (var ray in simulation.LastResult.Segments)
                StringAssert.Contains($"| {ray.SegmentId} | {(ray.ParentSegmentId < 0 ? "光源" : ray.ParentSegmentId.ToString())} |", report);
            Click("光路回放");
            Assert.IsTrue(beams.IsReplaying);
            Click("光路回放");
            Assert.IsFalse(beams.IsReplaying);
            yield return Preview("currentlab-routes");

            Click("光路回放");
            Measure("虫洞折跃");
            Assert.IsFalse(beams.IsReplaying);
            yield return null;
            Assert.IsTrue(simulation.LastResult.HitSummaries.ContainsKey(60));
            Assert.IsTrue(simulation.Receivers[0].IsLit);
            Reads("出射角");
            yield return Preview("currentlab-portal");
            Measure("LabSample1");
            Assert.IsFalse(simulation.Receivers[0].IsLit);
            Measure("LabSample2");
            Assert.IsTrue(simulation.Receivers[0].IsLit);
            yield return null;

            Measure("分光增能");
            yield return null;
            float measured = simulation.Receivers[0].LastHitEnergy;
            Assert.IsTrue(simulation.Receivers[0].IsLit && simulation.Receivers[1].IsLit);
            Measure("LabSample1");
            Assert.IsTrue(simulation.Receivers[0].IsUnderpowered && simulation.Receivers[1].IsUnderpowered);
            Reads("不足");
            Measure("LabSample4");
            Assert.AreEqual(measured, simulation.Receivers[0].LastHitEnergy, .0001f, "增能器有饱和上限");
            yield return Preview("currentlab-amplifier");

            Measure("脉冲同步");
            yield return null;
            Assert.IsTrue(simulation.Challenge.BothHit);
            Assert.AreEqual(2.6f, simulation.Challenge.Difference, .015f);
            Measure("+");
            Assert.AreEqual(2.4f, simulation.Challenge.Difference, .015f);
            Measure("LabSample3");
            Assert.Greater(simulation.Challenge.PathA, simulation.Challenge.PathB);
            Measure("LabSample2");
            Assert.IsTrue(simulation.Challenge.Aligned);
            Reads("已同步");
            yield return Preview("currentlab-pulse", 1440);

            Measure("星点瞄准");
            yield return null;
            Assert.IsNull(simulation.Challenge);
            Measure("Analytical2D");
            Assert.AreEqual(TraceBackend.Analytical2D, simulation.Backend);
            var input = lab.GetComponent<OpticalInputController>();
            var point = camera.WorldToScreenPoint(VoyageCatalog.Read(2).receivers[0].position);
            input.ProcessInput(new OpticalInputFrame { HasMouse = true, MousePosition = point, LeftDown = true });
            simulation.Tick(.02f);
            Assert.AreEqual(5f, lab.ParameterValue);
            Assert.IsTrue(simulation.Receivers[0].IsLit);
            for (int i = 1; i <= 5; i++)
            {
                Measure("LabSample" + i);
                Assert.IsTrue(simulation.Receivers[0].IsLit, "反求瞄准第 " + i + " 颗星失败");
                Reads("已命中星点");
                yield return null;
            }
            yield return Preview("currentlab-aiming");

            Measure("反击锁定");
            yield return null;
            Measure("Physics2D");
            for (int i = 1; i <= 3; i++)
            {
                Measure("LabSample" + i);
                Assert.IsTrue(simulation.Receivers[0].IsLit);
                Reads("已锁定");
                Assert.IsTrue(simulation.LastResult.Segments.Exists(
                    s => s.HitSurfaceId == 80 && s.Direction.y * (i == 1 ? -1 : 1) > .91f));
                yield return null;
            }
            yield return Preview("currentlab-counterattack");
            foreach (var mirror in simulation.Optics)
                if (mirror.OpticId == 10) Assert.IsTrue(mirror.TryRotateTo(75));
            simulation.Tick(.02f);
            Reads("未击中核心");
            Measure("LabSample3");
            Reads("已锁定");
            Measure("原理实验");
            Assert.AreEqual(AlgorithmLabController.Experiment.Reflection, lab.CurrentExperiment);
            Assert.AreEqual(startPosition, camera.transform.position);
            Assert.AreEqual(startSize, camera.orthographicSize, .001f);
            Assert.IsNull(GameObject.Find("LabSample1"));
            Assert.IsFalse(flow.Save.HasProgress);
            Assert.Zero(flow.Save.TrialStars(5));
            Assert.Zero(flow.Save.VoyageStars(8));
            yield return null;
            Click("光路回放");
            Click("返回主菜单");
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            Assert.IsFalse(beams);
        }
    }
}
