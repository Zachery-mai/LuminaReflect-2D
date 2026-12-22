// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>星雷用四向准星，记忆星点用星芒，追击目标用缩短的金色弧线，形状也能提示当前状态。</summary>
    internal sealed partial class AstralGraphic
    {
        private bool illuminated;
        private int armor;
        private float fraction;

        internal void Signal(Color tint,bool enabledSignal,int layer,float timeLeft)
        {
            if (color==tint && illuminated==enabledSignal && armor==layer && Mathf.Approximately(timeLeft,fraction)) return;
            color=tint;
            illuminated=enabledSignal;
            armor=layer;
            fraction=timeLeft;
            SetVerticesDirty();
        }

        private void DrawSupportPad()
        {
            Vector2 center=V(43,43);
            TrailGlow(center,42,Alpha(Ink,.97f));
            OrbitArc(center,27,Alpha(color,.7f),2);
            if (!illuminated) return;
            TrailGlow(center,49,Alpha(color,.76f));
            OrbitArc(center,27,color,4);
            if (armor==2)
            {
                OrbitArc(center,36,Alpha(Gold,.28f),4);
                OrbitArc(center,36,Gold,5,-90,360*fraction,36);
            }
            else for(int i=0;i<4;i++)
            {
                var d=Polar(i*90);
                if (armor==0)
                {
                    LineTo(center+d*21,center+d*42,4,White);
                    OrbitArc(center,36,Crimson,4,i*90+16,58,10);
                }
                else TrailSpark(center+d*32,14,Ice);
            }
        }
    }
}
