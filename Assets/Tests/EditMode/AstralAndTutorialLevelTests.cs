// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.Editor;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using Lumina.OpticsCore;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    /// <summary>验证独立新手训练营前七课、星穹秘境 12 关、编辑器模板与黑洞可拖拽契约。</summary>
    public sealed class AstralAndTutorialLevelTests
    {
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void TutorialAcademyLevelPassesInitialAndSolutionValidation(int index)
        {
            var data = TutorialAcademyCatalog.Read(index);
            var report = LevelSolvabilityValidator.Evaluate(data);
            Assert.IsFalse(report.Initial.EverCleared, $"{data.title} 初始态不应误通关");
            Assert.IsTrue(report.Passed, $"{data.title} 参考解未通过校验");
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        [TestCase(12)]
        public void AstralModeLevelPassesInitialAndSolutionValidation(int index)
        {
            var data = AstralModeCatalog.Read(index);
            var report = LevelSolvabilityValidator.Evaluate(data);
            Assert.IsFalse(report.Initial.EverCleared, $"{data.title} 初始态不应误通关");
            Assert.IsFalse(report.Solution.AnyHazardTriggered, $"{data.title} 参考解不应触发危险核");
            Assert.IsTrue(report.Passed, $"{data.title} 参考解未通过校验");
        }

        [Test]
        public void LevelEditorStarterDoesNotAutoClearOnLoad()
        {
            var data = LevelEditorController.CreateBlankStarter();
            var report = LevelSolvabilityValidator.Evaluate(data);
            Assert.IsFalse(report.Initial.EverCleared, "关卡编辑器初始模板打开时绝不应自动通关");
            Assert.IsTrue(report.Passed, "关卡编辑器初始模板旋转至参考解后应能正常通关");
        }

        [Test]
        public void MovableGravityWellCanSlideWhenHazardIsInsideOuterInfluenceRing()
        {
            var root = new GameObject("GravityMoveTest");
            try
            {
                var gw = new GameObject("GW");
                gw.transform.SetParent(root.transform, false);
                gw.transform.position = new Vector3(1.6f, 1.40f, 0f);
                var poly = gw.AddComponent<PolygonCollider2D>();
                poly.points = OpticalSurfaceBehaviour.RegularPolygon(16, 1.85f);
                var surf = gw.AddComponent<OpticalSurfaceBehaviour>();
                surf.Configure(12, OpticalSurfaceType.GravityWell);
                surf.EventHorizonRadius = 0.40f;
                surf.InfluenceRadius = 1.85f;
                var optic = gw.AddComponent<InteractableOptic>();
                optic.Configure(12, new OpticPose(new Vector2(1.6f, 1.40f), 0f), new OpticPose(new Vector2(1.6f, 1.00f), 0f),
                    new OpticConstraints { MoveMode = MoveConstraintMode.Rail, RailStart = new Vector2(1.6f, 0.55f), RailEnd = new Vector2(1.6f, 1.85f), CanRotate = false });

                // 在外圈引力场半径 (1.85) 内但距事件视界核心 (0.40) 安全距离外放置障碍，验证黑洞可顺畅拖至参考解。
                var hazard = new GameObject("NearbyHazard");
                hazard.transform.SetParent(root.transform, false);
                hazard.transform.position = new Vector3(2.4f, -0.35f, 0f);
                hazard.AddComponent<BoxCollider2D>().size = new Vector2(0.52f, 0.52f);

                Physics2D.SyncTransforms();
                Assert.IsTrue(optic.TryMoveTo(new Vector2(1.6f, 1.00f)), "可移动黑洞应能顺畅滑动至参考解坐标");
                Assert.That(Vector2.Distance(optic.Pose.Position, new Vector2(1.6f, 1.00f)), Is.LessThan(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
