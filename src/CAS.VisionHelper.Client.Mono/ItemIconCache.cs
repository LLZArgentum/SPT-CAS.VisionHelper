using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 物品 2D 图标缓存。
    ///
    /// 说明：EFT 的物品图标打包在 Unity 资源包 / 运行时图集里，客户端没有可直接读取的
    /// PNG 文件。这里采用"外部图标目录 + 兜底色块"的方案：
    ///   · 若 CAS_Data/VisionHelper/icons/&lt;物品ID&gt;.png（或 .webp/.jpg）存在，就加载它；
    ///   · 否则用按 ID 哈希生成的颜色块作占位。
    /// </summary>
    internal static class ItemIconCache
    {
        private static readonly Dictionary<string, Texture2D> Cache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private static readonly string[] Extensions = { ".png", ".webp", ".jpg" };

        private static string IconDir => Path.Combine(CasPaths.GameRoot, "CAS_Data", "VisionHelper", "icons");

        internal static Texture2D Get(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            Texture2D cached;
            if (Cache.TryGetValue(id, out cached))
            {
                return cached;
            }

            Texture2D texture = TryLoad(id);
            Cache[id] = texture;
            return texture;
        }

        private static Texture2D TryLoad(string id)
        {
            try
            {
                for (int i = 0; i < Extensions.Length; i++)
                {
                    string path = Path.Combine(IconDir, id + Extensions[i]);
                    if (!File.Exists(path))
                    {
                        continue;
                    }

                    byte[] bytes = File.ReadAllBytes(path);
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (ImageConversion.LoadImage(texture, bytes))
                    {
                        texture.wrapMode = TextureWrapMode.Clamp;
                        return texture;
                    }

                    UnityEngine.Object.Destroy(texture);
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.LogSource?.LogWarning("[图标] 加载物品图标失败：" + id + " " + ex.Message);
            }

            return null;
        }

        /// <summary>没有图标时按 ID 生成一个稳定的颜色占位。</summary>
        internal static Color PlaceholderColor(string id)
        {
            int hash = 17;
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < id.Length; i++)
                {
                    hash = hash * 31 + id[i];
                }
            }

            float hue = Mathf.Abs(hash % 360) / 360f;
            return Color.HSVToRGB(hue, 0.45f, 0.75f);
        }
    }
}
