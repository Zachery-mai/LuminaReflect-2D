// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>无尽挑战按八轮一组引入光学机制。种子与轮次唯一确定布局，重置不会重新抽题。</summary>
    public static class EndlessLevelGenerator
    {
        public const int CycleSize = 8;

        /// <summary>先按机制生成一条或两条完整光路，再打乱可操控元件。每组最后一轮保留综合题。</summary>
        public static LevelData Generate(int streak,int seed)
        {
            if (streak<0 || streak>int.MaxValue-300) throw new ArgumentOutOfRangeException(nameof(streak));
            int cycle=streak/CycleSize;
            int slot=streak%CycleSize;
            if (cycle>0 && slot<CycleSize-1)
            {
                var order=new[]{0,1,2,3,4,5,6};
                var deck=new System.Random(unchecked(seed+cycle*104729));
                for(int i=order.Length-1;i>0;i--)
                {
                    int j=deck.Next(i+1);
                    (order[i],order[j])=(order[j],order[i]);
                }
                slot=order[slot];
            }
            var board=new Board(streak,new System.Random(unchecked(seed^(streak*7919+31337))));
            return board.Build(slot);
        }

        /// <summary>题面使用局部坐标排布，统一变换位置、方向及轨道。出现翻转时由真实法线重新计算单面镀膜朝向。</summary>
        private sealed class Board
        {
            private static readonly LaserColor[] Primaries={LaserColor.Red,LaserColor.Green,LaserColor.Blue};
            private static readonly LaserColor[] Hues={LaserColor.Red,LaserColor.Cyan,LaserColor.Green,
                LaserColor.Yellow,LaserColor.Magenta,LaserColor.Blue};
            private static readonly Vector2 East=Vector2.right,West=Vector2.left,North=Vector2.up,South=Vector2.down;
            private readonly LevelData level;
            private readonly System.Random rng;
            private readonly List<OpticData> optics=new List<OpticData>();
            private readonly int tier;
            private readonly Vector2 xAxis,yAxis;
            private readonly float left,right,top,bottom;
            private readonly LaserColor hue,first,second;

            public Board(int streak,System.Random random)
            {
                rng=random;
                tier=Math.Min(2,streak/CycleSize);
                int tilt=tier==0 ? 0 : Coin() ? 5 : -5;
                float radians=tilt*Mathf.Deg2Rad;
                xAxis=new Vector2(Mathf.Cos(radians),Mathf.Sin(radians))*(Coin()?1:-1);
                yAxis=Vector2.Perpendicular(xAxis)*(Coin()?1:-1);
                left=-Sample(38,47);
                right=Sample(41,50);
                top=Sample(22,29);
                bottom=-Sample(22,29);
                hue=Hues[rng.Next(Hues.Length)];
                int index=rng.Next(3);
                first=Primaries[index];
                second=Primaries[(index+rng.Next(1,3))%3];
                level=new LevelData {
                    id=300+streak,chapter="无尽挑战",
                    obstacles=Array.Empty<ObstacleData>(),hazards=Array.Empty<HazardData>(),
                    switches=Array.Empty<SwitchData>(),gates=Array.Empty<GateData>(),routes=Array.Empty<CampaignRoute>()
                };
            }

            public LevelData Build(int family)
            {
                switch(family)
                {
                    case 0: Fork(); break;
                    case 1: Filter(); break;
                    case 2: Split(); break;
                    case 3: Blend(); break;
                    case 4: Transit(); break;
                    case 5: Power(); break;
                    case 6: Relay(); break;
                    default: Confluence(); break;
                }
                level.optics=optics.ToArray();
                // 移动和旋转各计一次。两条路径只有各自需要的元件发生变化，未选择的一侧保持开局姿态。
                foreach(var optic in level.optics)
                {
                    if (optic.initialPos!=optic.solutionPos) level.parMoves++;
                    if (Mathf.Abs(Mathf.DeltaAngle(optic.initialAngleDeg,optic.solutionAngleDeg))>.01f) level.parMoves++;
                }
                LevelCatalog.Validate(level);
                return level;
            }

            private bool Coin() => rng.Next(2)==0;
            private float Sample(int min,int max) => rng.Next(min,max+1)*.1f;
            private Vector2 At(float x,float y) => x*xAxis+y*yAxis;
            private Vector2 Map(Vector2 v) => At(v.x,v.y);
            private static float Angle(Vector2 tangent) =>
                5f*Mathf.Round(Mathf.Atan2(tangent.y,tangent.x)*Mathf.Rad2Deg/5f);
            private static float SurfaceAngle(Vector2 normal) => Angle(new Vector2(normal.y,-normal.x));

            private EmitterData Source(float y,LaserColor color,bool reverse=false) =>
                new EmitterData { id=reverse?2:1,position=At(reverse?6.7f:-6.7f,y),
                    direction=reverse?-xAxis:xAxis,color=color.ToString(),energy=1f };

            private ReceiverData Target(float x,float y,LaserColor color,int id=80,float min=0) =>
                new ReceiverData { id=id,position=At(x,y),size=Vector2.one*.69f,angleDeg=Angle(xAxis),
                    requiredColor=color.ToString(),exactColor=true,minRequiredEnergy=min };

            private ObstacleData Wall(float x,float y,float height,int id=40) =>
                new ObstacleData { id=id,position=At(x,y),size=new Vector2(.26f,height),angleDeg=Angle(xAxis) };

            private void Risk(float x,float y)
            {
                level.hazards=new[]{new HazardData { id=90,position=At(x,y),size=Vector2.one*.62f }};
            }

            private OpticData Add(string type,Vector2 center,float angle,bool movable=false,LaserColor color=LaserColor.White)
            {
                var optic=new OpticData {
                    id=10+optics.Count,type=type,color=color.ToString(),size=new Vector2(1.28f,.14f),
                    initialPos=center,solutionPos=center,solutionAngleDeg=angle,
                    initialAngleDeg=angle+(movable?(Coin()?1:-1)*rng.Next(4,9)*5:0),
                    interactive=movable,constraints=new MovementData { canRotate=movable }
                };
                optics.Add(optic);
                return optic;
            }

            /// <summary>由反射式反求迎光法线 N ∥ R−D。给定镀膜面上的拐点 Q，镜心为 Q−0.07N。</summary>
            private OpticData Turn(float x,float y,Vector2 incoming,Vector2 outgoing,bool split=false,bool fixedGlass=false)
            {
                var normal=Map(outgoing-incoming).normalized;
                var optic=Add(split?"BeamSplitter":"PlaneMirror",At(x,y)-.07f*normal,
                    SurfaceAngle(normal),!fixedGlass);
                optic.referenceIn=Map(incoming);
                optic.referenceOut=Map(outgoing);
                // 水平光源前的首镜朝向来光一侧，开局先把光引向外侧空域。
                if (!fixedGlass && incoming.y==0)
                {
                    float slope=y<0 ? -1 : y>0 ? 1 : Coin()?1:-1;
                    var local=new Vector2(-incoming.x,0);
                    var initial=Mathf.Deg2Rad*(rng.Next(2,5)*5);
                    optic.initialAngleDeg=SurfaceAngle(Map(local*Mathf.Cos(initial)+North*(slope*Mathf.Sin(initial))));
                }
                return optic;
            }

            /// <summary>轨道端点与镜心同坐标系，参考位姿在可拖动区间内，初始点位于另一端。</summary>
            private void Slide(OpticData optic,Vector2 offset)
            {
                optic.interactive=true;
                optic.initialPos=optic.solutionPos+Map(offset);
                optic.constraints.moveMode="Rail";
                optic.constraints.railStart=optic.initialPos;
                optic.constraints.railEnd=optic.solutionPos;
            }

            private OpticData Lens(float x,float y,LaserColor color,bool slide=false)
            {
                var filter=Add("ColorFilter",At(x,y),Angle(yAxis),false,color);
                if (slide) Slide(filter,North*(y>0?-1.25f:1.25f));
                return filter;
            }

            private OpticData Portal(float x,float y,Vector2 normal,bool rotate=false) =>
                Add("Portal",At(x,y),SurfaceAngle(Map(normal)),rotate);

            private void Lock(float keyX,float gateX,float gateY,LaserColor color)
            {
                level.switches=new[]{new SwitchData { id=60,position=At(keyX,top),size=Vector2.one*.64f,
                    mode="Hold",requiredColor=color.ToString(),angleDeg=Angle(xAxis) }};
                level.gates=new[]{new GateData { id=70,position=At(gateX,gateY),
                    openPosition=At(gateX,gateY+(gateY<0?1.38f:-1.38f)),angleDeg=Angle(xAxis),
                    size=new Vector2(.24f,1.58f),logic="Any",switchIds=new[]{60},speed=3.6f }};
            }

            private static RoutePose Set(OpticData optic,float angle) =>
                new RoutePose { id=optic.id,position=optic.solutionPos,angleDeg=angle };

            /// <summary>令一侧可调镜回到初始角、另一侧转入工作角，保证两套幽灵提示都从同一开局出发。</summary>
            private void Alternatives(OpticData pivot,float altAngle,OpticData a,OpticData b)
            {
                float bSolution=b.solutionAngleDeg;
                b.solutionAngleDeg=b.initialAngleDeg;
                string firstSide=yAxis.y>0?"上":"下";
                string secondSide=yAxis.y>0?"下":"上";
                level.routes=new[]{
                    new CampaignRoute { name=firstSide+"行",clue="让光束经过"+firstSide+"方镜组。",via=new[]{a.id},
                        overrides=Array.Empty<RoutePose>() },
                    new CampaignRoute { name=secondSide+"行",clue="让光束经过"+secondSide+"方镜组。",via=new[]{b.id},
                        overrides=new[]{Set(pivot,altAngle),Set(a,a.initialAngleDeg),Set(b,bSolution)} }
                };
            }

            private void Fork()
            {
                level.title="双星择路";
                level.tutorial="中央隔墙挡住了直线。选择上方或下方的镜组绕过它，走通其中一条光路即可。";
                level.emitters=new[]{Source(0,hue)};
                var pivot=Turn(left,0,East,North);
                // 两种法线共享同一镜心。将中心沿入射方向移 0.07√2，两个反射点恰好落在同一竖线上。
                pivot.initialPos=pivot.solutionPos=At(left+.07f*Mathf.Sqrt(2),0);
                if (tier>0) Slide(pivot,East*1.05f);
                var a=Turn(left,top,North,East);
                var b=Turn(left,bottom,South,East);
                Turn(right,top,East,South,fixedGlass:true);
                Turn(right,bottom,East,North,fixedGlass:true);
                level.obstacles=new[]{Wall(Sample(-8,8),0,3.15f)};
                if (tier==2) Risk(Sample(12,20),0);
                level.receivers=new[]{Target(right,0,hue)};
                Alternatives(pivot,SurfaceAngle(Map(South-East)),a,b);
            }

            private void Filter()
            {
                level.title="星轨滤光";
                level.tutorial="沿轨道移动光源旁的镜子，让白光在两镜间折返。把同色滤镜拖到通往接收器的光路上。";
                level.emitters=new[]{Source(bottom,LaserColor.White)};
                var mirror=Turn(left,bottom,East,North);
                Slide(mirror,East*Sample(9,13));
                Turn(left,top,North,East);
                Lens(Sample(-10,12),top,hue,true);
                if (tier>0)
                {
                    // 第二片滤镜挡住所需光色，需先从主光路移走。
                    var extra=Lens(2.9f,top-1.45f,hue==LaserColor.Red?LaserColor.Blue:LaserColor.Red);
                    Slide(extra,North*1.45f);
                    level.tutorial="先用两镜引导白光，再把同色滤镜拖入光路。移开另一片滤镜，以免它挡住需要的光色。";
                }
                Risk(Sample(-6,13),bottom);
                level.receivers=new[]{Target(right,top,hue)};
            }

            private void Split()
            {
                level.title="双光分流";
                level.tutorial="分光镜让一束白光直行，另一束转向。让两条支路分别穿过与目标同色的滤镜，同时照亮两个接收器。";
                level.emitters=new[]{Source(0,LaserColor.White)};
                var prism=Turn(left,0,East,North,true);
                if (tier==2) Slide(prism,East*.9f);
                Turn(left,top,North,East);
                Turn(right,0,East,South);
                Lens(Sample(-19,-11),top,first,tier>0);
                Lens(Sample(10,20),0,second,true);
                level.receivers=new[]{Target(right,top,first),Target(right,bottom,second,81)};
            }

            private void Blend()
            {
                level.title="星光交汇";
                level.tutorial="两个光源分别照向镜组。把两束光引到同一接收器，让它们同时命中，合成需要的光色。";
                level.emitters=new[]{Source(bottom,first),Source(top,second,true)};
                var a=Turn(left,bottom,East,North);
                Turn(left,0,North,East);
                var b=Turn(right,top,West,South);
                Turn(right,0,South,West);
                if (tier>0) Slide(a,East*1.05f);
                if (tier==2) Slide(b,West*1.05f);
                Risk(Sample(-5,5),Coin()?top:bottom);
                level.receivers=new[]{Target(Sample(-9,9),0,first|second)};
            }

            private void Transit()
            {
                level.title="折跃航道";
                level.tutorial="把光引入虫洞。转动出口，选择上方或下方镜组绕过短墙，再把光折回接收器。任选一路即可。";
                level.emitters=new[]{Source(bottom,hue)};
                var start=Turn(left,bottom,East,North);
                if (tier>0) Slide(start,East*.9f);
                Turn(left,top,North,East);
                Portal(-1.65f,top,West,tier==2);
                if (tier==2) level.tutorial="调整成对虫洞的朝向。让光从出口转向上方或下方镜组，再折回接收器，任选一路即可。";
                var exit=Portal(1.65f,0,North,true);
                var a=Turn(1.65f,top,North,East);
                var b=Turn(1.65f,bottom,South,East);
                Turn(right,top,East,South,fixedGlass:true);
                Turn(right,bottom,East,North,fixedGlass:true);
                level.obstacles=new[]{Wall(0,0,7.2f),Wall(2.86f,0,2.5f,41)};
                level.receivers=new[]{Target(right,0,hue)};
                Alternatives(exit,SurfaceAngle(-yAxis),a,b);
            }

            private void Power()
            {
                level.title="能量配给";
                level.tutorial="两条支路各供一个接收器。观察目标栏的能量要求，把放大晶体移到需要更多能量的支路上。";
                level.emitters=new[]{Source(bottom,hue)};
                var start=Turn(left,bottom,East,North,true);
                if (tier==2) Slide(start,East*1.05f);
                Turn(left,top,North,East);
                Turn(right,top,East,South);
                Turn(right,bottom,East,North);
                bool boostTop=Coin();
                float y=boostTop ? top : bottom;
                var crystal=Add("EnergyAmplifier",At(Sample(-9,9),y),Angle(yAxis));
                crystal.amplificationFactor=1.8f;
                Slide(crystal,South*y);
                crystal.constraints.railStart=crystal.solutionPos+yAxis*(bottom-y);
                crystal.constraints.railEnd=crystal.solutionPos+yAxis*(top-y);
                if (tier>0) Risk(-2.05f,0);
                // 分光后能量为 0.55。再反射两次仍有 0.506，增能后至少 0.912。
                level.receivers=new[]{Target(right,.8f,hue,80,boostTop?.8f:.45f),
                    Target(right,-.8f,hue,81,boostTop?.45f:.8f)};
            }

            private void Relay()
            {
                level.title="双线启闸";
                level.tutorial="让分光镜的一条支路持续照亮开关，另一条支路绕过拐角，穿过开启的闸门。";
                level.emitters=new[]{Source(bottom,tier>0 ? LaserColor.White : hue)};
                var prism=Turn(left,bottom,East,North,true);
                if (tier==2) Slide(prism,East*.9f);
                Turn(left,top,North,East);
                float corner=Sample(-8,-4);
                var lower=Turn(corner,bottom,East,North);
                Slide(lower,West*.95f);
                Turn(corner,0,North,East);
                if (tier>0)
                {
                    Lens(1.06f,0,hue,true);
                    level.tutorial="一条支路用白光持续照亮开关。另一条支路绕过拐角，穿过滤镜和开启的闸门。";
                }
                Lock(.3f,2.35f,0,tier>0?LaserColor.White:hue);
                level.obstacles=new[]{Wall(2.35f,2.1f,2.6f)};
                level.receivers=new[]{Target(right,0,hue)};
            }

            private void Confluence()
            {
                level.title="星门合流";
                level.tutorial="把一束光分成两路，一路维持开关，另一路穿过虫洞和闸门。再让对面的光源参与混色，同时满足能量要求。";
                level.emitters=new[]{Source(0,first),Source(top,second,true)};
                var start=Turn(left,0,East,North,true);
                if (tier>0) Slide(start,East*.85f);
                Turn(left,top,North,East);
                Portal(-1.62f,0,West,true);
                Portal(1.62f,bottom,East,true);
                Turn(right,bottom,East,North);
                var end=Turn(right,top,West,South);
                if (tier==2) Slide(end,West*.85f);
                Lock(-1.62f,2.9f,bottom,first);
                level.obstacles=new[]{Wall(0,0,7.2f)};
                level.receivers=new[]{Target(right,0,first|second,80,1.45f)};
            }
        }
    }
}
