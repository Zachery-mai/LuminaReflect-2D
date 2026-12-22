// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>基础关与试炼共用的星图。星芒、图签和命中区域始终使用同一组安全画框坐标。</summary>
    internal sealed class StarChart
    {
        internal sealed class Node
        {
            internal Vector2 Position;
            internal Color Tint;
            internal int Stars;
            internal bool Open;
            internal Button Button;
            internal Text Name, Rating, BadgeCount;
            internal AstralGraphic Lock, Seal;
        }

        private static readonly Vector2[] TrialPoints = {
            new Vector2(196, 684), new Vector2(389, 440), new Vector2(586, 617),
            new Vector2(779, 399), new Vector2(975, 716), new Vector2(1188, 475)
        };
        private static readonly Color[] TrialColors = {
            new Color32(114,211,255,255), Cyan, new Color32(243,181,115,255),
            new Color32(169,151,255,255), new Color32(111,185,255,255), new Color32(255,115,161,255)
        };
        private static readonly float[] CampaignY = { 693,467,733,418,666,488,711,449,677,406,716,461 };

        internal readonly Node[] Nodes;
        internal readonly bool IsTrial;
        internal int Selected { get; private set; }
        private readonly AstralGraphic graphic;

        internal StarChart(RectTransform parent, Action<int> enter, Color[] chapterColors = null)
        {
            IsTrial = chapterColors == null;
            Nodes = new Node[IsTrial ? TrialCatalog.Count : LevelCatalog.Count];
            graphic = AstralGraphic.Draw(parent, "Constellation", Motif.Atlas, 0, 0, 1920, 1080, White);
            for (int i = 0; i < Nodes.Length; i++)
            {
                int id = i + 1;
                Node node = Nodes[i] = new Node {
                    Position = IsTrial ? TrialPoints[i] : new Vector2(171 + 143 * i, CampaignY[i]),
                    Tint = IsTrial ? TrialColors[i] : chapterColors[i / 3]
                };
                // 低处的星位向下展开标题，高处的向上展开，连接线从中间穿过。
                bool below = i % 2 == 0;
                float w = IsTrial ? 178 : 138;
                float r = IsTrial ? 72 : 52;
                float caption = IsTrial ? 114 : 104;
                float centerY = below ? r : r + caption;
                var hit = Box(parent, (IsTrial ? "Trial " : "星图关卡 ") + id,
                    node.Position.x - w / 2, node.Position.y - centerY, w, 2 * r + caption, White);
                node.Button = Clickable(hit, () => enter(id), false, true);
                // 保持星光可见，鼠标与键盘焦点仅叠加一层微亮的底色。
                var palette = node.Button.colors;
                palette.highlightedColor = palette.selectedColor = new Color(.53f, .78f, 1f, .10f);
                palette.pressedColor = new Color(.68f, .86f, 1f, .20f);
                node.Button.colors = palette;
                float y = below ? 2 * r : 0;
                float half = w * .5f;
                Label(hit, (IsTrial ? "S" : "L") + id.ToString("00"), half - 53, y, 43, 30, 19, node.Tint, TextAnchor.MiddleCenter, true);
                node.Seal = AstralGraphic.Draw(hit, "Badge", Motif.Laurel, half - 2, y + 4, 22, 22, Muted);
                node.BadgeCount = Label(hit, "", half + 22, y, 39, 30, 17, Muted, TextAnchor.MiddleLeft);
                node.Name = Label(hit, IsTrial ? TrialCatalog.Title(id) : (CampaignLayout.RecommendRift(id) ? CampaignLayout.Rift(id) : LevelCatalog.Read(id)).title,
                    0, y + 28, w, 42, IsTrial ? 29 : 21, White, TextAnchor.MiddleCenter, true, true);
                node.Rating = Label(hit, "", 0, y + 69, w, 31, 21, Muted, TextAnchor.MiddleCenter);
                if (!IsTrial)
                    node.Lock = AstralGraphic.Draw(hit, "Lock", Motif.Lock, half - 16, centerY - 16, 32, 32, Muted);
            }
            graphic.Chart = this;
        }

        internal static int CountBadges(int mask) => (mask & 1) + ((mask >> 1) & 1);

        /// <summary>只在切换视图或选中节点时读取存档，动态网格直接消费缓存状态。</summary>
        internal void Refresh(SaveSystem save, int selected)
        {
            Selected = selected;
            for (int i = 0; i < Nodes.Length; i++)
            {
                int id = i + 1;
                Node node = Nodes[i];
                node.Open = IsTrial || save.IsUnlocked(id);
                node.Stars = IsTrial ? save.TrialStars(id) : save.GetStars(id);
                int count = CountBadges(IsTrial ? save.TrialBadges(id) : save.CampaignBadges(id));
                node.Button.interactable = node.Open;
                if (node.Lock) node.Lock.gameObject.SetActive(!node.Open);
                node.Name.color = !node.Open ? Muted : selected == id ? Gold : White;
                node.Rating.text = node.Open ? LevelSelectUI.StarText(node.Stars) : "未解锁";
                node.Rating.color = node.Stars > 0 ? Amber : Muted;
                node.Seal.color = node.BadgeCount.color = count == 0 ? Muted : Gold;
                node.BadgeCount.text = count + "/2";
            }
            graphic.SetVerticesDirty();
        }
    }
}
