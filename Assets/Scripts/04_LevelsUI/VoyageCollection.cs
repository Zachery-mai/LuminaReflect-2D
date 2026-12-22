// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>远征星砂图鉴。选择星砂可回到对应航段，所有尾迹都可预览，装备时才检查收集进度。</summary>
    public sealed partial class VoyageMapUI
    {
        private RectTransform collection;
        private Text dustGoal, trailTitle, trailInfo, equipText;
        private Button equip;
        private AstralGraphic showcase;
        private readonly Text[] owned = new Text[8], styleStatus = new Text[5];
        private readonly AstralGraphic[] crystals = new AstralGraphic[8];
        private readonly Image[] outlines = new Image[5];
        private int previewStyle;

        private void BuildCollection()
        {
            collection = Rect(page,"Stardust archive",0,0,1920,1080);
            Label(collection,"星砂图鉴",95,140,400,88,62,White,TextAnchor.MiddleLeft,true,true);
            Label(collection,"每个航段可收集一份星砂。完成支线并通关即可保存，跳过支线也能通关。",
                101,232,1180,52,23,Muted);
            showcase = AstralGraphic.Draw(collection,"Preview",Motif.Trail,94,280,1152,440,White);
            trailTitle = Label(collection,"",96,650,1152,65,34,Gold,TextAnchor.MiddleCenter,true);
            Box(collection,"Horizon",100,759,1140,1,Line,false);
            for (int i=0; i<8; i++)
            {
                int id=i+1;
                var item=Box(collection,"DustNode"+id,96+i*144,778,140,139,White);
                Clickable(item,()=>{ selected=id; Show(); },false,true);
                crystals[i]=AstralGraphic.Draw(item,"Gem",Motif.Star,49,10,42,42,Muted);
                Label(item,VoyageHunt.Name(id),2,54,136,40,21,White,TextAnchor.MiddleCenter,true);
                owned[i]=Label(item,"",1,95,138,34,17,Muted,TextAnchor.MiddleCenter);
            }
            Label(collection,"选择上方的星砂，可在远征星图中定位对应的航段。",100,941,1136,58,22,Muted,TextAnchor.MiddleCenter);

            var shelf=Panel(collection,"Trail controls");
            Label(shelf,"光束尾迹",36,22,407,66,36,White,TextAnchor.MiddleLeft,true);
            Label(shelf,"每收集两份星砂，解锁一种尾迹。",38,95,412,44,21,Muted);
            for (int i=0; i<5; i++)
            {
                int slot=i;
                var row=Box(shelf,"Trail"+i,36,157+84*i,416,72,White);
                Clickable(row,()=>PreviewTrail(slot));
                outlines[i]=AddBorder(row,Line);
                Label(row,"0"+i,18,0,49,72,18,Gold);
                Label(row,VoyageHunt.TrailName(i),75,0,125,72,24,White,TextAnchor.MiddleLeft,true);
                styleStatus[i]=Label(row,"",191,0,202,72,19,Muted,TextAnchor.MiddleRight);
            }
            trailInfo=Label(shelf,"",36,575,416,47,19,Cyan,TextAnchor.MiddleCenter);
            equip=ActionButton(shelf,"装备尾迹",36,634,416,70,()=>{
                flow.Save.EquipTrail(previewStyle);
                PreviewTrail(previewStyle);
            },true);
            equipText= equip.GetComponentInChildren<Text>();
            ActionButton(shelf,"退出图鉴",36,719,416,70,Show,false,"返回远征星图");
            collection.gameObject.SetActive(false);
        }

        private void OpenCollection()
        {
            atlas.gameObject.SetActive(false);
            collection.gameObject.SetActive(true);
            for (int i=0; i<owned.Length; i++)
            {
                bool done=flow.Save.HasStardust(i+1);
                owned[i].text=$"{i+1:00}   /   "+(done ? "已收集" : "未收集");
                owned[i].color=done ? Gold : Muted;
                crystals[i].color=done ? Gold : Line;
            }
            PreviewTrail(flow.Save.VoyageTrailStyle);
        }

        private void PreviewTrail(int style)
        {
            previewStyle=showcase.TrailStyle=style;
            trailTitle.text="尾迹预览   ·   "+VoyageHunt.TrailName(style);
            int current=flow.Save.VoyageTrailStyle, count=flow.Save.StardustCount;
            for (int i=0; i<5; i++)
            {
                outlines[i].color=i==style ? Gold : Line;
                styleStatus[i].text=i==current ? "已装备" : 2*i>count ? $"需要 {2*i} 份星砂" : "可装备";
                styleStatus[i].color=i==current ? Emerald : i==style ? Gold : Muted;
            }
            bool unlocked=2*style<=count;
            equip.interactable=unlocked && current!=style;
            equipText.text=!unlocked ? "尚未解锁" : current==style ? "已装备" : "装备尾迹";
            trailInfo.text=unlocked ? "尾迹仅在远征中显示，不改变光色。" : $"再收集 {2*style-count} 份星砂即可装备。";
        }
    }
}
