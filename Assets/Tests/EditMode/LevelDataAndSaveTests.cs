// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.IO;
using System.Linq;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    public sealed class LevelDataAndSaveTests
    {
        [TestCase(1),TestCase(2),TestCase(3),TestCase(4),TestCase(5),TestCase(6)]
        [TestCase(7),TestCase(8),TestCase(9),TestCase(10),TestCase(11),TestCase(12)]
        public void AuthoredSolutionsRespectLimitsAndFaceEachIncidentRay(int id)
        {
            var data=LevelCatalog.Read(id);
            Assert.AreEqual(new[]{"入门篇","光学篇","机关篇","大师篇"}[(id-1)/3],data.chapter);
            Assert.IsTrue(data.optics.Any(o=>o.interactive));
            foreach (var o in data.optics.Where(o=>o.type=="PlaneMirror" || o.type=="BeamSplitter"))
            {
                Vector2 d=o.referenceIn,outgoing=o.referenceOut;
                string at="L"+id+" 镜 "+o.id;
                Assert.That(d.magnitude,Is.EqualTo(1f).Within(.00001f),at);
                Assert.That(outgoing.magnitude,Is.EqualTo(1f).Within(.00001f),at);
                Vector2 n=Quaternion.Euler(0,0,o.solutionAngleDeg)*Vector2.up;
                Assert.That(Vector2.Dot(n,d),Is.LessThan(0f),at);
                Assert.That(Vector2.Distance(n,(outgoing-d).normalized),Is.LessThan(.00001f),at);
                Assert.That(Vector2.Distance(d-2*Vector2.Dot(d,n)*n,outgoing),Is.LessThan(.00001f),at);
            }
        }

        [Test]
        public void PracticeDefaultsDoNotChangePreexistingRewards()
        {
            string dir=Path.Combine(Path.GetTempPath(),"lumina-practice-"+Guid.NewGuid().ToString("N"));
            string file=Path.Combine(dir,"lumina_save.json");
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(file,"{\"version\":1,\"paired\":true,\"resumeLevel\":2,"+
                    "\"levels\":[{\"id\":1,\"stars\":3,\"bestMoves\":1},{\"id\":2,\"unlocked\":true}],"+
                    "\"trials\":[{\"id\":1,\"stars\":2,\"badges\":1}],"+
                    "\"voyages\":[{\"id\":1,\"stars\":3,\"discovered\":1}]}");
                var old=new SaveSystem(file);
                Assert.AreEqual(0,old.LessonsCompleted);
                Assert.AreEqual(0,old.EndlessCode);
                Assert.AreEqual(1,old.NextLesson);
                old.Volume=.35f;
                var current=new SaveSystem(file);
                Assert.AreEqual(3,current.GetStars(1));
                Assert.AreEqual(2,current.ResumeLevel);
                Assert.AreEqual(1,current.TrialBadges(1));
                Assert.AreEqual(2,current.TrialStars(1));
                Assert.AreEqual(3,current.VoyageStars(1));
                Assert.IsTrue(current.HasStardust(1));
                Assert.AreEqual(0,current.BestStreak);
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
        }

        [Test]
        public void BestStarsMovesSettingsResumeAndRecoverySurviveRestart()
        {
            string dir=Path.Combine(Path.GetTempPath(),"lumina-save-test-"+Guid.NewGuid().ToString("N"));
            string file=Path.Combine(dir,"lumina_save.json");
            try
            {
                var s=new SaveSystem(file);
                Assert.IsTrue(s.IsUnlocked(1)); Assert.IsFalse(s.IsUnlocked(2));
                s.RecordClear(1,2,5); s.RecordClear(1,3,7); s.RecordClear(1,1,2);
                Assert.AreEqual(2,s.ResumeLevel);
                s.Volume=.26f; s.SnapEnabled=false; s.TelemetryEnabled=true; s.DemoUnlock=true;
                s.Remember(12);
                Assert.IsTrue(s.IsUnlocked(12));
                var loaded=new SaveSystem(file);
                Assert.AreEqual(12,loaded.ResumeLevel);
                Assert.AreEqual(3,loaded.GetStars(1)); Assert.AreEqual(2,loaded.GetBestMoves(1));
                Assert.AreEqual(.26f,loaded.Volume); Assert.IsFalse(loaded.SnapEnabled); Assert.IsTrue(loaded.TelemetryEnabled);
                loaded.DemoUnlock=false;
                Assert.IsFalse(loaded.IsUnlocked(12)); Assert.IsTrue(loaded.IsUnlocked(2)); Assert.AreEqual(2,loaded.ResumeLevel);
                File.WriteAllText(file,"{incomplete");
                var recovered=new SaveSystem(file);
                Assert.AreEqual(3,recovered.GetStars(1)); Assert.AreEqual(2,recovered.GetBestMoves(1));
                // 再次写入后仍须有有效备份，才能抵御第二次主档损坏。
                recovered.Volume=.78f;
                File.WriteAllText(file,"{incomplete");
                var recoveredAgain=new SaveSystem(file);
                Assert.AreEqual(3,recoveredAgain.GetStars(1)); Assert.AreEqual(2,recoveredAgain.GetBestMoves(1));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
        }
    }
}
