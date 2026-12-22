// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.IO;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>以关卡 ID 保存进度。临时文件写完后原子替换，保留上一份有效存档用于恢复。</summary>
    public sealed class SaveSystem
    {
        public const int Sanctuary3DCount = 8, FluidCraftCount = 9, KineticCityCount = 9;
        [Serializable] private sealed class Progress
        {
            public int id, stars, badges, bestMoves = -1;
            public int discovered;
            public float shortest, brightest;
            public bool unlocked;
        }
        [Serializable] private sealed class Data
        {
            public int version = 1, resumeLevel = 1;
            public float volume = .65f;
            public bool snapEnabled = true, bgmEnabled = true, telemetryEnabled, demoUnlock;
            public Progress[] levels;
            public Progress[] trials, astral, voyages, lessons;
            public int challengeCode, consecutive, bestStreak, runStars;
            public bool resumeRift, paired;
            public int voyageTrail;
            public Progress[] sanctuary3d, fluidCraft, kineticCity;
            public int shadowTideBestWave, shadowTideBestStars;
        }

        private readonly string path;
        private readonly Data data;
        private bool preserveBackup;
        public event Action SettingsChanged;
        public SaveSystem() : this(Path.Combine(Application.persistentDataPath,"lumina_save.json")) { }
        public SaveSystem(string filePath)
        {
            path=Path.GetFullPath(filePath);
            var primary = Read(path);
            preserveBackup = primary == null;
            data=primary ?? Read(path+".bak") ?? new Data();
            data.levels = Normalize(data.levels, LevelCatalog.Count);
            data.trials = Normalize(data.trials, TrialCatalog.Count);
            data.astral = Normalize(data.astral, AstralModeCatalog.Count);
            data.voyages = Normalize(data.voyages, VoyageCatalog.Count);
            data.lessons = Normalize(data.lessons, TutorialAcademyCatalog.Count);
            data.sanctuary3d = Normalize(data.sanctuary3d, Sanctuary3DCount);
            data.fluidCraft = Normalize(data.fluidCraft, FluidCraftCount);
            data.kineticCity = Normalize(data.kineticCity, KineticCityCount);
            data.shadowTideBestWave = Mathf.Clamp(data.shadowTideBestWave, 0, 100000);
            data.shadowTideBestStars = Mathf.Clamp(data.shadowTideBestStars, 0, 3);
            if (data.challengeCode<1 || data.challengeCode>999999) data.challengeCode=0;
            data.consecutive=data.challengeCode==0 ? 0 : Mathf.Clamp(data.consecutive,0,100000000);
            data.bestStreak=Mathf.Max(data.consecutive,data.bestStreak);
            data.runStars=Mathf.Clamp(data.runStars,data.consecutive,3*data.consecutive);
            data.levels[0].unlocked = true;
            // 一次性合并旧秘境档。保留原布局成绩，关位进度取两套布局并集，绝不重复数星。
            if (!data.paired)
            {
                for (int slot=1; slot<=LevelCatalog.Count; slot++)
                {
                    var r = Rift(slot);
                    if (r.stars==0) continue;
                    Entry(slot).unlocked=true;
                    if (slot<LevelCatalog.Count) Entry(slot+1).unlocked=true;
                }
                while (data.resumeLevel>=1 && data.resumeLevel<LevelCatalog.Count && GetStars(data.resumeLevel)>0)
                    data.resumeLevel++;
                data.resumeRift=data.resumeLevel>=1 && data.resumeLevel<=LevelCatalog.Count &&
                    CampaignLayout.RecommendRift(data.resumeLevel);
                data.paired=true;
            }
            data.volume=Mathf.Clamp01(data.volume);
            data.resumeLevel=Mathf.Clamp(data.resumeLevel,1,LevelCatalog.Count);
        }

        /// <summary>兼容旧存档。试炼、秘境与基础关独立索引，旧版已有的解锁、星级与设置全部保留。</summary>
        private static Progress[] Normalize(Progress[] entries, int count)
        {
            var indexed=new Progress[count];
            if (entries!=null) foreach (var item in entries)
            {
                if (item==null || item.id<1 || item.id>indexed.Length) continue;
                item.stars=Mathf.Clamp(item.stars,0,3);
                item.badges = item.stars == 0 ? 0 : item.badges & 3;
                item.discovered = item.stars == 0 ? 0 : item.discovered & 15;
                item.bestMoves=item.stars==0 ? -1 : Mathf.Max(0,item.bestMoves);
                indexed[item.id-1]=item;
            }
            for (int i=0;i<indexed.Length;i++)
                if (indexed[i]==null) indexed[i]=new Progress {id=i+1};
            return indexed;
        }

        private static Data Read(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                var parsed=JsonUtility.FromJson<Data>(File.ReadAllText(file));
                return parsed!=null && parsed.version==1 && parsed.levels!=null ? parsed : null;
            }
            catch (ArgumentException) { return null; }
            catch (IOException) { return null; }
        }
        private Progress Entry(int id)
        {
            if (id<1 || id>LevelCatalog.Count) throw new ArgumentOutOfRangeException(nameof(id));
            return data.levels[id-1];
        }
        public bool IsUnlocked(int id) => Entry(id).unlocked || data.demoUnlock;
        private Progress Rift(int slot) => data.astral[CampaignLayout.RiftId(slot)-1];
        public int GetStars(int id) => Math.Max(Entry(id).stars,Rift(id).stars);
        public int LayoutStars(int id,bool rift) => (rift ? Rift(id) : Entry(id)).stars;
        public int GetBestMoves(int id)
        {
            int a=Entry(id).bestMoves,b=Rift(id).bestMoves;
            return a<0 || b<0 ? Math.Max(a,b) : Math.Min(a,b);
        }
        public int CampaignBadges(int id) => Entry(id).badges | Rift(id).badges;
        public int LessonStars(int lesson) => data.lessons[lesson-1].stars;
        public int LessonsCompleted => Array.FindAll(data.lessons,x=>x.stars>0).Length;
        public int NextLesson
        {
            get
            {
                int next=Array.FindIndex(data.lessons,x=>x.stars==0);
                return next<0 ? 1 : next+1;
            }
        }

        internal void RecordLesson(int index,int stars,int moves)
        {
            Improve(data.lessons[index-1],stars,moves,0);
            Write();
        }

        public int EndlessCode => data.challengeCode;
        public int EndlessStreak => data.consecutive;
        public int BestStreak => data.bestStreak;
        public int RunStars => data.runStars;

        internal void BeginRun(int code)
        {
            if (code<1 || code>999999) throw new ArgumentOutOfRangeException(nameof(code));
            data.challengeCode=code;
            data.consecutive=data.runStars=0;
            Write();
        }

        /// <summary>同一题重玩只能改进练习表现，不重复结算连胜。新题始终由挑战码与已完成轮数重建。</summary>
        internal void RecordRound(int code,int round,int stars)
        {
            if (data.challengeCode!=code || code==0 || data.consecutive!=round) return;
            data.consecutive++;
            data.bestStreak=Math.Max(data.consecutive,data.bestStreak);
            data.runStars+=Mathf.Clamp(stars,1,3);
            Write();
        }

        public int VoyageStars(int index) => data.voyages[index-1].stars;
        public int Sanctuary3DStars(int stage) => StageStars(data.sanctuary3d, stage);
        public int FluidCraftStars(int stage) => StageStars(data.fluidCraft, stage);
        public int KineticCityStars(int stage) => StageStars(data.kineticCity, stage);
        public int Sanctuary3DClearedCount => ClearedCount(data.sanctuary3d);
        public int FluidCraftClearedCount => ClearedCount(data.fluidCraft);
        public int KineticCityClearedCount => ClearedCount(data.kineticCity);
        public int ShadowTideBestWave => data.shadowTideBestWave;
        public int ShadowTideBestStars => data.shadowTideBestStars;

        private static int StageStars(Progress[] stages, int stage) =>
            stage >= 1 && stage <= stages.Length ? stages[stage - 1].stars : 0;

        private static int ClearedCount(Progress[] stages)
        {
            int count = 0;
            foreach (var stage in stages) if (stage.stars > 0) count++;
            return count;
        }

        public void RecordSanctuary3D(int stage, int stars, int moves = 0) => RecordStage(data.sanctuary3d, stage, stars, moves);
        public void RecordFluidCraft(int stage, int stars, int moves = 0) => RecordStage(data.fluidCraft, stage, stars, moves);
        public void RecordKineticCity(int stage, int stars, int moves = 0) => RecordStage(data.kineticCity, stage, stars, moves);

        /// <summary>沙盒及越界关号不参与结算。合法关位独立保存最佳星级和最小操作量。</summary>
        private void RecordStage(Progress[] stages, int stage, int stars, int moves)
        {
            if (stage < 1 || stage > stages.Length) return;
            Improve(stages[stage - 1], Mathf.Clamp(stars, 1, 3), Mathf.Max(0, moves), 0);
            Write();
        }

        /// <summary>分别保留暗影潮汐的最高波次与最高星级。</summary>
        public void RecordShadowTide(int wave, int stars, int score = 0)
        {
            data.shadowTideBestWave = Math.Max(data.shadowTideBestWave, Mathf.Max(0, wave));
            if (wave > 0 || stars > 0)
                data.shadowTideBestStars = Math.Max(data.shadowTideBestStars, Mathf.Clamp(stars, 0, 3));
            Write();
        }

        /// <summary>每个航段只记录一份星砂，沿用独立关卡的收集位，不占用星徽或复苏计数。</summary>
        public bool HasStardust(int index) => (data.voyages[index-1].discovered & 1) != 0;
        public int StardustCount
        {
            get
            {
                int count = 0;
                for (int i = 1; i <= VoyageCatalog.Count; i++) if (HasStardust(i)) count++;
                return count;
            }
        }
        public int UnlockedTrails => StardustCount / 2;
        public int VoyageTrailStyle => Mathf.Clamp(data.voyageTrail, 0, UnlockedTrails);
        public void EquipTrail(int style)
        {
            if (style < 0 || style > UnlockedTrails || style == data.voyageTrail) return;
            data.voyageTrail = style;
            Write();
        }

        public int VoyageBadges(int index) => data.voyages[index-1].badges;
        public bool VoyageOpen(int index) => index>=1 && index<=VoyageCatalog.Count &&
            (index==1 || VoyageStars(index-1)>0 || data.demoUnlock);
        public bool ResumeRift => ResumeLevel==data.resumeLevel && data.resumeRift;
        public int Discovered(int id) => Entry(id).discovered;
        public float Shortest(int id) => Entry(id).shortest;
        public float Brightest(int id) => Entry(id).brightest;
        public int TrialStars(int index) => data.trials[index - 1].stars;
        public int TrialBadges(int index) => data.trials[index - 1].badges;
        public int AstralBadges(int index) => data.astral[index - 1].badges;
        public int AstralStars(int index) => data.astral[index - 1].stars;
        public int ResumeLevel
        {
            get
            {
                if (IsUnlocked(data.resumeLevel)) return data.resumeLevel;
                for (int i=LevelCatalog.Count;i>1;i--) if (Entry(i).unlocked) return i;
                return 1;
            }
        }
        public bool HasProgress
        {
            get
            {
                for(int id=1; id<=LevelCatalog.Count; id++) if (GetStars(id)>0) return true;
                return data.resumeLevel!=1;
            }
        }
        public float Volume
        {
            get => data.volume;
            set { float v=Mathf.Clamp01(value); if (Mathf.Approximately(v,data.volume)) return; data.volume=v; NotifySettings(); }
        }
        public bool SnapEnabled
        {
            get => data.snapEnabled;
            set { if (value==data.snapEnabled) return; data.snapEnabled=value; NotifySettings(); }
        }
        public bool BgmEnabled
        {
            get => data.bgmEnabled;
            set { if (value==data.bgmEnabled) return; data.bgmEnabled=value; NotifySettings(); }
        }
        public bool TelemetryEnabled
        {
            get => data.telemetryEnabled;
            set { if (value==data.telemetryEnabled) return; data.telemetryEnabled=value; NotifySettings(); }
        }
        public bool DemoUnlock
        {
            get => data.demoUnlock;
            set { if (value==data.demoUnlock) return; data.demoUnlock=value; NotifySettings(); }
        }
        public void Remember(int id,bool rift=false)
        {
            if (!IsUnlocked(id) || (data.resumeLevel==id && data.resumeRift==rift)) return;
            data.resumeLevel=id;
            data.resumeRift=rift;
            Write();
        }
        private static void Improve(Progress entry,int stars,int moves,int badges)
        {
            if (stars<1 || stars>3 || moves<0) throw new ArgumentOutOfRangeException(nameof(stars));
            entry.badges |= badges & 3;
            entry.stars=Math.Max(entry.stars,stars);
            entry.bestMoves=entry.bestMoves<0 ? moves : Math.Min(entry.bestMoves,moves);
        }
        public void RecordTrial(int index,int stars,int moves,int badges)
        {
            Improve(data.trials[index-1],stars,moves,badges);
            Write();
        }
        public void RecordVoyage(int index,int stars,int moves,int badges,bool stardust=false)
        {
            Improve(data.voyages[index-1],stars,moves,badges);
            if (stardust) data.voyages[index-1].discovered |= 1;
            Write();
        }
        public void RecordRift(int slot,int stars,int moves,int badges)
        {
            Improve(Rift(slot),stars,moves,badges);
            AdvanceCampaign(slot);
        }
        public void RecordClear(int id,int stars,int moves,int badges=0,RouteResult? route=null)
        {
            var entry=Entry(id);
            Improve(entry,stars,moves,badges);
            if (route.HasValue)
            {
                var result=route.Value;
                entry.discovered |= result.Bit;
                if (entry.shortest<=0 || result.Length<entry.shortest) entry.shortest=result.Length;
                entry.brightest=Mathf.Max(entry.brightest,result.Energy);
            }
            AdvanceCampaign(id);
        }

        private void AdvanceCampaign(int id)
        {
            if (Entry(id).unlocked && id<LevelCatalog.Count) Entry(id+1).unlocked=true;
            data.resumeLevel=id<LevelCatalog.Count && IsUnlocked(id+1) ? id+1 : id;
            data.resumeRift=CampaignLayout.RecommendRift(data.resumeLevel);
            Write();
        }
        private void NotifySettings() { Write(); SettingsChanged?.Invoke(); }
        private void Write()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(tmp,JsonUtility.ToJson(data,true));
                // 从备份恢复后的第一次写入不能把损坏的主档轮换到唯一的有效备份上。
                if (File.Exists(path)) File.Replace(tmp,path,preserveBackup ? null : path+".bak");
                else File.Move(tmp,path);
                preserveBackup = false;
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
    }
}
