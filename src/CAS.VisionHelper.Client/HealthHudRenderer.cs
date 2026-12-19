using System;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 左上角"止疼药生效中"倒计时 HUD 的测量与绘制（战局内与位置配置示例共用，保证样式一致）。
    /// </summary>
    internal static class HealthHudRenderer
    {
        internal const string Prefix = "止疼药生效中 ";
        internal const float LineHeight = 28f;
        internal const float IconSize = 22f;
        internal const float IconGap = 5f;

        internal static readonly Color NormalColor = new Color(0.95f, 0.96f, 0.98f);
        internal static readonly Color WarningColor = new Color(1f, 0.32f, 0.32f);

        private static GUIStyle _style;
        private static GUIStyle _shadowStyle;

        private static void EnsureStyles()
        {
            if (_style != null)
            {
                return;
            }

            GUIStyle basis = GUI.skin != null ? GUI.skin.label : new GUIStyle();

            _style = new GUIStyle(basis)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                richText = false,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };

            _shadowStyle = new GUIStyle(_style);

            if (Textures.UiFont != null)
            {
                _style.font = Textures.UiFont;
                _shadowStyle.font = Textures.UiFont;
            }
        }

        internal static string FormatSeconds(int seconds)
        {
            return seconds + "s";
        }

        /// <summary>按是否图标样式测量示例 HUD 的像素尺寸（不含外围阴影留白）。</summary>
        internal static Vector2 Measure(string secondsText, bool iconStyle)
        {
            EnsureStyles();

            float timeWidth = _style.CalcSize(new GUIContent(secondsText)).x;
            if (iconStyle)
            {
                return new Vector2(IconSize + IconGap + timeWidth, LineHeight);
            }

            float prefixWidth = _style.CalcSize(new GUIContent(Prefix)).x;
            return new Vector2(prefixWidth + timeWidth, LineHeight);
        }

        /// <summary>绘制 HUD，x/y 为左上角像素坐标。</summary>
        internal static void Draw(float x, float y, string secondsText, bool warning, bool iconStyle, float alpha)
        {
            EnsureStyles();

            alpha = Mathf.Clamp01(alpha);
            float timeX;

            if (iconStyle)
            {
                Texture2D pill = UiTextures.FromResource("pill.png");
                float iconY = y + (LineHeight - IconSize) * 0.5f;
                if (pill != null)
                {
                    GUI.color = new Color(0f, 0f, 0f, 0.55f * alpha);
                    GUI.DrawTexture(new Rect(x + 1f, iconY + 1f, IconSize, IconSize), pill);
                    GUI.color = new Color(1f, 1f, 1f, alpha);
                    GUI.DrawTexture(new Rect(x, iconY, IconSize, IconSize), pill);
                }

                timeX = x + IconSize + IconGap;
            }
            else
            {
                timeX = x + _style.CalcSize(new GUIContent(Prefix)).x;
            }

            _shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.65f);
            GUI.color = new Color(1f, 1f, 1f, alpha);

            if (!iconStyle)
            {
                GUI.Label(new Rect(x + 1f, y + 1f, 400f, LineHeight), Prefix, _shadowStyle);
            }

            GUI.Label(new Rect(timeX + 1f, y + 1f, 160f, LineHeight), secondsText, _shadowStyle);

            if (!iconStyle)
            {
                _style.normal.textColor = NormalColor;
                GUI.Label(new Rect(x, y, 400f, LineHeight), Prefix, _style);
            }

            _style.normal.textColor = warning ? WarningColor : NormalColor;
            GUI.Label(new Rect(timeX, y, 160f, LineHeight), secondsText, _style);

            GUI.color = Color.white;
        }
    }
}
