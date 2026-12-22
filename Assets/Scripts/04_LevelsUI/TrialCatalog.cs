// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>星穹试炼。每次读取都产生独立的光学台数据，切关、重置和存档互不引用。</summary>
    public static partial class TrialCatalog
    {
        public const int Count = 6;
        public const int BossPhases = 4;
        public const int KeyMirrorId = 10;
        private const float HalfThickness = .07f;

        private static readonly string[] TrialNames =
            { "远路更亮", "双星共振", "失落星门", "无光之境", "时间回廊", "寂灭星核" };
        private static readonly string[] TrialThemes =
            { "能量优化", "镜面联动", "锁存机关", "光路预测", "脉冲同步", "星核复苏" };
        private static readonly string[] PhaseNames =
            { "解除封锁", "光谱重构", "引力核心", "三色汇聚" };

        public static string Title(int index) => TrialNames[index-1];
        public static string Theme(int index) => TrialThemes[index-1];

        /// <summary>星图用 1 至 6 编号，终局的四个阶段共用关卡编号 406。</summary>
        public static LevelData Read(int index, int phase = 1)
        {
            if (index < 1 || index > Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (index == Count && (phase < 1 || phase > BossPhases))
                throw new ArgumentOutOfRangeException(nameof(phase));
            LevelData level;
            switch (index)
            {
                case 1: level = Efficiency(); break;
                case 2: level = Resonance(); break;
                case 3: level = LostGate(); break;
                case 4: level = Blind(); break;
                case 5: level = Pulse(); break;
                default: level = StarCore(phase); break;
            }
            level.id = 400 + index;
            level.chapter = Theme(index);
            level.title = $"S{index:00} · " + (index == Count ? PhaseNames[phase-1] : Title(index));
            level.obstacles ??= Array.Empty<ObstacleData>();
            level.gates ??= Array.Empty<GateData>();
            level.switches ??= Array.Empty<SwitchData>();
            level.hazards ??= Array.Empty<HazardData>();
            return level;
        }

        private static Vector2 V(float x, float y) => new Vector2(x,y);
        private static Vector2 Direction(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return V(Mathf.Cos(a), Mathf.Sin(a));
        }

        /// <summary>关卡坐标给出理想反射点 P，镜子厚度为 0.14，盒中心取 P − 0.07 N。</summary>
        private static Vector2 Center(Vector2 hit, float angle) => hit - HalfThickness * Direction(angle + 90f);

        private static EmitterData Source(string color, float x, float y, float angle = 0, int id = 1) =>
            new EmitterData { id = id, color = color, position = V(x,y), direction = Direction(angle) };

        private static ReceiverData Star(int id, string color, float x, float y, float size = .68f) =>
            new ReceiverData { id = id, position = V(x,y), size = Vector2.one * size, requiredColor = color, exactColor = true };

        private static ObstacleData Wall(int id, float x, float y, float w, float h) =>
            new ObstacleData { id = id, position = V(x,y), size = V(w,h) };

        private static HazardData Danger(int id, float x, float y) =>
            new HazardData { id = id, position = V(x,y), size = V(.55f,.55f) };

        private static OpticData Mirror(int id, float x, float y, float angle, float? start = null,
            float span = 1.4f, bool split = false)
        {
            var center = Center(V(x,y), angle);
            return new OpticData {
                id = id, type = split ? "BeamSplitter" : "PlaneMirror", color = "White",
                interactive = start.HasValue, size = V(span, HalfThickness * 2f),
                initialPos = center, solutionPos = center, initialAngleDeg = start ?? angle, solutionAngleDeg = angle,
                constraints = new MovementData { canRotate = start.HasValue }
            };
        }

        /// <summary>沿一条连续轨道从初始偏移移动到解，区间两端均相对参考姿态。</summary>
        private static OpticData Slide(OpticData optic, Vector2 axis, float initial, float min, float max)
        {
            optic.interactive = true;
            optic.initialPos = optic.solutionPos + axis * initial;
            optic.constraints.moveMode = "Rail";
            optic.constraints.railStart = optic.solutionPos + axis * min;
            optic.constraints.railEnd = optic.solutionPos + axis * max;
            return optic;
        }

        private static OpticData Limit(OpticData optic, float min, float max)
        {
            optic.constraints.useAngleLimit = true;
            optic.constraints.minAngleDeg = min;
            optic.constraints.maxAngleDeg = max;
            return optic;
        }

        /// <summary>四反射普通解。保持与 30° 高能解相同的轨道高度，在 45° 时精确经过 (-4,-2.4)。</summary>
        public static OpticPose ShortRoute
        {
            get
            {
                float vertical = HalfThickness * Mathf.Cos(30f * Mathf.Deg2Rad);
                return new OpticPose(V(-4f + HalfThickness * Mathf.Sqrt(2f) - vertical, -2.4f - vertical), 45f);
            }
        }

        private static LevelData Efficiency()
        {
            // 左路 (-4,-2.4)→(-4,-.3)→(-1.4,-.3)→(-1.4,1.95)。
            // 右路从 (3,-2.4) 以 60° 射向右上镜，水平折返。两条路分别保留 0.96^4 和 0.96^2。
            float farX = 3f + 4.35f / Mathf.Sqrt(3f);
            return new LevelData {
                parMoves = 2,
                tutorial = "用青光点亮接收器。每次反射保留入射能量的 96%。沿轨道移动镜子，试试不同路线。",
                emitters = new[] { Source("Cyan",-6.5f,-2.4f) },
                optics = new[] {
                    Limit(Slide(Mirror(10,3,-2.4f,30,50),Vector2.right,-6,-8,1),20,70),
                    Mirror(11,-4,-.3f,-135), Mirror(12,-1.4f,-.3f,45),
                    Mirror(13,-1.4f,1.95f,-135), Mirror(14,farX,1.95f,120,span:1.64f)
                },
                obstacles = new[] { Wall(40,1.4f,1.08f,3.7f,.26f) },
                receivers = new[] { Star(80,"Cyan",1.4f,1.95f,.62f) }
            };
        }

        private static LevelData Resonance()
        {
            // 左右立镜反向联动；两上镜分别把竖直光折向 10° 与 170°，在中轴相交。
            float y = .9f + 10.3f * Mathf.Tan(10f * Mathf.Deg2Rad);
            var driven = Mirror(11,4.6f,-2.65f,-45);
            driven.initialAngleDeg = -20;
            return new LevelData {
                parMoves = 3,
                tutorial = "下方两面镜子反向联动。转动左镜，右镜会反向转过相同角度。让两束光同时命中各自的同色接收器。",
                emitters = new[] { Source("Red",-6.7f,-2.65f), Source("Cyan",6.7f,-2.65f,180,2) },
                optics = new[] {
                    Limit(Mirror(10,-4.6f,-2.65f,45,20),15,75), driven,
                    Slide(Mirror(12,-4.6f,.9f,-130),Vector2.up,-1.2f,-1.5f,.65f),
                    Limit(Mirror(13,4.6f,.9f,130,105),95,165)
                },
                obstacles = new[] { Wall(40,0,-1.15f,.36f,4.6f), Wall(41,0,3.1f,.36f,1.45f) },
                hazards = new[] { Danger(90,-2.1f,-1.2f), Danger(91,2.1f,-1.2f) },
                receivers = new[] { Star(80,"Red",5.7f,y), Star(81,"Cyan",-5.7f,y) }
            };
        }

        /// <summary>45° 与 135° 入射点同为 (-4.6,0)，锁存后再将同一面镜转向门下的通道。</summary>
        public static OpticPose KeyPose => new OpticPose(V(-4.6f + HalfThickness * Mathf.Sqrt(2f),0),45);

        private static LevelData LostGate()
        {
            var key = Mirror(KeyMirrorId,-4.6f,0,135,25);
            key.initialPos = key.solutionPos = KeyPose.Position;
            return new LevelData {
                parMoves = 4,
                tutorial = "用蓝光照亮上方的光学开关，松手后星门会保持开启。再引导蓝光穿过星门，点亮密室中的接收器。",
                emitters = new[] { Source("Blue",-6.7f,0) },
                optics = new[] {
                    Limit(key,15,155), Mirror(11,-4.6f,2.65f,-135), Mirror(12,-4.6f,-2.65f,-45),
                    Slide(Mirror(13,4.6f,-2.65f,45,20),Vector2.right,1.4f,-1.3f,1.7f)
                },
                // 密室只有一个入口，门闭合时没有从下方斜射绕过锁存机关的缝隙。
                obstacles = new[] {
                    Wall(40,2.65f,2.1f,.3f,4.2f), Wall(41,3.2f,0,1.1f,.3f), Wall(42,6.5f,0,2.1f,.3f)
                },
                hazards = new[] { Danger(90,-.65f,-.35f) },
                switches = new[] {
                    new SwitchData { id=60, position=V(1,2.65f), size=V(.58f,.58f), mode="Latch", requiredColor="Blue" }
                },
                gates = new[] {
                    new GateData { id=70, position=V(4.6f,0), openPosition=V(6.5f,0), size=V(1.72f,.24f),
                        switchIds=new[] { 60 }, logic="Any", speed=3.8f }
                },
                receivers = new[] { Star(80,"Blue",4.6f,2.65f) }
            };
        }

        private static LevelData Blind() => new LevelData {
            parMoves = 3,
            tutorial = "调镜时只显示第一段光路。根据墙壁间的缺口预测反射方向，点击「发射脉冲」查看完整光路。",
            emitters = new[] { Source("Magenta",-6.7f,-2.75f) },
            optics = new[] {
                Mirror(10,-4.7f,-2.75f,45,20), Mirror(11,-4.7f,2.75f,-135),
                Mirror(12,0,2.75f,135,105), Mirror(13,0,-2.75f,-45),
                Mirror(14,4.7f,-2.75f,45,65), Mirror(15,4.7f,2.75f,-135)
            },
            obstacles = new[] { Wall(40,-2.35f,-.82f,.32f,5.3f), Wall(41,2.35f,.82f,.32f,5.3f) },
            hazards = new[] { Danger(90,-1.2f,-.9f), Danger(91,3.55f,.95f) },
            receivers = new[] { Star(80,"Magenta",6.7f,2.75f) }
        };

        private static LevelData Pulse()
        {
            // 从分光点起，上路光程 3 + (x + 3.5) + 1.8 + (x - 1) = 2x + 7.3。
            // 下路 9.2 + 3.2 + 4.7 = 17.1，两靶尺寸相同，故 x = 4.9 时同步。
            // 只调整下镜 13，上路 x 仍为 3.6。两靶都命中但相差 2.6，用作反例。
            return new LevelData {
                parMoves = 3,
                tutorial = "两路脉冲都要命中接收器，且光程差不能超过 0.45。比较两路读数，调整反射点的位置。",
                emitters = new[] { Source("Yellow",-6.7f,0) },
                optics = new[] {
                    Mirror(10,-3.5f,0,45,split:true),
                    Slide(Mirror(11,4.9f,3,135),Vector2.right,-1.3f,-2.6f,1.4f),
                    Slide(Mirror(12,4.9f,1.2f,45),Vector2.right,-1.3f,-2.6f,1.4f),
                    Limit(Mirror(13,5.7f,0,135,155),105,165),
                    Mirror(14,5.7f,-3.2f,45), Mirror(15,-3.5f,3,-135)
                },
                obstacles = new[] { Wall(40,-1.15f,1.5f,.32f,2.1f), Wall(41,2.4f,-1.55f,3.2f,.32f) },
                receivers = new[] { Star(80,"Yellow",1,1.2f), Star(81,"Yellow",1,-3.2f) }
            };
        }

        /// <summary>终局四层防线。星核始终位于世界原点，前两阶段留空，第三阶段出现引力场，最后切换到白光接收器。</summary>
        private static LevelData StarCore(int phase)
        {
            switch (phase)
            {
                case 1: return BreakSeal();
                case 2: return Spectrum();
                case 3: return Gravity();
                default: return Convergence();
            }
        }

        private static LevelData BreakSeal() => new LevelData {
            parMoves = 4,
            tutorial = "利用分光镜的透射光和反射光，把一束白光分成三路，同时点亮三处封印。",
            emitters = new[] { Source("White",-6.85f,-2.85f) },
            optics = new[] {
                Mirror(10,-5.1f,-2.85f,45,split:true),
                Slide(Mirror(11,0,-2.85f,45,25,split:true),Vector2.right,-1.35f,-1.85f,1.85f),
                Mirror(12,5.1f,-2.85f,45), Mirror(13,-5.1f,-.55f,-135,-110),
                Mirror(14,5.1f,-.55f,135,160)
            },
            obstacles = new[] { Wall(40,-2.45f,1.48f,2.4f,.28f), Wall(41,2.45f,1.48f,2.4f,.28f) },
            hazards = new[] { Danger(90,-3.65f,-1.75f), Danger(91,3.65f,-1.75f) },
            receivers = new[] { Star(80,"White",-2.1f,-.55f), Star(81,"White",0,2.85f), Star(82,"White",2.1f,-.55f) }
        };

        private static LevelData Spectrum()
        {
            // 42° 入射，经棱镜两次折射后，向左下方偏离水平 21.212°、30.071°、44.893°。
            // 在 x = -1.6、-2.65、-1.2 处分别截取三条射线，红光经顶部的第四面镜再次折返。
            var prism = new OpticData {
                id=10, type="RefractiveBlock", color="White",
                polygon=new[] { V(-1.8f,0), V(1.8f,0), V(0,3.1177f) },
                initialPos=V(3.55f,-.35f), solutionPos=V(3.55f,-.35f),
                isDispersive=true, refractiveIndex=1.54f, dispersionStrength=.09f,
                constraints=new MovementData()
            };
            return new LevelData {
                parMoves = 4,
                tutorial = "白光经三棱镜分成红、绿、蓝三束光。分别调整反射方向，让每个接收器只收到对应颜色的光。",
                emitters = new[] { Source("White",6.65f,.8f,168) },
                optics = new[] {
                    prism, Mirror(11,-1.6f,-.449f,-35,-5,1.16f),
                    Mirror(12,-2.65f,-1.9042f,0,20,1.16f),
                    Mirror(13,-1.2f,-2.6798f,25,45,1.16f),
                    Mirror(14,-1.5313f,2.8f,135,110)
                },
                obstacles = new[] { Wall(40,-4.38f,1.48f,.32f,1.44f) },
                hazards = new[] { Danger(90,-4.55f,-1.82f), Danger(91,1.05f,1.9f) },
                receivers = new[] { Star(80,"Red",-5.8f,2.71f), Star(81,"Green",-6.2f,.15f), Star(82,"Blue",-5.8f,-3.09f) }
            };
        }

        private static LevelData Gravity()
        {
            // 正十六边形引力边界与 y=1.85 交于 x=-1.37989。RK4 以 0.22 步进 18 次后
            // 出射点 (2.31356,0.65323)，方向 -35.269°，在 x=5 处 y=-1.24667。下路关于 X 轴对称。
            var singularity = new OpticData {
                id=10, type="GravityWell", color="White", size=V(4.7f,4.7f),
                gravityStrength=.6f, eventHorizonRadius=.44f, influenceRadius=2.35f,
                constraints=new MovementData()
            };
            return new LevelData {
                parMoves = 4,
                tutorial = "引导两束光穿过引力场。离星核越近，光路弯曲得越明显。避开黑洞视界和外侧的墙壁。",
                emitters = new[] { Source("Red",-5.45f,.55f,90), Source("Cyan",-5.45f,-.55f,-90,2) },
                optics = new[] {
                    singularity,
                    Slide(Mirror(11,-5.45f,1.85f,-135),Vector2.up,.95f,0,1.35f),
                    Slide(Mirror(12,-5.45f,-1.85f,-45),Vector2.down,.22f,0,1.35f),
                    Mirror(13,5,-1.24667f,120,155), Mirror(14,5,1.24667f,60,25)
                },
                obstacles = new[] { Wall(40,3.42f,2.35f,.28f,2.9f), Wall(41,3.42f,-2.35f,.28f,2.9f) },
                hazards = new[] { Danger(90,-3.35f,0), Danger(91,6.28f,0) },
                receivers = new[] { Star(80,"Red",5.16f,-3.2f,.78f), Star(81,"Cyan",5.16f,3.2f,.78f) }
            };
        }

        private static LevelData Convergence()
        {
            // 两道绿色锁同时保持才能打开南北星门，红、绿、蓝在中心的同一接收器上做加法混色。
            SwitchData Lock(int id, float x) => new SwitchData {
                id=id, position=V(x,0), size=V(.5f,.5f), mode="Hold", requiredColor="Green", blocksLaser=false
            };
            GateData Shield(int id, float y, float dx) => new GateData {
                id=id, position=V(0,y), openPosition=V(dx,y), size=V(1.65f,.25f),
                switchIds=new[] { 60,61 }, logic="All", speed=3.5f
            };
            return new LevelData {
                parMoves = 6,
                tutorial = "用两束绿光持续照亮左右两道光锁。让红、绿、蓝三色光在中心汇成白光，唤醒星核。",
                emitters = new[] {
                    Source("Red",-6.8f,3), Source("Green",-6.8f,-3,0,2),
                    Source("Blue",6.8f,-3,180,3), Source("Green",6.8f,3,180,4)
                },
                optics = new[] {
                    Slide(Mirror(10,0,3,135,105),Vector2.right,-1.4f,-1.95f,1.95f),
                    Slide(Mirror(11,0,-3,-45,-75),Vector2.right,1.4f,-1.95f,1.95f),
                    Mirror(12,-4.8f,-3,45), Mirror(13,-4.8f,0,-135,-110),
                    Mirror(14,4.8f,3,-135), Mirror(15,4.8f,0,45,20)
                },
                obstacles = new[] { Wall(40,-3.45f,1.52f,1.65f,.26f), Wall(41,3.45f,-1.52f,1.65f,.26f) },
                hazards = new[] { Danger(90,-3.35f,-1.52f), Danger(91,3.35f,1.52f) },
                switches = new[] { Lock(60,-2.6f), Lock(61,2.6f) },
                gates = new[] { Shield(70,1.52f,1.68f), Shield(71,-1.52f,-1.68f) },
                receivers = new[] { Star(80,"White",0,0,.86f) }
            };
        }
    }
}
