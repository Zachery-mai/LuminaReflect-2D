// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>从正式玩法提取的短练习。编号、星级和解锁均与主线分开。</summary>
    public static partial class TutorialAcademyCatalog
    {
        internal const int BlindLesson=7;
        internal static int VoyageFor(int lesson) => lesson==8 ? 2 : lesson==9 ? 3 : 0;
        internal static string ShortTitle(LevelData level)
        {
            int start=level.title.IndexOf(" · ",StringComparison.Ordinal);
            return start>=0 ? level.title.Substring(start+3) : level.title;
        }
        private static Vector2 V(float x,float y) => new Vector2(x,y);

        /// <summary>已知反射点与镜面角，沿镀膜法线回退半个厚度，得到镜心。</summary>
        private static OpticData Lens(int id,float x,float y,float angle,float? start=null)
        {
            float a=angle*Mathf.Deg2Rad;
            var center=V(x+.07f*Mathf.Sin(a),y-.07f*Mathf.Cos(a));
            return new OpticData {
                id=id, type="PlaneMirror", color="White", size=V(1.4f,.14f),
                initialPos=center,solutionPos=center,initialAngleDeg=start??angle,solutionAngleDeg=angle,
                interactive=start.HasValue,constraints=new MovementData {canRotate=start.HasValue}
            };
        }

        private static LevelData Practice(int index,string name,string message,int moves,float sourceHeight)
        {
            return new LevelData {
                id=100+index,chapter=index==7 ? "试炼练习" : "探索练习",title=$"T{index:00} · {name}",
                parMoves=moves,tutorial=message,
                emitters=new[]{new EmitterData{id=1,position=V(-6.4f,sourceHeight),direction=Vector2.right,color="Cyan",energy=1}},
                switches=Array.Empty<SwitchData>(),gates=Array.Empty<GateData>(),hazards=Array.Empty<HazardData>(),
                obstacles=Array.Empty<ObstacleData>()
            };
        }

        private static ReceiverData Goal(int id,float x,float y,float energy=0) => new ReceiverData {
            id=id,position=V(x,y),size=Vector2.one*.68f,requiredColor="Cyan",exactColor=true,minRequiredEnergy=energy
        };

        private static LevelData Fork()
        {
            var level=Practice(4,"任选光路","试着点选 A 或 B 查看线索。只需转动左侧镜子，让青光从上方或下方绕过墙壁。任一路线都能过关。",1,0);
            var key=Lens(10,-4,0,45,10);
            // 同一个镜心满足 45° 与 135° 的水平入射，两个解的镀膜交点都落在 (-4,0)。
            key.solutionPos=key.initialPos=V(-4+.07f*Mathf.Sqrt(2),0);
            level.optics=new[]{key,Lens(11,-4,2.55f,-135),Lens(12,4,2.55f,135),
                Lens(13,-4,-2.55f,-45),Lens(14,4,-2.55f,45)};
            level.obstacles=new[]{new ObstacleData{id=40,position=Vector2.zero,size=V(.42f,3.25f)}};
            level.receivers=new[]{Goal(80,4,0)};
            level.routes=new[]{
                new CampaignRoute{name="上弦",clue="让青光竖直向上，交给左上方的固定镜。",via=new[]{11,12},overrides=Array.Empty<RoutePose>()},
                new CampaignRoute{name="下弦",clue="让青光竖直向下，沿着墙底绕到右侧。",via=new[]{13,14},
                    overrides=new[]{new RoutePose{id=10,position=key.solutionPos,angleDeg=135}}}
            };
            return level;
        }

        private static LevelData PortalLesson()
        {
            var level=Practice(5,"虫洞折跃","先让青光进入左侧虫洞，再转动右侧出口。观察出口的朝向如何改变光束方向。",2,-2);
            var pair=AstralModeCatalog.Read(1).optics;
            level.optics=new[]{pair[0],pair[1],pair[2]};
            level.obstacles=new[]{new ObstacleData{id=40,position=V(-.45f,0),size=V(.38f,7.2f)}};
            level.receivers=new[]{Goal(80,5.75f,2)};
            return level;
        }

        private static LevelData Supplies()
        {
            var level=Practice(6,"背包增能","两束青光的能量都不够。点击背包里的放大晶体，把它拖进分光镜左侧的光路，让两路一起增强。",1,-1.35f);
            var splitter=Lens(10,0,-1.35f,45);
            splitter.type="BeamSplitter";
            var boost=new OpticData {
                id=11,type="EnergyAmplifier",color="White",size=V(1.15f,.14f),amplificationFactor=1.6f,
                interactive=true,fromInventory=true,initialPos=V(-3,1.6f),solutionPos=V(-3,-1.35f),
                initialAngleDeg=90,solutionAngleDeg=90,
                constraints=new MovementData{moveMode="Area",areaMin=V(-5,-2.8f),areaMax=V(4,2.8f)}
            };
            level.optics=new[]{splitter,boost};
            // 未增能的两支路均为 0.55；分光前增能上限 1.5，分光后各为 0.825。
            level.receivers=new[]{Goal(80,0,2.65f,.75f),Goal(81,5.4f,-1.35f,.75f)};
            return level;
        }

        private static LevelData HiddenBeam()
        {
            var level=Practice(7,"盲射脉冲","调整时只能看到入射光。让青光在两面镜子间向上反射，再点「发射脉冲」。没有命中就根据试射光路修正。",2,-1.85f);
            level.optics=new[]{Lens(10,-1.8f,-1.85f,45,20),Lens(11,-1.8f,1.85f,-135,-110)};
            level.obstacles=new[]{new ObstacleData{id=40,position=V(1.5f,-.9f),size=V(.38f,3.8f)}};
            level.receivers=new[]{Goal(80,5.3f,1.85f)};
            return level;
        }

        /// <summary>沿用远征中的点击瞄准和分身录制。回响练习预先摆好出口，让玩家专心练习封存。</summary>
        private static LevelData FieldTraining(int lesson)
        {
            var level=VoyageCatalog.Read(VoyageFor(lesson));
            level.id=100+lesson;
            level.chapter="远征练习";
            if (lesson==8)
            {
                level.title="T08 · 星点瞄准";
                level.tutorial="点击金环中的星点，等环变绿后刻下这一笔。前四颗都要确认，第五颗只需照亮。";
            }
            else
            {
                level.title="T09 · 回响守门";
                level.parMoves=2;
                foreach(var optic in level.optics)
                    if (optic.id==12) { optic.initialAngleDeg=optic.solutionAngleDeg; optic.interactive=false; optic.constraints.canRotate=false; }
                level.tutorial="出口已对准。用左侧主镜带动青色分身，点亮开关并封存回响。再转动主镜把红光送向下方。";
            }
            return level;
        }
    }
}
