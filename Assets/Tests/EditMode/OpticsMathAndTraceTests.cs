// Module 1: 激光路径计算与反射算法 (陈嘉一) — 核心回归测试
using System.Linq;
using Lumina.Editor;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    /// <summary>不创建场景，直接用世界空间顶点校验光学定律及光路树。</summary>
    public sealed class OpticsMathAndTraceTests
    {
        private sealed class Surface : IOpticalSurface, IColorFilterMode
        {
            public ColorFilterMode FilterMode { get; set; }
            public int SurfaceId { get; set; }
            public OpticalSurfaceType SurfaceType { get; set; }
            public LaserColor SurfaceColor { get; set; } = LaserColor.White;
            public float Reflectivity => RayTraceSettings.DefaultReflectivity;
            public float RefractiveIndex => 1.5f;
            public bool IsDoubleSided => SurfaceType == OpticalSurfaceType.BeamSplitter;
            public Vector2 ReflectiveNormal { get; set; } = Vector2.left;
            public bool BlocksLaserOnHit => true;
            public Vector2[] Polygon;
            public Vector2[] GetWorldConvexPolygon() => Polygon;
        }

        private static Vector2[] Box(float x, float y, float width, float height) => new[] {
            new Vector2(x, y), new Vector2(x + width, y), new Vector2(x + width, y + height),
            new Vector2(x, y + height)
        };

        private static Surface Wall(int id, float x, OpticalSurfaceType type) => new Surface {
            SurfaceId = id, SurfaceType = type, Polygon = Box(x, -10, 0.1f, 20)
        };

        private static EmitterSpec Source(LaserColor color = LaserColor.White) =>
            new EmitterSpec(Vector2.zero, Vector2.right, color);

        [TestCase(30f), TestCase(45f), TestCase(60f), TestCase(75f)]
        public void TestReflectionFormula_StandardAngles(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
            Vector2 r = OpticalMath.Reflect(d * 3f, Vector2.up * 2f, out float i, out float o);
            Assert.Less(Mathf.Abs(i - degrees), 1e-4f);
            Assert.Less(Mathf.Abs(o - degrees), 1e-4f);
            Assert.Less(Mathf.Abs(i - o), 1e-3f);
            Assert.Less(Vector2.Distance(r, new Vector2(d.x, -d.y)), 1e-5f);
        }

        [Test]
        public void TestSingleSidedMirrorBackfaceAbsorption()
        {
            Assert.IsTrue(OpticalMath.TryResolveMirrorNormal(Vector2.down, new Vector2(.1f, 1), Vector2.up,
                false, out Vector2 normal));
            Assert.AreEqual(Vector2.up, normal);
            Assert.IsFalse(OpticalMath.TryResolveMirrorNormal(Vector2.up, Vector2.down, Vector2.up, false, out _));
            Assert.IsFalse(OpticalMath.TryResolveMirrorNormal(Vector2.left, Vector2.right, Vector2.up, false, out _));

            var mirror = Wall(1, 1f, OpticalSurfaceType.PlaneMirror);
            var leftTarget = Wall(2, .1f, OpticalSurfaceType.Receiver);
            var rightTarget = Wall(3, 3f, OpticalSurfaceType.Receiver);
            var tracer = new AnalyticalRayTracer2D(new[] {mirror, leftTarget, rightTarget});
            var back = tracer.TraceAll(new[] {new EmitterSpec(Vector2.right * 2f, Vector2.left, LaserColor.Red)},
                new RayTraceSettings());
            var absorbed = back.Segments.Single();
            Assert.That(absorbed.DidHit, Is.True);
            Assert.AreEqual(mirror.SurfaceId, absorbed.HitSurfaceId);
            Assert.AreEqual(OpticalSurfaceType.Absorber, absorbed.HitSurfaceType);
            Assert.Less(Vector2.Distance(new Vector2(1.1f, 0f), absorbed.EndPoint), 1e-5f);
            Assert.AreEqual(0, back.Stats.ReflectionCount);
            Assert.AreEqual(1, back.HitSummaries.Count);

            var front = tracer.TraceAll(new[] {new EmitterSpec(Vector2.right * .5f, Vector2.right, LaserColor.Red)},
                new RayTraceSettings());
            Assert.AreEqual(OpticalSurfaceType.PlaneMirror, front.Segments[0].HitSurfaceType);
            Assert.AreEqual(1, front.Stats.ReflectionCount);
            Assert.AreEqual(leftTarget.SurfaceId, front.Segments[1].HitSurfaceId);
        }

        [Test]
        public void TestSnellRefractionAndTotalInternalReflection()
        {
            var d = new Vector2(.5f, -Mathf.Sqrt(.75f));
            Assert.IsTrue(OpticalMath.TryRefract(d, Vector2.up, 1f, 1.5f, out var t, out bool tir));
            Assert.IsFalse(tir);
            Assert.That(t.x, Is.EqualTo(1f / 3f).Within(1e-5));
            float thetaI = Vector2.Angle(-d, Vector2.up) * Mathf.Deg2Rad;
            float thetaT = Vector2.Angle(t, Vector2.down) * Mathf.Deg2Rad;
            Assert.Less(Mathf.Abs(Mathf.Sin(thetaI) - 1.5f * Mathf.Sin(thetaT)), 1e-5f);
            Assert.IsTrue(OpticalMath.TryRefract(t, Vector2.up, 1.5f, 1f, out var restored, out _));
            Assert.That(Vector2.Distance(d, restored), Is.LessThan(1e-5));
            float critical = Mathf.Asin(1f / 1.5f);
            Vector2 FromNormal(float radians) => new Vector2(Mathf.Sin(radians), -Mathf.Cos(radians));
            Assert.IsTrue(OpticalMath.TryRefract(FromNormal(critical - .01f * Mathf.Deg2Rad), Vector2.up,
                1.5f, 1f, out _, out tir));
            Assert.IsFalse(tir);
            Assert.IsFalse(OpticalMath.TryRefract(FromNormal(critical + .01f * Mathf.Deg2Rad), Vector2.up,
                1.5f, 1f, out _, out tir));
            Assert.IsTrue(tir);
            Assert.IsFalse(OpticalMath.TryRefract(new Vector2(1,-1), Vector2.up, 1.5f, 1f, out _, out tir));
            Assert.IsTrue(tir);
        }

        [Test]
        public void TestRGBFilteringAndAdditiveMixing()
        {
            for (int a = 0; a < 8; a++)
            for (int b = 0; b < 8; b++)
            {
                LaserColor c = (LaserColor)a, mask = (LaserColor)b;
                Assert.AreEqual((LaserColor)(a & b), c.Filter(mask));
                Assert.AreEqual((LaserColor)(a | b), c.Combine(mask));
                Assert.AreEqual(a != 0 && (a & b) == b, c.MatchesRequirement(mask));
                Assert.AreEqual(new Color(a & 1, (a >> 1) & 1, (a >> 2) & 1), c.ToUnityColor());
            }
            Assert.AreEqual("品红色", LaserColor.Magenta.ToChineseName());
        }

        [Test]
        public void TestAnalyticalRaySegmentIntersection()
        {
            Assert.IsTrue(OpticalMath.IntersectRaySegment(Vector2.zero, Vector2.right * 3f,
                new Vector2(2, -1), new Vector2(2, 1), out float t, out var point));
            Assert.AreEqual(2f, t);
            Assert.AreEqual(Vector2.right * 2f, point);
            Assert.IsFalse(OpticalMath.IntersectRaySegment(Vector2.zero, Vector2.right,
                Vector2.right, Vector2.right * 2, out _, out _));
            Assert.IsFalse(OpticalMath.IntersectRaySegment(Vector2.zero, Vector2.left,
                new Vector2(2, -1), new Vector2(2, 1), out _, out _));
            // 端点 u=0 或 u=1 都属于线段，方向除以其长度时的单精度舍入不能将其推出区间。
            Vector2 endpoint = new Vector2(3f, 4f);
            Vector2 other = endpoint + Vector2.up * 4f;
            foreach (bool reverse in new[] {false, true})
            {
                Assert.IsTrue(OpticalMath.IntersectRaySegment(Vector2.zero, endpoint, reverse ? other : endpoint,
                    reverse ? endpoint : other, out t, out point));
                Assert.Less(Mathf.Abs(t - 5f), 1e-5f);
                Assert.Less(Vector2.Distance(point, endpoint), 1e-5f);
            }
            Assert.IsFalse(OpticalMath.IntersectRaySegment(Vector2.zero, Vector2.right,
                new Vector2(2f, 1f), new Vector2(2f, 2f), out _, out _));
            var receiver = new Surface { SurfaceId = 4, SurfaceType = OpticalSurfaceType.Receiver,
                Polygon = Box(2.75f, 4f, .25f, .5f) };
            var tracer = new AnalyticalRayTracer2D(new[] {receiver});
            var ray = new EmitterSpec(Vector2.zero, endpoint, LaserColor.Green);
            var corner = tracer.TraceAll(new[] {ray}, new RayTraceSettings()).Segments.Single();
            Assert.AreEqual(receiver.SurfaceId, corner.HitSurfaceId);
            Assert.AreEqual(endpoint, corner.EndPoint);
            ray.Direction.x += .001f;
            Assert.That(tracer.TraceAll(new[] {ray}, new RayTraceSettings()).Segments.Single().DidHit, Is.False);
        }

        [Test]
        public void TestAll12LevelJsonSchemasAndConstraints()
        {
            for (int id = 1; id <= 12; id++)
            {
                // 读取实际资源并校验字段是否存在，避免 JsonUtility 将缺失字段的零值当成设计值。
                var level = LevelJsonValidator.Read(id);
                Assert.AreEqual(id, level.id);
                Assert.That(level.emitters, Is.Not.Empty);
                Assert.That(level.receivers, Is.Not.Empty);
                foreach (var optic in level.optics)
                {
                    string at = $"Level_{id:00} 元件 #{optic.id}";
                    if (!optic.interactive)
                    {
                        Assert.Less(Vector2.Distance(optic.initialPos, optic.solutionPos), .001f, at);
                        Assert.Less(Mathf.Abs(Mathf.DeltaAngle(optic.initialAngleDeg, optic.solutionAngleDeg)), .01f, at);
                        continue;
                    }
                    var limits = optic.constraints.ToConstraints();
                    foreach (Vector2 position in new[] {optic.initialPos, optic.solutionPos})
                    {
                        if (limits.MoveMode == MoveConstraintMode.Locked)
                            Assert.Less(Vector2.Distance(position, optic.initialPos), .001f, at);
                        else if (limits.MoveMode == MoveConstraintMode.Area)
                        {
                            Assert.That(position.x, Is.InRange(limits.AreaMin.x, limits.AreaMax.x), at);
                            Assert.That(position.y, Is.InRange(limits.AreaMin.y, limits.AreaMax.y), at);
                        }
                        else
                        {
                            // 三角不等式仅在该点位于两端点之间时取等号，包括退化为单点的轨道。
                            float via = Vector2.Distance(position, limits.RailStart) + Vector2.Distance(position, limits.RailEnd);
                            Assert.Less(Mathf.Abs(via - Vector2.Distance(limits.RailStart, limits.RailEnd)), .0001f, at);
                        }
                    }
                    if (!limits.CanRotate)
                        Assert.Less(Mathf.Abs(Mathf.DeltaAngle(optic.solutionAngleDeg, optic.initialAngleDeg)), .01f, at);
                    if (!limits.HasLimitedArc) continue;
                    foreach (float angle in new[] {optic.initialAngleDeg, optic.solutionAngleDeg})
                        Assert.LessOrEqual(Mathf.Repeat(angle - limits.MinAngleDeg, 360f),
                            Mathf.Repeat(limits.MaxAngleDeg - limits.MinAngleDeg, 360f) + .001f, at);
                }
            }
        }

        [TestCase(false), TestCase(true)]
        public void GlassHandlesMultipleInternalReflectionsAndExit(bool clockwise)
        {
            Vector2[] box = Box(0, 0, 8, 1);
            if (clockwise) System.Array.Reverse(box);
            var steps = OpticalMath.TraceInsideConvexPolygon(box, new Vector2(0, .25f),
                new Vector2(1, .4f), 1.5f).ToArray();
            Assert.AreEqual(4, steps.Length);
            Assert.AreEqual(3, steps.Count(s => s.IsTIR));
            Assert.That(steps.Last().EndPoint.x, Is.EqualTo(8f).Within(1e-5));
            Assert.That(steps.Last().NextDirection.x, Is.GreaterThan(0));
            for (int i = 1; i < steps.Length; i++) Assert.AreEqual(steps[i-1].EndPoint, steps[i].StartPoint);
        }

        [Test]
        public void GlassInteriorSharesBfsAndSafetyBudgets()
        {
            var glass = Wall(1, 0, OpticalSurfaceType.RefractiveBlock);
            glass.Polygon = Box(0, 0, 8, 1);
            var beam = new EmitterSpec(new Vector2(-1, -.35f), new Vector2(1, .6f), LaserColor.Blue);
            var tracer = new AnalyticalRayTracer2D(new[] {glass});
            var result = tracer.TraceAll(new[] {beam}, new RayTraceSettings());
            Assert.That(result.Segments.Count(s => s.IsTotalInternalReflection), Is.GreaterThanOrEqualTo(2));
            Assert.IsFalse(result.Segments.Last().DidHit);
            Assert.That(Vector2.Distance(result.Segments.Last().Direction,
                new Vector2(1, -.6f).normalized), Is.LessThan(1e-4));
            Assert.AreNotEqual(result.Segments[0].ChainId, result.Segments[1].ChainId);
            Assert.AreNotEqual(result.Segments.Last().ChainId, result.Segments[result.Segments.Count - 2].ChainId);
            var capped = tracer.TraceAll(new[] {beam}, new RayTraceSettings { MaxTotalSegments = 2 });
            Assert.AreEqual(2, capped.Stats.TotalSegments);
            Assert.IsTrue(capped.Stats.SegmentLimitReached);
            var zeroBounce = tracer.TraceAll(new[] {beam}, new RayTraceSettings { MaxBounces = 0 });
            Assert.IsTrue(zeroBounce.Segments.Last().IsTotalInternalReflection);
            Assert.IsTrue(zeroBounce.Stats.BounceLimitReached);
        }

        [Test]
        public void FiltersChangeChainOnlyOnColorChangeAndMergeEmitterColors()
        {
            var f = Wall(1, 1, OpticalSurfaceType.ColorFilter);
            f.SurfaceColor = LaserColor.Yellow;
            var receiver = Wall(2, 2, OpticalSurfaceType.Receiver);
            var tracer = new AnalyticalRayTracer2D(new[] { f, receiver });
            var r = tracer.TraceAll(new[] { Source(), Source(LaserColor.Red), Source(LaserColor.Blue) },
                new RayTraceSettings());
            Assert.AreEqual(5, r.Segments.Count);
            Assert.AreNotEqual(r.Segments[0].ChainId, r.Segments[3].ChainId);
            Assert.AreEqual(r.Segments[1].ChainId, r.Segments[4].ChainId);
            Assert.AreEqual(2, r.HitSummaries[2].HitCount);
            Assert.AreEqual(LaserColor.Yellow, r.HitSummaries[2].CombinedColor);
            Assert.IsFalse(r.Stats.LoopDetected);
        }

        [Test]
        public void ParallelMirrorsCloseOnlyTheirOwnLoop()
        {
            var right = Wall(1, 1, OpticalSurfaceType.PlaneMirror);
            var left = Wall(2, -1, OpticalSurfaceType.PlaneMirror);
            left.ReflectiveNormal = Vector2.right;
            var tracer = new AnalyticalRayTracer2D(new[] { left, right });
            var r = tracer.TraceAll(new[] { Source(), Source() }, new RayTraceSettings());
            Assert.IsTrue(r.Stats.LoopDetected);
            Assert.IsFalse(r.Stats.WasTruncated);
            Assert.AreEqual(6, r.Stats.TotalSegments);
            Assert.AreEqual(2, r.Segments.Select(s => s.ChainId).Distinct().Count());
            Assert.That(r.Segments[2].Energy, Is.EqualTo(.96f).Within(1e-6));
            var limited = tracer.TraceAll(new[] { Source() }, new RayTraceSettings { MaxBounces = 1 });
            Assert.IsTrue(limited.Stats.BounceLimitReached);
            Assert.AreEqual(1, limited.Stats.MaxBounceDepth);
        }

        [Test]
        public void SplitBranchesHaveSeparateParentsChainsAndBudgets()
        {
            var tracer = new AnalyticalRayTracer2D(new[] { Wall(1, 1, OpticalSurfaceType.BeamSplitter) });
            var r = tracer.TraceAll(new[] { Source() }, new RayTraceSettings());
            Assert.AreEqual(3, r.Segments.Count);
            Assert.AreEqual(3, r.Segments.Select(s => s.ChainId).Distinct().Count());
            foreach (var child in r.Segments.Skip(1))
            {
                Assert.AreEqual(0, child.ParentSegmentId);
                Assert.AreEqual(r.Segments[0].EndPoint, child.StartPoint);
                Assert.AreEqual(.55f, child.Energy);
            }
            var capped = tracer.TraceAll(new[] { Source() }, new RayTraceSettings { MaxTotalSegments = 2 });
            Assert.IsTrue(capped.Stats.SegmentLimitReached);
            var report = AnalyticalRayTracer2D.CompareResults(r, capped);
            Assert.AreEqual(1, report.UnmatchedPhysicsSegments);
            Assert.AreEqual(0, report.UnmatchedAnalyticalSegments);
            Assert.AreEqual(1, report.ComparedHitCount);
            var dim = tracer.TraceAll(new[] { Source() }, new RayTraceSettings { MinEnergyThreshold = .6f });
            Assert.AreEqual(1, dim.Segments.Count);
            Assert.AreEqual(2, dim.Stats.EnergyPrunedCount);
        }

        [Test]
        public void DefaultDepthAndSegmentBudgetsCutOffDriftingPaths()
        {
            var right = Wall(1, 1, OpticalSurfaceType.PlaneMirror);
            var left = Wall(2, -1, OpticalSurfaceType.PlaneMirror);
            left.ReflectiveNormal = Vector2.right;
            var tracer = new AnalyticalRayTracer2D(new[] {left, right});
            var source = new EmitterSpec(Vector2.zero, new Vector2(1, .03f), LaserColor.Green);
            var mirrors = tracer.TraceAll(new[] {source}, new RayTraceSettings());
            Assert.AreEqual(20, mirrors.Stats.MaxBounceDepth);
            Assert.IsTrue(mirrors.Stats.BounceLimitReached);
            Assert.IsFalse(mirrors.Stats.LoopDetected);
            left.SurfaceType = right.SurfaceType = OpticalSurfaceType.BeamSplitter;
            var splitters = tracer.TraceAll(new[] {source}, new RayTraceSettings {
                MaxBounces = 100, SplitterEnergyFactor = 1f
            });
            Assert.AreEqual(64, splitters.Stats.TotalSegments);
            Assert.IsTrue(splitters.Stats.SegmentLimitReached);
        }

        [Test]
        public void TintReplacesSpectrumAndReceiverMixesIndependentRays()
        {
            var filter = Wall(1, 1, OpticalSurfaceType.ColorFilter);
            filter.SurfaceColor = LaserColor.Red;
            filter.FilterMode = ColorFilterMode.TintReplace;
            var tracer = new AnalyticalRayTracer2D(new[] {filter, Wall(2, 3, OpticalSurfaceType.Receiver)});
            var r = tracer.TraceAll(new[] { Source(LaserColor.Blue),
                new EmitterSpec(Vector2.right * 2, Vector2.right, LaserColor.Green) }, new RayTraceSettings());
            Assert.AreEqual(2, r.HitSummaries[2].HitCount);
            Assert.AreEqual(LaserColor.Yellow, r.HitSummaries[2].CombinedColor);
        }

        [Test]
        public void ComparisonMeasuresPositionAndAngleAndKeepsOtherEmittersAligned()
        {
            var receiver = Wall(7, 2, OpticalSurfaceType.Receiver);
            var tracer = new AnalyticalRayTracer2D(new[] {receiver});
            var sources = new[] { Source(), Source() };
            var a = tracer.TraceAll(sources, new RayTraceSettings());
            receiver.Polygon = Box(2.25f, -10, .1f, 20);
            sources[0].Direction = Vector2.left;
            sources[1].Direction = new Vector2(1, .1f);
            var b = tracer.TraceAll(sources, new RayTraceSettings());
            var report = AnalyticalRayTracer2D.CompareResults(a, b);
            Assert.AreEqual(1, report.ComparedHitCount);
            Assert.AreEqual(1, report.UnmatchedAnalyticalSegments);
            Assert.AreEqual(1, report.UnmatchedPhysicsSegments);
            Assert.That(report.MeanPositionError, Is.EqualTo(new Vector2(.25f, .225f).magnitude).Within(1e-4));
            Assert.That(report.MeanAngleErrorDeg, Is.EqualTo(Mathf.Atan(.1f) * Mathf.Rad2Deg).Within(1e-4));
            Assert.AreEqual(report.MeanPositionError, report.MaxPositionError);
            Assert.AreEqual(report.MeanAngleErrorDeg, report.MaxAngleErrorDeg);
        }
    }
}
