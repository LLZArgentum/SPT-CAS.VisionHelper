using System;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace CAS.VisionHelper.Client
{
    /// <summary>物品 ID 查询工具的设置：CAS_Data/VisionHelper/setup/query.json。</summary>
    internal sealed class QueryToolConfig
    {
        private const string FileName = "query.json";

        /// <summary>物品名称查询范围："简体中文"（仅 ch.json）或"多语言"（SPT 支持的全部语言）。</summary>
        public string NameScope { get; set; } = "简体中文";

        /// <summary>即时搜索：开启后搜索键禁用；搜索框有非空白内容且失焦时自动查询。</summary>
        public bool InstantSearch { get; set; }

        internal static readonly string[] Scopes = { "简体中文", "多语言" };
        internal const string ScopeChinese = "简体中文";
        internal const string ScopeMulti = "多语言";

        private static QueryToolConfig _current;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        internal static QueryToolConfig Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Load();
                }

                return _current;
            }
        }

        internal bool IsMultiLanguage => string.Equals(NameScope, ScopeMulti, StringComparison.Ordinal);

        internal static string NormalizeScope(string value)
        {
            return string.Equals(value, ScopeMulti, StringComparison.Ordinal) ? ScopeMulti : ScopeChinese;
        }

        private static QueryToolConfig Load()
        {
            string path = CasPaths.SetupFile(FileName);

            try
            {
                if (File.Exists(path))
                {
                    QueryToolConfig parsed = JsonSerializer.Deserialize<QueryToolConfig>(File.ReadAllText(path), JsonOptions);
                    if (parsed != null)
                    {
                        parsed.NameScope = NormalizeScope(parsed.NameScope);
                        parsed.Save();
                        return parsed;
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[配置] 读取 query.json 失败，使用默认值：" + ex.Message);
            }

            var created = new QueryToolConfig();
            created.Save();
            return created;
        }

        internal void Save()
        {
            try
            {
                File.WriteAllText(CasPaths.SetupFile(FileName), JsonSerializer.Serialize(this, JsonOptions));
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[配置] 写入 query.json 失败：" + ex.Message);
            }
        }
    }
}
