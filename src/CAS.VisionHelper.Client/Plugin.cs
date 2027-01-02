using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// CAS 视觉辅助 · 客户端入口。
    ///
    /// 【BepInEx 6 (IL2CPP) 的三个硬性约束，改动前务必先读】
    ///   1. BasePlugin **不是 MonoBehaviour** —— 没有 Update/OnGUI。要拿引擎回调，
    ///      必须把托管类型注入 IL2CPP 域再挂到 GameObject 上（见 Load 末尾）。
    ///   2. 面向 .NET 10：本机 BepInEx 是 6.0.0-be.9 + BepInXDX，宿主运行时
    ///      .NET 10.0.12（日志首行可查）。TFM 必须是 net10.0，net6.0 的插件在本机
    ///      会因 System.Private.CoreLib 版本不匹配而加载失败。
    ///   3. 所有 ConfigEntry 都在 Load() 里绑定，不能放到组件的 Awake ——
    ///      AddComponent 内部会**同步**触发 Awake，早于 Load 返回。
    /// </summary>
    [BepInPlugin(Guid, PluginName, PluginVersion)]
    [BepInProcess("EscapeFromTarkov.exe")]
    public class VisionHelperPlugin : BasePlugin
    {
        public const string Guid = "com.cas.visionhelper";
        public const string PluginName = "CAS 视觉辅助";

        /// <summary>
        /// BepInEx 上报的版本号：四段版本号（如 0.4.2.0），用于依赖判断。
        /// 完整版本见 <see cref="BuildVersion"/>。
        /// </summary>
        public const string PluginVersion = "0.4.5.3";

        /// <summary>
        /// 完整版本（如 0.4.2.0）：写在新配置页面与发布包里。
        /// 运行时从程序集 InformationalVersion 读取，版本号只需改 csproj 一处。
        /// </summary>
        internal static readonly string BuildVersion = ResolveBuildVersion();

#if TARGET_47965
        /// <summary>该包面向的客户端版本（编译期确定）。</summary>
        public const string BuildTarget = "1.2.0.0.47965";
#else
        /// <summary>该包面向的客户端版本（编译期确定）。</summary>
        public const string BuildTarget = "1.3.5.1.48982";
#endif

        /// <summary>
        /// 日志句柄。静态持有是因为 Update/OnGUI 在另一个类里，而 BepInEx 的 Log
        /// 只挂在插件实例上。
        /// </summary>
        internal static ManualLogSource Logger;

        /// <summary>
        /// 驱动组件。静态强引用是刻意的：Il2CppInterop 文档警告注入实例由 IL2CPP 侧
        /// 管理，托管侧引用丢失后包装器可能失效，表现为 Update/OnGUI 静默停止。
        /// </summary>
        internal static MarkerBehaviour Behaviour;

        /// <summary>新配置界面的宿主组件。</summary>
        internal static VisionHelperUiBehaviour UiBehaviour;

        private static string ResolveBuildVersion()
        {
            try
            {
                var attribute = (System.Reflection.AssemblyInformationalVersionAttribute)
                    Attribute.GetCustomAttribute(
                        typeof(VisionHelperPlugin).Assembly,
                        typeof(System.Reflection.AssemblyInformationalVersionAttribute));

                if (attribute != null && !string.IsNullOrWhiteSpace(attribute.InformationalVersion))
                {
                    return attribute.InformationalVersion.Trim();
                }
            }
            catch
            {
                // 退回纯数字版本
            }

            return PluginVersion;
        }

        public override void Load()
        {
            Logger = Log;
            Log.LogInfo($"{PluginName} v{BuildVersion} 正在加载...");

            // 记录游戏版本：换客户端后可据此确认模组跑在哪个版本上
            try
            {
                Log.LogInfo($"[环境] 版本={BuildVersion} 构建目标={BuildTarget} 游戏版本={UnityEngine.Application.version} " +
                            $"Unity={UnityEngine.Application.unityVersion} 进程={System.Diagnostics.Process.GetCurrentProcess().ProcessName}");
            }
            catch (Exception ex)
            {
                Log.LogDebug("读取游戏版本失败：" + ex.Message);
            }

            try
            {
                Settings.Bind(Config);
                Settings.RefreshColors();
                Settings.LogSummary(Log);
            }
            catch (Exception ex)
            {
                // 配置层失败不阻止绘制：全部走内置默认值
                Log.LogError("配置绑定失败，将使用内置默认值：" + ex);
            }

            // 显式注入（BepInEx 的 AddComponent 内部会先查 IsTypeRegisteredInIl2Cpp 再注册，
            // 因此这里提前注册不会造成重复注册；提前做的目的是让日志能确认注入这一步的结果）。
            try
            {
                ClassInjector.RegisterTypeInIl2Cpp<MarkerBehaviour>();
                Log.LogDebug("MarkerBehaviour 已注入 IL2CPP 域");
            }
            catch (Exception ex)
            {
                Log.LogDebug("RegisterTypeInIl2Cpp 跳过（通常表示已注册）：" + ex.Message);
            }

            try
            {
                ClassInjector.RegisterTypeInIl2Cpp<VisionHelperUiBehaviour>();
                Log.LogDebug("VisionHelperUiBehaviour 已注入 IL2CPP 域");
            }
            catch (Exception ex)
            {
                Log.LogDebug("UI 组件注入跳过（通常表示已注册）：" + ex.Message);
            }

            InstallGameStartPatch();

            try
            {
                Behaviour = AddComponent<MarkerBehaviour>();
            }
            catch (Exception ex)
            {
                // 挂载失败 = Update/OnGUI 全部不可用，必须显式暴露
                Log.LogError("驱动组件挂载失败，功能不可用：" + ex);
                return;
            }

            if (Behaviour == null)
            {
                Log.LogError("驱动组件挂载返回 null，功能不可用。");
                return;
            }

            try
            {
                UiBehaviour = AddComponent<VisionHelperUiBehaviour>();
            }
            catch (Exception ex)
            {
                Log.LogError("配置界面组件挂载失败（界面不可用）：" + ex);
            }

            Settings.Bound = true;
            Log.LogInfo($"{PluginName} v{BuildVersion} 已加载：标记与配置界面就绪（构建时间 {BuildInfo.BuildTime}，BepInEx 版本 {PluginVersion}）");
            Log.LogInfo("作者：CansolAqr_　默认热键 F9 打开配置界面；标记开关可在界面里调整。");
        }

        /// <summary>
        /// 挂 GameWorld.OnGameStarted 的 Postfix，作为拿 GameWorld 的第一路径。
        /// 失败不致命：GameState 里还有 Singleton / FindObjectOfType 两级兜底。
        /// </summary>
        private void InstallGameStartPatch()
        {
            try
            {
                var harmony = new Harmony(Guid);
                harmony.PatchAll(typeof(GameStartPatch));
                harmony.PatchAll(typeof(UiInputBlockUpdatePatch));
                harmony.PatchAll(typeof(UiInputBlockFixedPatch));
                try
                {
                    // 非战局场景（主菜单等）点击穿透拦截：配置界面打开时跳过 uGUI 输入派发
                    var pointerTarget = AccessTools.Method(
                        typeof(UnityEngine.EventSystems.StandaloneInputModule), "Process");
                    if (pointerTarget != null)
                    {
                        harmony.Patch(pointerTarget,
                            prefix: new HarmonyMethod(typeof(UiInputBlockPointerPatch), "Prefix"));
                    }
                    else
                    {
                        Log.LogWarning("未找到 StandaloneInputModule.Process，主菜单点击可能穿透到游戏 UI");
                    }
                }
                catch (System.Exception patchEx)
                {
                    Log.LogWarning("uGUI 点击穿透拦截安装失败（主菜单点击可能穿透到游戏 UI）：" + patchEx.Message);
                }

                Log.LogInfo("战局入口补丁已安装：GameWorld.OnGameStarted；界面输入拦截已安装（InputManager + StandaloneInputModule）");
            }
            catch (Exception ex)
            {
                Log.LogWarning("战局入口补丁安装失败（改用单例/场景查找兜底）：" + ex.Message);
            }
        }
    }
}
