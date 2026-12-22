// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using System.IO;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>备用光路相对于第一条参考解改变的交互元件，坐标与角度均为绝对值。</summary>
    [Serializable]
    public sealed class RoutePose
    {
        public int id;
        public Vector2 position;
        public float angleDeg;
    }

    /// <summary>一条可探索光路。via 为命中目标或有效机关的父链上应经过的元件组合。</summary>
    [Serializable]
    public sealed class CampaignRoute
    {
        public string name, clue;
        public int[] via;
        public RoutePose[] overrides;

        public OpticPose Pose(int opticId, OpticPose primary)
        {
            foreach (var p in overrides)
                if (p.id == opticId) return new OpticPose(p.position,p.angleDeg);
            return primary;
        }

        /// <summary>检查所有备选姿态使用同一套元件、轨道与限角。提示不允许改动固定元件。</summary>
        internal static void Validate(LevelData level)
        {
            var routes = level.routes;
            if (routes == null || routes.Length == 0) return;
            void Check(bool ok, string message)
            {
                if (!ok) throw new InvalidDataException($"关卡 {level.id} 光路配置错误，{message}");
            }
            Check(routes.Length >= 2 && routes.Length <= 4, "需配置两至四条光路");
            var names = new HashSet<string>();
            var optics = new Dictionary<int,OpticData>();
            foreach (var o in level.optics) optics[o.id] = o;
            for (int i = 0; i < routes.Length; i++)
            {
                var r = routes[i];
                Check(r != null && !string.IsNullOrWhiteSpace(r.name) && names.Add(r.name)
                    && !string.IsNullOrWhiteSpace(r.clue), "路线名称为空、名称重复或缺少线索");
                Check(r.via != null && r.via.Length > 0, r.name + " 缺少识别元件");
                var ids = new HashSet<int>();
                foreach (int id in r.via)
                    Check(ids.Add(id) && (optics.ContainsKey(id) || Array.Exists(level.switches,s=>s.id==id)),
                        r.name + " 的识别元件重复或不存在，编号为 " + id);
                for (int j = 0; j < i; j++)
                    Check(!ids.SetEquals(routes[j].via), r.name + " 识别条件重复");
                Check(r.overrides != null && (r.overrides.Length == 0) == (i == 0),
                    r.name + " 的调整列表有误，只有第一条路线可以不调整元件");
                ids.Clear();
                bool different = false;
                foreach (var p in r.overrides)
                {
                    Check(p != null && ids.Add(p.id) && optics.ContainsKey(p.id) && optics[p.id].interactive,
                        r.name + " 的调整列表包含不存在的元件、重复编号或固定元件");
                    var o = optics[p.id];
                    var limits = o.constraints.ToConstraints();
                    Check(Vector2.Distance(p.position,limits.ClampPosition(p.position,o.initialPos)) < .001f &&
                          Mathf.Abs(Mathf.DeltaAngle(p.angleDeg,limits.ClampAngle(p.angleDeg,o.initialAngleDeg))) < .01f,
                          $"{r.name} 元件 #{o.id} 超出移动或转角约束");
                    different |= !new OpticPose(p.position,p.angleDeg).Near(new OpticPose(o.solutionPos,o.solutionAngleDeg));
                }
                Check(i == 0 || different, r.name + " 与第一条路线的解法相同");
            }
        }

        public static int CountFound(int mask)
        {
            int count = 0;
            for (int i = 0; i < 4; i++) count += (mask >> i) & 1;
            return count;
        }
    }

    /// <summary>从实际光段树提取路线和成绩，同一段公共光程只计一次，未命中任何任务目标的光束不计。</summary>
    public readonly struct RouteResult
    {
        public readonly int Index;
        public readonly float Length, Energy;
        public int Bit => Index < 0 ? 0 : 1 << Index;

        private RouteResult(int index, float length, float energy)
        {
            Index = index;
            Length = length;
            Energy = energy;
        }

        /// <summary>从接收器或颜色匹配的开关逆向寻找祖先。仅当特征组合能唯一识别路线时授予对应探索进度。</summary>
        public static RouteResult Measure(LevelData level, RayTraceResult trace)
        {
            var used = new HashSet<int>();
            var visited = new bool[trace.Segments.Count];
            float length = 0, energy = 0;
            foreach (var end in trace.Segments)
            {
                if (!end.DidHit) continue;
                if (end.HitSurfaceType == OpticalSurfaceType.Receiver) energy += end.Energy;
                else if (end.HitSurfaceType == OpticalSurfaceType.OpticalSwitch)
                {
                    var sw = Array.Find(level.switches,s=>s.id == end.HitSurfaceId);
                    if (sw == null || !end.Color.MatchesRequirement(LevelCatalog.ColorOf(sw.requiredColor,LaserColor.None))) continue;
                }
                else continue;

                for (int i = end.SegmentId; i >= 0 && !visited[i];)
                {
                    visited[i] = true;
                    var s = trace.Segments[i];
                    used.Add(s.HitSurfaceId);
                    length += Vector2.Distance(s.StartPoint, s.EndPoint);
                    i = s.ParentSegmentId;
                }
            }
            int index = -1;
            for (int i = 0; i < level.routes.Length; i++)
            {
                if (!used.IsSupersetOf(level.routes[i].via)) continue;
                if (index >= 0) return new RouteResult(-1,length,energy);
                index = i;
            }
            return new RouteResult(index,length,energy);
        }
    }
}
