// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Linq;
using Lumina.Editor;
using Lumina.LevelsUI;
using Lumina.OpticsCore;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    /// <summary>对照十二关及刻意破坏的关卡，核查离线光路、终点诊断与暂态通关判据。</summary>
    public sealed class LevelSolvabilityValidatorTests
    {
        /// <summary>每条解必须独立从闭门态达到稳态，判定基于实际到靶路径，不依赖所选提示。</summary>
        [TestCase(4),TestCase(5),TestCase(6),TestCase(7),TestCase(8)]
        [TestCase(9),TestCase(10),TestCase(11),TestCase(12)]
        public void CampaignRoutesAreDistinctAndStable(int id)
        {
            var level = LevelJsonValidator.Read(id);
            Assert.GreaterOrEqual(level.routes.Length,2);
            for (int i=0;i<level.routes.Length;i++)
            {
                var route=level.routes[i];
                var report=LevelSolvabilityValidator.Evaluate(level,i);
                Assert.IsFalse(report.Initial.EverCleared || report.Initial.AnyHazardTriggered,route.name);
                var final=report.Solution;
                string path=string.Join(" ",final.Trace.Segments.Select(s=>s.HitSurfaceId));
                Assert.IsTrue(report.Passed && final.Targets.All(t=>t.Satisfied),route.name+" 命中 "+path);
                Assert.IsFalse(final.Trace.Stats.WasTruncated,route.name);
                Assert.AreEqual(i,RouteResult.Measure(level,final.Trace).Index,route.name+" 途经 "+path);
                int moves=0;
                foreach (var o in level.optics.Where(o=>o.interactive))
                {
                    var pose=route.Pose(o.id,new Lumina.GameplayLogic.OpticPose(o.solutionPos,o.solutionAngleDeg));
                    if (Vector2.Distance(pose.Position,o.initialPos)>.001f) moves++;
                    if (Mathf.Abs(Mathf.DeltaAngle(pose.AngleDeg,o.initialAngleDeg))>.001f) moves++;
                }
                Assert.That(moves,Is.InRange(1,level.parMoves),route.name);
            }
        }

        [TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        [TestCase(5), TestCase(6), TestCase(7), TestCase(8)]
        [TestCase(9), TestCase(10), TestCase(11), TestCase(12)]
        public void CampaignReachesStableSolutionWithItsGatesAndCombinedColors(int id)
        {
            var data = LevelJsonValidator.Read(id);
            var report = LevelSolvabilityValidator.Evaluate(data);
            Assert.That(report.Passed, Is.True);
            Assert.That(report.Initial.EverCleared, Is.False);
            foreach (var gate in data.gates)
                Assert.Less(Vector2.Distance(gate.openPosition, report.Solution.GatePositions[gate.id]), .001f);
            foreach (var target in report.Solution.Targets)
            {
                Assert.That(target.HitPoints, Is.Not.Empty);
                var hits = report.Solution.Trace.HitSummaries[target.Id];
                Assert.AreEqual(hits.CombinedColor, target.HitColor);
                Assert.That(target.HitColor.MatchesRequirement(target.RequiredColor, target.ExactColor), Is.True);
            }
            Assert.That(report.Initial.AnyHazardTriggered, Is.False);
            Assert.That(report.Solution.AnyHazardTriggered, Is.False);
        }

        [Test]
        public void MisplacedTargetReportsActualEscapingBranchEndpoint()
        {
            var data = LevelJsonValidator.Read(1);
            data.receivers[0].position += Vector2.right * 3f;
            var report = LevelSolvabilityValidator.Evaluate(data);
            var target = report.Solution.Targets.Single();
            Assert.That(report.Passed, Is.False);
            Assert.AreEqual(data.receivers[0].position, target.Position);
            Assert.That(target.HitPoints, Is.Empty);
            Assert.That(target.NearestTerminal.HasValue, Is.True);
            var end = target.NearestTerminal.Value;
            Assert.That(end.DidHit, Is.False);
            Assert.Greater(end.EndPoint.y, 39f);
            Assert.AreEqual(report.Solution.Trace.Segments[end.SegmentId].EndPoint, end.EndPoint);
        }

        [Test]
        public void WrongColorKeepsPhysicalHitButCannotChargeTarget()
        {
            var data = LevelJsonValidator.Read(1);
            data.receivers[0].requiredColor = "Blue";
            var report = LevelSolvabilityValidator.Evaluate(data);
            var target = report.Solution.Targets.Single();
            Assert.That(report.Passed, Is.False);
            Assert.That(target.HitPoints, Has.Length.EqualTo(1));
            Assert.AreEqual(LaserColor.Red, target.HitColor);
            Assert.AreEqual(0f, target.Charge);
        }

        [Test]
        public void ExplicitZeroSwitchDelayReleasesOnTheFirstDarkFrame()
        {
            Assert.AreEqual(.15f, LevelJsonValidator.Read(7).switches[0].releaseDelay, "未指定时保留默认防抖时间");
            var level = new LevelData {
                optics = Array.Empty<OpticData>(), obstacles = Array.Empty<ObstacleData>(),
                emitters = new[] { new EmitterData { id = 1, position = Vector2.left * 4,
                    direction = Vector2.right, color = "Red" } },
                switches = new[] {
                    new SwitchData { id = 2, position = Vector2.left * 2, size = Vector2.one * .2f,
                        requiredColor = "Red", mode = "Latch", blocksLaser = false },
                    new SwitchData { id = 3, position = Vector2.right, size = Vector2.one * .2f,
                        requiredColor = "Red", mode = "Hold", releaseDelay = 0f } },
                gates = new[] { new GateData { id = 4, position = Vector2.up, openPosition = Vector2.zero,
                    size = Vector2.one * .2f, speed = 100f, switchIds = new[] { 2 }, logic = "Any" } },
                receivers = new[] { new ReceiverData { id = 5, position = Vector2.up * 3,
                    size = Vector2.one * .2f, requiredColor = "Red" } }
            };
            // 两个开关首帧受光，下一帧移动到光路中的门只遮住下游的 Hold 开关。
            var pose = LevelSolvabilityValidator.Evaluate(level).Initial;
            Assert.AreEqual(2, pose.Frames);
            Assert.IsTrue(pose.Settled && pose.ActiveSwitches[2]);
            Assert.IsFalse(pose.ActiveSwitches[3]);
        }

        [Test]
        public void TransientChargeDuringGateTravelIsNotAStableSolution()
        {
            // 门的开位挡住光束。锁存开关在门行程开始时被照亮，目标先充满，再完全失光。
            var data = new LevelData {
                optics = Array.Empty<OpticData>(), obstacles = Array.Empty<ObstacleData>(),
                emitters = new[] { new EmitterData { id = 1, position = Vector2.left * 5f,
                    direction = Vector2.right, color = "Red", energy = 1f } },
                switches = new[] { new SwitchData { id = 2, position = Vector2.right, size = Vector2.one * .2f,
                    mode = "Latch", requiredColor = "Red", blocksLaser = false } },
                gates = new[] { new GateData { id = 3, position = Vector2.up * 2f, openPosition = Vector2.zero,
                    size = Vector2.one * .3f, speed = 1f, switchIds = new[] { 2 }, logic = "All" } },
                receivers = new[] { new ReceiverData { id = 4, position = Vector2.right * 3f,
                    size = Vector2.one * .4f, requiredColor = "Red", chargeDuration = .55f } }
            };
            var report = LevelSolvabilityValidator.Evaluate(data);
            Assert.That(report.Passed, Is.False);
            Assert.That(report.Initial.EverCleared, Is.True);
            Assert.That(report.Initial.FirstClearFrame, Is.InRange(30, 36));
            var firstHit = report.Initial.FirstClearTrace.Segments.Single(s => s.HitSurfaceId == 4);
            Assert.Less(Vector2.Distance(new Vector2(2.8f, 0f), firstHit.EndPoint), .0001f);
            Assert.That(report.Solution.EverCleared && report.Solution.Settled, Is.True);
            Assert.That(report.Solution.ActiveSwitches[2], Is.True);
            Assert.AreEqual(Vector2.zero, report.Solution.GatePositions[3]);
            Assert.AreEqual(0f, report.Solution.Targets[0].Charge);
            Assert.AreEqual(3, report.Solution.Targets[0].NearestTerminal.Value.HitSurfaceId);
        }
    }
}
