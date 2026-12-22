// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>右侧属性检查器。编辑时设置机构参数与试玩约束，试玩时只读。</summary>
    public sealed partial class LevelEditorController
    {
        private Text selectionTitle, instructions, parLabel;
        private Button firstProperty, secondProperty, minusPar, plusPar;
        private static readonly LaserColor[] Colors = {
            LaserColor.None, LaserColor.White, LaserColor.Red, LaserColor.Green, LaserColor.Blue,
            LaserColor.Cyan, LaserColor.Yellow, LaserColor.Magenta
        };

        private void BuildInspector(Transform rail)
        {
            inspector = GlassPanel(rail, "Workshop properties", 24, 652, 356, 266, new Color32(16, 29, 54, 230), Line);
            selectionTitle = Label(inspector, "", 18, 10, 320, 37, 21, Gold, TextAnchor.MiddleLeft, true);
            instructions = Label(inspector, "", 18, 49, 320, 61, 18, Muted);
            firstProperty = Control(inspector, "Primary", "", 16, 121, 158, null);
            secondProperty = Control(inspector, "Secondary", "", 182, 121, 158, null);
            Box(inspector, "Par rule", 16, 186, 324, 1, Line, false);
            AstralGraphic.Draw(inspector, "Par star", AstralGraphic.Motif.Star, 16, 210, 27, 27, Gold);
            parLabel = Label(inspector, "", 50, 200, 170, 46, 18, White);
            minusPar = Control(inspector, "Minus", "−", 228, 200, 52, () => ChangePar(-1), 21);
            plusPar = Control(inspector, "Plus", "+", 288, 200, 52, () => ChangePar(1), 21);
        }

        private void ChangePar(int delta)
        {
            if (playTestMode) return;
            int par = Mathf.Clamp(loader.Current.parMoves + delta, 1, 99);
            loader.Current.parMoves = simulation.Rules.ParMoves = par;
            ShowProperties(simulation.Selected);
        }

        private static void Property(Button button, string text, UnityAction action)
        {
            button.onClick.RemoveAllListeners();
            if (action != null) button.onClick.AddListener(action);
            button.interactable = action != null;
            var label = button.GetComponentInChildren<Text>(true);
            label.text = text;
            label.color = action != null ? White : Muted;
        }

        private static string NextColor(string raw, bool allowAny)
        {
            int index = Array.IndexOf(Colors, LevelCatalog.ColorOf(raw, LaserColor.None));
            return Colors[index + 1 < Colors.Length ? index + 1 : allowAny ? 0 : 1].ToString();
        }

        private static string ColorName(string raw)
        {
            var color = LevelCatalog.ColorOf(raw, LaserColor.None);
            return color == LaserColor.None ? "任意" : color.ToChineseName();
        }

        internal static string OpticName(OpticData o) => o.type switch {
            "CurvedMirror" => o.isConcave ? "凹面镜" : "凸面镜",
            "ColorFilter" => ColorName(o.color) + "滤片",
            "Portal" => "虫洞组 " + o.linkId,
            "GravityWell" => "引力井",
            "EnergyAmplifier" => "放大晶体",
            "RefractiveBlock" => o.isDispersive ? "色散棱镜" : "折射介质",
            "BeamSplitter" => "分光镜",
            _ => "平面镜"
        };

        private static string Permission(OpticData o) => o.fromInventory ? "背包" : !o.interactive ? "固定" :
            o.constraints.moveMode == "Locked" ? "定点转动" : o.constraints.moveMode == "Rail" ? "沿轨道" :
            o.constraints.canRotate ? "移动旋转" : "仅移动";

        private void ShowProperties(InteractableOptic selected)
        {
            if (!inspector || !inspector.gameObject.activeSelf || !loader || loader.Current == null) return;
            var d = loader.Current;
            parLabel.text = $"三星目标  {d.parMoves} 步";
            plusPar.interactable = !playTestMode && d.parMoves < 99;
            minusPar.interactable = !playTestMode && d.parMoves > 1;
            if (playTestMode)
            {
                selectionTitle.text = "试玩中  ·  属性已锁定";
                instructions.text = "在目标步数内完成且不使用幽灵提示，即可获得三星。";
                Property(firstProperty, $"光源  {ColorName(d.emitters[0].color)}", null);
                Property(secondProperty, $"初始能量 {Mathf.RoundToInt(d.emitters[0].energy * 100)}%", null);
                return;
            }
            if (!selected)
            {
                selectionTitle.text = "光学台  ·  关卡设置";
                instructions.text = "选中元件可调整参数和试玩权限。下方可设置三星目标。";
                Property(firstProperty, $"光源  {ColorName(d.emitters[0].color)}", () => ChangeSource(false));
                Property(secondProperty, "方向 +15°", () => ChangeSource(true));
                return;
            }
            int id = selected.OpticId;
            void Edit(Action<LevelData> change)
            {
                var copy = SnapshotCurrentLevel();
                change(copy);
                ApplyEdit(copy, id, "已更新元件属性。请试玩验证新布局。");
            }
            var optic = d.optics.FirstOrDefault(o => o.id == id);
            var receiver = d.receivers.FirstOrDefault(r => r.id == id);
            var sw = d.switches.FirstOrDefault(s => s.id == id);
            var gate = d.gates.FirstOrDefault(g => g.id == id);
            if (optic != null)
            {
                selectionTitle.text = $"{OpticName(optic)}  ·  #{id}";
                instructions.text = "点击下方「试玩」按钮，设置这个元件在试玩时能否移动或旋转。";
                void Adjust(Action<OpticData> f) => Edit(copy => f(copy.optics.First(o => o.id == id)));
                Property(firstProperty, "试玩 · " + Permission(optic), () => Adjust(o => CyclePermission(o, d.optics.Count(i => i.fromInventory) < 4)));
                switch (optic.type)
                {
                    case "GravityWell":
                        instructions.text = "光束经过引力场时会偏折，进入黑洞核心后被吸收。";
                        Property(secondProperty, $"引力 {optic.gravityStrength:0.00}", () => Adjust(o =>
                            o.gravityStrength = o.gravityStrength >= .95f ? .3f : o.gravityStrength + .1f));
                        break;
                    case "EnergyAmplifier":
                        instructions.text = "提高光束能量，满足接收器的最低能量要求。";
                        Property(secondProperty, $"增能 ×{optic.amplificationFactor:0.00}", () => Adjust(o =>
                            o.amplificationFactor = o.amplificationFactor >= 2.95f ? 1.25f : o.amplificationFactor + .25f));
                        break;
                    case "RefractiveBlock":
                        Property(secondProperty, optic.isDispersive ? "色散开启" : "色散关闭",
                            () => Adjust(o => o.isDispersive = !o.isDispersive));
                        break;
                    case "CurvedMirror":
                        Property(secondProperty, "切换凹凸面", () => Adjust(o => o.isConcave = !o.isConcave));
                        break;
                    case "ColorFilter":
                        Property(secondProperty, "切换滤色", () => Adjust(o => o.color = NextColor(o.color, false)));
                        break;
                    case "Portal":
                        var mate = d.optics.First(o => o.type == "Portal" && o.linkId == optic.linkId && o.id != id);
                        instructions.text = "光束从配对虫洞射出。旋转任一端都能改变出射方向。";
                        Property(secondProperty, $"选另一端 #{mate.id}", () => SelectById(mate.id));
                        break;
                    default:
                        Property(secondProperty, "删除元件", DeleteSelected);
                        break;
                }
                if (optic.fromInventory) instructions.text = "编辑时设置投放位置，试玩时从背包放置。点击「试玩」可改为固定。";
            }
            else if (receiver != null)
            {
                selectionTitle.text = $"接收器  ·  #{id}";
                instructions.text = receiver.exactColor ? "只接受指定光色。点击下方按钮调节光色和最低能量。" :
                    "点击下方按钮设置光色和最低能量。选择具体颜色后须精确匹配。";
                Property(firstProperty, "光色 · " + ColorName(receiver.requiredColor), () => Edit(copy => {
                    var r = copy.receivers.First(i => i.id == id);
                    r.requiredColor = NextColor(r.requiredColor, true);
                    r.exactColor = r.requiredColor != "None";
                }));
                Property(secondProperty, $"能量 ≥ {Mathf.RoundToInt(receiver.minRequiredEnergy * 100)}%", () => Edit(copy => {
                    var r = copy.receivers.First(i => i.id == id);
                    r.minRequiredEnergy = r.minRequiredEnergy >= 2 ? 0 : r.minRequiredEnergy + .25f;
                }));
            }
            else if (sw != null)
            {
                selectionTitle.text = $"光学开关  ·  #{id}";
                instructions.text = sw.mode == "Hold" ? "需要持续照射才能保持开门。" : "照亮一次后，开关持续激活。";
                Property(firstProperty, "光色 · " + ColorName(sw.requiredColor), () => Edit(copy =>
                    copy.switches.First(s => s.id == id).requiredColor = NextColor(sw.requiredColor, true)));
                Property(secondProperty, sw.mode == "Hold" ? "持续照射" : "一次点亮", () => Edit(copy =>
                    copy.switches.First(s => s.id == id).mode = sw.mode == "Hold" ? "Latch" : "Hold"));
            }
            else if (gate != null)
            {
                selectionTitle.text = $"闸门  ·  #{id}";
                instructions.text = "编辑时显示关闭位置。试玩时由关联开关控制闸门的开合。";
                Property(firstProperty, "开关 #" + gate.switchIds[0], () => SelectById(gate.switchIds[0]));
                Property(secondProperty, "反向开门", () => Edit(copy => {
                    var g = copy.gates.First(item => item.id == id);
                    g.openPosition = g.position * 2 - g.openPosition;
                }));
            }
            else
            {
                bool danger = d.hazards.Any(h => h.id == id);
                selectionTitle.text = (danger ? "危险核" : "黑曜墙") + $"  ·  #{id}";
                instructions.text = danger ? "击中危险核会触发过载。可在编辑态拖动调整布局。" : "墙体会吸收光束。拖动改变位置，滚轮调节角度。";
                Property(firstProperty, "试玩 · 固定", null);
                Property(secondProperty, "删除元件", DeleteSelected);
            }
        }

        private void SelectById(int id) => simulation.Select(simulation.Optics.First(o => o.OpticId == id));

        private static void CyclePermission(OpticData o, bool hasRoom)
        {
            bool rotate = o.type != "GravityWell" && o.type != "EnergyAmplifier";
            if (!o.interactive)
            {
                o.interactive = true;
                o.constraints = FullBenchConstraints(rotate);
            }
            else if (!o.fromInventory && rotate && o.constraints.moveMode == "Area")
            {
                o.constraints = new MovementData { canRotate = true };
                o.solutionPos = o.initialPos;
            }
            else if (!o.fromInventory && hasRoom)
            {
                o.fromInventory = true;
                o.constraints = FullBenchConstraints(rotate);
            }
            else
            {
                o.fromInventory = false;
                o.interactive = false;
                o.solutionPos = o.initialPos;
                o.solutionAngleDeg = o.initialAngleDeg;
            }
        }
    }
}
