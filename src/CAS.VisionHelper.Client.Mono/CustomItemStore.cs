using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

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
        }

        public List<CustomItem> Items { get; set; } = new List<CustomItem>();

        private static CustomItemStore _current;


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
                    CustomItemStore parsed = JsonConvert.DeserializeObject<CustomItemStore>(json);
                    if (parsed != null)
                    {
                        parsed.Items ??= new List<CustomItem>();
                        return parsed;
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.LogSource?.LogWarning("[配置] 读取 custom_items.json 失败：" + ex.Message);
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

                JObject root = JObject.Parse(File.ReadAllText(itemPath));
                JArray array = root["CustomItems"] as JArray;
                if (array == null)
                {
                    return null;
                }

                var store = new CustomItemStore();

                foreach (JToken element in array)
                {
                    var item = new CustomItem
                    {
                        Id = element.Value<string>("Id") ?? string.Empty,
                        Name = element.Value<string>("Name") ?? string.Empty,
                        Color = element.Value<string>("Color") ?? string.Empty,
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
                    VisionHelperPlugin.LogSource?.LogInfo("[配置] 已迁移自定义物品 " + store.Items.Count + " 条");
                }

                return store;
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.LogSource?.LogWarning("[配置] 迁移自定义物品失败：" + ex.Message);
                return null;
            }
        }


        internal void Save()
        {
            try
            {
                File.WriteAllText(CasPaths.SetupFile(FileName), JsonConvert.SerializeObject(this, Formatting.Indented));
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.LogSource?.LogWarning("[配置] 写入 custom_items.json 失败：" + ex.Message);
            }
        }
    }
}
