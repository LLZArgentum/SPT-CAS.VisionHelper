using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// CAS 视觉辅助 · 客户端入口（BepInEx 5 / Mono 版，SPT 4.1.6）。
    ///
    /// BepInEx 5 下插件本体就是 MonoBehaviour：
    ///   · 配置在 Awake 里绑定（Config 已就绪）；
    ///   · 组件用 gameObject.AddComponent&lt;T&gt;() 直接挂载，无需 IL2CPP 注入；
    ///   · HarmonyX 2.x，PatchAll 用法与之前一致。
    /// </summary>
    [BepInPlugin(Guid, PluginName, PluginVersion)]
    [BepInProcess("EscapeFromTarkov.exe")]
    public class VisionHelperPlugin : BaseUnityPlugin
    {
        public const string Guid = "com.cas.visionhelper";
        public const string PluginName = "CAS 视觉辅助";

        /// <summary>BepInEx 上报的版本号：纯数字（如 0.3.0），用于依赖判断。</summary>
        public const string PluginVersion = "0.3.0";

        /// <summary>
        /// 完整版本（如 0.3.0A+build.2）：写在新配置页面与发布包里。
        /// 运行时从程序集 InformationalVersion 读取，构建号只需改 csproj 一处。
        /// </summary>
        internal static readonly string BuildVersion = ResolveBuildVersion();

        /// <summary>该包面向的客户端版本（编译期确定）。</summary>
        public const string BuildTarget = "0.16.9.40743";

        /// <summary>日志句柄。</summary>
        internal static ManualLogSource LogSource;

        /// <summary>驱动组件。</summary>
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

        private void Awake()
        {
            LogSource = Logger;
            Logger.LogInfo($"{PluginName} v{BuildVersion} 正在加载...");

            try
            {
                Logger.LogInfo($"[环境] 版本={BuildVersion} 构建目标={BuildTarget} 游戏版本={UnityEngine.Application.version} " +
                               $"Unity={UnityEngine.Application.unityVersion} 进程={System.Diagnostics.Process.GetCurrentProcess().ProcessName}");
            }
            catch (Exception ex)
            {
                Logger.LogDebug("读取游戏版本失败：" + ex.Message);
            }

            try
            {
                Settings.Bind(Config);
                Settings.RefreshColors();
                Settings.LogSummary(Logger);
            }
            catch (Exception ex)
            {
                Logger.LogError("配置绑定失败，将使用内置默认值：" + ex);
            }

            try
            {
                ItemCatalog.EnsureLoaded();
                QuestData.EnsureLoaded();
            }
            catch (Exception ex)
            {
                Logger.LogWarning("物品库预载失败（任务物品识别可能不可用）：" + ex.Message);
            }

            InstallGameStartPatch();

            try
            {
                Behaviour = gameObject.AddComponent<MarkerBehaviour>();
            }
            catch (Exception ex)
            {
                Logger.LogError("驱动组件挂载失败，功能不可用：" + ex);
                return;
            }

            if (Behaviour == null)
            {
                Logger.LogError("驱动组件挂载返回 null，功能不可用。");
                return;
            }

            try
            {
                UiBehaviour = gameObject.AddComponent<VisionHelperUiBehaviour>();
            }
            catch (Exception ex)
            {
                Logger.LogError("配置界面组件挂载失败（界面不可用）：" + ex);
            }

            Settings.Bound = true;
            Logger.LogInfo($"{PluginName} v{BuildVersion} 已加载：标记与配置界面就绪（构建时间 {BuildInfo.BuildTime}）");
            Logger.LogInfo("作者：CansolAqr_　默认热键 F9 打开配置界面；标记开关可在界面里调整。");
        }

        private void InstallGameStartPatch()
        {
            try
            {
                var harmony = new Harmony(Guid);
                harmony.PatchAll(typeof(GameStartPatch));
                harmony.PatchAll(typeof(UiInputBlockUpdatePatch));
                harmony.PatchAll(typeof(UiInputBlockFixedPatch));
                Logger.LogInfo("战局入口补丁已安装：GameWorld.OnGameStarted");
            }
            catch (Exception ex)
            {
                Logger.LogWarning("战局入口补丁安装失败（改用单例/场景查找兜底）：" + ex.Message);
            }
        }
    }
}
