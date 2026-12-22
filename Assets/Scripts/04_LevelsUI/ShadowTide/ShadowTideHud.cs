// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections.Generic;
using Lumina.GameplayLogic.ShadowTide;
using Lumina.OpticsCore;
using Lumina.OpticsCore.ShadowTide;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI.ShadowTide
{
    /// <summary>安全画框中的战术控制、遗物分页、世界投影标注与波间选择。</summary>
    internal sealed class ShadowTideHud
    {
        static readonly string[] names={"自旋灯塔转镜","双镜谐振增幅腔","牛顿色散三棱镜","半透散弹分光镜","脉冲蓄能电容塔","红移灼烧滤晶",
            "翠绿相位滤晶","深蓝破障滤晶","量子跃迁虫洞对","凹面聚光火炮镜","星芒八向散射晶簇","护盾光能回充棱柱"};
        static readonly string[] principles={"双面反射","谐振放大","色散","半反半透","光能积分","荧光变频 · 红","荧光变频 · 绿",
            "荧光变频 · 蓝","坐标系变换","曲面连续法线","八向散射","回充导光"};
        static readonly string[] descriptions={"双面镜持续自转，将入射光扫向侧翼。拖动镜面改变扫射中心。",
            "同一光链首次穿过时能量增至 1.75 倍，可在石像鬼前形成高能聚焦。",
            "将复色光展开为红、绿、蓝光扇。用对应原色照射相位幽灵。",
            "反射与透射两支各保留 62% 能量，一束照前线，一束绕向盾后。",
            "吸收射入的光；每三秒释放已积蓄的能量，扩张光环驱雾并产生光压。",
            "输出纯红光。含红光时高效提纯，其余光谱经荧光转换；输出附带灼烧。",
            "输出纯绿光，增强对绿色相位幽灵的显形照射。",
            "输出纯蓝光，穿过引力场时加速微型黑洞过载。",
            "入口与出口双向配对，可分别拖动和旋转。将出口放在盾后并朝向尾核。",
            "曲率中心决定局部法线，反射时能量增至 1.35 倍。",
            "把光分配到八个等角方位，形成多条驱雾走廊。",
            "将光束导向中心。回充光实际抵达母核端口后恢复护盾。"};
        readonly ShadowTideModeHost host;
        readonly RectTransform frame,bar,choicePanel,resultPanel;
        readonly Text wave,shield,stats,pause,resultTitle,resultDetails;
        readonly Text guideCaption,guideTip;
        readonly RectTransform guidePanel;
        readonly Text[] titles=new Text[3],tags=new Text[3],details=new Text[3],notes=new Text[10];
        readonly Button[] chips=new Button[6],cores=new Button[3];
        readonly Text[] captions=new Text[6];
        readonly Button onward,retry;
        readonly GraphicRaycaster raycaster;
        readonly List<RaycastResult> uiHits = new List<RaycastResult>(16);
        PointerEventData pointer;
        EventSystem pointerSystem;
        int page,choiceWave=-1,shownWave=-1,shownCount=-1,shownScore=-1,shownShield=-1,shownSelected=-2;

        internal ShadowTideHud(ShadowTideModeHost owner)
        {
            host=owner; var canvas=CreateCanvas(host.transform,"ShadowTide HUD"); frame=Frame(canvas);
            raycaster=canvas.GetComponent<GraphicRaycaster>();
            var top=GlassPanel(frame,"战术台",16,12,1888,104);
            wave=Label(top,"",22,3,286,49,30,Gold,TextAnchor.MiddleLeft,true);
            shield=Label(top,"",22,50,158,42,23,White);
            Box(top,"护盾槽",176,66,120,10,Line,false);
            bar=Box(top,"护盾电量",176,66,120,10,Cyan,false);
            stats=Label(top,"",320,6,246,88,23,White);
            string[] coreNames={"白光星火核","双束脉冲核","三色棱镜核"};
            for(int i=0;i<3;i++)
            {
                int index=i+1;
                cores[i]=ActionButton(top,coreNames[i],578+i*181,24,168,57,()=>host.SwitchCore(index));
            }
            var pb=ActionButton(top,"战术暂停 [Space]",1140,24,244,57,host.Pause);
            pause=pb.GetComponentInChildren<Text>();
            ActionButton(top,"数学图层 [Tab]",1397,24,224,57,host.ToggleMathOverlay);
            ActionButton(top,"退出返回",1635,24,228,57,host.Exit);

            var bottom=GlassPanel(frame,"光学电路",16,950,1888,118);
            Label(bottom,"左键拖动遗物或母核瞄准环　·　滚轮、Q / E、方向键或右键拖动旋转　·　重选母核恢复巡航",
                20,0,1550,45,22,Muted);
            var guideButton=ActionButton(bottom,"战术幽灵指引",1580,1,290,45,host.ToggleTacticalGuide);
            guideCaption=guideButton.GetComponentInChildren<Text>();
            guidePanel=GlassPanel(frame,"战术建议",16,124,1240,60,blocks:false);
            guideTip=Label(guidePanel,"",18,2,1204,56,21,Cyan);
            ActionButton(bottom,"上一组",16,51,112,54,()=>Page(-1));
            for(int i=0;i<chips.Length;i++)
            {
                int slot=i;
                chips[i]=ActionButton(bottom,"遗物槽 "+(i+1),140+i*224,51,214,54,()=>PickChip(slot));
                captions[i]=chips[i].GetComponentInChildren<Text>();
                captions[i].fontSize=20;
            }
            ActionButton(bottom,"下一组",1486,51,110,54,()=>Page(1));
            ActionButton(bottom,"逆转 15°",1610,51,126,54,()=>host.Rotate(-15));
            ActionButton(bottom,"顺转 15°",1745,51,126,54,()=>host.Rotate(15));

            for(int i=0;i<notes.Length;i++)
            {
                notes[i]=Label(frame,"",0,0,260,36,19,Gold,TextAnchor.MiddleLeft,true,true);
                notes[i].gameObject.SetActive(false);
            }
            choicePanel=GlassPanel(frame,"遗物构筑",146,228,1628,606);
            Label(choicePanel,"波次肃清　·　选择一件光学遗物",38,18,1540,80,38,Gold,TextAnchor.MiddleLeft,true);
            for(int i=0;i<3;i++)
            {
                int slot=i;
                var card=GlassPanel(choicePanel,"构筑卡 "+i,34+i*526,112,508,450,Card,Line);
                tags[i]=Label(card,"",27,23,454,52,22,Cyan);
                titles[i]=Label(card,"",27,83,454,82,32,White,TextAnchor.MiddleLeft,true);
                details[i]=Label(card,"",27,177,454,153,24,Muted,TextAnchor.UpperLeft);
                var choose=ActionButton(card,"选择装配",27,350,454,70,()=>host.SelectRelicChoice(slot),true);
                var trigger=choose.gameObject.AddComponent<EventTrigger>();
                foreach (var type in new[]{EventTriggerType.PointerEnter,EventTriggerType.Select})
                {
                    var entry=new EventTrigger.Entry { eventID=type };
                    entry.callback.AddListener(_=>host.PreviewChoice(slot));
                    trigger.triggers.Add(entry);
                }
            }
            resultPanel=GlassPanel(frame,"守望结算",534,284,852,490);
            resultTitle=Label(resultPanel,"",44,38,764,94,42,Gold,TextAnchor.MiddleCenter,true);
            resultDetails=Label(resultPanel,"",44,146,764,82,28,White,TextAnchor.MiddleCenter);
            onward=ActionButton(resultPanel,"继续无尽守望",118,258,616,68,host.Endless,true);
            retry=ActionButton(resultPanel,"重新部署挑战",118,258,616,68,host.Retry,true);
            ActionButton(resultPanel,"返回主菜单",118,355,616,66,host.Exit);
        }

        internal bool BlocksPointer(Vector2 screen)
        {
            var events=EventSystem.current;
            if(!events) return false;
            if(pointerSystem!=events) { pointerSystem=events; pointer=new PointerEventData(events); }
            pointer.Reset(); pointer.position=screen; uiHits.Clear();
            raycaster.Raycast(pointer,uiHits); return uiHits.Count>0;
        }

        void Page(int direction)
        {
            page=Mathf.Clamp(page+direction,0,(host.Simulation.Field.Relics.Count-1)/chips.Length); Chips();
        }
        void PickChip(int slot) => host.Select(page*chips.Length+slot);

        void Chips()
        {
            var parts=host.Simulation.Field.Relics;
            for(int i=0;i<chips.Length;i++)
            {
                int index=page*chips.Length+i;
                bool valid=index<parts.Count; chips[i].gameObject.SetActive(valid);
                if(!valid) continue;
                var part=parts[index];
                string suffix=part.Partner<0?"":(part.Partner>index?" A":" B");
                captions[i].text=(index==host.Selected?"◇ ":"")+names[(int)part.Kind]+suffix;
                captions[i].color=index==host.Selected?Gold:White;
            }
        }

        internal void Refresh()
        {
            var sim=host.Simulation;
            if(shownWave!=sim.Wave)
            {
                shownWave=sim.Wave; wave.text=sim.Wave<=12?$"第 {sim.Wave} / 12 波":$"无尽守望 · 第 {sim.Wave} 波";
            }
            int hp=Mathf.CeilToInt(host.CoreShield);
            if(shownShield!=hp) { shownShield=hp; shield.text=$"母核护盾 {hp}"; bar.sizeDelta=new Vector2(120*hp/100f,10); }
            if(shownCount!=sim.Field.Anomalies.Count || shownScore!=host.Score)
            {
                shownCount=sim.Field.Anomalies.Count; shownScore=host.Score; stats.text=$"剩余异象　{shownCount}\n晶能得分　{shownScore}";
            }
            pause.text=host.IsTacticalPaused?"恢复战斗 [Space]":"战术暂停 [Space]";
            for(int i=0;i<cores.Length;i++) cores[i].GetComponentInChildren<Text>().color=sim.Archetype==i+1?Cyan:White;
            if(shownSelected!=host.Selected)
            {
                shownSelected=host.Selected; if(shownSelected>=0) page=shownSelected/chips.Length; Chips();
            }
            choicePanel.gameObject.SetActive(sim.Choosing);
            if(sim.Choosing && choiceWave!=sim.Wave)
            {
                choiceWave=sim.Wave;
                for(int i=0;i<3;i++)
                {
                    int kind=(int)sim.Choices[i]; titles[i].text=names[kind]; tags[i].text=principles[kind]; details[i].text=descriptions[kind];
                }
            }
            bool ended=sim.Victory || sim.Defeated; resultPanel.gameObject.SetActive(ended);
            guideCaption.text=host.TacticalGuideVisible?"关闭战术指引":"战术幽灵指引";
            guidePanel.gameObject.SetActive(host.TacticalGuideVisible && !ended);
            if (guidePanel.gameObject.activeSelf)
            {
                var kind=sim.Choosing?sim.Choices[host.DraftPreview]:sim.Field.Relics[Mathf.Max(0,host.Selected)].Kind;
                guideTip.text=names[(int)kind]+"　·　"+(sim.Choosing?"指向装配按钮可预览落点与朝向。":Counter(sim.GuideThreat()));
            }
            if (sim.Choosing)
            {
                // 指引打开时让出核心旁的场地，仍保留三张卡片的鼠标和键盘入口。
                choicePanel.localScale=Vector3.one*(host.TacticalGuideVisible?.65f:1f);
                choicePanel.anchoredPosition=host.TacticalGuideVisible?new Vector2(431,-545):new Vector2(146,-228);
            }
            if(ended)
            {
                resultTitle.text=sim.Victory?"暗影潮汐　·　战役凯旋":"母核护盾耗尽";
                resultDetails.text=$"第 {sim.Wave} 波　　{sim.Stars} 星　　晶能 {host.Score}";
                onward.gameObject.SetActive(sim.Victory); retry.gameObject.SetActive(sim.Defeated);
            }
            Annotate();
        }

        static string Counter(TideAnomaly target)
        {
            if (target==null) return "场上异象已清空。";
            switch (target.Kind)
            {
                case AnomalyKind.GravityDevourer: return "用深蓝破障光束或电容脉冲使引力吞噬者过载。";
                case AnomalyKind.SilverShieldGuard: return "用虫洞或反射从侧后方照射盾卫，绕开正面镜盾。";
                case AnomalyKind.SpectralPhaseGhost:
                    return target.PhaseColor==LaserColor.Red?"用纯红光照射红相幽灵。":
                        target.PhaseColor==LaserColor.Blue?"用纯蓝光照射蓝相幽灵。":"用纯绿光照射绿相幽灵。";
                default: return "用主束持续直照石像鬼，使其石化，再用高能光束击碎。";
            }
        }

        void Annotate()
        {
            int count=0;
            if(host.IsMathOverlayVisible)
            {
                var field=host.Simulation.Field;
                foreach(var s in field.Tracer.Segments)
                {
                    if(s.Surface<0 || count==notes.Length) continue;
                    var optic=field.Surfaces[s.Surface].Kind;
                    float incident=Vector2.Angle(-s.Ray.Direction,s.Normal);
                    string label;
                    switch(optic)
                    {
                        case TideOptic.GravityField: label="RK4 引力偏折"; break;
                        case TideOptic.NewtonDispersionPrism: label="RGB 色散 ±18°"; break;
                        case TideOptic.QuantumWormholePair: label="虫洞坐标变换"; break;
                        case TideOptic.SilverShieldMirror:
                        case TideOptic.ConcaveCannonMirror:
                        case TideOptic.SpinningBeaconMirror:
                        case TideOptic.PetrifiedGargoyleMirror:
                        case TideOptic.HalfSilveredSplitter: label=$"反射　θi = θr = {incident:0}°"; break;
                        default: label=$"N　入射角 {incident:0}°"; break;
                    }
                    var screen=host.View.WorldToScreenPoint(s.End);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(frame,screen,null,out var p);
                    var note=notes[count++]; note.text=label; note.gameObject.SetActive(true);
                    note.rectTransform.anchoredPosition=new Vector2(Mathf.Clamp(p.x+970,0,1660),Mathf.Clamp(p.y-525,-912,-116));
                }
            }
            for(int i=count;i<notes.Length;i++) if(notes[i].gameObject.activeSelf) notes[i].gameObject.SetActive(false);
        }
    }
}
