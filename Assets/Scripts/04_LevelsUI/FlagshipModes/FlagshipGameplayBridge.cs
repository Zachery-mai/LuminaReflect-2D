// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using Lumina.LevelsUI.FluidCraft;
using Lumina.LevelsUI.KineticCity;
using Lumina.LevelsUI.Sanctuary3D;
using Lumina.LevelsUI.ShadowTide;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lumina.LevelsUI.FlagshipModes
{
    /// <summary>在 Gameplay 场景交接旗舰宿主、退出回调和经典组件的启用状态。</summary>
    public static class FlagshipGameplayBridge
    {
        private static readonly List<Behaviour> disabledByBridge = new List<Behaviour>();
        private static bool suppressExitCallback;
        private static int session;

        public static bool IsFlagshipMode(PlayModeKind mode) =>
            mode == PlayModeKind.Sanctuary3D || mode == PlayModeKind.FluidCraft ||
            mode == PlayModeKind.KineticCity || mode == PlayModeKind.ShadowTide;

        public static bool HasActiveHost => Sanctuary3DModeHost.ActiveInstance != null || FluidCraftModeHost.ActiveInstance != null ||
            KineticCityModeHost.ActiveInstance != null || ShadowTideModeHost.ActiveInstance != null;

        /// <summary>先由宿主归还场景，再恢复本桥接器额外停用的组件。卸载期间忽略退出请求。</summary>
        public static void ShutdownActiveModes()
        {
            if (suppressExitCallback) return;
            suppressExitCallback = true;
            session++;
            try
            {
                if (Sanctuary3DModeHost.ActiveInstance != null) Sanctuary3DModeHost.ActiveInstance.Shutdown();
                if (FluidCraftModeHost.ActiveInstance != null) FluidCraftModeHost.ActiveInstance.Shutdown();
                if (KineticCityModeHost.ActiveInstance != null) KineticCityModeHost.ActiveInstance.Shutdown();
                if (ShadowTideModeHost.ActiveInstance != null) ShadowTideModeHost.ActiveInstance.Shutdown();
            }
            finally
            {
                foreach (var component in disabledByBridge)
                    if (component) component.enabled = true;
                disabledByBridge.Clear();
                suppressExitCallback = false;
            }
        }

        /// <summary>启动选定宿主并连接其成绩与返回入口。仅在启动完成后补充停用经典组件。</summary>
        public static void ActivateForFlow(GameFlowManager flow)
        {
            ShutdownActiveModes();
            if (!flow || !IsFlagshipMode(flow.ActiveMode)) return;
            int currentSession = session;
            bool exited = false;
            Action onExit = () =>
            {
                if (suppressExitCallback || exited || currentSession != session) return;
                exited = true;
                if (flow && SceneManager.GetActiveScene().name != GameFlowManager.MainMenuScene) flow.OpenMainMenu();
            };
            switch (flow.ActiveMode)
            {
                case PlayModeKind.Sanctuary3D:
                    Sanctuary3DModeHost.Launch(Mathf.Clamp(flow.CurrentSubIndex, 1, Sanctuary3DModeHost.StageCount),
                        onExit, (stage, stars, metric) => flow.Save.RecordSanctuary3D(stage, stars, metric));
                    break;
                case PlayModeKind.FluidCraft:
                    FluidCraftModeHost.Launch(Mathf.Clamp(flow.CurrentSubIndex, 0, FluidCraftModeHost.StageCount),
                        onExit, (stage, stars, metric) => flow.Save.RecordFluidCraft(stage, stars, metric));
                    break;
                case PlayModeKind.KineticCity:
                    KineticCityModeHost.Launch(Mathf.Clamp(flow.CurrentSubIndex, 0, KineticCityModeHost.StageCount),
                        onExit, (stage, stars, metric) => flow.Save.RecordKineticCity(stage, stars, metric));
                    break;
                case PlayModeKind.ShadowTide:
                    ShadowTideModeHost.Launch(Mathf.Clamp(flow.CurrentSubIndex, 1, ShadowTideModeHost.ArchetypeCount),
                        onExit, (wave, stars, score) => flow.Save.RecordShadowTide(wave, stars, score));
                    break;
            }
            if (currentSession != session) return;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                DisableRemaining(root.GetComponentsInChildren<LevelLoader>(true));
                DisableRemaining(root.GetComponentsInChildren<GameplayHUD>(true));
            }
        }

        private static void DisableRemaining(Behaviour[] components)
        {
            foreach (var component in components)
            {
                if (!component.enabled) continue;
                disabledByBridge.Add(component);
                component.enabled = false;
            }
        }
    }
}
