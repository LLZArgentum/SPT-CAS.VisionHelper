using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 颜色配置项的自定义绘制：输入框 + 实时色块 + 点击色块展开的预设调色板。
    ///
    /// 行为（与需求对应）：
    ///   · 输入框内容变化时，色块**立刻**按当前文本预览，不必先提交；
    ///   · 合法值（#RRGGBB / RRGGBB / #AARRGGBB）在回车或失焦时写回配置并规范化成大写 #RRGGBB；
    ///   · 格式不正确时**把设置值重置**为上一个有效值（没有则用该项默认值），
    ///     输入框同步改回，色块闪红 × 并写一条警告日志；
    ///   · **点击色块**在该项下方展开预设调色板（12 个颜色方格，6×2），点格子立即生效并收起；
    ///     再次点色块或按 Esc 收起。
    ///
    /// 为什么不用浮动窗口：CustomDrawer 是在 ConfigurationManager 的**水平行内**被调用的，
    ///   在这里创建 GUI.Window 会把窗口控件塞进正在布局的横向组，容易把整个面板画崩。
    ///   展开式调色板只是在本行内多画一个纵向组，布局由 ConfigurationManager 自己处理，最稳。
    ///
    /// ⚠ 布局安全：任何异常都会让 GUILayout 分组不平衡，把整个配置面板画崩，
    ///   所以 Begin/End 成对写在 finally 里，异常只降级成普通输入框。
    /// </summary>
    internal static class ColorDrawer
    {
        private const float TextWidth = 88f;
        private const float SwatchSize = 20f;
        private const int MaxLength = 9; // #AARRGGBB 的最长长度

        /// <summary>预设调色板（点色块展开）。要换配色只改这里即可。</summary>
        private static readonly string[] Presets =
        {
            // 红 → 黄
            "#FF4D4D", "#FF7A3C", "#FF9430", "#FFB13D", "#FFD64D", "#F2F05A", "#C0FF3D", "#8CFF4D",
            // 绿 → 青
            "#4DFF88", "#2EE6A6", "#33E0FF", "#4AC8FF", "#4AA3FF", "#6E8CFF", "#8A6EFF", "#B070FF",
            // 紫 → 中性
            "#D46EFF", "#FF3FD2", "#FF6E9C", "#FFFFFF", "#D9DEE5", "#9AA7B4", "#5C6670", "#66E0FF"
        };

        private const int PresetColumns = 8;
        private const float PresetCell = 22f;
        private const float PresetGap = 3f;

        private static readonly Color InvalidColor = new Color(0.55f, 0.12f, 0.12f);

        private static readonly Dictionary<ConfigEntryBase, EntryState> States =
            new Dictionary<ConfigEntryBase, EntryState>();

        private static Texture2D _whiteTexture;
        private static GUIStyle _swatchStyle;
        private static GUIStyle _swatchButtonStyle;
        private static GUIStyle _presetButtonStyle;
        private static GUIStyle _hintStyle;
        private static GUIStyle _paletteLabelStyle;
        private static GUIStyle _palettePanelStyle;
        private static float _lastErrorLogAt;
        private static bool _loggedActivation;

        // 调色板状态：同一时间只展开一个
        private static ConfigEntryBase _paletteOwner;

        // 延迟到下一帧开头执行的动作（避免同一帧中途改布局导致 Layout/Repaint 不一致）
        private static ConfigEntryBase _pendingToggle;
        private static ConfigEntryBase _pendingSelectEntry;
        private static string _pendingSelectHex;

        private sealed class EntryState
        {
            internal string Buffer = "#FFFFFF";
            internal string LastValid = "#FFFFFF";
            internal bool WasFocused;
            internal float ErrorUntil;
        }

        /// <summary>ConfigurationManager 的 CustomDrawer 入口。</summary>
        internal static void Draw(ConfigEntryBase entry)
        {
            if (entry == null)
            {
                return;
            }

            // 调色板的展开/收起/选色都延迟到下一帧开头执行：
            // 在 MouseUp 那一帧的中途改状态会让 Layout / Repaint 画出的控件数量不一致。
            ApplyPending();

            EntryState state;
            try
            {
                state = GetState(entry);
            }
            catch (Exception ex)
            {
                LogError(ex);
                return;
            }

            if (!_loggedActivation)
            {
                _loggedActivation = true;
                VisionHelperPlugin.LogSource?.LogInfo(
                    "[颜色] 配置面板的颜色控件已启用（输入框 + 实时色块 + 点击色块展开预设）");
            }

            bool paletteOpen = ReferenceEquals(_paletteOwner, entry);

            // Esc 收起（放在画控件之前，避免影响布局）
            if (paletteOpen && Event.current != null &&
                Event.current.type == EventType.KeyDown &&
                Event.current.keyCode == KeyCode.Escape)
            {
                ClosePalette();
                paletteOpen = false;
            }

            bool rowStarted = false;
            bool columnStarted = false;

            try
            {
                EnsureStyles();

                // 纵向列：正常时只有一行；展开调色板时在下面多一块网格。
                GUILayout.BeginVertical();
                columnStarted = true;

                GUILayout.BeginHorizontal();
                rowStarted = true;

                string controlName = ControlName(entry);

                // 外部改动（面板的"重置默认"按钮、手改配置文件后重载）同步回输入框
                string stored = entry.BoxedValue as string ?? string.Empty;
                bool focusedNow = GUI.GetNameOfFocusedControl() == controlName;

                if (!focusedNow && !state.WasFocused &&
                    !string.Equals(stored, state.Buffer, StringComparison.OrdinalIgnoreCase))
                {
                    state.Buffer = stored;
                    string normalized;
                    if (ColorHex.TryNormalize(stored, out normalized))
                    {
                        state.LastValid = normalized;
                    }
                }

                GUI.SetNextControlName(controlName);
                string typed = GUILayout.TextField(
                    state.Buffer ?? string.Empty,
                    GUILayout.Width(TextWidth),
                    GUILayout.Height(20f));

                if (typed.Length > MaxLength)
                {
                    typed = typed.Substring(0, MaxLength);
                }

                if (!string.Equals(typed, state.Buffer, StringComparison.Ordinal))
                {
                    state.Buffer = typed;
                }

                bool focused = GUI.GetNameOfFocusedControl() == controlName;

                // ---- 输入已构成完整合法颜色时立即生效 ----
                // 注意：不在这里改写输入框文本（否则光标会跳），只在失焦/回车时规范化。
                string live;
                if (focused && ColorHex.TryNormalize(state.Buffer, out live))
                {
                    state.LastValid = live;
                    state.ErrorUntil = 0f;
                    Apply(entry, live);
                }

                // ---- 实时预览色块（可点击，展开预设调色板）----
                Color preview;
                bool valid = ColorHex.TryParse(state.Buffer, out preview);

                string tooltip = valid
                    ? "当前 " + ColorHex.Format(preview) + "　点击选择预设颜色，输入框可手动修改"
                    : "颜色格式不正确（应为 #RRGGBB），失焦后会自动重置";

                Color oldColor = GUI.color;
                GUI.color = valid ? preview : InvalidColor;
                bool swatchClicked = GUILayout.Button(
                    new GUIContent(string.Empty, tooltip),
                    _swatchButtonStyle,
                    GUILayout.Width(SwatchSize),
                    GUILayout.Height(SwatchSize));
                GUI.color = oldColor;

                if (swatchClicked)
                {
                    _pendingToggle = entry;
                }

                bool showError = Time.realtimeSinceStartup < state.ErrorUntil;

                // ⚠ IMGUI 的硬性要求：Layout 与 Repaint 两个阶段画的控件数量必须一致，
                //   所以这个位置**恒定**画一个标签，只切换内容/颜色，而不是有错才画。
                GUILayout.Label(
                    new GUIContent(
                        showError ? "×" : string.Empty,
                        showError ? "颜色格式不正确，已重置为 " + state.LastValid : string.Empty),
                    _hintStyle,
                    GUILayout.Width(14f));

                // ---- 提交：回车或失焦 ----
                bool enter = focused &&
                             Event.current != null &&
                             Event.current.type == EventType.KeyDown &&
                             (Event.current.keyCode == KeyCode.Return ||
                              Event.current.keyCode == KeyCode.KeypadEnter);

                bool blur = state.WasFocused && !focused;

                if (enter || blur)
                {
                    Commit(entry, state);
                }

                state.WasFocused = focused;

                // ---- 预设调色板（展开在本行下方）----
                if (paletteOpen)
                {
                    DrawPaletteInline(entry, state);
                }
            }
            catch (Exception ex)
            {
                LogError(ex);
                ClosePalette();
                Fallback(entry);
            }
            finally
            {
                if (rowStarted)
                {
                    try
                    {
                        GUILayout.EndHorizontal();
                    }
                    catch
                    {
                        // 已经不平衡时忽略：下一次 OnGUI 会重新开始
                    }
                }

                if (columnStarted)
                {
                    try
                    {
                        GUILayout.EndVertical();
                    }
                    catch
                    {
                        // 同上
                    }
                }
            }
        }

        // ------------------------------------------------------------------ 调色板

        private static void ClosePalette()
        {
            _paletteOwner = null;
        }

        /// <summary>画预设网格（展开在本行下方）。</summary>
        private static void DrawPaletteInline(ConfigEntryBase entry, EntryState state)
        {
            GUILayout.BeginVertical(_palettePanelStyle);

            for (int i = 0; i < Presets.Length; i++)
            {
                if (i % PresetColumns == 0)
                {
                    GUILayout.BeginHorizontal();
                }

                string hex = Presets[i];

                Color color;
                if (!ColorHex.TryParse(hex, out color))
                {
                    color = Color.magenta;
                }

                Color old = GUI.color;
                GUI.color = color;

                if (GUILayout.Button(
                        new GUIContent(string.Empty, hex),
                        _presetButtonStyle,
                        GUILayout.Width(PresetCell),
                        GUILayout.Height(PresetCell)))
                {
                    SelectPreset(entry, state, hex);
                }

                GUI.color = old;

                if (i % PresetColumns == PresetColumns - 1 || i == Presets.Length - 1)
                {
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.Label("点方格应用　·　再次点色块或按 Esc 收起", _paletteLabelStyle);

            GUILayout.EndVertical();
        }

        private static void SelectPreset(ConfigEntryBase entry, EntryState state, string hex)
        {
            string normalized;
            if (!ColorHex.TryNormalize(hex, out normalized))
            {
                return;
            }

            state.Buffer = normalized;
            state.LastValid = normalized;
            state.ErrorUntil = 0f;

            // 实际写入与收起放到下一帧开头（见 ApplyPending），避免同一帧中途改布局
            _pendingSelectEntry = entry;
            _pendingSelectHex = normalized;
        }

        private static void ApplyPending()
        {
            bool selected = false;

            if (_pendingSelectEntry != null && _pendingSelectHex != null)
            {
                ConfigEntryBase target = _pendingSelectEntry;
                string hex = _pendingSelectHex;

                _pendingSelectEntry = null;
                _pendingSelectHex = null;

                Apply(target, hex);
                selected = true;

                if (ReferenceEquals(_paletteOwner, target))
                {
                    _paletteOwner = null;
                }
            }

            if (!selected && _pendingToggle != null)
            {
                ConfigEntryBase target = _pendingToggle;
                _pendingToggle = null;

                _paletteOwner = ReferenceEquals(_paletteOwner, target) ? null : target;
            }
        }

        // ------------------------------------------------------------------ 提交

        private static void Commit(ConfigEntryBase entry, EntryState state)
        {
            string text = (state.Buffer ?? string.Empty).Trim();

            string normalized;
            if (ColorHex.TryNormalize(text, out normalized))
            {
                // 合法：规范化成大写 #RRGGBB（输入时不改写，避免光标跳动）
                state.Buffer = normalized;
                state.LastValid = normalized;
                state.ErrorUntil = 0f;
                Apply(entry, normalized);
                return;
            }

            // 格式不正确：重置为上一个有效值；没有就退回该项默认值
            string reset;
            if (!ColorHex.TryNormalize(state.LastValid, out reset))
            {
                if (!ColorHex.TryNormalize(entry.DefaultValue as string, out reset))
                {
                    reset = "#FFFFFF";
                }
            }

            state.Buffer = reset;
            state.LastValid = reset;
            state.ErrorUntil = Time.realtimeSinceStartup + 3f;

            Apply(entry, reset);

            VisionHelperPlugin.LogSource?.LogWarning(
                $"[颜色] \"{text}\" 格式不正确（应为 #RRGGBB），已重置为 {reset}：" +
                $"{entry.Definition.Section} / {entry.Definition.Key}");
        }

        private static void Apply(ConfigEntryBase entry, string value)
        {
            string current;
            try
            {
                current = entry.BoxedValue as string;
            }
            catch
            {
                current = null;
            }

            if (string.Equals(current, value, StringComparison.Ordinal))
            {
                return;
            }

            entry.BoxedValue = value;

            try
            {
                ConfigFile file = entry.ConfigFile;
                if (file != null)
                {
                    file.Save();
                }
            }
            catch (Exception ex)
            {
                LogError(ex);
            }
        }

        // ------------------------------------------------------------------ 资源

        private static EntryState GetState(ConfigEntryBase entry)
        {
            EntryState state;
            if (States.TryGetValue(entry, out state))
            {
                return state;
            }

            state = new EntryState();

            string stored = entry.BoxedValue as string ?? string.Empty;
            state.Buffer = stored.Trim();

            string normalized;
            if (!ColorHex.TryNormalize(stored, out normalized))
            {
                if (!ColorHex.TryNormalize(entry.DefaultValue as string, out normalized))
                {
                    normalized = "#FFFFFF";
                }
            }

            state.LastValid = normalized;

            States[entry] = state;
            return state;
        }

        private static void EnsureStyles()
        {
            if (_swatchStyle != null)
            {
                return;
            }

            _whiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _whiteTexture.hideFlags = HideFlags.HideAndDontSave;
            _whiteTexture.SetPixel(0, 0, Color.white);
            _whiteTexture.Apply();

            _swatchStyle = new GUIStyle
            {
                margin = new RectOffset(4, 4, 1, 1),
                padding = new RectOffset(0, 0, 0, 0)
            };
            _swatchStyle.normal.background = _whiteTexture;

            // 可点击的色块：白底 + GUI.color 染色，hover/active 用同样贴图，避免默认皮肤盖住颜色
            _swatchButtonStyle = new GUIStyle(_swatchStyle)
            {
                border = new RectOffset(1, 1, 1, 1)
            };
            _swatchButtonStyle.hover.background = _whiteTexture;
            _swatchButtonStyle.active.background = _whiteTexture;
            _swatchButtonStyle.focused.background = _whiteTexture;

            _presetButtonStyle = new GUIStyle
            {
                margin = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(0, 0, 0, 0),
                border = new RectOffset(1, 1, 1, 1)
            };
            _presetButtonStyle.normal.background = _whiteTexture;
            _presetButtonStyle.hover.background = _whiteTexture;
            _presetButtonStyle.active.background = _whiteTexture;

            GUIStyle basis = GUI.skin != null ? GUI.skin.label : new GUIStyle();
            _hintStyle = new GUIStyle(basis)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter
            };
            _hintStyle.normal.textColor = new Color(1f, 0.35f, 0.35f);

            _palettePanelStyle = new GUIStyle(GUI.skin != null ? GUI.skin.box : new GUIStyle())
            {
                padding = new RectOffset(6, 6, 6, 6),
                margin = new RectOffset(0, 0, 2, 2)
            };

            _paletteLabelStyle = new GUIStyle(basis)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft
            };
            _paletteLabelStyle.normal.textColor = new Color(0.75f, 0.75f, 0.75f);
        }

        private static string ControlName(ConfigEntryBase entry)
        {
            // 同一面板里每条配置的控件名必须唯一，否则焦点会在多项之间串
            ConfigDefinition definition = entry.Definition;
            return "sll_em_color_" + (definition != null ? definition.Section + "_" + definition.Key : entry.GetHashCode().ToString());
        }

        /// <summary>绘制失败时的降级方案：普通输入框，至少不丢功能。</summary>
        private static void Fallback(ConfigEntryBase entry)
        {
            try
            {
                string current = entry.BoxedValue as string ?? string.Empty;
                string typed = GUILayout.TextField(current, GUILayout.Width(TextWidth));
                if (!string.Equals(typed, current, StringComparison.Ordinal))
                {
                    entry.BoxedValue = typed;
                }
            }
            catch
            {
                // 连降级都失败就什么也不画
            }
        }

        private static void LogError(Exception ex)
        {
            float now = Time.realtimeSinceStartup;
            if (now - _lastErrorLogAt < 10f)
            {
                return;
            }

            _lastErrorLogAt = now;
            VisionHelperPlugin.LogSource?.LogError("[颜色] 颜色控件绘制失败（10 秒内不再重复）：" + ex);
        }
    }
}
