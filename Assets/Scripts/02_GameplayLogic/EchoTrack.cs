// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>记录一面主镜的角度轨迹。压缩思考时的长停顿，保留每次实际操作的速度与方向。</summary>
    public sealed class EchoTrack
    {
        private const int Capacity=480;
        private readonly float[] times=new float[Capacity], angles=new float[Capacity];
        private int samples,cursor;
        private float elapsed,waiting;
        public float Duration { get; private set; }
        public float Position => Duration>0f ? Mathf.Clamp01(elapsed/Duration) : 0;
        public bool Complete => Duration>0f && elapsed>=Duration;
        public float Angle { get; private set; }

        public void Begin(float angle)
        {
            samples=1;
            cursor=0;
            waiting=elapsed=Duration=times[0]=0;
            Angle=angles[0]=angle;
        }

        public void Record(float angle,float dt)
        {
            waiting=Mathf.Min(.25f,waiting+dt);
            if (Mathf.Abs(Mathf.DeltaAngle(Angle,angle))<.001f) return;
            // 折半重采样保留起点与整段历史，长时间尝试也不产生持续分配。
            if (samples==Capacity)
            {
                for (int i=1;i<Capacity/2;i++)
                {
                    times[i]=times[2*i];
                    angles[i]=angles[2*i];
                }
                samples/=2;
            }
            times[samples]=times[samples-1]+Mathf.Max(.01f,waiting);
            angles[samples++]=Angle=angle;
            waiting=0;
        }

        public void Rewind()
        {
            cursor=0;
            elapsed=0;
            Angle=angles[0];
            Duration=Mathf.Clamp(times[samples-1],.78f,2.75f);
        }

        /// <summary>按记录的相对时刻插值。演完最后一帧后持续守门，玩家可以慢慢思考下一步。</summary>
        public void Play(float dt)
        {
            elapsed=Mathf.Min(Duration,elapsed+dt);
            float t=times[samples-1]*Position;
            while (cursor+1<samples && times[cursor+1]<=t) cursor++;
            Angle=cursor==samples-1 ? angles[cursor] : Mathf.LerpAngle(angles[cursor],angles[cursor+1],
                Mathf.InverseLerp(times[cursor],times[cursor+1],t));
        }
    }
}
