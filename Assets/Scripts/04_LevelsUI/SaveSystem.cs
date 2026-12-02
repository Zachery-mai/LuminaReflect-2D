// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.IO;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>以关卡 ID 保存进度。临时文件写完后原子替换，保留上一份有效存档用于恢复。</summary>
    public sealed class SaveSystem
    {
        [Serializable] private sealed class Progress
        {
            public int id, stars, bestMoves = -1;
            public bool unlocked;
        }
        [Serializable] private sealed class Data
        {
            public int version = 1, resumeLevel = 1;
            public float volume = .65f;
            public bool snapEnabled = true, bgmEnabled = true, telemetryEnabled, demoUnlock;
            public Progress[] levels;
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
            var indexed=new Progress[LevelCatalog.Count];
            if (data.levels!=null) foreach (var item in data.levels)
            {
                if (item==null || item.id<1 || item.id>indexed.Length) continue;
                item.stars=Mathf.Clamp(item.stars,0,3);
                item.bestMoves=item.stars==0 ? -1 : Mathf.Max(0,item.bestMoves);
                indexed[item.id-1]=item;
            }
            for (int i=0;i<indexed.Length;i++)
                if (indexed[i]==null) indexed[i]=new Progress {id=i+1};
            indexed[0].unlocked=true;
            data.levels=indexed;
            data.volume=Mathf.Clamp01(data.volume);
            data.resumeLevel=Mathf.Clamp(data.resumeLevel,1,LevelCatalog.Count);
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
        public int GetStars(int id) => Entry(id).stars;
        public int GetBestMoves(int id) => Entry(id).bestMoves;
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
                foreach (var level in data.levels) if (level.stars>0) return true;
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
        public void Remember(int id)
        {
            if (!IsUnlocked(id) || data.resumeLevel==id) return;
            data.resumeLevel=id;
            Write();
        }
        public void RecordClear(int id,int stars,int moves)
        {
            if (stars<1 || stars>3 || moves<0) throw new ArgumentOutOfRangeException(nameof(stars));
            var entry=Entry(id);
            entry.stars=Math.Max(entry.stars,stars);
            entry.bestMoves=entry.bestMoves<0 ? moves : Math.Min(entry.bestMoves,moves);
            if (entry.unlocked && id<LevelCatalog.Count) Entry(id+1).unlocked=true;
            data.resumeLevel=id<LevelCatalog.Count && IsUnlocked(id+1) ? id+1 : id;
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
