// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic.FluidCraft;
using Lumina.OpticsCore;
using Lumina.OpticsCore.FluidCraft;
using UnityEngine;

namespace Lumina.LevelsUI.FluidCraft
{
    /// <summary>三章九关和自由画板。靶标固定在画板坐标中，参考笔迹使用玩家的计价与求解入口。</summary>
    public static class FluidCraftStages
    {
        public static readonly string[] Titles={"自由画板","S形光纤绕障","双色立交光桥","临界急弯分光",
            "双滴聚变调焦","半镀银聚光碗","雨滴彩虹色散","幻景梯度弯光","托槽接珠定焦","省墨综合大考"};
        public static readonly string[] Briefs={
            "拖动光源或绘制墨迹，打开艺术展演可观看预设光路。",
            "用平缓的石英曲线绕过暗核，让蓝光抵达高处。",
            "把红蓝两路分别接入交叉的石英管，在对侧点亮同色靶。",
            "在转角处让一束光漏出点亮开关，管内余光穿门点亮主靶。",
            "在光束中画两颗相邻水滴，将多条光线聚到一个焦点。",
            "先画水滴，再沿背光半圆镀银，让反射光汇到水滴内的红靶。",
            "用融合雨滴折射白光，让三条纯色光线分别抵达同色靶。",
            "在光路上侧画光雾，用连续弯曲的光路避开危险核。",
            "在水珠下方画玻璃托槽，点击重新落珠，观察水滴汇合聚焦。",
            "用光纤引光入露珠，背面镀银后以光雾绕险，节约墨量。"};
        public static readonly string[] Ideas={
            "先用石英笔织一条弯曲光路，再点两滴水和一团光雾，看看三色光怎样分开。",
            "先选石英笔（0.27），水平接住蓝光，缓缓向右上绕开暗核，末端放平以保持全反射。",
            "先选石英笔（0.22），从红光、蓝光各画一条平缓曲线。交叉后放平，各自对准同色靶。",
            "先选石英笔（0.30），水平接光后向左上急转。弯口漏光开门，管内余光点亮主靶。",
            "先选水滴笔（0.68），在光轴上下各点一滴。让水面融合，折射绿光到同一焦点。",
            "先用水滴笔（1.00）在光轴点一滴，再用镀银笔（0.22）描右半圆，把红光反回滴内。",
            "先选水滴笔（0.77），在白光下方左右各点一滴。融合水面的色散会将三色光分开。",
            "先选光雾笔（2.60），在暗核左上方点一团。折射率梯度会把蓝光向上弯过暗核。",
            "先用石英笔（0.18）在珠下画浅碗，再点重新落珠。让两滴水在槽底接触并聚光。",
            "石英笔（0.25）先绕障，水滴笔（1.00）接光。镀银笔（0.22）描右弧，光雾笔（1.40）弯回光。"};
        private static Vector2 P(float x,float y)=>new Vector2(x,y);
        public static FluidWorkbench Create(int stage)
        {
            var b=new FluidWorkbench(stage==0?float.PositiveInfinity:stage==9?29:stage==2?26:16);
            var w=b.World;
            void Source(float x,float y,LaserColor c,int count=1,float width=0)
                =>w.Sources.Add(new CraftSource(P(x,y),Vector2.right,c,count,width));
            void Target(float x,float y,float radius,LaserColor c,float power=.05f,bool key=false)
                =>w.Receivers.Add(new CraftReceiver(P(x,y),radius,c,power,key));
            void Stop(float x,float y,float radius,bool gate=false)=>w.Barriers.Add(new CraftBarrier(P(x,y),radius,gate));
            switch(stage)
            {
                case 0: Source(-6,-1,LaserColor.Red); Source(-6,0,LaserColor.Green); Source(-6,1,LaserColor.Blue); break;
                case 1:
                    Source(-7,-1,LaserColor.Blue); Stop(0,-1,.72f); Target(5,1.4f,.4f,LaserColor.Blue); break;
                case 2:
                    Source(-7,-1.6f,LaserColor.Red); Source(-7,1.6f,LaserColor.Blue);
                    Target(5,1.6f,.4f,LaserColor.Red); Target(5,-1.6f,.4f,LaserColor.Blue); break;
                case 3:
                    Source(-7,0,LaserColor.Green);
                    Target(2,.33f,.14f,LaserColor.Green,.25f,true); Stop(-1.4f,2.45f,.28f,true);
                    Target(-3.6f,2.06f,.34f,LaserColor.Green,.25f); break;
                case 4:
                    Source(-6,0,LaserColor.Green,9,1.15f);
                    Target(2.4f,0,.14f,LaserColor.Green,.71f); break;
                case 5:
                    Source(-6,0,LaserColor.Red,11,1.25f);
                    Target(.50f,0,.12f,LaserColor.Red,.72f); break;
                case 6:
                    Source(-6,.64f,LaserColor.White); w.Water.Disperse=true; w.Water.DispersionScale=12;
                    Target(5,-1.025f,.07f,LaserColor.Red); Target(5,-1.204f,.07f,LaserColor.Green);
                    Target(5,-1.405f,.07f,LaserColor.Blue); break;
                case 7:
                    Source(-6,0,LaserColor.Blue); Stop(.65f,0,.4f); Target(3,3.03f,.28f,LaserColor.Blue); break;
                case 8:
                    b.Gravity=true; b.SeedWater(P(-.84f,1.45f),.52f); b.SeedWater(P(.84f,1.90f),.52f);
                    Source(-6,-.40f,LaserColor.Green,9,.55f); Target(1.50f,-.87f,.15f,LaserColor.Green,.58f); break;
                case 9:
                    Source(-7,-1,LaserColor.Blue); Stop(-2.8f,-1,.45f);
                    Stop(-.8f,2.89f,.26f); Target(-4,2,.23f,LaserColor.Blue); break;
                default: throw new System.ArgumentOutOfRangeException(nameof(stage));
            }
            return b;
        }

