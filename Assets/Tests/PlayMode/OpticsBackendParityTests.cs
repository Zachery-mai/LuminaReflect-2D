// Module 1: 激光路径计算与反射算法 (陈嘉一) — 双引擎对照测试
using System.Collections.Generic;
using System.Linq;
using Lumina.OpticsCore;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.PlayMode
{
    /// <summary>用真实 Collider2D 与解析边集合跟踪相同的光学装置。</summary>
    public sealed class OpticsBackendParityTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();

        private TraceTestSurface Place(int id, OpticalSurfaceType type, Vector2 center,
            float width, float height, float degrees = 0f, Vector2[] vertices = null)
        {
            var go = new GameObject(type.ToString());
            objects.Add(go);
            go.transform.SetPositionAndRotation(center, Quaternion.Euler(0, 0, degrees));
            Vector2 h = new Vector2(width, height) / 2f;
            go.AddComponent<PolygonCollider2D>().points = vertices ?? new[] {
                -h, new Vector2(h.x, -h.y), h, new Vector2(-h.x, h.y)
            };
            TraceTestSurface surface = go.AddComponent<TraceTestSurface>();
            surface.SurfaceId = id;
            surface.SurfaceType = type;
            return surface;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in objects) Object.DestroyImmediate(go);
            objects.Clear();
        }

        private static RayTraceResult TraceBoth(params EmitterSpec[] emitters)
        {
            var settings = new RayTraceSettings();
            var a = new LaserPathCalculator().TraceAll(emitters, settings);
            var b = new AnalyticalRayTracer2D().TraceAll(emitters, settings);
            var report = AnalyticalRayTracer2D.CompareResults(a, b);
            Assert.IsTrue(report.TopologyMatches);
            Assert.That(report.ComparedHitCount, Is.GreaterThan(0));
            Assert.That(report.MaxPositionError, Is.LessThan(.02f));
            Assert.That(report.MaxAngleErrorDeg, Is.LessThan(.02f));
            return a;
        }

        [Test]
        public void MirrorFrontReflectsAndBackAbsorbs()
        {
            Place(1, OpticalSurfaceType.PlaneMirror, Vector2.zero, .1f, 3, -45);
            Place(2, OpticalSurfaceType.Receiver, new Vector2(0, 3), 1, .2f);
            var r = TraceBoth(new EmitterSpec(Vector2.left * 3, Vector2.right, LaserColor.Red),
                              new EmitterSpec(Vector2.right * 3, Vector2.left, LaserColor.Blue));
            Assert.AreEqual(OpticalSurfaceType.Absorber, r.Segments[1].HitSurfaceType);
            Assert.AreEqual(LaserColor.Red, r.HitSummaries[2].CombinedColor);
            Assert.AreEqual(r.Segments[0].ChainId, r.Segments[2].ChainId);
        }

        [Test]
        public void SplitterAndThickFilterTransmitOnceAndSwitchCanPassLight()
        {
            Place(1, OpticalSurfaceType.BeamSplitter, Vector2.zero, .4f, 3f, -45f);
            Place(2, OpticalSurfaceType.OpticalSwitch, new Vector2(0, 2), 1, .2f).BlocksLaserOnHit = false;
            Place(3, OpticalSurfaceType.Absorber, new Vector2(0, 3), 1, .2f);
            Place(4, OpticalSurfaceType.ColorFilter, Vector2.right, .4f, 1).SurfaceColor = LaserColor.Red;
            Place(5, OpticalSurfaceType.Receiver, Vector2.right * 2, .1f, 1);
            var r = TraceBoth(new EmitterSpec(Vector2.left * 3, Vector2.right, LaserColor.White));
            Assert.AreEqual(5, r.Segments.Count);
            Assert.AreEqual(LaserColor.White, r.HitSummaries[3].CombinedColor);
            Assert.AreEqual(LaserColor.Red, r.HitSummaries[5].CombinedColor);
        }

        [Test]
        public void TriangularPrismProducesInternalReflectionAndExit()
        {
            Place(1, OpticalSurfaceType.RefractiveBlock, Vector2.zero, 0, 0, 0,
                new[] { Vector2.zero, Vector2.right * 3, Vector2.up * 3 });
            Place(2, OpticalSurfaceType.Receiver, new Vector2(2, -2), .5f, .1f);
            var r = TraceBoth(new EmitterSpec(new Vector2(-2, 1), Vector2.right, LaserColor.Cyan));
            Assert.AreEqual(1, r.Segments.Count(s => s.IsTotalInternalReflection));
            Assert.AreEqual(2, r.Segments.Count(s => s.IsInternalRefraction));
            Assert.AreEqual(LaserColor.Cyan, r.HitSummaries[2].CombinedColor);
        }
    }
}
