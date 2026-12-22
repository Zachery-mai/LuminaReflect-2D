// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>四章十二张关卡卡片。显示章节主题色、机制标签、星级与最佳步数。</summary>
    [DisallowMultipleComponent]
    public sealed class LevelSelectUI : MonoBehaviour
    {
        private static readonly Color[] ChapterColors = { Cyan, Violet, Amber, new Color32(255, 118, 152, 255) };

        private sealed class LevelCard
        {
            public Button Button, Rift;
            public Text Stars, Record, Title, Tag, Routes;
            public int RouteCount;
            public Image Accent;
            public AstralGraphic Lock;
            public Color ChapterTint;
        }

        private RectTransform page, grid, atlas;
        private StarChart chart;
        private readonly Text[] chapters = new Text[4];
        private GameFlowManager flow;
        private Button demo, mapToggle;
        private Text summary, layoutHelp;
        private readonly LevelCard[] cards = new LevelCard[LevelCatalog.Count];

        public void Build(Transform parent, GameFlowManager gameFlow, Action goBack)
        {
            if (page && page.parent == parent) return;
            if (page) Remove(page.gameObject);
            flow = gameFlow;
            page = Rect(parent, "Level selection", 0, 0, 1920, 1080);
            atlas = null;
            chart = null;
            ActionButton(page, "返回主菜单", 98, 42, 214, 60, () => goBack(), false, "← 返回主菜单");
            mapToggle = Tool(page, "星图模式", "星图模式", AstralGraphic.Motif.Orbit, 1244, 40, 194, 64, ToggleMap);
            demo = ActionButton(page, "演示模式", 1456, 40, 360, 64, () => {
                flow.Save.DemoUnlock = !flow.Save.DemoUnlock;
                Refresh();
            });
            Box(page, "Header rule", 98, 122, 1720, 2, new Color(Line.r, Line.g, Line.b, 0.7f), false);
            Label(page, "基础模式", 95, 140, 350, 88, 58, White, TextAnchor.MiddleLeft, true, true);
            layoutHelp = Label(page, "", 388, 151, 581, 67, 22, Gold, TextAnchor.MiddleLeft);
            summary = Label(page, "", 1020, 154, 796, 66, 26, Cyan, TextAnchor.MiddleRight, true);

            grid = Rect(page, "Level cards", 0, 0, 1920, 1080);
            for (int chapter = 0; chapter < 4; chapter++)
            {
                float y = 252 + chapter * 194;
                int first = chapter * 3 + 1;
                var meta = LevelCatalog.Read(first);
                Color chapterColor = ChapterColors[chapter % ChapterColors.Length];
                AstralGraphic.Draw(grid, "Chapter " + chapter, AstralGraphic.Motif.Compass, 98, y + 18, 44, 44, chapterColor);
                Label(grid, "CHAPTER 0" + (chapter + 1), 156, y + 20, 166, 38, 18, chapterColor, TextAnchor.MiddleLeft, true);
                Label(grid, meta.chapter, 99, y + 63, 200, 60, 34, White, TextAnchor.MiddleLeft, true);
                for (int column = 0; column < 3; column++)
                {
                    int id = first + column;
                    var level = LevelCatalog.Read(id);
                    const float w = 478, h = 164;
                    var rect = Box(grid, "Level " + id, 327 + column * 501, y, w, h, Card);
                    var rift=CampaignLayout.Rift(id);
                    bool useRift=CampaignLayout.RecommendRift(id);
                    var card = new LevelCard { ChapterTint = chapterColor };
                    cards[id - 1] = card;
                    card.Button = Clickable(rect, () => flow.OpenGameplay(id));
                    card.Accent = Box(rect, "State", 0, 20, 3, h - 40, chapterColor, false).GetComponent<Image>();
                    Label(rect, "LEVEL " + id.ToString("00"), 20, 6, 120, 31, 17, Muted, TextAnchor.MiddleLeft, true);
                    card.Tag = Label(rect, BuildMechanicTag(level), 151, 6, 305, 31, 16, chapterColor, TextAnchor.MiddleRight);
                    card.Title = Label(rect, level.title, 20, 42, 216, 46, 28, White, TextAnchor.MiddleLeft, true);
                    var alternate=GlassPanel(rect,"Rift "+id,250,41,211,65,new Color32(13,24,46,230),Line);
                    card.Rift=Clickable(alternate,()=>flow.OpenAstral(id));
                    Label(alternate,"秘境",12,0,50,65,17,chapterColor,TextAnchor.MiddleLeft);
                    Label(alternate,rift.title,53,0,153,65,20,White,TextAnchor.MiddleCenter,true);
                    AstralGraphic.Draw(rect,"Recommended",AstralGraphic.Motif.Star,useRift?229:145,60,22,22,Gold);
                    card.RouteCount = level.routes?.Length ?? 0;
                    if (card.RouteCount > 0)
                    {

                        card.Routes = Label(rect,"",19,85,131,28,16,chapterColor,TextAnchor.MiddleLeft,true);
                    }
                    card.Stars = Label(rect, "", 24, 112, 160, 38, 24, Amber);
                    card.Record = Label(rect, "", 166, 112, 249, 38, 19, Muted, TextAnchor.MiddleRight);
                    card.Lock = AstralGraphic.Draw(rect, "Lock", AstralGraphic.Motif.Lock, 428, 117, 26, 26, Muted);
                }
            }
            page.gameObject.SetActive(false);
        }

        /// <summary>共用卡片视图的解锁状态和存档，首次切换时才分配星图。</summary>
        private void ToggleMap()
        {
            if (!atlas)
            {
                atlas = Rect(page, "Campaign map", 0, 0, 1920, 1080);
                chart = new StarChart(atlas, flow.OpenRecommended, ChapterColors);
                for (int i = 0; i < chapters.Length; i++)
                {
                    float x = 98 + 430 * i;
                    Box(atlas, "Chapter rule", x, 923, 416, 2, ChapterColors[i], false);
                    AstralGraphic.Draw(atlas, "Chapter emblem", AstralGraphic.Motif.Compass, x + 6, 950, 44, 44, ChapterColors[i]);
                    Label(atlas, LevelCatalog.Read(3 * i + 1).chapter, x + 67, 942, 210, 56, 28, White, TextAnchor.MiddleLeft, true);
                    chapters[i] = Label(atlas, "", x + 281, 942, 123, 56, 23, ChapterColors[i], TextAnchor.MiddleRight, true);
                }
            }
            bool useMap = grid.gameObject.activeSelf;
            grid.gameObject.SetActive(!useMap);
            atlas.gameObject.SetActive(useMap);
            ReplaceCaption(mapToggle, useMap ? "卡片模式" : "星图模式");
            Refresh();
        }

        private static string BuildMechanicTag(LevelData d)
        {
            var tags = new List<string>();
            if (d.hazards != null && d.hazards.Length > 0) tags.Add("危险核");
            if (d.gates != null && d.gates.Length > 0) tags.Add("光控门");
            if (d.optics != null)
            {
                bool hasSplit = false, hasRefract = false, hasFilter = false, hasMove = false;
                foreach (var o in d.optics)
                {
                    if (o.type == "BeamSplitter") hasSplit = true;
                    if (o.type == "RefractiveBlock") hasRefract = true;
                    if (o.type == "ColorFilter") hasFilter = true;
                    if (o.interactive && o.constraints != null && o.constraints.moveMode != "Locked") hasMove = true;
                }
                if (hasRefract) tags.Add("折射");
                if (hasSplit) tags.Add("分光");
                if (hasFilter) tags.Add("滤色");
                if (hasMove) tags.Add("移位");
            }
            if (d.receivers != null)
            {
                foreach (var r in d.receivers)
                    if (r.exactColor) { tags.Add("纯色"); break; }
            }
            if (tags.Count == 0) tags.Add("反射入门");
            if (tags.Count > 3) tags.RemoveRange(3, tags.Count - 3);
            return string.Join(" · ", tags);
        }

        public void Show()
        {
            page.gameObject.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            if (page) page.gameObject.SetActive(false);
        }

        private void Refresh()
        {
            int completed = 0, totalStars = 0, totalBadges = 0, found = 0, total = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                int id = i + 1;
                bool open = flow.Save.IsUnlocked(id);
                int stars = flow.Save.GetStars(id);
                int best = flow.Save.GetBestMoves(id);
                var card = cards[i];
                card.Button.interactable = open;
                card.Rift.interactable = open;
                card.Title.color = open ? White : new Color32(165,182,210,255);
                var colors = card.Button.colors;
                colors.normalColor = Color.Lerp(Card, card.ChapterTint, .17f);
                colors.disabledColor = new Color32(10,20,41,225);
                card.Button.colors = colors;
                card.Lock.gameObject.SetActive(!open);
                card.Tag.color = open ? card.ChapterTint : Muted;
                card.Accent.color = open ? card.ChapterTint : Line;
                card.Stars.text = StarText(stars);
                card.Stars.color = stars > 0 ? Amber : Muted;
                card.Record.text = !open ? "未解锁" : best >= 0 ? "最佳  " + best + " 步" : "可挑战";
                if (card.Routes)
                {
                    int count = CampaignRoute.CountFound(flow.Save.Discovered(id));
                    card.Routes.text = $"经典光路 {count}/{card.RouteCount}";
                    card.Routes.color = count==card.RouteCount ? Gold : open ? card.ChapterTint : Muted;
                    found += count;
                    total += card.RouteCount;
                }
                if (stars > 0) completed++;
                totalStars += stars;
                totalBadges += StarChart.CountBadges(flow.Save.CampaignBadges(id));
            }
            if (atlas && atlas.gameObject.activeSelf)
            {
                chart.Refresh(flow.Save, flow.Save.ResumeLevel);
                for (int i = 0; i < chapters.Length; i++)
                {
                    int solved = 0;
                    for (int j = 0; j < 3; j++)
                        if (chart.Nodes[i * 3 + j].Stars > 0) solved++;
                    chapters[i].text = solved + " / 3";
                }
            }
            layoutHelp.text = atlas && atlas.gameObject.activeSelf
                ? "点击星位进入推荐布局，关内可切换布局"
                : "经典、秘境任选其一通关  ·  金星标出推荐布局";
            summary.text = $"已完成 {completed:00}/{LevelCatalog.Count}   ·   ★ {totalStars}/{LevelCatalog.Count * 3}   ·   星徽 {totalBadges}/{LevelCatalog.Count * 2}   ·   经典光路 {found}/{total}";
            ReplaceCaption(demo, flow.Save.DemoUnlock ? "演示模式已开启  ·  全部解锁" : "演示模式已关闭  ·  按进度解锁");
        }

        internal static string StarText(int stars)
        {
            int n = Mathf.Clamp(stars, 0, 3);
            return new string('★', n) + new string('☆', 3 - n);
        }
    }
}
