using System;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 标记绘制的公共实现：战局内绘制与配置界面预览共用同一套代码，
    /// 保证预览里看到的就是实战效果（并随配置实时变化）。
    /// </summary>
    internal static class MarkerPainter
    {
        internal static void DrawMarker(TargetInfo target, float sx, float sy, float size, float opacity,
            bool glyphStyle, float distance)
        {
            float tipY = sy - 3f;

            // "标准"样式用类型图标代替倒三角；"简单"仍走三角 / 字形路径
            Texture2D icon = ResolveStyleIcon(target);
            // 图标贴图自带留白，放大到视觉高度与倒三角相当
            bool isLocation = target.Location != LocationKind.None;
            Texture2D locationIcon = ResolveLocationIcon(target);
            float markerH = icon != null || isLocation ? size * 1.5f : size;
            float topY = tipY - markerH;

            Color tint = target.Color;
            tint.a = opacity;

            if (locationIcon != null)
            {
                float w = markerH;

                GUI.color = new Color(0f, 0f, 0f, 0.75f * opacity);
                GUI.DrawTexture(new Rect(sx - w * 0.5f - 1.5f, topY - 1.5f, w + 3f, w + 3f), locationIcon);

                GUI.color = tint;
                GUI.DrawTexture(new Rect(sx - w * 0.5f, topY, w, w), locationIcon);

                GUI.color = Color.white;
            }
            else if (isLocation)
            {
                DrawLocationGlyph(target, sx, topY, markerH, tint, opacity);
            }
            else if (icon != null)
            {
                float w = markerH;

                // 黑色剪影做描边，再画彩色本体
                GUI.color = new Color(0f, 0f, 0f, 0.75f * opacity);
                GUI.DrawTexture(new Rect(sx - w * 0.5f - 1.5f, topY - 1.5f, w + 3f, w + 3f), icon);

                GUI.color = tint;
                GUI.DrawTexture(new Rect(sx - w * 0.5f, topY, w, w), icon);

                GUI.color = Color.white;
            }
            else if (glyphStyle)
            {
                GUIStyle glyph = Textures.GlyphStyle;
                glyph.normal.textColor = tint;
                glyph.fontSize = Mathf.Max(12, Mathf.RoundToInt(size * 1.4f));
                GUI.Label(new Rect(sx - size, topY - size * 0.2f, size * 2f, size * 1.2f), "▼", glyph);
            }
            else
            {
                // 先画放大一圈的黑色剪影做描边，再画彩色本体
                GUI.color = new Color(0f, 0f, 0f, 0.75f * opacity);
                GUI.DrawTexture(new Rect(sx - size * 0.5f - 1.5f, topY - 1.5f, size + 3f, size + 3f), Textures.Triangle);

                GUI.color = tint;
                GUI.DrawTexture(new Rect(sx - size * 0.5f, topY, size, size), Textures.Triangle);

                GUI.color = Color.white;
            }

            bool showDistance = Settings.ShowDistance != null && Settings.ShowDistance.Value;
            float lineH = (Settings.FontSize != null ? Settings.FontSize.Value : 13) + 4f;

            float distanceLineY = topY - lineH - 2f;

            // 地点标记可以带第二行说明（任务要求条目），排在名称与距离之间
            bool hasInfo = !string.IsNullOrEmpty(target.Info);
            float infoLineY = hasInfo ? distanceLineY - lineH : 0f;

            if (!string.IsNullOrEmpty(target.Rich))
            {
                float nameLineY = hasInfo
                    ? infoLineY - lineH
                    : (showDistance ? distanceLineY - lineH : topY - lineH - 2f);
                var rect = new Rect(sx - 150f, nameLineY, 300f, lineH);

                if (Settings.ShowBackdrop != null && Settings.ShowBackdrop.Value)
                {
                    DrawBackdrop(rect, target.Plain, Textures.NameStyle, opacity);
                }

                DrawSegments(
                    rect, target,
                    Textures.NameStyle, Textures.ShadowStyle,
                    target.IsQuestLocation ? target.Color :
                    target.IsQuestItem ? Settings.QuestItemColor : Settings.NameColor,
                    opacity);
            }

            if (hasInfo)
            {
                var infoRect = new Rect(sx - 150f, infoLineY, 300f, lineH);

                if (Settings.ShowBackdrop != null && Settings.ShowBackdrop.Value)
                {
                    DrawBackdrop(infoRect, target.Info, Textures.DistanceStyle, opacity);
                }

                DrawLabel(
                    infoRect, target.Info, target.Info,
                    Textures.DistanceStyle, Textures.ShadowStyle,
                    new Color(0.86f, 0.88f, 0.92f), opacity);
            }

            if (showDistance)
            {
                string text = Mathf.RoundToInt(distance) + "m";
                var rect = new Rect(sx - 80f, distanceLineY, 160f, lineH);

                if (Settings.ShowBackdrop != null && Settings.ShowBackdrop.Value)
                {
                    DrawBackdrop(rect, text, Textures.DistanceStyle, opacity);
                }

                DrawLabel(
                    rect, text, text,
                    Textures.DistanceStyle, Textures.ShadowStyle,
                    Settings.DistanceColor, opacity);
            }
        }

        /// <summary>
        /// 撤离点 / 转移点使用"安全出口"图标（门框 + 奔跑小人）；贴图缺失时回退到字形。
        /// 任务地点（X）与路径点（&gt;）仍走字形。
        /// </summary>
        private static Texture2D ResolveLocationIcon(TargetInfo target)
        {
            if (target == null || (target.Location != LocationKind.Extract && target.Location != LocationKind.Transit))
            {
                return null;
            }

            try
            {
                return UiTextures.FromResource("exit.png");
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 地点标记：用字母/符号代替三角与类型图标。
        /// X = 任务地点、E = 撤离点（贴图缺失回退）、T = 转移点（回退）、&gt; = 路径点。
        /// </summary>
        private static void DrawLocationGlyph(TargetInfo target, float sx, float topY, float markerH,
            Color tint, float opacity)
        {
            GUIStyle style = Textures.GlyphStyle;
            if (style == null)
            {
                return;
            }

            string glyph;
            switch (target.Location)
            {
                case LocationKind.Extract:
                    glyph = "E";
                    break;
                case LocationKind.Transit:
                    glyph = "T";
                    break;
                case LocationKind.Waypoint:
                    glyph = ">";
                    break;
                default:
                    glyph = "X";
                    break;
            }

            style.fontSize = Mathf.Max(12, Mathf.RoundToInt(markerH * 0.92f));
            style.alignment = TextAnchor.MiddleCenter;

            var rect = new Rect(sx - markerH, topY, markerH * 2f, markerH);

            style.normal.textColor = new Color(0f, 0f, 0f, 0.82f * opacity);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), glyph, style);

            style.normal.textColor = tint;
            GUI.Label(rect, glyph, style);
        }

        /// <summary>
        /// 按当前页面的"标记样式"返回要画的图标：
        /// 敌人/队友 → 人形；物品（含自定义/任务物品） → 立方体；地点不参与。
        /// 返回 null 表示仍用倒三角。
        /// </summary>
        private static Texture2D ResolveStyleIcon(TargetInfo target)
        {
            try
            {
                if (target == null || target.IsQuestLocation)
                {
                    return null;
                }

                // 目标尸体：无论标记样式是简单还是标准，统一使用骷髅头图标
                if (target.IsCorpse)
                {
                    return UiTextures.FromResource("skull.png");
                }

                // 容器标记：无论物品标记样式是简单还是标准，统一使用「容器（箱子）」图标
                if (target.IsContainer)
                {
                    return UiTextures.FromResource("box.png");
                }

                bool item = target.IsQuestItem;
                string style = item
                    ? EnemyPageConfig.NormalizeMarkerStyle(ItemPageConfig.Current.MarkerStyle)
                    : EnemyPageConfig.NormalizeMarkerStyle(EnemyPageConfig.Current.MarkerStyle);

                if (style == "简单")
                {
                    return null;
                }

                return UiTextures.FromResource(item ? "box.png" : "person.png");
            }
            catch (Exception ex)
            {
                if (!_iconErrorLogged)
                {
                    _iconErrorLogged = true;
                    VisionHelperPlugin.Logger?.LogWarning("[标记] 图标样式解析失败，回退倒三角：" + ex.Message);
                }

                return null;
            }
        }

        private static bool _iconErrorLogged;

        /// <summary>
        /// 按颜色分段绘制名称行：每段用样式颜色（含 opacity），
        /// 这样整行会随标记一起渐隐（富文本 color 标签会吃掉透明度，所以不用它）。
        /// </summary>
        private static void DrawSegments(Rect rect, TargetInfo target, GUIStyle style, GUIStyle shadowStyle,
            Color fallbackColor, float opacity)
        {
            if (style == null)
            {
                return;
            }

            if (target.Segments == null || target.Segments.Count == 0)
            {
                DrawLabel(rect, target.Plain, target.Plain, style, shadowStyle, fallbackColor, opacity);
                return;
            }

            // 共享样式：临时改成左对齐后必须还原，否则会污染同帧的距离行（阴影左对齐跑偏）
            TextAnchor oldAlignment = style.alignment;
            TextAnchor oldShadowAlignment = shadowStyle != null ? shadowStyle.alignment : oldAlignment;

            style.alignment = TextAnchor.MiddleLeft;
            if (shadowStyle != null)
            {
                shadowStyle.alignment = TextAnchor.MiddleLeft;
            }

            try
            {

            float total = 0f;
            for (int i = 0; i < target.Segments.Count; i++)
            {
                total += style.CalcSize(new GUIContent(target.Segments[i].Text)).x;
            }

            float x = rect.center.x - total * 0.5f;

            for (int i = 0; i < target.Segments.Count; i++)
            {
                TargetInfo.LabelSegment segment = target.Segments[i];
                float width = style.CalcSize(new GUIContent(segment.Text)).x;
                var segmentRect = new Rect(x, rect.y, width + 2f, rect.height);

                if (shadowStyle != null)
                {
                    shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f * opacity);
                    GUI.Label(new Rect(segmentRect.x + 1f, segmentRect.y + 1f, segmentRect.width,
                        segmentRect.height), segment.Text, shadowStyle);
                }

                style.normal.textColor = new Color(segment.Color.r, segment.Color.g, segment.Color.b, opacity);
                GUI.Label(segmentRect, segment.Text, style);

                x += width;
            }

            }
            finally
            {
                style.alignment = oldAlignment;
                if (shadowStyle != null)
                {
                    shadowStyle.alignment = oldShadowAlignment;
                }
            }
        }

        private static void DrawLabel(Rect rect, string richText, string plainText, GUIStyle style,
            GUIStyle shadowStyle, Color color, float opacity)
        {
            style.normal.textColor = new Color(color.r, color.g, color.b, opacity);

            if (shadowStyle != null)
            {
                shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f * opacity);
                GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), plainText, shadowStyle);
            }

            GUI.Label(rect, richText, style);
        }

        private static void DrawBackdrop(Rect rect, string plainText, GUIStyle style, float opacity)
        {
            if (Textures.White == null || string.IsNullOrEmpty(plainText))
            {
                return;
            }

            Vector2 size = style.CalcSize(new GUIContent(plainText));
            var box = new Rect(
                rect.center.x - size.x * 0.5f - 4f,
                rect.y + (rect.height - size.y) * 0.5f - 2f,
                size.x + 8f,
                size.y + 4f);

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.45f * opacity);
            GUI.DrawTexture(box, Textures.White);
            GUI.color = old;
        }

        internal static bool IsGlyphStyle()
        {
            try
            {
                string value = Settings.MarkerStyle != null ? Settings.MarkerStyle.Value : null;
                return value != null && value.Trim().Equals("Glyph", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>物品标记预览用的示例目标。</summary>
        internal static TargetInfo CreateItemDemoTarget()
        {
            var target = new TargetInfo
            {
                Id = "previewItem",
                Kind = FactionKind.Scav,
                Color = Settings.QuestItemColor,
                Name = "TYPE NAME",
                IsQuestItem = true,
                IsQuestLocation = false
            };

            MarkerBehaviour.BuildItemLabels(target);
            return target;
        }

        /// <summary>构造一个用于预览的示例目标（跟随当前配置的文字开关与阵营颜色）。</summary>
        internal static TargetInfo CreateDemoTarget()
        {
            var target = new TargetInfo
            {
                Id = "preview",
                Kind = FactionKind.Scav,
                Color = EnemyPageConfig.FactionColor(FactionKind.Scav, Settings.ColorOf(FactionKind.Scav)),
                FactionLabel = EnemyClassifier.DisplayLabel("SCAV"),
                Name = "TEST",
                Teammate = false,
                IsQuestItem = false,
                IsQuestLocation = false
            };

            MarkerBehaviour.BuildEnemyLabels(target, false);
            return target;
        }
    }
}
