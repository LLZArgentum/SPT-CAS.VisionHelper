using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 物品 ID 查询工具的只读索引：
    ///   · items.json：只取物品 ID 列表（流式，跳过每个物品对象内部）；
    ///   · ch.json：中文名称与描述（<c>&lt;id&gt; Name</c> / <c>&lt;id&gt; Description</c>）；
    ///   · 多语言：首次需要时按帧逐个加载 locales/global/*.json（ch 除外）的名称。
    ///
    /// 查询顺序固定：先名称（精确 → 包含），后 ID（精确 → 前缀 → 包含），结果按物品 ID 去重。
    /// </summary>
    internal static class ItemQueryCatalog
    {
        // 物品名称配色分类（物品管理器结果行）：
        //   一般物品（白）/ 剧情物品（金：笔记、录音带、Battle Pass 文件、隐藏撤离点物品）/ 任务物品（白 + [任务] 前缀）/ 技术物品（蓝 + [技术] 前缀：图鉴未收录模板）
        internal const byte CategoryGeneral = 0;
        internal const byte CategoryStory = 1;
        internal const byte CategoryQuest = 2;
        internal const byte CategoryTech = 3;

        internal sealed class QueryResult
        {
            internal string Id;
            internal string Name;
            internal string Description;
            internal int Rank;
            internal byte Category;
        }

        private sealed class BaseItem
        {
            internal string Id;
            internal string NameZh;
            internal string Description;
            internal List<string> OtherNames;
            internal bool QuestItem;
            internal byte Category;
        }

        /// <summary>剧情物品（金色）的图鉴根分类：笔记、录音带、[!] Battle Pass 文件、隐藏撤离点物品（文件、磁带等）。</summary>
        private static readonly HashSet<string> StoryRootIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "67a23465e3515dec41059278", // 笔记 Notes
            "65bcab6877b93a04772ae2d8", // 录音带 Audio tapes
            "6a35427afc3f27b15905a876", // [!] Battle Pass 文件
            "6af2facef55bc796530ab157" // 隐藏撤离点物品 [!]
        };

        private const string TaskItemRootId = "5b619f1a86f77450a702a6f3"; // 图鉴「任务物品」根分类
        private const int CategoryCount = 4;

        private static bool _baseLoaded;
        private static bool _baseLoading;
        private static string _baseError;
        private static readonly List<BaseItem> Items = new List<BaseItem>(8192);
        private static readonly Dictionary<string, BaseItem> ById =
            new Dictionary<string, BaseItem>(8192, StringComparer.Ordinal);

        // 多语言文件列表 / 进度
        private static bool _langListReady;
        private static readonly List<string> LangFiles = new List<string>(24);
        private static int _loadedLangCount;
        private static int _lastAdvanceFrame = -1;
        private static bool _allLangsLoaded;

        // 查询任务（多语言按帧加载）
        private static bool _jobActive;
        private static bool _jobMulti;
        private static string _jobQuery = string.Empty;
        private static Dictionary<string, int> _jobNameHits;
        private static Dictionary<string, string> _jobFallbackNames;

        internal static bool JobRunning => _jobActive;
        internal static bool MultiLanguageLoaded => _allLangsLoaded;

        private static readonly List<QueryResult> ResultList = new List<QueryResult>(64);
        private static int _lastTotal;
        private static string _lastQuery = string.Empty;
        private static bool _lastMulti;
        private static string _lastError;

        internal static IReadOnlyList<QueryResult> Results => ResultList;
        internal static int LastTotal => _lastTotal;
        internal static string LastQuery => _lastQuery;
        internal static bool LastMulti => _lastMulti;
        internal static string LastError => _lastError;

        /// <summary>按物品模板 ID 取简体中文显示名（找不到时返回 null）。</summary>
        internal static string GetDisplayName(string id)
        {
            if (string.IsNullOrEmpty(id) || !EnsureBaseLoaded())
            {
                return null;
            }

            BaseItem item;
            if (!ById.TryGetValue(id, out item) || item == null)
            {
                return null;
            }

            return !string.IsNullOrEmpty(item.NameZh) ? item.NameZh : id;
        }

        private const int MaxResults = 200;

        private static string DataRoot =>
            Path.Combine(CasPaths.GameRoot, "SPT_Runtime", "SPT_Data", "database");

        // ------------------------------------------------------------------ 基础索引

        internal static bool EnsureBaseLoaded()
        {
            if (_baseLoaded)
            {
                return true;
            }

            if (_baseLoading)
            {
                return false;
            }

            _baseLoading = true;
            _baseError = null;

            try
            {
                string itemsPath = Path.Combine(DataRoot, "templates", "items.json");
                if (!File.Exists(itemsPath))
                {
                    _baseError = "找不到 SPT 物品数据库（items.json）";
                    VisionHelperPlugin.Logger?.LogWarning("[物品管理器] " + _baseError + "：" + itemsPath);
                    return false;
                }

                ReadItemIds(itemsPath);
                ClassifyItems();
                LoadChineseNamesAndDescriptions();

                _baseLoaded = true;
                VisionHelperPlugin.Logger?.LogInfo("[物品管理器] 已加载物品索引 " + Items.Count + " 条" +
                                                   "（一般 " + _categoryCounts[CategoryGeneral] +
                                                   " / 剧情 " + _categoryCounts[CategoryStory] +
                                                   " / 任务 " + _categoryCounts[CategoryQuest] +
                                                   " / 技术 " + _categoryCounts[CategoryTech] + "）");
                return true;
            }
            catch (Exception ex)
            {
                _baseError = "读取物品数据库失败：" + ex.Message;
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] " + _baseError);
                return false;
            }
            finally
            {
                _baseLoading = false;
            }
        }

        private static void ReadItemIds(string path)
        {
            Items.Clear();
            ById.Clear();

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
                if (!reader.Read())
                {
                    break;
                }

                if (reader.TokenType != JsonTokenType.StartObject)
                {
                    continue;
                }

                // 流式读取物品对象：只关心 _props.QuestItem（专有任务物品标记），其余字段照旧跳过
                bool questItem = false;
                int itemDepth = reader.CurrentDepth;
                while (reader.Read())
                {
                    if (reader.TokenType == JsonTokenType.EndObject && reader.CurrentDepth == itemDepth)
                    {
                        break;
                    }

                    if (reader.TokenType != JsonTokenType.PropertyName)
                    {
                        continue;
                    }

                    string prop = reader.GetString();
                    if (!reader.Read())
                    {
                        break;
                    }

                    if (prop == "_props" && reader.TokenType == JsonTokenType.StartObject)
                    {
                        int propsDepth = reader.CurrentDepth;
                        while (reader.Read())
                        {
                            if (reader.TokenType == JsonTokenType.EndObject && reader.CurrentDepth == propsDepth)
                            {
                                break;
                            }

                            if (reader.TokenType == JsonTokenType.PropertyName && reader.GetString() == "QuestItem")
                            {
                                if (reader.Read() && reader.TokenType == JsonTokenType.True)
                                {
                                    questItem = true;
                                }
                            }
                        }
                    }
                    else if (reader.TokenType == JsonTokenType.StartObject
                             || reader.TokenType == JsonTokenType.StartArray)
                    {
                        int depth = reader.CurrentDepth;
                        while (reader.Read())
                        {
                            if ((reader.TokenType == JsonTokenType.EndObject
                                 || reader.TokenType == JsonTokenType.EndArray)
                                && reader.CurrentDepth == depth)
                            {
                                break;
                            }
                        }
                    }
                }

                if (string.IsNullOrEmpty(id) || ById.ContainsKey(id))
                {
                    continue;
                }

                var item = new BaseItem
                {
                    Id = id, NameZh = null, Description = null, QuestItem = questItem, Category = CategoryGeneral
                };
                Items.Add(item);
                ById[id] = item;
            }
        }

        private static readonly int[] _categoryCounts = new int[CategoryCount];

        /// <summary>
        /// 给每个物品归类（只读 handbook.json，一次性）：
        ///   · 剧情物品：图鉴根分类属于 笔记 / 录音带 / Battle Pass 文件 / 隐藏撤离点物品（文件、磁带、笔记、纸条等）；
        ///   · 任务物品：图鉴根分类为「任务物品」，或 _props.QuestItem = true 的其余物品（旧版任务道具，白色 + [任务] 前缀）；
        ///   · 技术物品：不在 handbook.json Items 中的模板（内衬、破片、容器模板等玩家无法正常获得的物品，蓝色 + [技术] 前缀）；
        ///   · 一般物品：其余图鉴收录物品。
        /// </summary>
        private static void ClassifyItems()
        {
            for (int i = 0; i < CategoryCount; i++)
            {
                _categoryCounts[i] = 0;
            }

            for (int i = 0; i < Items.Count; i++)
            {
                Items[i].Category = Items[i].QuestItem ? CategoryQuest : CategoryGeneral;
            }

            try
            {
                string path = Path.Combine(DataRoot, "templates", "handbook.json");
                if (!File.Exists(path))
                {
                    VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 找不到 handbook.json，技术 / 任务物品分类仅按 QuestItem 标记");
                    CountCategories();
                    return;
                }

                var categoryParent = new Dictionary<string, string>(160, StringComparer.Ordinal);
                var itemParent = new Dictionary<string, string>(6000, StringComparer.Ordinal);
                using (JsonDocument doc = JsonDocument.Parse(File.ReadAllBytes(path)))
                {
                    JsonElement root = doc.RootElement;
                    JsonElement categories;
                    if (root.TryGetProperty("Categories", out categories) && categories.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement c in categories.EnumerateArray())
                        {
                            string cid = ReadJsonString(c, "Id");
                            if (string.IsNullOrEmpty(cid))
                            {
                                continue;
                            }

                            string parent = ReadJsonString(c, "ParentId");
                            categoryParent[cid] = parent ?? string.Empty;
                        }
                    }

                    JsonElement items;
                    if (root.TryGetProperty("Items", out items) && items.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement it in items.EnumerateArray())
                        {
                            string iid = ReadJsonString(it, "Id");
                            if (string.IsNullOrEmpty(iid))
                            {
                                continue;
                            }

                            string parent = ReadJsonString(it, "ParentId");
                            itemParent[iid] = parent ?? string.Empty;
                        }
                    }
                }

                for (int i = 0; i < Items.Count; i++)
                {
                    BaseItem item = Items[i];
                    string parentId;
                    if (!itemParent.TryGetValue(item.Id, out parentId))
                    {
                        // 图鉴未收录 → 技术物品（带专有任务物品标记的除外，归为任务物品）
                        item.Category = item.QuestItem ? CategoryQuest : CategoryTech;
                        continue;
                    }

                    string rootId = parentId;
                    int guard = 0;
                    string next;
                    while (!string.IsNullOrEmpty(rootId) && categoryParent.TryGetValue(rootId, out next)
                           && !string.IsNullOrEmpty(next) && guard++ < 16)
                    {
                        rootId = next;
                    }

                    if (StoryRootIds.Contains(rootId))
                    {
                        item.Category = CategoryStory;
                    }
                    else if (item.QuestItem || rootId == TaskItemRootId)
                    {
                        item.Category = CategoryQuest;
                    }
                    else
                    {
                        item.Category = CategoryGeneral;
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 读取 handbook 分类失败：" + ex.Message);
            }

            CountCategories();
        }

        private static void CountCategories()
        {
            for (int i = 0; i < CategoryCount; i++)
            {
                _categoryCounts[i] = 0;
            }

            for (int i = 0; i < Items.Count; i++)
            {
                byte cat = Items[i].Category;
                if (cat < CategoryCount)
                {
                    _categoryCounts[cat]++;
                }
            }
        }

        private static string ReadJsonString(JsonElement element, string name)
        {
            JsonElement value;
            if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out value)
                && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }

            return null;
        }

        /// <summary>读取 ch.json：填充中文名称（&lt;id&gt; Name）与描述（&lt;id&gt; Description）。</summary>
        private static void LoadChineseNamesAndDescriptions()
        {
            string path = Path.Combine(DataRoot, "locales", "global", "ch.json");
            if (!File.Exists(path))
            {
                return;
            }

            byte[] bytes = File.ReadAllBytes(path);
            using JsonDocument doc = JsonDocument.Parse(bytes);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                string key = prop.Name;
                BaseItem item;
                if (key.EndsWith(" Name", StringComparison.Ordinal))
                {
                    string id = key.Substring(0, key.Length - 5);
                    if (ById.TryGetValue(id, out item))
                    {
                        item.NameZh = prop.Value.GetString();
                    }
                }
                else if (key.EndsWith(" Description", StringComparison.Ordinal))
                {
                    string id = key.Substring(0, key.Length - 12);
                    if (ById.TryGetValue(id, out item))
                    {
                        item.Description = prop.Value.GetString();
                    }
                }
            }
        }

        /// <summary>解析语言文件：只保留 <c>&lt;id&gt; Name</c> 且 id 属于物品库的条目（返回 id → 名称）。</summary>
        private static Dictionary<string, string> LoadLocaleCore(string path)
        {
            var result = new Dictionary<string, string>(8192, StringComparer.Ordinal);
            byte[] bytes = File.ReadAllBytes(path);
            using JsonDocument doc = JsonDocument.Parse(bytes);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
            {
                string key = prop.Name;
                if (!key.EndsWith(" Name", StringComparison.Ordinal) || prop.Value.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                string id = key.Substring(0, key.Length - 5);
                if (ById.ContainsKey(id))
                {
                    result[id] = prop.Value.GetString();
                }
            }

            return result;
        }

        private static void EnsureLangList()
        {
            if (_langListReady)
            {
                return;
            }

            _langListReady = true;
            LangFiles.Clear();

            try
            {
                string dir = Path.Combine(DataRoot, "locales", "global");
                if (!Directory.Exists(dir))
                {
                    return;
                }

                string[] files = Directory.GetFiles(dir, "*.json");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Length; i++)
                {
                    string name = Path.GetFileName(files[i]);
                    if (string.Equals(name, "ch.json", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    LangFiles.Add(files[i]);
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 枚举语言文件失败：" + ex.Message);
            }
        }

        // ------------------------------------------------------------------ 查询入口

        internal static void ResetQueryState()
        {
            _jobActive = false;
            _jobNameHits = null;
            _jobFallbackNames = null;
            _lastError = null;
        }

        internal static void ClearResults()
        {
            ResultList.Clear();
            _lastTotal = 0;
            _lastQuery = string.Empty;
            _lastError = null;
        }

        /// <summary>提交一次查询。返回 false 表示输入为空或基础索引失败（不替换现有结果）。</summary>
        internal static bool StartQuery(string query, bool multiLanguage)
        {
            string q = (query ?? string.Empty).Trim();
            if (q.Length == 0)
            {
                return false;
            }

            if (!EnsureBaseLoaded())
            {
                _lastError = _baseError ?? "物品数据库尚未就绪";
                return false;
            }

            _lastError = null;
            _lastQuery = q;
            _lastMulti = multiLanguage;
            _jobQuery = q;
            _jobMulti = multiLanguage;
            _jobNameHits = new Dictionary<string, int>(64, StringComparer.Ordinal);
            _jobFallbackNames = new Dictionary<string, string>(16, StringComparer.Ordinal);

            try
            {
                if (!multiLanguage)
                {
                    // 名称第一段：仅简体中文
                    CollectChineseNameMatches(q);
                    _jobActive = false;
                    FinalizeResults(q, multiLanguage);
                    return true;
                }

                // 多语言：先扫描已缓存的全部名称（中文 + 已加载语言）
                CollectAllStoredNameMatches(q);

                EnsureLangList();
                if (_allLangsLoaded || _loadedLangCount >= LangFiles.Count)
                {
                    _allLangsLoaded = true;
                    _jobActive = false;
                    FinalizeResults(q, multiLanguage);
                    return true;
                }

                _jobActive = true;
                return true;
            }
            catch (Exception ex)
            {
                _jobActive = false;
                _lastError = "查询失败：" + ex.Message;
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] " + _lastError);
                return false;
            }
        }

        /// <summary>每帧推进多语言查询任务（每次最多解析一个语言文件，避免卡顿）。</summary>
        internal static void AdvanceQuery()
        {
            if (!_jobActive || _jobNameHits == null)
            {
                return;
            }

            // OnGUI 每帧会触发多次事件回调：每个 Unity 帧最多解析一个语言文件
            if (Time.frameCount == _lastAdvanceFrame)
            {
                return;
            }

            _lastAdvanceFrame = Time.frameCount;

            try
            {
                if (_loadedLangCount < LangFiles.Count)
                {
                    string path = LangFiles[_loadedLangCount];
                    _loadedLangCount++;

                    try
                    {
                        Dictionary<string, string> names = LoadLocaleCore(path);
                        foreach (KeyValuePair<string, string> pair in names)
                        {
                            string display = pair.Value;
                            if (string.IsNullOrEmpty(display))
                            {
                                continue;
                            }

                            BaseItem item;
                            if (!ById.TryGetValue(pair.Key, out item))
                            {
                                continue;
                            }

                            if (item.OtherNames == null)
                            {
                                item.OtherNames = new List<string>(4);
                            }

                            if (!item.OtherNames.Contains(display))
                            {
                                item.OtherNames.Add(display);
                            }

                            int rank;
                            if (string.Equals(display, _jobQuery, StringComparison.OrdinalIgnoreCase))
                            {
                                rank = 0;
                            }
                            else if (display.IndexOf(_jobQuery, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                rank = 1;
                            }
                            else
                            {
                                continue;
                            }

                            int existing;
                            if (!_jobNameHits.TryGetValue(pair.Key, out existing) || rank < existing)
                            {
                                _jobNameHits[pair.Key] = rank;
                            }

                            if (string.IsNullOrEmpty(item.NameZh) && !_jobFallbackNames.ContainsKey(pair.Key))
                            {
                                _jobFallbackNames[pair.Key] = display;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 读取语言文件失败 " + Path.GetFileName(path) + "：" + ex.Message);
                    }
                }

                if (_loadedLangCount >= LangFiles.Count)
                {
                    _allLangsLoaded = true;
                    _jobActive = false;
                    FinalizeResults(_jobQuery, true);
                }
            }
            catch (Exception ex)
            {
                _jobActive = false;
                _lastError = "查询失败：" + ex.Message;
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] " + _lastError);
            }
        }

        // ------------------------------------------------------------------ 匹配与排序

        private static void CollectChineseNameMatches(string q)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                BaseItem item = Items[i];
                int rank;
                if (MatchName(item.NameZh, q, out rank))
                {
                    int existing;
                    if (!_jobNameHits.TryGetValue(item.Id, out existing) || rank < existing)
                    {
                        _jobNameHits[item.Id] = rank;
                    }
                }
            }
        }

        private static void CollectAllStoredNameMatches(string q)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                BaseItem item = Items[i];
                int bestRank = -1;
                int rank;
                if (MatchName(item.NameZh, q, out rank))
                {
                    bestRank = rank;
                }

                if (item.OtherNames != null)
                {
                    for (int j = 0; j < item.OtherNames.Count; j++)
                    {
                        if (MatchName(item.OtherNames[j], q, out rank) && (bestRank < 0 || rank < bestRank))
                        {
                            bestRank = rank;
                        }
                    }
                }

                if (bestRank >= 0)
                {
                    _jobNameHits[item.Id] = bestRank;
                }
            }
        }

        private static bool MatchName(string name, string query, out int rank)
        {
            rank = 2;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (string.Equals(name, query, StringComparison.OrdinalIgnoreCase))
            {
                rank = 0;
                return true;
            }

            if (name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                rank = 1;
                return true;
            }

            return false;
        }

        private static void FinalizeResults(string q, bool multiLanguage)
        {
            var named = new List<KeyValuePair<string, int>>(_jobNameHits.Count);
            foreach (KeyValuePair<string, int> pair in _jobNameHits)
            {
                named.Add(pair);
            }

            named.Sort((a, b) =>
            {
                if (a.Value != b.Value)
                {
                    return a.Value.CompareTo(b.Value);
                }

                BaseItem ia, ib;
                ById.TryGetValue(a.Key, out ia);
                ById.TryGetValue(b.Key, out ib);
                int byName = string.Compare(DisplayName(ia), DisplayName(ib), StringComparison.OrdinalIgnoreCase);
                if (byName != 0)
                {
                    return byName;
                }

                return string.CompareOrdinal(a.Key, b.Key);
            });

            var idHits = new List<KeyValuePair<string, int>>(16);
            string qLower = q.ToLowerInvariant();
            for (int i = 0; i < Items.Count; i++)
            {
                BaseItem item = Items[i];
                if (_jobNameHits.ContainsKey(item.Id))
                {
                    continue;
                }

                string idLower = item.Id.ToLowerInvariant();
                int rank;
                if (string.Equals(idLower, qLower, StringComparison.Ordinal))
                {
                    rank = 2;
                }
                else if (idLower.StartsWith(qLower, StringComparison.Ordinal))
                {
                    rank = 3;
                }
                else if (idLower.IndexOf(qLower, StringComparison.Ordinal) >= 0)
                {
                    rank = 4;
                }
                else
                {
                    continue;
                }

                idHits.Add(new KeyValuePair<string, int>(item.Id, rank));
            }

            idHits.Sort((a, b) =>
            {
                if (a.Value != b.Value)
                {
                    return a.Value.CompareTo(b.Value);
                }

                return string.CompareOrdinal(a.Key, b.Key);
            });

            ResultList.Clear();
            int total = named.Count + idHits.Count;
            _lastTotal = total;
            _lastError = null;

            for (int i = 0; i < named.Count && ResultList.Count < MaxResults; i++)
            {
                BaseItem item;
                if (!ById.TryGetValue(named[i].Key, out item))
                {
                    continue;
                }

                ResultList.Add(new QueryResult
                {
                    Id = item.Id,
                    Name = DisplayNameForResult(item),
                    Description = item.Description,
                    Rank = named[i].Value,
                    Category = item.Category
                });
            }

            for (int i = 0; i < idHits.Count && ResultList.Count < MaxResults; i++)
            {
                BaseItem item;
                if (!ById.TryGetValue(idHits[i].Key, out item))
                {
                    continue;
                }

                ResultList.Add(new QueryResult
                {
                    Id = item.Id,
                    Name = DisplayNameForResult(item),
                    Description = item.Description,
                    Rank = idHits[i].Value,
                    Category = item.Category
                });
            }

            _lastQuery = q;
            _lastMulti = multiLanguage;
            _jobNameHits = null;
            _jobFallbackNames = null;
        }

        private static string DisplayName(BaseItem item)
        {
            if (item == null)
            {
                return string.Empty;
            }

            if (!string.IsNullOrEmpty(item.NameZh))
            {
                return item.NameZh;
            }

            string fallback;
            if (_jobFallbackNames != null && _jobFallbackNames.TryGetValue(item.Id, out fallback)
                && !string.IsNullOrEmpty(fallback))
            {
                return fallback;
            }

            return item.Id;
        }

        private static string DisplayNameForResult(BaseItem item)
        {
            return DisplayName(item);
        }
    }
}
