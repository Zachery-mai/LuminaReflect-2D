// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>实战练习使用关卡自身的命中、开关和脉冲状态给出下一步操作。</summary>
    public sealed partial class GameplayHUD
    {
        private int coachingStage;
        private RectTransform cycle;
        /// <summary>组内进度按题号显示。回看旧题不会把已通过的轮次当作下一题。</summary>
        private void BuildRoundProgress(LevelData level)
        {
            if (cycle) Remove(cycle.gameObject);
            if (flow.ActiveMode!=PlayModeKind.Endless || objectiveRows.Count>3) return;
            const int count=EndlessLevelGenerator.CycleSize;
            int round=level.id-300;
            if (round<0) return;
            int current=round%count;
            // 位于最多三行目标和指引的下方，双路线测量行的上方。
            teaching.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,108);
            cycle=Rect(challenge.parent,"Round progress",24,474,356,102);
            Label(cycle,$"第 {round/count+1} 组    ·    {current+1} / {count}",1,0,222,40,20,White,TextAnchor.MiddleLeft,true);
            Label(cycle,$"本次 {flow.Save.RunStars} 星",200,0,155,40,19,Gold,TextAnchor.MiddleRight);
            for(int i=0;i<count;i++)
            {
                if (i<count-1) Box(cycle,"Link",29+i*46,69,22,2,i<current ? Gold : Line,false);
                var color=i<current ? Gold : i==current ? Cyan : Muted;
                var icon=i<current ? Motif.Star : i==current ? Motif.Compass : i==count-1 ? Motif.Laurel : Motif.Orbit;
                int size=i==current ? 34 : 22;
                AstralGraphic.Draw(cycle,"Round",icon,17+i*46-size/2,70-size/2,size,size,color);
            }
        }
        private bool Editing => flow.ActiveMode==PlayModeKind.Editor && editorController && !editorController.IsPlayTestMode;
        internal string Destination => flow.Learning ? "课程目录" : flow.ActiveMode==PlayModeKind.Endless ? "挑战记录" :
            flow.ActiveMode==PlayModeKind.Editor ? "返回主菜单" : flow.ActiveMode==PlayModeKind.Campaign ? "基础选关" : "返回星图";

        private void OpenModeBook()
        {
            if (suspended || victory.IsOpen) return;
            Suspend();
            pause=flow.Learning ? ModePanels.Lessons(canvas,flow,Dismiss,flow.CurrentSubIndex) :
                ModePanels.Endless(canvas,flow,Dismiss,true);
        }

        /// <summary>只在实测光路跨过教学节点时更新。撤销可回到上一步，不替玩家旋转器件。</summary>
        private void CoachLesson()
        {
            if (loader.Current==null || simulation.LastResult==null || simulation.Receivers.Count==0) return;
            int stage=0;
            string step=null;
            switch(flow.CurrentSubIndex)
            {
                case 2:
                    if (simulation.Receivers[0].IsLit)
                    { stage=1; step="滤色成功！保持滤色片的位置，等接收器完成充能。"; }
                    break;
                case 3:
                    if (simulation.IsSwitchActive(60))
                    { stage=1; step="开关已点亮。保持上方光束不动，转动右下方的镜子，让另一束光向上穿过闸门。"; }
                    break;
                case 5:
                    if (simulation.LastResult.HitSummaries.ContainsKey(11))
                    { stage=1; step="青光已进入虫洞。转动右侧出口，让射出的光束指向接收器。"; }
                    break;
                case 6:
                    if (loader.Inventory.Count>0 && loader.Inventory[0].IsPlaced)
                    { stage=1; step="晶体已取出。沿光源找到分光之前的那段青光，把晶体拖到这段光路上，同时增强两束光。"; }
                    break;
                case 7:
                    var pulse=simulation.Challenge;
                    if (pulse==null) return;
                    if (pulse.InFlight)
                    { stage=1; step="观察这次试射。寻找光束第一次偏离目标的位置。"; }
                    else if (pulse.Shots>0 && !pulse.Hidden)
                    { stage=2; step="沿光路找到偏离的镜子，调整后再发射。移动镜子时光束会重新隐藏。"; }
                    break;
                default: return;
            }
            if (coachingStage==stage) return;
            coachingStage=stage;
            ApplyTeachingCard(stage==0 ? "课程指引" : "随堂练习",step??loader.Current.tutorial,true);
        }
    }
}
