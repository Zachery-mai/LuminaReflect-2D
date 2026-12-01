// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    public enum GateLogic { Any, All }

    /// <summary>根据开关的 SurfaceId 移动实体门；每一次非零位移都使光路失效。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(OpticalSurfaceBehaviour))]
    public sealed class LaserGate : LevelPart
    {
        public int[] SwitchIds = Array.Empty<int>();
        public GateLogic Logic;
        [Min(0f)] public float Speed = 3f;
        public Vector2 OpenOffset = Vector2.up * 2f;
        public Vector2 ClosedPosition { get; private set; }
        public Vector2 OpenPosition => ClosedPosition + OpenOffset;
        public bool RequestedOpen { get; private set; }
        private Func<int,bool> switchActive;

        private void Awake()
        {
            var surface = GetComponent<OpticalSurfaceBehaviour>();
            surface.SurfaceType = OpticalSurfaceType.Absorber;
            ClosedPosition = transform.position;
        }
        public void ConfigureTravel(Vector2 closed, Vector2 open)
        {
            ClosedPosition = closed;
            OpenOffset = open - closed;
            ResetState();
        }
        internal void Advance(float dt)
        {
            if (switchActive == null) switchActive = IsBoundSwitchActive;
            RequestedOpen = ShouldOpen(SwitchIds,Logic,switchActive);
            Vector2 current = transform.position;
            Vector2 next = NextPosition(current,RequestedOpen ? OpenPosition : ClosedPosition,Speed,dt);
            if (!next.Equals(current)) SetPosition(next);
        }
        private bool IsBoundSwitchActive(int id) => Simulation.IsSwitchActive(id);

        /// <summary>按绑定的开关与 Any/All 策略确定目标门位。</summary>
        public static bool ShouldOpen(int[] ids, GateLogic logic, Func<int,bool> isActive)
        {
            if (ids == null || ids.Length == 0) return false;
            foreach (int id in ids)
            {
                bool active = isActive(id);
                if (logic == GateLogic.Any && active) return true;
                if (logic == GateLogic.All && !active) return false;
            }
            return logic == GateLogic.All;
        }
        /// <summary>按速度和帧长沿门的运动线段趋近目标位置。</summary>
        public static Vector2 NextPosition(Vector2 current, Vector2 target, float speed, float dt) =>
            Vector2.MoveTowards(current,target,Mathf.Max(0f,speed * dt));
        private void SetPosition(Vector2 p)
        {
            transform.position = new Vector3(p.x,p.y,transform.position.z);
            MarkDirty();
        }
        public void ResetState() { RequestedOpen = false; SetPosition(ClosedPosition); }
    }
}
