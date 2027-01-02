using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 「任务管理」的持久化状态：CAS_Data/VisionHelper/setup/required_quests.json。
    ///   · Disabled：被禁用"任务需求物品"标记的支线任务模板 ID（未列出视为启用）；
    ///   · ContainerEnabled：开启了"标记含目标物品的容器（箱子）"的支线任务模板 ID（默认全部关闭）。
    /// </summary>
    internal sealed class RequiredQuestConfig
    {
        private const string FileName = "required_quests.json";
        private const int CurrentVersion = 2;

        public int Version { get; set; } = CurrentVersion;

        /// <summary>被禁用"任务需求物品"标记的支线任务模板 ID（不区分大小写）。</summary>
        public List<string> Disabled { get; set; } = new List<string>();

        /// <summary>开启了"标记含目标物品的容器"的支线任务模板 ID（不区分大小写，默认关闭）。</summary>
        public List<string> ContainerEnabled { get; set; } = new List<string>();

        private static RequiredQuestConfig _instance;
        private static readonly HashSet<string> DisabledSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> ContainerSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static int _revision;
        private static bool _loggedLoadFailure;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        /// <summary>设置变化计数：任务标记刷新时用它判断是否需要重新计算按任务过滤后的归属。</summary>
        internal static int Revision
        {
            get
            {
                EnsureLoaded();
                return _revision;
            }
        }

        /// <summary>任务（模板 ID）的"任务需求物品"标记当前是否启用。没有 ID 的归属保持启用。</summary>
        internal static bool IsEnabled(string questId)
        {
            if (string.IsNullOrWhiteSpace(questId))
            {
                return true;
            }

            EnsureLoaded();
            return !DisabledSet.Contains(questId.Trim());
        }

        /// <summary>启用 / 禁用某个任务的标记显示；返回是否发生了变化。</summary>
        internal static bool SetEnabled(string questId, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(questId))
            {
                return false;
            }

            EnsureLoaded();
            string id = questId.Trim();
            bool changed = enabled ? DisabledSet.Remove(id) : DisabledSet.Add(id);
            if (!changed)
            {
                return false;
            }

            Persist();
            _revision++;
            return true;
        }

        /// <summary>批量启用 / 禁用（只写一次文件、只递增一次修订号）；返回发生变化的数量。</summary>
        internal static int SetEnabledMany(IEnumerable<string> questIds, bool enabled)
        {
            if (questIds == null)
            {
                return 0;
            }

            EnsureLoaded();
            int changed = 0;
            foreach (string raw in questIds)
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                string id = raw.Trim();
                bool hit = enabled ? DisabledSet.Remove(id) : DisabledSet.Add(id);
                if (hit)
                {
                    changed++;
                }
            }

            if (changed > 0)
            {
                Persist();
                _revision++;
            }

            return changed;
        }

        /// <summary>某个支线任务是否开启了"标记含目标物品的容器"（默认关闭）。</summary>
        internal static bool IsContainerEnabled(string questId)
        {
            if (string.IsNullOrWhiteSpace(questId))
            {
                return false;
            }

            EnsureLoaded();
            return ContainerSet.Contains(questId.Trim());
        }

        /// <summary>开启 / 关闭某个支线任务的"标记含目标物品的容器"；返回是否发生了变化。</summary>
        internal static bool SetContainerEnabled(string questId, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(questId))
            {
                return false;
            }

            EnsureLoaded();
            string id = questId.Trim();
            bool changed = enabled ? ContainerSet.Add(id) : ContainerSet.Remove(id);
            if (!changed)
            {
                return false;
            }

            Persist();
            _revision++;
            return true;
        }

        private static void EnsureLoaded()
        {
            if (_instance != null)
            {
                return;
            }

            string path = CasPaths.SetupFile(FileName);
            RequiredQuestConfig parsed = null;
            bool exists = false;
            try
            {
                exists = File.Exists(path);
                if (exists)
                {
                    parsed = JsonSerializer.Deserialize<RequiredQuestConfig>(File.ReadAllText(path), JsonOptions);
                }
            }
            catch (Exception ex)
            {
                if (!_loggedLoadFailure)
                {
                    _loggedLoadFailure = true;
                    VisionHelperPlugin.Logger?.LogWarning("[配置] 读取 required_quests.json 失败，使用默认值：" + ex.Message);
                }

                parsed = null;
            }

            if (parsed == null)
            {
                parsed = new RequiredQuestConfig();
            }

            if (parsed.Disabled == null)
            {
                parsed.Disabled = new List<string>();
            }

            if (parsed.ContainerEnabled == null)
            {
                parsed.ContainerEnabled = new List<string>();
            }

            // 归一化：去空白、去重、排序
            DisabledSet.Clear();
            var cleanDisabled = new List<string>(parsed.Disabled.Count);
            for (int i = 0; i < parsed.Disabled.Count; i++)
            {
                string raw = parsed.Disabled[i];
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                string id = raw.Trim();
                if (DisabledSet.Add(id))
                {
                    cleanDisabled.Add(id);
                }
            }

            ContainerSet.Clear();
            var cleanContainer = new List<string>(parsed.ContainerEnabled.Count);
            for (int i = 0; i < parsed.ContainerEnabled.Count; i++)
            {
                string raw = parsed.ContainerEnabled[i];
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                string id = raw.Trim();
                if (ContainerSet.Add(id))
                {
                    cleanContainer.Add(id);
                }
            }

            cleanDisabled.Sort(StringComparer.OrdinalIgnoreCase);
            cleanContainer.Sort(StringComparer.OrdinalIgnoreCase);
            bool dirty = !exists || parsed.Version != CurrentVersion
                         || cleanDisabled.Count != parsed.Disabled.Count
                         || cleanContainer.Count != parsed.ContainerEnabled.Count;
            parsed.Version = CurrentVersion;
            parsed.Disabled = cleanDisabled;
            parsed.ContainerEnabled = cleanContainer;
            _instance = parsed;
            _revision++;

            if (dirty)
            {
                Persist();
            }
        }

        private static void Persist()
        {
            if (_instance == null)
            {
                return;
            }

            var disabled = new List<string>(DisabledSet);
            disabled.Sort(StringComparer.OrdinalIgnoreCase);
            _instance.Disabled = disabled;

            var containers = new List<string>(ContainerSet);
            containers.Sort(StringComparer.OrdinalIgnoreCase);
            _instance.ContainerEnabled = containers;

            try
            {
                File.WriteAllText(CasPaths.SetupFile(FileName), JsonSerializer.Serialize(_instance, JsonOptions));
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[配置] 写入 required_quests.json 失败：" + ex.Message);
            }
        }
    }
}
