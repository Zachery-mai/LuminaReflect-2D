// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using System.IO;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>关卡文件使用世界坐标、整盒尺寸和绕 Z 轴的角度；枚举以可读名称保存。</summary>
    [Serializable]
    public sealed class LevelData
    {
        public int id, parMoves;
        public string title, chapter, tutorial;
        public EmitterData[] emitters;
        public OpticData[] optics;
        public ObstacleData[] obstacles;
        public SwitchData[] switches;
        public GateData[] gates;
        public HazardData[] hazards;
        public ReceiverData[] receivers;
        public CampaignRoute[] routes;
    }

    [Serializable] public sealed class EmitterData
    {
        public int id;
        public Vector2 position, direction;
        public string color;
        public float energy = 1f;
    }

    [Serializable] public sealed class MovementData
    {
        public string moveMode = "Locked";
        public Vector2 railStart, railEnd, areaMin, areaMax;
        public bool canRotate, useAngleLimit;
        public float minAngleDeg, maxAngleDeg;
        public OpticConstraints ToConstraints() => new OpticConstraints {
            MoveMode=LevelCatalog.Named<MoveConstraintMode>(moveMode), CanRotate=canRotate,
            UseAngleLimit=useAngleLimit, MinAngleDeg=minAngleDeg, MaxAngleDeg=maxAngleDeg,
            RailStart=railStart, RailEnd=railEnd, AreaMin=areaMin, AreaMax=areaMax
        };
    }

    [Serializable] public sealed class OpticData
    {
        public int id;
        public string type, color;
        public bool interactive;
        public bool fromInventory;
        public Vector2 size, initialPos, solutionPos;
        public Vector2[] polygon;
        public float initialAngleDeg, solutionAngleDeg, refractiveIndex = 1.5f;
        public float reflectivity = RayTraceSettings.DefaultReflectivity;
        public bool isDispersive;
        public float dispersionStrength = 0.09f;
        public int linkId = 1;
        public float gravityStrength = 2.6f, eventHorizonRadius = 0.42f, influenceRadius = 2.15f;
        public float curvatureRadius = 2.4f;
        public bool isConcave = true;
        public float amplificationFactor = 1.65f;
        public MovementData constraints;
        // 设计光线：实际入射方向与反射支方向。供每面镜的镀膜法线独立验算。
        public Vector2 referenceIn, referenceOut;
    }

    [Serializable] public class ObstacleData
    {
        public int id;
        public Vector2 position, size;
        public float angleDeg;
    }
    [Serializable] public sealed class SwitchData : ObstacleData
    {
        public string requiredColor, mode;
        public bool blocksLaser = true;
        public float releaseDelay = .15f;
    }
    [Serializable] public sealed class GateData : ObstacleData
    {
        public Vector2 openPosition;
        public int[] switchIds;
        public string logic;
        public float speed = 3f;
    }
    [Serializable] public sealed class HazardData : ObstacleData
    {
        public bool blocksLaser = true;
    }
    [Serializable] public sealed class ReceiverData : ObstacleData
    {
        public string requiredColor;
        public bool exactColor;
        public float minRequiredEnergy;
        public bool blocksLaser = true;
        public float chargeDuration = .55f;
    }

    /// <summary>读取 Resources 中的独立关卡，先检查数据完整性和机关引用，再允许切换场景内容。</summary>
    public static class LevelCatalog
    {
        public const int Count = 12;
        public static LevelData Read(int id)
        {
            if (id<1 || id>Count) throw new ArgumentOutOfRangeException(nameof(id));
            string path="Levels/Level_"+id.ToString("00",System.Globalization.CultureInfo.InvariantCulture);
            var file=Resources.Load<TextAsset>(path);
            if (!file) throw new FileNotFoundException("找不到关卡 "+path);
            return Parse(id,file.text);
        }

        /// <summary>与资源加载共用同一反序列化和业务校验，编辑器可校验待导入的关卡文本。</summary>
        public static LevelData Parse(int id, string json)
        {
            if (id<1 || id>Count) throw new ArgumentOutOfRangeException(nameof(id));
            var data=JsonUtility.FromJson<LevelData>(json);
            if (data==null || data.id!=id) throw new InvalidDataException("关卡编号与文件名不符，预期 "+id);
            Validate(data);
            return data;
        }

        internal static T Named<T>(string value) where T : struct, Enum
        {
            if (!Enum.TryParse(value,true,out T result) || !Enum.IsDefined(typeof(T),result))
                throw new InvalidDataException("无效的 "+typeof(T).Name+"："+value);
            return result;
        }
        internal static LaserColor ColorOf(string value,LaserColor fallback) =>
            string.IsNullOrEmpty(value) ? fallback : Named<LaserColor>(value);

        internal static void Validate(LevelData d)
        {
            void Demand(bool valid,string message)
            { if (!valid) throw new InvalidDataException("关卡 "+d.id+"："+message); }
            var identifiers=new HashSet<int>();
            void Register(int id) => Demand(id>0 && identifiers.Add(id),"元件 ID 无效或重复 "+id);
            void Body(ObstacleData item)
            {
                Demand(item!=null,"缺少元件"); Register(item.id);
                Demand(item.size.x>0 && item.size.y>0,"元件尺寸无效 "+item.id);
            }

            Demand(!string.IsNullOrWhiteSpace(d.title) && !string.IsNullOrWhiteSpace(d.chapter) && d.parMoves>0,"缺少关卡元信息");
            Demand(d.emitters!=null && d.emitters.Length>0 && d.receivers!=null && d.receivers.Length>0,"缺少发射器或接收器");
            d.optics=d.optics??Array.Empty<OpticData>();
            d.obstacles=d.obstacles??Array.Empty<ObstacleData>();
            d.switches=d.switches??Array.Empty<SwitchData>();
            d.gates=d.gates??Array.Empty<GateData>();
            d.hazards=d.hazards??Array.Empty<HazardData>();
            foreach (var e in d.emitters)
            {
                Demand(e!=null,"发射器列表包含空项");
                Register(e.id);
                Demand(e.direction.sqrMagnitude>.0001f && e.energy>0 && Named<LaserColor>(e.color)!=LaserColor.None,"无效发射器 "+e.id);
            }
            foreach (var o in d.optics)
            {
                Demand(o!=null,"光学元件列表包含空项");
                Register(o.id);
                var type=Named<OpticalSurfaceType>(o.type);
                Demand(o.reflectivity>=0 && o.reflectivity<=1,"反射率超出范围 "+o.id);
                Demand(type==OpticalSurfaceType.PlaneMirror || type==OpticalSurfaceType.BeamSplitter ||
                    type==OpticalSurfaceType.ColorFilter || type==OpticalSurfaceType.RefractiveBlock ||
                    type==OpticalSurfaceType.Portal || type==OpticalSurfaceType.GravityWell ||
                    type==OpticalSurfaceType.CurvedMirror || type==OpticalSurfaceType.EnergyAmplifier,"无效光学元件 "+o.id);
                Demand(o.polygon!=null && o.polygon.Length>=3 || o.size.x>0 && o.size.y>0,"无效光学轮廓 "+o.id);
                ColorOf(o.color,LaserColor.White);
                if (!o.interactive)
                {
                    Demand(new OpticPose(o.initialPos,o.initialAngleDeg).Near(new OpticPose(o.solutionPos,o.solutionAngleDeg)),
                        "固定元件不应有不同的参考位姿 "+o.id);
                    continue;
                }
                Demand(o.constraints!=null,"缺少交互约束 "+o.id);
                var c=o.constraints.ToConstraints();
                foreach (var pose in new[] {new OpticPose(o.initialPos,o.initialAngleDeg),new OpticPose(o.solutionPos,o.solutionAngleDeg)})
                {
                    Demand((c.ClampPosition(pose.Position,o.initialPos)-pose.Position).sqrMagnitude<1e-6f &&
                        Mathf.Abs(Mathf.DeltaAngle(pose.AngleDeg,c.ClampAngle(pose.AngleDeg,o.initialAngleDeg)))<.01f,
                        $"元件 #{o.id} 的位姿 {pose.Position} / {pose.AngleDeg}° 超出移动或转角约束");
                }
            }
            foreach (var wall in d.obstacles) Body(wall);
            var switchIds=new HashSet<int>();
            foreach (var sw in d.switches)
            {
                Body(sw); switchIds.Add(sw.id); Named<SwitchMode>(sw.mode); ColorOf(sw.requiredColor,LaserColor.None);
                Demand(sw.releaseDelay>=0f,"开关失光延迟不能为负 "+sw.id);
            }
            foreach (var gate in d.gates)
            {
                Body(gate); Named<GateLogic>(gate.logic);
                Demand(gate.switchIds!=null && gate.switchIds.Length>0,"门未连接开关 "+gate.id);
                foreach (int id in gate.switchIds) Demand(switchIds.Contains(id),"门引用未知开关 "+id);
            }
            foreach (var hazard in d.hazards) Body(hazard);
            foreach (var target in d.receivers) { Body(target); ColorOf(target.requiredColor,LaserColor.None); }
            CampaignRoute.Validate(d);
        }
    }
}
