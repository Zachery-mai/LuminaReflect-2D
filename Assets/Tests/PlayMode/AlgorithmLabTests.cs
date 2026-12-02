// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using Lumina.OpticsCore;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lumina.Tests.PlayMode
{
    /// <summary>使用真实场景光学表面验证四个预设的实测结果和可调临界条件。</summary>
    public sealed class AlgorithmLabTests
    {
        [UnityTest]
        public IEnumerator NarrowViewportPreservesBenchWidthWhenTheWindowChanges()
        {
            var root = new GameObject("Bench camera test");
            try
            {
                var cam = root.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5.2f;
                cam.aspect = 4f / 3f;
                var input = root.AddComponent<OpticalInputController>();
                input.WorldCamera = cam;
                root.AddComponent<AlgorithmLabController>();
                Assert.IsNotNull(cam.GetComponent<OpticalBenchFraming>());
                Assert.That(cam.orthographicSize * cam.aspect, Is.EqualTo(5.2f * 16f / 9f).Within(.0001f));
                Assert.That(cam.WorldToViewportPoint(new Vector3(-8.05f, 0, 1)).x, Is.GreaterThan(0f),
                    "窄屏应保留平行双镜的左端");
                foreach (var aspect in new[] { 16f / 9f, 21f / 9f })
                {
                    cam.aspect = aspect;
                    yield return null;
                    Assert.That(cam.orthographicSize, Is.EqualTo(5.2f).Within(.0001f));
                }
            }
            finally { Object.Destroy(root); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PresetsExerciseBothBackendsAndRestoreSettings()
        {
            var root = new GameObject("Optics bench test");
            try
            {
                var simulation = root.AddComponent<LaserSimulationManager>();
                var original = simulation.Settings;
                var lab = root.AddComponent<AlgorithmLabController>();
                yield return null;
                foreach (var backend in new[] {TraceBackend.Physics2D, TraceBackend.Analytical2D})
                {
                    lab.SelectBackend(backend);
                    lab.SelectPreset(0);
                    lab.SetParameter(60f);
                    simulation.Tick(0);
                    var mirror = simulation.LastResult.Segments.First();
                    Assert.AreEqual(OpticalSurfaceType.PlaneMirror, mirror.HitSurfaceType);
                    Assert.That(mirror.IncidentAngleDeg, Is.EqualTo(60f).Within(.01f));
                    Assert.That(mirror.ReflectedAngleDeg, Is.EqualTo(60f).Within(.01f));
                    CheckComparison(lab);

                    lab.SelectPreset(1);
                    simulation.Tick(0);
                    Assert.AreEqual(20, simulation.LastResult.Stats.MaxBounceDepth);
                    Assert.IsTrue(simulation.LastResult.Stats.BounceLimitReached);
                    Assert.IsFalse(simulation.LastResult.Stats.LoopDetected);
                    CheckComparison(lab);

                    lab.SelectPreset(2);
                    simulation.Tick(0);
                    Assert.AreEqual(64, simulation.LastResult.Stats.TotalSegments);
                    Assert.IsTrue(simulation.LastResult.Stats.SegmentLimitReached);
                    Assert.IsFalse(simulation.LastResult.Stats.BounceLimitReached);
                    CheckComparison(lab);

                    lab.SelectPreset(3);
                    foreach (float angle in new[] {40f, 43f})
                    {
                        lab.SetParameter(angle);
                        simulation.Tick(0);
                        var diagonal = simulation.LastResult.Segments.First(s => s.IsInternalRefraction);
                        Assert.That(diagonal.IncidentAngleDeg, Is.EqualTo(angle).Within(.02f));
                        Assert.AreEqual(angle > 41.811f, diagonal.IsTotalInternalReflection);
                        CheckComparison(lab);
                    }

                    lab.SelectPreset(4);
                    simulation.Tick(0);
                    var exitRays = simulation.LastResult.Segments
                        .Where(s => !s.IsInternalRefraction && s.ParentSegmentId >= 0)
                        .ToArray();
                    Assert.IsTrue(exitRays.Any(s => s.Color == LaserColor.Red));
                    Assert.IsTrue(exitRays.Any(s => s.Color == LaserColor.Green));
                    Assert.IsTrue(exitRays.Any(s => s.Color == LaserColor.Blue));
                    var redDir = exitRays.First(s => s.Color == LaserColor.Red).Direction;
                    var blueDir = exitRays.First(s => s.Color == LaserColor.Blue).Direction;
                    Assert.Greater(Vector2.Angle(redDir, blueDir), 5f, "白光色散应产生明显红蓝出射角分离");
                    CheckComparison(lab);
                }

                lab.enabled = false;
                Assert.AreSame(original, simulation.Settings);
                Assert.AreEqual(TraceBackend.Physics2D, simulation.Backend);
                Assert.AreEqual(0, simulation.Surfaces.Count);
            }
            finally { Object.Destroy(root); }
            yield return null;
        }

        private static void CheckComparison(AlgorithmLabController lab)
        {
            Assert.IsNotNull(lab.LastComparison);
            Assert.IsTrue(lab.LastComparison.TopologyMatches);
            Assert.That(lab.LastComparison.ComparedHitCount, Is.GreaterThan(0));
            Assert.That(lab.LastComparison.MaxPositionError, Is.LessThan(.02f));
        }
    }
}
