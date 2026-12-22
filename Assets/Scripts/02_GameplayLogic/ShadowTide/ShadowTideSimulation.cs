// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using UnityEngine;

namespace Lumina.GameplayLogic.ShadowTide
{
    /// <summary>根对象上的战斗时钟；实时运行和测试步进调用同一个战役积分入口。</summary>
    public sealed class ShadowTideSimulation : MonoBehaviour
    {
        const float TickDuration = .02f;
        float remainder;
        public ShadowTideCampaign Campaign { get; private set; }
        public void Initialize(int archetype) { Campaign = new ShadowTideCampaign(archetype); }
        public void ResetClock() { remainder = 0; }

        public void Advance(int steps, float dt)
        {
            if (!(dt > 0) || float.IsInfinity(dt)) return;
            for (int i = 0; i < steps && this && isActiveAndEnabled; i++)
            {
                if (Campaign.Choosing || Campaign.Victory || Campaign.Defeated) break;
                int wave = Campaign.Wave;
                Campaign.Tick(dt);
                // 外部结算回调可同步选卡或退出；这批旧波次的剩余步数不能落到新波次。
                if (wave != Campaign.Wave) break;
            }
        }

        public bool AdvanceFrame(float elapsed)
        {
            remainder += Mathf.Min(elapsed,.2f);
            int ticks = Mathf.FloorToInt(remainder / TickDuration);
            if (ticks == 0) return false;
            remainder -= ticks * TickDuration;
            Advance(ticks,TickDuration);
            return true;
        }
    }
}
