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
        private float designHalfHeight, originalSize;

        // 与 HUD 共用的可玩区域，单位为 1920×1080 参考画布像素，Y 轴向下。
        internal static Rect PlayArea(bool editor) => Rect.MinMaxRect(editor ? 300 : 24, 116, 1476, 964);

        /// <summary>将设计画框中的可用区域换算成世界坐标，用于限制原理视图的标注范围。</summary>
        internal Rect WorldArea(Rect area)
        {
            float units = designHalfHeight / 540f;
            Vector2 lowerLeft = (Vector2)view.transform.position + new Vector2(area.xMin - 960, 540 - area.yMax) * units;
            return new Rect(lowerLeft, area.size * units);
        }

        /// <summary>把世界原点对齐可玩区域中心，兼容 CanvasScaler.Expand 的宽窄屏留边。</summary>
        internal Vector2 FrameBoard(bool editor, CameraJuiceController juice)
        {
            var area = PlayArea(editor);
            // 基础关的设计边界 ±8、±4.5，额外预留微震与旋转手柄空间。
            float pixelsPerUnit = Mathf.Min(area.width / (editor ? 18.8f : 17.1f), area.height / 9.9f);
            designHalfHeight = 540f / pixelsPerUnit;
            if (juice) juice.SetFramingOffset(new Vector2(960 - area.center.x, area.center.y - 540) / pixelsPerUnit);
            Fit();
            return area.size * (.5f / pixelsPerUnit);
        }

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
            originalSize = designHalfHeight = view.orthographicSize;
            Fit();
        }

        // 在世界指针输入采样前更新，窗口尺寸变化时，绘制和拾取仍使用同一投影。
        private void Update() => Fit();

        /// <summary>实验室加载实战光学台时，按设计画幅缩小到可用区域。回到原理实验时恢复原始视野。</summary>
        internal void FrameLab(bool gameplay)
        {
            designHalfHeight = gameplay ? 6.5f : originalSize;
            Fit();
        }

        private void Fit()
        {
            float aspect = view.aspect;
            if (aspect <= 0f) return;
            float wanted = designHalfHeight * Mathf.Max(1f, DesignAspect / aspect);
            if (!Mathf.Approximately(view.orthographicSize, wanted)) view.orthographicSize = wanted;
        }

        private void OnDisable() { if (view) view.orthographicSize = originalSize; }
    }
}
