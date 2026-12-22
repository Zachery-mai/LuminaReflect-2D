// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>基础关的路线手册。选择标签只改变线索与幽灵姿态，实际通关路线由光段判定。</summary>
    public sealed partial class GameplayHUD
    {
        private RectTransform routePanel;
        private Text routeName, routeClue, routeLength, routeEnergy;
        private Button[] routeButtons;
        private int lastMeasurement;

        /// <summary>秘境特有器件的操作说明，与消耗三星资格的幽灵提示分开。</summary>
        private void ShowRiftGuide()
        {
            if (pause || victory.IsOpen) return;
            Suspend();
            pause=Modal(canvas,"Rift guide",1000,698);
            Label(pause,"秘境器件手册",56,37,650,62,39,White,TextAnchor.MiddleLeft,true);
            ActionButton(pause,"关闭手册",762,42,184,58,Dismiss,false,"继续游戏");
            string[] names={"虫洞","曲面镜","色散棱镜","黑洞","放大晶体","星穹背包"};
            string[] tips={
                "光束从同编号的另一端射出。若出口可旋转，转动它就能改变出射方向。",
                "移动镜面会改变入射点。入射点处的法线不同，反射方向也会改变。",
                "棱镜将白光分成红、绿、蓝三束光。分别调整各自光路上的镜子。",
                "黑洞能使附近的光束弯曲。光束进入中心暗区会被吸收。",
                "放在分光镜前可以增强两束光，放在分光镜后只增强所在支路的光。",
                "点击背包中的加号投放元件，拖动元件调整位置。选中元件后，点击背包中对应的按钮即可回收。"
            };
            for (int i=0;i<names.Length;i++)
            {
                float y=131+78*i;
                Box(pause,"Rule",55,y,890,1,Line,false);
                Label(pause,names[i],56,y,174,75,25,Cyan,TextAnchor.MiddleLeft,true);
                SetParagraph(Label(pause,"",236,y,707,75,21,White,TextAnchor.MiddleLeft), tips[i]);
            }
            Label(pause,"按 Tab 查看法线与入射角    ·    阅读手册不影响三星评价",56,610,886,58,20,Gold);
        }

        private void BuildRouteControls(LevelData level)
        {
            if (routePanel) Remove(routePanel.gameObject);
            routePanel = null;
            bool campaign=flow.ActiveMode==PlayModeKind.Campaign;
            bool show=(campaign || flow.Learning || flow.ActiveMode==PlayModeKind.Endless) && level.routes?.Length>0;
            teaching.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,show ? 108 : 160);
            if (!show) return;

            challenge.gameObject.SetActive(false);
            int n = level.routes.Length, mask = campaign ? flow.Save.Discovered(level.id) : 0;
            int selected = loader.HintRoute;
            if ((mask & (1 << selected)) != 0)
                for (int i=0; i<n; i++)
                    if ((mask & (1 << i)) == 0) { selected=i; break; }

            // 即使目标清单达到六行，上方教学卡也只占到 y=643。
            routePanel = GlassPanel(challenge.parent,"Route journal",24,655,356,270,
                new Color32(16,29,54,230),Line,false);
            AstralGraphic.Draw(routePanel,"Orbit",Motif.Orbit,15,13,35,35,Gold);
            Label(routePanel,"光路探索",60,9,144,42,22,White,TextAnchor.MiddleLeft,true);
            Label(routePanel,campaign ? $"已发现  {CampaignRoute.CountFound(mask)} / {n}" : $"{n} 条路线 · 任选",196,11,143,38,18,Gold,TextAnchor.MiddleRight);
            routeButtons = new Button[n];
            float width = (324 - 10*(n-1)) / (float)n;
            for (int i=0; i<n; i++)
            {
                int index = i;
                bool found = (mask & (1 << i)) != 0;
                var tab = Box(routePanel,"Route " + i,16+i*(width+10),64,width,49,White);
                routeButtons[i] = Clickable(tab,() => ChooseRoute(index,true));
                Label(tab,((char)('A'+index)).ToString(),0,0,width,49,22,White,TextAnchor.MiddleCenter,true);
                if (found) AstralGraphic.Draw(tab,"Found",Motif.Star,width-22,5,17,17,Gold);
            }
            routeName = Label(routePanel,"",17,123,124,42,21,Cyan,TextAnchor.MiddleLeft,true);
            routeClue = Label(routePanel,"",17,167,322,63,18,Muted,TextAnchor.UpperLeft);
            routeClue.resizeTextForBestFit = true;
            routeClue.resizeTextMinSize = 16;
            routeClue.resizeTextMaxSize = 18;
            Label(routePanel,$"三星  {level.parMoves} 步内 · 不用提示",133,125,205,40,17,Gold,TextAnchor.MiddleRight);
            Label(routePanel,"只需接通一条路线，切换线索不影响三星",17,222,321,39,16,Muted,TextAnchor.MiddleLeft);

            routeLength = Label(routePanel,"",2,-63,177,42,18,Cyan,TextAnchor.MiddleLeft);
            routeEnergy = Label(routePanel,"",180,-63,173,42,18,Gold,TextAnchor.MiddleRight);
            lastMeasurement = -1;
            ChooseRoute(selected,false);
        }

        private void ChooseRoute(int index, bool manual)
        {
            loader.SelectHintRoute(index);
            var route = loader.Current.routes[index];
            if (manual) ReopenTutorial();
            routeName.text = route.name;
            SetParagraph(routeClue, route.clue);
            for (int i=0; i<routeButtons.Length; i++)
            {
                var button=routeButtons[i];
                var colors=button.colors;
                bool selected = i==index;
                colors.normalColor = selected ? new Color32(34,84,105,255) : Card;
                colors.highlightedColor = colors.selectedColor = selected ? new Color32(38,100,119,255) : new Color32(46,72,114,255);
                button.colors=colors;
                button.GetComponentInChildren<Text>().color = selected ? Cyan : Muted;
            }
        }

        /// <summary>仅在光线重新计算后更新，使用与结算相同的有效光程与到靶能量。</summary>
        private void UpdateRouteMeters()
        {
            if (simulation.LastResult == null || simulation.RecomputedFrames == lastMeasurement) return;
            lastMeasurement = simulation.RecomputedFrames;
            var result = RouteResult.Measure(loader.Current,simulation.LastResult);
            routeLength.text = result.Length > 0 ? $"有效光程  {result.Length:F2}" : "有效光程  —";
            routeEnergy.text = result.Energy > 0 ? $"入靶能量  {result.Energy:F3}" : "入靶能量  —";
        }
    }
}
