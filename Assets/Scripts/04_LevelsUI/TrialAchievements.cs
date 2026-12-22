// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>星图、关卡与结算共用的挑战条件。每关两枚独立星徽，可分多次集齐。</summary>
    public static partial class TrialCatalog
    {
        private static readonly ChallengeRule[] Rules = { ChallengeRule.Energy, ChallengeRule.Coupled,
            ChallengeRule.Latch, ChallengeRule.Blind, ChallengeRule.Synchronize, ChallengeRule.Core };
        public static ChallengeRule Rule(int index) => Rules[index - 1];
        private const float MedalEnergy = .90f;
        private const float MedalDifference = .10f;

        private static readonly string[,] Titles = {
            { "光路大师", "精密控制" },
            { "高能星辉", "镜廊拾光" },
            { "心有灵犀", "精密齿轮" },
            { "独立破译", "开锁巧手" },
            { "一发入魂", "暗夜领航" },
            { "分秒不差", "独立校准" },
            { "星穹领航", "星核宗师" }
        };
        public static string BadgeName(int index,int slot) => Titles[index,slot];

        public static string BadgeRule(int index,int slot)
        {
            switch (index)
            {
                case 1: return slot == 0 ? "入靶能量 ≥ 90%" : "光束反射至少 4 次后命中";
                case 4: return slot == 0 ? "仅发射一次就通关" : "不使用提示通关";
                case 5: return slot == 0 ? "光程差 ≤ 0.10" : "不使用提示通关";
                case 6: return slot == 0 ? "四阶段均未使用提示" : "四阶段合计不超过 18 步";
                default: return slot == 0 ? "不使用提示通关" : "不超过参考步数";
            }
        }

        /// <summary>只取真正到达接收器的光段，忽略未命中支路的反射统计。</summary>
        internal static int Awards(int index, LaserSimulationManager sim, LevelClearStats stats, int par)
        {
            int Pair(bool first, bool second) => (first ? 1 : 0) | (second ? 2 : 0);
            switch (index)
            {
                case 1:
                    int bounces = 0;
                    var star = sim.Receivers[0];
                    foreach (var segment in sim.LastResult.Segments)
                        if (segment.DidHit && segment.HitSurfaceId == star.Surface.SurfaceId)
                            bounces = Mathf.Max(bounces,segment.BounceIndex);
                    return Pair(star.LastHitEnergy >= MedalEnergy,bounces >= 4);
                case 4: return Pair(sim.Challenge.Shots == 1,!stats.UsedHint);
                case 5: return Pair(sim.Challenge.BothHit && sim.Challenge.Difference <= MedalDifference,!stats.UsedHint);
                default: return Pair(!stats.UsedHint,stats.Moves <= par);
            }
        }
    }
}
