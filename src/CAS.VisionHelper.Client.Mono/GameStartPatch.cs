using System;
using EFT;
using HarmonyLib;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 战局开始的捕获点。
    ///
    /// 【为什么需要它】
    ///   客户端其余逻辑都从 GameWorld 出发，而"怎么拿到 GameWorld"在 IL2CPP 下并不唯一：
    ///   · Comfort.Common.Singleton&lt;GameWorld&gt;.Instance —— 最省事，但泛型单例的静态属性
    ///     在 IL2CPP 侧并非总是解析成功（Oracle 的开发记录里 Singleton&lt;AbstractGame&gt;
    ///     一直返回 null）；
    ///   · Object.FindObjectOfType&lt;GameWorld&gt;() —— 场景扫描，能兜底但代价高、不能每帧调。
    ///   这里挂 GameWorld.OnGameStarted 的 Postfix，战局一开始就直接把实例交给我们，
    ///   是三条路径里最确定的一条。
    ///
    /// ⚠ 只挂"有实际实现"的方法。Oracle 的实测记录指出：IL2CPP 会把 IL 相同的空方法
    ///   （OnDestroy / OnEnable / Awake 这类 Unity 生命周期空实现）折叠到同一个原生入口，
    ///   挂一个等于挂全游戏 —— 曾经导致 OnDestroy 被调用 64 万次。OnGameStarted 是有
    ///   实际逻辑的战局入口方法，不属于这一类。
    /// </summary>
    [HarmonyPatch(typeof(GameWorld), nameof(GameWorld.OnGameStarted))]
    internal static class GameStartPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameWorld __instance)
        {
            try
            {
                GameState.CaptureWorld(__instance);
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.LogSource?.LogWarning("[VisionHelper] 战局捕获补丁异常：" + ex.Message);
            }
        }
    }
}
