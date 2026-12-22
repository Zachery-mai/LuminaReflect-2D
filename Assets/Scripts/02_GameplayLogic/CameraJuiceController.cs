// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>全局镜头微交互：危险核触发时柔和微震屏，按住 Shift 精调时镜头向选中元件轻柔微移聚焦。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(LaserSimulationManager))]
    public sealed class CameraJuiceController : MonoBehaviour
    {
        private LaserSimulationManager simulation;
        private OpticalInputController inputController;
        private readonly InputAdapter keys = new InputAdapter();
        private Vector3 baseCameraPos = new Vector3(0f, 0f, -10f);
        private Vector3 currentFocusOffset;
        private float shakeTimer, shakeStrength;
        private bool capturedBase, wasHazard;
        private Vector3 framingOffset;

        /// <summary>在场景初始镜位上叠加取景偏移，保留拖拽精调、震动与重置共用的基准。</summary>
        public void SetFramingOffset(Vector2 offset)
        {
            var cam = ResolveCamera();
            if (!cam) return;
            if (!capturedBase)
            {
                baseCameraPos = cam.transform.position;
                capturedBase = true;
            }
            framingOffset = offset;
            cam.transform.position = baseCameraPos + framingOffset + currentFocusOffset;
        }

        private void OnEnable()
        {
            simulation = GetComponent<LaserSimulationManager>();
            inputController = GetComponent<OpticalInputController>();
            simulation.LevelRestored += ResetCamera;
            simulation.OnLevelCleared += OnCleared;
        }

        private void OnDisable()
        {
            if (simulation)
            {
                simulation.LevelRestored -= ResetCamera;
                simulation.OnLevelCleared -= OnCleared;
            }
            framingOffset = Vector3.zero;
            ResetCamera();
        }

        private Camera ResolveCamera() => inputController && inputController.WorldCamera ? inputController.WorldCamera : Camera.main;

        private void OnCleared(LevelClearStats stats) => TriggerShake(0.05f, 0.14f);

        public void TriggerShake(float strength, float duration)
        {
            shakeStrength = Mathf.Max(shakeStrength, strength);
            shakeTimer = Mathf.Max(shakeTimer, duration);
        }

        public void ResetCamera()
        {
            shakeTimer = 0f;
            shakeStrength = 0f;
            wasHazard = false;
            currentFocusOffset = Vector3.zero;
            var cam = ResolveCamera();
            if (cam && capturedBase) cam.transform.position = baseCameraPos + framingOffset;
        }

        private void LateUpdate()
        {
            var cam = ResolveCamera();
            if (!cam) return;
            if (!capturedBase)
            {
                baseCameraPos = cam.transform.position;
                capturedBase = true;
            }
            bool hazard = simulation && simulation.AnyHazardTriggered;
            if (hazard && !wasHazard) TriggerShake(0.11f, 0.22f);
            wasHazard = hazard;

            // 按住 Shift 精调选中元件时，相机向目标微移 4% 增强精密操控临场感
            Vector3 desiredFocus = Vector3.zero;
            if (simulation && simulation.Selected != null && keys.ReadFrame().Shift)
            {
                Vector2 p = simulation.Selected.Pose.Position;
                desiredFocus = new Vector3(Mathf.Clamp(p.x * 0.045f, -0.35f, 0.35f),
                    Mathf.Clamp(p.y * 0.045f, -0.22f, 0.22f), 0f);
            }
            currentFocusOffset = Vector3.Lerp(currentFocusOffset, desiredFocus, Mathf.Clamp01(Time.unscaledDeltaTime * 9f));

            Vector3 shakeOffset = Vector3.zero;
            if (shakeTimer > 0f)
            {
                shakeTimer = Mathf.Max(0f, shakeTimer - Time.unscaledDeltaTime);
                float t = Time.unscaledTime * 58f;
                float decay = Mathf.Clamp01(shakeTimer / 0.22f);
                shakeOffset = new Vector3(Mathf.Sin(t) * shakeStrength * decay, Mathf.Cos(t * 1.37f) * shakeStrength * decay, 0f);
            }
            cam.transform.position = baseCameraPos + framingOffset + currentFocusOffset + shakeOffset;
        }
    }
}
