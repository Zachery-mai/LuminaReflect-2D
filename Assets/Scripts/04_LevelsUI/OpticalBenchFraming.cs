// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>以场景的 16:9 正交视野为基准，窄屏扩展上下边界，宽屏扩展左右边界。</summary>
    [DefaultExecutionOrder(-100), DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class OpticalBenchFraming : MonoBehaviour
    {
        private const float DesignAspect = 16f / 9f;
        private Camera view;
        private float designHalfHeight;

        internal static void Attach(OpticalInputController input)
        {
            var cam = input.WorldCamera ? input.WorldCamera : Camera.main;
            if (cam && cam.orthographic && cam.gameObject.scene == input.gameObject.scene &&
                !cam.TryGetComponent<OpticalBenchFraming>(out _))
                cam.gameObject.AddComponent<OpticalBenchFraming>();
        }

        private void OnEnable()
        {
            view = GetComponent<Camera>();
            designHalfHeight = view.orthographicSize;
            Fit();
        }

        // 在世界指针输入采样前更新，窗口尺寸变化时，绘制和拾取仍使用同一投影。
        private void Update() => Fit();

        private void Fit()
        {
            float aspect = view.aspect;
            if (aspect <= 0f) return;
            float wanted = designHalfHeight * Mathf.Max(1f, DesignAspect / aspect);
            if (!Mathf.Approximately(view.orthographicSize, wanted)) view.orthographicSize = wanted;
        }

        private void OnDisable() { if (view) view.orthographicSize = designHalfHeight; }
    }
}
