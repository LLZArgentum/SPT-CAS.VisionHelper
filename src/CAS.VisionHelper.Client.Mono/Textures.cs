using System;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// IMGUI 绘制资源（三角贴图、1x1 白贴图、字体与样式）。
    ///
    /// 【为什么用贴图而不是 GL 画三角】
    ///   GL 需要 Hidden/Internal-Colored 材质与 Repaint 阶段配合，链路长、失败点更多；
    ///   GUI.DrawTexture 是 Oracle / SimpleHitMarker 等已在本机跑通的路径。
    ///   同时保留 "▼" 字形方式（配置项 三角样式=Glyph），万一贴图路径在某些环境不显示，
    ///   可以只改配置切换到字形，不必重新编译。
    ///
    /// 【为什么自己造字体】
    ///   游戏默认字体不含中文字形，玩家昵称/离线 bot 名可能是中文。
    ///   用 Font.CreateDynamicFontFromOSFont 取系统字体（微软雅黑优先）。
    /// </summary>
    internal static class Textures
    {
        private const int TriangleSize = 48;

        internal static Texture2D Triangle;
        internal static Texture2D White;
        internal static Texture2D Dot;

        internal static Font UiFont;
        internal static GUIStyle NameStyle;
        internal static GUIStyle DistanceStyle;
        internal static GUIStyle ShadowStyle;
        internal static GUIStyle GlyphStyle;

        private static int _builtFontSize = -1;
        private static bool _ensureFailed;

        internal static void Ensure()
        {
            if (_ensureFailed)
            {
                return;
            }

            try
            {
                if (Triangle == null)
                {
                    Triangle = BuildTriangle();
                }

                if (White == null)
                {
                    White = BuildWhite();
                }

                if (Dot == null)
                {
                    Dot = BuildDot();
                }

                int fontSize = Mathf.Clamp(Settings.FontSize.Value, 8, 32);
                if (NameStyle == null || _builtFontSize != fontSize)
                {
                    BuildStyles(fontSize);
                }
            }
            catch (Exception ex)
            {
                _ensureFailed = true;
                VisionHelperPlugin.LogSource?.LogError("绘制资源初始化失败，标记将不可见：" + ex);
            }
        }

        private static void BuildStyles(int fontSize)
        {
            UiFont = ResolveFont(fontSize + 2);

            GUIStyle basis = GUI.skin != null ? GUI.skin.label : new GUIStyle();

            NameStyle = new GUIStyle(basis)
            {
                fontSize = fontSize,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
            NameStyle.normal.textColor = Settings.NameColor;

            DistanceStyle = new GUIStyle(NameStyle)
            {
                richText = false,
                fontSize = Mathf.Max(8, fontSize - 1)
            };
            DistanceStyle.normal.textColor = Settings.DistanceColor;

            ShadowStyle = new GUIStyle(NameStyle)
            {
                richText = false
            };
            ShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);

            GlyphStyle = new GUIStyle(NameStyle)
            {
                richText = false,
                fontSize = Mathf.Max(12, Mathf.RoundToInt(fontSize * 1.6f))
            };
            GlyphStyle.normal.textColor = Color.white;

            if (UiFont != null)
            {
                NameStyle.font = UiFont;
                DistanceStyle.font = UiFont;
                ShadowStyle.font = UiFont;
                GlyphStyle.font = UiFont;
            }

            _builtFontSize = fontSize;
        }

        private static Font ResolveFont(int size)
        {
            string[] candidates = { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Segoe UI", "Arial" };

            for (int i = 0; i < candidates.Length; i++)
            {
                try
                {
                    Font f = Font.CreateDynamicFontFromOSFont(candidates[i], size);
                    if (f != null)
                    {
                        return f;
                    }
                }
                catch
                {
                    // 换下一个字体
                }
            }

            try
            {
                return GUI.skin != null ? GUI.skin.font : null;
            }
            catch
            {
                return null;
            }
        }

        private static Texture2D BuildWhite()
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// 生成"标记点"贴图：中心实心、边缘柔和衰减的小圆点。
        /// 用于"显示具体标记点"（敌人头部 / 任务物品位置）。
        /// </summary>
        private static Texture2D BuildDot()
        {
            const int size = 32;
            const float radius = 0.5f;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float dy = (y + 0.5f) / size - 0.5f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);

                    // 0.34 以内实心，0.34~0.5 之间线性衰减，外面透明
                    float alpha = Mathf.Clamp01((radius - distance) / 0.16f);
                    alpha = alpha * alpha;

                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return tex;
        }

        /// <summary>
        /// 生成"倒三角"贴图：顶点朝下（屏幕上指向敌人头顶），底边朝上。
        /// 用 2x2 超采样做边缘抗锯齿 —— 直接画 18px 也能有平滑边缘。
        /// </summary>
        private static Texture2D BuildTriangle()
        {
            var tex = new Texture2D(TriangleSize, TriangleSize, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            // 归一化坐标，y 向下（0 = 屏幕上边）
            const float apexX = 0.5f;
            const float apexY = 0.965f;
            const float leftX = 0.045f;
            const float leftY = 0.055f;
            const float rightX = 0.955f;
            const float rightY = 0.055f;

            for (int y = 0; y < TriangleSize; y++)
            {
                for (int x = 0; x < TriangleSize; x++)
                {
                    int covered = 0;

                    for (int sy = 0; sy < 2; sy++)
                    {
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float px = (x + 0.25f + 0.5f * sx) / TriangleSize;
                            float py = (y + 0.25f + 0.5f * sy) / TriangleSize;
                            if (InsideTriangle(px, py, apexX, apexY, leftX, leftY, rightX, rightY))
                            {
                                covered++;
                            }
                        }
                    }

                    float alpha = covered / 4f;

                    // Unity 纹理原点在左下：把屏幕行号翻转
                    tex.SetPixel(x, TriangleSize - 1 - y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return tex;
        }

        private static bool InsideTriangle(
            float px, float py,
            float ax, float ay,
            float bx, float by,
            float cx, float cy)
        {
            float d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
            float d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
            float d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);

            bool hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
            bool hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;

            return !(hasNegative && hasPositive);
        }

        internal static string ToHex(Color c)
        {
            // 与配置面板的颜色预览共用同一套格式化规则
            return ColorHex.Format(c);
        }
    }
}
