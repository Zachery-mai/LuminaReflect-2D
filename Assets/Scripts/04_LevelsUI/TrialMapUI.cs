// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>星穹试炼选关页。六颗星可自由预览，右侧独立展示目标、两项挑战和已收集的星徽。</summary>
    internal sealed class TrialMapUI
    {
        private readonly RectTransform page;
        private readonly GameFlowManager flow;
        private readonly StarChart stars;
        private readonly Text progress, rating, id, title, theme, description, medalCount;
        private readonly Text[] names = new Text[2], rules = new Text[2], states = new Text[2];
        private readonly AstralGraphic[] medals = new AstralGraphic[2];
        private int selected;
        internal bool Visible => page.gameObject.activeSelf;

        internal TrialMapUI(Transform parent, GameFlowManager manager, Action goBack)
        {
            flow = manager;
            page = Rect(parent, "Trial map", 0, 0, 1920, 1080);
            stars = new StarChart(page, Select);
            ActionButton(page, "返回主菜单", 98, 42, 214, 60, () => goBack(), false, "← 返回主菜单");
            progress = Label(page, "", 808, 40, 1010, 64, 24, Gold, TextAnchor.MiddleRight, true);
            Box(page, "Header rule", 98, 122, 1720, 2, Line, false);
            Label(page, "星穹试炼", 95, 140, 290, 88, 62, White, TextAnchor.MiddleLeft, true, true);
            Label(page, "A S T R A L    T R I A L S", 392, 163, 364, 52, 21, Gold, TextAnchor.MiddleLeft, true);
            AstralGraphic.Draw(page, "Compass", Motif.Compass, 100, 947, 42, 42, Gold);
            Label(page, "选择星位，查看试炼目标和星徽条件", 160, 941, 685, 52, 22, Muted);

            var panel = GlassPanel(page, "Trial preview", 1330, 166, 488, 826,
                new Color32(10, 18, 39, 237), new Color(.75f,.83f,1f,.38f));
            Box(panel, "Rule", 36, 0, 112, 2, Gold, false);
            id = Label(panel, "", 38, 27, 213, 42, 21, Gold, TextAnchor.MiddleLeft, true);
            rating = Label(panel, "", 253, 25, 196, 45, 29, Amber, TextAnchor.MiddleRight);
            title = Label(panel, "", 35, 74, 416, 70, 46, White, TextAnchor.MiddleLeft, true, true);
            theme = Label(panel, "", 38, 156, 411, 41, 23, Cyan, TextAnchor.MiddleLeft, true);
            description = Label(panel, "", 38, 208, 412, 143, 22, Muted, TextAnchor.UpperLeft);
            description.resizeTextForBestFit = true;
            description.resizeTextMinSize = 18;
            description.resizeTextMaxSize = 22;
            description.lineSpacing = 1.1f;
            Box(panel, "Badge rule", 38, 365, 412, 1, Line, false);
            Label(panel, "挑战星徽", 36, 382, 236, 44, 25, White, TextAnchor.MiddleLeft, true);
            medalCount = Label(panel, "", 289, 382, 160, 44, 21, Gold, TextAnchor.MiddleRight, true);
            for (int i = 0; i < medals.Length; i++)
            {
                var row = GlassPanel(panel, "Badge " + i, 36, 449 + i * 123, 416, 108, Card, Line, false);
                medals[i] = AstralGraphic.Draw(row, "Medal", i == 0 ? Motif.Laurel : Motif.Compass, 15, 30, 48, 48, Gold);
                names[i] = Label(row, "", 79, 11, 225, 40, 23, White, TextAnchor.MiddleLeft, true);
                states[i] = Label(row, "", 306, 12, 90, 40, 17, Muted, TextAnchor.MiddleRight);
                rules[i] = Label(row, "", 79, 49, 321, 48, 19, Muted);
                rules[i].resizeTextForBestFit = true;
                rules[i].resizeTextMinSize = 16;
                rules[i].resizeTextMaxSize = 19;
            }
            ActionButton(panel, "进入试炼", 36, 714, 416, 76, () => flow.OpenTrial(selected), true, "进入试炼    →");
            if (flow.StartInTrialMap) selected = Mathf.Clamp(flow.CurrentSubIndex, 1, TrialCatalog.Count);
        }

        internal void Hide() => page.gameObject.SetActive(false);

        internal void Show()
        {
            page.gameObject.SetActive(true);
            int done = 0, score = 0, badges = 0;
            for (int i = 1; i <= TrialCatalog.Count; i++)
            {
                int earned = flow.Save.TrialStars(i);
                if (earned > 0) done++;
                else if (selected == 0) selected = i;
                score += earned;
                badges += StarChart.CountBadges(flow.Save.TrialBadges(i));
            }
            progress.text = $"已点亮   {done} / {TrialCatalog.Count}      ·      ★  {score} / {TrialCatalog.Count * 3}      ·      星徽   {badges} / {TrialCatalog.Count * 2}";
            Select(selected > 0 ? selected : 1);
        }

        private void Select(int number)
        {
            selected = number;
            stars.Refresh(flow.Save, selected);
            int earned = flow.Save.TrialStars(selected), mask = flow.Save.TrialBadges(selected);
            id.text = $"TRIAL   /   {selected:00}";
            rating.text = LevelSelectUI.StarText(earned);
            rating.color = earned == 0 ? Muted : Amber;
            title.text = TrialCatalog.Title(selected);
            theme.text = TrialCatalog.Theme(selected);
            theme.color = stars.Nodes[selected - 1].Tint;
            SetParagraph(description, selected == TrialCatalog.Count
                ? "连续完成四个阶段。先解除三重封印，再用棱镜分解白光，接着引导光束穿过引力场，最后让三色光在星核重聚。"
                : TrialCatalog.Read(selected).tutorial);
            medalCount.text = StarChart.CountBadges(mask) + " / 2";
            for (int i = 0; i < medals.Length; i++)
            {
                bool unlocked = (mask & (1 << i)) != 0;
                names[i].text = TrialCatalog.BadgeName(selected, i);
                rules[i].text = TrialCatalog.BadgeRule(selected, i);
                states[i].text = unlocked ? "已获得" : "未获得";
                states[i].color = medals[i].color = unlocked ? Gold : Muted;
            }
        }
    }
}
