using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 自定义物品配置：不固定长度，单独存放于 CAS_Data/VisionHelper/setup/custom_items.json。
    /// 首次加载时若发现旧版 item.json 里还带着 CustomItems，会自动迁移过来。
    /// </summary>
    internal sealed class CustomItemStore
    {
        private const string FileName = "custom_items.json";

        internal sealed class CustomItem
        {
            public string Id { get; set; } = string.Empty;

            public string Name { get; set; } = string.Empty;

            public string Color { get; set; } = "FFFFFF";

            public bool Visible { get; set; } = true;

            /// <summary>是否标记含有该物品的容器（箱子图标）；默认关闭，避免一次扫描过多容器。</summary>
            public bool ContainerVisible { get; set; } = false;
        }

        public List<CustomItem> Items { get; set; } = new List<CustomItem>();

        private static CustomItemStore _current;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        internal static CustomItemStore Current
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

        private static CustomItemStore Load()
        {
            string path = CasPaths.SetupFile(FileName);

            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    CustomItemStore parsed = JsonSerializer.Deserialize<CustomItemStore>(json, JsonOptions);
                    if (parsed != null)
                    {
                        parsed.Items ??= new List<CustomItem>();
                        return parsed;
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[配置] 读取 custom_items.json 失败：" + ex.Message);
            }

            CustomItemStore created = MigrateFromItemConfig() ?? new CustomItemStore();
            created.Save();
            return created;
        }

        /// <summary>从旧版 item.json 的 CustomItems 迁移一次。</summary>
        private static CustomItemStore MigrateFromItemConfig()
        {
            try
            {
                string itemPath = CasPaths.SetupFile("item.json");
                if (!File.Exists(itemPath))
                {
                    return null;
                }

                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(itemPath));
                JsonElement root = doc.RootElement;
                JsonElement array;
                if (!root.TryGetProperty("CustomItems", out array) || array.ValueKind != JsonValueKind.Array)
                {
                    return null;
                }

                var store = new CustomItemStore();

                foreach (JsonElement element in array.EnumerateArray())
                {
                    var item = new CustomItem
                    {
                        Id = GetString(element, "Id"),
                        Name = GetString(element, "Name"),
                        Color = GetString(element, "Color"),
                        Visible = true
                    };

                    if (string.IsNullOrEmpty(item.Color))
                    {
                        item.Color = "FFFFFF";
                    }

                    if (!string.IsNullOrEmpty(item.Id))
                    {
                        store.Items.Add(item);
                    }
                }

                if (store.Items.Count > 0)
                {
                    VisionHelperPlugin.Logger?.LogInfo("[配置] 已迁移自定义物品 " + store.Items.Count + " 条");
                }

                return store;
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[配置] 迁移自定义物品失败：" + ex.Message);
                return null;
            }
        }

        private static string GetString(JsonElement element, string name)
        {
            JsonElement value;
            if (element.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }

            return string.Empty;
        }

        internal void Save()
        {
            try
            {
                File.WriteAllText(CasPaths.SetupFile(FileName), JsonSerializer.Serialize(this, JsonOptions));
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[配置] 写入 custom_items.json 失败：" + ex.Message);
            }
        }
    }
}
