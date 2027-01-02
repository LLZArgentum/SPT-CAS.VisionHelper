using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 自动配置界面（IMGUI 自绘）。
    ///
    /// 尺寸：设计基准 900x560，整体缩放 = min(屏幕宽/1920, 屏幕高/1080) * 1.5。
    /// 页面：0 详细信息 / 1 画面标记（母页）/ 2 敌人/队友标记（子页）；
    ///       子页通过左侧"回到上一页"返回母页。
    /// 动画：开关 0.15s 补间；打开 0.35s 渐显；关闭 0.5s 渐隐。
    /// </summary>
    internal static partial class VisionHelperUi
    {
        private const float DesignW = 900f;
        private const float DesignH = 560f;
        private const float BaseScale = 1.5f;
        private const float CloseFadeSeconds = 0.5f;
        private const float OpenFadeSeconds = 0.35f;
        private const float ToggleAnimSeconds = 0.15f;
        private const float TooltipDelay = 0.55f;

        private const int PageDetails = 0;
        private const int PageMarker = 1;
        private const int PageEnemy = 2;
        private const int PagePlace = 3;
        private const int PageItem = 4;
        private const int PageEnemyPreset = 5;

        // ------------------------------------------------------------------ 配色

        // 设计令牌：A · 精密控制台（见 docs/ui-redesign/rewrite-kit/04_DESIGN_TOKENS.json）
        internal static readonly Color Accent = new Color(0.718f, 0.890f, 0.416f);       // #B7E36A
        internal static readonly Color AccentInk = new Color(0.090f, 0.129f, 0.039f);    // #17210A
        internal static readonly Color AccentSoft = new Color(0.718f, 0.890f, 0.416f, 0.11f);

        private static readonly Color WindowBg = new Color(0.043f, 0.055f, 0.067f);      // #0B0E11 canvas
        private static readonly Color SidebarBg = new Color(0.067f, 0.086f, 0.102f);     // #11161A rail
        private static readonly Color PanelBg = new Color(0.075f, 0.094f, 0.114f);       // #13181D surface
        private static readonly Color Surface2 = new Color(0.098f, 0.122f, 0.145f);      // #191F25
        private static readonly Color Surface3 = new Color(0.133f, 0.165f, 0.192f);      // #222A31
        private static readonly Color HeaderBg = new Color(0.059f, 0.075f, 0.090f);      // #0F1317
        private static readonly Color AppLine = new Color(0.165f, 0.196f, 0.227f);       // #2A323A
        private static readonly Color Divider = new Color(0.161f, 0.192f, 0.224f);       // #293139 border
        private static readonly Color TextPrimary = new Color(0.949f, 0.961f, 0.969f);   // #F2F5F7
        private static readonly Color TextSecondary = new Color(0.596f, 0.639f, 0.678f); // #98A3AD muted
        private static readonly Color TextFaint = new Color(0.408f, 0.451f, 0.494f);     // #68737E faint
        private static readonly Color Success = new Color(0.435f, 0.812f, 0.592f);       // #6FCF97
        private static readonly Color Warning = new Color(0.941f, 0.702f, 0.353f);       // #F0B35A
        private static readonly Color Danger = new Color(0.937f, 0.420f, 0.420f);        // #EF6B6B
        private static readonly Color HoverBg = new Color(1f, 1f, 1f, 0.06f);
        private static readonly Color LinkColor = new Color(0.718f, 0.890f, 0.416f);     // #B7E36A
        private static readonly Color BadgeBg = new Color(1f, 1f, 1f, 0.07f);
        private static readonly Color ControBg = new Color(0.098f, 0.122f, 0.145f);      // #191F25 surface2
        private static readonly Color TrackOff = new Color(0.133f, 0.165f, 0.192f);      // #222A31
        private static readonly Color KnobOff = new Color(0.596f, 0.639f, 0.678f);       // #98A3AD
        private static readonly Color WallColor = new Color(0.32f, 0.35f, 0.40f);
        private static readonly Color GroundColor = new Color(0.20f, 0.22f, 0.24f);

        // ------------------------------------------------------------------ 状态

        internal static bool IsOpen;

        /// <summary>正在录制热键：此期间界面自身的开关键不应触发，避免"按下即关闭"。</summary>
        internal static bool IsCapturingKey => _capturingKeyId != null;

        private static float _scale = BaseScale;
        private static float _fade = 1f;
        private static bool _closing;
        private static float _closeAt;
        private static bool _opening;
        private static float _openAt;

        private static Rect _window = new Rect(-1f, -1f, DesignW * BaseScale, DesignH * BaseScale);
        private static bool _positioned;
        private static int _page = PageDetails;

        private static readonly List<int> History = new List<int>(8);

        private static bool _dragging;
        private static Vector2 _dragOffset;

        private static int _hoverCandidate = -1;
        private static bool _hoverAny;
        private static float _hoverStart;
        private static string _tooltip;
        private static Vector2 _tooltipPos;

        private static string _capturingKeyId;
        private static string _dropdownId;
        private static Rect _dropdownAnchor;
        private static string[] _dropdownOptions;
        private static Action<string> _dropdownApply;
        private static Func<string, bool> _dropdownCanSelect;
        private static bool _refreshInvalid;
        private static float _previewEpoch;
        private static float _captureEndedAt = -10f;
        private static float _lastErrorLogAt = -10f;
        private static bool _savedCursorVisible;
        private static CursorLockMode _savedCursorLock;
        private static int _previewTick = -1;
        private static float _previewMarkerX;
        private static float _previewMarkerY;
        private static bool _previewMarkerHidden;
        private static bool _inputBlocked;
        private static string _previewKey;
        private static string _refreshBuffer;
        private static bool _refreshExpanded = true;

        // 标记样式行的说明气泡（点 (?) 开 / 再点关）
        private static bool _styleTipOpen;

        // 页面内容滚动：组原点 X 固定为 0（X 不平移），只用 Y 基准做偏移
        private static float _enemyScroll;
        private static Rect _scrollViewport;
        private static bool _scrollActive;
        private static bool _scrollDragging;
        private static float _scrollGrab;

        private static readonly Dictionary<string, float> ToggleAnim = new Dictionary<string, float>(StringComparer.Ordinal);
        private static readonly Dictionary<string, GUIStyle> Styles = new Dictionary<string, GUIStyle>(StringComparer.Ordinal);
        private static readonly List<Action> UndoStack = new List<Action>(32);
        private static readonly Dictionary<string, GUIStyle> DemoStyles = new Dictionary<string, GUIStyle>(StringComparer.Ordinal);

        private static readonly string[] RailTooltips =
        {
            "画面标记",
            "撤销操作",
            "回到上一页",
            "关闭页面",
            "详细信息",
            "辅助HUD"
        };

        private static Texture2D _windowTexture;
        private static Texture2D _sidebarTexture;
        private static int _textureWidth;
        private static int _textureHeight;

        // ------------------------------------------------------------------ 尺寸换算

        private static float W => DesignW * _scale;
        private static float H => DesignH * _scale;
        private static float RailW => U(56f);
        private static float ContentX => U(88f);
        private static float RightPad => U(44f);
        private static float RailIcon => U(22f);

        private static float U(float value)
        {
            return value * _scale;
        }

        private static int UInt(float value)
        {
            return Mathf.RoundToInt(value * _scale);
        }

        private static Color C(Color color)
        {
            return new Color(color.r, color.g, color.b, color.a * _fade);
        }

        private static Color FadeColor(Color color)
        {
            return new Color(color.r, color.g, color.b, color.a * _fade);
        }

        // ------------------------------------------------------------------ 开关

        private static bool _prewarmed;

        /// <summary>
        /// 首次打开界面会卡一下：字体是运行时从系统字体创建的动态字体，
        /// 图标 PNG 需要解码成 Texture2D，预览还要初始化战局标记用的 Textures。
        /// 这里在进入战局/加载阶段先做一次，把卡顿从"首次打开"挪到加载时。
        /// </summary>
        internal static void Prewarm()
        {
            if (_prewarmed)
            {
                return;
            }

            _prewarmed = true;

            try
            {
                for (int size = 9; size <= 24; size++)
                {
                    UiFonts.Get(size);
                }

                UiFonts.Get(46);

                UiTextures.White?.name.ToString();
                UiTextures.IconLogo();
                UiTextures.IconMarker();
                UiTextures.IconUndo();
                UiTextures.IconBack();
                UiTextures.IconClose();
                UiTextures.IconInfo();

                UiTextures.FromResource("io.png");
                UiTextures.FromResource("beta.png");
                UiTextures.FromResource("person.png");
                UiTextures.FromResource("flag.png");
                UiTextures.FromResource("box.png");
                UiTextures.FromResource("circle.png");
                UiTextures.FromResource("refresh.png");
                UiTextures.FromResource("occlusion.png");
                UiTextures.FromResource("chevron-up.png");
                UiTextures.FromResource("chevron-down.png");
                UiTextures.IconAssist();
                UiTextures.IconCheck();
                UiTextures.FromResource("hud.png");
                UiTextures.FromResource("pill.png");
                UiTextures.FromResource("check.png");
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[界面] 预热失败（不影响使用）：" + ex.Message);
            }
        }

        internal static void Toggle()
        {
            _styleTipOpen = false;

            if (IsOpen)
            {
                BeginClose();
            }
            else
            {
                IsOpen = true;
                _closing = false;
                _opening = true;
                _openAt = Time.unscaledTime;
                _fade = 0f;
                UndoStack.Clear();
                PresetUndoStack.Clear();
                ItemPresetUndoStack.Clear();
                ColorUndoStack.Clear();
                ColorModalOpen = false;
                AddItemModalOpen = false;
                QueryWindowOpen = false;
                QuerySettingsOpen = false;
                RequiredQuestManagerOpen = false;

                MarkerBehaviour.EnsureMarkerVisible();

                _savedCursorVisible = Cursor.visible;
                _savedCursorLock = Cursor.lockState;
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;

                CenterWindow();
            }
        }

        internal static void Close()
        {
            BeginClose();
        }

        private static void RecordUndo(Action revert)
        {
            if (revert != null)
            {
                UndoStack.Add(revert);
            }
        }

        private static void Undo()
        {
            if (UndoStack.Count == 0)
            {
                return;
            }

            Action revert = UndoStack[UndoStack.Count - 1];
            UndoStack.RemoveAt(UndoStack.Count - 1);

            try
            {
                revert();
                VisionHelperPlugin.Logger?.LogInfo("[界面] 撤销一步，剩余 " + UndoStack.Count);
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[界面] 撤销失败：" + ex.Message);
            }
        }

        private static void BeginClose()
        {
            if (!IsOpen || _closing)
            {
                return;
            }

            _closing = true;
            _closeAt = Time.unscaledTime;
            CancelPositionEdit();
        }

        private static void FinishClose()
        {
            IsOpen = false;
            _closing = false;
            _fade = 1f;
            _dragging = false;
            _hoverCandidate = -1;
            _capturingKeyId = null;
            if (QueryWindowOpen)
            {
                CloseQueryWindow();
            }

            if (RequiredQuestManagerOpen)
            {
                CloseRequiredQuestManager();
            }

            CancelPositionEdit();

            Cursor.visible = _savedCursorVisible;
            Cursor.lockState = _savedCursorLock;
        }

        private static void UpdateScale()
        {
            float byWidth = Screen.width / 1920f;
            float byHeight = Screen.height / 1080f;
            _scale = Mathf.Clamp(Mathf.Min(byWidth, byHeight) * BaseScale, 0.85f, BaseScale);
        }

        private static void CenterWindow()
        {
            _window = new Rect(
                Mathf.Clamp((Screen.width - W) * 0.5f, 0f, Mathf.Max(0f, Screen.width - W)),
                Mathf.Clamp((Screen.height - H) * 0.5f, 0f, Mathf.Max(0f, Screen.height - H)),
                W,
                H);
            _positioned = true;
        }

        // ------------------------------------------------------------------ 导航

        private static void Navigate(int page)
        {
            if (_page == page)
            {
                return;
            }

            History.Add(_page);
            _page = page;
            _dropdownId = null;
            _previewKey = null;
            _styleTipOpen = false;
            ColorModalOpen = false;
            AddItemModalOpen = false;
            RequiredQuestManagerOpen = false;

            if (page == PageEnemyPreset)
            {
                _presetScroll = 0f;
            }

            if (page == PageItemCustom)
            {
                _itemSearch = string.Empty;
                _customFilter = string.Empty;
                _customScroll = 0f;
            }
        }

        private static void Back()
        {
            if (History.Count == 0)
            {
                return;
            }

            _page = History[History.Count - 1];
            History.RemoveAt(History.Count - 1);
            _dropdownId = null;
        }

        // ------------------------------------------------------------------ 绘制

        internal static void Draw()
        {
            if (!IsOpen || Event.current == null)
            {
                return;
            }

            int oldDepth = GUI.depth;
            Color oldColor = GUI.color;
            GUI.depth = -10;

            try
            {
                UpdateScale();

                if (!_positioned)
                {
                    CenterWindow();
                }

                if (_opening)
                {
                    _fade = Mathf.Clamp01((Time.unscaledTime - _openAt) / OpenFadeSeconds);
                    if (_fade >= 1f)
                    {
                        _opening = false;
                    }
                }

                if (_closing)
                {
                    _fade = Mathf.Clamp01(1f - (Time.unscaledTime - _closeAt) / CloseFadeSeconds);
                    if (_fade <= 0f)
                    {
                        FinishClose();
                        return;
                    }
                }

                _hoverAny = false;
                _inputBlocked = _dropdownId != null || ColorModalOpen || AddItemModalOpen || QueryWindowOpen
                                || RequiredQuestManagerOpen;

                if (!_closing)
                {
                    Cursor.visible = true;
                    Cursor.lockState = CursorLockMode.None;
                }

                // 显示位置配置模式：隐藏主窗口，只绘制可拖动的示例 HUD 与顶部黑色浮动条
                if (_positionEditActive)
                {
                    Event curEvent = Event.current;
                    if (curEvent != null && curEvent.type == EventType.KeyDown && curEvent.keyCode == KeyCode.Escape)
                    {
                        CancelPositionEdit();
                        curEvent.Use();
                        return;
                    }

                    DrawPositionEditorOverlay();
                    return;
                }

                // 预览窗跟随"强制刷新热键"：按下即重置演示节拍
                if (!_closing && _capturingKeyId == null)
                {
                    KeyCode previewRefreshKey = EnemyPageConfig.ParseKey(EnemyPageConfig.Current.RefreshHotkey);
                    if (previewRefreshKey != KeyCode.None && Input.GetKeyDown(previewRefreshKey))
                    {
                        _previewEpoch = Time.unscaledTime;
                        _previewKey = null;
                        _previewTick = -1;
                    }

                    KeyCode itemPreviewKey = EnemyPageConfig.ParseKey(ItemPageConfig.Current.RefreshHotkey);
                    if (itemPreviewKey != KeyCode.None && Input.GetKeyDown(itemPreviewKey))
                    {
                        _itemPreviewEpoch = Time.unscaledTime;
                        _itemPreviewKey = null;
                    }
                }

                if (_capturingKeyId != null)
                {
                    HandleKeyCaptureByInput();
                }
                else if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape
                    && Time.unscaledTime - _captureEndedAt > 0.25f)
                {
                    if (RequiredQuestManagerOpen)
                    {
                        CloseRequiredQuestManager();
                        Event.current.Use();
                    }
                    else if (QueryWindowOpen)
                    {
                        HandleQueryEscape();
                        Event.current.Use();
                    }
                    else if (ColorModalOpen)
                    {
                        CloseColorModal();
                        Event.current.Use();
                    }
                    else if (AddItemModalOpen)
                    {
                        CloseAddItemModal();
                        Event.current.Use();
                    }
                    else
                    {
                        BeginClose();
                    }
                }

                if (!_closing)
                {
                    HandleDrag();
                }

                DrawWindowBackground();
                DrawSidebar();
                DrawContent();
                _drawingOverlay = ColorModalOpen || AddItemModalOpen || QueryWindowOpen || RequiredQuestManagerOpen;
                DrawColorModal();
                DrawAddItemModal();
                DrawQueryOverlay();
                DrawRequiredQuestOverlay();
                DrawTooltip();
                _drawingOverlay = false;

                if (!_hoverAny)
                {
                    _hoverCandidate = -1;
                }
            }
            catch (Exception ex)
            {
                if (Time.unscaledTime - _lastErrorLogAt > 5f)
                {
                    _lastErrorLogAt = Time.unscaledTime;
                    VisionHelperPlugin.Logger?.LogError("[界面] 绘制失败：" + ex);
                }
            }
            finally
            {
                _drawingOverlay = false;
                GUI.color = oldColor;
                GUI.depth = oldDepth;
            }
        }

        private static readonly KeyCode[] CapturableKeys = BuildCapturableKeys();

        private static KeyCode[] BuildCapturableKeys()
        {
            var list = new List<KeyCode>(256);
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
            {
                if (key == KeyCode.None)
                {
                    continue;
                }

                if (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6)
                {
                    continue;
                }

                list.Add(key);
            }

            return list.ToArray();
        }

        /// <summary>
        /// 用 Input 轮询录制按键：IMGUI 的 KeyDown 事件在部分场景收不到，
        /// 这里直接读当前帧按下的键（Esc = 未定义）。
        /// </summary>
        private static void HandleKeyCaptureByInput()
        {
            if (!Input.anyKeyDown || Event.current == null)
            {
                return;
            }

            string captured = null;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                captured = "None";
            }
            else
            {
                for (int i = 0; i < CapturableKeys.Length; i++)
                {
                    if (Input.GetKeyDown(CapturableKeys[i]))
                    {
                        captured = CapturableKeys[i].ToString();
                        break;
                    }
                }
            }

            if (captured == null)
            {
                return;
            }

            EnemyPageConfig config = EnemyPageConfig.Current;
            string configId = _capturingKeyId;

            if (configId == "enemy")
            {
                string oldKey = config.EnemyHotkey;
                RecordUndo(() => { config.EnemyHotkey = oldKey; config.Save(); });
                config.EnemyHotkey = captured;
            }
            else if (configId == "refresh")
            {
                string oldKey = config.RefreshHotkey;
                RecordUndo(() => { config.RefreshHotkey = oldKey; config.Save(); });
                config.RefreshHotkey = captured;
            }
            else if (configId == "master")
            {
                KeyCode oldKey = Settings.MasterHotkey.Value;
                RecordUndo(() => Settings.MasterHotkey.Value = oldKey);
                Settings.MasterHotkey.Value = captured == "None" ? KeyCode.None : EnemyPageConfig.ParseKey(captured);
            }
            else if (configId == "ui")
            {
                KeyCode oldKey = Settings.UiHotkey.Value;
                RecordUndo(() => Settings.UiHotkey.Value = oldKey);
                Settings.UiHotkey.Value = captured == "None" ? KeyCode.None : EnemyPageConfig.ParseKey(captured);
            }
            else if (configId == "itemHotkey" || configId == "itemRefresh")
            {
                ItemPageConfig itemConfig = ItemPageConfig.Current;

                if (configId == "itemHotkey")
                {
                    string oldKey = itemConfig.ItemHotkey;
                    RecordUndo(() => { itemConfig.ItemHotkey = oldKey; itemConfig.Save(); });
                    itemConfig.ItemHotkey = captured;
                }
                else
                {
                    string oldKey = itemConfig.RefreshHotkey;
                    RecordUndo(() => { itemConfig.RefreshHotkey = oldKey; itemConfig.Save(); });
                    itemConfig.RefreshHotkey = captured;
                }

                itemConfig.Save();
            }
            else if (configId == "place" || configId == "tempWaypoint" || configId == "placeRefresh")
            {
                PlacePageConfig placeConfig = PlacePageConfig.Current;
                string oldKey = configId == "place"
                    ? placeConfig.Hotkey
                    : configId == "tempWaypoint" ? placeConfig.TempWaypointHotkey : placeConfig.RefreshHotkey;

                RecordUndo(() =>
                {
                    if (configId == "place")
                    {
                        placeConfig.Hotkey = oldKey;
                    }
                    else if (configId == "tempWaypoint")
                    {
                        placeConfig.TempWaypointHotkey = oldKey;
                    }
                    else
                    {
                        placeConfig.RefreshHotkey = oldKey;
                    }

                    placeConfig.Save();
                });

                if (configId == "place")
                {
                    placeConfig.Hotkey = captured;
                }
                else if (configId == "tempWaypoint")
                {
                    placeConfig.TempWaypointHotkey = captured;
                }
                else
                {
                    placeConfig.RefreshHotkey = captured;
                }

                placeConfig.Save();
            }

            config.Save();
            EnemyPageConfig.LastBindAt = Time.unscaledTime;
            _captureEndedAt = Time.unscaledTime;
            VisionHelperPlugin.Logger?.LogInfo("[界面] 热键已设置 " + _capturingKeyId + " = " + captured);

            _capturingKeyId = null;

            if (Event.current != null)
            {
                Event.current.Use();
            }
        }

        private static void DrawWindowBackground()
        {
            int width = Mathf.RoundToInt(W);
            int height = Mathf.RoundToInt(H);

            if (_windowTexture == null || _textureWidth != width || _textureHeight != height)
            {
                // 窗口四角连续曲率（n=4.2, r=22）；侧栏只保留左侧两角圆角
                _windowTexture = UiTextures.SquircleColor(width, height, UInt(22f), WindowBg, NWindow, 15);
                _sidebarTexture = UiTextures.SquircleColor(Mathf.RoundToInt(DsRailW), height, UInt(22f),
                    SidebarBg, NWindow, 1 | 8);
                _textureWidth = width;
                _textureHeight = height;
            }

            _window = new Rect(_window.x, _window.y, W, H);

            GUI.color = C(Color.white);
            GUI.DrawTexture(_window, _windowTexture);
            GUI.DrawTexture(new Rect(_window.x, _window.y, DsRailW, H), _sidebarTexture);
            GUI.color = C(Color.white);
        }

        private static bool DsRailButton(Rect rect, string iconFile, string label, int tooltipIndex, bool active)
        {
            bool blocked = _closing || (_inputBlocked && !_drawingOverlay);
            bool hover = !blocked && Event.current != null && rect.Contains(Event.current.mousePosition);

            if (hover)
            {
                _hoverAny = true;
                DsSq(rect, 12f, HoverBg, NControl);
                if (_hoverCandidate != tooltipIndex)
                {
                    _hoverCandidate = tooltipIndex;
                    _hoverStart = Time.unscaledTime;
                    _tooltip = label;
                    _tooltipPos = new Vector2(rect.xMax + U(8f), rect.center.y);
                }
            }

            if (active)
            {
                DsSq(rect, 12f, AccentSoft, NControl);
                DsSq(new Rect(_window.x + U(3f), rect.y + U(10f), U(3f), rect.height - U(20f)), 1.5f, Accent, 2f);
            }

            float icon = U(18f);
            DsIcon(rect.center.x - icon * 0.5f, rect.center.y - icon * 0.5f, icon, iconFile,
                active ? Accent : (hover ? TextPrimary : TextSecondary));

            return !blocked && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private static void DrawSidebar()
        {
            float x = _window.x;
            float y = _window.y;

            // Logo：34×34 连续曲率方块
            var logo = new Rect(x + U(13f), y + U(14f), U(34f), U(34f));
            DsSq(logo, 11f, Accent, NControl);
            float glyph = U(20f);
            DsIcon(logo.center.x - glyph * 0.5f, logo.center.y - glyph * 0.5f, glyph, "logo.png", AccentInk);

            float btnX = x + U(11f);
            float btnSize = U(38f);
            float topY = y + U(60f);
            float gap = U(8f);

            bool detailsActive = _page == PageDetails;
            bool assistActive = _page == PageAssist || _page == PageHealth;
            bool markerActive = !detailsActive && !assistActive;

            if (DsRailButton(new Rect(btnX, topY, btnSize, btnSize), "info.png", "详细信息", 4, detailsActive))
            {
                Navigate(PageDetails);
            }

            if (DsRailButton(new Rect(btnX, topY + btnSize + gap, btnSize, btnSize), "marker.png",
                    "画面标记", 0, markerActive))
            {
                Navigate(PageMarker);
            }

            if (DsRailButton(new Rect(btnX, topY + (btnSize + gap) * 2f, btnSize, btnSize), "hud.png",
                    "辅助HUD", 5, assistActive))
            {
                Navigate(PageAssist);
            }

            float bottom = y + H - U(14f);
            var closeRect = new Rect(btnX, bottom - btnSize, btnSize, btnSize);
            var backRect = new Rect(btnX, bottom - btnSize * 2f - gap, btnSize, btnSize);
            var undoRect = new Rect(btnX, bottom - btnSize * 3f - gap * 2f, btnSize, btnSize);

            if (DsRailButton(undoRect, "undo.png", "撤销操作", 1, false))
            {
                if (_page == PageEnemyPreset)
                {
                    UndoPreset();
                }
                else if (_page == PageItemPreset)
                {
                    UndoItemPreset();
                }
                else
                {
                    Undo();
                }
            }

            if (DsRailButton(backRect, "back.png", "回到上一页", 2, false))
            {
                Back();
            }

            if (DsRailButton(closeRect, "close.png", "关闭页面", 3, false))
            {
                BeginClose();
            }
        }

        private static bool RailButton(Rect rect, Texture2D icon, int index, bool disabled)
        {
            bool hover = !disabled && rect.Contains(Event.current.mousePosition);

            if (hover)
            {
                _hoverAny = true;
                GUI.color = C(Color.white);
                GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(6f), HoverBg));

                if (_hoverCandidate != index)
                {
                    _hoverCandidate = index;
                    _hoverStart = Time.unscaledTime;
                    _tooltip = index >= 0 && index < RailTooltips.Length ? RailTooltips[index] : null;
                    _tooltipPos = new Vector2(rect.xMax + U(8f), rect.center.y);
                }
            }

            GUI.color = C(hover ? Color.white : new Color(0.78f, 0.80f, 0.82f));
            GUI.DrawTexture(
                new Rect(rect.center.x - RailIcon * 0.5f, rect.center.y - RailIcon * 0.5f, RailIcon, RailIcon),
                icon);
            GUI.color = C(Color.white);

            if (disabled || _inputBlocked)
            {
                return false;
            }

            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private static void DrawContent()
        {
            switch (_page)
            {
                case PageMarker:
                    DrawMarkerHomePage();
                    break;
                case PageEnemy:
                    DrawEnemyPage();
                    break;
                case PageEnemyPreset:
                    DrawEnemyPresetPage();
                    break;
                case PagePlace:
                    DrawPlacePage();
                    break;
                case PageItem:
                    DrawItemPage();
                    break;
                case PageItemPreset:
                    DrawItemPresetPage();
                    break;
                case PageItemCustom:
                    DrawItemCustomPage();
                    break;
                case PageAssist:
                    DrawAssistHomePage();
                    break;
                case PageHealth:
                    DrawHealthPage();
                    break;
                default:
                    DrawDetailsPage();
                    break;
            }

            DrawDropdownPopup();
        }

        // ------------------------------------------------------------------ 详细信息页

        private static void DrawDetailsPage()
        {
            bool enabled = Settings.Enabled != null && Settings.Enabled.Value;
            DrawTopBar("CAS", "详细信息", enabled ? "模组运行中" : "已停用", enabled);

            float x = DsContentX;
            float y = DrawPageTitle("详细信息", "版本信息、通用设置与模组状态", "info.png", true);

            // 版本摘要条：三栏
            float metaH = U(62f);
            var metaRect = new Rect(x, y, DsContentW, metaH);
            DsCard(metaRect, 16f, PanelBg, Divider, NCard);

            string[] metaLabels = { "目标版本", "模组版本", "打包时间" };
            string[] metaValues =
            {
                BuildInfo.SptLabel,
                "v" + VisionHelperPlugin.PluginVersion,
                BuildInfo.BuildTime
            };
            float[] ratios = { 1.6f, 0.7f, 1.0f };
            float totalRatio = ratios[0] + ratios[1] + ratios[2];
            float innerW = metaRect.width - U(2f);
            float cx = metaRect.x + U(1f);
            for (int i = 0; i < 3; i++)
            {
                float cw = innerW * ratios[i] / totalRatio;
                if (i > 0)
                {
                    DsFill(new Rect(cx, metaRect.y + U(12f), Mathf.Max(1f, U(1f)),
                        metaRect.height - U(24f)), Divider);
                }

                DsLabel(cx + U(15f), metaRect.y + U(11f), cw - U(26f), U(16f), metaLabels[i], 10f,
                    TextSecondary);
                DsLabel(cx + U(15f), metaRect.y + U(31f), cw - U(26f), U(20f), metaValues[i], 11.5f,
                    TextPrimary, true, TextAnchor.MiddleLeft, i < 2, true);
                if (i == 0)
                {
                    var valueRect = new Rect(cx + U(8f), metaRect.y + U(26f), cw - U(12f), U(28f));
                    if (valueRect.Contains(Event.current.mousePosition))
                    {
                        string full = "目标版本：" + BuildInfo.SptLabel + " · 客户端 " + BuildInfo.ClientVersion;
                        float tw = DsMeasure(full, 10f).x + U(24f);
                        var tip = new Rect(Mathf.Clamp(cx + U(15f), x + U(8f), x + DsContentW - tw - U(8f)),
                            metaRect.y + U(30f), tw, U(28f));
                        DsSq(tip, 8f, Accent, NControl, 15, 0.85f);
                        float ti = U(1f);
                        DsSq(tip.x + ti, tip.y + ti, tip.width - ti * 2f, tip.height - ti * 2f, 7f,
                            new Color(0.125f, 0.153f, 0.176f, 1f), NControl);
                        DsLabel(tip, full, 10f, TextPrimary, false, TextAnchor.MiddleCenter);
                    }
                }

                cx += cw;
            }

            float gap = U(16f);
            float sideW = U(252f);
            float mainW = DsContentW - sideW - gap;
            float gridY = y + metaH + U(16f);
            float footerY = _window.y + H - U(32f);
            float gridBottom = footerY - U(14f);
            float gridH = Mathf.Max(U(240f), gridBottom - gridY);

            // 主设置卡：通用（3 项，顺序固定）
            var mainRect = new Rect(x, gridY, mainW, gridH);
            DsCard(mainRect, 16f, PanelBg, Divider, NCard);
            float headH = U(44f);
            DsCardHead(new Rect(mainRect.x, mainRect.y, mainRect.width, headH), "通用", "3 项");

            float rowH = (gridH - headH) / 3f;
            string[] icons = { "io.png", "gear.png", "search.png" };
            string[] titles = { "启用模组", "配置页启用热键", "物品ID查询工具" };
            string[] descs =
            {
                "开启全部视觉辅助功能",
                "打开 / 关闭配置页",
                "按名称或 ID 查询 SPT 物品数据库"
            };

            for (int i = 0; i < 3; i++)
            {
                float ry = mainRect.y + headH + rowH * i;
                if (i > 0)
                {
                    DsLine(mainRect.x + U(16f), mainRect.xMax - U(16f), ry, Divider);
                }

                var iconRect = new Rect(mainRect.x + U(16f), ry + (rowH - U(32f)) * 0.5f, U(32f), U(32f));
                DsIconBadge(iconRect, icons[i], Surface3, TextSecondary, 10f, NControl, 0.50f);
                DsLabel(mainRect.x + U(60f), ry + rowH * 0.5f - U(19f), mainRect.width - U(180f), U(18f),
                    titles[i], 12f, TextPrimary, true);
                DsLabel(mainRect.x + U(60f), ry + rowH * 0.5f + U(1f), mainRect.width - U(180f), U(16f),
                    descs[i], 10f, TextSecondary);

                float cy = ry + rowH * 0.5f;
                if (i == 0)
                {
                    var swRect = new Rect(mainRect.xMax - U(16f) - U(40f), cy - U(11f), U(40f), U(22f));
                    string label = EnemyPageConfig.KeyLabel(Settings.MasterHotkey.Value.ToString());
                    float kw = Mathf.Max(U(34f), DsMeasure(label, 10f, true, true).x + U(14f));
                    var keyRect = new Rect(swRect.x - U(8f) - kw, cy - U(13f), kw, U(26f));
                    if (DsKeycapButton(keyRect, "master", label, _closing))
                    {
                        _capturingKeyId = "master";
                    }

                    if (DsSwitch("detailsEnabled", swRect, enabled, _closing))
                    {
                        bool old = Settings.Enabled.Value;
                        RecordUndo(() => Settings.Enabled.Value = old);
                        Settings.Enabled.Value = !old;
                    }
                }
                else if (i == 1)
                {
                    string label = Settings.UiHotkey == null
                        ? "未定义"
                        : EnemyPageConfig.KeyLabel(Settings.UiHotkey.Value.ToString());
                    float kw = Mathf.Max(U(34f), DsMeasure(label, 10f, true, true).x + U(14f));
                    var keyRect = new Rect(mainRect.xMax - U(16f) - kw, cy - U(13f), kw, U(26f));
                    if (DsKeycapButton(keyRect, "ui", label, _closing))
                    {
                        _capturingKeyId = "ui";
                    }
                }
                else
                {
                    var queryRect = new Rect(mainRect.xMax - U(16f) - U(84f), cy - U(16f), U(84f), U(32f));
                    if (DsButton(queryRect, "查询", true, _closing || _inputBlocked || _capturingKeyId != null,
                            "search.png", 10f))
                    {
                        OpenQueryWindow();
                    }
                }
            }

            // 侧栏：状态卡 + 快捷入口
            float sideX = x + mainW + gap;
            float statusH = U(164f);
            var statusRect = new Rect(sideX, gridY, sideW, statusH);
            Color statusBorder = Color.Lerp(Divider, Accent, 0.30f);
            Color statusFill = Color.Lerp(PanelBg, Accent, 0.05f);
            DsCard(statusRect, 16f, statusFill, statusBorder, NCard);
            float sx = statusRect.x + U(16f);
            float sy = statusRect.y + U(14f);
            DsLabel(sx, sy, sideW - U(32f), U(14f), "SYSTEM STATUS", 9f, TextSecondary, true);
            DsLabel(sx, sy + U(18f), sideW - U(32f), U(28f), enabled ? "已启用" : "已停用", 20f,
                enabled ? TextPrimary : Warning, true);
            DsLabel(sx, sy + U(50f), sideW - U(32f), U(16f), enabled ? "所有模块正常加载" : "模组当前已停用",
                10f, TextSecondary);
            DsLine(sx, statusRect.xMax - U(16f), sy + U(76f), Divider);

            int markerOn = 0;
            if (Settings.EnemyMarkersEnabled != null && Settings.EnemyMarkersEnabled.Value) markerOn++;
            if (Settings.QuestItemMarkers != null && Settings.QuestItemMarkers.Value) markerOn++;
            if (Settings.LocationMarkersEnabled != null && Settings.LocationMarkersEnabled.Value) markerOn++;
            bool hudOn = Settings.HealthStatusHudEnabled != null && Settings.HealthStatusHudEnabled.Value;
            string uiKey = Settings.UiHotkey == null ? "未定义" : EnemyPageConfig.KeyLabel(Settings.UiHotkey.Value.ToString());

            string[] lineLabels = { "画面标记", "辅助 HUD", "配置热键" };
            string[] lineValues = { markerOn + " / 3", hudOn ? "开启" : "关闭", uiKey };
            for (int i = 0; i < 3; i++)
            {
                float ly = sy + U(84f) + i * U(22f);
                DsLabel(sx, ly, sideW * 0.55f, U(18f), lineLabels[i], 10f, TextSecondary);
                DsLabel(statusRect.x, ly, sideW - U(16f), U(18f), lineValues[i], 10f, TextPrimary, true,
                    TextAnchor.MiddleRight, i == 2);
            }

            float quickY = gridY + statusH + U(12f);
            float quickH = Mathf.Min(U(110f), gridBottom - quickY);
            if (quickH > U(60f))
            {
                var quickRect = new Rect(sideX, quickY, sideW, quickH);
                DsCard(quickRect, 16f, PanelBg, Divider, NCard);
                DsLabel(quickRect.x + U(16f), quickRect.y + U(12f), sideW - U(32f), U(16f), "快捷入口", 10f,
                    TextSecondary, true);

                var dbRow = new Rect(quickRect.x + U(6f), quickRect.y + U(34f), quickRect.width - U(12f), U(28f));
                bool dbHover = dbRow.Contains(Event.current.mousePosition);
                if (dbHover)
                {
                    DsSq(dbRow, 8f, HoverBg, NControl);
                }

                DsLabel(dbRow.x + U(10f), dbRow.y, dbRow.width - U(46f), dbRow.height, "物品数据库", 10f,
                    dbHover ? TextPrimary : TextSecondary);
                DsIcon(dbRow.xMax - U(28f), dbRow.center.y - U(7f), U(14f), "search.png", Accent);
                if (!_closing && !_inputBlocked && GUI.Button(dbRow, GUIContent.none, GUIStyle.none))
                {
                    OpenQueryWindow();
                }

                var homeRow = new Rect(quickRect.x + U(6f), quickRect.y + U(64f), quickRect.width - U(12f), U(28f));
                bool homeHover = homeRow.Contains(Event.current.mousePosition);
                if (homeHover)
                {
                    DsSq(homeRow, 8f, HoverBg, NControl);
                }

                DsLabel(homeRow.x + U(10f), homeRow.y, homeRow.width - U(46f), homeRow.height, "作者主页", 10f,
                    homeHover ? TextPrimary : TextSecondary);
                DsIcon(homeRow.xMax - U(28f), homeRow.center.y - U(7f), U(14f), "back.png", Accent);
                if (!_closing && GUI.Button(homeRow, GUIContent.none, GUIStyle.none))
                {
                    try
                    {
                        Application.OpenURL("https://sns.oddba.cn/users/CZx3n4Rejxt");
                    }
                    catch
                    {
                        // 忽略
                    }
                }
            }

            // 页脚
            const string url = "https://sns.oddba.cn/users/CZx3n4Rejxt";
            DsLabel(x, footerY, U(300f), U(16f), "本模组由 CansolAqr_ 制作", 9.5f, TextFaint);
            GUIStyle urlStyle = DsStyle(9.5f, Accent, false, TextAnchor.MiddleLeft);
            float urlW = urlStyle.CalcSize(new GUIContent(url)).x;
            var urlRect = new Rect(x + DsContentW - urlW, footerY, urlW, U(16f));
            DsLabel(urlRect, url, 9.5f, Accent, false, TextAnchor.MiddleLeft);
            if (!_closing && GUI.Button(urlRect, GUIContent.none, GUIStyle.none))
            {
                try
                {
                    Application.OpenURL(url);
                }
                catch
                {
                    // 忽略
                }
            }
        }

        private static void InfoRow(float x, float y, string label, string value)
        {
            GUI.Label(new Rect(x, y, U(96f), U(22f)), label, Style(UInt(12f), TextSecondary));

            GUIStyle valueStyle = Style(UInt(13f), TextPrimary);
            GUI.Label(new Rect(x + U(104f), y, U(560f), U(22f)), value, valueStyle);

            float width = valueStyle.CalcSize(new GUIContent(value)).x;
            GUI.color = C(new Color(1f, 1f, 1f, 0.22f));
            GUI.DrawTexture(new Rect(x + U(104f), y + U(20f), width, Mathf.Max(1f, U(1f))), UiTextures.White);
            GUI.color = C(Color.white);
        }

        private static void DrawToggleRow(float x, float y, string animKey, string iconFile, string title,
            string description, bool value, Action<bool> setter, bool disabled, string hotkeyId = null)
        {
            const float textOffset = 48f;

            Badge(x, y + U(7f), iconFile);

            float textX = x + U(textOffset);
            GUI.Label(new Rect(textX, y, U(420f), U(24f)), title, Style(UInt(16f), TextPrimary));
            GUI.Label(new Rect(textX, y + U(28f), U(560f), U(20f)), description, Style(UInt(11f), TextSecondary));

            var track = new Rect(_window.x + W - RightPad - U(44f), y + U(8f), U(44f), U(24f));

            if (hotkeyId != null)
            {
                var hotkeyRect = new Rect(track.x - U(12f) - U(64f), y + U(8f), U(64f), U(24f));
                string label = hotkeyId == "master"
                    ? EnemyPageConfig.KeyLabel(Settings.MasterHotkey.Value.ToString())
                    : string.Empty;

                if (KeybindButton(hotkeyRect, hotkeyId, label, disabled))
                {
                    _capturingKeyId = hotkeyId;
                }
            }

            if (ToggleSwitch(animKey, track, value, disabled))
            {
                bool previous = value;
                RecordUndo(() => setter(previous));
                setter(!previous);
            }
        }

        /// <summary>只有热键按钮、没有开关的行（详细页的"配置页启用热键"）。</summary>
        private static void DrawHotkeyRow(float x, float y, string iconFile, string title, string description,
            string hotkeyId, string label)
        {
            Badge(x, y + U(7f), iconFile);

            float textX = x + U(48f);
            GUI.Label(new Rect(textX, y, U(420f), U(24f)), title, Style(UInt(16f), TextPrimary));
            GUI.Label(new Rect(textX, y + U(28f), U(560f), U(20f)), description, Style(UInt(11f), TextSecondary));

            var rect = new Rect(_window.x + W - RightPad - U(72f), y + U(8f), U(72f), U(24f));
            if (KeybindButton(rect, hotkeyId, label, _closing))
            {
                _capturingKeyId = hotkeyId;
            }
        }

        // ------------------------------------------------------------------ 画面标记母页

        private static void DrawMarkerHomePage()
        {
            bool enemyOn = Settings.EnemyMarkersEnabled != null && Settings.EnemyMarkersEnabled.Value;
            bool placeOn = Settings.LocationMarkersEnabled != null && Settings.LocationMarkersEnabled.Value;
            bool itemOn = Settings.QuestItemMarkers != null && Settings.QuestItemMarkers.Value;
            int count = (enemyOn ? 1 : 0) + (placeOn ? 1 : 0) + (itemOn ? 1 : 0);

            DrawTopBar("CAS", "画面标记", count + " / 3 已启用", count > 0);
            float x = DsContentX;
            float y = DrawPageTitle("画面标记", "对特定目标生成画面标记", "marker.png", true);

            string[] icons = { "person.png", "flag.png", "box.png" };
            string[] titles = { "敌人/队友标记", "地点标记", "物品标记" };
            string[] descs =
            {
                "在画面中标记敌人/队友的位置",
                "标记任务地点、撤离点、转移点与路径点",
                "在画面中标记指定物品的位置"
            };
            bool[] states = { enemyOn, placeOn, itemOn };
            int[] pages = { PageEnemy, PagePlace, PageItem };

            float gap = U(14f);
            float cardH = Mathf.Min(U(86f), (H - (y - _window.y) - U(30f) - gap * 2f) / 3f);
            for (int i = 0; i < 3; i++)
            {
                var rect = new Rect(x, y + i * (cardH + gap), DsContentW, cardH);
                bool hover = !_closing && rect.Contains(Event.current.mousePosition);
                DsCard(rect, 16f, hover ? Surface2 : PanelBg, hover ? AppLine : Divider, NCard);
                var iconRect = new Rect(rect.x + U(16f), rect.y + (cardH - U(40f)) * 0.5f, U(40f), U(40f));
                DsIconBadge(iconRect, icons[i], states[i] ? AccentSoft : Surface3,
                    states[i] ? Accent : TextSecondary, 12f, NControl, 0.50f,
                    states[i], new Color(Accent.r, Accent.g, Accent.b, 0.28f));
                DsLabel(rect.x + U(72f), rect.y + cardH * 0.5f - U(19f), rect.width - U(220f), U(22f),
                    titles[i], 15f, TextPrimary, true);
                DsLabel(rect.x + U(72f), rect.y + cardH * 0.5f + U(3f), rect.width - U(170f), U(18f),
                    descs[i], 11f, TextSecondary);

                Color dotColor = states[i] ? Success : TextFaint;
                DsCircle(rect.xMax - U(104f), rect.center.y, U(6f), dotColor);
                DsLabel(rect.xMax - U(94f), rect.y, U(58f), cardH, states[i] ? "已启用" : "已停用", 10f,
                    states[i] ? TextSecondary : TextFaint);
                DsLabel(rect.xMax - U(36f), rect.y, U(20f), cardH, "›", 18f, hover ? TextPrimary : TextFaint,
                    true, TextAnchor.MiddleCenter);

                if (hover && !_inputBlocked && !_closing && GUI.Button(rect, GUIContent.none, GUIStyle.none))
                {
                    Navigate(pages[i]);
                }
            }
        }

        private static void Card(float y, float width, float height, string iconFile, string title, string description,
            int targetPage)
        {
            float x = _window.x + ContentX;
            var rect = new Rect(x, y, width, height);
            bool hover = !_closing && rect.Contains(Event.current.mousePosition);

            GUI.color = C(Color.white);
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)width, (int)height, UInt(8f),
                hover ? new Color(1f, 1f, 1f, 0.10f) : new Color(1f, 1f, 1f, 0.04f)));

            Badge(rect.x + U(16f), rect.y + U(14f), iconFile, U(56f), U(34f));

            GUI.Label(new Rect(rect.x + U(88f), rect.y + U(18f), U(500f), U(26f)), title,
                Style(UInt(17f), TextPrimary));
            GUI.Label(new Rect(rect.x + U(88f), rect.y + U(46f), U(620f), U(22f)), description,
                Style(UInt(12f), TextSecondary));

            if (!_closing && !_inputBlocked && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                Navigate(targetPage);
            }
        }

        private static void DrawPlaceholder(string title)
        {
            float x = _window.x + ContentX;
            float y = _window.y;

            GUI.Label(new Rect(x, y + U(44f), U(420f), U(34f)), title,
                Style(UInt(24f), TextPrimary, FontStyle.Bold));
            GUI.Label(new Rect(x, y + U(88f), U(520f), U(22f)), "还未实现", Style(UInt(13f), TextSecondary));
        }

        // ------------------------------------------------------------------ 敌人/队友标记页

        private static void DrawEnemyPageLegacy()
        {
            float x = _window.x + ContentX;
            float y = _window.y;

            // 头部
            GUI.DrawTexture(new Rect(x, y + U(28f), U(32f), U(32f)), UiTextures.FromResource("person.png"));
            GUI.Label(new Rect(x + U(42f), y + U(28f), U(420f), U(34f)), "敌人/队友标记",
                Style(UInt(22f), TextPrimary, FontStyle.Bold));

            // 两个预览窗口（跟随配置实时变化）
            float previewY = y + U(78f);
            float previewH = U(104f);
            float leftW = U(470f);
            float gap = U(12f);
            float rightW = W - ContentX - RightPad - leftW - gap;

            bool enabledNow = Settings.EnemyMarkersEnabled.Value;
            DrawScenePreview(new Rect(x, previewY, leftW, previewH), enabledNow);
            DrawMarkerPreview(new Rect(x + leftW + gap, previewY, rightW, previewH), enabledNow);

            EnemyPageConfig config = EnemyPageConfig.Current;
            bool on = Settings.EnemyMarkersEnabled.Value;

            Color titleColor = on ? TextPrimary : Dim(TextPrimary);
            Color descColor = on ? TextSecondary : Dim(TextSecondary);

            // 底部内容区：超出窗口时滚动（组原点 X=0，只平移 Y，绝对 X 不受影响）
            float absTop = y + U(186f);
            float refreshRows = _refreshExpanded ? U(28f) * 5f : 0f;
            float presetRows = _enemyPresetExpanded ? U(40f) * EnemyPageConfig.PresetFactionKeys.Length : 0f;
            float corpseRows = _corpseExpanded ? U(40f) * EnemyPageConfig.PresetFactionKeys.Length : 0f;
            float contentHeight = U(40f) + U(38f) + refreshRows + U(8f) + U(38f) + U(38f) + U(38f)
                                  + U(42f) + U(32f) + presetRows + U(12f) + U(32f) + corpseRows + U(12f)
                                  + U(48f) + U(12f);

            var viewport = new Rect(0f, absTop, Screen.width, H - (absTop - y) - U(8f));
            BeginScrollArea(viewport, contentHeight, ref _enemyScroll);

            // 组内基准：draw = 绝对Y - 组原点 - scroll
            y = y - absTop - _enemyScroll;

            float rowY = y + U(186f);
            float headerY = y + U(230f);
            float afterRefresh = headerY + U(38f) + (_refreshExpanded ? U(28f) * 5f : 0f);
            float occY = afterRefresh + U(8f);
            float distY = occY + U(38f);
            float preciseY = distY + U(38f);
            float presetY = preciseY + U(42f);
            float factionY = presetY + U(32f);
            float corpseY = factionY + (_enemyPresetExpanded
                ? U(40f) * EnemyPageConfig.PresetFactionKeys.Length
                : 0f) + U(12f);
            float styleY = corpseY + U(32f) + corpseRows + U(12f);

            // 启用敌人/队友标记（热键 + 开关）—— 本身始终可用
            Badge(x, rowY + U(4f), "io.png");

            GUI.Label(new Rect(x + U(48f), rowY, U(420f), U(24f)), "启用敌人/队友标记",
                Style(UInt(15f), TextPrimary));
            GUI.Label(new Rect(x + U(48f), rowY + U(22f), U(460f), U(18f)), "启用此功能",
                Style(UInt(10f), TextSecondary));

            var hotkeyRect = new Rect(_window.x + W - RightPad - U(44f) - U(12f) - U(64f), rowY + U(5f), U(64f), U(24f));
            if (KeybindButton(hotkeyRect, "enemy", EnemyPageConfig.KeyLabel(config.EnemyHotkey), false))
            {
                _capturingKeyId = "enemy";
            }

            var track = new Rect(_window.x + W - RightPad - U(44f), rowY + U(5f), U(44f), U(24f));
            if (ToggleSwitch("enemyEnabled", track, on, _closing))
            {
                RecordUndo(() => Settings.EnemyMarkersEnabled.Value = on);
                Settings.EnemyMarkersEnabled.Value = !on;
            }

            // 标记刷新配置（可折叠；总开关关闭时整体转灰、不可交互）
            var headerRect = new Rect(x, headerY, W - ContentX - RightPad, U(30f));
            bool headerHover = on && !_closing && headerRect.Contains(MouseInContent());

            if (headerHover)
            {
                GUI.color = C(Color.white);
                GUI.DrawTexture(headerRect, UiTextures.RoundedColor((int)headerRect.width, (int)headerRect.height,
                    UInt(6f), new Color(1f, 1f, 1f, 0.05f)));
            }

            Badge(x, headerY + U(2f), "refresh.png", U(30f), U(18f), on);

            GUI.Label(new Rect(x + U(48f), headerY - U(2f), U(300f), U(22f)), "标记刷新配置",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), headerY + U(16f), U(300f), U(16f)), "配置标记刷新规则",
                Style(UInt(10f), descColor));

            GUI.color = C(on ? Color.white : new Color(1f, 1f, 1f, 0.35f));
            GUI.DrawTexture(new Rect(_window.x + W - RightPad - U(16f), headerY + U(7f), U(14f), U(14f)),
                UiTextures.FromResource(_refreshExpanded ? "chevron-up.png" : "chevron-down.png"));
            GUI.color = C(Color.white);

            if (on && !_closing && !_inputBlocked && GUI.Button(headerRect, GUIContent.none, GUIStyle.none))
            {
                _refreshExpanded = !_refreshExpanded;
            }

            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            bool periodDisabled = !on || mode == "始终";

            if (_refreshExpanded)
            {
                float row = headerY + U(38f);

                SubRowLabel(x, row, "刷新策略", titleColor);
                Dropdown(new Rect(_window.x + W - RightPad - U(120f), row - U(2f), U(120f), U(24f)),
                    "refreshMode", mode, EnemyPageConfig.RefreshModes,
                    v =>
                    {
                        string oldMode = config.RefreshMode;
                        string oldFade = config.Fade;

                        RecordUndo(() =>
                        {
                            config.RefreshMode = oldMode;
                            config.Fade = oldFade;
                            config.Save();
                            _previewKey = null;
                        });

                        config.RefreshMode = EnemyPageConfig.NormalizeMode(v);
                        config.Fade = EnemyPageConfig.NormalizeFade(config.Fade, config.RefreshSeconds);
                        config.Save();
                        _previewKey = null;
                    },
                    null, on);

                row += U(28f);
                SubRowLabel(x, row, "强制刷新热键", periodDisabled ? Dim(TextPrimary) : TextPrimary);
                if (KeybindButton(new Rect(_window.x + W - RightPad - U(90f), row - U(2f), U(90f), U(24f)),
                        "refresh", EnemyPageConfig.KeyLabel(config.RefreshHotkey), periodDisabled))
                {
                    _capturingKeyId = "refresh";
                }

                row += U(28f);
                SubRowLabel(x, row, "刷新周期（秒）", periodDisabled ? Dim(TextPrimary) : TextPrimary);
                NumberInput(new Rect(_window.x + W - RightPad - U(70f), row - U(2f), U(70f), U(24f)), config,
                    !periodDisabled);

                row += U(28f);
                SubRowLabel(x, row, "渐隐", periodDisabled ? Dim(TextPrimary) : TextPrimary);

                float currentPeriod = Mathf.Clamp(config.RefreshSeconds, 1f, 100f);
                Dropdown(new Rect(_window.x + W - RightPad - U(120f), row - U(2f), U(120f), U(24f)),
                    "fade", EnemyPageConfig.NormalizeFade(config.Fade, currentPeriod),
                    EnemyPageConfig.FadeOptions,
                    v =>
                    {
                        string oldFade = config.Fade;

                        RecordUndo(() =>
                        {
                            config.Fade = oldFade;
                            config.Save();
                            _previewKey = null;
                        });

                        config.Fade = EnemyPageConfig.NormalizeFade(v, config.RefreshSeconds);
                        config.Save();
                        _previewKey = null;
                    },
                    option => !(option == "短周期" && currentPeriod <= 5f),
                    !periodDisabled);

                row += U(28f);
                SubRowLabel(x, row, "启用刷新跟踪", on ? TextPrimary : Dim(TextPrimary));

                var trackRow = new Rect(_window.x + W - RightPad - U(44f), row - U(2f), U(44f), U(24f));
                if (ToggleSwitch("enemyTrackRefresh", trackRow, config.TrackRefresh, !on || _closing))
                {
                    bool oldTrack = config.TrackRefresh;
                    RecordUndo(() =>
                    {
                        config.TrackRefresh = oldTrack;
                        config.Save();
                    });

                    config.TrackRefresh = !oldTrack;
                    config.Save();
                }
            }
            // 遮挡剔除（随"标记刷新配置"展开/收起上移）
            Badge(x, occY + U(4f), "occlusion.png");
            GUI.Label(new Rect(x + U(48f), occY, U(420f), U(24f)), "遮挡剔除",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), occY + U(22f), U(520f), U(18f)), "剔除被有明显障碍物遮挡的目标",
                Style(UInt(10f), descColor));

            var occTrack = new Rect(_window.x + W - RightPad - U(44f), occY + U(5f), U(44f), U(24f));
            if (ToggleSwitch("occlusion", occTrack, !Settings.IgnoreOcclusion.Value, !on || _closing))
            {
                bool ignoreOcclusionOld = Settings.IgnoreOcclusion.Value;
                RecordUndo(() => Settings.IgnoreOcclusion.Value = ignoreOcclusionOld);
                Settings.IgnoreOcclusion.Value = !ignoreOcclusionOld;
            }

            // 标记距离配置（与地点页同一项，写入全局最大距离）
            DrawDistanceRow(x, distY, on, titleColor, descColor);

            // 精确标记
            Badge(x, preciseY + U(4f), "circle.png");
            GUI.Label(new Rect(x + U(48f), preciseY, U(420f), U(24f)), "精确标记",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), preciseY + U(22f), U(520f), U(18f)), "使用小圆点标记目标头部",
                Style(UInt(10f), descColor));

            var preciseTrack = new Rect(_window.x + W - RightPad - U(44f), preciseY + U(5f), U(44f), U(24f));
            if (ToggleSwitch("precise", preciseTrack, Settings.ShowMarkerPoint.Value, !on || _closing))
            {
                bool preciseOld = Settings.ShowMarkerPoint.Value;
                RecordUndo(() => Settings.ShowMarkerPoint.Value = preciseOld);
                Settings.ShowMarkerPoint.Value = !preciseOld;
            }

            // 预设配置（内联：名称 / 颜色 / 开关，不再单独页面）
            DrawEnemyPresetInline(x, presetY, on, titleColor, descColor);

            // 显示目标尸体（总开关 + 抽屉：各阵营尸体标记的遮挡开关 / 显示开关）
            DrawCorpseInline(x, corpseY, on);

            // 标记样式（简单 = 倒三角 / 标准 = 类型图标）
            DrawMarkerStyleRow(x, styleY, "enemyMarkerStyle",
                EnemyPageConfig.NormalizeMarkerStyle(config.MarkerStyle),
                v =>
                {
                    string oldStyle = config.MarkerStyle;
                    RecordUndo(() =>
                    {
                        config.MarkerStyle = oldStyle;
                        config.Save();
                    });

                    config.MarkerStyle = v;
                    config.Save();
                },
                on);

            EndScrollArea(viewport, contentHeight, ref _enemyScroll);

            if (_styleTipOpen)
            {
                DrawMarkerStyleTip(styleY + viewport.y);
            }
        }

        /// <summary>置灰：与背景混合而不是改 alpha（样式缓存 key 只认 RGB，改 alpha 会被复用）。</summary>
        private static Color Dim(Color color)
        {
            return Color.Lerp(color, WindowBg, 0.62f);
        }

        /// <summary>预览用的刷新节拍：周期/从不 时按周期演示渐隐，始终时恒亮。</summary>
        private static float PreviewAlpha()
        {
            EnemyPageConfig config = EnemyPageConfig.Current;
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            if (mode == "始终")
            {
                return 1f;
            }

            float period = Mathf.Clamp(config.RefreshSeconds, 1f, 100f);
            float fade = EnemyPageConfig.FadeSeconds(config);
            if (fade <= 0f)
            {
                return 1f;
            }

            string key = mode + ":" + period.ToString("0.#") + ":" + fade.ToString("0.#");
            if (!string.Equals(_previewKey, key, StringComparison.Ordinal))
            {
                _previewKey = key;
                _previewEpoch = Time.unscaledTime;
                _previewTick = -1;
            }

            float elapsed = Time.unscaledTime - _previewEpoch;

            // 周期：按周期循环演示；从不：只演示一次淡出后保持隐藏（与"不主动刷新"一致）
            if (mode == "周期")
            {
                elapsed %= Mathf.Max(0.01f, period);
            }

            return Mathf.Clamp01(1f - elapsed / fade);
        }

        private static void DrawDemoMarker(float sx, float sy, float scale, float distance)
        {
            TargetInfo demo = MarkerPainter.CreateDemoTarget();
            if (demo == null)
            {
                return;
            }

            if (!EnemyPageConfig.IsFactionVisible(FactionKind.Scav))
            {
                return;
            }

            Textures.Ensure();
            if (Textures.Triangle == null || Textures.NameStyle == null || Textures.DistanceStyle == null)
            {
                return;
            }

            Matrix4x4 old = GUI.matrix;
            Color oldColor = GUI.color;

            GUI.matrix = Matrix4x4.TRS(new Vector3(sx, sy, 0f), Quaternion.identity,
                new Vector3(scale, scale, 1f));

            float opacity = Mathf.Clamp01(Settings.Opacity != null ? Settings.Opacity.Value : 1f) * _fade * PreviewAlpha();

            MarkerPainter.DrawMarker(
                demo,
                0f,
                0f,
                Mathf.Clamp(Settings.MarkerSize != null ? Settings.MarkerSize.Value : 18f, 6f, 48f),
                opacity,
                MarkerPainter.IsGlyphStyle(),
                distance);

            if (Settings.ShowMarkerPoint != null && Settings.ShowMarkerPoint.Value)
            {
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Settings.Opacity != null ? Settings.Opacity.Value : 1f) * _fade * PreviewAlpha());
                GUI.DrawTexture(new Rect(-3f, -3f, 6f, 6f), Textures.Dot);
                GUI.color = Color.white;
            }

            GUI.matrix = old;
            GUI.color = oldColor;
        }
        private static void SubRowLabel(float x, float y, string text, Color color)
        {
            GUI.Label(new Rect(x + U(34f), y - U(2f), U(300f), U(24f)), text, Style(UInt(12f), color));
        }

        private static void Dropdown(Rect rect, string id, string value, string[] options,
            Action<string> apply, Func<string, bool> canSelect, bool enabled)
        {
            bool open = _dropdownId == id;
            bool hover = enabled && !_closing && Event.current != null && rect.Contains(Event.current.mousePosition);
            float op = enabled ? 1f : 0.45f;
            DsSq(rect, 8f, open ? Accent : (hover ? AppLine : Divider), NControl, 15, op);
            float inset = U(1f);
            DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f, 7f,
                open ? Surface3 : (hover ? Surface3 : Surface2), NControl, 15, op);

            DsLabel(rect.x + U(10f), rect.y, rect.width - U(30f), rect.height, value ?? string.Empty, 10.5f,
                enabled ? TextPrimary : TextFaint, false, TextAnchor.MiddleLeft, false, true);
            float icon = U(12f);
            DsIcon(rect.xMax - U(20f), rect.center.y - icon * 0.5f, icon,
                open ? "chevron-up.png" : "chevron-down.png", enabled ? TextSecondary : TextFaint, op);

            if (!enabled || _closing || (_inputBlocked && !_drawingOverlay))
            {
                return;
            }

            // 用 GUI.Button 命中（随 BeginGroup 一起变换），不要手写 rect.Contains：
            // 手算与组内坐标混用时，滚动后会出现"点下面、命中上面"的偏移
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                if (open)
                {
                    _dropdownId = null;
                }
                else
                {
                    _dropdownId = id;
                    // 滚动区域里 rect 是组内坐标；弹层画在组外，先换回屏幕坐标
                    _dropdownAnchor = _scrollActive
                        ? new Rect(rect.x, rect.y + _scrollViewport.y, rect.width, rect.height)
                        : rect;
                    _dropdownOptions = options;
                    _dropdownApply = apply;
                    _dropdownCanSelect = canSelect;
                }
            }
        }

        private static void DrawDropdownPopup()
        {
            if (_dropdownId == null || _dropdownOptions == null || _dropdownOptions.Length == 0)
            {
                return;
            }

            float itemHeight = U(26f);
            float padding = U(4f);
            var panel = new Rect(
                _dropdownAnchor.x,
                _dropdownAnchor.yMax + U(4f),
                Mathf.Max(_dropdownAnchor.width, U(96f)),
                itemHeight * _dropdownOptions.Length + padding * 2f);

            if (panel.yMax > _window.yMax - U(8f))
            {
                panel.y = _dropdownAnchor.y - panel.height - U(4f);
            }

            DsSq(panel.x + U(1f), panel.y + U(3f), panel.width, panel.height, 9f, new Color(0f, 0f, 0f, 0.35f),
                NControl);
            DsCard(panel, 9f, new Color(0.125f, 0.153f, 0.176f, 0.99f), new Color(0.227f, 0.271f, 0.310f, 1f),
                NControl);

            for (int i = 0; i < _dropdownOptions.Length; i++)
            {
                string option = _dropdownOptions[i];
                bool can = _dropdownCanSelect == null || _dropdownCanSelect(option);

                var row = new Rect(panel.x + U(4f), panel.y + padding + itemHeight * i,
                    panel.width - U(8f), itemHeight);

                if (can && row.Contains(Event.current.mousePosition))
                {
                    DsSq(row, 6f, AccentSoft, NControl);
                }

                DsLabel(row.x + U(8f), row.y, row.width - U(16f), row.height, option, 10.5f,
                    can ? (row.Contains(Event.current.mousePosition) ? Accent : TextPrimary) : TextFaint, false,
                    TextAnchor.MiddleLeft, false, true);

                Event rowEvent = Event.current;
                if (can && rowEvent != null && rowEvent.type == EventType.MouseDown && rowEvent.button == 0
                    && row.Contains(rowEvent.mousePosition))
                {
                    VisionHelperPlugin.Logger?.LogInfo("[界面] 下拉选择 " + _dropdownId + " = " + option);
                    _dropdownApply?.Invoke(option);
                    _dropdownId = null;
                    rowEvent.Use();
                    return;
                }
            }

            Event e = Event.current;
            if (e.type == EventType.MouseDown && !panel.Contains(e.mousePosition)
                && !_dropdownAnchor.Contains(e.mousePosition))
            {
                _dropdownId = null;
            }
        }

        // ------------------------------------------------------------------ 滚动区域

        /// <summary>
        /// 滚动区域内的鼠标坐标：组原点 X = 0，所以 X 不变，只把 Y 换算到组内。
        /// </summary>
        private static Vector2 MouseInContent()
        {
            Vector2 mouse = Event.current != null ? Event.current.mousePosition : Vector2.zero;

            if (_scrollActive)
            {
                mouse.y -= _scrollViewport.y;
            }

            return mouse;
        }

        private static void BeginScrollArea(Rect viewport, float contentHeight, ref float scroll)
        {
            float max = Mathf.Max(0f, contentHeight - viewport.height);

            Event e = Event.current;
            if (e != null && e.type == EventType.ScrollWheel && max > 0f && _dropdownId == null
                && e.mousePosition.y >= viewport.y && e.mousePosition.y <= viewport.yMax
                && e.mousePosition.x >= _window.x + ContentX)
            {
                scroll = Mathf.Clamp(scroll + e.delta.y * U(24f), 0f, max);
                e.Use();
            }

            scroll = Mathf.Clamp(scroll, 0f, max);
            _scrollViewport = viewport;
            _scrollActive = true;

            // 组原点 X = 0：绝对 X 坐标原样使用；Y 由调用方把基准 y 减去 scroll 与组原点
            GUI.BeginGroup(viewport);
        }

        private static void EndScrollArea(Rect viewport, float contentHeight, ref float scroll)
        {
            GUI.EndGroup();

            _scrollActive = false;
            DrawScrollbar(viewport, contentHeight, ref scroll);
        }

        /// <summary>右侧细滚动条：滚轮 / 拖拽滑块都可滚动，内容不超高时不显示。</summary>
        private static void DrawScrollbar(Rect viewport, float contentHeight, ref float scroll)
        {
            float max = Mathf.Max(0f, contentHeight - viewport.height);
            if (max <= 0f)
            {
                scroll = 0f;
                return;
            }

            float trackH = Mathf.Max(U(24f), viewport.height - U(4f));
            float thumbH = Mathf.Clamp(trackH * (viewport.height / contentHeight), U(26f), trackH);
            var track = new Rect(_window.x + W - U(10f), viewport.y + U(2f), U(3f), trackH);

            Event e = Event.current;
            Vector2 mouse = e != null ? e.mousePosition : Vector2.zero;

            float travel = trackH - thumbH;
            var thumb = new Rect(track.x, track.y + travel * (scroll / max), track.width, thumbH);

            if (e != null && e.type == EventType.MouseDown && e.button == 0 && thumb.Contains(mouse))
            {
                _scrollDragging = true;
                _scrollGrab = mouse.y - thumb.y;
                e.Use();
            }
            else if (e != null && _scrollDragging && e.type == EventType.MouseDrag)
            {
                float y = Mathf.Clamp(mouse.y - _scrollGrab, track.y, track.y + travel);
                scroll = travel <= 0f ? 0f : (y - track.y) / travel * max;
                e.Use();
            }
            else if (e != null && e.type == EventType.MouseUp)
            {
                _scrollDragging = false;
            }

            GUI.color = C(Color.white);
            GUI.DrawTexture(track, UiTextures.RoundedColor(Mathf.Max(2, Mathf.RoundToInt(track.width)),
                Mathf.RoundToInt(track.height), UInt(2f), new Color(1f, 1f, 1f, 0.06f)));

            GUI.DrawTexture(new Rect(thumb.x, thumb.y, thumb.width, thumb.height),
                UiTextures.RoundedColor(Mathf.Max(2, Mathf.RoundToInt(thumb.width)),
                    Mathf.Max(4, Mathf.RoundToInt(thumb.height)), UInt(2f),
                    _scrollDragging ? new Color(0.46f, 0.72f, 0f, 0.75f) : new Color(1f, 1f, 1f, 0.30f)));
            GUI.color = C(Color.white);
        }

        /// <summary>"标记样式"行：左侧说明，右侧 (?) + 下拉（简单 / 标准）。</summary>
        private static void DrawMarkerStyleRow(float x, float y, string dropdownId, string current,
            Action<string> apply, bool enabled)
        {
            Color titleColor = enabled ? TextPrimary : Dim(TextPrimary);
            Color descColor = enabled ? TextSecondary : Dim(TextSecondary);

            Badge(x, y + U(4f), "marker.png", U(30f), U(18f), enabled);

            GUI.Label(new Rect(x + U(48f), y, U(420f), U(24f)), "标记样式", Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), y + U(22f), U(460f), U(18f)), "设置标记的基本样式",
                Style(UInt(10f), descColor));

            var dropdownRect = new Rect(_window.x + W - RightPad - U(100f), y + U(4f), U(100f), U(24f));
            var helpRect = new Rect(dropdownRect.x - U(26f), y + U(6f), U(20f), U(20f));

            GUI.color = C(_styleTipOpen ? Accent : (enabled ? TextSecondary : Dim(TextSecondary)));
            GUI.DrawTexture(helpRect, UiTextures.FromResource("info.png"));
            GUI.color = C(Color.white);

            if (!_closing && !_inputBlocked && GUI.Button(helpRect, GUIContent.none, GUIStyle.none))
            {
                _styleTipOpen = !_styleTipOpen;
            }

            Dropdown(dropdownRect, dropdownId, current, EnemyPageConfig.MarkerStyles,
                v => apply?.Invoke(EnemyPageConfig.NormalizeMarkerStyle(v)), null, enabled);
        }

        /// <summary>(?) 的说明气泡：画在滚动区域之外，避免被裁剪。</summary>
        private static void DrawMarkerStyleTip(float rowScreenY)
        {
            float width = U(200f);
            float height = U(54f);

            float px = _window.x + W - RightPad - width;
            float py = rowScreenY - height - U(8f);

            if (py < _window.y + U(8f))
            {
                py = rowScreenY + U(32f);
            }

            var panel = new Rect(px, py, width, height);

            GUI.color = C(Color.white);
            GUI.DrawTexture(panel, UiTextures.RoundedColor(Mathf.RoundToInt(panel.width),
                Mathf.RoundToInt(panel.height), UInt(6f), new Color(0.16f, 0.17f, 0.19f, 0.99f)));

            GUI.Label(new Rect(panel.x + U(10f), panel.y + U(5f), panel.width - U(20f), U(20f)),
                "• 简单：倒三角标记", Style(UInt(11f), TextPrimary));
            GUI.Label(new Rect(panel.x + U(10f), panel.y + U(25f), panel.width - U(20f), U(20f)),
                "• 标准：类型标记", Style(UInt(11f), TextPrimary));
        }

        private static void NumberInput(Rect rect, EnemyPageConfig config, bool enabled)
        {
            if (_refreshBuffer == null)
            {
                _refreshBuffer = config.RefreshSeconds.ToString("0.#");
            }

            GUI.color = C(enabled ? Color.white : new Color(1f, 1f, 1f, 0.35f));
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(5f),
                _refreshInvalid ? new Color(1f, 0.35f, 0.35f, 0.10f) : ControBg));
            GUI.color = C(Color.white);

            if (!enabled || _inputBlocked)
            {
                GUI.Label(new Rect(rect.x, rect.y, rect.width, rect.height),
                    config.RefreshSeconds.ToString("0.#"),
                    Style(UInt(11f), Dim(TextPrimary), FontStyle.Normal, TextAnchor.MiddleCenter));
                return;
            }

            GUI.SetNextControlName("cas_refresh_seconds");
            Color textColor = _refreshInvalid ? new Color(1f, 0.45f, 0.45f) : TextPrimary;
            string typed = GUI.TextField(
                new Rect(rect.x + U(8f), rect.y + U(2f), rect.width - U(16f), rect.height - U(4f)),
                _refreshBuffer ?? string.Empty, Style(UInt(11f), textColor));

            if (!string.Equals(typed, _refreshBuffer, StringComparison.Ordinal))
            {
                _refreshBuffer = typed;

                if (TryParsePeriod(typed, out float value))
                {
                    _refreshInvalid = false;

                    if (!Mathf.Approximately(value, config.RefreshSeconds))
                    {
                        float oldSeconds = config.RefreshSeconds;
                        RecordUndo(() =>
                        {
                            config.RefreshSeconds = oldSeconds;
                            config.Save();
                            _refreshBuffer = oldSeconds.ToString("0.#");
                            _previewKey = null;
                        });
                    }

                    config.RefreshSeconds = value;
                    config.Save();
                }
                else
                {
                    _refreshInvalid = true;
                }
            }

            // 失焦时若仍是非法值，回退到配置里的有效值
            if (GUI.GetNameOfFocusedControl() != "cas_refresh_seconds" && _refreshInvalid)
            {
                _refreshBuffer = config.RefreshSeconds.ToString("0.#");
                _refreshInvalid = false;
            }
        }

        /// <summary>只接受 1~100 的整数或一位小数。</summary>
        private static bool TryParsePeriod(string text, out float value)
        {
            value = 0f;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            bool dot = false;
            foreach (char c in text)
            {
                if (c == '.')
                {
                    if (dot)
                    {
                        return false;
                    }

                    dot = true;
                    continue;
                }

                if (c < '0' || c > '9')
                {
                    return false;
                }
            }

            if (text == "." || text.StartsWith(".", StringComparison.Ordinal))
            {
                return false;
            }

            if (dot && text.Length - text.IndexOf('.') - 1 > 1)
            {
                return false;
            }

            if (!float.TryParse(text, out value))
            {
                return false;
            }

            return value >= 1f && value <= 100f;
        }
        private static bool KeybindButton(Rect rect, string id, string label, bool disabled)
        {
            bool capturing = _capturingKeyId == id;

            GUI.color = C(disabled ? new Color(1f, 1f, 1f, 0.35f) : Color.white);
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(5f), ControBg));
            GUI.color = C(Color.white);

            GUI.Label(rect, capturing ? "按键…" : label,
                Style(UInt(11f), disabled ? Dim(TextSecondary) : capturing ? Accent : TextSecondary,
                    FontStyle.Normal, TextAnchor.MiddleCenter));

            return !disabled && !_closing && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private static void Badge(float x, float y, string iconFile, float badgeSize = 0f, float iconSize = 0f, bool enabled = true)
        {
            if (badgeSize <= 0f)
            {
                badgeSize = U(30f);
            }

            if (iconSize <= 0f)
            {
                iconSize = U(18f);
            }

            GUI.color = C(enabled ? Color.white : new Color(1f, 1f, 1f, 0.35f));
            GUI.DrawTexture(new Rect(x, y, badgeSize, badgeSize),
                UiTextures.RoundedColor((int)badgeSize, (int)badgeSize, UInt(5f), BadgeBg));

            Texture2D glyph = UiTextures.FromResource(iconFile);
            if (glyph == null)
            {
                return;
            }

            GUI.color = C(enabled ? TextSecondary : Dim(TextSecondary));
            GUI.DrawTexture(new Rect(x + (badgeSize - iconSize) * 0.5f, y + (badgeSize - iconSize) * 0.5f,
                iconSize, iconSize), glyph);
            GUI.color = C(Color.white);
        }

        // ------------------------------------------------------------------ 预览窗口

        /// <summary>预览里标记"文字 + 图标"锚点以上的总高度（设计单位），用于把锚点压进面板内。</summary>
        private static float DemoMarkerStack(float relativeScale)
        {
            float size = Mathf.Clamp(Settings.MarkerSize != null ? Settings.MarkerSize.Value : 18f, 6f, 48f);
            float lineH = (Settings.FontSize != null ? Settings.FontSize.Value : 13) + 4f;

            // 与 MarkerPainter.DrawMarker 一致：3 = 尖端留白，1.5 倍 = 图标视觉高度，
            // 距离行上方 2px 间隔 + 名称 / 距离两行文字各 lineH
            return (5f + size * 1.5f + lineH * 2f) * relativeScale;
        }

        private static void DrawScenePreview(Rect rect, bool showMarker)
        {
            GUI.color = C(Color.white);
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(8f), PanelBg));

            // 人物站在舞台底部的"地面线"上，标记文字栈从人物头顶向上延伸；
            // 若舞台太矮放不下文字栈，则把人+地面整体下移（保持文字栈完整可见）
            float personSize = U(34f);
            float demoScale = 0.7f;
            float stack = DemoMarkerStack(demoScale);

            float groundY = rect.yMax - U(14f);
            float personY = groundY - personSize;
            float markerBaseY = personY - U(2f);
            float minBase = rect.y + U(4f) + U(stack);
            if (markerBaseY < minBase)
            {
                float shift = minBase - markerBaseY;
                markerBaseY += shift;
                personY += shift;
                groundY += shift;
            }

            GUI.color = C(GroundColor);
            GUI.DrawTexture(new Rect(rect.x + U(10f), groundY, rect.width - U(20f), Mathf.Max(1f, U(1f))),
                UiTextures.White);
            GUI.color = C(Color.white);

            // 遮挡物（墙）放在舞台右侧：人物向右走到墙后时演示遮挡剔除
            float wallW = U(46f);
            float wallH = U(58f);
            float wallX = rect.xMax - U(34f) - wallW;
            GUI.color = C(WallColor);
            GUI.DrawTexture(new Rect(wallX, groundY - wallH, wallW, wallH),
                UiTextures.RoundedColor((int)wallW, (int)wallH, UInt(2f), WallColor));
            GUI.color = C(Color.white);

            // 小人往返（5s 一个来回）
            float t = Mathf.PingPong(Time.unscaledTime / 2.5f, 1f);
            float left = rect.x + U(36f);
            float right = rect.xMax - U(48f);
            float personX = Mathf.Lerp(left, right, t);

            bool behindWall = personX + personSize * 0.5f > wallX &&
                              personX - personSize * 0.5f < wallX + wallW;

            Texture2D person = UiTextures.FromResource("person.png");
            if (person != null)
            {
                GUI.color = C(behindWall ? new Color(1f, 1f, 1f, 0.35f) : Color.white);
                GUI.DrawTexture(new Rect(personX - personSize * 0.5f, personY, personSize, personSize), person);
                GUI.color = C(Color.white);
            }

            // 标记：与实战完全一致；关闭总开关不画，关闭"遮挡剔除"时始终可见
            EnemyPageConfig config = EnemyPageConfig.Current;
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            bool culling = !Settings.IgnoreOcclusion.Value;

            float markerX = personX;
            float markerY = personY - U(2f);
            bool hidden = behindWall && culling;

            if (mode != "始终")
            {
                // 周期/从不：位置取刷新那一刻的快照（与战局内一致，不跟随目标）
                float period = Mathf.Clamp(config.RefreshSeconds, 1f, 100f);
                float elapsed = Mathf.Max(0f, Time.unscaledTime - _previewEpoch);
                int tick = mode == "周期" ? Mathf.FloorToInt(elapsed / period) : 0;

                if (tick != _previewTick)
                {
                    _previewTick = tick;
                    _previewMarkerX = personX;
                    _previewMarkerY = personY - U(2f);
                    _previewMarkerHidden = behindWall;
                }

                markerX = _previewMarkerX;
                markerY = _previewMarkerY;
                hidden = _previewMarkerHidden && culling;
            }

            if (showMarker && !hidden)
            {
                DrawDemoMarker(markerX, markerY, _scale * 0.7f, 23f);
            }
        }

        private static void DrawMarkerPreview(Rect rect, bool showMarker)
        {
            GUI.color = C(Color.white);
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(8f), PanelBg));

            if (showMarker)
            {
                const float demoScale = 0.85f;
                float stackPx = U(DemoMarkerStack(demoScale));
                DrawDemoMarker(rect.center.x, rect.y + (rect.height + stackPx) * 0.5f - U(2f),
                    _scale * demoScale, 23f);
            }
        }
        // ------------------------------------------------------------------ Tooltip

        private static void DrawTooltip()
        {
            if (_closing || _hoverCandidate < 0 || string.IsNullOrEmpty(_tooltip))
            {
                return;
            }

            if (Time.unscaledTime - _hoverStart < TooltipDelay)
            {
                return;
            }

            GUIStyle style = Style(UInt(11f), TextPrimary);
            Vector2 size = style.CalcSize(new GUIContent(_tooltip));
            float tipW = size.x + U(18f);
            float tipH = U(26f);
            float tipX = Mathf.Clamp(_tooltipPos.x, _window.x + U(6f), _window.x + W - tipW - U(6f));
            float tipY = Mathf.Clamp(_tooltipPos.y - U(13f), _window.y + U(6f), _window.y + H - tipH - U(6f));
            var rect = new Rect(tipX, tipY, tipW, tipH);

            GUI.color = C(Color.white);
            GUI.DrawTexture(rect,
                UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(6f),
                    new Color(0.24f, 0.26f, 0.28f, 0.98f)));

            GUI.Label(new Rect(rect.x + U(9f), rect.y, rect.width, rect.height), _tooltip, style);
        }

        // ------------------------------------------------------------------ 开关控件

        private static bool ToggleSwitch(string key, Rect track, bool value, bool disabled)
        {
            float anim = AnimateToggle(key, value);

            Color trackColor = disabled
                ? new Color(0.20f, 0.21f, 0.23f)
                : Color.Lerp(TrackOff, Accent, anim);
            Color knobColor = disabled
                ? new Color(0.42f, 0.44f, 0.47f)
                : Color.Lerp(KnobOff, Color.white, anim);

            GUI.color = C(Color.white);
            GUI.DrawTexture(track, UiTextures.RoundedColor((int)track.width, (int)track.height, UInt(12f), trackColor));

            float knob = U(20f);
            float knobX = Mathf.Lerp(track.x + U(2f), track.x + U(22f), anim);
            GUI.DrawTexture(new Rect(knobX, track.y + U(2f), knob, knob), UiTextures.Circle((int)knob, knobColor));

            return !disabled && GUI.Button(track, GUIContent.none, GUIStyle.none);
        }

        private static float AnimateToggle(string key, bool value)
        {
            float current;
            if (!ToggleAnim.TryGetValue(key, out current))
            {
                current = value ? 1f : 0f;
            }

            float target = value ? 1f : 0f;
            current = Mathf.MoveTowards(current, target, Time.unscaledDeltaTime / ToggleAnimSeconds);
            ToggleAnim[key] = current;
            return current;
        }

        private static void DividerLine(float x, float y)
        {
            GUI.color = C(Divider);
            GUI.DrawTexture(new Rect(x, y, W - ContentX - RightPad, Mathf.Max(1f, U(1f))), UiTextures.White);
            GUI.color = C(Color.white);
        }

        // ------------------------------------------------------------------ 拖动

        private static void HandleDrag()
        {
            if (QueryWindowOpen || RequiredQuestManagerOpen)
            {
                _dragging = false;
                return;
            }

            var header = new Rect(_window.x, _window.y, W, U(60f));
            Event e = Event.current;

            if (e.type == EventType.MouseDown && e.button == 0 && header.Contains(e.mousePosition))
            {
                _dragging = true;
                _dragOffset = e.mousePosition - new Vector2(_window.x, _window.y);
            }
            else if (e.type == EventType.MouseUp)
            {
                _dragging = false;
            }
            else if (e.type == EventType.MouseDrag && _dragging)
            {
                _window.x = Mathf.Clamp(e.mousePosition.x - _dragOffset.x, 0f, Mathf.Max(0f, Screen.width - W));
                _window.y = Mathf.Clamp(e.mousePosition.y - _dragOffset.y, 0f, Mathf.Max(0f, Screen.height - H));
            }
        }

        // ------------------------------------------------------------------ 样式

        private static GUIStyle Style(int size, Color color, FontStyle fontStyle = FontStyle.Normal,
            TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            string key = $"{size}:{color.r:0.00}{color.g:0.00}{color.b:0.00}:{fontStyle}:{anchor}";
            GUIStyle style;

            if (Styles.TryGetValue(key, out style) && style != null)
            {
                return style;
            }

            style = new GUIStyle
            {
                fontSize = size,
                fontStyle = fontStyle,
                alignment = anchor,
                richText = false,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
            style.normal.textColor = color;

            Font font = UiFonts.Get(size);
            if (font != null)
            {
                style.font = font;
            }
            else if (GUI.skin != null && GUI.skin.font != null)
            {
                // Unity 6 下没有 font 的 GUIStyle 可能完全不绘制文字，这里兜底
                style.font = GUI.skin.font;
            }

            Styles[key] = style;
            return style;
        }

        private static GUIStyle StyleRich(int size)
        {
            string key = $"rich:{size}";
            GUIStyle style;

            if (Styles.TryGetValue(key, out style) && style != null)
            {
                return style;
            }

            style = new GUIStyle
            {
                fontSize = size,
                alignment = TextAnchor.MiddleLeft,
                richText = true,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
            style.normal.textColor = TextSecondary;

            Font font = UiFonts.Get(size);
            if (font != null)
            {
                style.font = font;
            }
            else if (GUI.skin != null && GUI.skin.font != null)
            {
                // Unity 6 下没有 font 的 GUIStyle 可能完全不绘制文字，这里兜底
                style.font = GUI.skin.font;
            }

            Styles[key] = style;
            return style;
        }
    }
}
