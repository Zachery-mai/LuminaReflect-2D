// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI.FlagshipModes
{
    /// <summary>在首页安全画框内展示四张旗舰卡片，并在同一画布上打开独立选关目录。</summary>
    internal sealed class FlagshipDeckUI
    {
        private sealed class Listing
        {
            internal readonly PlayModeKind Mode;
            internal readonly string Name, Subtitle, Description;
            internal readonly Color Accent;
            internal readonly Motif Icon;
            internal readonly string[] Stages;

            internal Listing(PlayModeKind mode, string name, string subtitle, string description, Color accent,
                Motif icon, params string[] stages)
            {
                Mode = mode;
                Name = name;
                Subtitle = subtitle;
                Description = description;
                Accent = accent;
                Icon = icon;
                Stages = stages;
            }
        }

        private static readonly Listing[] Listings = {
            new Listing(PlayModeKind.Sanctuary3D, "升维神殿", "第一人称 3D 视界探险", "8 座立体密室 · 镜头透视魔法",
                Violet, Motif.Compass, "光铸初醒", "高塔回廊", "偏振迷障", "视界共线", "捕光快门", "错视双塔", "八面星枢", "苍穹圣殿"),
            new Listing(PlayModeKind.FluidCraft, "神笔造物", "流体与光纤光学工坊", "9 关 + 自由画板 · 手绘光纤水滴",
                Cyan, Motif.Lab, "S形光纤绕障", "双色立交光桥", "临界急弯分光", "双滴聚变调焦", "半镀银聚光碗", "雨滴彩虹色散",
                "幻景梯度弯光", "托槽接珠定焦", "省墨综合大考"),
            new Listing(PlayModeKind.KineticCity, "动力机关城", "光压与热熔物理实验室", "9 关 + 机械沙盒 · 全自动连锁",
                Gold, Motif.Settings, "扬帆推镜入位", "双帆差速配平", "往复光学活塞", "融冰变角扫射", "连通浮镜抬升", "热弯聚光断索",
                "风车开闸接帆", "落棱融冰浮台", "永动城八连环"),
            new Listing(PlayModeKind.ShadowTide, "暗影潮汐", "光学矩阵肉鸽生存", "12 波黑雾守望 · 光学电路构筑",
                Crimson, Motif.Pulse, "白光恒流母核", "双翼重脉冲母核", "三原色星旋母核")
        };
        private static readonly string[] TempleMechanics = {
            "立体光路", "高塔反射", "偏振透光", "透视对齐", "光束时序", "双塔错视", "多面转向", "综合光路"
        };
        private static readonly string[] CoreMechanics = {
            "高能连续白光主束 · 适合色散与增幅构筑",
            "双向青红重脉冲光束 · 适合双线包抄镜盾卫",
            "红绿蓝三束星旋扫射 · 克制三原色相位幽灵"
        };
        private readonly Text[] progress = new Text[Listings.Length];

        internal FlagshipDeckUI(RectTransform home, Action<PlayModeKind> open)
        {
            var deck = Rect(home, "Flagship deck", 770, 148, 1060, 752);
            AstralGraphic.Draw(deck, "Star", Motif.Star, 4, 11, 32, 32, Gold);
            Label(deck, "四大颠覆旗舰模式", 48, 0, 430, 56, 30, Gold, bold: true);
            Label(deck, "独立光学维度  ·  点击卡片选关或直达", 486, 4, 568, 50, 20, Muted, TextAnchor.MiddleRight);
            Box(deck, "Deck rule", 4, 62, 1052, 2, Line, false);
            for (int i = 0; i < Listings.Length; i++)
            {
                var item = Listings[i];
                var card = Box(deck, item.Name, (i % 2) * 544, 80 + (i / 2) * 346, 516, 318, White);
                var button = Clickable(card, () => open(item.Mode));
                // 半透明底色使后方的星系与矢量光路仍然可见。
                var colors = button.colors;
                colors.normalColor = new Color32(15, 26, 49, 199);
                button.colors = colors;
                button.targetGraphic.CrossFadeColor(colors.normalColor, 0, true, true);
                Box(card, "Accent", 0, 20, 4, 278, item.Accent, false);
                AstralGraphic.Draw(card, "Emblem", item.Icon, 32, 28, 56, 56, item.Accent);
                Label(card, item.Subtitle, 110, 30, 375, 52, 22, item.Accent, bold: true);
                Label(card, item.Name, 33, 97, 450, 72, 44, White, bold: true);
                Label(card, item.Description, 35, 174, 448, 50, 22, Muted);
                Box(card, "Rule", 35, 242, 446, 1, Line, false);
                progress[i] = Label(card, "", 35, 251, 378, 54, 21, item.Accent, bold: true);
                AstralGraphic.Draw(card, "Open", Motif.Forward, 445, 264, 28, 28, item.Accent);
            }
        }

        internal void Refresh(SaveSystem save)
        {
            progress[0].text = $"神殿  {save.Sanctuary3DClearedCount} / 8";
            progress[1].text = $"工坊  {save.FluidCraftClearedCount} / 9";
            progress[2].text = $"机关  {save.KineticCityClearedCount} / 9";
            int wave = save.ShadowTideBestWave;
            progress[3].text = wave > 12 ? $"无尽最高 {wave} 波" : wave > 0 ? $"最高  {wave} / 12 波" : "守望  12 波";
        }

        /// <summary>所有关位直接开放。推荐首个未完成关位，全部完成或选择潮汐时从第一项开始。</summary>
        internal static RectTransform OpenPicker(Canvas canvas, GameFlowManager flow, PlayModeKind mode, UnityAction close)
        {
            var item = Array.Find(Listings, entry => entry.Mode == mode);
            var panel = Modal(canvas, "Flagship picker", 1320, 820);
            Label(panel, item.Name, 56, 26, 600, 78, 44, White, bold: true);
            Label(panel, item.Description, 58, 107, 935, 50, 22, item.Accent);
            Tool(panel, "关闭旗舰选关", "返回", Motif.Close, 1118, 46, 146, 58, close, true);

            void Start(int index)
            {
                close();
                switch (mode)
                {
                    case PlayModeKind.Sanctuary3D: flow.OpenSanctuary3D(index); break;
                    case PlayModeKind.FluidCraft: flow.OpenFluidCraft(index); break;
                    case PlayModeKind.KineticCity: flow.OpenKineticCity(index); break;
                    case PlayModeKind.ShadowTide: flow.OpenShadowTide(index); break;
                }
            }
            bool temple = mode == PlayModeKind.Sanctuary3D;
            bool tide = mode == PlayModeKind.ShadowTide;
            int columns = temple ? 4 : 3;
            int width = temple ? 288 : 388;
            int height = temple ? 200 : tide ? 468 : 148;
            int recommended = 0;
            for (int i = 0; i < item.Stages.Length; i++)
            {
                int stage = i + 1;
                int stars = mode switch {
                    PlayModeKind.Sanctuary3D => flow.Save.Sanctuary3DStars(stage),
                    PlayModeKind.FluidCraft => flow.Save.FluidCraftStars(stage),
                    PlayModeKind.KineticCity => flow.Save.KineticCityStars(stage),
                    _ => 0
                };
                if (recommended == 0 && stars == 0) recommended = stage;
                var card = Box(panel, "FlagshipStage_" + stage, 56 + i % columns * (width + (temple ? 18 : 22)),
                    184 + i / columns * (height + 18), width, height, White);
                Clickable(card, () => Start(stage));
                Box(card, "Accent", 0, 12, 3, height - 24, item.Accent, false);
                Label(card, (tide ? "母核  " : "关卡  ") + stage.ToString("00"), 22, 10, 130, 44, 19, item.Accent, bold: true);
                Label(card, stars > 0 ? LevelSelectUI.StarText(stars) : "已解锁",
                    width - 132, 10, 108, 44, 20, stars > 0 ? Gold : Muted, TextAnchor.MiddleRight);
                if (tide) AstralGraphic.Draw(card, "Core", item.Icon, 22, 94, 72, 72, item.Accent);
                Label(card, item.Stages[i], 22, tide ? 206 : 58, width - 44, 68, 28, White, bold: true);
                if (temple) Label(card, TempleMechanics[i], 23, 131, width - 46, 46, 21, Muted);
                if (tide) Label(card, CoreMechanics[i], 23, 283, width - 46, 116, 23, Muted);
            }
            if (recommended == 0) recommended = 1;
            Box(panel, "Footer rule", 56, 685, 1208, 1, Line, false);
            Label(panel, "立即开始  ·  " + item.Stages[recommended - 1], 57, 712, 555, 66, 22, item.Accent);
            if (mode == PlayModeKind.FluidCraft || mode == PlayModeKind.KineticCity)
                ActionButton(panel, "自由沙盒", 640, 712, 300, 66, () => Start(0), false,
                    mode == PlayModeKind.FluidCraft ? "自由画板沙盒" : "动力机械沙盒");
            ActionButton(panel, "立即开始", 964, 712, 300, 66, () => Start(recommended), true, "立即开始");
            return panel;
        }
    }
}
