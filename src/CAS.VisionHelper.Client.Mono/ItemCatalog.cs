using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 物品目录（Mono / SPT 4.1.6）：读 SPT 服务端数据，无需服务端模组。
    ///   · SPT_Runtime/SPT_Data/database/templates/items.json
    ///   · SPT_Runtime/SPT_Data/database/templates/handbook.json（用于排除"技术物品"）
    ///   · SPT_Runtime/SPT_Data/database/locales/global/ch.json（中文名称）
    /// 首次使用时流式解析一次，之后常驻内存。
    /// </summary>
    internal static class ItemCatalog
    {
        internal sealed class ItemRecord
        {
            internal string Id;
            internal string Name;
            internal string ShortName;
            internal bool QuestItem;
        }

        private static bool _loaded;
        private static bool _loading;
        private static readonly List<ItemRecord> Items = new List<ItemRecord>(4096);
        /// <summary>所有"任务物品"模板 ID（items.json 里 QuestItem=true）。</summary>
        internal static readonly HashSet<string> QuestItemIds = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>ID → 本地化名称（含任务物品，任务物品不进搜索列表但需要显示名）。</summary>
        internal static readonly Dictionary<string, string> AllNames =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly Dictionary<string, ItemRecord> ById =
            new Dictionary<string, ItemRecord>(4096, StringComparer.Ordinal);

        internal static bool Loaded => _loaded;

        private static string DataRoot =>
            Path.Combine(CasPaths.GameRoot, "SPT_Runtime", "SPT_Data", "database");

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
                string itemsPath = Path.Combine(DataRoot, "templates", "items.json");
                if (!File.Exists(itemsPath))
                {
                    VisionHelperPlugin.LogSource?.LogWarning("[物品库] 找不到 items.json：" + itemsPath);
                    return false;
                }

                var locale = LoadLocale();
                HashSet<string> handbook = LoadHandbookIds();
                ParseItems(itemsPath, locale, handbook);

                _loaded = true;
                VisionHelperPlugin.LogSource?.LogInfo("[物品库] 已加载物品 " + Items.Count + " 条");
                return true;
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.LogSource?.LogError("[物品库] 加载失败：" + ex);
                return false;
            }
            finally
            {
                _loading = false;
            }
        }

        private static Dictionary<string, string> LoadLocale()
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);

            try
            {
                string path = Path.Combine(DataRoot, "locales", "global", "ch.json");
                if (!File.Exists(path))
                {
                    path = Path.Combine(DataRoot, "locales", "global", "en.json");
                }

                if (!File.Exists(path))
                {
                    return result;
                }

                var parsed = JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(path));
                if (parsed != null)
                {
                    foreach (KeyValuePair<string, string> pair in parsed)
                    {
                        result[pair.Key] = pair.Value;
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.LogSource?.LogWarning("[物品库] 读取本地化失败：" + ex.Message);
            }

            return result;
        }

        private static HashSet<string> LoadHandbookIds()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);

            try
            {
                string path = Path.Combine(DataRoot, "templates", "handbook.json");
                if (!File.Exists(path))
                {
                    return ids;
                }

                JObject root = JObject.Parse(File.ReadAllText(path));
                JArray items = root["Items"] as JArray;
                if (items == null)
                {
                    return ids;
                }

                foreach (JToken entry in items)
                {
                    string id = entry.Value<string>("Id");
                    if (!string.IsNullOrEmpty(id))
                    {
                        ids.Add(id);
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.LogSource?.LogWarning("[物品库] 读取 handbook 失败：" + ex.Message);
            }

            return ids;
        }

        private static void ParseItems(string path, Dictionary<string, string> locale, HashSet<string> handbook)
        {
            using (var stream = File.OpenRead(path))
            using (var text = new StreamReader(stream))
            using (var reader = new JsonTextReader(text))
            {
                reader.DateParseHandling = DateParseHandling.None;
                reader.FloatParseHandling = FloatParseHandling.Double;

                while (reader.Read())
                {
                    if (reader.TokenType != JsonToken.PropertyName || reader.Depth != 1)
                    {
                        continue;
                    }

                    string id = reader.Value as string;
                    if (!reader.Read())
                    {
                        break;
                    }

                    if (reader.TokenType != JsonToken.StartObject)
                    {
                        continue;
                    }

                    JObject item = JObject.Load(reader);
                    if (string.IsNullOrEmpty(id))
                    {
                        continue;
                    }

                    JObject props = item["_props"] as JObject;
                    bool questItem = props != null && props.Value<bool?>("QuestItem") == true;

                    string nameKey = props != null ? props.Value<string>("Name") : null;
                    string shortKey = props != null ? props.Value<string>("ShortName") : null;

                    string display = null;
                    if (!string.IsNullOrEmpty(nameKey))
                    {
                        locale.TryGetValue(id + " Name", out display);
                        if (string.IsNullOrEmpty(display))
                        {
                            locale.TryGetValue(nameKey, out display);
                        }
                    }

                    if (string.IsNullOrEmpty(display))
                    {
                        display = nameKey;
                    }

                    if (string.IsNullOrEmpty(display))
                    {
                        display = item.Value<string>("_name") ?? id;
                    }

                    AllNames[id] = display;

                    // 任务物品：记录 ID 供战局标记使用，但不进搜索列表
                    if (questItem)
                    {
                        QuestItemIds.Add(id);
                        continue;
                    }

                    // 图鉴里不存在的"技术物品"（内衬、破片等不可正常获得）排除
                    if (handbook != null && handbook.Count > 0 && !handbook.Contains(id))
                    {
                        continue;
                    }

                    var record = new ItemRecord
                    {
                        Id = id,
                        Name = display,
                        ShortName = shortKey,
                        QuestItem = questItem
                    };

                    Items.Add(record);
                    ById[id] = record;
                }
            }
        }

        internal static string NameOf(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            string name;
            return AllNames.TryGetValue(id, out name) ? name : null;
        }

        internal static ItemRecord GetById(string id)
        {
            if (!EnsureLoaded() || string.IsNullOrEmpty(id))
            {
                return null;
            }

            ItemRecord record;
            return ById.TryGetValue(id, out record) ? record : null;
        }

        /// <summary>scope: 0=综合 1=名称 2=ID。</summary>
        internal static List<ItemRecord> Search(string query, int scope, int limit = 200)
        {
            var results = new List<ItemRecord>(limit);
            if (!EnsureLoaded())
            {
                return results;
            }

            string q = (query ?? string.Empty).Trim();

            for (int i = 0; i < Items.Count; i++)
            {
                ItemRecord item = Items[i];

                bool match;
                if (string.IsNullOrEmpty(q))
                {
                    match = true;
                }
                else if (scope == 1)
                {
                    match = item.Name != null && item.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                }
                else if (scope == 2)
                {
                    match = item.Id.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                }
                else
                {
                    match = (item.Name != null && item.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                            || item.Id.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                }

                if (!match)
                {
                    continue;
                }

                results.Add(item);
                if (results.Count >= limit)
                {
                    break;
                }
            }

            return results;
        }
    }
}
