// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic.FluidCraft;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI.FluidCraft
{
    /// <summary>工坊的常驻画笔、墨量与关卡选择界面，使用统一的安全画框。</summary>
    internal sealed class FluidCraftHUD
    {
        private readonly FluidCraftModeHost host;
        private readonly RectTransform frame,fill;
        private readonly Text title,brief,status,hintButton;
        private readonly Button preset,gravity,release;
        private readonly Button[] tools=new Button[5];
        private RectTransform picker;
        private static readonly string[] ToolNames={"石英光纤","凝露水滴","梯度光雾","镀银画笔","局部橡皮"};
        private static readonly string[] Chapters={"自由画板","织光成网","露珠聚变","幻景弯光"};

        internal FluidCraftHUD(FluidCraftModeHost owner)
        {
            host=owner;
            var canvas=CreateCanvas(host.transform,"FluidCraft HUD"); canvas.sortingOrder=180;
            frame=Frame(canvas);
            var top=GlassPanel(frame,"工坊标题",20,16,1880,110);
            title=Label(top,"",26,4,800,48,32,White,TextAnchor.MiddleLeft,true);
            brief=Label(top,"",26,52,1150,50,22,Muted);
            hintButton=ActionButton(top,"提示",967,4,228,46,host.CycleHint).GetComponentInChildren<Text>();
            ActionButton(top,"选关",1210,22,130,64,ShowPicker);
            ActionButton(top,"数学视图",1352,22,150,64,host.ToggleMathOverlay);
            ActionButton(top,"微距玻璃",1514,22,150,64,host.ToggleMacro3DGlassView);
            ActionButton(top,"返回主菜单",1676,22,184,64,host.ExitToMenu);
            var footer=GlassPanel(frame,"画笔与墨量",20,927,1880,138);
            for(int i=0;i<tools.Length;i++)
            {
                var tool=(CraftTool)i;
                tools[i]=ActionButton(footer,ToolNames[i],18+164*i,12,152,52,()=>host.Brush.Select(tool));
            }
            ActionButton(footer,"半径减",842,12,122,52,()=>host.Brush.Resize(-.01f));
            ActionButton(footer,"半径加",974,12,122,52,()=>host.Brush.Resize(.01f));
            ActionButton(footer,"撤销",1110,12,112,52,()=>{host.Brush.Cancel();host.Board.Undo();});
            ActionButton(footer,"重做",1234,12,112,52,()=>{host.Brush.Cancel();host.Board.Redo();});
            ActionButton(footer,"重置",1358,12,112,52,()=>host.LoadStage(host.CurrentStage));
            preset=ActionButton(footer,"艺术展演",1482,12,175,52,()=>host.ApplyReferenceSolutionAndStep());
            gravity=ActionButton(footer,"水滴重力",1670,12,190,52,()=>host.Board.Gravity=!host.Board.Gravity);
            release=ActionButton(footer,"重新落珠",1670,12,190,52,()=>host.Board.ReleaseWater());
            status=Label(footer,"",18,72,1440,52,22,White);
            var track=Box(footer,"墨量",1464,92,390,14,Line,false);
            fill=Box(track,"剩余墨量",0,0,390,14,Cyan,false);
            title.font=brief.font=status.font=GetDefaultFont();
        }

        internal void RefreshHint()
        {
            int s=host.CurrentStage;
            hintButton.text=host.HintStage==2?"关闭提示":host.HintStage==1?"查看幽灵提示":
                s==0?"创意提示":"思路提示（限二星）";
            brief.text=host.HintStage==0 ? FluidCraftStages.Briefs[s] :
                (host.HintStage==1 ? "思路提示　" : "幽灵提示　")+FluidCraftStages.Ideas[s];
        }
        internal void Refresh()
        {
            int s=host.CurrentStage;
            var b=host.Board;
            string heading=s==0?"神笔造物  /  自由艺术沙盒":
                Chapters[(s-1)/3+1]+"  /  第 "+s+" 关  "+FluidCraftStages.Titles[s];
            if(title.text!=heading) title.text=heading;
            string ink=s==0?"无限":Mathf.RoundToInt(host.RemainingInkRatio*100)+"%";
            string result=host.IsCleared?"   已通关 "+b.Stars+" 星":"";
            string caption=ToolNames[(int)host.Brush.Tool]+"   半径 "+host.Brush.Radius.ToString("0.00")+
                "    墨量 "+ink+"    笔数 "+b.StrokeCount+"    数学层 "+(host.Overlay?"开":"关")+
                "    视角 "+(host.Macro?"微距":"平面")+(s==0?"    重力 "+(b.Gravity?"开":"关"):"")+result;
            if(status.text!=caption)status.text=caption;
            fill.sizeDelta=new Vector2(390*host.RemainingInkRatio,14);
            for(int i=0;i<tools.Length;i++) tools[i].interactable=i!=(int)host.Brush.Tool;
            if(preset.gameObject.activeSelf!=(s==0))preset.gameObject.SetActive(s==0);
            if(release.gameObject.activeSelf!=(s==8))release.gameObject.SetActive(s==8);
            if(gravity.gameObject.activeSelf!=(s==0))gravity.gameObject.SetActive(s==0);
        }

        private void ShowPicker()
        {
            if(picker) { picker.gameObject.SetActive(!picker.gameObject.activeSelf); return; }
            picker=Box(frame,"工坊选关",0,0,1920,1080,new Color(.02f,.04f,.08f,.94f));
            var panel=GlassPanel(picker,"章节",420,194,1080,654);
            Label(panel,"选择画板",32,16,550,64,34,White,TextAnchor.MiddleLeft,true);
            ActionButton(panel,"关闭选关",852,22,196,58,ClosePicker);
            ActionButton(panel,"自由画板",32,96,1016,78,()=>host.LoadStage(0));
            for(int chapter=0;chapter<3;chapter++)
            {
                float y=188+chapter*148;
                Label(panel,Chapters[chapter+1],32,y,500,44,22,Cyan);
                for(int j=0;j<3;j++)
                {
                    int stage=1+3*chapter+j;
                    ActionButton(panel,"第 "+stage+" 关  "+FluidCraftStages.Titles[stage],
                        32+j*343,y+48,330,76,()=>host.LoadStage(stage));
                }
            }
        }

        internal void ClosePicker()
        {
            if(!picker)return;
            picker.gameObject.SetActive(false);

        }
    }
}
