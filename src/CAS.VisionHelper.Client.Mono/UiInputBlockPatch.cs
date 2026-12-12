using HarmonyLib;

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
}
