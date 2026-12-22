// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>远征控制台固定在目标与提示之间。始终为任务状态和操作预留空间。</summary>
    public sealed partial class GameplayHUD
    {
        private RectTransform voyagePanel;
        private Button changeLayout, voyageSkill;
        private Text skillCaption;
        private bool showSkillHelp;

        /// <summary>在光学台内点击信标或星点。UI、拖动镜面和旋转手柄仍由输入控制器优先处理。</summary>
        private void AimAtBoard(Vector2 point)
        {
            if (suspended || !(loader.Voyage is VoyageSurvey survey)) return;
            var camera = Camera.main;
            if (!camera) return;
            var local = Project(camera, point);
            if (OpticalBenchFraming.PlayArea(false).Contains(new Vector2(local.x+960,540-local.y)))
                survey.AimAt(point);
        }

        private void UseVoyageSkill()
        {
            if (suspended || !(loader.Voyage is IVoyageSkill skill) || !skill.SkillReady) return;
            skill.UseSkill();
            UpdateVoyage();
        }
        private Text missionStatus, missionAdvice;
        private string lastAdvice, lastHunt;
        private RectTransform huntPanel, huntCharge;
        private Text huntName, huntDetail, huntState, voyagePar;
        private Button huntToggle;
        private int lastPar;
        private readonly Button[] controls=new Button[2];
        private readonly Text[] captions=new Text[2];

        private string VoyageTip()
        {
            switch (flow.VoyageIndex)
            {
                case 1: return "将光源旁的镜子转到 135°，点亮信标后转到 45°。将上方镜子转到 -135°。";
                case 2: return "依次转到 30°、155°、15°、170°，每次都点「刻下星点」。最后转到 5°。";
                case 3: return "左侧主镜转到 45°，点亮青色开关后封存回响。再将主镜转到 135°，让红光向下。";
                case 4: return "主镜转到 45° 和 120° 时分别封存回响。最后转到 135°，用下方两面镜子引导红光。";
                case 5: return "切换到「镜像联动」。左下镜转到 45°，再拖动右侧轨道镜，调整上方两面镜子的高度。";
                case 6: return "从初始状态先左右翻折，再顺时针旋转 90°。让蓝光从金框左上方进入，从右下方射出。";
                case 7: return "第一道红环前先悬停，等它变绿再继续。遇到第二道红环时开启护盾。";
                default: return "可用「时间减速」延长反击时间。依次从右上、左下、右下反射红光。每次等金环亮起再点「反击」。";
            }
        }

        private void BuildVoyageControls()
        {
            if (voyagePanel) Remove(voyagePanel.gameObject);
            if (huntPanel) Remove(huntPanel.gameObject);
            voyagePanel=huntPanel=null;
            lastHunt=null;
            lastPar=0;
            lastAdvice=null;
            BuildSupport();
            showSkillHelp=false;
            voyageSkill.gameObject.SetActive(loader.Voyage is IVoyageSkill);
            skillCaption = voyageSkill.GetComponentInChildren<Text>(true);
            ReplaceCaption(guideButton,loader.Voyage!=null ? "演练" : "指引");
            shortHelp.text=loader.Voyage is VoyageSurvey ? "点击目标瞄准   ·   拖动镜面白点微调角度" :
                "拖动元件调整位置   ·   拖动白点旋转   ·   松手计步";
            if (loader.Voyage==null) return;
            challenge.gameObject.SetActive(false);
            teaching.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,103);
            ReplaceCaption(hintButton,"思路提示");
            var panel=voyagePanel=GlassPanel(challenge.parent,"Flight instruments",24,598,356,326,
                new Color32(13,27,51,241),Line,false);
            AstralGraphic.Draw(panel,"Navigator",Motif.Compass,16,14,35,35,Gold);
            Label(panel,flow.Learning ? "练习记录" : "航行日志",59,9,92,43,21,White,TextAnchor.MiddleLeft,true);
            voyagePar=Label(panel,"",151,10,188,40,16,Gold,TextAnchor.MiddleRight);
            huntPanel=GlassPanel(challenge.parent,"Stardust",24,466,356,118,
                new Color32(28,24,55,239),new Color32(111,97,167,210),false);
            AstralGraphic.Draw(huntPanel,"Crystal",Motif.Star,14,13,25,25,Gold);
            huntName=Label(huntPanel,flow.Learning ? "星砂练习 · 可跳过" : "星砂支线 · "+VoyageHunt.Name(flow.VoyageIndex),
                45,5,198,40,20,Gold,TextAnchor.MiddleLeft,true);
            huntDetail=Label(huntPanel,"",17,47,322,59,18,White,TextAnchor.UpperLeft);
            huntDetail.resizeTextForBestFit=true;
            huntDetail.resizeTextMinSize=16;
            huntDetail.resizeTextMaxSize=18;
            var state=Box(huntPanel,"StardustToggle",244,5,100,39,White);
            huntToggle=Clickable(state,()=>{
                if (!suspended) loader.Voyage?.Hunt.Toggle();
                if (voyagePanel) UpdateVoyage();
            },false,true);
            huntState=Label(state,"",0,0,100,39,17,Cyan,TextAnchor.MiddleCenter,true);
            huntCharge=Box(huntPanel,"Stardust progress",17,105,0,3,Violet,false);
            missionStatus=Label(panel,"",17,55,322,65,20,Cyan,TextAnchor.MiddleLeft,true);
            missionAdvice=Label(panel,"",17,129,322,98,18,Muted,TextAnchor.UpperLeft);
            foreach(var line in new[]{missionStatus,missionAdvice})
            {
                line.resizeTextForBestFit=true;
                line.resizeTextMinSize=16;
                line.resizeTextMaxSize=line.fontSize;
            }
            Box(panel,"Rule",16,119,324,1,Line,false);
            for(int i=0;i<2;i++)
            {
                int action=i;
                var button=controls[i]=ActionButton(panel,"Voyage"+i,15+168*i,242,157,65,()=>{
                    if (!suspended) loader.Voyage?.Act(action);
                    if (voyagePanel) UpdateVoyage();
                },i==0,"");
                captions[i]=button.GetComponentInChildren<Text>();
                captions[i].fontSize=21;
            }
            UpdateVoyage();
        }

        private void UpdateVoyage()
        {
            var mission=loader.Voyage;
            if (mission==null) return;
            bool cleared=simulation.Rules.IsCleared;
            if (mission is IVoyageSkill skill)
            {
                skillCaption.text=skill.SkillLabel;
                voyageSkill.interactable=skill.SkillReady;
            }
            if (bossSupport.gameObject.activeSelf) RefreshSupport();
            var hunt=mission.Hunt;
            bool precision=mission is VoyageClimax last && last.PrecisionWindow;
            bool toggle=flow.VoyageIndex<=6 && !hunt.Collected && !cleared;
            huntToggle.interactable=toggle;
            huntState.text=hunt.Collected ? (flow.Learning ? "练习完成" : "已取得") : toggle ? (hunt.Visible ? "隐藏晶体" : "显示晶体") :
                precision ? "时机已到" : "可选挑战";
            huntName.color=hunt.Collected ? Emerald : Gold;
            huntState.color=hunt.Collected ? Emerald : precision ? Gold : Cyan;
            huntCharge.sizeDelta=new Vector2(322*hunt.Charge,3);
            string objective=flow.Learning && hunt.Collected ? "本课已获得额外步数。正式星砂请在远征中收集。" : hunt.Instruction;
            if (lastHunt!=objective)
            {
                SetParagraph(huntDetail,objective);
                lastHunt=objective;
            }
            if (lastPar!=simulation.Rules.ParMoves)
            {
                lastPar=simulation.Rules.ParMoves;
                voyagePar.text=$"三星 · {lastPar} 步内且无提示";
            }
            missionStatus.text=cleared ? "航段完成" : mission.Status;
            string advice = cleared ? "已完成本关全部目标。" : showSkillHelp && !precision && !(mission is VoyageClimax boss && boss.ShowingNotes) && mission is IVoyageSkill power ? power.SkillHelp : mission.Advice;
            if (advice != lastAdvice)
            {
                SetParagraph(missionAdvice, advice);
                lastAdvice = advice;
            }
            for (int i=0;i<2;i++)
            {
                string caption=i==0 ? mission.Primary : mission.Secondary;
                bool visible=!cleared && !string.IsNullOrEmpty(caption);
                if (controls[i].gameObject.activeSelf!=visible) controls[i].gameObject.SetActive(visible);
                if (visible) captions[i].text=caption;
            }
        }
    }
}
