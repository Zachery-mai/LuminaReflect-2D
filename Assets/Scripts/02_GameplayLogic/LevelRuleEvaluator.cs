// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>通关一刻的统计快照，供存档和结算界面使用。</summary>
    public struct LevelClearStats
    {
        public int Moves, Stars, MaxBounceDepth, ReflectionCount;
        public bool UsedHint;
        public float ElapsedSeconds;
    }

    /// <summary>只有至少一个必需目标且全部同时充满时才结算；每次重置后只发出一次通关事件。</summary>
    [DisallowMultipleComponent]
    public sealed class LevelRuleEvaluator : MonoBehaviour
    {
        [Min(0)] public int ParMoves = 3;
        public bool UsedHint { get; private set; }
        public LevelClearStats? LastClear { get; private set; }
        public bool IsCleared => LastClear.HasValue;
        public float ElapsedSeconds { get; private set; }
        public event Action<LevelClearStats> OnLevelCleared;
        public void MarkHintUsed() => UsedHint = true;
        public void ResetState() { LastClear = null; UsedHint = false; ElapsedSeconds = 0f; }
        public static int StarsFor(int moves,int par,bool usedHint) =>
            moves <= par && !usedHint ? 3 : moves <= par * 1.5f ? 2 : 1;

        internal void Advance(IReadOnlyList<TargetReceiver> targets,int moves,int depth,int reflections,float dt,bool hazardTriggered=false)
        {
            if (IsCleared) return;
            ElapsedSeconds += Mathf.Max(0f,dt);
            if (hazardTriggered) return;
            bool any = false;
            foreach (var target in targets)
            {
                if (!target.RequiredForClear) continue;
                any = true;
                if (!target.IsCharged) return;
            }
            if (!any) return;
            var stats = new LevelClearStats { Moves = moves, Stars = StarsFor(moves,ParMoves,UsedHint),
                UsedHint = UsedHint, MaxBounceDepth = depth, ReflectionCount = reflections, ElapsedSeconds = ElapsedSeconds };
            LastClear = stats;
            OnLevelCleared?.Invoke(stats);
        }
    }
}
