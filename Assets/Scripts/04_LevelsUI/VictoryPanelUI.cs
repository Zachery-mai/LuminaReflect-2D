// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
using UnityEngine;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>以结算时的快照显示成绩；关卡切换和重玩由上层回调处理。</summary>
    [DisallowMultipleComponent]
    public sealed class VictoryPanelUI : MonoBehaviour
    {
        private RectTransform panel;
        public bool IsOpen => panel;

        public void Show(Canvas canvas, LevelData level, LevelClearStats stats, int reflections,
            Action advance, Action replay, Action chapters, bool hasNext = true, string nextCaption = null)
        {
            Hide();
            panel = Modal(canvas, "Victory", 934, 678);
            string tag = level.id >= 1 && level.id <= LevelCatalog.Count
                ? "LEVEL " + level.id.ToString("00") + "  ·  " + level.chapter + "  ·  " + level.title
                : level.chapter + "  ·  " + level.title;
            Label(panel, tag, 64, 38, 800, 56, 25, Gold, TextAnchor.MiddleLeft, true);
            Label(panel, "光路接通", 59, 94, 500, 102, 72, White, TextAnchor.MiddleLeft, true, true);
            string praise = stats.Stars >= 3 ? "✦ 完美光学通路" : stats.Stars == 2 ? "✦ 精准解谜完成" : "✦ 成功接通目标";
            Label(panel, praise, 540, 126, 330, 52, 26, Emerald, TextAnchor.MiddleRight, true);
            Label(panel, LevelSelectUI.StarText(stats.Stars), 62, 212, 785, 88, 60, Amber, TextAnchor.MiddleLeft, false, true);
            Box(panel, "Result rule", 63, 322, 806, 2, Line, false);
            int seconds = Mathf.FloorToInt(stats.ElapsedSeconds);
            Metric(64, "通关用时", (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"));
            Metric(338, "操作步数", stats.Moves + " / " + level.parMoves);
            Metric(612, "反射次数", reflections.ToString());
            string primaryObjName = hasNext ? "下一关" : "返回选关";
            string primaryLabel = hasNext ? (nextCaption ?? "下一关  →") : "返回选关";
            ActionButton(panel, primaryObjName, 64, 526, 350, 78,
                () => { if (hasNext) advance(); else chapters(); }, true, primaryLabel);
            ActionButton(panel, "重玩", 436, 526, 191, 78, () => replay(), false, "↺ 重玩");
            if (hasNext)
                ActionButton(panel, "返回选关", 649, 526, 224, 78, () => chapters(), false, "❖ 返回选关");
        }

        private void Metric(float x, string caption, string value)
        {
            var card = GlassPanel(panel, "Metric " + caption, x, 348, 254, 140, Card, new Color(Line.r, Line.g, Line.b, 0.55f), false);
            Label(card, caption, 22, 16, 210, 40, 21, Muted);
            Label(card, value, 22, 62, 210, 62, 40, White, TextAnchor.MiddleLeft, true, true);
        }

        public void Hide()
        {
            if (panel) Remove(panel.parent.gameObject);
            panel = null;
        }
    }
}
