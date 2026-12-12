using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 任务物品数据（服务端文件直读，避免依赖 0.16.9 运行时任务 API）：
    ///   · SPT_Runtime/user/profiles/*.json               → 当前档案的任务状态
    ///   · SPT_Runtime/SPT_Data/database/templates/quests.json → 任务物品条件
    ///
    /// 产出三组模板 ID：
    ///   AllTargets  进行中任务要求的所有物品
    ///   FirTargets  其中"要求战局中找到"的物品
    ///   KappaTargets 收藏家（3x4 安全箱）任务要求的物品
    /// </summary>
    internal static class QuestData
    {
        private const string CollectorQuestId = "5c51aac186f77432ea65c552";

        // EQuestStatus：Started=2, AvailableForFinish=3, Success=4
        private const int StatusStarted = 2;
        private const int StatusAvailableForFinish = 3;
        private const int StatusSuccess = 4;

        private static bool _loaded;
        private static bool _loading;

        internal static readonly HashSet<string> AllTargets = new HashSet<string>(StringComparer.Ordinal);
        internal static readonly HashSet<string> FirTargets = new HashSet<string>(StringComparer.Ordinal);
        internal static readonly HashSet<string> KappaTargets = new HashSet<string>(StringComparer.Ordinal);

        internal static int StartedCount;
        internal static int CompletedCollector;

        private static string DataRoot => Path.Combine(CasPaths.GameRoot, "SPT_Runtime");

        internal static bool EnsureLoaded()
        {
            if (_loaded)
            {
                return true;
            }

            if (_loading)
            {
                return false;
            }

            _loading = true;

            try
            {
                AllTargets.Clear();
                FirTargets.Clear();
                KappaTargets.Clear();

                Dictionary<string, int> statuses = LoadQuestStatuses();
                StartedCount = statuses.Count(pair =>
                    pair.Value == StatusStarted || pair.Value == StatusAvailableForFinish);

                CompletedCollector = statuses.TryGetValue(CollectorQuestId, out int collectorStatus)
                                     && collectorStatus == StatusSuccess
                    ? 1
                    : 0;

                LoadQuestConditions(statuses);

                if (CompletedCollector == 1)
                {
                    KappaTargets.Clear();
                }

                _loaded = true;
                VisionHelperPlugin.LogSource?.LogInfo(
                    "[标记] 任务数据：进行中=" + StartedCount
                    + " 目标物品=" + AllTargets.Count
                    + " FIR=" + FirTargets.Count
                    + " 收藏家=" + KappaTargets.Count
                    + (CompletedCollector == 1 ? "（已完成）" : ""));
                return true;
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.LogSource?.LogWarning("[标记] 读取任务数据失败：" + ex.Message);
                return false;
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>换局/换档案时可强制重读。</summary>
        internal static void Reset()
        {
            _loaded = false;
        }

        private static Dictionary<string, int> LoadQuestStatuses()
        {
            var result = new Dictionary<string, int>(StringComparer.Ordinal);

            string dir = Path.Combine(DataRoot, "user", "profiles");
            if (!Directory.Exists(dir))
            {
                return result;
            }

            string newest = Directory.GetFiles(dir, "*.json")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();

            if (string.IsNullOrEmpty(newest))
            {
                return result;
            }

            JObject profile = JObject.Parse(File.ReadAllText(newest));
            var quests = profile["characters"]?["pmc"]?["Quests"] as JArray;
            if (quests == null)
            {
                return result;
            }

            foreach (JToken quest in quests)
            {
                string qid = quest.Value<string>("qid");
                int? status = quest.Value<int?>("status");
                if (!string.IsNullOrEmpty(qid) && status.HasValue)
                {
                    result[qid] = status.Value;
                }
            }

            return result;
        }

        private static void LoadQuestConditions(Dictionary<string, int> statuses)
        {
            string path = Path.Combine(DataRoot, "SPT_Data", "database", "templates", "quests.json");
            if (!File.Exists(path))
            {
                return;
            }

            JObject database = JObject.Parse(File.ReadAllText(path));

            foreach (KeyValuePair<string, int> pair in statuses)
            {
                bool started = pair.Value == StatusStarted || pair.Value == StatusAvailableForFinish;
                bool collector = pair.Key == CollectorQuestId;

                if (!started && !collector)
                {
                    continue;
                }

                JObject quest = database[pair.Key] as JObject;
                if (quest == null)
                {
                    continue;
                }

                JObject conditions = quest["conditions"] as JObject;
                if (conditions == null)
                {
                    continue;
                }

                foreach (JProperty statusProp in conditions.Properties())
                {
                    var list = statusProp.Value as JArray;
                    if (list == null)
                    {
                        continue;
                    }

                    foreach (JToken condition in list)
                    {
                        string type = condition.Value<string>("conditionType") ?? string.Empty;
                        if (!IsItemCondition(type))
                        {
                            continue;
                        }

                        bool fir = condition.Value<bool?>("onlyFoundInRaid") == true;
                        JToken target = condition["target"];
                        if (target == null)
                        {
                            continue;
                        }

                        if (target.Type == JTokenType.Array)
                        {
                            foreach (JToken entry in target)
                            {
                                AddTarget(entry.Value<string>(), fir, started, collector);
                            }
                        }
                        else
                        {
                            AddTarget(target.Value<string>(), fir, started, collector);
                        }
                    }
                }
            }

            LoadCollectorTargets(database);
        }

        /// <summary>收藏家任务要求物品（不依赖任务是否已接取；完成后不再标记）。</summary>
        private static void LoadCollectorTargets(JObject database)
        {
            if (database == null)
            {
                return;
            }

            JObject quest = database[CollectorQuestId] as JObject;
            JObject conditions = quest?["conditions"] as JObject;
            if (conditions == null)
            {
                return;
            }

            foreach (JProperty statusProp in conditions.Properties())
            {
                var list = statusProp.Value as JArray;
                if (list == null)
                {
                    continue;
                }

                foreach (JToken condition in list)
                {
                    string type = condition.Value<string>("conditionType") ?? string.Empty;
                    if (!IsItemCondition(type))
                    {
                        continue;
                    }

                    JToken target = condition["target"];
                    if (target == null)
                    {
                        continue;
                    }

                    if (target.Type == JTokenType.Array)
                    {
                        foreach (JToken entry in target)
                        {
                            AddKappa(entry.Value<string>());
                        }
                    }
                    else
                    {
                        AddKappa(target.Value<string>());
                    }
                }
            }
        }

        private static void AddKappa(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                KappaTargets.Add(id);
            }
        }

        private static bool IsItemCondition(string type)
        {
            switch (type)
            {
                case "HandoverItem":
                case "FindItem":
                case "LeaveItemAtLocation":
                case "UseItem":
                case "PlantItem":
                    return true;
                default:
                    return false;
            }
        }

        private static void AddTarget(string id, bool fir, bool started, bool collector)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }

            if (started)
            {
                AllTargets.Add(id);
                if (fir)
                {
                    FirTargets.Add(id);
                }
            }

            if (collector && CompletedCollector == 0)
            {
                KappaTargets.Add(id);
            }
        }
    }
}
