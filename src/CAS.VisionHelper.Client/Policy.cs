using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 生效中的标记策略（全部来自客户端 BepInEx 配置）。
    ///
    /// 这一层只做两件事：
    ///   1. 把"忽略角色"的逗号字符串解析成集合，并只在文本变化时重建；
    ///   2. 配置变化时往日志打一行生效值 —— 排查"我改了怎么没生效"最省时间。
    /// </summary>
    internal static class Policy
    {
        internal const string Source = "客户端配置";

        internal static HashSet<string> IgnoreRoles { get; private set; } =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static bool _loggedFirst;

        // 逐项缓存：避免每帧拼接签名字符串造成 GC
        private static float _lastMax;
        private static bool _lastIgnore;
        private static bool _lastIgnoreQuest;
        private static bool _lastIgnoreLocation;
        private static bool _lastTeammates;
        private static string _lastRoles;

        internal static float MaxDistance =>
            Settings.MaxDistance != null ? Mathf.Max(1f, Settings.MaxDistance.Value) : 400f;

        /// <summary>"无条件显示标记"：开启后跳过敌人的遮挡判定（纯透视）。</summary>
        internal static bool IgnoreOcclusion =>
            Settings.IgnoreOcclusion != null && Settings.IgnoreOcclusion.Value;

        internal static bool RequireLineOfSight => !IgnoreOcclusion;

        /// <summary>任务物品的遮挡开关，与敌人独立。</summary>
        internal static bool IgnoreQuestOcclusion =>
            Settings.QuestIgnoreOcclusion != null && Settings.QuestIgnoreOcclusion.Value;

        internal static bool RequireQuestLineOfSight => !IgnoreQuestOcclusion;

        /// <summary>任务地点的遮挡开关，与敌人/物品独立。</summary>
        internal static bool IgnoreQuestLocationOcclusion =>
            Settings.QuestLocationIgnoreOcclusion != null && Settings.QuestLocationIgnoreOcclusion.Value;

        internal static bool RequireQuestLocationLineOfSight => !IgnoreQuestLocationOcclusion;

        /// <summary>至少有一类还需要做视线判定。</summary>
        internal static bool NeedsLineOfSight =>
            RequireLineOfSight || RequireQuestLineOfSight || RequireQuestLocationLineOfSight;

        internal static bool ShowTeammates =>
            Settings.ShowTeammates != null && Settings.ShowTeammates.Value;

        internal static void Refresh()
        {
            if (!Settings.Bound)
            {
                return;
            }

            string rolesRaw = Settings.IgnoreRoles != null ? Settings.IgnoreRoles.Value : string.Empty;

            float max = MaxDistance;
            bool ignore = IgnoreOcclusion;
            bool ignoreQuest = IgnoreQuestOcclusion;
            bool ignoreLocation = IgnoreQuestLocationOcclusion;
            bool teammates = ShowTeammates;

            if (_loggedFirst
                && max == _lastMax
                && ignore == _lastIgnore
                && ignoreQuest == _lastIgnoreQuest
                && ignoreLocation == _lastIgnoreLocation
                && teammates == _lastTeammates
                && string.Equals(rolesRaw, _lastRoles, StringComparison.Ordinal))
            {
                return;
            }

            _lastMax = max;
            _lastIgnore = ignore;
            _lastIgnoreQuest = ignoreQuest;
            _lastIgnoreLocation = ignoreLocation;
            _lastTeammates = teammates;
            _lastRoles = rolesRaw;
            IgnoreRoles = SplitRoles(rolesRaw);
            _loggedFirst = true;

            VisionHelperPlugin.Logger?.LogInfo(
                $"[策略] 来源={Source} 距离={MaxDistance:0}m 无条件显示(敌人)={IgnoreOcclusion} " +
                $"无条件显示(物品)={IgnoreQuestOcclusion} 无条件显示(地点)={IgnoreQuestLocationOcclusion} " +
                $"队友={ShowTeammates} 忽略角色数={IgnoreRoles.Count}");
        }

        private static HashSet<string> SplitRoles(string raw)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (string.IsNullOrEmpty(raw))
            {
                return set;
            }

            foreach (string part in raw.Split(','))
            {
                string s = part.Trim();
                if (s.Length > 0)
                {
                    set.Add(s);
                }
            }

            return set;
        }
    }
}
