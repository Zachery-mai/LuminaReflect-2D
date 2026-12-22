// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>星图矢量层。复用主菜单的柔光与刻度绘制，所有星位和光流只提交一个网格。</summary>
    internal sealed partial class AstralGraphic
    {
        internal StarChart Chart { get; set; }

        private void DrawAtlas()
        {
            if (Revival != null) { DrawRevival(); return; }
            if (Chart == null) return;
            var nodes = Chart.Nodes;
            if (Chart.IsTrial)
                Astrolabe(V(687, 576), 366);
            else
                for (int i = 1; i < nodes.Length; i += 3)
                    Astrolabe(V(nodes[i].Position.x, 573), 201);

            for (int i = 1; i < nodes.Length; i++)
            {
                var a = nodes[i - 1];
                var b = nodes[i];
                ConstellationEdge(a, b, i);
                // 基础模式三关组成一个星座，整章通关后闭合第三条边。
                if (!Chart.IsTrial && i % 3 == 2 && a.Stars > 0 && b.Stars > 0 && nodes[i-2].Stars > 0)
                    ConstellationEdge(b, nodes[i-2], i + 1);
            }
            for (int i = 0; i < nodes.Length; i++)
                StarNode(nodes[i], i, Chart.Selected == i + 1);
        }

        /// <summary>双环天球仪，外圈按恒定角速度缓慢旋转，斜交椭圆作为轨道参考线。</summary>
        private void Astrolabe(Vector2 center, float radius)
        {
            bool large = Chart.IsTrial;
            float angle = phase * 2;
            Glow(center, radius * 1.55f, Alpha(new Color(.24f,.42f,1), .41f), .8f, 48);
            Arc(center, radius, Alpha(Honey,.26f), 1, 0,360,large ? 176 : 96);
            Arc(center, radius * .96f, Alpha(Ice,.14f), 1, 0,360,large ? 176 : 96);
            Arc(center, radius * .66f, Alpha(Ice,.13f), 1, 0,360,96);
            int divisions = large ? 144 : 72;
            for (int j = 0; j < divisions; j++)
            {
                var d = Polar(j * 360f / divisions + angle);
                bool cardinal = j % (divisions / 12) == 0;
                LineTo(center + d * (radius + 2), center + d * (radius + (cardinal ? 14 : 5)), 1,
                    Alpha(Honey, cardinal ? .54f : .23f));
                if (cardinal) Glow(center + d * radius, 4, Alpha(Honey,.84f));
            }
            Vector2 axis = Polar(-19), ortho = Polar(71);
            var last = center + axis * (radius * 1.37f);
            for (int j = 1; j <= 120; j++)
            {
                var d = Polar(j * 3);
                var next = center + radius * (axis * (d.x * 1.37f) + ortho * (d.y * .46f));
                LineTo(last, next, 1, Alpha(Ice, .23f));
                last = next;
            }
            var moon = Polar(angle * 2.2f + 145);
            Spark(center + radius * (axis * (moon.x * 1.37f) + ortho * (moon.y * .46f)), 9, Ice);
            Spark(center, large ? 23 : 14, Alpha(Honey,.60f));
        }

        /// <summary>星位连线按两端通关情况由冷色变为金色，流星沿相邻节点的线段移动。</summary>
        private void ConstellationEdge(StarChart.Node a, StarChart.Node b, int index)
        {
            var dir = (b.Position - a.Position).normalized;
            float trim = Chart.IsTrial ? 44 : 29;
            Vector2 from = a.Position + dir * trim, to = b.Position - dir * trim;
            bool lit = a.Stars > 0 && b.Stars > 0;
            bool reachable = a.Open && b.Open;
            Color tint = lit ? Honey : reachable ? Ice : Muted;
            LineTo(from, to, lit ? 3.3f : 1.8f, Alpha(tint, lit ? 1 : reachable ? .62f : .26f));
            if (!reachable) return;
            var n = V(-dir.y, dir.x) * (lit ? 16 : 7);
            var glow = Alpha(tint, lit ? .40f : .15f);
            var clear = Alpha(tint, 0);
            Strip(from, from+n, to+n, to, glow, clear, clear, glow);
            Strip(from, from-n, to-n, to, glow, clear, clear, glow);
            float t = Mathf.Repeat(phase * .31f - index * .43f, 1);
            var at = Vector2.Lerp(from, to, t);
            var tail = Vector2.Lerp(from, to, t - .21f);
            Color flash = Alpha(White, Mathf.Sin(Mathf.PI*t));
            Strip(tail, at - n * .18f, at, at + n * .18f, clear, flash, flash, flash);
            Spark(at, lit ? 13 : 8, flash);
        }

        private void StarNode(StarChart.Node node, int index, bool selected)
        {
            var p = node.Position;
            var r = Chart.IsTrial ? 43f : 29f;
            bool boss = Chart.IsTrial && index == Chart.Nodes.Length - 1;
            bool lit = node.Stars > 0;
            float pulse = .5f + .5f * Mathf.Sin(phase * 2.4f + index * 1.78f);
            float spin = index * 17 + phase * (index % 2 == 0 ? 11 : -11);
            Color tint = node.Open ? node.Tint : Line;
            Color rim = lit || selected ? Honey : tint;
            Glow(p, r * (3.6f + pulse * .5f), Alpha(tint, selected ? .95f : .54f));
            if (selected || node.Stars == 3)
            {
                Arc(p, r * 1.33f, Alpha(Honey, .73f), 1, 0, 360, 64);
                for (int j = 0; j < 4; j++)
                {
                    var d = Polar(j * 90 + spin);
                    var center = p + d * (r * 1.33f);
                    var s = V(-d.y,d.x) * 4;
                    Tri(center - s, center + d * 10, center + s, Honey, White, Honey);
                    Tri(center - s, center - d * 7, center + s, Honey, Honey, Honey);
                }
            }
            Arc(p, r, Alpha(rim,.86f), 1.5f);
            if (!node.Open) return;
            for (int j = 0; j < 3; j++)
                Arc(p, r * 1.12f, Alpha(rim, .72f), 2, spin + j * 120, 51, 11);
            Glow(p, r, Alpha(tint, .86f));
            if (boss)
            {
                // 寂灭星核以吸光暗盘区别于普通恒星，通关后核心由暗转亮。
                for (int j = 0; j < 48; j++)
                    Tri(p, p + Polar(j * 7.5f) * 27, p + Polar((j + 1) * 7.5f) * 27, Ink, Ink, Ink);
                Arc(p, 27, tint, 4);
                Arc(p, 22, Honey, 1.5f);
                Glow(p, 52, Alpha(tint,.86f), .12f);
            }
            else
            {
                Arc(p, r * .73f, Alpha(tint,.66f), 1);
                Glow(p, r * .82f, tint);
            }
            float size = boss && !lit ? 13 : r * ((lit ? .93f : .67f) + pulse * .15f);
            Spark(p, size, White);
            if (lit) Glow(p, r * .42f, Honey);
        }
    }
}
