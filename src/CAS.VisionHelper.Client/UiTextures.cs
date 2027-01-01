using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 界面上用到的贴图：全部用代码程序化绘制（SDF + 超采样），
    /// 不依赖外部图片文件，缩放/改色都方便。
    ///
    /// 约定：图标一律生成白色，绘制时用 GUI.color 染色。
    /// </summary>
    internal static class UiTextures
    {
        private const int IconBase = 48;

        private static readonly Dictionary<string, Texture2D> Cache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private static Texture2D _white;

        internal static Texture2D White
        {
            get
            {
                if (_white == null)
                {
                    _white = Solid(Color.white);
                }

                return _white;
            }
        }

        /// <summary>
        /// 从程序集嵌入的 PNG 生成贴图（assets/ui/*.png，构建时嵌入）。
        /// 找不到资源时返回 null，调用方回退到程序化绘制。
        /// </summary>
        internal static Texture2D FromResource(string fileName)
        {
            string key = "res:" + fileName;

            Texture2D cached;
            if (Cache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            try
            {
                Assembly assembly = typeof(UiTextures).Assembly;
                using (Stream stream = assembly.GetManifestResourceStream("CAS.VisionHelper.ui." + fileName))
                {
                    if (stream == null)
                    {
                        return null;
                    }

                    var bytes = new byte[stream.Length];
                    int read = 0;
                    while (read < bytes.Length)
                    {
                        int chunk = stream.Read(bytes, read, bytes.Length - read);
                        if (chunk <= 0)
                        {
                            break;
                        }

                        read += chunk;
                    }

                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    tex.hideFlags = HideFlags.HideAndDontSave;

                    if (!UnityEngine.ImageConversion.LoadImage(tex, bytes))
                    {
                        return null;
                    }

                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    Cache[key] = tex;
                    return tex;
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[界面] 加载图标失败 " + fileName + "：" + ex.Message);
                return null;
            }
        }

        /// <summary>模组图标（侧栏方块内）。</summary>
        internal static Texture2D IconLogo()
        {
            return FromResource("logo.png") ?? IconLogoGlyph();
        }

        // ------------------------------------------------------------------ 基础形状

        internal static Texture2D Solid(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        /// <summary>圆角矩形贴图（用于面板 / 开关轨道 / 按钮底）。</summary>
        internal static Texture2D Rounded(int width, int height, int radius, Color color)
        {
            string key = $"rr:{width}x{height}:{radius}";
            Texture2D cached;
            if (Cache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            float hw = width * 0.5f;
            float hh = height * 0.5f;
            float r = Mathf.Min(radius, Mathf.Min(hw, hh));

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float d = SdRoundBox(x + 0.5f, y + 0.5f, hw, hh, hw, hh, r);
                    float a = Mathf.Clamp01(0.5f - d);
                    pixels[y * width + x] = Tint(color, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            Cache[key] = tex;
            return tex;
        }

        /// <summary>
        /// 纯色圆角矩形（单一颜色，缓存）。默认使用连续曲率（超椭圆，n=4）圆角；
        /// 需要普通圆弧或 stadium 形状时用 <see cref="SquircleColor"/> 显式指定指数。
        /// </summary>
        internal static Texture2D RoundedColor(int width, int height, int radius, Color color)
        {
            return SquircleColor(width, height, radius, color, 4.0f, 15);
        }

        /// <summary>
        /// 连续曲率圆角矩形（squircle / 超椭圆角）：|qx/r|^n + |qy/r|^n &lt;= 1。
        /// n 越大越接近方形，n=2 即普通圆弧（stadium 端点用 n=2、r=h/2）。
        /// corners 位掩码：1=左上 2=右上 4=右下 8=左下（15 为四角全圆）。
        /// </summary>
        internal static Texture2D SquircleColor(int width, int height, int radius, Color color,
            float n = 4.0f, int corners = 15)
        {
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            int maxRadius = Mathf.Min(width, height) / 2;
            int r = Mathf.Clamp(radius, 0, Mathf.Max(0, maxRadius));
            n = Mathf.Clamp(n, 2.0f, 8.0f);

            string key = $"sqc:{width}x{height}:{r}:{n:0.0}:{corners}:{ColorKey(color)}";
            Texture2D cached;
            if (Cache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[width * height];
            if (r <= 0)
            {
                Color32 solid = Tint(color, 1f);
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = solid;
                }
            }
            else
            {
                float hw = width * 0.5f;
                float hh = height * 0.5f;
                float innerW = hw - r;
                float innerH = hh - r;
                for (int y = 0; y < height; y++)
                {
                    // 贴图 y=0 在底部，换算成上原点坐标来判断角位
                    float sy = height - (y + 0.5f);
                    for (int x = 0; x < width; x++)
                    {
                        float sx = x + 0.5f;
                        float qx = Mathf.Abs(sx - hw) - innerW;
                        float qy = Mathf.Abs(sy - hh) - innerH;

                        float alpha;
                        if (qx <= 0f || qy <= 0f)
                        {
                            alpha = 1f;
                        }
                        else
                        {
                            bool top = sy < hh;
                            bool left = sx < hw;
                            int bit = top ? (left ? 1 : 2) : (left ? 8 : 4);
                            if ((corners & bit) == 0)
                            {
                                alpha = 1f;
                            }
                            else
                            {
                                // 角部像素做 3x3 超采样抗锯齿
                                int inside = 0;
                                const int ss = 3;
                                for (int iy = 0; iy < ss; iy++)
                                {
                                    float py = sy + (iy - 1) * (1f / ss);
                                    float fy = Mathf.Abs(py - hh) - innerH;
                                    for (int ix = 0; ix < ss; ix++)
                                    {
                                        float px = sx + (ix - 1) * (1f / ss);
                                        float fx = Mathf.Abs(px - hw) - innerW;
                                        if (fx <= 0f || fy <= 0f)
                                        {
                                            inside++;
                                        }
                                        else
                                        {
                                            float u = fx / r;
                                            float v = fy / r;
                                            if (Mathf.Pow(u, n) + Mathf.Pow(v, n) <= 1f)
                                            {
                                                inside++;
                                            }
                                        }
                                    }
                                }

                                alpha = inside / (float)(ss * ss);
                            }
                        }

                        pixels[y * width + x] = Tint(color, alpha);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            Cache[key] = tex;
            return tex;
        }

        /// <summary>实心圆（开关滑块等）。</summary>
        internal static Texture2D Circle(int size, Color color)
        {
            string key = $"circle:{size}:{ColorKey(color)}";
            Texture2D cached;
            if (Cache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            float c = size * 0.5f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c)) - (c - 0.5f);
                    pixels[y * size + x] = Tint(color, Mathf.Clamp01(0.5f - d));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            Cache[key] = tex;
            return tex;
        }

        private static Texture2D BakeIcon(string name, Func<float, float, float> coverage)
        {
            string key = "icon:" + name;
            Texture2D cached;
            if (Cache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            var tex = new Texture2D(IconBase, IconBase, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[IconBase * IconBase];
            for (int y = 0; y < IconBase; y++)
            {
                for (int x = 0; x < IconBase; x++)
                {
                    float a = Mathf.Clamp01(coverage(x + 0.5f, y + 0.5f));
                    pixels[y * IconBase + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            Cache[key] = tex;
            return tex;
        }

        // ------------------------------------------------------------------ 图标

        /// <summary>模组 logo 字形：左右反转的 N（И），斜线中点连到右侧竖线中点。</summary>
        internal static Texture2D IconLogoGlyph()
        {
            return BakeIcon("logoglyph", (x, y) =>
            {
                // 左右竖线
                float left = Segment(x, y, 12f, 8f, 12f, 40f, 2.6f);
                float right = Segment(x, y, 36f, 8f, 36f, 40f, 2.6f);

                // 斜线：左下 → 右上
                float diagonal = Segment(x, y, 13f, 39f, 35f, 9f, 2.6f);

                // 斜线中点 → 右竖线中点
                float bridge = Segment(x, y, 24f, 24f, 36f, 24f, 2.6f);

                return Mathf.Max(Mathf.Max(left, right), Mathf.Max(diagonal, bridge));
            });
        }

        /// <summary>标题用的像素风 CAS 三个字母（白色，3:1 比例）。</summary>
        internal static Texture2D BlockCas()
        {
            Texture2D png = FromResource("cas.png");
            if (png != null)
            {
                return png;
            }

            const int w = 150;
            const int h = 56;

            string key = "casblock";
            Texture2D cached;
            if (Cache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            // 每个字母 40x56，笔画 9，字母间距 15
            float[,] c = BuildLetterC(0f);
            float[,] a = BuildLetterA(55f);
            float[,] s = BuildLetterS(110f);
            float stroke = 9f;

            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;

                    float alpha = Mathf.Max(
                        Coverage(c, px, py, stroke),
                        Mathf.Max(Coverage(a, px, py, stroke), Coverage(s, px, py, stroke)));

                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            Cache[key] = tex;
            return tex;
        }

        /// <summary>倒三角（画面标记）。</summary>
        internal static Texture2D IconMarker()
        {
            return FromResource("marker.png") ?? BakeIcon("marker", (x, y) => FilledTriangle(x, y, 24f, 40f, 8f, 9f, 40f, 9f) ? 1f : 0f);
        }

        /// <summary>辅助 HUD：圆圈中间一个十字。</summary>
        internal static Texture2D IconAssist()
        {
            return FromResource("hud.png") ?? BakeIcon("hud", (x, y) =>
            {
                float dc = Mathf.Sqrt((x - 24f) * (x - 24f) + (y - 24f) * (y - 24f));
                float ring = Mathf.Clamp01(0.5f - (Mathf.Abs(dc - 15.5f) - 2.0f));
                float cross = Mathf.Max(
                    Segment(x, y, 24f, 16f, 24f, 32f, 2.3f),
                    Segment(x, y, 16f, 24f, 32f, 24f, 2.3f));
                return Mathf.Max(ring, cross);
            });
        }

        /// <summary>确认：对勾。</summary>
        internal static Texture2D IconCheck()
        {
            return FromResource("check.png") ?? BakeIcon("check", (x, y) => Mathf.Max(
                Segment(x, y, 11f, 25f, 20f, 34f, 2.6f),
                Segment(x, y, 20f, 34f, 37f, 14f, 2.6f)));
        }

        /// <summary>撤销：弧 + 箭头。</summary>
        internal static Texture2D IconUndo()
        {
            return FromResource("undo.png") ?? BakeIcon("undo", (x, y) =>
            {
                float cx = 24f;
                float cy = 26f;
                float r = 13f;
                float d = Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r) - 2.2f;

                // 弧只画上半部分（留口给箭头）
                float ang = Mathf.Atan2(cy - y, x - cx) * Mathf.Rad2Deg;
                float arc = (ang > 10f && ang < 200f) ? Mathf.Clamp01(0.5f - d) : 0f;

                // 箭头（左上）
                float head = FilledTriangle(x, y, 8f, 12f, 15f, 6f, 15f, 20f) ? 1f : 0f;
                return Mathf.Max(arc, head);
            });
        }

        /// <summary>返回上一页：左尖括号。</summary>
        internal static Texture2D IconBack()
        {
            return FromResource("back.png") ?? BakeIcon("back", (x, y) => Mathf.Max(
                Segment(x, y, 28f, 10f, 16f, 24f, 2.4f),
                Segment(x, y, 16f, 24f, 28f, 38f, 2.4f)));
        }

        /// <summary>关闭：X。</summary>
        internal static Texture2D IconClose()
        {
            return FromResource("close.png") ?? BakeIcon("close", (x, y) => Mathf.Max(
                Segment(x, y, 15f, 15f, 33f, 33f, 2.4f),
                Segment(x, y, 33f, 15f, 15f, 33f, 2.4f)));
        }

        /// <summary>详细信息：圆环 + i。</summary>
        internal static Texture2D IconInfo()
        {
            return FromResource("info.png") ?? BakeIcon("info", (x, y) =>
            {
                float dc = Mathf.Sqrt((x - 24f) * (x - 24f) + (y - 24f) * (y - 24f));
                float ring = Mathf.Clamp01(0.5f - (Mathf.Abs(dc - 18f) - 2.2f));
                float dot = Mathf.Clamp01(0.5f - (Mathf.Sqrt((x - 24f) * (x - 24f) + (y - 14f) * (y - 14f)) - 2.6f));
                float stem = Segment(x, y, 24f, 22f, 24f, 34f, 2.6f);
                return Mathf.Max(ring, Mathf.Max(dot, stem));
            });
        }

        /// <summary>眼睛（模组 logo 内部 / 通用图标）。</summary>
        internal static Texture2D IconEye()
        {
            return BakeIcon("eye", (x, y) =>
            {
                float cx = 24f;
                float cy = 24f;
                float rx = 19f;
                float ry = 11f;

                // 眼眶：椭圆环
                float nx = (x - cx) / rx;
                float ny = (y - cy) / ry;
                float ell = Mathf.Sqrt(nx * nx + ny * ny);
                float ring = Mathf.Clamp01(0.5f - (Mathf.Abs(ell - 1f) * Mathf.Min(rx, ry) - 1.8f));

                // 瞳孔
                float pupil = Mathf.Clamp01(0.5f - (Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - 5.5f));
                return Mathf.Max(ring, pupil);
            });
        }

        /// <summary>实验：锥形瓶。</summary>
        internal static Texture2D IconFlask()
        {
            return BakeIcon("flask", (x, y) =>
            {
                float body = Mathf.Max(Segment(x, y, 19f, 16f, 19f, 24f, 1.8f), Segment(x, y, 29f, 16f, 29f, 24f, 1.8f));
                float neck = Segment(x, y, 19f, 16f, 29f, 16f, 1.8f);
                float cone = Mathf.Max(
                    Segment(x, y, 19f, 24f, 13f, 36f, 1.8f),
                    Segment(x, y, 29f, 24f, 35f, 36f, 1.8f));
                float bottom = Segment(x, y, 13f, 36f, 35f, 36f, 1.8f);
                return Mathf.Max(Mathf.Max(body, neck), Mathf.Max(cone, bottom));
            });
        }

        // ------------------------------------------------------------------ CAS 字母

        private static float[,] BuildLetterC(float offset)
        {
            // 上横、左竖、下横
            return new[,]
            {
                { offset + 0f, 0f, offset + 40f, 0f },
                { offset + 0f, 0f, offset + 0f, 56f },
                { offset + 0f, 56f, offset + 40f, 56f }
            };
        }

        private static float[,] BuildLetterA(float offset)
        {
            // 左右竖 + 上横 + 中横（方块 A）
            return new[,]
            {
                { offset + 0f, 0f, offset + 0f, 56f },
                { offset + 40f, 0f, offset + 40f, 56f },
                { offset + 0f, 0f, offset + 40f, 0f },
                { offset + 0f, 26f, offset + 40f, 26f }
            };
        }

        private static float[,] BuildLetterS(float offset)
        {
            // 上横、左上竖、中横、右下竖、下横
            return new[,]
            {
                { offset + 0f, 0f, offset + 40f, 0f },
                { offset + 0f, 0f, offset + 0f, 26f },
                { offset + 0f, 26f, offset + 40f, 26f },
                { offset + 40f, 26f, offset + 40f, 56f },
                { offset + 0f, 56f, offset + 40f, 56f }
            };
        }

        private static float Coverage(float[,] segments, float px, float py, float stroke)
        {
            float best = 0f;

            for (int i = 0; i < segments.GetLength(0); i++)
            {
                float d = SegmentDistance(px, py, segments[i, 0], segments[i, 1], segments[i, 2], segments[i, 3]);
                float alpha = Mathf.Clamp01(0.5f - (d - stroke * 0.5f));
                if (alpha > best)
                {
                    best = alpha;
                }
            }

            return best;
        }

        private static float SegmentDistance(float px, float py, float x1, float y1, float x2, float y2)
        {
            float dx = x2 - x1;
            float dy = y2 - y1;
            float len2 = dx * dx + dy * dy;
            float t = len2 <= 0.0001f ? 0f : Mathf.Clamp01(((px - x1) * dx + (py - y1) * dy) / len2);
            float qx = x1 + dx * t;
            float qy = y1 + dy * t;
            return Mathf.Sqrt((px - qx) * (px - qx) + (py - qy) * (py - qy));
        }

        // ------------------------------------------------------------------ 距离函数

        private static float SdRoundBox(float px, float py, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(px - cx) - (hw - r);
            float qy = Mathf.Abs(py - cy) - (hh - r);
            float ax = Mathf.Max(qx, 0f);
            float ay = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float Segment(float px, float py, float x1, float y1, float x2, float y2, float halfWidth)
        {
            float dx = x2 - x1;
            float dy = y2 - y1;
            float len2 = dx * dx + dy * dy;
            float t = len2 <= 0.0001f ? 0f : Mathf.Clamp01(((px - x1) * dx + (py - y1) * dy) / len2);
            float qx = x1 + dx * t;
            float qy = y1 + dy * t;
            float d = Mathf.Sqrt((px - qx) * (px - qx) + (py - qy) * (py - qy));
            return Mathf.Clamp01(0.5f - (d - halfWidth));
        }

        private static bool FilledTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d1 = Sign(px, py, ax, ay, bx, by);
            float d2 = Sign(px, py, bx, by, cx, cy);
            float d3 = Sign(px, py, cx, cy, ax, ay);

            bool hasNeg = d1 < 0f || d2 < 0f || d3 < 0f;
            bool hasPos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(hasNeg && hasPos);
        }

        private static float Sign(float px, float py, float ax, float ay, float bx, float by)
        {
            return (px - bx) * (ay - by) - (ax - bx) * (py - by);
        }

        private static Color32 Tint(Color color, float alpha)
        {
            return new Color32(
                (byte)Mathf.Clamp(color.r * 255f, 0f, 255f),
                (byte)Mathf.Clamp(color.g * 255f, 0f, 255f),
                (byte)Mathf.Clamp(color.b * 255f, 0f, 255f),
                (byte)Mathf.Clamp(alpha * color.a * 255f, 0f, 255f));
        }

        private static string ColorKey(Color c)
        {
            return $"{c.r:0.00}{c.g:0.00}{c.b:0.00}{c.a:0.00}";
        }
    }
}
