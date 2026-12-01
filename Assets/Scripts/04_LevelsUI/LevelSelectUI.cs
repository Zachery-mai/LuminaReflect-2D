// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>四章十二张关卡卡片。演示模式在显示时叠加解锁权限，保留玩家原有进度。</summary>
    [DisallowMultipleComponent]
    public sealed class LevelSelectUI : MonoBehaviour
    {
        private sealed class LevelCard
        {
            public Button Button;
            public Text Stars, Record, Title;
            public Image Accent;
        }
        private RectTransform page;
        private GameFlowManager flow;
        private Button demo;
        private Text summary;
        private readonly LevelCard[] cards = new LevelCard[12];

        public void Build(Transform parent,GameFlowManager gameFlow,Action goBack)
        {
            if (page && page.parent==parent) return;
            if (page) Remove(page.gameObject);
            flow = gameFlow;
            page = Rect(parent,"Level selection",0,0,1920,1080);
            ActionButton(page,"返回主菜单",98,42,204,60,() => goBack());
            demo = ActionButton(page,"演示模式",1482,40,334,65,() => {
                flow.Save.DemoUnlock = !flow.Save.DemoUnlock;
                Refresh();
            });
            Box(page,"Header rule",98,123,1720,2,Line,false);
            Label(page,"关卡选择",95,143,690,92,65,White,TextAnchor.MiddleLeft,true);
            summary = Label(page,"",1120,156,693,70,28,Muted,TextAnchor.MiddleRight);
            for (int chapter=0;chapter<4;chapter++)
            {
                float y=259+chapter*191;
                int first=chapter*3+1;
                var meta=LevelCatalog.Read(first);
                Label(page,"第 "+(chapter+1)+" 章",101,y+12,199,45,22,Cyan);
                Label(page,meta.chapter,98,y+57,224,66,34,White,TextAnchor.MiddleLeft,true);
                for (int column=0;column<3;column++)
                {
                    int id=first+column;
                    var level=LevelCatalog.Read(id);
                    const float w=478,h=159;
                    var rect=Box(page,"Level "+id,327+column*501,y,w,h,Card);
                    var card=new LevelCard();
                    cards[id-1]=card;
                    card.Button=Clickable(rect,() => flow.OpenGameplay(id));
                    card.Accent=Box(rect,"State",0,0,4,h,Cyan,false).GetComponent<Image>();
                    Label(rect,id.ToString("00"),22,11,66,49,24,Muted);
                    card.Title=Label(rect,level.title,22,52,428,50,32,White,TextAnchor.MiddleLeft,true);
                    card.Stars=Label(rect,"",23,109,160,40,22,Amber);
                    card.Record=Label(rect,"",175,109,277,40,21,Muted,TextAnchor.MiddleRight);
                }
            }
            page.gameObject.SetActive(false);
        }
        public void Show()
        {
            page.gameObject.SetActive(true);
            Refresh();
        }
        public void Hide()
        {
            if (page) page.gameObject.SetActive(false);
        }
        private void Refresh()
        {
            int completed=0;
            for(int i=0;i<cards.Length;i++)
            {
                int id=i+1;
                bool open=flow.Save.IsUnlocked(id);
                int stars=flow.Save.GetStars(id);
                int best=flow.Save.GetBestMoves(id);
                var card=cards[i];
                card.Button.interactable=open;
                card.Title.color=open ? White : Muted;
                card.Accent.color=open ? Cyan : Line;
                card.Stars.text=StarText(stars);
                card.Stars.color=stars>0 ? Amber : Muted;
                card.Record.text=!open ? "未解锁" : best>=0 ? "最佳  "+best+" 步" : "可挑战";
                if (stars>0) completed++;
            }
            summary.text="已完成   "+completed.ToString("00")+"  /  12";
            ReplaceCaption(demo,flow.Save.DemoUnlock ? "演示模式 · 全解锁已开" : "演示模式 · 全解锁已关");
        }
        internal static string StarText(int stars)
        {
            int n=Mathf.Clamp(stars,0,3);
            return new string('★',n)+new string('☆',3-n);
        }
    }
}
