// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Lumina.GameplayLogic.KineticCity;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI.KineticCity
{
    /// <summary>安全画框中的控制台、原理与遥测卡，结算时保持光学实验可见。</summary>
    public sealed class KineticCityHUD : MonoBehaviour
    {
        private KineticCityModeHost host;
        private Text title, clock, status, brief, nodes, selection, result;
        private RectTransform sandbox, clear;
        private Button ignite, next, hint;
        private Text hintCaption;
        private readonly Button[] speeds=new Button[3], nudges=new Button[4];
        private readonly StringBuilder lines=new StringBuilder(350);
        private string notice;

        internal void Build(KineticCityModeHost owner)
        {
            host=owner;
            var canvas=CreateCanvas(transform,"动力机关城 HUD"); canvas.sortingOrder=150;
            var frame=Frame(canvas);
            var top=GlassPanel(frame,"导航",20,16,1880,84);
            Label(top,"动力机关城",18,8,206,66,34,Gold,bold:true);
            title=Label(top,"",232,7,760,68,26,White);
            clock=Label(top,"",995,7,158,68,24,Cyan);
            status=Label(top,"",1150,7,178,68,22,White);
            ActionButton(top,"热力原理图 Tab",1348,14,258,56,host.ToggleMathOverlay);
            ActionButton(top,"返回主菜单",1620,14,238,56,host.ReturnToMenu);
            var stages=GlassPanel(frame,"选关",20,108,1474,70);
            Label(stages,"实验台",18,8,145,52,23,Gold);
            for (int i=0;i<=KineticCityModeHost.StageCount;i++)
            {
                int id=i;
                ActionButton(stages,i==0?"沙盒":i.ToString("00"),168+i*128,9,116,52,()=>host.LoadStage(id));
            }
            var side=GlassPanel(frame,"实验记录",1510,108,390,800);
            Label(side,"本关原理",24,17,342,46,27,Gold,bold:true);
            hint=ActionButton(side,"思路提示",183,14,184,52,host.CycleHint);
            hintCaption=hint.GetComponentInChildren<Text>();
            brief=Label(side,"",24,73,342,162,23,White,TextAnchor.UpperLeft);
            Label(side,"机关遥测",24,239,342,46,27,Gold,bold:true);
            nodes=Label(side,"",24,296,342,366,21,White,TextAnchor.UpperLeft);
            selection=Label(side,"",24,667,342,118,20,Cyan,TextAnchor.UpperLeft);
            var panel=GlassPanel(frame,"运行控制台",20,967,1880,92);
            ignite=ActionButton(panel,"点火运行",16,18,180,56,host.StartSimulation,true);
            ActionButton(panel,"重置机关",208,18,172,56,host.ResetSimulation);
            ActionButton(panel,"重置布镜",392,18,172,56,()=>host.LoadStage(host.CurrentStage));
            Label(panel,"倍速",590,16,68,60,23,Gold);
            float[] rates={.5f,1,2};
            for (int i=0;i<3;i++)
            {
                float rate=rates[i]; speeds[i]=ActionButton(panel,rate.ToString("0.#")+"x",
                    661+i*108,18,98,56,()=>host.Speed=rate);
            }
            Label(panel,"镜面微调",1020,16,162,60,23,Gold);
            float[] angles={-5,-.5f,.5f,5};
            for (int i=0;i<4;i++)
            {
                float a=angles[i]; nudges[i]=ActionButton(panel,a.ToString("+0.#;-0.#")+"°",1190+165*i,18,150,56,
                    ()=>{ if (!host.IsSimulating || host.CurrentStage==0) host.Controls.Nudge(a); });
            }
            sandbox=GlassPanel(frame,"沙盒工位",20,882,1474,72);
            for (int i=0;i<KineticSandbox.Names.Length;i++)
            {
                int kind=i;
                ActionButton(sandbox,KineticSandbox.Names[i],12+180*i,10,168,52,()=>Add(kind));
            }
            ActionButton(sandbox,"清空新增",1272,10,184,52,()=>{
                host.Controls.Select(null); host.World.ClearAdditions(); notice=null; host.Refresh(); });
            clear=GlassPanel(frame,"连锁结算",1510,705,390,203);
            result=Label(clear,"",18,10,354,80,23,Gold,TextAnchor.MiddleCenter,true);
            next=ActionButton(clear,"下一关",16,109,171,58,()=>host.LoadStage(host.CurrentStage+1),true);
            ActionButton(clear,"重播连锁",199,109,174,58,()=>{ host.ResetSimulation();host.StartSimulation(); });
        }

        private void Add(int kind)
        {
            var device=KineticSandbox.Add(host.World,kind);
            notice=device==null?"工位空间不足，请移动现有机关。":null;
            if (device!=null) host.Controls.Select(device);
            host.Refresh();
        }
        internal void StageChanged()
        {
            int id=host.CurrentStage;
            title.text=KineticCityStageCatalog.Sector(id)+"   /   "+KineticCityStageCatalog.Titles[id];
            sandbox.gameObject.SetActive(id==0);
            hint.gameObject.SetActive(id!=0);
            HintChanged();
            notice=null; clear.gameObject.SetActive(false);
        }
        internal void HintChanged()
        {
            hintCaption.text=host.HintStage==0?"思路提示":host.HintStage==1?"幽灵提示":"关闭提示";
            string message=host.HintStage==0?KineticCityStageCatalog.Briefs[host.CurrentStage]:
                KineticCityStageCatalog.Hints[host.CurrentStage];
            brief.text=host.CurrentStage==0?message:message+(host.UsedHint?"（本次最多两星）":"（使用提示最多两星）");
        }
        internal void Refresh()
        {
            var w=host.World;
            clock.text=$"t = {w.Tick*KineticWorld.Dt:F2}s";
            status.text=host.IsCleared?"连锁达成":host.IsSimulating?"机关运转中":"布镜规划中";
            hint.interactable=!host.IsCleared;
            ignite.interactable=!host.IsSimulating;
            for (int i=0;i<speeds.Length;i++) speeds[i].interactable=host.Speed!=(i==0?.5f:i);
            var d=host.Controls.Selected;
            foreach (var b in nudges) b.interactable=d!=null && (host.CurrentStage==0 || !host.IsSimulating);
            selection.text=notice ?? (d==null?"点击镜面选择元件":$"{d.Name}   {d.Angle:F1}°\n拖动金环或 Q / E 转动\nShift 精调 0.5°");
            lines.Clear();
            foreach (var part in w.Devices)
            {
                // 自由沙盒始终显示当前选中件；战役最多九个实时节点。
                if (w.Sandbox && part.Added && part!=d) continue;
                if (part is SailCart c) lines.AppendLine($"帆车   {c.Distance:F2} m   F {c.Load().Force.magnitude:F2}");
                else if (part is GearMill g) lines.AppendLine($"石闸   {g.GateOpenRatio:P0}   ω {g.Omega:F1}");
                else if (part is MeltingIce ice) lines.AppendLine($"余冰   {ice.CurrentMass:P0}   Q {ice.Load().Heat:F2}");
                else if (part is WaterTank t) lines.AppendLine($"水位   {t.LeftVolume:F2} / {t.RightVolume:F2} m");
                else if (part is ThermalMirror hot) lines.AppendLine($"镜温   {hot.Temperature:F1} °C");
                else if (part is FusePrism f) lines.AppendLine(f.Broken?(f.Fall==f.Drop?"棱镜   已入座":"棱镜   下落中"):
                    $"吊索   E {f.Load().Energy:F2} / 1.15");
                else if (part is KineticReceiver r) lines.AppendLine(r.Name+"   "+(r.Lit?"已点亮":$"{r.Charge/r.Hold:P0}"));
            }
            if (host.CurrentStage==3) lines.AppendLine($"A / B   {w.Pulses} 次脉冲");
            nodes.text=lines.ToString();
            clear.gameObject.SetActive(host.IsCleared);
            if (host.IsCleared)
            {
                result.text=$"连锁达成   {w.ClearTick*KineticWorld.Dt:F2} s\n布镜 {host.Controls.Moves} 步";
                next.interactable=host.CurrentStage<KineticCityModeHost.StageCount;
            }
        }
    }
}
