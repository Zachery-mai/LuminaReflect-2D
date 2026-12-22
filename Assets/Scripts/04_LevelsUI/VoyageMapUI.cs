// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>八个远征星位与星系观测台。用三类关卡的首次完成数驱动复苏，重玩、提示、星级和演示解锁均不重复计数。</summary>
    public sealed partial class VoyageMapUI
    {
        private static readonly string[] Names = {
            "微光初现", "星座遗迹", "昨日回响", "时间悖论", "镜界彼端", "破碎星穹", "星舰逃逸", "噬星者"
        };
        private static readonly string[] Themes = {
            "暗域探索", "星座重构", "时间回响", "多重回响", "平行世界", "空间折叠", "光轨驾驶", "三段反击"
        };
        private static readonly string[] Briefs = {
            "星雾笼罩了遗迹。用青光探路，点亮信标，再寻找远处的接收器。",
            "仙后座的星点散落在遗迹中。依次点亮它们，用光重新描出星座的轮廓。",
            "录下开门的动作，让过去的自己守住开关，腾出主镜引导红光穿过闸门。",
            "录制两段回响，让两个分身分别照亮开关。两道闸门同时开启，红光才能通过。",
            "两侧的镜子成对联动。切换联动方式，让青光和品红光穿过虫洞，抵达彼端。",
            "破碎的星域隔断了航路。翻折或旋转中央的星图，让错开的光路重新相接。",
            "为星舰铺设光轨。遇到风暴时，可以悬停等待，也可以开启护盾穿过风暴。",
            "噬星者正在吞没最后的星光。将它发出的红光反射回核心，找准时机击破三层装甲。"
        };
        private static readonly int[] Goals = { 0, 1, 3, 6, 9, 12, 18, 22, 26 };
        private static readonly string[] Stages = {
            "寂静星海", "恒星初燃", "行星入轨", "星云舒展", "空间站上线", "星舰启航", "星环辉映", "流星雨", "星系复苏"
        };

        /// <summary>星系外观只取决于实际完成过的关卡，与完成顺序、星徽、线路和选关权限无关。</summary>
        public static int Restored(SaveSystem save)
        {
            int count = 0;
            for (int i = 1; i <= LevelCatalog.Count; i++) if (save.GetStars(i) > 0) count++;
            for (int i = 1; i <= TrialCatalog.Count; i++) if (save.TrialStars(i) > 0) count++;
            for (int i = 1; i <= VoyageCatalog.Count; i++) if (save.VoyageStars(i) > 0) count++;
            return count;
        }

        private static int Stage(int count)
        {
            int stage = 0;
            while (stage + 1 < Goals.Length && count >= Goals[stage + 1]) stage++;
            return stage;
        }

        public static string StageName(int count) => Stages[Stage(count)];

        /// <summary>主菜单与观测台共用同一份矢量投影模型。绘图本身永不拦截界面射线。</summary>
        public static void Decorate(RectTransform parent, SaveSystem save)
        {
            var art = AstralGraphic.Draw(parent, "Restored system", Motif.Atlas, 0, 0, 0, 0, White);
            art.rectTransform.anchorMin = Vector2.zero;
            art.rectTransform.anchorMax = Vector2.one;
            art.Revival = new RevivalView { Lit = Restored(save) };
        }

        private readonly RectTransform page, atlas, observatory;
        private readonly GameFlowManager flow;
        private readonly RevivalView world = new RevivalView();
        private readonly RevivalView chart = new RevivalView { Nodes = new StarChart.Node[8] };
        private readonly Text summary, stage, next, counter, rating, number, title, theme, description, state, actionText;
        private readonly RectTransform progress;
        private readonly Button launch;
        private readonly Text[] milestones = new Text[Goals.Length];
        private readonly Button[] history = new Button[Goals.Length];
        private readonly Text observation, log;
        private int selected, total;
        public bool Visible => page.gameObject.activeSelf;

        public VoyageMapUI(RectTransform canvas, GameFlowManager flow, Action onBack)
        {
            this.flow = flow;
            page = Rect(canvas, "Voyage map", 0, 0, 1920, 1080);
            ActionButton(page, "离开远征", 98, 42, 214, 60, () => onBack(), false, "← 返回主菜单");
            summary = Label(page, "", 390, 39, 1428, 64, 24, Gold, TextAnchor.MiddleRight, true);
            Box(page, "Horizon", 98, 122, 1720, 2, Line, false);

            atlas = Rect(page, "Expedition", 0, 0, 1920, 1080);
            Label(atlas, "星穹远征", 95, 140, 292, 88, 62, White, TextAnchor.MiddleLeft, true, true);
            AstralGraphic.Draw(atlas, "Voyage orbits", Motif.Atlas, 0, 0, 1920, 1080, White).Revival = chart;
            for (int i = 0; i < chart.Nodes.Length; i++) AddNode(i);
            AstralGraphic.Draw(atlas, "Compass", Motif.Compass, 100, 955, 43, 43, Gold);
            Label(atlas, "选择星位查看任务。完成当前航段即可解锁下一站。", 158, 948, 938, 56, 22, Muted);

            var panel = Panel(atlas, "Voyage brief");
            number = Label(panel, "", 38, 30, 254, 42, 21, Gold, TextAnchor.MiddleLeft, true);
            rating = Label(panel, "", 298, 26, 154, 50, 30, Amber, TextAnchor.MiddleRight);
            title = Label(panel, "", 35, 75, 420, 76, 48, White, TextAnchor.MiddleLeft, true, true);
            theme = Label(panel, "", 38, 162, 220, 44, 23, Cyan, TextAnchor.MiddleLeft, true);
            state = Label(panel, "", 262, 162, 188, 44, 21, Muted, TextAnchor.MiddleRight);
            description = Label(panel, "", 38, 219, 412, 112, 22, White, TextAnchor.UpperLeft);
            dustGoal = Label(panel, "", 38, 330, 412, 39, 20, Violet, TextAnchor.MiddleLeft, true);
            description.lineSpacing = 1.12f;
            Box(panel, "Rule", 38, 382, 412, 1, Line, false);
            AstralGraphic.Draw(panel, "Orbit", Motif.Orbit, 36, 413, 36, 36, Gold);
            Label(panel, "星系复苏", 88, 407, 180, 48, 26, White, TextAnchor.MiddleLeft, true);
            counter = Label(panel, "", 286, 407, 164, 48, 24, Gold, TextAnchor.MiddleRight, true);
            var track = Box(panel, "Restoration", 38, 476, 412, 4, Line, false);
            progress = Box(track, "Recovered", 0, 0, 0, 4, Gold, false);
            stage = Label(panel, "", 38, 500, 412, 44, 23, Cyan, TextAnchor.MiddleLeft, true);
            next = Label(panel, "", 38, 545, 412, 46, 20, Muted);
            Tool(panel, "观测星系", "观测星系", Motif.Compass, 36, 610, 198, 66, ShowObservatory);
            Tool(panel, "星砂图鉴", "星砂图鉴", Motif.Star, 250, 610, 202, 66, OpenCollection);
            launch = ActionButton(panel, "进入远征", 36, 714, 416, 76, () => {
                if (flow.Save.VoyageOpen(selected)) flow.OpenVoyage(selected);
            }, true);
            actionText = launch.GetComponentInChildren<Text>();

            observatory = Rect(page, "Observatory view", 0, 0, 1920, 1080);
            Label(observatory, "星系观测", 95, 140, 292, 88, 62, White, TextAnchor.MiddleLeft, true, true);
            observation = Label(observatory, "", 404, 162, 850, 54, 25, Gold, TextAnchor.MiddleLeft, true);
            var view = Box(observatory, "Orbit control", 76, 236, 1218, 678, Color.clear);
            AstralGraphic.Draw(view, "Planetarium", Motif.Atlas, 0, 0, 1218, 678, White).Revival = world;
            view.gameObject.AddComponent<OrbitDrag>().View = world;
            AstralGraphic.Draw(observatory, "Orbit", Motif.Orbit, 98, 950, 42, 42, Gold);
            Label(observatory, "拖动调整轨道视角，滚轮缩放", 158, 943, 614, 54, 22, Muted);
            Tool(observatory, "复位视角", "复位视角", Motif.Reset, 1062, 938, 198, 64, world.Home);
            var journal = Panel(observatory, "Journal");
            Label(journal, "复苏纪事", 36, 25, 414, 66, 36, White, TextAnchor.MiddleLeft, true);
            log = Label(journal, "", 38, 98, 412, 74, 20, Muted, TextAnchor.UpperLeft);
            for (int i = 0; i < Goals.Length; i++)
            {
                int index = i;
                var row = Box(journal, "Milestone" + i, 36, 180 + i * 56, 416, 51, White);
                history[i] = Clickable(row, () => Observe(index), false, true);
                var palette = history[i].colors;
                palette.selectedColor = palette.highlightedColor = new Color(.3f,.6f,.9f,.18f);
                history[i].colors = palette;
                milestones[i] = Label(row, "", 12, 0, 393, 51, 22, Muted);
            }
            ActionButton(journal, "返回远征", 36, 714, 416, 76, Show, true, "返回远征星图");
            BuildCollection();
            Hide();
        }

        private static RectTransform Panel(RectTransform parent, string name)
        {
            var panel = GlassPanel(parent, name, 1330, 166, 488, 826, new Color32(10, 18, 39, 237), new Color(.75f,.83f,1f,.38f));
            Box(panel, "Rule", 36, 0, 112, 2, Gold, false);
            return panel;
        }

        private void AddNode(int i)
        {
            int n = i + 1;
            var node = chart.Nodes[i] = new StarChart.Node { Position = RevivalView.Points[i], Tint = RevivalView.Tints[i] };
            bool under = i == 0 || i >= 5;
            float y = under ? 54 : 124;
            var hit = Box(atlas, "VoyageNode" + n, node.Position.x - 93, node.Position.y - y, 186, 178, White);
            node.Button = Clickable(hit, () => Select(n), false, true);
            var colors = node.Button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(.5f, .76f, 1, .10f);
            colors.pressedColor = new Color(.65f, .84f, 1f, .20f);
            node.Button.colors = colors;
            node.Name = Label(hit, $"{n:00}   {Names[i]}", 0, under ? 107 : 0, 186, 44, 23, White, TextAnchor.MiddleCenter, true, true);
            node.Rating = Label(hit, "", 0, under ? 148 : 40, 186, 30, 19, Muted, TextAnchor.MiddleCenter);
            node.Lock = AstralGraphic.Draw(hit, "Seal", Motif.Lock, 77, y - 16, 32, 32, White);
        }

        private void Refresh()
        {
            page.gameObject.SetActive(true);
            total = Restored(flow.Save);
            int done = 0, stars = 0;
            chart.Lit = total;
            for (int i = 0; i < chart.Nodes.Length; i++)
            {
                var node = chart.Nodes[i];
                node.Open = flow.Save.VoyageOpen(i + 1);
                node.Stars = flow.Save.VoyageStars(i + 1);
                if (node.Stars > 0) done++;
                stars += node.Stars;
                node.Lock.gameObject.SetActive(!node.Open);
                node.Rating.text = node.Open ? LevelSelectUI.StarText(node.Stars) : "未解锁";
                node.Rating.color = node.Stars > 0 ? Gold : Muted;
            }
            summary.text = $"星砂   {flow.Save.StardustCount} / 8       ·       远征进度   {done} / 8       ·       ★   {stars} / 24       ·       星系复苏   {total} / 26";
        }

        public void Hide() => page.gameObject.SetActive(false);

        public void Show()
        {
            Refresh();
            collection.gameObject.SetActive(false);
            atlas.gameObject.SetActive(true);
            observatory.gameObject.SetActive(false);
            if (selected == 0)
            {
                selected = 1;
                while (selected < 8 && flow.Save.VoyageStars(selected) > 0 && flow.Save.VoyageOpen(selected + 1)) selected++;
            }
            Select(selected);
            counter.text = $"{total}  /  26";
            progress.sizeDelta = new Vector2(412 * total / 26f, 4);
            int milestone = Stage(total);
            stage.text = Stages[milestone];
            next.text = total < 26 ? $"再点亮 {Goals[milestone+1]-total} 颗星，解锁「{Stages[milestone+1]}」" : "全部星位已点亮，星海重归灿烂";
        }

        private void Select(int n)
        {
            selected = chart.Selected = n;
            for (int i = 0; i < chart.Nodes.Length; i++)
            {
                var item = chart.Nodes[i];
                item.Name.color = i == n - 1 ? Gold : item.Open ? White : Muted;
            }
            var node = chart.Nodes[n - 1];
            number.text = $"VOYAGE   /   {n:00}";
            title.text = Names[n - 1];
            theme.text = Themes[n - 1];
            theme.color = node.Tint;
            SetParagraph(description, Briefs[n - 1]);
            bool dust = flow.Save.HasStardust(n);
            dustGoal.text = $"星砂   ·   {VoyageHunt.Name(n)}     /     " + (dust ? "已收集" : "可选挑战");
            dustGoal.color = dust ? Gold : Violet;
            rating.text = LevelSelectUI.StarText(node.Stars);
            rating.color = node.Stars > 0 ? Amber : Muted;
            state.text = !node.Open ? "未解锁" : node.Stars > 0 ? "已完成" : "可出发";
            state.color = !node.Open ? Muted : Emerald;
            launch.interactable = node.Open;
            actionText.text = !node.Open ? $"请先完成第 {n - 1} 航段" : node.Stars > 0 ? "再次远征    →" : "进入远征    →";
        }

        /// <summary>能随时回看已经走过的星系阶段，复苏预览不改变存档。</summary>
        public void ShowObservatory()
        {
            Refresh();
            atlas.gameObject.SetActive(false);
            collection.gameObject.SetActive(false);
            observatory.gameObject.SetActive(true);
            Observe(Stage(total));
        }

        private void Observe(int chosen)
        {
            bool live = chosen == Stage(total);
            world.Lit = live ? total : Goals[chosen];
            observation.text = (live ? "当前星系" : "时光回望") + "    /    " + Stages[chosen];
            log.text = "每关首次通关时点亮一颗星。\n选择已解锁的阶段即可回看。";
            for (int i = 0; i < Goals.Length; i++)
            {
                bool open = total >= Goals[i];
                history[i].interactable = open;
                milestones[i].text = $"{Goals[i]:00}   /   {Stages[i]}" + (i == chosen ? "    ◆" : "");
                milestones[i].color = i == chosen ? Gold : open ? White : new Color32(115, 137, 174, 255);
            }
        }
    }
}
