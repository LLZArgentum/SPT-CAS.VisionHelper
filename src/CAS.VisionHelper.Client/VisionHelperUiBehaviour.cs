using System;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 新配置界面的宿主组件：处理热键与 OnGUI 绘制。
    /// 单独一个组件，避免和标记绘制的开关/异常互相影响。
    /// </summary>
    public class VisionHelperUiBehaviour : MonoBehaviour
    {
        /// <summary>Il2CppInterop 注入类型必须提供 (IntPtr) 构造函数。</summary>
        public VisionHelperUiBehaviour(IntPtr ptr) : base(ptr) { }

        // 绑定过热键后，等按键松开再重新接受开关键，避免"设置完仍按着"把界面关掉
        private static float _lastBindAt = -1f;
        private static bool _waitRelease;

        private void Update()
        {
            try
            {
                if (!Settings.Bound || Settings.UiHotkey == null)
                {
                    return;
                }

                VisionHelperUi.Prewarm();

                if (EnemyPageConfig.LastBindAt > _lastBindAt)
                {
                    _lastBindAt = EnemyPageConfig.LastBindAt;
                    _waitRelease = true;
                }

                // 录制过程中不响应（否则按到"当前开关键"会直接关窗）
                if (VisionHelperUi.IsCapturingKey)
                {
                    return;
                }

                if (_waitRelease)
                {
                    if (!Input.GetKey(Settings.UiHotkey.Value))
                    {
                        _waitRelease = false;
                    }

                    return;
                }

                if (Input.GetKeyDown(Settings.UiHotkey.Value))
                {
                    VisionHelperUi.Toggle();
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogError("[界面] 热键处理异常：" + ex);
            }
        }

        private void OnGUI()
        {
            VisionHelperUi.Draw();
        }
    }
}
