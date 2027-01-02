using HarmonyLib;
using UnityEngine.EventSystems;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 配置界面打开时冻结游戏输入（移动/瞄准/开火全部不响应），避免 IMGUI 界面和战局抢鼠标。
    /// InputManager.Update / FixedUpdate 是游戏每帧采样输入与处理锁指针的地方，前缀跳过即可。
    /// </summary>
    [HarmonyPatch(typeof(EFT.InputSystem.InputManager), "Update")]
    internal static class UiInputBlockUpdatePatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            return !VisionHelperUi.IsOpen;
        }
    }

    [HarmonyPatch(typeof(EFT.InputSystem.InputManager), "FixedUpdate")]
    internal static class UiInputBlockFixedPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            return !VisionHelperUi.IsOpen;
        }
    }

    /// <summary>
    /// 不在战局时（主菜单 / 大厅 / 商人 / 藏身处等），游戏 UI 由 uGUI 的 EventSystem +
    /// StandaloneInputModule 派发鼠标点击；IMGUI 配置界面自身消费事件并不会阻止 uGUI 再收到同一次点击，
    /// 于是点击配置页会“穿透”点到后面的游戏按钮。
    /// 这里在配置界面打开期间直接跳过 StandaloneInputModule.Process（不再派发任何指针 / 提交事件），
    /// 界面关闭后自动恢复；配置界面纯 IMGUI 绘制，不依赖 EventSystem。
    /// </summary>
    [HarmonyPatch(typeof(StandaloneInputModule), "Process")]
    internal static class UiInputBlockPointerPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            return !VisionHelperUi.IsOpen;
        }
    }
}
