// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using Lumina.RenderingVFX;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>先在停用的根节点组装光学元件，再整体交换；同帧内旧碰撞器与注册记录立即退出。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(SceneVisualStyler),typeof(OpticalInputController))]
    public sealed class LevelLoader : MonoBehaviour
    {
        public LevelData Current { get; private set; }
        public LaserSimulationManager Simulation => GetComponent<LaserSimulationManager>();
        public SceneVisualStyler Styler => GetComponent<SceneVisualStyler>();
        public event Action<LevelData> LevelLoaded;
        private GameObject layout;
        private GameFlowManager flow;

        private void Start()
        {
            if (gameObject.scene.name!=GameFlowManager.GameplayScene) return;
            OpticalBenchFraming.Attach(GetComponent<OpticalInputController>());
            flow=GameFlowManager.Instance;
            flow.AttachGameplay(this);
            if (Current==null) LoadLevel(flow.CurrentLevel);
        }

        private void OnDestroy()
        {
            if (flow) flow.DetachGameplay(this);
            ReleaseLayout();
        }

        private void ReleaseLayout()
        {
            if (!layout) return;
            var old=layout;
            layout=null;
            if (old.activeInHierarchy) old.SetActive(false);
            Destroy(old);
        }

        public void LoadLevel(int id)
        {
            var data=LevelCatalog.Read(id);
            var next=new GameObject("Level "+id.ToString("00")+" · "+data.title);
            next.SetActive(false);
            next.transform.SetParent(transform,false);
            try { Assemble(next.transform,data); }
            catch { Destroy(next); throw; }

            ReleaseLayout();
            layout=next;
            Current=data;
            layout.SetActive(true);
            Simulation.Rules.ParMoves=data.parMoves;
            ResetLevel();
        }

        public void ResetLevel()
        {
            if (Current==null) return;
            Simulation.ResetAllOpticsToInitial();
            Physics2D.SyncTransforms();
            LevelLoaded?.Invoke(Current);
        }

        /// <summary>复用美术模块的位移加边缘转动距离度量，只显示一个最偏离参考解的元件。</summary>
        public InteractableOptic ShowHint() => Current==null ? null : Styler.ShowHint();

        private static GameObject Element(Transform parent,string name,Vector2 world,float angle)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            go.transform.SetPositionAndRotation(world,Quaternion.Euler(0,0,angle));
            return go;
        }
        private static OpticalSurfaceBehaviour Surface(Transform parent,int id,OpticalSurfaceType type,Vector2 center,
            float angle,Vector2 size,Vector2[] polygon=null,bool interactive=false)
        {
            var go=Element(parent,type+" "+id,center,angle);
            LuminaPhysicsLayers.Assign(go,type,interactive);
            if (polygon!=null && polygon.Length>=3) go.AddComponent<PolygonCollider2D>().points=polygon;
            else go.AddComponent<BoxCollider2D>().size=size;
            var s=go.AddComponent<OpticalSurfaceBehaviour>();
            s.Configure(id,type);
            return s;
        }

        private static void Assemble(Transform root,LevelData data)
        {
            foreach (var e in data.emitters)
            {
                var go=Element(root,"Emitter "+e.id,e.position,0);
                var emitter=go.AddComponent<LaserEmitter>();
                emitter.LocalDirection=e.direction.normalized;
                emitter.Color=LevelCatalog.Named<LaserColor>(e.color);
                emitter.InitialEnergy=e.energy;
            }
            foreach (var o in data.optics)
            {
                var type=LevelCatalog.Named<OpticalSurfaceType>(o.type);
                var s=Surface(root,o.id,type,o.initialPos,o.initialAngleDeg,o.size,o.polygon,o.interactive);
                s.SurfaceColor=LevelCatalog.ColorOf(o.color,LaserColor.White);
                if (type==OpticalSurfaceType.RefractiveBlock) s.RefractiveIndex=o.refractiveIndex>0 ? o.refractiveIndex : 1.5f;
                if (o.interactive)
                    s.gameObject.AddComponent<InteractableOptic>().Configure(o.id,new OpticPose(o.initialPos,o.initialAngleDeg),
                        new OpticPose(o.solutionPos,o.solutionAngleDeg),o.constraints.ToConstraints());
            }
            foreach (var wall in data.obstacles)
                Surface(root,wall.id,OpticalSurfaceType.Absorber,wall.position,wall.angleDeg,wall.size);
            foreach (var item in data.switches)
            {
                var s=Surface(root,item.id,OpticalSurfaceType.OpticalSwitch,item.position,item.angleDeg,item.size);
                s.BlocksLaserOnHit=item.blocksLaser;
                var sw=s.gameObject.AddComponent<OpticalSwitch>();
                sw.RequiredColor=LevelCatalog.ColorOf(item.requiredColor,LaserColor.None);
                sw.Mode=LevelCatalog.Named<SwitchMode>(item.mode);
                sw.ReleaseDelay=item.releaseDelay;
            }
            foreach (var item in data.gates)
            {
                var gate=Surface(root,item.id,OpticalSurfaceType.Absorber,item.position,item.angleDeg,item.size).gameObject.AddComponent<LaserGate>();
                gate.SwitchIds=item.switchIds;
                gate.Logic=LevelCatalog.Named<GateLogic>(item.logic);
                gate.Speed=item.speed>0 ? item.speed : 3f;
                gate.ConfigureTravel(item.position,item.openPosition);
            }
            foreach (var item in data.receivers)
            {
                var s=Surface(root,item.id,OpticalSurfaceType.Receiver,item.position,item.angleDeg,item.size);
                s.BlocksLaserOnHit=item.blocksLaser;
                var r=s.gameObject.AddComponent<TargetReceiver>();
                r.RequiredColor=LevelCatalog.ColorOf(item.requiredColor,LaserColor.None);
                r.ChargeDuration=item.chargeDuration>0 ? item.chargeDuration : .55f;
            }
        }
    }
}
