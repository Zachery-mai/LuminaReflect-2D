// Module 2: 镜面交互与游戏逻辑 (袁张杰) — 约束与结算回归
using Lumina.GameplayLogic;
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
    }
}
