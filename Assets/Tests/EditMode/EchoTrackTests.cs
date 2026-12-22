// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using Lumina.GameplayLogic;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    /// <summary>检查真实操作的时间插值、反向回拨、跨周角、重复播放与长局重采样。</summary>
    public sealed class EchoTrackTests
    {
        [Test]
        public void EchoTrackCrossesZeroAndReplaysTheReversal()
        {
            var tape=new EchoTrack();
            tape.Begin(350);
            tape.Record(10,.2f);
            tape.Record(345,.2f);
            tape.Rewind();
            tape.Play(tape.Duration*.25f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0,tape.Angle)),.001f);
            tape.Play(tape.Duration*.25f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(10,tape.Angle)),.001f);
            tape.Play(1);
            Assert.IsTrue(tape.Complete);
            Assert.AreEqual(345,tape.Angle);
            tape.Rewind();
            Assert.IsFalse(tape.Complete);
            Assert.AreEqual(350,tape.Angle);
        }

        [Test]
        public void EchoTrackResamplesLongSessionsAndHoldsTheLastFrame()
        {
            var tape=new EchoTrack();
            tape.Begin(75);
            for (int i=0;i<2400;i++) tape.Record(i%2==0 ? 55 : 100,.05f);
            tape.Record(45,.01f);
            tape.Rewind();
            Assert.AreEqual(75,tape.Angle);
            Assert.LessOrEqual(tape.Duration,2.75f);
            tape.Play(3);
            tape.Play(60);
            Assert.AreEqual(45,tape.Angle);
            Assert.IsTrue(tape.Complete);
            tape.Begin(120);
            tape.Rewind();
            tape.Play(1);
            Assert.AreEqual(120,tape.Angle);
            Assert.IsTrue(tape.Complete);
        }
    }
}
