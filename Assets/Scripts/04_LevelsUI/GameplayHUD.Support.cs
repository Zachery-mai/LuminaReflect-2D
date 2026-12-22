// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>第八关四个可点击的星位与核心。跟随真实相机投影，不占用可旋转镜面的点击区。</summary>
    public sealed partial class GameplayHUD
    {
        private Button bossSupport, coreStrike;
        private RectTransform supportLayer;
        private readonly Button[] starPads=new Button[4];
        private readonly AstralGraphic[] padGraphics=new AstralGraphic[4];
        private readonly Text[] padNumbers=new Text[4];
        private Text supportCaption;

        private void BuildSupport()
        {
            if (supportLayer) Remove(supportLayer.gameObject);
            bool boss=loader.Voyage is VoyageClimax && flow.CurrentSubIndex==8;
            bossSupport.gameObject.SetActive(boss);
            if (!boss) return;
            supportCaption=bossSupport.GetComponentInChildren<Text>();
            supportLayer=Rect(frame,"Starship",0,0,1920,1080);
            for(int i=0;i<4;i++)
            {
                int pad=i+1;
                var r=Box(supportLayer,"Support"+pad,0,0,86,86,White);
                starPads[i]=Clickable(r,()=>{
                    if (!suspended && loader.Voyage is VoyageClimax battle)
                    {
                        battle.FireAt(pad);
                        UpdateVoyage();
                    }
                },false,true);
                padGraphics[i]=AstralGraphic.Draw(r,"Signal",Motif.Support,0,0,86,86,White);
                padNumbers[i]=Label(r,pad.ToString(),0,0,86,86,25,White,TextAnchor.MiddleCenter,true);
            }
            var target=Box(supportLayer,"StrikeCore",0,0,122,122,White);
            coreStrike=Clickable(target,()=>{
                if (!suspended && loader.Voyage is VoyageClimax battle && battle.Linked && battle.Exposed)
                    battle.Act(1);
            },false,true);
            // 透明命中区必须保留核心本身的倒计时与金色星芒。
            coreStrike.transition=Selectable.Transition.None;
            coreStrike.targetGraphic.color=Color.clear;
            RefreshSupport();
        }

        private void ToggleSupport()
        {
            if (suspended || !(loader.Voyage is VoyageClimax battle) || (worldInput && worldInput.HasGesture)) return;
            battle.ToggleSupport();
            UpdateVoyage();
        }

        private void RefreshSupport()
        {
            if (!(loader.Voyage is VoyageClimax battle) || !supportLayer) return;
            bool active=battle.SupportActive;
            bossSupport.interactable=battle.Hits<3 && !simulation.Rules.IsCleared;
            supportCaption.text=active ? "收回星舰" : "星舰支援";
            supportCaption.color=active ? Emerald : White;
            bool show=battle.ShowSupport;
            bool canStrike=battle.Linked && battle.Exposed && battle.Hits<3;
            var cam=Camera.main;
            if (!cam) return;
            Vector2 Position(Vector2 world) => Project(cam,world)+new Vector2(960,-540);
            coreStrike.gameObject.SetActive(canStrike);
            if (canStrike) ((RectTransform)coreStrike.transform).anchoredPosition=Position(Vector2.zero);
            for(int i=0;i<4;i++)
            {
                var button=starPads[i];
                button.gameObject.SetActive(show);
                if (!show) continue;
                int pad=i+1;
                ((RectTransform)button.transform).anchoredPosition=Position(VoyageClimax.PadPosition(pad));
                bool lit=battle.Hits==1 ? battle.Note==pad : battle.SupportTarget==pad;
                bool miss=battle.SupportMiss==pad;
                var tint=miss ? Crimson : !lit ? Muted : battle.Hits==0 ? Crimson : battle.Hits==1 ? Cyan : Gold;
                padNumbers[i].color=lit ? White : tint;
                button.interactable=!battle.ShowingNotes;
                padGraphics[i].Signal(tint,lit,battle.Hits,lit && battle.Hits==2 ? battle.ChaseLeft : 1);
            }
        }
    }
}
