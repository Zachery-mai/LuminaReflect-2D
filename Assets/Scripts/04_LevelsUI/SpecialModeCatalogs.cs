// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>游戏运行模式枚举（复用 Gameplay 场景，保持 3 场景 BuildSettings 契约稳定）。</summary>
    public enum PlayModeKind { Campaign, Tutorial, Astral, Endless, Editor }

    /// <summary>独立新手训练营（3 关交互教学，彻底与基础 12 关分离）。</summary>
    public static class TutorialAcademyCatalog
    {
        public const int Count = 3;

        public static LevelData Read(int index)
        {
            switch (Mathf.Clamp(index, 1, Count))
            {
                case 1: return BuildT01();
                case 2: return BuildT02();
                default: return BuildT03();
            }
        }

        private static LevelData BuildT01() => new LevelData {
            id = 101, parMoves = 1, chapter = "新手训练营", title = "T01 · 反射启蒙",
            tutorial = "点击选中中央平面镜并旋转角度，将红色激光反射至上方红靶。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-5.4f, 0f), direction = Vector2.right, color = "Red", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "PlaneMirror", color = "White", interactive = true,
                    size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(.05f, -.05f), solutionPos = new Vector2(.05f, -.05f),
                    initialAngleDeg = 15f, solutionAngleDeg = 45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(-2.4f, 1.5f), size = new Vector2(.34f, 1.8f) }
            },
            switches = Array.Empty<SwitchData>(), gates = Array.Empty<GateData>(), hazards = Array.Empty<HazardData>(),
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(0f, 3.0f), size = new Vector2(.60f, .60f), requiredColor = "Red", blocksLaser = true }
            }
        };

        private static LevelData BuildT02() => new LevelData {
            id = 102, parMoves = 1, chapter = "新手训练营", title = "T02 · 轨移与纯色",
            tutorial = "下方星靶仅接受纯红光。沿轨道拖入红色滤片，滤除白光中的其他色光。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-5.8f, 1.8f), direction = Vector2.right, color = "White", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "PlaneMirror", color = "White", interactive = false,
                    size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(.05f, 1.85f), solutionPos = new Vector2(.05f, 1.85f),
                    initialAngleDeg = 135f, solutionAngleDeg = 135f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 11, type = "ColorFilter", color = "Red", interactive = true,
                    size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(2.2f, -.1f), solutionPos = new Vector2(0f, -.1f),
                    initialAngleDeg = 0f, solutionAngleDeg = 0f,
                    constraints = new MovementData {
                        moveMode = "Rail", railStart = new Vector2(-2.4f, -.1f), railEnd = new Vector2(2.6f, -.1f),
                        canRotate = false
                    }
                }
            },
            obstacles = Array.Empty<ObstacleData>(), switches = Array.Empty<SwitchData>(),
            gates = Array.Empty<GateData>(), hazards = Array.Empty<HazardData>(),
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(0f, -2.5f), size = new Vector2(.60f, .60f), requiredColor = "Red", exactColor = true, blocksLaser = true }
            }
        };

        private static LevelData BuildT03() => new LevelData {
            id = 103, parMoves = 2, chapter = "新手训练营", title = "T03 · 分光、闸门与避险",
            tutorial = "先旋转左上镜面点亮开关开启闸门，再调准右下镜面绕过危险核击靶。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.1f, -1.4f), direction = Vector2.right, color = "Cyan", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "BeamSplitter", color = "White", interactive = false,
                    size = new Vector2(1.3f, .12f),
                    initialPos = new Vector2(-2.55f, -1.45f), solutionPos = new Vector2(-2.55f, -1.45f),
                    initialAngleDeg = 45f, solutionAngleDeg = 45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 11, type = "PlaneMirror", color = "White", interactive = true,
                    size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-2.65f, 2.25f), solutionPos = new Vector2(-2.65f, 2.25f),
                    initialAngleDeg = -105f, solutionAngleDeg = -135f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 12, type = "PlaneMirror", color = "White", interactive = true,
                    size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(3.25f, -1.45f), solutionPos = new Vector2(3.25f, -1.45f),
                    initialAngleDeg = 15f, solutionAngleDeg = 45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                }
            },
            obstacles = Array.Empty<ObstacleData>(),
            switches = new[] {
                new SwitchData { id = 60, position = new Vector2(1.0f, 2.2f), size = new Vector2(.50f, .50f), requiredColor = "Cyan", mode = "Hold", blocksLaser = true }
            },
            gates = new[] {
                new GateData { id = 70, position = new Vector2(3.2f, .35f), openPosition = new Vector2(4.65f, .35f), size = new Vector2(1.15f, .24f), switchIds = new[] { 60 }, logic = "Any", speed = 3.6f }
            },
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(.25f, .35f), size = new Vector2(.58f, .58f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(3.2f, 2.85f), size = new Vector2(.60f, .60f), requiredColor = "Cyan", blocksLaser = true }
            }
        };
    }

    /// <summary>星穹秘境模式（12 关高难进阶：时空折跃、曲面光谱、暗域增能、星穹宗师；全部经解析与 RK4 数学验证）。</summary>
    public static class AstralModeCatalog
    {
        public const int Count = 12;

        private static readonly Vector2[] PrismTriangle = {
            new Vector2(-1.8f, 0f), new Vector2(1.8f, 0f), new Vector2(0f, 3.1177f)
        };
        private static readonly Vector2 Dir12Deg = new Vector2(Mathf.Cos(12f * Mathf.Deg2Rad), Mathf.Sin(12f * Mathf.Deg2Rad));

        public static LevelData Read(int index)
        {
            switch (Mathf.Clamp(index, 1, Count))
            {
                case 1: return BuildA01Portal();
                case 2: return BuildA02GravityLens();
                case 3: return BuildA03TwinPortals();
                case 4: return BuildA04CurvedMirror();
                case 5: return BuildA05PrismDispersion();
                case 6: return BuildA06SpectrumRecombine();
                case 7: return BuildA07BinaryGravityCanyon();
                case 8: return BuildA08AmplifierTopology();
                case 9: return BuildA09GravityDispersion();
                case 10: return BuildA10PortalDualLock();
                case 11: return BuildA11DarkWorkshop();
                default: return BuildA12GrandUnified();
            }
        }

        private static MovementData FullBench(bool canRotate = true) => new MovementData {
            moveMode = "Area", areaMin = new Vector2(-7.0f, -3.5f), areaMax = new Vector2(7.0f, 3.5f), canRotate = canRotate
        };

        private static LevelData BuildA01Portal() => new LevelData {
            id = 201, parMoves = 4, chapter = "时空折跃", title = "A01 · 虫洞折跃",
            tutorial = "借虫洞 #1 越过黑曜巨墙，再以分光镜同步开启闸门并引导青光命中纯青靶。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.3f, -2.0f), direction = Vector2.right, color = "Cyan", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-2.35f, -2.05f), solutionPos = new Vector2(-2.35f, -2.05f),
                    initialAngleDeg = 15f, solutionAngleDeg = 45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 11, type = "Portal", color = "White", interactive = false, linkId = 1, size = new Vector2(1.3f, .18f),
                    initialPos = new Vector2(-2.4f, 2.0f), solutionPos = new Vector2(-2.4f, 2.0f),
                    initialAngleDeg = 180f, solutionAngleDeg = 180f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 12, type = "Portal", color = "White", interactive = true, linkId = 1, size = new Vector2(1.3f, .18f),
                    initialPos = new Vector2(1.4f, 2.0f), solutionPos = new Vector2(1.4f, 2.0f),
                    initialAngleDeg = -135f, solutionAngleDeg = -90f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 13, type = "BeamSplitter", color = "White", interactive = true, size = new Vector2(1.3f, .12f),
                    initialPos = new Vector2(3.85f, 2.05f), solutionPos = new Vector2(3.85f, 2.05f),
                    initialAngleDeg = 105f, solutionAngleDeg = 135f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 14, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(3.75f, -2.35f), solutionPos = new Vector2(3.75f, -2.35f),
                    initialAngleDeg = -15f, solutionAngleDeg = -45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(-.45f, 0f), size = new Vector2(.38f, 7.6f) },
                new ObstacleData { id = 41, position = new Vector2(2.5f, -.3f), size = new Vector2(.36f, 2.4f) }
            },
            switches = new[] {
                new SwitchData { id = 60, position = new Vector2(5.9f, 2.0f), size = new Vector2(.52f, .52f), requiredColor = "Cyan", mode = "Hold", blocksLaser = true }
            },
            gates = new[] {
                new GateData { id = 70, position = new Vector2(3.8f, -.3f), openPosition = new Vector2(5.2f, -.3f), size = new Vector2(1.2f, .24f), switchIds = new[] { 60 }, logic = "Any", speed = 3.8f }
            },
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(1.4f, -1.6f), size = new Vector2(.58f, .58f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(5.9f, -2.3f), size = new Vector2(.64f, .64f), requiredColor = "Cyan", exactColor = true, blocksLaser = true }
            }
        };

        private static LevelData BuildA02GravityLens() => new LevelData {
            id = 202, parMoves = 4, chapter = "时空折跃", title = "A02 · 视界引力",
            tutorial = "沿轨道滑移左上镜，借黑洞引力弯折绕过黑曜墙，经右镜与青滤片击中纯青靶。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.6f, -2.5f), direction = Vector2.right, color = "White", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "PlaneMirror", color = "White", interactive = false, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-4.45f, -2.55f), solutionPos = new Vector2(-4.45f, -2.55f),
                    initialAngleDeg = 45f, solutionAngleDeg = 45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 11, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-4.55f, 2.65f), solutionPos = new Vector2(-4.55f, 1.93f),
                    initialAngleDeg = -120f, solutionAngleDeg = -135f,
                    constraints = new MovementData {
                        moveMode = "Rail", railStart = new Vector2(-4.55f, .65f), railEnd = new Vector2(-4.55f, 2.80f),
                        canRotate = true, useAngleLimit = true, minAngleDeg = -155f, maxAngleDeg = -115f
                    }
                },
                new OpticData {
                    id = 12, type = "GravityWell", color = "White", interactive = false, size = new Vector2(4.7f, 4.7f),
                    initialPos = new Vector2(0f, 0f), solutionPos = new Vector2(0f, 0f),
                    gravityStrength = .60f, eventHorizonRadius = .44f, influenceRadius = 2.35f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 13, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.45f, .14f),
                    initialPos = new Vector2(5.18f, -1.16f), solutionPos = new Vector2(5.18f, -1.16f),
                    initialAngleDeg = 5f, solutionAngleDeg = 28.5f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 14, type = "ColorFilter", color = "Cyan", interactive = true, size = new Vector2(1.25f, .12f),
                    initialPos = new Vector2(3.7f, .90f), solutionPos = new Vector2(5.15f, .90f),
                    initialAngleDeg = 0f, solutionAngleDeg = 0f,
                    constraints = new MovementData { moveMode = "Rail", railStart = new Vector2(3.5f, .90f), railEnd = new Vector2(6.2f, .90f), canRotate = false }
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(3.45f, 1.95f), size = new Vector2(.38f, 2.7f) }
            },
            switches = Array.Empty<SwitchData>(), gates = Array.Empty<GateData>(),
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(3.35f, -1.75f), size = new Vector2(.58f, .58f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(5.15f, 2.55f), size = new Vector2(.68f, .68f), requiredColor = "Cyan", exactColor = true, blocksLaser = true }
            }
        };

        private static LevelData BuildA03TwinPortals() => new LevelData {
            id = 203, parMoves = 6, chapter = "时空折跃", title = "A03 · 双虫洞迷阵",
            tutorial = "滤出纯红光跃入中室，分光开闸后借虫洞 #2 穿墙进入右室命中纯红靶。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.3f, -2.2f), direction = Vector2.right, color = "White", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-4.25f, -2.25f), solutionPos = new Vector2(-4.25f, -2.25f),
                    initialAngleDeg = 20f, solutionAngleDeg = 45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 11, type = "ColorFilter", color = "Red", interactive = true, size = new Vector2(1.2f, .12f),
                    initialPos = new Vector2(-5.6f, 0f), solutionPos = new Vector2(-4.3f, 0f),
                    initialAngleDeg = 0f, solutionAngleDeg = 0f,
                    constraints = new MovementData { moveMode = "Rail", railStart = new Vector2(-6.0f, 0f), railEnd = new Vector2(-3.1f, 0f), canRotate = false }
                },
                new OpticData {
                    id = 12, type = "Portal", color = "White", interactive = false, linkId = 1, size = new Vector2(1.25f, .18f),
                    initialPos = new Vector2(-4.3f, 2.2f), solutionPos = new Vector2(-4.3f, 2.2f),
                    initialAngleDeg = 180f, solutionAngleDeg = 180f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 13, type = "Portal", color = "White", interactive = true, linkId = 1, size = new Vector2(1.25f, .18f),
                    initialPos = new Vector2(-1.1f, 2.2f), solutionPos = new Vector2(-1.1f, 2.2f),
                    initialAngleDeg = -135f, solutionAngleDeg = -90f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 14, type = "BeamSplitter", color = "White", interactive = true, size = new Vector2(1.25f, .12f),
                    initialPos = new Vector2(.55f, 2.25f), solutionPos = new Vector2(.55f, 2.25f),
                    initialAngleDeg = 105f, solutionAngleDeg = 135f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 15, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(.55f, -2.05f), solutionPos = new Vector2(.55f, -2.05f),
                    initialAngleDeg = 15f, solutionAngleDeg = 45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 16, type = "Portal", color = "White", interactive = false, linkId = 2, size = new Vector2(1.25f, .18f),
                    initialPos = new Vector2(-1.1f, -2.0f), solutionPos = new Vector2(-1.1f, -2.0f),
                    initialAngleDeg = -90f, solutionAngleDeg = -90f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 17, type = "Portal", color = "White", interactive = true, linkId = 2, size = new Vector2(1.25f, .18f),
                    initialPos = new Vector2(3.5f, -2.0f), solutionPos = new Vector2(3.5f, -2.0f),
                    initialAngleDeg = -45f, solutionAngleDeg = 0f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 18, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(3.45f, 2.25f), solutionPos = new Vector2(3.45f, 2.25f),
                    initialAngleDeg = -105f, solutionAngleDeg = -135f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(-2.25f, 0f), size = new Vector2(.34f, 7.6f) },
                new ObstacleData { id = 41, position = new Vector2(2.25f, 0f), size = new Vector2(.34f, 7.6f) }
            },
            switches = new[] {
                new SwitchData { id = 60, position = new Vector2(1.72f, 2.2f), size = new Vector2(.48f, .48f), requiredColor = "Red", mode = "Hold", blocksLaser = true }
            },
            gates = new[] {
                new GateData { id = 70, position = new Vector2(3.5f, .1f), openPosition = new Vector2(5.0f, .1f), size = new Vector2(1.2f, .24f), switchIds = new[] { 60 }, logic = "Any", speed = 3.8f }
            },
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(-.6f, 0f), size = new Vector2(.56f, .56f), blocksLaser = true },
                new HazardData { id = 91, position = new Vector2(5.6f, -1.6f), size = new Vector2(.56f, .56f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(5.8f, 2.2f), size = new Vector2(.64f, .64f), requiredColor = "Red", exactColor = true, blocksLaser = true }
            }
        };

        private static LevelData BuildA04CurvedMirror() => new LevelData {
            id = 204, parMoves = 4, chapter = "曲面光谱", title = "A04 · 曲镜双脉",
            tutorial = "上下滑移右侧凹面镜改变反射曲率，穿缝触发开关并同步点亮黄、红双靶。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.3f, 1.4f), direction = Vector2.right, color = "Yellow", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "BeamSplitter", color = "White", interactive = true, size = new Vector2(1.25f, .12f),
                    initialPos = new Vector2(-4.25f, 1.45f), solutionPos = new Vector2(-4.25f, 1.45f),
                    initialAngleDeg = 110f, solutionAngleDeg = 135f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 11, type = "CurvedMirror", color = "White", interactive = true, size = new Vector2(2.6f, .16f),
                    initialPos = new Vector2(3.2f, 1.4f), solutionPos = new Vector2(3.2f, .60f),
                    initialAngleDeg = 90f, solutionAngleDeg = 90f, curvatureRadius = 3.2f, isConcave = true,
                    constraints = new MovementData { moveMode = "Rail", railStart = new Vector2(3.2f, -.25f), railEnd = new Vector2(3.2f, 2.0f), canRotate = false }
                },
                new OpticData {
                    id = 12, type = "ColorFilter", color = "Red", interactive = true, size = new Vector2(1.2f, .12f),
                    initialPos = new Vector2(-5.6f, -.6f), solutionPos = new Vector2(-4.3f, -.6f),
                    initialAngleDeg = 0f, solutionAngleDeg = 0f,
                    constraints = new MovementData { moveMode = "Rail", railStart = new Vector2(-6.0f, -.6f), railEnd = new Vector2(-3.0f, -.6f), canRotate = false }
                },
                new OpticData {
                    id = 13, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-4.35f, -2.55f), solutionPos = new Vector2(-4.35f, -2.55f),
                    initialAngleDeg = -15f, solutionAngleDeg = -45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(.2f, .55f), size = new Vector2(.34f, 1.15f) },
                new ObstacleData { id = 41, position = new Vector2(.2f, -1.55f), size = new Vector2(.34f, 1.35f) }
            },
            switches = new[] {
                new SwitchData { id = 60, position = new Vector2(-.95f, -.84f), size = new Vector2(.52f, .52f), requiredColor = "Yellow", mode = "Hold", blocksLaser = false }
            },
            gates = new[] {
                new GateData { id = 70, position = new Vector2(2.6f, -2.5f), openPosition = new Vector2(2.6f, -1.1f), size = new Vector2(.24f, 1.25f), switchIds = new[] { 60 }, logic = "Any", speed = 3.8f }
            },
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(-.95f, 2.35f), size = new Vector2(.56f, .56f), blocksLaser = true },
                new HazardData { id = 91, position = new Vector2(-2.2f, .15f), size = new Vector2(.56f, .56f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(-2.45f, -1.66f), size = new Vector2(.68f, .68f), requiredColor = "Yellow", exactColor = true, blocksLaser = true },
                new ReceiverData { id = 81, position = new Vector2(5.2f, -2.5f), size = new Vector2(.64f, .64f), requiredColor = "Red", exactColor = true, blocksLaser = true }
            }
        };

        private static LevelData BuildA05PrismDispersion() => new LevelData {
            id = 205, parMoves = 4, chapter = "曲面光谱", title = "A05 · 牛顿光谱",
            tutorial = "白光经色散棱镜分为红、绿、蓝三束，调节三面镜绕开危险核击中对应纯色靶。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.3f, .85f), direction = Dir12Deg, color = "White", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "RefractiveBlock", color = "White", interactive = false, polygon = PrismTriangle,
                    initialPos = new Vector2(-3.2f, -.3f), solutionPos = new Vector2(-3.2f, -.3f),
                    refractiveIndex = 1.54f, isDispersive = true, dispersionStrength = .09f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 11, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.2f, .14f),
                    initialPos = new Vector2(1.531f, -.283f), solutionPos = new Vector2(1.531f, -.283f),
                    initialAngleDeg = 1.5f, solutionAngleDeg = 26.5f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 12, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.2f, .14f),
                    initialPos = new Vector2(2.606f, -1.697f), solutionPos = new Vector2(2.606f, -1.697f),
                    initialAngleDeg = 30f, solutionAngleDeg = 5f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 13, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.2f, .14f),
                    initialPos = new Vector2(1.120f, -2.302f), solutionPos = new Vector2(1.120f, -2.302f),
                    initialAngleDeg = -55f, solutionAngleDeg = -25f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(3.7f, 2.2f), size = new Vector2(.34f, 1.8f) }
            },
            switches = Array.Empty<SwitchData>(), gates = Array.Empty<GateData>(),
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(4.8f, -.95f), size = new Vector2(.56f, .56f), blocksLaser = true },
                new HazardData { id = 91, position = new Vector2(.2f, 2.2f), size = new Vector2(.56f, .56f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(2.3f, 2.6f), size = new Vector2(.68f, .68f), requiredColor = "Red", exactColor = true, blocksLaser = true },
                new ReceiverData { id = 81, position = new Vector2(5.6f, .9f), size = new Vector2(.68f, .68f), requiredColor = "Green", exactColor = true, blocksLaser = true },
                new ReceiverData { id = 82, position = new Vector2(5.5f, -2.65f), size = new Vector2(.68f, .68f), requiredColor = "Blue", exactColor = true, blocksLaser = true }
            }
        };

        private static LevelData BuildA06SpectrumRecombine() => new LevelData {
            id = 206, parMoves = 6, chapter = "曲面光谱", title = "A06 · 光谱重聚",
            tutorial = "绿光开闸并击中纯绿靶，将色散分流的红、蓝双光重聚于纯洋红靶(红+蓝)。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.6f, .85f), direction = Dir12Deg, color = "White", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "RefractiveBlock", color = "White", interactive = false, polygon = PrismTriangle,
                    initialPos = new Vector2(-3.5f, -.3f), solutionPos = new Vector2(-3.5f, -.3f),
                    refractiveIndex = 1.54f, isDispersive = true, dispersionStrength = .09f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 11, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.15f, .14f),
                    initialPos = new Vector2(.722f, -.093f), solutionPos = new Vector2(.722f, -.093f),
                    initialAngleDeg = -7f, solutionAngleDeg = 18f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 12, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.15f, .14f),
                    initialPos = new Vector2(2.287f, 2.519f), solutionPos = new Vector2(2.287f, 2.519f),
                    initialAngleDeg = -144f, solutionAngleDeg = -169f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 13, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.15f, .14f),
                    initialPos = new Vector2(-.238f, -1.251f), solutionPos = new Vector2(-.238f, -1.251f),
                    initialAngleDeg = -53f, solutionAngleDeg = -33f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 14, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.15f, .14f),
                    initialPos = new Vector2(3.115f, -2.518f), solutionPos = new Vector2(3.115f, -2.518f),
                    initialAngleDeg = 37.5f, solutionAngleDeg = 12.5f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 15, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.15f, .14f),
                    initialPos = new Vector2(1.579f, -1.288f), solutionPos = new Vector2(1.579f, -1.288f),
                    initialAngleDeg = -47.5f, solutionAngleDeg = -17.5f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(2.9f, .35f), size = new Vector2(.36f, 2.0f) }
            },
            switches = new[] {
                new SwitchData { id = 60, position = new Vector2(3.693f, -1.393f), size = new Vector2(.50f, .50f), requiredColor = "Green", mode = "Hold", blocksLaser = false }
            },
            gates = new[] {
                new GateData { id = 70, position = new Vector2(3.859f, 1.364f), openPosition = new Vector2(4.959f, 2.564f), size = new Vector2(.30f, 1.15f), switchIds = new[] { 60 }, logic = "Any", speed = 3.8f }
            },
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(.6f, 2.2f), size = new Vector2(.54f, .54f), blocksLaser = true },
                new HazardData { id = 91, position = new Vector2(1.4f, -2.55f), size = new Vector2(.54f, .54f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(5.6f, .15f), size = new Vector2(.72f, .72f), requiredColor = "Magenta", exactColor = true, blocksLaser = true },
                new ReceiverData { id = 81, position = new Vector2(5.6f, -1.55f), size = new Vector2(.66f, .66f), requiredColor = "Green", exactColor = true, blocksLaser = true }
            }
        };

        private static LevelData BuildA07BinaryGravityCanyon() => new LevelData {
            id = 207, parMoves = 4, chapter = "暗域增能", title = "A07 · 双星引力峡谷",
            tutorial = "滑移左上镜令青光在双黑洞间划出 S 型弹道，穿过峡谷与增能晶体击中高能靶。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.7f, -2.3f), direction = Vector2.right, color = "Cyan", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-5.15f, -2.35f), solutionPos = new Vector2(-5.15f, -2.35f),
                    initialAngleDeg = 20f, solutionAngleDeg = 45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 11, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-5.25f, 2.35f), solutionPos = new Vector2(-5.25f, 1.40f),
                    initialAngleDeg = -115f, solutionAngleDeg = -135f,
                    constraints = new MovementData {
                        moveMode = "Rail", railStart = new Vector2(-5.25f, .60f), railEnd = new Vector2(-5.25f, 2.65f),
                        canRotate = true, useAngleLimit = true, minAngleDeg = -155f, maxAngleDeg = -115f
                    }
                },
                new OpticData {
                    id = 12, type = "GravityWell", color = "White", interactive = false, size = new Vector2(4.3f, 4.3f),
                    initialPos = new Vector2(-2.0f, -.25f), solutionPos = new Vector2(-2.0f, -.25f),
                    gravityStrength = .48f, eventHorizonRadius = .40f, influenceRadius = 2.15f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 13, type = "GravityWell", color = "White", interactive = false, size = new Vector2(4.3f, 4.3f),
                    initialPos = new Vector2(2.2f, .75f), solutionPos = new Vector2(2.2f, .75f),
                    gravityStrength = .48f, eventHorizonRadius = .40f, influenceRadius = 2.15f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 14, type = "EnergyAmplifier", color = "White", interactive = false, size = new Vector2(.80f, .80f),
                    initialPos = new Vector2(4.65f, -.82f), solutionPos = new Vector2(4.65f, -.82f),
                    amplificationFactor = 1.65f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 15, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.35f, .14f),
                    initialPos = new Vector2(5.85f, -.85f), solutionPos = new Vector2(5.85f, -.85f),
                    initialAngleDeg = 20f, solutionAngleDeg = 45.5f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(.1f, 2.25f), size = new Vector2(.36f, 2.2f) },
                new ObstacleData { id = 41, position = new Vector2(.1f, -1.95f), size = new Vector2(.36f, 2.2f) }
            },
            switches = Array.Empty<SwitchData>(), gates = Array.Empty<GateData>(),
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(-2.0f, 2.65f), size = new Vector2(.56f, .56f), blocksLaser = true },
                new HazardData { id = 91, position = new Vector2(3.5f, -2.55f), size = new Vector2(.56f, .56f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(5.8f, 2.35f), size = new Vector2(.72f, .72f), requiredColor = "Cyan", exactColor = true, minRequiredEnergy = 1.25f, blocksLaser = true }
            }
        };

        private static LevelData BuildA08AmplifierTopology() => new LevelData {
            id = 208, parMoves = 5, chapter = "暗域增能", title = "A08 · 增能拓扑",
            tutorial = "合理规划背包中两枚放大晶体在分光前后的摆放顺序，同时满足双靶高能要求。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.4f, 0f), direction = Vector2.right, color = "White", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "BeamSplitter", color = "White", interactive = true, size = new Vector2(1.3f, .12f),
                    initialPos = new Vector2(-.45f, -.05f), solutionPos = new Vector2(-.45f, -.05f),
                    initialAngleDeg = 20f, solutionAngleDeg = 45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 11, type = "ColorFilter", color = "Red", interactive = false, size = new Vector2(1.2f, .12f),
                    initialPos = new Vector2(2.5f, 0f), solutionPos = new Vector2(2.5f, 0f),
                    initialAngleDeg = 90f, solutionAngleDeg = 90f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 12, type = "ColorFilter", color = "Blue", interactive = false, size = new Vector2(1.2f, .12f),
                    initialPos = new Vector2(1.8f, 2.3f), solutionPos = new Vector2(1.8f, 2.3f),
                    initialAngleDeg = 90f, solutionAngleDeg = 90f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 13, type = "PlaneMirror", color = "White", interactive = true, fromInventory = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-3.8f, 2.3f), solutionPos = new Vector2(-.55f, 2.35f),
                    initialAngleDeg = 0f, solutionAngleDeg = -135f,
                    constraints = FullBench(true)
                },
                new OpticData {
                    id = 14, type = "EnergyAmplifier", color = "White", interactive = true, fromInventory = true, size = new Vector2(.74f, .74f),
                    initialPos = new Vector2(-3.8f, -2.1f), solutionPos = new Vector2(-3.4f, 0f),
                    initialAngleDeg = 0f, solutionAngleDeg = 0f, amplificationFactor = 1.65f,
                    constraints = FullBench(false)
                },
                new OpticData {
                    id = 15, type = "EnergyAmplifier", color = "White", interactive = true, fromInventory = true, size = new Vector2(.74f, .74f),
                    initialPos = new Vector2(1.2f, -2.1f), solutionPos = new Vector2(3.5f, 2.3f),
                    initialAngleDeg = 0f, solutionAngleDeg = 0f, amplificationFactor = 1.65f,
                    constraints = FullBench(false)
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(2.5f, 1.15f), size = new Vector2(3.2f, .34f) }
            },
            switches = Array.Empty<SwitchData>(), gates = Array.Empty<GateData>(),
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(-.5f, -2.1f), size = new Vector2(.58f, .58f), blocksLaser = true },
                new HazardData { id = 91, position = new Vector2(3.6f, -2.0f), size = new Vector2(.58f, .58f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(5.6f, 0f), size = new Vector2(.66f, .66f), requiredColor = "Red", exactColor = true, minRequiredEnergy = .75f, blocksLaser = true },
                new ReceiverData { id = 81, position = new Vector2(5.6f, 2.3f), size = new Vector2(.66f, .66f), requiredColor = "Blue", exactColor = true, minRequiredEnergy = 1.18f, blocksLaser = true }
            }
        };

        private static LevelData BuildA09GravityDispersion() => new LevelData {
            id = 209, parMoves = 5, chapter = "暗域增能", title = "A09 · 引力色散",
            tutorial = "拖动中央黑洞核心将红光上折击中纯红靶，再调准绿光开闸并引导蓝光穿门。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.6f, .75f), direction = Dir12Deg, color = "White", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "RefractiveBlock", color = "White", interactive = false, polygon = PrismTriangle,
                    initialPos = new Vector2(-3.5f, -.4f), solutionPos = new Vector2(-3.5f, -.4f),
                    refractiveIndex = 1.54f, isDispersive = true, dispersionStrength = .09f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 12, type = "GravityWell", color = "White", interactive = true, size = new Vector2(3.7f, 3.7f),
                    initialPos = new Vector2(1.6f, 1.45f), solutionPos = new Vector2(1.6f, 1.00f),
                    gravityStrength = .58f, eventHorizonRadius = .40f, influenceRadius = 1.85f,
                    constraints = new MovementData { moveMode = "Rail", railStart = new Vector2(1.6f, .55f), railEnd = new Vector2(1.6f, 1.85f), canRotate = false }
                },
                new OpticData {
                    id = 13, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.2f, .14f),
                    initialPos = new Vector2(1.482f, -1.331f), solutionPos = new Vector2(1.482f, -1.331f),
                    initialAngleDeg = -40f, solutionAngleDeg = -15f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 14, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.2f, .14f),
                    initialPos = new Vector2(-.142f, -1.447f), solutionPos = new Vector2(-.142f, -1.447f),
                    initialAngleDeg = -12f, solutionAngleDeg = -37f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 15, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.2f, .14f),
                    initialPos = new Vector2(2.182f, -2.718f), solutionPos = new Vector2(2.182f, -2.718f),
                    initialAngleDeg = -39.5f, solutionAngleDeg = -14.5f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(4.2f, .25f), size = new Vector2(.34f, 1.3f) }
            },
            switches = new[] {
                new SwitchData { id = 60, position = new Vector2(3.5f, -1.263f), size = new Vector2(.50f, .50f), requiredColor = "Green", mode = "Hold", blocksLaser = false }
            },
            gates = new[] {
                new GateData { id = 70, position = new Vector2(4.0f, -2.65f), openPosition = new Vector2(4.0f, -3.70f), size = new Vector2(.26f, 1.05f), switchIds = new[] { 60 }, logic = "Any", speed = 3.8f }
            },
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(-.6f, 2.3f), size = new Vector2(.56f, .56f), blocksLaser = true },
                new HazardData { id = 91, position = new Vector2(4.1f, 2.55f), size = new Vector2(.54f, .54f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(5.4f, 2.32f), size = new Vector2(.72f, .72f), requiredColor = "Red", exactColor = true, blocksLaser = true },
                new ReceiverData { id = 81, position = new Vector2(5.5f, -1.263f), size = new Vector2(.66f, .66f), requiredColor = "Green", exactColor = true, blocksLaser = true },
                new ReceiverData { id = 82, position = new Vector2(5.5f, -2.65f), size = new Vector2(.66f, .66f), requiredColor = "Blue", exactColor = true, blocksLaser = true }
            }
        };

        private static LevelData BuildA10PortalDualLock() => new LevelData {
            id = 210, parMoves = 9, chapter = "星穹宗师", title = "A10 · 虫洞双锁密室",
            tutorial = "红、绿光各自点亮同色开关开启双锁闸门，经虫洞与增能晶体汇合于纯黄高能靶。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.4f, 2.2f), direction = Vector2.right, color = "Red", energy = 1f },
                new EmitterData { id = 2, position = new Vector2(-6.4f, -.5f), direction = Vector2.right, color = "Green", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-2.35f, 2.25f), solutionPos = new Vector2(-2.35f, 2.25f),
                    initialAngleDeg = 105f, solutionAngleDeg = 135f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 11, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-2.45f, -1.95f), solutionPos = new Vector2(-2.45f, -1.95f),
                    initialAngleDeg = -15f, solutionAngleDeg = -45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 12, type = "Portal", color = "White", interactive = false, linkId = 1, size = new Vector2(1.25f, .18f),
                    initialPos = new Vector2(-.4f, -1.9f), solutionPos = new Vector2(-.4f, -1.9f),
                    initialAngleDeg = 90f, solutionAngleDeg = 90f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 13, type = "Portal", color = "White", interactive = true, linkId = 1, size = new Vector2(1.25f, .18f),
                    initialPos = new Vector2(2.2f, 2.1f), solutionPos = new Vector2(2.2f, 2.1f),
                    initialAngleDeg = -135f, solutionAngleDeg = -90f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 14, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(5.25f, 2.15f), solutionPos = new Vector2(5.25f, 2.15f),
                    initialAngleDeg = 105f, solutionAngleDeg = 135f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 15, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-4.25f, -.45f), solutionPos = new Vector2(-4.25f, -.45f),
                    initialAngleDeg = 105f, solutionAngleDeg = 135f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 16, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(-4.35f, -2.85f), solutionPos = new Vector2(-4.35f, -2.85f),
                    initialAngleDeg = -20f, solutionAngleDeg = -45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 17, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(2.75f, -2.85f), solutionPos = new Vector2(2.75f, -2.85f),
                    initialAngleDeg = 20f, solutionAngleDeg = 45f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 18, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.3f, .14f),
                    initialPos = new Vector2(2.65f, -1.15f), solutionPos = new Vector2(2.65f, -1.15f),
                    initialAngleDeg = -105f, solutionAngleDeg = -135f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 19, type = "EnergyAmplifier", color = "White", interactive = true, size = new Vector2(.72f, .72f),
                    initialPos = new Vector2(3.9f, .4f), solutionPos = new Vector2(3.9f, -1.2f),
                    initialAngleDeg = 0f, solutionAngleDeg = 0f, amplificationFactor = 1.65f,
                    constraints = new MovementData { moveMode = "Rail", railStart = new Vector2(3.9f, -2.2f), railEnd = new Vector2(3.9f, .8f), canRotate = false }
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(.9f, .65f), size = new Vector2(.36f, 5.2f) }
            },
            switches = new[] {
                new SwitchData { id = 60, position = new Vector2(-2.4f, .35f), size = new Vector2(.50f, .50f), requiredColor = "Red", mode = "Hold", blocksLaser = false },
                new SwitchData { id = 61, position = new Vector2(.5f, -2.8f), size = new Vector2(.50f, .50f), requiredColor = "Green", mode = "Hold", blocksLaser = false }
            },
            gates = new[] {
                new GateData { id = 70, position = new Vector2(5.2f, .55f), openPosition = new Vector2(6.5f, .55f), size = new Vector2(1.25f, .24f), switchIds = new[] { 60, 61 }, logic = "All", speed = 3.8f }
            },
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(-.6f, 2.1f), size = new Vector2(.56f, .56f), blocksLaser = true },
                new HazardData { id = 91, position = new Vector2(2.4f, .3f), size = new Vector2(.56f, .56f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(5.2f, -1.2f), size = new Vector2(.68f, .68f), requiredColor = "Yellow", exactColor = true, minRequiredEnergy = 2.10f, blocksLaser = true }
            }
        };

        private static LevelData BuildA11DarkWorkshop() => new LevelData {
            id = 211, parMoves = 6, chapter = "星穹宗师", title = "A11 · 暗域星穹工坊",
            tutorial = "从下方星穹背包投放元件，联动黑洞与虫洞绕过三枚危险核，点亮双纯色高能靶。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.5f, 1.9f), direction = Vector2.right, color = "White", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "GravityWell", color = "White", interactive = false, size = new Vector2(4.7f, 4.7f),
                    initialPos = new Vector2(0f, 0f), solutionPos = new Vector2(0f, 0f),
                    gravityStrength = .60f, eventHorizonRadius = .44f, influenceRadius = 2.35f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 11, type = "Portal", color = "White", interactive = false, linkId = 1, size = new Vector2(1.2f, .18f),
                    initialPos = new Vector2(1.2f, -2.15f), solutionPos = new Vector2(1.2f, -2.15f),
                    initialAngleDeg = 90f, solutionAngleDeg = 90f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 12, type = "Portal", color = "White", interactive = false, linkId = 1, size = new Vector2(1.2f, .18f),
                    initialPos = new Vector2(3.5f, -2.65f), solutionPos = new Vector2(3.5f, -2.65f),
                    initialAngleDeg = -90f, solutionAngleDeg = -90f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 17, type = "ColorFilter", color = "Cyan", interactive = false, size = new Vector2(1.2f, .12f),
                    initialPos = new Vector2(4.7f, .90f), solutionPos = new Vector2(4.7f, .90f),
                    initialAngleDeg = 0f, solutionAngleDeg = 0f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 18, type = "ColorFilter", color = "Red", interactive = false, size = new Vector2(1.2f, .12f),
                    initialPos = new Vector2(-.8f, -2.15f), solutionPos = new Vector2(-.8f, -2.15f),
                    initialAngleDeg = 90f, solutionAngleDeg = 90f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                // 4 件星穹背包元件：初始投放点远离解，鼓励玩家自主规划
                new OpticData {
                    id = 13, type = "EnergyAmplifier", color = "White", interactive = true, fromInventory = true, size = new Vector2(.72f, .72f),
                    initialPos = new Vector2(-5.5f, -2.6f), solutionPos = new Vector2(-4.6f, 1.9f),
                    initialAngleDeg = 0f, solutionAngleDeg = 0f, amplificationFactor = 1.65f,
                    constraints = FullBench(false)
                },
                new OpticData {
                    id = 14, type = "BeamSplitter", color = "White", interactive = true, fromInventory = true, size = new Vector2(1.25f, .12f),
                    initialPos = new Vector2(-4.1f, -2.6f), solutionPos = new Vector2(-2.75f, 1.95f),
                    initialAngleDeg = 15f, solutionAngleDeg = 135f,
                    constraints = FullBench(true)
                },
                new OpticData {
                    id = 15, type = "PlaneMirror", color = "White", interactive = true, fromInventory = true, size = new Vector2(1.35f, .14f),
                    initialPos = new Vector2(1.4f, 2.6f), solutionPos = new Vector2(4.733f, -.858f),
                    initialAngleDeg = 0f, solutionAngleDeg = 28.5f,
                    constraints = FullBench(true)
                },
                new OpticData {
                    id = 16, type = "PlaneMirror", color = "White", interactive = true, fromInventory = true, size = new Vector2(1.25f, .14f),
                    initialPos = new Vector2(-1.6f, 2.6f), solutionPos = new Vector2(-2.85f, -2.20f),
                    initialAngleDeg = 0f, solutionAngleDeg = -45f,
                    constraints = FullBench(true)
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(3.25f, 1.95f), size = new Vector2(.36f, 2.5f) },
                new ObstacleData { id = 41, position = new Vector2(2.35f, -2.25f), size = new Vector2(.36f, 2.4f) }
            },
            switches = Array.Empty<SwitchData>(), gates = Array.Empty<GateData>(),
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(-4.8f, -.7f), size = new Vector2(.56f, .56f), blocksLaser = true },
                new HazardData { id = 91, position = new Vector2(3.1f, -1.2f), size = new Vector2(.54f, .54f), blocksLaser = true },
                new HazardData { id = 92, position = new Vector2(6.1f, .9f), size = new Vector2(.54f, .54f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(4.7f, 2.55f), size = new Vector2(.68f, .68f), requiredColor = "Cyan", exactColor = true, minRequiredEnergy = .72f, blocksLaser = true },
                new ReceiverData { id = 81, position = new Vector2(5.9f, -2.65f), size = new Vector2(.66f, .66f), requiredColor = "Red", exactColor = true, minRequiredEnergy = .72f, blocksLaser = true }
            }
        };

        private static LevelData BuildA12GrandUnified() => new LevelData {
            id = 212, parMoves = 7, chapter = "星穹宗师", title = "A12 · 大统一光阵",
            tutorial = "拖动黑洞导引红光入虫洞并增能，绿光开闸中靶，蓝光经凹面镜折返命中三原色靶。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.6f, .75f), direction = Dir12Deg, color = "White", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "RefractiveBlock", color = "White", interactive = false, polygon = PrismTriangle,
                    initialPos = new Vector2(-3.5f, -.4f), solutionPos = new Vector2(-3.5f, -.4f),
                    refractiveIndex = 1.54f, isDispersive = true, dispersionStrength = .09f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 12, type = "GravityWell", color = "White", interactive = true, size = new Vector2(3.7f, 3.7f),
                    initialPos = new Vector2(1.6f, 1.40f), solutionPos = new Vector2(1.6f, 1.00f),
                    gravityStrength = .58f, eventHorizonRadius = .40f, influenceRadius = 1.85f,
                    constraints = new MovementData { moveMode = "Rail", railStart = new Vector2(1.6f, .55f), railEnd = new Vector2(1.6f, 1.85f), canRotate = false }
                },
                new OpticData {
                    id = 13, type = "Portal", color = "White", interactive = false, linkId = 1, size = new Vector2(1.45f, .18f),
                    initialPos = new Vector2(5.05f, 2.034f), solutionPos = new Vector2(5.05f, 2.034f),
                    initialAngleDeg = 129.4f, solutionAngleDeg = 129.4f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                },
                new OpticData {
                    id = 14, type = "Portal", color = "White", interactive = true, linkId = 1, size = new Vector2(1.25f, .18f),
                    initialPos = new Vector2(-5.6f, -2.55f), solutionPos = new Vector2(-5.6f, -2.55f),
                    initialAngleDeg = -45f, solutionAngleDeg = -90f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 15, type = "EnergyAmplifier", color = "White", interactive = true, fromInventory = true, size = new Vector2(.72f, .72f),
                    initialPos = new Vector2(-5.4f, 2.5f), solutionPos = new Vector2(-3.6f, -2.55f),
                    initialAngleDeg = 0f, solutionAngleDeg = 0f, amplificationFactor = 1.65f,
                    constraints = FullBench(false)
                },
                new OpticData {
                    id = 16, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.15f, .14f),
                    initialPos = new Vector2(1.482f, -1.331f), solutionPos = new Vector2(1.482f, -1.331f),
                    initialAngleDeg = -40f, solutionAngleDeg = -15f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 17, type = "PlaneMirror", color = "White", interactive = true, size = new Vector2(1.15f, .14f),
                    initialPos = new Vector2(.723f, -2.303f), solutionPos = new Vector2(.723f, -2.303f),
                    initialAngleDeg = 2.5f, solutionAngleDeg = -22.5f,
                    constraints = new MovementData { moveMode = "Locked", canRotate = true }
                },
                new OpticData {
                    id = 18, type = "CurvedMirror", color = "White", interactive = true, size = new Vector2(2.2f, .16f),
                    initialPos = new Vector2(5.5f, -2.05f), solutionPos = new Vector2(5.5f, -2.60f),
                    initialAngleDeg = 90f, solutionAngleDeg = 90f, curvatureRadius = 2.8f, isConcave = true,
                    constraints = new MovementData { moveMode = "Rail", railStart = new Vector2(5.5f, -3.10f), railEnd = new Vector2(5.5f, -1.75f), canRotate = false }
                }
            },
            obstacles = new[] {
                new ObstacleData { id = 40, position = new Vector2(-3.6f, -1.35f), size = new Vector2(4.4f, .32f) },
                new ObstacleData { id = 41, position = new Vector2(4.2f, .25f), size = new Vector2(.34f, 1.25f) }
            },
            switches = new[] {
                new SwitchData { id = 60, position = new Vector2(3.2f, -1.263f), size = new Vector2(.50f, .50f), requiredColor = "Green", mode = "Hold", blocksLaser = false }
            },
            gates = new[] {
                new GateData { id = 70, position = new Vector2(4.2f, -2.24f), openPosition = new Vector2(4.2f, -.55f), size = new Vector2(.24f, .85f), switchIds = new[] { 60 }, logic = "Any", speed = 3.8f }
            },
            hazards = new[] {
                new HazardData { id = 90, position = new Vector2(-.6f, 2.3f), size = new Vector2(.54f, .54f), blocksLaser = true },
                new HazardData { id = 91, position = new Vector2(3.65f, 2.65f), size = new Vector2(.52f, .52f), blocksLaser = true }
            },
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(-1.5f, -2.55f), size = new Vector2(.66f, .66f), requiredColor = "Red", exactColor = true, minRequiredEnergy = 1.15f, blocksLaser = true },
                new ReceiverData { id = 81, position = new Vector2(5.7f, -1.263f), size = new Vector2(.64f, .64f), requiredColor = "Green", exactColor = true, blocksLaser = true },
                new ReceiverData { id = 82, position = new Vector2(2.3f, -3.07f), size = new Vector2(.72f, .72f), requiredColor = "Blue", exactColor = true, blocksLaser = true }
            }
        };
    }

    /// <summary>无尽模式程序化关卡生成器：基于正向几何折线生成 100% 保证可解的递增难度随机关卡。</summary>
    public static class EndlessLevelGenerator
    {
        private static readonly string[] Colors = { "Red", "Cyan", "Green", "Yellow", "Magenta" };

        public static LevelData Generate(int streak, int seed)
        {
            var rng = new System.Random(seed ^ (streak * 7919 + 31337));
            int bounces = Mathf.Clamp(2 + streak / 2, 2, 5);
            string color = Colors[rng.Next(Colors.Length)];
            bool useFilter = streak >= 2;
            string emitColor = useFilter ? "White" : color;

            // 构建垂直-水平交替的无自交锯齿光路（坐标严格控制在光学台安全区内）
            var waypoints = new List<Vector2>();
            float startX = -6.2f;
            float curY = (float)(rng.NextDouble() * 4.4 - 2.2);
            curY = Mathf.Round(curY * 2f) * .5f;
            waypoints.Add(new Vector2(startX, curY));

            float stepX = 11.4f / (bounces + 1);
            float curX = startX;
            for (int i = 0; i < bounces; i++)
            {
                if (i % 2 == 0)
                {
                    curX += stepX * (0.95f + (float)rng.NextDouble() * 0.25f);
                    curX = Mathf.Clamp(Mathf.Round(curX * 4f) * .25f, -4.5f, 5.2f);
                    waypoints.Add(new Vector2(curX, curY));
                }
                else
                {
                    float nextY = curY >= 0f ? -1.4f - (float)rng.NextDouble() * 1.4f : 1.4f + (float)rng.NextDouble() * 1.4f;
                    curY = Mathf.Clamp(Mathf.Round(nextY * 4f) * .25f, -2.9f, 2.9f);
                    waypoints.Add(new Vector2(curX, curY));
                }
            }
            Vector2 endPoint = bounces % 2 == 1
                ? new Vector2(curX, curY >= 0 ? -2.6f : 2.6f)
                : new Vector2(Mathf.Min(6.1f, curX + 2.4f), curY);
            waypoints.Add(endPoint);

            var optics = new List<OpticData>();
            int nextId = 10;
            for (int i = 1; i < waypoints.Count - 1; i++)
            {
                Vector2 dirIn = (waypoints[i] - waypoints[i - 1]).normalized;
                Vector2 dirOut = (waypoints[i + 1] - waypoints[i]).normalized;
                Vector2 normal = (-dirIn + dirOut).normalized;
                float solAngle = Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg - 90f;
                solAngle = Mathf.Round(solAngle / 5f) * 5f;
                Vector2 center = waypoints[i] - normal * 0.07f;
                float initAngle = solAngle + (rng.Next(2) == 0 ? 30f : -30f);
                bool railMove = i == 1 && streak >= 1;
                Vector2 railDir = Mathf.Abs(dirIn.x) > 0.5f ? Vector2.right : Vector2.up;
                Vector2 initPos = railMove ? center + railDir * (rng.Next(2) == 0 ? .85f : -.85f) : center;
                initPos = new Vector2(Mathf.Clamp(initPos.x, -6.5f, 6.5f), Mathf.Clamp(initPos.y, -3.2f, 3.2f));
                optics.Add(new OpticData {
                    id = nextId++, type = "PlaneMirror", color = "White", interactive = true,
                    size = new Vector2(1.27f, .14f),
                    initialPos = initPos, solutionPos = center,
                    initialAngleDeg = initAngle, solutionAngleDeg = solAngle,
                    constraints = railMove
                        ? new MovementData { moveMode = "Rail", railStart = center - railDir * 1.4f, railEnd = center + railDir * 1.4f, canRotate = true }
                        : new MovementData { moveMode = "Locked", canRotate = true }
                });
            }

            if (useFilter)
            {
                Vector2 mid = (waypoints[waypoints.Count - 2] + waypoints[waypoints.Count - 1]) * .5f;
                Vector2 segDir = (waypoints[waypoints.Count - 1] - waypoints[waypoints.Count - 2]).normalized;
                float fAngle = Mathf.Abs(segDir.x) > .5f ? 90f : 0f;
                optics.Add(new OpticData {
                    id = nextId++, type = "ColorFilter", color = color, interactive = false,
                    size = new Vector2(1.15f, .12f), initialPos = mid, solutionPos = mid,
                    initialAngleDeg = fAngle, solutionAngleDeg = fAngle,
                    constraints = new MovementData { moveMode = "Locked", canRotate = false }
                });
            }

            // 在安全远离参考折线的空白处放置 1~2 枚危险核增加解谜张力
            var hazards = new List<HazardData>();
            int hazardCount = Mathf.Clamp(streak / 2, 0, 2);
            for (int h = 0; h < hazardCount; h++)
            {
                for (int tries = 0; tries < 24; tries++)
                {
                    Vector2 cand = new Vector2((float)(rng.NextDouble() * 9.0 - 4.5), (float)(rng.NextDouble() * 5.2 - 2.6));
                    if (DistanceToPolyline(cand, waypoints) < 1.15f) continue;
                    hazards.Add(new HazardData { id = 90 + h, position = cand, size = new Vector2(.56f, .56f), blocksLaser = true });
                    break;
                }
            }

            return new LevelData {
                id = 300 + streak, parMoves = optics.Count + (streak >= 1 ? 1 : 0),
                chapter = "无尽挑战", title = $"无尽第 {streak + 1} 轮 · {bounces}折光阵",
                tutorial = useFilter
                    ? $"程序化生成第 {streak + 1} 关：完成 {bounces} 次反射并经滤片匹配纯色靶心（当前连胜 {streak}）。"
                    : $"程序化生成第 {streak + 1} 关：规划 {bounces} 次反射路径避开危险核（当前连胜 {streak}）。",
                emitters = new[] {
                    new EmitterData { id = 1, position = waypoints[0], direction = (waypoints[1] - waypoints[0]).normalized, color = emitColor, energy = 1f }
                },
                optics = optics.ToArray(),
                obstacles = Array.Empty<ObstacleData>(), switches = Array.Empty<SwitchData>(),
                gates = Array.Empty<GateData>(), hazards = hazards.ToArray(),
                receivers = new[] {
                    new ReceiverData { id = 80, position = endPoint, size = new Vector2(.62f, .62f), requiredColor = color, exactColor = useFilter, blocksLaser = true }
                }
            };
        }

        private static float DistanceToPolyline(Vector2 p, List<Vector2> pts)
        {
            float best = float.MaxValue;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1], ab = b - a;
                float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }
    }
}
