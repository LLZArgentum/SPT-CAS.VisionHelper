using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 物品目录：直接读 SPT 服务端数据（客户端本地就有），无需服务端模组。
    ///   · SPT_Runtime/SPT_Data/database/templates/items.json（模板，含 ID / 名称键 / 任务物品标记）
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
        private static readonly Dictionary<string, ItemRecord> ById =
            new Dictionary<string, ItemRecord>(4096, StringComparer.Ordinal);

        internal static bool Loaded => _loaded;

        private static string DataRoot
        {
            get
            {
                string candidates = Path.Combine(CasPaths.GameRoot, "SPT_Runtime", "SPT_Data", "database");
                return candidates;
            }
        }

        /// <summary>懒加载；失败只记录一次日志，返回 false。</summary>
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
                    VisionHelperPlugin.Logger?.LogWarning("[物品库] 找不到 items.json：" + itemsPath);
                    return false;
                }

                var locale = LoadLocale();
                HashSet<string> handbook = LoadHandbookIds();
                ParseItems(itemsPath, locale, handbook);

                _loaded = true;
                VisionHelperPlugin.Logger?.LogInfo("[物品库] 已加载物品 " + Items.Count + " 条");
                return true;
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogError("[物品库] 加载失败：" + ex);
                return false;
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>图鉴条目集合：不在图鉴里的物品基本就是玩家拿不到的技术物品。</summary>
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

                using JsonDocument doc = JsonDocument.Parse(File.ReadAllBytes(path));
                JsonElement itemsElement;
                if (!doc.RootElement.TryGetProperty("Items", out itemsElement)
                    || itemsElement.ValueKind != JsonValueKind.Array)
                {
                    return ids;
                }

                foreach (JsonElement entry in itemsElement.EnumerateArray())
                {
                    JsonElement idElement;
                    if (entry.TryGetProperty("Id", out idElement) && idElement.ValueKind == JsonValueKind.String)
                    {
                        ids.Add(idElement.GetString());
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[物品库] 读取 handbook 失败：" + ex.Message);
            }

            return ids;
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

                byte[] bytes = File.ReadAllBytes(path);
                using JsonDocument doc = JsonDocument.Parse(bytes);
                foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                    {
                        result[prop.Name] = prop.Value.GetString();
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[物品库] 读取本地化失败：" + ex.Message);
            }

            return result;
        }

        private static void ParseItems(string path, Dictionary<string, string> locale, HashSet<string> handbook)
        {
            byte[] bytes = File.ReadAllBytes(path);
            var reader = new Utf8JsonReader(bytes, new JsonReaderOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });

            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                return;
            }

            while (reader.Read())
            {
                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    continue;
                }

                string id = reader.GetString();
                if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
                {
                    reader.Skip();
                    continue;
                }

                string nameKey = null;
                string shortKey = null;
                string templateName = null;
                bool questItem = false;

                while (reader.Read())
                {
                    if (reader.TokenType == JsonTokenType.EndObject)
                    {
                        break;
                    }

                    if (reader.TokenType != JsonTokenType.PropertyName)
                    {
                        continue;
                    }

                    string prop = reader.GetString();
                    reader.Read();

                    switch (prop)
                    {
                        case "_name":
                            if (reader.TokenType == JsonTokenType.String)
                            {
                                templateName = reader.GetString();
                            }

                            break;

                        case "_props":
                            if (reader.TokenType == JsonTokenType.StartObject)
                            {
                                ReadProps(ref reader, ref nameKey, ref shortKey, ref questItem);
                            }

                            break;

                        default:
                            reader.Skip();
                            break;
                    }
                }

                // 任务物品、以及图鉴里不存在的"技术物品"（内衬、破片等不可正常获得）都排除
                if (string.IsNullOrEmpty(id) || questItem || (handbook != null && !handbook.Contains(id)))
                {
                    continue;
                }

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
                    display = templateName ?? id;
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

        private static void ReadProps(ref Utf8JsonReader reader, ref string nameKey, ref string shortKey,
            ref bool questItem)
        {
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    return;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    continue;
                }

                string prop = reader.GetString();
                reader.Read();

                switch (prop)
                {
                    case "Name":
                        if (reader.TokenType == JsonTokenType.String)
                        {
                            nameKey = reader.GetString();
                        }

                        break;

                    case "ShortName":
                        if (reader.TokenType == JsonTokenType.String)
                        {
                            shortKey = reader.GetString();
                        }

                        break;

                    case "QuestItem":
                        questItem = reader.TokenType == JsonTokenType.True;
                        break;

                    default:
                        reader.Skip();
                        break;
                }
            }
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
