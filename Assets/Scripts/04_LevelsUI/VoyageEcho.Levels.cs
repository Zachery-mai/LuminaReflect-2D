// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>星穹远征的回响、镜界与折叠星图。坐标以光束期望接触的镀膜面为基准。</summary>
    public sealed partial class VoyageEcho
    {
        public static LevelData Read(int index)
        {
            switch (index)
            {
                case 3: return EchoChamber(false);
                case 4: return EchoChamber(true);
                case 5: return Parallel();
                case 6: return Origami();
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        private static Vector2 P(float x, float y) => new Vector2(x,y);
        private static EmitterData Source(int id, string color, float x, float y, bool west=false) =>
            new EmitterData { id=id, color=color, position=P(x,y), direction=west ? Vector2.left : Vector2.right };

        private static ReceiverData Goal(int id, string color, float x, float y) =>
            new ReceiverData { id=id, requiredColor=color, exactColor=true, position=P(x,y), size=P(.76f,.76f) };

        /// <summary>半厚度 0.07 沿法线反偏移，使射线恰好在 (x,y) 命中镜面。</summary>
        private static OpticData Mirror(int id, float x, float y, float angle, float? start=null)
        {
            float a=angle*Mathf.Deg2Rad;
            var center=P(x,y)+.07f*P(Mathf.Sin(a),-Mathf.Cos(a));
            return new OpticData {
                id=id, type="PlaneMirror", color="White", size=P(1.34f,.14f),
                initialPos=center, solutionPos=center, initialAngleDeg=start ?? angle, solutionAngleDeg=angle,
                interactive=start.HasValue, constraints=new MovementData { canRotate=start.HasValue }
            };
        }

        private static OpticData Vertical(OpticData optic, float offset, float min, float max)
        {
            optic.constraints.moveMode="Rail";
            optic.constraints.railStart=optic.solutionPos+Vector2.up*min;
            optic.constraints.railEnd=optic.solutionPos+Vector2.up*max;
            optic.initialPos+=Vector2.up*offset;
            return optic;
        }

        private static OpticData Rift(int id,int pair,float x,float y,float angle,float? start=null) =>
            new OpticData {
                id=id, type="Portal", linkId=pair, color="White", size=P(1.25f,.16f),
                initialPos=P(x,y), solutionPos=P(x,y), initialAngleDeg=start ?? angle, solutionAngleDeg=angle,
                interactive=start.HasValue, constraints=new MovementData { canRotate=start.HasValue }
            };

        private static SwitchData Key(int id,string color,float x,float y) =>
            new SwitchData { id=id, position=P(x,y), size=P(.68f,.68f), requiredColor=color, mode="Hold" };

        private static GateData Lock(int id,float x,int key) =>
            new GateData { id=id, position=P(x,-2.55f), openPosition=P(x,-1.03f), size=P(.25f,1.28f),
                switchIds=new[] { key }, logic="All", speed=3.6f };

        /// <summary>记录阶段主镜控制分身。青光偏转 90°，品红光偏转 240°，红光最后偏转 270°。</summary>
        private static LevelData EchoChamber(bool dual)
        {
            var master=Mirror(10,-4.85f,.48f,135,75);
            master.constraints.useAngleLimit=true;
            master.constraints.minAngleDeg=15;
            master.constraints.maxAngleDeg=155;
            var cyan=Mirror(20,dual ? -1.15f : 0,.48f,45);
            cyan.initialAngleDeg=75;
            var pink=Mirror(21,2.4f,.48f,120);
            pink.initialAngleDeg=75;
            var foot=Mirror(11,-4.85f,-2.55f,-45,dual ? (float?)-70 : null);
            var exit=Mirror(12,5.3f,-2.55f,45,20);
            var red=Source(1,"Red",-6.65f,.48f);
            var blue=Source(2,"Cyan",dual ? -3.05f : -2.15f,.48f);
            var one=Key(60,"Cyan",dual ? -1.15f : 0,2.72f);
            return new LevelData {
                id=dual ? 504 : 503, title=dual ? "时间悖论" : "昨日回响", chapter=dual ? "多重回响" : "时间回响",
                parMoves=dual ? 6 : 4,
                tutorial=dual ? "用左侧主镜依次录制青色和品红色回响。让两个分身分别守住开关，再引导红光穿过两道闸门。"
                    : "转动左侧主镜，录下青色分身点亮开关的动作。分身会重复动作并停在最后一帧，让红光穿过下方闸门。",
                emitters=dual ? new[] { red,blue,Source(3,"Magenta",.55f,.48f) } : new[] { red,blue },
                optics=dual ? new[] { master,foot,exit,cyan,pink } : new[] { master,foot,exit,cyan },
                switches=dual ? new[] { one,Key(61,"Magenta",2.4f-1.85f/Mathf.Sqrt(3),-1.37f) } : new[] { one },
                gates=dual ? new[] { Lock(70,-1.15f,60),Lock(71,3.4f,61) } : new[] { Lock(70,0,60) },
                obstacles=new[] { new ObstacleData { id=40, position=P(-3.65f,-.4f),size=P(.2f,3.15f) },
                    new ObstacleData { id=41, position=P(4.35f,-.4f), size=P(.2f,3.15f) } },
                hazards=Array.Empty<HazardData>(),
                receivers=new[] { Goal(80,"Red",5.3f,2.51f) }
            };
        }

        /// <summary>左右两世界的入射方向刚好相反。相对于竖轴镜像后，青光经过上桥，品红光经过下桥。</summary>
        private static LevelData Parallel()
        {
            var lower=Mirror(20,4.85f,-2.47f,-45);
            lower.initialAngleDeg=30;
            var upper=Mirror(21,-4.85f,2.4f,-135);
            upper.initialAngleDeg=-110;
            return new LevelData {
                id=505, title="镜界彼端", chapter="平行世界", parMoves=6,
                tutorial="引导青光和品红光穿过虫洞，照亮对面的同色接收器。左下镜控制下方双镜，右侧轨道镜控制上方双镜。",
                emitters=new[] { Source(1,"Cyan",-6.67f,-2.47f),Source(2,"Magenta",6.67f,-2.47f,true) },
                optics=new[] {
                    Mirror(10,-4.85f,-2.47f,45,30), lower,
                    Vertical(Mirror(11,4.85f,.16f,135,110),1.16f,-.65f,1.32f), upper,
                    Rift(12,1,-1.23f,2.4f,90), Rift(13,1,1.23f,2.4f,-90,-115),
                    Rift(14,2,1.23f,.16f,-90), Rift(15,2,-1.23f,.16f,90,115)
                },
                obstacles=new[] { new ObstacleData { id=40, position=Vector2.zero, size=P(.22f,6.65f) } },
                switches=Array.Empty<SwitchData>(), gates=Array.Empty<GateData>(),
                hazards=new[] {
                    new HazardData { id=90, position=P(-2.6f,-1.97f), size=P(.55f,.55f) },
                    new HazardData { id=91, position=P(2.6f,-1.97f), size=P(.55f,.55f) }
                },
                receivers=new[] { Goal(80,"Cyan",3.43f,2.4f),Goal(81,"Magenta",-3.43f,.16f) }
            };
        }

        /// <summary>星图碎片初始为目标姿态关于 y = x 的镜像。先左右翻折再顺转四分之一圈还原。</summary>
        private static LevelData Origami()
        {
            return new LevelData {
                id=506, title="破碎星穹", chapter="空间折叠", parMoves=7,
                tutorial="将白光滤成蓝光，让它经过金框内的两面镜子，再射入右上方的接收器。翻折星图会改变框内镜面和墙壁的朝向。",
                emitters=new[] { Source(1,"White",-6.66f,-2.53f) },
                optics=new[] {
                    Mirror(10,-4.8f,-2.53f,45,20),
                    Vertical(Mirror(11,-4.8f,1.1f,-135,-105),1.06f,-.42f,1.52f),
                    Mirror(12,4.8f,-1.1f,45,65), Mirror(13,4.8f,2.48f,135,105),
                    new OpticData { id=14,type="ColorFilter",color="Blue",size=P(1.16f,.14f),
                        initialPos=P(-6.22f,-.82f),solutionPos=P(-4.8f,-.82f),interactive=true,
                        constraints=new MovementData { moveMode="Rail",railStart=P(-6.32f,-.82f),railEnd=P(-3.32f,-.82f) } },
                    // 交换 x,y 后，反射面法向 n(θ)=(-sinθ,cosθ) 变为 n(-90°-θ)。
                    Mirror(20,1.1f,-1.1f,-225),Mirror(21,-1.1f,-1.1f,-45)
                },
                obstacles=new[] {
                    new ObstacleData { id=40, position=P(1.1f,.72f),size=P(1.9f,.25f),angleDeg=90 },
                    new ObstacleData { id=41, position=P(-3.23f,-1.32f),size=P(.25f,3.8f) },
                    new ObstacleData { id=42, position=P(3.23f,.73f),size=P(.25f,2.31f) }
                },
                hazards=new[] { new HazardData { id=90,position=P(-.12f,.33f),size=P(.55f,.55f) } },
                switches=Array.Empty<SwitchData>(), gates=Array.Empty<GateData>(),
                receivers=new[] { Goal(80,"Blue",2.69f,2.48f) }
            };
        }
    }
}
