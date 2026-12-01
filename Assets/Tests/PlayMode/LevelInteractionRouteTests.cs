// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.PlayMode
{
    /// <summary>从正式关卡的打乱态出发，按玩家的主体拖动与旋转手柄操作逐步求解。</summary>
    public sealed class LevelInteractionRouteTests
    {
        private const float FrameTime = 1f / 60f;

        [Test]
        public void ReplacingLevelLoaderUnregistersItsPreviousLayout()
        {
            var root = new GameObject("Replace campaign loader");
            try
            {
                var loader = root.AddComponent<LevelLoader>();
                var simulation = loader.Simulation;
                var persistentParts = simulation.Parts.ToArray();
                loader.LoadLevel(1);
                int surfaceCount = simulation.Surfaces.Count;
                Assert.Greater(surfaceCount, 0);
                Object.DestroyImmediate(loader);
                CollectionAssert.AreEquivalent(persistentParts, simulation.Parts);
                root.AddComponent<LevelLoader>().LoadLevel(1);
                Assert.AreEqual(surfaceCount, simulation.Surfaces.Count);
                simulation.ApplySolutionForValidation();
                for (int i = 0; i < 60; i++) simulation.Tick(FrameTime);
                Assert.IsTrue(simulation.Rules.IsCleared);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        [TestCase(5), TestCase(6), TestCase(7), TestCase(8)]
        [TestCase(9), TestCase(10), TestCase(11), TestCase(12)]
        public void ReachReferenceSolutionUsingConstrainedPointerGestures(int levelId)
        {
            var root = new GameObject("Campaign interaction route");
            try
            {
                var loader = root.AddComponent<LevelLoader>();
                loader.LoadLevel(levelId);
                var sim = loader.Simulation;
                var input = root.GetComponent<OpticalInputController>();
                var handle = root.GetComponent<RotationHandleGizmo>();
                input.SnapEnabled = true;
                foreach (var optic in sim.Optics.OrderBy(o => o.OpticId))
                {
                    Vector2 start = optic.Pose.Position;
                    Vector2 target = optic.SolutionPose.Position;
                    input.BeginGesture(start);
                    Assert.AreSame(optic, sim.Selected, $"未能点选元件 {optic.OpticId}");
                    int steps = Mathf.CeilToInt(Vector2.Distance(start, target) / .05f);
                    for (int i = 1; i <= steps; i++)
                    {
                        input.DragTo(Vector2.Lerp(start, target, (float)i / steps));
                        sim.Tick(FrameTime);
                    }
                    input.EndGesture(true);
                    Assert.Less(Vector2.Distance(optic.Pose.Position, target), .001f,
                        $"元件 {optic.OpticId} 的主体拖动未抵达解位置");

                    float angle = optic.Pose.AngleDeg;
                    float turn = Mathf.DeltaAngle(angle, optic.SolutionPose.AngleDeg);
                    if (Mathf.Abs(turn) < .01f) continue;
                    input.BeginGesture(handle.HandlePosition(optic));
                    int increments = Mathf.CeilToInt(Mathf.Abs(turn) / input.SnapDegrees);
                    for (int i = 1; i <= increments; i++)
                    {
                        float radians = (angle + turn * i / increments) * Mathf.Deg2Rad;
                        var heading = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
                        input.DragTo(optic.Pose.Position + handle.Radius(optic) * heading);
                        sim.Tick(FrameTime);
                    }
                    input.EndGesture(true);
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(optic.Pose.AngleDeg, optic.SolutionPose.AngleDeg)),
                        .01f, $"元件 {optic.OpticId} 的手柄转动未抵达解角度");
                }

                for (int frame = 0; frame < 180; frame++) sim.Tick(FrameTime);
                Assert.AreEqual(loader.Current.parMoves, sim.History.MoveCount, "命令数应与参考解的操作数相同");
                Assert.That(sim.Receivers.All(receiver => receiver.IsLit && receiver.IsCharged), Is.True);
                Assert.That(sim.Rules.IsCleared, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
