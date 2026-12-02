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
            public Button Button;
            public Text Stars, Record, Title, Tag;
            public Image Accent;
            public Color ChapterTint;
        }

        private RectTransform page;
        private GameFlowManager flow;
        private Button demo;
        private Text summary;
        private readonly LevelCard[] cards = new LevelCard[LevelCatalog.Count];

        public void Build(Transform parent, GameFlowManager gameFlow, Action goBack)
        {
            if (page && page.parent == parent) return;
            if (page) Remove(page.gameObject);
            flow = gameFlow;
            page = Rect(parent, "Level selection", 0, 0, 1920, 1080);
            ActionButton(page, "返回主菜单", 98, 42, 214, 60, () => goBack(), false, "← 返回主菜单");
            demo = ActionButton(page, "演示模式", 1456, 40, 360, 64, () => {
                flow.Save.DemoUnlock = !flow.Save.DemoUnlock;
                Refresh();
            });
            Box(page, "Header rule", 98, 122, 1720, 2, new Color(Line.r, Line.g, Line.b, 0.7f), false);
            Label(page, "关卡选择", 95, 140, 520, 88, 62, White, TextAnchor.MiddleLeft, true, true);
            summary = Label(page, "", 1020, 154, 796, 66, 26, Cyan, TextAnchor.MiddleRight, true);

            for (int chapter = 0; chapter < 4; chapter++)
            {
                float y = 252 + chapter * 194;
                int first = chapter * 3 + 1;
                var meta = LevelCatalog.Read(first);
                Color chapterColor = ChapterColors[chapter % ChapterColors.Length];
                Box(page, "Chapter bar " + chapter, 98, y + 16, 5, 96, chapterColor, false);
                Label(page, "CHAPTER 0" + (chapter + 1), 116, y + 14, 195, 38, 19, chapterColor, TextAnchor.MiddleLeft, true);
                Label(page, meta.chapter, 114, y + 54, 200, 60, 34, White, TextAnchor.MiddleLeft, true);
                for (int column = 0; column < 3; column++)
                {
                    int id = first + column;
                    var level = LevelCatalog.Read(id);
                    const float w = 478, h = 164;
                    var rect = Box(page, "Level " + id, 327 + column * 501, y, w, h, Card);
                    var card = new LevelCard { ChapterTint = chapterColor };
                    cards[id - 1] = card;
                    card.Button = Clickable(rect, () => flow.OpenGameplay(id));
                    card.Accent = Box(rect, "State", 0, 16, 5, h - 32, chapterColor, false).GetComponent<Image>();
                    Label(rect, "LEVEL " + id.ToString("00"), 24, 14, 130, 32, 18, Muted, TextAnchor.MiddleLeft, true);
                    card.Tag = Label(rect, BuildMechanicTag(level), 156, 14, 296, 32, 17, chapterColor, TextAnchor.MiddleRight);
                    card.Title = Label(rect, level.title, 24, 52, 428, 48, 32, White, TextAnchor.MiddleLeft, true);
                    card.Stars = Label(rect, "", 24, 112, 160, 38, 24, Amber);
                    card.Record = Label(rect, "", 180, 112, 272, 38, 20, Muted, TextAnchor.MiddleRight);
                }
            }
            page.gameObject.SetActive(false);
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
            int completed = 0, totalStars = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                int id = i + 1;
                bool open = flow.Save.IsUnlocked(id);
                int stars = flow.Save.GetStars(id);
                int best = flow.Save.GetBestMoves(id);
                var card = cards[i];
                card.Button.interactable = open;
                card.Title.color = open ? White : Muted;
                card.Tag.color = open ? card.ChapterTint : Line;
                card.Accent.color = open ? card.ChapterTint : Line;
                card.Stars.text = StarText(stars);
                card.Stars.color = stars > 0 ? Amber : Muted;
                card.Record.text = !open ? "未解锁" : best >= 0 ? "最佳  " + best + " 步" : "可挑战";
                if (stars > 0) completed++;
                totalStars += stars;
            }
            summary.text = "已完成  " + completed.ToString("00") + " / " + LevelCatalog.Count + "    ·    ★ " + totalStars + " / " + (LevelCatalog.Count * 3);
            ReplaceCaption(demo, flow.Save.DemoUnlock ? "✦ 演示模式 · 全解锁已开" : "✦ 演示模式 · 全解锁已关");
        }

        internal static string StarText(int stars)
        {
            int n = Mathf.Clamp(stars, 0, 3);
            return new string('★', n) + new string('☆', 3 - n);
        }
    }
}
