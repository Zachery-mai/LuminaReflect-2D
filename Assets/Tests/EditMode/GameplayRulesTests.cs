// Module 2: 镜面交互与游戏逻辑 (袁张杰) — 约束与结算回归
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    public sealed class GameplayRulesTests
    {
        [Test]
        public void MovementModesRespectWorldSpaceAnchorsAndFiniteRail()
        {
            var c = new OpticConstraints();
            Assert.AreEqual(Vector2.left,c.ClampPosition(Vector2.one,Vector2.left));
            c.MoveMode = MoveConstraintMode.Rail; c.RailStart = Vector2.zero; c.RailEnd = new Vector2(4,4);
            Assert.AreEqual(new Vector2(1,1),c.ClampPosition(new Vector2(2,0),Vector2.zero));
            Assert.AreEqual(c.RailEnd,c.ClampPosition(Vector2.one * 10,Vector2.zero));
            c.RailEnd = c.RailStart;
            Assert.AreEqual(c.RailStart,c.ClampPosition(Vector2.one,Vector2.zero));
            c.MoveMode = MoveConstraintMode.Area; c.AreaMin = Vector2.one; c.AreaMax = -Vector2.one;
            Assert.AreEqual(new Vector2(1,-1),c.ClampPosition(new Vector2(30,-4),Vector2.zero));
        }

        [TestCase(179f,179f), TestCase(-174f,-174f), TestCase(100f,170f), TestCase(-100f,-170f)]
        public void LimitsCrossAngleSeam(float angle,float expected)
        {
            var c = new OpticConstraints { UseAngleLimit = true, MinAngleDeg = 170, MaxAngleDeg = -170 };
            Assert.AreEqual(expected,c.ClampAngle(angle,0));
            c.CanRotate = false; Assert.AreEqual(175f,c.ClampAngle(angle,175));
        }

        [TestCase(4,false,3),TestCase(4,true,2),TestCase(6,false,2),TestCase(7,false,1)]
        public void StarsUseMovesAndHint(int moves,bool hint,int stars) =>
            Assert.AreEqual(stars,LevelRuleEvaluator.StarsFor(moves,4,hint));

        [Test]
        public void ExactColorRejectsImpureWhiteAndAllowsExactMix()
        {
            Assert.IsTrue(LaserColor.White.MatchesRequirement(LaserColor.Red, false));
            Assert.IsFalse(LaserColor.White.MatchesRequirement(LaserColor.Red, true));
            Assert.IsTrue(LaserColor.Red.MatchesRequirement(LaserColor.Red, true));
            Assert.IsFalse(LaserColor.White.MatchesRequirement(LaserColor.Yellow, true));
            Assert.IsTrue((LaserColor.Red | LaserColor.Green).MatchesRequirement(LaserColor.Yellow, true));
            Assert.IsTrue(LaserColor.Red.MatchesRequirement(LaserColor.None, true));
        }

        [Test]
        public void HazardOverloadSuppressesReceiverChargeAndClear()
        {
            var go = new GameObject("Hazard rule check");
            try
            {
                var receiver = go.AddComponent<TargetReceiver>();
                receiver.RequiredColor = LaserColor.Red;
                receiver.ExactColor = true;
                receiver.ChargeDuration = .5f;
                receiver.Advance(LaserColor.White, .6f, false);
                Assert.IsTrue(receiver.IsWrongColorLit);
                Assert.IsFalse(receiver.IsCharged);
                receiver.Advance(LaserColor.Red, .6f, true);
                Assert.IsTrue(receiver.IsBlockedByHazard);
                Assert.AreEqual(0f, receiver.ChargeProgress);
                receiver.Advance(LaserColor.Red, .6f, false);
                Assert.IsTrue(receiver.IsCharged);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void NewAstralOpticsMathAndHighEnergyTargetWorkAccurately()
        {
            // 1. 空间虫洞 2D 仿射变换
            OpticalMath.TransformThroughPortal(new Vector2(0f, 1f), Vector2.up,
                new Vector2(0f, 1f), Vector2.down, Vector2.right,
                new Vector2(4f, 1f), Vector2.right, Vector2.down,
                out Vector2 exitOrigin, out Vector2 exitDir);
            Assert.Less(Vector2.Distance(new Vector2(4f, 1f), exitOrigin), 1e-4f);
            Assert.Less(Vector2.Distance(Vector2.right, exitDir), 1e-4f);

            // 2. 试炼「引力核心」使用 0.60 的引力强度。同一入射轨迹在强场中则会落入视界。
            var bent = OpticalMath.TraceGravityWellRK4(new Vector2(-1.7f, 1.5f), Vector2.right,
                Vector2.zero, .60f, 0.44f, 2.35f, 44, 0.22f, out Vector2 bentDir, out bool swallowedOuter);
            Assert.IsFalse(swallowedOuter);
            Assert.Greater(bent.Count, 5);
            Assert.Less(bentDir.y, -0.15f, "经过黑洞上方的光应向下弯曲");
            OpticalMath.TraceGravityWellRK4(new Vector2(-1.7f, 1.5f), Vector2.right,
                Vector2.zero, 3.2f, 0.44f, 2.35f, 44, 0.22f, out _, out bool swallowedStrong);
            Assert.IsTrue(swallowedStrong, "同一路径的强场应将光捕获");

            OpticalMath.TraceGravityWellRK4(new Vector2(-2.2f, 0.1f), Vector2.right,
                Vector2.zero, 3.2f, 0.44f, 2.35f, 44, 0.22f, out _, out bool swallowedInner);
            Assert.IsTrue(swallowedInner, "直射黑洞中心的激光应落入事件视界被吞噬");

            // 3. 凹面镜连续曲率法线
            Assert.IsTrue(OpticalMath.TryResolveCurvedMirrorNormal(new Vector2(2f, 0.8f), Vector2.right,
                new Vector2(2f, 0f), Vector2.left, 3f, true, out Vector2 cNorm));
            Assert.Less(cNorm.y, -0.1f, "击中凹面镜上半部时法线应向焦点下倾");

            // 4. 高能星靶能量阈值校验
            var go = new GameObject("High energy target");
            try
            {
                var r = go.AddComponent<TargetReceiver>();
                r.RequiredColor = LaserColor.Cyan;
                r.MinRequiredEnergy = 1.25f;
                r.Advance(LaserColor.Cyan, 1.0f, 0.6f, false);
                Assert.IsTrue(r.IsUnderpowered);
                Assert.IsFalse(r.IsCharged);
                r.Advance(LaserColor.Cyan, 1.45f, 0.6f, false);
                Assert.IsFalse(r.IsUnderpowered);
                Assert.IsTrue(r.IsCharged);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
