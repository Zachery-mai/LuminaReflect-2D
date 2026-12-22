// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.IO;
using System.Linq;
using Lumina.LevelsUI;
using NUnit.Framework;

namespace Lumina.Tests.EditMode
{
    /// <summary>旧档迁移、复苏去重和布局索引的长期兼容条件。</summary>
    public sealed class VoyageProgressTests
    {
        /// <summary>旧版三星档不会自动获得星砂。装备、重复通关和复苏各自保存。</summary>
        [Test]
        public void StardustUnlocksOnlyEarnedStyles()
        {
            string root=Path.Combine(Path.GetTempPath(),"lumina-dust-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string path=Path.Combine(root,"save.json");
                File.WriteAllText(path,@"{""version"":1,""levels"":[],""voyages"":[{""id"":1,""stars"":3,""badges"":3}]}");
                var save=new SaveSystem(path);
                Assert.AreEqual(0,save.StardustCount);
                Assert.AreEqual(1,VoyageMapUI.Restored(save));
                save.DemoUnlock=true;
                save.RecordVoyage(1,1,7,0,true);
                save.RecordVoyage(1,2,5,1,true);
                save.EquipTrail(1);
                Assert.AreEqual(0,save.VoyageTrailStyle);
                Assert.AreEqual(1,save.StardustCount);
                save.RecordVoyage(7,3,6,3,true);
                save.EquipTrail(1);
                save.EquipTrail(4);
                save.RecordVoyage(7,1,12,0);
                var loaded=new SaveSystem(path);
                Assert.AreEqual(2,loaded.StardustCount);
                Assert.AreEqual(1,loaded.VoyageTrailStyle);
                Assert.AreEqual(2,VoyageMapUI.Restored(loaded));
                Assert.AreEqual(3,loaded.VoyageStars(1));
                Assert.AreEqual(3,loaded.VoyageBadges(1));
                loaded.EquipTrail(0);
                Assert.AreEqual(0,new SaveSystem(path).VoyageTrailStyle);
            }
            finally { Directory.Delete(root,true); }
        }

        [Test]
        public void LayoutIndicesAreABijection()
        {
            var slots=Enumerable.Range(1,LevelCatalog.Count);
            CollectionAssert.AreEquivalent(slots.ToArray(),slots.Select(CampaignLayout.RiftId).ToArray());
            foreach(int id in slots)
            {
                Assert.AreEqual(200+CampaignLayout.RiftId(id),CampaignLayout.Rift(id).id);
                Assert.IsFalse(CampaignLayout.Rift(id).title.Contains("·"));
            }
        }

        [Test]
        public void UpgradeRemembersBothLayoutsAndCountsOneStarPerSlot()
        {
            var root=Path.Combine(Path.GetTempPath(),"lumina-voyage-test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var file=Path.Combine(root,"save.json");
                File.WriteAllText(file,"{\"version\":1,\"resumeLevel\":1,\"levels\":[{\"id\":1,\"unlocked\":true,\"stars\":2,\"badges\":1,\"bestMoves\":2},{\"id\":2,\"unlocked\":true}],"+
                    "\"astral\":[{\"id\":4,\"stars\":3,\"badges\":2,\"bestMoves\":4},{\"id\":1,\"stars\":1,\"bestMoves\":5}],"+
                    "\"trials\":[{\"id\":2,\"stars\":3}],\"volume\":0.37}");
                var s=new SaveSystem(file);
                Assert.AreEqual(2,s.LayoutStars(1,false));
                Assert.AreEqual(3,s.LayoutStars(1,true));
                Assert.AreEqual(3,s.GetStars(1));
                Assert.AreEqual(3,s.CampaignBadges(1));
                Assert.AreEqual(2,s.GetBestMoves(1));
                Assert.AreEqual(1,s.GetStars(5));
                Assert.IsTrue(s.IsUnlocked(6));
                Assert.IsTrue(s.VoyageOpen(1));
                Assert.IsFalse(s.VoyageOpen(2));
                Assert.AreEqual(3,VoyageMapUI.Restored(s));
                s.DemoUnlock=true;
                Assert.IsTrue(s.VoyageOpen(8));
                Assert.AreEqual(3,VoyageMapUI.Restored(s));
                s.DemoUnlock=false;
                s.RecordVoyage(1,1,12,0);
                s.RecordVoyage(1,3,3,3);
                s.RecordRift(1,3,4,3);
                s.RecordClear(1,3,1,3);
                s.Remember(5,true);
                var saved=new SaveSystem(file);
                Assert.AreEqual(.37f,saved.Volume,.0001f);
                Assert.AreEqual(4,VoyageMapUI.Restored(saved));
                Assert.AreEqual(3,saved.VoyageStars(1));
                Assert.AreEqual(3,saved.VoyageBadges(1));
                Assert.IsTrue(saved.VoyageOpen(2));
                Assert.IsFalse(saved.VoyageOpen(3));
                Assert.AreEqual(5,saved.ResumeLevel);
                Assert.IsTrue(saved.ResumeRift);
            }
            finally { Directory.Delete(root,true); }
        }
    }
}