        /// <summary>按落笔顺序重放参考控制点，不移动目标、不设置开关或通关标志。</summary>
        public static void Paint(int stage,FluidWorkbench b)
        {
            void Draw(CraftTool tool,float radius,params Vector2[] points)
            {
                if (!b.Draw(tool,points,radius)) throw new System.InvalidOperationException("参考笔迹超出墨量或没有命中界面");
            }
            void Fiber(float radius,params Vector2[] points)=>Draw(CraftTool.Quartz,radius,points);
            void Drop(float x,float y,float r)=>Draw(CraftTool.Water,r,P(x,y));
            void Bowl(float x,float y,float r)
            {
                var arc=new Vector2[17];
                for (int i=0;i<arc.Length;i++)
                {
                    float a=(i/16f-.5f)*Mathf.PI;
                    arc[i]=P(x+r*Mathf.Cos(a),y+r*Mathf.Sin(a));
                }
                Draw(CraftTool.Silver,.22f,arc);
            }
            switch(stage)
            {
                case 0:
                    Fiber(.26f,P(-5,-1),P(-3,-1),P(-1,.65f),P(1,1),P(2.2f,.8f));
                    Drop(3,.45f,.8f); Drop(3.7f,.3f,.55f);
                    Draw(CraftTool.Fog,1.8f,P(-1,1.5f)); break;
                case 1:
                    Fiber(.27f,P(-5,-1),P(-3.8f,-1),P(-2,-.35f),P(.1f,1.15f),P(2,1.4f),P(3.6f,1.4f)); break;
                case 2:
                    for (int sign=-1;sign<=1;sign+=2)
                        Fiber(.22f,P(-5,sign*1.6f),P(-3.8f,sign*1.6f),P(-2,sign*1.15f),
                            P(2,-sign*1.15f),P(3.8f,-sign*1.6f),P(4.5f,-sign*1.6f));
                    break;
                case 3:
                    Fiber(.3f,P(-5,0),P(-2,0),P(0,0),P(.1f,1),P(-.4f,2.6f)); break;
                case 4: Drop(0,-.3f,.68f); Drop(0,.3f,.68f); break;
                case 5: Drop(0,0,1); Bowl(0,0,1); break;
                case 6: Drop(-.32f,0,.77f); Drop(.32f,0,.77f); break;
                case 7: Draw(CraftTool.Fog,2.6f,P(-1,1)); break;
                case 8: Fiber(.18f,P(-1.9f,-.95f),P(-1.15f,-1.25f),P(0,-1.5f),P(1.15f,-1.25f),P(1.9f,-.95f)); break;
                case 9:
                    Fiber(.25f,P(-5.7f,-1),P(-4.9f,-1),P(-3.6f,-.4f),P(-2.5f,.35f),P(-1.5f,.35f));
                    Drop(1.5f,0,1); Bowl(1.5f,0,1); Draw(CraftTool.Fog,1.4f,P(-.5f,1.6f)); break;
            }
        }
    }
}
