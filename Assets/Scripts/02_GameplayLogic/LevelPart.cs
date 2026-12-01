// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>在启用/停用时向关卡管理器登记；优先归属父级，其次归属同场景管理器。</summary>
    public abstract class LevelPart : MonoBehaviour
    {
        public LaserSimulationManager Simulation { get; private set; }

        protected virtual void OnEnable()
        {
            var owner = GetComponentInParent<LaserSimulationManager>();
            if (owner && owner.isActiveAndEnabled) Bind(owner);
            else if (!owner)
                foreach (var candidate in FindObjectsByType<LaserSimulationManager>(FindObjectsSortMode.None))
                    if (candidate.isActiveAndEnabled && candidate.gameObject.scene == gameObject.scene)
                    {
                        Bind(candidate);
                        break;
                    }
        }

        protected virtual void OnDisable() => Bind(null);

        internal virtual void Bind(LaserSimulationManager owner)
        {
            if (ReferenceEquals(Simulation, owner)) return;
            var previous = Simulation;
            Simulation = null;
            if (previous)
            {
                previous.Remove(this);
                previous.NotifyRegistration(this,false);
            }
            // 先提交双向登记，再让观察者启停或重新绑定元件。
            if (Simulation || !owner || !owner.isActiveAndEnabled || !isActiveAndEnabled) return;
            owner.Add(this);
            Simulation = owner;
            owner.NotifyRegistration(this,true);
        }

        protected void MarkDirty() { if (Simulation) Simulation.MarkDirty(); }
    }
}
