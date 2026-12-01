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
        public void Show(Canvas canvas,LevelData level,LevelClearStats stats,int reflections,
            Action advance,Action replay,Action chapters)
        {
            Hide();
            panel=Modal(canvas,"Victory",934,672);
            Label(panel,"第 "+level.id.ToString("00")+" 关  ·  "+level.title,64,39,790,66,27,Cyan);
            Label(panel,"光路接通",59,103,810,108,74,White,TextAnchor.MiddleLeft,true);
            Label(panel,LevelSelectUI.StarText(stats.Stars),62,221,785,88,56,Amber);
            Box(panel,"Result rule",63,331,806,2,Line,false);
            int seconds=Mathf.FloorToInt(stats.ElapsedSeconds);
            Metric(64,"用时",(seconds/60).ToString("00")+":"+(seconds%60).ToString("00"));
            Metric(343,"步数",stats.Moves.ToString());
            Metric(595,"反射数",reflections.ToString());
            ActionButton(panel,level.id<12 ? "下一关" : "返回选关",64,524,350,78,
                () => { if(level.id<12) advance(); else chapters(); },true);
            ActionButton(panel,"重玩",436,524,191,78,() => replay());
            if(level.id<12) ActionButton(panel,"返回选关",649,524,224,78,() => chapters());
        }
        private void Metric(float x,string caption,string value)
        {
            Label(panel,caption,x,356,218,48,22,Muted);
            Label(panel,value,x,407,238,66,42,White,TextAnchor.MiddleLeft,true);
        }
        public void Hide()
        {
            if (panel) Remove(panel.parent.gameObject);
            panel=null;
        }
    }
}
