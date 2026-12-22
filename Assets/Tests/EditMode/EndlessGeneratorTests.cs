// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections.Generic;
using Lumina.Editor;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    /// <summary>用正式光线追踪、开关和充能规则，逐条验证无尽挑战的种子、轮换与可解性。</summary>
    public sealed class EndlessGeneratorTests
    {
        [TestCase(0)]
        [TestCase(20261218)]
        [TestCase(-117)]
        [TestCase(4321)]
        [TestCase(int.MaxValue)]
        [TestCase(int.MinValue)]
        public void AllRoundsAndAlternateRoutesAreStableAndSolvable(int seed)
        {
            string previous=null;
            foreach (int cycle in new[]{0,1,2,3,1234567})
            {
                var families=new HashSet<string>();
                int alternatives=0;
                for (int i=0;i<EndlessLevelGenerator.CycleSize;i++)
                {
                    int round=cycle*EndlessLevelGenerator.CycleSize+i;
                    var data=EndlessLevelGenerator.Generate(round,seed);
                    string label=$"种子 {seed}，第 {round+1} 轮，{data.title}";
                    Assert.AreEqual(300+round,data.id,label);
                    Assert.AreEqual(JsonUtility.ToJson(data),JsonUtility.ToJson(EndlessLevelGenerator.Generate(round,seed)),label);
                    Assert.AreNotEqual(previous,data.title,label);
                    Assert.IsTrue(families.Add(data.title),label);
                    previous=data.title;
                    int count=data.routes.Length;
                    if (count>1) alternatives++;
                    for (int route=0;route<Mathf.Max(1,count);route++)
                    {
                        var report=LevelSolvabilityValidator.Evaluate(data,route);
                        string detail=label+"，路线 "+(route+1);
                        Assert.IsFalse(report.Initial.EverCleared,detail);
                        Assert.IsFalse(report.Initial.AnyHazardTriggered,detail);
                        Assert.IsTrue(report.Passed,detail);
                        Assert.IsFalse(report.Solution.Trace.Stats.WasTruncated,detail);
                        if (count>0) Assert.AreEqual(route,RouteResult.Measure(data,report.Solution.Trace).Index,detail);
                        int moves=0;
                        foreach (var optic in data.optics)
                        {
                            var pose=new OpticPose(optic.solutionPos,optic.solutionAngleDeg);
                            if (count>0) pose=data.routes[route].Pose(optic.id,pose);
                            if (Vector2.Distance(optic.initialPos,pose.Position)>.001f) moves++;
                            if (Mathf.Abs(Mathf.DeltaAngle(optic.initialAngleDeg,pose.AngleDeg))>.01f) moves++;
                        }
                        Assert.AreEqual(data.parMoves,moves,detail);
                    }
                }
                Assert.AreEqual(2,alternatives);
            }
        }
    }
}
