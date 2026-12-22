// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic.Sanctuary3D;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI.Sanctuary3D
{
    /// <summary>神殿的关卡导航、双手工具、偏振滑条、同步地图及鼠标命中区域。</summary>
    internal sealed class SanctuaryHUD
    {
        private readonly Sanctuary3DModeHost host;
        private readonly SanctuaryMap map;
        private readonly RectTransform header,tools,atlas;
        private readonly Text title,task,readout,aim,hintButton;
        private readonly Slider slider;
        private readonly Button[] levels=new Button[8];
        private readonly List<RaycastResult> hits=new List<RaycastResult>();
        private EventSystem events;
        private PointerEventData pointer;
        internal bool FreeLook { get; private set; }
        private SanctuarySimulation World => host.World;
        internal SanctuaryHUD(Sanctuary3DModeHost host)
        {
            this.host=host;
            var canvas=CreateCanvas(host.transform,"Sanctuary HUD"); var frame=Frame(canvas);
            header=GlassPanel(frame,"圣殿导航",24,22,1340,112);
            title=Label(header,"",20,4,480,55,34,Gold,TextAnchor.MiddleLeft,true);
            task=Label(header,"",20,59,1290,44,22,White);
            for(int i=0;i<8;i++)
            {
                int stage=i+1;
                levels[i]=ActionButton(header,stage.ToString(),600+i*89,9,75,44,()=>host.LoadStage(stage));
            }
            atlas=GlassPanel(frame,"地形图",1518,22,378,302);
            Label(atlas,"圣殿平面图",16,4,200,38,23,Gold);
            Label(atlas,"北 ↑",272,4,84,38,21,Muted,TextAnchor.MiddleRight);
            map=Rect(atlas,"XZ",12,48,354,242).gameObject.AddComponent<SanctuaryMap>(); map.raycastTarget=false;
            aim=Label(frame,"＋",925,502,70,76,35,White,TextAnchor.MiddleCenter);
            tools=GlassPanel(frame,"取景工具",24,868,1872,190);
            readout=Label(tools,"",18,2,1834,42,21,Cyan);
            ActionButton(tools,"手持棱镜 H",16,48,190,52,()=>World.ToggleHand());
            ActionButton(tools,"部署 / 收回 F",216,48,200,52,()=>World.ToggleTripod());
            ActionButton(tools,"锁定视界接光",426,48,198,52,()=>World.TryLockPerspectiveBridge(host.ViewAspect));
            ActionButton(tools,"拍摄空间快照",634,48,198,52,()=>World.CaptureSpatialSnapshot());
            ActionButton(tools,"展开空间快照",842,48,198,52,()=>World.DeploySpatialSnapshot());
            ActionButton(tools,"设定星枢 R",1050,48,182,52,()=>World.SetStarNormal(World.Yaw,World.Pitch));
            ActionButton(tools,"Tab 数学叠加",1242,48,192,52,host.ToggleMathOverlay);
            ActionButton(tools,"V 俯视蓝图",1444,48,182,52,host.ToggleBlueprintView);
            ActionButton(tools,"返回主菜单",1636,48,220,52,host.Shutdown,true);
            ActionButton(tools,"自由视角开关",16,117,210,52,()=>FreeLook=!FreeLook);
            Label(tools,"目镜偏振",251,117,128,52,22,Violet);
            var rail=Box(tools,"偏振角",382,126,334,34,Card);
            slider=rail.gameObject.AddComponent<Slider>(); slider.minValue=0;slider.maxValue=180;
            var handle=Box(rail,"目镜刻度",0,0,18,34,Violet);
            slider.handleRect=handle; slider.targetGraphic=handle.GetComponent<Image>();
            handle.pivot=new Vector2(.5f,.5f); handle.sizeDelta=new Vector2(16,0); handle.anchoredPosition=Vector2.zero;
            slider.onValueChanged.AddListener(value=>World.SetEyepiece(value));
            Label(tools,"WASD 移动　右键拖动或方向键转向　[ ] / 滚轮调偏振　C 拍摄　X 展开",752,114,876,60,22,Muted);
            hintButton=ActionButton(tools,"提示",1636,117,220,52,host.CycleHint).GetComponentInChildren<Text>();
            foreach(var label in canvas.GetComponentsInChildren<Text>(true))
            {
                label.resizeTextForBestFit=true; label.resizeTextMinSize=14; label.resizeTextMaxSize=label.fontSize;
            }
        }
        internal bool OverUI(Vector2 p)
        {
            if(RectTransformUtility.RectangleContainsScreenPoint(header,p) || RectTransformUtility.RectangleContainsScreenPoint(tools,p)
                || RectTransformUtility.RectangleContainsScreenPoint(atlas,p)) return true;
            var current=EventSystem.current;
            if(!current) return false;
            if(current!=events) {events=current;pointer=new PointerEventData(events);}
            pointer.Reset();pointer.position=p;hits.Clear();events.RaycastAll(pointer,hits);
            foreach(var hit in hits) if(hit.module is GraphicRaycaster) return true;
            return false;
        }
        internal void StageChanged()
        {
            FreeLook=false; title.text=$"第 {host.CurrentStage} 殿　{World.Layout.Title}";
            RefreshHint();
            for(int i=0;i<levels.Length;i++) levels[i].interactable=i+1!=host.CurrentStage;
        }
        internal void RefreshHint()
        {
            hintButton.text=host.HintStage==2?"关闭提示":host.HintStage==1?"查看幽灵提示":"思路提示（限二星）";
            task.text=host.HintStage==0 ? World.Layout.Task : host.HintStage==1 ? "思路提示　"+World.Layout.Idea :
                "幽灵提示　"+World.Layout.Idea;
        }
        internal void Refresh()
        {
            map.World=World; map.SetVerticesDirty(); slider.SetValueWithoutNotify(World.Eyepiece);
            aim.enabled=!host.TopDownBlueprintView;
            int lit=0; foreach(float value in World.Charge) if(value>=.35f) lit++;
            var progress=host.IsCleared ? $"圣殿已点亮 {host.ClearStars} 星" : "接收器";
            readout.text=$"{progress} {lit}/{World.Charge.Length}　·　目镜 {World.Eyepiece:F0}°　·　方位 {Mathf.DeltaAngle(0,World.Yaw):F1}° / 仰角 {World.Pitch:F1}°　·　三脚架 {World.Tripods.Count}/2　·　棱镜{(World.Holding?"开启":"收起")}　·　快照{(World.Captured?"就绪":"待拍摄")}　·　视界{(World.Linked?"已连接":"未锁定")}　·　自由视角{(FreeLook?"开":"关")}";
        }
    }
}
