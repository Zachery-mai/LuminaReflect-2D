// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using UnityEngine.Events;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>首页和游戏内共用的课程目录与挑战记录。面板关闭前不会改变光学台。</summary>
    internal static class ModePanels
    {
        private static readonly string[] Goals={
            "选中镜子，向上反射红光","沿轨道移动，筛出目标色","分光开门，避开危险核",
            "选一条路绕过障碍","对准入口，再调整出口","把晶体放在分光镜前",
            "凭记忆布置，发射后观察","按顺序瞄准，逐笔绘制星座","留下分身，再转动主镜"
        };
        private static readonly Motif[] Icons={
            Motif.Angle,Motif.Settings,Motif.Lock,Motif.Chapters,Motif.Orbit,Motif.Lab,
            Motif.Pulse,Motif.Star,Motif.Infinity
        };

        internal static RectTransform Lessons(Canvas canvas,GameFlowManager flow,UnityAction close,int current=0)
        {
            var save=flow.Save;
            var panel=Modal(canvas,"Training lessons",1390,872);
            Label(panel,"新手训练营",60,40,500,70,46,White,TextAnchor.MiddleLeft,true);
            Label(panel,"任选一课开始练习。课程星级独立保存，练习不会改变正式关卡的进度。",63,112,1010,45,22,Muted);
            Tool(panel,"关闭课程","返回",Motif.Close,1188,50,143,58,close,true);
            void Start(int lesson) { close(); flow.OpenTutorial(lesson); }
            for(int i=0;i<TutorialAcademyCatalog.Count;i++)
            {
                int lesson=i+1;
                int stars=save.LessonStars(lesson);
                Color accent=i<3 ? Gold : i<6 ? Cyan : new Color32(206,187,255,255);
                var card=Box(panel,"Lesson"+lesson,60+429*(i%3),188+187*(i/3),411,169,White);
                Clickable(card,()=>Start(lesson));
                Box(card,"Accent",0,6,3,157,accent,false);
                AstralGraphic.Draw(card,"Topic",Icons[i],24,19,32,32,accent);
                string topic=i<3 ? "基础操作" : i<6 ? "光路探索" : i==6 ? "试炼" : "远征";
                Label(card,$"{lesson:00}   /   {topic}",68,12,193,46,19,accent,TextAnchor.MiddleLeft,true);
                Label(card,lesson==current ? "本课" : stars>0 ? LevelSelectUI.StarText(stars) : "可练习",
                    268,13,115,46,20,lesson==current ? Cyan : stars>0 ? Gold : Muted,TextAnchor.MiddleRight,true);
                Label(card,TutorialAcademyCatalog.ShortTitle(TutorialAcademyCatalog.Read(lesson)),26,57,365,56,29,White,TextAnchor.MiddleLeft,true);
                Label(card,Goals[i],27,113,367,42,20,Muted);
            }
            Box(panel,"Rule",60,756,1270,1,Line,false);
            int next=save.NextLesson;
            Label(panel,$"课程进度    {save.LessonsCompleted}  /  {TutorialAcademyCatalog.Count}",62,772,480,68,24,Cyan,TextAnchor.MiddleLeft,true);
            Tool(panel,"LessonContinue",save.LessonsCompleted==TutorialAcademyCatalog.Count ? "从第一课复习" : $"开始第 {next:00} 课",
                Motif.Play,1004,779,326,65,()=>Start(next),false,true);
            return panel;
        }

        /// <summary>数字键盘支持前导零。仅主动换题或确认有效挑战码时，新一轮才会覆盖旧进度。</summary>
        internal static RectTransform Endless(Canvas canvas,GameFlowManager flow,UnityAction close,bool playing=false)
        {
            var save=flow.Save;
            bool active=save.EndlessCode>0;
            int round=save.EndlessStreak;
            var next=EndlessLevelGenerator.Generate(round,save.EndlessCode);
            int turn=round%EndlessLevelGenerator.CycleSize;
            var panel=Modal(canvas,"Endless records",1260,808);
            Label(panel,"无尽挑战",60,40,480,70,46,White,TextAnchor.MiddleLeft,true);
            Label(panel,"每八轮一组，最后一轮综合运用多种机制。多路线题任选一条即可。",62,110,951,44,22,Muted);
            Tool(panel,"关闭挑战","返回",Motif.Close,1060,50,143,58,close,true);
            Box(panel,"Rule",60,172,1140,1,Line,false);
            Box(panel,"Split",704,214,1,456,Line,false);
            AstralGraphic.Draw(panel,"Infinity",Motif.Infinity,63,207,48,48,Gold);
            Label(panel,active ? $"挑战码   {save.EndlessCode:D6}" : "首次挑战",128,200,321,60,28,Gold,TextAnchor.MiddleLeft,true);
            Label(panel,$"最高连胜   {save.BestStreak} 轮",435,206,207,48,21,Muted,TextAnchor.MiddleRight);
            Label(panel,$"第 {round+1} 轮   ·   {next.title}",62,282,615,78,39,White,TextAnchor.MiddleLeft,true);
            for(int i=0;i<EndlessLevelGenerator.CycleSize;i++)
                Box(panel,"Round "+i,64+73*i,380,65,6,i<turn ? Gold : i==turn ? Cyan : Line,false);
            Label(panel,$"已通过 {round} 轮      本次共获得 {save.RunStars} 颗星",63,408,586,52,23,Cyan);
            Label(panel,"每轮通关后自动保存。中途退出可以从本轮起点继续，重玩已通过的题目不会重复计分。",63,474,575,110,21,Muted);
            Tool(panel,"EndlessContinue",playing ? "返回本轮" : active ? "继续挑战" : "开始挑战",Motif.Play,
                61,605,active ? 290 : 576,68,()=>{ close(); if (!playing) flow.OpenEndless(); },false,true);
            if (active) ActionButton(panel,"NextSeed",368,605,269,68,()=>{close();flow.OpenEndless(true);},false,"随机换题重开");
            Label(panel,"输入六位挑战码",765,200,432,59,27,White,TextAnchor.MiddleLeft,true);
            var screen=GlassPanel(panel,"Digits",764,271,438,77,Card,Line);
            var digits=Label(screen,"",3,0,432,77,35,Cyan,TextAnchor.MiddleCenter,true);
            string code="";
            int key=0;
            var start=ActionButton(panel,"ChallengeStart",764,605,438,68,()=>{close();flow.OpenChallengeCode(key);},true,"按挑战码从第 1 轮开始");
            void Refresh()
            {
                digits.text=string.Join("   ",code.PadRight(6,'—').ToCharArray());
                start.interactable=code.Length==6 && int.TryParse(code,out key) && key>0;
                if (code=="000000") digits.text="挑战码不能全为零";
            }
            for(int i=0;i<12;i++)
            {
                int n=i;
                string caption=i==9 ? "清空" : i==11 ? "退格" : i==10 ? "0" : (i+1).ToString();
                ActionButton(panel,"Code"+caption,764+149*(i%3),362+58*(i/3),140,50,()=>{
                    if (n==9) code="";
                    else if (n==11) { if (code.Length>0) code=code.Substring(0,code.Length-1); }
                    else if (code.Length<6) code+=caption;
                    Refresh();
                },false,caption);
            }
            Refresh();
            Box(panel,"Footer",60,710,1140,1,Line,false);
            Label(panel,active ? "换题重开或输入挑战码重新开始，会清空本次连胜和星数。最高连胜会保留。" :
                "你可以把挑战码分享给朋友。相同的挑战码会生成相同的题目和顺序。",61,727,1145,55,21,Gold);
            return panel;
        }
    }
}
