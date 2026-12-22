// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>游戏运行模式枚举（复用 Gameplay 场景，保持 3 场景 BuildSettings 契约稳定）。</summary>
    public enum PlayModeKind { Campaign, Tutorial, Voyage, Endless, Editor, Trial, Sanctuary3D, FluidCraft, KineticCity, ShadowTide }

    /// <summary>九课训练营。练习独立结算，不影响 26 个正式关位。</summary>
    public static partial class TutorialAcademyCatalog
    {
        public const int Count = 9;

        public static LevelData Read(int index)
        {
            switch (Mathf.Clamp(index, 1, Count))
            {
                case 1: return BuildT01();
                case 2: return BuildT02();
                case 3: return BuildT03();
                case 4: return Fork();
                case 5: return PortalLesson();
                case 6: return Supplies();
                case 7: return HiddenBeam();
                default: return FieldTraining(Mathf.Clamp(index,8,Count));
            }
        }

        private static LevelData BuildT01() => new LevelData {
            id = 101, parMoves = 1, chapter = "新手训练营", title = "T01 · 反射启蒙",
            tutorial = "选中中央的平面镜，转动镜面，让红光照亮上方的接收器。",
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
            id = 102, parMoves = 1, chapter = "新手训练营", title = "T02 · 轨道与滤色",
            tutorial = "下方的接收器只接受纯红光。沿轨道把红色滤色片拖入白光的路径。",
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
            tutorial = "用左上方的镜子照亮开关。再转动右下方的镜子，让青光避开危险核，穿过闸门。",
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

    /// <summary>基础模式的十二套秘境布局。保留原始编号以兼容旧档，显示顺序由 CampaignLayout 映射。</summary>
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
            tutorial = "青光穿过虫洞后，分成两束。一束持续照亮光学开关，另一束穿过闸门照亮接收器。",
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
            tutorial = "沿轨道移动左上方的镜子，利用黑洞引力让白光绕过隔墙。再用右侧的镜子把光反射到青色滤色片上。",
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
            id = 203, parMoves = 7, chapter = "时空折跃", title = "A03 · 双虫洞迷阵",
            tutorial = "滤出红光，让它经第一对虫洞进入中央区域。用分光镜分出一路开闸，另一路经第二对虫洞到达右侧。",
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
            tutorial = "上下移动右侧的曲面镜，让黄光穿过狭缝，照亮光学开关和黄色接收器。另一路滤出红光穿过闸门。",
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
            tutorial = "棱镜将白光分成红、绿、蓝三束。转动三面镜子，让各束光避开危险核，照亮同色接收器。",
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
            tutorial = "用绿光打开闸门并照亮绿色接收器。让红光和蓝光在另一个接收器处合成品红光。",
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
            tutorial = "移动左上方的镜子，让青光在两个黑洞间沿 S 形光路穿过峡谷。用放大晶体增强光束，再照亮接收器。",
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
            tutorial = "从背包投放平面镜和两枚放大晶体。试试把晶体放在分光镜前后，满足红、蓝两个接收器的能量要求。",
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
                    initialPos = new Vector2(3.02f, 3.26f), solutionPos = new Vector2(3.5f, 2.3f),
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
            tutorial = "拖动黑洞，让红光弯向右上方的接收器。用绿光打开闸门，让蓝光穿过闸门。三束光都要照亮同色接收器。",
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
            tutorial = "用红光和绿光分别照亮同色开关。让红光穿过虫洞，用放大晶体增强绿光，再让两束光在接收器处合成黄光。",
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
            id = 211, parMoves = 7, chapter = "星穹宗师", title = "A11 · 暗域星穹工坊",
            tutorial = "从背包投放元件，利用黑洞引力和虫洞避开三枚危险核。让青色和红色接收器同时获得足够的能量。",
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
                    initialPos = new Vector2(-5.58f, .27f), solutionPos = new Vector2(-4.6f, 1.9f),
                    initialAngleDeg = 0f, solutionAngleDeg = 0f, amplificationFactor = 1.65f,
                    constraints = FullBench(false)
                },
                new OpticData {
                    id = 14, type = "BeamSplitter", color = "White", interactive = true, fromInventory = true, size = new Vector2(1.25f, .12f),
                    initialPos = new Vector2(-2.67f, -.58f), solutionPos = new Vector2(-2.75f, 1.95f),
                    initialAngleDeg = 15f, solutionAngleDeg = 135f,
                    constraints = FullBench(true)
                },
                new OpticData {
                    id = 15, type = "PlaneMirror", color = "White", interactive = true, fromInventory = true, size = new Vector2(1.35f, .14f),
                    initialPos = new Vector2(6.03f, -.35f), solutionPos = new Vector2(4.733f, -.858f),
                    initialAngleDeg = 0f, solutionAngleDeg = 28.5f,
                    constraints = FullBench(true)
                },
                new OpticData {
                    id = 16, type = "PlaneMirror", color = "White", interactive = true, fromInventory = true, size = new Vector2(1.25f, .14f),
                    initialPos = new Vector2(-3.55f, -3.14f), solutionPos = new Vector2(-2.85f, -2.20f),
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
            tutorial = "移动黑洞，把红光引入虫洞，再用放大晶体增强红光。绿光开闸后，让蓝光穿过闸门，经曲面镜折返。",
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
                    initialPos = new Vector2(-2.47f, -3.33f), solutionPos = new Vector2(-3.6f, -2.55f),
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
                    id = 18, type = "CurvedMirror", color = "White", interactive = true, size = new Vector2(1.80f, .16f),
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
                new ReceiverData { id = 81, position = new Vector2(6.14f, -1.263f), size = new Vector2(.64f, .64f), requiredColor = "Green", exactColor = true, blocksLaser = true },
                new ReceiverData { id = 82, position = new Vector2(2.3f, -3.07f), size = new Vector2(.72f, .72f), requiredColor = "Blue", exactColor = true, blocksLaser = true }
            }
        };
    }
}
