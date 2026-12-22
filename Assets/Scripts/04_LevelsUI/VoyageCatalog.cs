// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;

namespace Lumina.LevelsUI
{
    /// <summary>右侧操作面板和关卡控制器共享的交互契约。每次重新开始都释放上一局的临时状态。</summary>
    public interface IVoyage : IDisposable, IOpticalMission
    {
        VoyageHunt Hunt { get; }
        void Act(int action);
        string Status { get; }
        string Primary { get; }
        string Secondary { get; }
        string Advice { get; }
    }

    /// <summary>远征中可选择的额外操作。技能与当前航段同生共灭。</summary>
    public interface IVoyageSkill
    {
        string SkillLabel { get; }
        string SkillHelp { get; }
        bool SkillReady { get; }
        void UseSkill();
    }

    /// <summary>在同一帧的真实光路上结算主线与可选支线，星砂永远不参与通关判定。</summary>
    public abstract class VoyageMission : IVoyage
    {
        public VoyageHunt Hunt { get; internal set; }
        public abstract void Act(int action);
        public abstract string Status { get; }
        public abstract string Primary { get; }
        public abstract string Secondary { get; }
        public abstract string Advice { get; }
        public abstract void Before(float dt);
        protected abstract bool AdvanceMission(RayTraceResult trace, float dt);
        protected abstract void Release();

        public bool Advance(RayTraceResult trace, float dt)
        {
            bool ready = AdvanceMission(trace, dt);
            if (trace != null && dt > 0) Hunt?.Tick(this, trace, dt);
            return ready;
        }

        public void Dispose()
        {
            Hunt?.Dispose();
            Release();
        }
    }

    /// <summary>八段星穹远征共享光学台与胜利判定。另行检查探索、回响、飞行或战斗的实际完成状态。</summary>
    public static class VoyageCatalog
    {
        public const int Count = 8;
        public static LevelData Read(int index)
        {
            if (index<1 || index>Count) throw new ArgumentOutOfRangeException(nameof(index));
            var level = index<=2 ? VoyageSurvey.Read(index) : index<=6 ? VoyageEcho.Read(index) : VoyageClimax.Read(index);
            level.obstacles ??= Array.Empty<ObstacleData>();
            level.gates ??= Array.Empty<GateData>();
            level.switches ??= Array.Empty<SwitchData>();
            level.hazards ??= Array.Empty<HazardData>();
            return level;
        }

        internal static IVoyage Start(int index, LaserSimulationManager sim, int trail)
        {
            VoyageMission mission = index <= 2 ? new VoyageSurvey(index, sim) :
                index <= 6 ? new VoyageEcho(index, sim) : new VoyageClimax(index, sim);
            mission.Hunt = new VoyageHunt(index, sim, trail);
            return mission;
        }
    }

    /// <summary>一个基础关位承载两套布局。秘境原编号只用于读取旧档与原始几何，主线推荐交替引入新机制。</summary>
    public static class CampaignLayout
    {
        private static readonly int[] RiftIndices = { 4, 2, 7, 5, 1, 9, 6, 8, 3, 10, 11, 12 };
        public static int RiftId(int slot) => RiftIndices[slot-1];
        public static bool RecommendRift(int slot) => slot==5 || slot==7 || slot==9 || slot==12;
        public static LevelData Rift(int slot)
        {
            var level=AstralModeCatalog.Read(RiftId(slot));
            level.title=level.title.Substring(level.title.IndexOf('·')+1).Trim();
            return level;
        }
    }
}
