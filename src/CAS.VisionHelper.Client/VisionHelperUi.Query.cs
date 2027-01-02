using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 物品 ID 查询工具（额外窗口）与查询设置窗口。
    /// 需求见 docs/ui-redesign/rewrite-kit/03_QUERY_TOOL_SPEC.md。
    /// </summary>
    internal static partial class VisionHelperUi
    {
        internal static bool QueryWindowOpen;
        private static bool QuerySettingsOpen;

        private static string _queryInput = string.Empty;
        private static string _queryLastSubmitted = string.Empty;
        private static bool _queryFocusPending;
        private static bool _queryWasFocused;
        private static bool _queryInputError;
        private static int _querySelectedRow = -1;
        private static int _queryTooltipRow = -1;
        private static float _queryScroll;
        private static float _queryTipScroll;
        private static bool _queryScopeMenuOpen;
        private static string _queryToast;
        private static float _queryToastUntil;
        private static Rect _queryTipRect;
        private static Rect _queryActiveInfoRect;
        private static Rect _queryWindowRect;
        private static Rect _queryTableRowsRect;
        private static float _queryRowHeight;
        private static float _queryScrollMax;
        private static List<string> _queryTipLines;
        private static string _queryTipForId;

        // 每行「生成」数量（默认 1，仅正整数）；键为物品模板 ID
        private static readonly Dictionary<string, string> _queryAmounts =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private static string _queryAmountFocusId;
        private static System.Threading.Tasks.Task<ItemSpawner.Result> _queryMailTask;

        private static readonly Color QueryTipBg = new Color(0.125f, 0.153f, 0.176f, 1f);   // #20272D
        private static readonly Color QueryTipLine = new Color(0.227f, 0.271f, 0.310f, 1f); // #3A454F

        // 结果行物品名称配色：一般物品（白） · 剧情物品（金） · 任务物品（紫） · 技术物品（蓝）
        private static readonly Color QueryNameGeneral = new Color(0.949f, 0.961f, 0.969f); // #F2F5F7
        private static readonly Color QueryNameStory = new Color(1f, 0.800f, 0.361f);        // #FFCC5C
        private static readonly Color QueryNameQuest = new Color(0.780f, 0.573f, 0.918f);   // #C792EA
        private static readonly Color QueryNameTech = new Color(0.400f, 0.722f, 1f);         // #66B8FF

        private static Color QueryNameColor(byte category)
        {
            switch (category)
            {
                case ItemQueryCatalog.CategoryStory:
                    return QueryNameStory;
                case ItemQueryCatalog.CategoryQuest:
                    return QueryNameQuest;
                case ItemQueryCatalog.CategoryTech:
                    return QueryNameTech;
                default:
                    return QueryNameGeneral;
            }
        }

        /// <summary>结果行显示名：剧情物品前加 [剧情]、任务物品前加 [任务]、技术物品前加 [技术]，一般物品原样。</summary>
        private static string QueryDisplayName(ItemQueryCatalog.QueryResult item)
        {
            string name = item != null ? (item.Name ?? string.Empty) : string.Empty;
            if (item == null)
            {
                return name;
            }

            switch (item.Category)
            {
                case ItemQueryCatalog.CategoryStory:
                    return "[剧情] " + name;
                case ItemQueryCatalog.CategoryQuest:
                    return "[任务] " + name;
                case ItemQueryCatalog.CategoryTech:
                    return "[技术] " + name;
                default:
                    return name;
            }
        }

        // ------------------------------------------------------------------ 开关 / 状态

        internal static void OpenQueryWindow()
        {
            QueryWindowOpen = true;
            QuerySettingsOpen = false;
            _queryScopeMenuOpen = false;
            _queryInput = string.Empty;
            _queryLastSubmitted = string.Empty;
            _queryInputError = false;
            _querySelectedRow = -1;
            _queryTooltipRow = -1;
            _queryScroll = 0f;
            _queryTipScroll = 0f;
            _queryToast = null;
            _queryWasFocused = false;
            _queryFocusPending = true;
            _queryAmounts.Clear();
            _queryAmountFocusId = null;
            _queryMailTask = null;
            ItemIconProvider.ResetFailures();
            ItemQueryCatalog.ResetQueryState();
            ItemQueryCatalog.ClearResults();
            ItemQueryCatalog.EnsureBaseLoaded();
        }

        internal static void CloseQueryWindow()
        {
            QueryWindowOpen = false;
            QuerySettingsOpen = false;
            _queryScopeMenuOpen = false;
            _queryTooltipRow = -1;
            _querySelectedRow = -1;
            _queryFocusPending = false;
            _queryWasFocused = false;
            _queryAmounts.Clear();
            _queryAmountFocusId = null;
            _queryMailTask = null;
            ItemQueryCatalog.ResetQueryState();
            try
            {
                GUI.FocusControl(string.Empty);
            }
            catch
            {
                // 忽略
            }
        }

        /// <summary>Esc：先关 tooltip，再关设置，最后关查询窗口。返回是否已消费。</summary>
        internal static bool HandleQueryEscape()
        {
            if (!QueryWindowOpen)
            {
                return false;
            }

            if (_queryTooltipRow >= 0)
            {
                _queryTooltipRow = -1;
                return true;
            }

            if (QuerySettingsOpen)
            {
                QuerySettingsOpen = false;
                _queryScopeMenuOpen = false;
                return true;
            }

            CloseQueryWindow();
            return true;
        }

        private static void SubmitQuery()
        {
            string trimmed = (_queryInput ?? string.Empty).Trim();
            if (trimmed.Length == 0)
            {
                _queryInputError = true;
                _queryToast = "请输入物品名称或 ID";
                _queryToastUntil = Time.unscaledTime + 1.6f;
                return;
            }

            _queryInputError = false;
            _queryTooltipRow = -1;
            _queryScroll = 0f;
            _queryTipScroll = 0f;
            _queryAmounts.Clear();
            _queryAmountFocusId = null;

            QueryToolConfig config = QueryToolConfig.Current;
            bool multi = config.IsMultiLanguage;
            bool started = ItemQueryCatalog.StartQuery(trimmed, multi);
            if (started)
            {
                _queryLastSubmitted = trimmed;
                _querySelectedRow = 0;
                VisionHelperPlugin.Logger?.LogInfo(
                    $"[物品管理器] 提交查询：\"{trimmed}\" 范围={(multi ? "多语言" : "简体中文")}");
            }
            else if (!string.IsNullOrEmpty(ItemQueryCatalog.LastError))
            {
                _queryToast = ItemQueryCatalog.LastError;
                _queryToastUntil = Time.unscaledTime + 2.4f;
            }
        }

        private static void MoveQuerySelection(int delta)
        {
            IReadOnlyList<ItemQueryCatalog.QueryResult> results = ItemQueryCatalog.Results;
            if (results == null || results.Count == 0)
            {
                return;
            }

            int index = _querySelectedRow + delta;
            if (index < 0)
            {
                index = 0;
            }
            else if (index >= results.Count)
            {
                index = results.Count - 1;
            }

            _querySelectedRow = index;
            EnsureRowVisible(index);
        }

        private static void EnsureRowVisible(int index)
        {
            if (_queryRowHeight <= 0f)
            {
                return;
            }

            float top = index * _queryRowHeight;
            float bottom = top + _queryRowHeight;
            if (top < _queryScroll)
            {
                _queryScroll = top;
            }
            else if (bottom > _queryScroll + _queryTableRowsRect.height)
            {
                _queryScroll = bottom - _queryTableRowsRect.height;
            }

            _queryScroll = Mathf.Clamp(_queryScroll, 0f, Mathf.Max(0f, _queryScrollMax));
        }

        private static void CopyToClipboard(string text, string toast)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            try
            {
                GUIUtility.systemCopyBuffer = text;
                _queryToast = toast;
                _queryToastUntil = Time.unscaledTime + 1.5f;
            }
            catch
            {
                // 忽略剪贴板失败
            }
        }

        // ------------------------------------------------------------------ 生成数量输入

        private static string FilterPositiveDigits(string raw, int maxDigits)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            var sb = new System.Text.StringBuilder(maxDigits);
            for (int i = 0; i < raw.Length && sb.Length < maxDigits; i++)
            {
                char ch = raw[i];
                if (ch >= '0' && ch <= '9')
                {
                    sb.Append(ch);
                }
            }

            // 去掉前导 0（"0" 本身视为尚未输入完成，留空，失焦时回退为 1）
            int start = 0;
            while (start < sb.Length - 1 && sb[start] == '0')
            {
                start++;
            }

            string result = start > 0 ? sb.ToString(start, sb.Length - start) : sb.ToString();
            return result == "0" ? string.Empty : result;
        }

        private static string GetQueryAmount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return "1";
            }

            string value;
            if (_queryAmounts.TryGetValue(itemId, out value) && !string.IsNullOrEmpty(value))
            {
                return value;
            }

            return "1";
        }

        private static int ParseQueryAmount(string itemId)
        {
            string text = GetQueryAmount(itemId);
            int value;
            if (!int.TryParse(text, out value) || value < 1)
            {
                value = 1;
            }

            if (value > ItemSpawner.MaxAmount)
            {
                value = ItemSpawner.MaxAmount;
            }

            return value;
        }

        private static void NormalizeQueryAmount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || !_queryAmounts.ContainsKey(itemId))
            {
                return;
            }

            string value = _queryAmounts[itemId];
            int parsed;
            if (string.IsNullOrEmpty(value) || !int.TryParse(value, out parsed) || parsed < 1)
            {
                _queryAmounts[itemId] = "1";
            }
            else if (parsed > ItemSpawner.MaxAmount)
            {
                _queryAmounts[itemId] = ItemSpawner.MaxAmount.ToString();
            }
        }

        private static void HandleQueryGenerate(ItemQueryCatalog.QueryResult item)
        {
            if (item == null || string.IsNullOrEmpty(item.Id))
            {
                return;
            }

            int count = ParseQueryAmount(item.Id);
            if (ItemSpawner.IsInRaid())
            {
                // 战局内：必须在主线程创建 / 生成掉落物（模型 bundle 未加载时挂起，由 PollRaidSpawnNotice 完成）
                ItemSpawner.Result result = ItemSpawner.GenerateInRaid(item.Id, item.Name, count);
                _queryToast = result.Message;
                _queryToastUntil = Time.unscaledTime + (result.Success ? 2.6f : 3.6f);
                if (!result.Success)
                {
                    VisionHelperPlugin.Logger?.LogWarning(
                        $"[物品管理器] 生成失败：{item.Name}（{item.Id}）×{count}：{result.Message}");
                }

                return;
            }

            // 非战局：后台独立线程发送 spt give（避免阻塞主线程 / 死锁），窗口每帧轮询结果
            if (_queryMailTask != null && !_queryMailTask.IsCompleted)
            {
                _queryToast = "上一条发放请求仍在发送，请稍候…";
                _queryToastUntil = Time.unscaledTime + 1.8f;
                return;
            }

            ItemSpawner.MailContext context;
            string error;
            if (!ItemSpawner.TryPrepareMail(out context, out error))
            {
                _queryToast = error;
                _queryToastUntil = Time.unscaledTime + 3.2f;
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 无法发送 spt give：" + error);
                return;
            }

            _queryMailTask = ItemSpawner.StartMailGive(context, item.Id, item.Name, count);
            _queryToast = "正在通过 spt give 发放到邮箱…";
            _queryToastUntil = Time.unscaledTime + 15f;
        }

        private static void PollRaidSpawnNotice()
        {
            ItemSpawner.TickPendingRaidSpawn();
            ItemSpawner.Result notice;
            if (!ItemSpawner.TryTakePendingRaidNotice(out notice))
            {
                return;
            }

            _queryToast = notice.Message;
            _queryToastUntil = Time.unscaledTime + (notice.Success ? 2.8f : 3.8f);
            if (!notice.Success)
            {
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 生成失败：" + notice.Message);
            }
        }

        private static void PollQueryMailTask()
        {
            if (_queryMailTask == null || !_queryMailTask.IsCompleted)
            {
                return;
            }

            System.Threading.Tasks.Task<ItemSpawner.Result> task = _queryMailTask;
            _queryMailTask = null;
            ItemSpawner.Result result;
            try
            {
                result = task.GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                result = new ItemSpawner.Result { Success = false, Message = "发送 spt give 失败：" + ex.Message };
            }

            _queryToast = result.Message;
            _queryToastUntil = Time.unscaledTime + (result.Success ? 2.8f : 3.8f);
            if (!result.Success)
            {
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 生成失败：" + result.Message);
            }
        }

        // ------------------------------------------------------------------ 绘制入口

        private static void DrawQueryOverlay()
        {
            if (!QueryWindowOpen)
            {
                return;
            }

            if (ItemQueryCatalog.JobRunning)
            {
                ItemQueryCatalog.AdvanceQuery();
            }

            PollQueryMailTask();
            PollRaidSpawnNotice();

            DrawQueryDim();
            DrawQueryWindow();

            if (QuerySettingsOpen)
            {
                DrawQuerySettingsWindow();
            }
        }

        private static void DrawQueryDim()
        {
            DsSq(_window, 22f, new Color(0f, 0f, 0f, 0.55f), NWindow);
        }

        private static void DrawQueryWindow()
        {
            float qw = U(760f);
            float qh = U(458f);
            float wx = _window.x + (W - qw) * 0.5f;
            float wy = _window.y + (H - qh) * 0.5f;
            var win = new Rect(wx, wy, qw, qh);
            _queryWindowRect = win;

            Event e = Event.current;
            QueryToolConfig config = QueryToolConfig.Current;

            // 键盘（Esc 已由 Draw 顶层先处理）
            if (!QuerySettingsOpen && e != null && e.type == EventType.KeyDown)
            {
                string focusedControl = GUI.GetNameOfFocusedControl();
                bool inputFocused = focusedControl == "cas_query_input";
                bool amountFocused = focusedControl != null
                                     && focusedControl.StartsWith("cas_query_num_", StringComparison.Ordinal);
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    if (amountFocused)
                    {
                        NormalizeQueryAmount(focusedControl.Substring("cas_query_num_".Length));
                        GUI.FocusControl(string.Empty);
                    }
                    else
                    {
                        SubmitQuery();
                    }

                    e.Use();
                }
                else if (!inputFocused && !amountFocused && e.keyCode == KeyCode.UpArrow)
                {
                    MoveQuerySelection(-1);
                    e.Use();
                }
                else if (!inputFocused && !amountFocused && e.keyCode == KeyCode.DownArrow)
                {
                    MoveQuerySelection(1);
                    e.Use();
                }
                else if (!inputFocused && !amountFocused && e.keyCode == KeyCode.Space && _querySelectedRow >= 0)
                {
                    ToggleQueryTooltip(_querySelectedRow);
                    e.Use();
                }
            }

            // 阴影 + 窗口
            DsSq(wx + U(2f), wy + U(8f), qw, qh, 20f, new Color(0f, 0f, 0f, 0.45f), NWindow);
            DsCard(win, 20f, PanelBg, AppLine, NWindow);

            float headerH = U(74f);
            DrawQueryHeader(win, headerH);
            if (!QueryWindowOpen)
            {
                return;
            }

            // 搜索区
            float rowY = wy + headerH + U(16f);
            float inputH = U(38f);
            float btnW = U(86f);
            var inputRect = new Rect(wx + U(20f), rowY, qw - U(40f) - U(10f) - btnW, inputH);
            var searchBtnRect = new Rect(inputRect.xMax + U(10f), rowY, btnW, inputH);

            GUI.SetNextControlName("cas_query_input");
            bool focused = GUI.GetNameOfFocusedControl() == "cas_query_input";
            DsFieldBackground(inputRect, focused, 11f);
            if (_queryInputError)
            {
                // 红色边框提示：在输入框填充之后、文字之前绘制，避免遮盖输入内容
                DsSq(inputRect, 11f, Danger, NControl);
                float errInset = U(1f);
                DsSq(inputRect.x + errInset, inputRect.y + errInset, inputRect.width - errInset * 2f,
                    inputRect.height - errInset * 2f, 10f, WindowBg, NControl);
            }

            DsIcon(inputRect.x + U(12f), inputRect.center.y - U(8f), U(16f), "search.png", TextSecondary);

            float keycapW = DsMeasure("Enter", 9f, true, true).x + U(14f);
            var keycapRect = new Rect(inputRect.xMax - U(10f) - keycapW, inputRect.center.y - U(10.5f),
                keycapW, U(21f));
            bool instant = config.InstantSearch;
            DsKeycap(keycapRect, "Enter", instant, instant ? 0.55f : 1f);

            var fieldRect = new Rect(inputRect.x + U(36f), inputRect.y + U(3f),
                inputRect.width - U(36f) - keycapW - U(20f), inputRect.height - U(6f));
            GUIStyle inputStyle = DsStyle(12f, _queryInputError ? Danger : TextPrimary, false, TextAnchor.MiddleLeft);
            string before = _queryInput;
            string typed = GUI.TextField(fieldRect, _queryInput ?? string.Empty, inputStyle);
            if (!string.Equals(typed, before, StringComparison.Ordinal))
            {
                _queryInput = typed;
                _queryInputError = false;
            }

            if (_queryFocusPending)
            {
                GUI.FocusControl("cas_query_input");
                _queryFocusPending = false;
            }

            bool afterFocus = GUI.GetNameOfFocusedControl() == "cas_query_input";
            if (instant && _queryWasFocused && !afterFocus)
            {
                string trimmed = (_queryInput ?? string.Empty).Trim();
                if (trimmed.Length > 0 && !string.Equals(trimmed, _queryLastSubmitted, StringComparison.Ordinal))
                {
                    SubmitQuery();
                }
            }

            _queryWasFocused = afterFocus;

            // 搜索键：即时搜索开启时禁用
            if (DsButton(searchBtnRect, "搜索", true, instant || QuerySettingsOpen, "search.png", 11f))
            {
                SubmitQuery();
            }

            // 结果表
            float tableY = rowY + inputH + U(12f);
            float footerH = U(46f);
            float tableH = wy + qh - footerH - tableY;
            var tableRect = new Rect(wx + U(20f), tableY, qw - U(40f), tableH);
            DrawQueryTable(tableRect);

            DrawQueryFooter(win, footerH);

            // 提示条（toast）
            if (!string.IsNullOrEmpty(_queryToast) && Time.unscaledTime < _queryToastUntil)
            {
                GUIStyle ts = DsStyle(10f, TextPrimary);
                float tw = ts.CalcSize(new GUIContent(_queryToast)).x + U(24f);
                var toastRect = new Rect(wx + (qw - tw) * 0.5f, wy + qh - U(84f), tw, U(28f));
                DsSq(toastRect, 14f, QueryTipLine, 2f);
                float ins = U(1f);
                DsSq(toastRect.x + ins, toastRect.y + ins, toastRect.width - ins * 2f, toastRect.height - ins * 2f,
                    13f, QueryTipBg, 2f);
                DsLabel(toastRect, _queryToast, 10f, TextPrimary, false, TextAnchor.MiddleCenter);
            }

            // Tooltip
            if (_queryTooltipRow >= 0 && !ItemQueryCatalog.JobRunning)
            {
                DrawQueryTooltip(tableRect);
            }

            // 点击 tooltip / 图标外部关闭 tooltip
            if (_queryTooltipRow >= 0 && e != null && e.type == EventType.MouseDown && e.button == 0)
            {
                if (!_queryTipRect.Contains(e.mousePosition) && !_queryActiveInfoRect.Contains(e.mousePosition)
                    && !QuerySettingsOpen)
                {
                    _queryTooltipRow = -1;
                }
            }
        }

        private static void DrawQueryHeader(Rect win, float headerH)
        {
            float x = win.x + U(20f);
            float cy = win.y + headerH * 0.5f;
            var logo = new Rect(x, cy - U(18f), U(36f), U(36f));
            DsIconBadge(logo, "search.png", AccentSoft, Accent, 11f, NControl, 0.52f, true,
                new Color(Accent.r, Accent.g, Accent.b, 0.28f));
            DsLabel(x + U(48f), cy - U(15f), U(420f), U(22f), "物品管理器", 17f, TextPrimary, true);
            DsLabel(x + U(48f), cy + U(2f), U(520f), U(16f), "查询 SPT 物品、复制 ID，并生成到邮箱或战局", 10f,
                TextSecondary);

            // 右上：从右到左 关闭 X、设置齿轮
            float btn = U(30f);
            var closeRect = new Rect(win.xMax - U(20f) - btn, cy - btn * 0.5f, btn, btn);
            var gearRect = new Rect(closeRect.x - U(8f) - btn, cy - btn * 0.5f, btn, btn);
            if (DsIconButton(closeRect, "close.png", 9f, QuerySettingsOpen, false, 0.52f, "关闭物品管理器"))
            {
                CloseQueryWindow();
                return;
            }

            if (DsIconButton(gearRect, "gear.png", 9f, QuerySettingsOpen, QuerySettingsOpen, 0.52f, "物品管理器设置"))
            {
                QuerySettingsOpen = !QuerySettingsOpen;
                _queryScopeMenuOpen = false;
                _queryTooltipRow = -1;
            }

            DsLine(win.x, win.xMax, win.y + headerH, Divider);
        }

        private static void DrawQueryTable(Rect tableRect)
        {
            DsCard(tableRect, 12f, PanelBg, Divider, NCard);

            float headerH = U(34f);
            float pad = U(14f);
            float gap = U(12f);
            float iconW = U(34f);
            float iconGap = U(8f);

            // 行内列布局（行分组内使用同一组设计单位；表头按 tableRect.x 偏移对齐）：
            // [物品图标] [物品名称] [物品 ID] ... [数量输入] [生成 +] [复制 ID（文件）] [描述 ⓘ]
            float rowW = tableRect.width - U(2f);
            float infoArea = U(34f);
            float actionW = U(28f);
            float actionGap = U(4f);
            float amountW = U(48f);
            float rightEdge = rowW - pad;
            float infoCxLocal = rightEdge - infoArea * 0.5f;
            float copyX = rightEdge - infoArea - U(10f) - actionW;
            float genX = copyX - actionGap - actionW;
            float amountX = genX - U(6f) - amountW;
            float leftW = amountX - U(10f) - pad;
            float textW = Mathf.Max(U(60f), leftW - iconW - iconGap);
            float nameW = (textW - gap) * 0.42f;
            float idW = textW - gap - nameW;
            float nameLocalX = pad + iconW + iconGap;
            float nameX = tableRect.x + nameLocalX;
            float idX = tableRect.x + nameLocalX + nameW + gap;

            // 表头：上两角连续曲率、下边平直
            float hx = tableRect.x + U(1f);
            float hy = tableRect.y + U(1f);
            float hw = tableRect.width - U(2f);
            DsSq(hx, hy, hw, headerH - U(1f), 11f, Surface2, NCard, 1 | 2);
            float hcy = hy + (headerH - U(1f)) * 0.5f;
            DsLabel(nameX, hcy - U(8f), nameW, U(16f), "物品名称", 9.5f, TextSecondary, true);
            DsLabel(idX, hcy - U(8f), idW, U(16f), "物品 ID", 9.5f, TextSecondary, true);
            DsLabel(tableRect.x + infoCxLocal - U(22f), hcy - U(8f), U(44f), U(16f), "描述", 9.5f, TextSecondary, true,
                TextAnchor.MiddleCenter);
            DsLabel(tableRect.x + amountX - U(4f), hcy - U(8f), amountW + U(8f), U(16f), "数量", 9.5f, TextSecondary,
                true, TextAnchor.MiddleCenter);
            DsLine(tableRect.x, tableRect.xMax, tableRect.y + headerH, Divider);

            float rowsTop = tableRect.y + headerH + U(1f);
            float rowsH = Mathf.Max(1f, tableRect.yMax - U(1f) - rowsTop);
            var rowsRect = new Rect(tableRect.x + U(1f), rowsTop, tableRect.width - U(2f), rowsH);
            _queryTableRowsRect = rowsRect;
            _queryRowHeight = U(48f);
            _queryActiveInfoRect = new Rect(-1f, -1f, 0f, 0f);

            bool jobRunning = ItemQueryCatalog.JobRunning;
            IReadOnlyList<ItemQueryCatalog.QueryResult> results = ItemQueryCatalog.Results;
            bool hasQuery = !string.IsNullOrEmpty(ItemQueryCatalog.LastQuery);

            if (jobRunning)
            {
                DrawQuerySkeleton(rowsRect);
                return;
            }

            if (!hasQuery && results.Count == 0 && string.IsNullOrEmpty(ItemQueryCatalog.LastError))
            {
                DrawQueryHintState(rowsRect);
                return;
            }

            if (results.Count == 0)
            {
                DrawQueryEmptyState(rowsRect);
                return;
            }

            // 滚动
            _queryScrollMax = Mathf.Max(0f, results.Count * _queryRowHeight - rowsRect.height);
            Event e = Event.current;
            if (e != null && e.type == EventType.ScrollWheel && rowsRect.Contains(e.mousePosition))
            {
                _queryScroll = Mathf.Clamp(_queryScroll + e.delta.y * U(24f), 0f, _queryScrollMax);
                _queryTooltipRow = -1;
                e.Use();
            }

            _queryScroll = Mathf.Clamp(_queryScroll, 0f, _queryScrollMax);
            if (_querySelectedRow >= results.Count)
            {
                _querySelectedRow = results.Count - 1;
            }

            int first = Mathf.Clamp(Mathf.FloorToInt(_queryScroll / _queryRowHeight), 0, Mathf.Max(0, results.Count - 1));
            int last = Mathf.Min(results.Count - 1,
                Mathf.CeilToInt((_queryScroll + rowsRect.height) / _queryRowHeight));

            Vector2 mouseGroup = e != null
                ? e.mousePosition - new Vector2(rowsRect.x, rowsRect.y)
                : new Vector2(-1f, -1f);
            Vector2 windowOrigin = new Vector2(rowsRect.x, rowsRect.y);

            // 焦点离开某行数量框时，把空值 / 0 归一回 1
            string focusedControl = GUI.GetNameOfFocusedControl();
            string focusedAmountId = focusedControl != null
                                     && focusedControl.StartsWith("cas_query_num_", StringComparison.Ordinal)
                ? focusedControl.Substring("cas_query_num_".Length)
                : null;
            if (_queryAmountFocusId != null
                && !string.Equals(_queryAmountFocusId, focusedAmountId, StringComparison.Ordinal))
            {
                NormalizeQueryAmount(_queryAmountFocusId);
            }

            _queryAmountFocusId = focusedAmountId;
            bool inRaid = ItemSpawner.IsInRaid();
            string generateTip = inRaid
                ? "生成：在玩家位置生成掉落物（数量见左侧输入框）"
                : "生成：通过 spt give 发放到邮箱（数量见左侧输入框）";

            GUI.BeginGroup(rowsRect);
            try
            {
                for (int i = first; i <= last; i++)
                {
                    ItemQueryCatalog.QueryResult item = results[i];
                    float rowY = i * _queryRowHeight - _queryScroll;
                    var rowRect = new Rect(0f, rowY, rowsRect.width, _queryRowHeight);
                    bool tooltipActive = _queryTooltipRow == i;
                    bool hover = rowRect.Contains(mouseGroup);
                    bool selected = _querySelectedRow == i;

                    if (tooltipActive)
                    {
                        DsFill(rowRect, AccentSoft);
                        DsSq(0f, rowY + U(8f), U(3f), _queryRowHeight - U(16f), 1.5f, Accent, 2f);
                    }
                    else if (selected || hover)
                    {
                        DsFill(rowRect, selected ? new Color(1f, 1f, 1f, 0.045f) : new Color(1f, 1f, 1f, 0.025f));
                    }

                    float cy = rowY + _queryRowHeight * 0.5f;

                    // 物品图标（物品名左侧）：圆角底板 + 游戏物品图标；加载中 / 不可用时显示箱子占位图标
                    var itemIconRect = new Rect(pad, cy - iconW * 0.5f, iconW, iconW);
                    DsSq(itemIconRect, 9f, tooltipActive || selected || hover ? Surface3 : Surface2, NControl);
                    Texture2D itemIconTex;
                    Rect itemIconUv;
                    bool itemIconFull;
                    if (ItemIconProvider.TryGet(item.Id, out itemIconTex, out itemIconUv, out itemIconFull))
                    {
                        Color prevColor = GUI.color;
                        GUI.color = new Color(1f, 1f, 1f, _fade);
                        var drawRect = new Rect(itemIconRect.x + U(2f), itemIconRect.y + U(2f),
                            itemIconRect.width - U(4f), itemIconRect.height - U(4f));
                        if (itemIconFull)
                        {
                            GUI.DrawTexture(drawRect, itemIconTex, ScaleMode.ScaleToFit, true);
                        }
                        else
                        {
                            GUI.DrawTextureWithTexCoords(drawRect, itemIconTex, itemIconUv, true);
                        }

                        GUI.color = prevColor;
                    }
                    else
                    {
                        DsIcon(itemIconRect.center.x - U(9f), itemIconRect.center.y - U(9f), U(18f), "box.png",
                            TextFaint, 0.85f);
                    }

                    DsLabel(nameLocalX, cy - U(10f), nameW, U(20f), QueryDisplayName(item), 11f,
                        QueryNameColor(item.Category), false, TextAnchor.MiddleLeft, false, true);
                    DsLabel(nameLocalX + nameW + gap, cy - U(10f), idW, U(20f), item.Id ?? string.Empty, 10f,
                        TextSecondary, false, TextAnchor.MiddleLeft, true, true);

                    // 描述列：统一圆圈 i 图标
                    float iconCenterX = infoCxLocal;
                    var infoRect = new Rect(iconCenterX - U(13f), cy - U(13f), U(26f), U(26f));
                    if (tooltipActive)
                    {
                        DsCircle(iconCenterX, cy, U(26f), AccentSoft);
                    }
                    else if (hover)
                    {
                        DsCircle(iconCenterX, cy, U(26f), HoverBg);
                    }

                    DsIcon(iconCenterX - U(9f), cy - U(9f), U(18f), "info.png",
                        tooltipActive ? Accent : (hover ? TextPrimary : TextSecondary));

                    if (GUI.Button(infoRect, GUIContent.none, GUIStyle.none))
                    {
                        ToggleQueryTooltip(i);
                    }

                    // 复制 ID：文件图标按钮
                    var copyBtnRect = new Rect(copyX, cy - U(14f), actionW, U(28f));
                    if (DsRowIconButton(copyBtnRect, "file.png", false, false, "复制物品 ID", windowOrigin))
                    {
                        _querySelectedRow = i;
                        if (_queryTooltipRow >= 0 && _queryTooltipRow != i)
                        {
                            _queryTooltipRow = -1;
                        }

                        CopyToClipboard(item.Id, "已复制物品 ID");
                    }

                    // 生成：+ 号按钮（数量取左侧输入框）
                    var genBtnRect = new Rect(genX, cy - U(14f), actionW, U(28f));
                    if (DsRowIconButton(genBtnRect, "plus.png", false, false, generateTip, windowOrigin))
                    {
                        _querySelectedRow = i;
                        HandleQueryGenerate(item);
                    }

                    // 数量输入框：只能填正整数，默认 1
                    var amountRect = new Rect(amountX, cy - U(13f), amountW, U(26f));
                    string amountControl = "cas_query_num_" + item.Id;
                    bool amountFocused = focusedControl == amountControl;
                    GUI.SetNextControlName(amountControl);
                    DsFieldBackground(amountRect, amountFocused, 8f);
                    string amountText = GetQueryAmount(item.Id);
                    if (!amountFocused && (string.IsNullOrEmpty(amountText) || amountText == "0"))
                    {
                        amountText = "1";
                        _queryAmounts[item.Id] = amountText;
                    }

                    GUIStyle amountStyle = DsStyle(10f, TextPrimary, false, TextAnchor.MiddleCenter);
                    string typedAmount = GUI.TextField(
                        new Rect(amountRect.x + U(2f), amountRect.y + U(2f), amountRect.width - U(4f),
                            amountRect.height - U(4f)),
                        amountText, amountStyle);
                    if (!string.Equals(typedAmount, amountText, StringComparison.Ordinal))
                    {
                        _queryAmounts[item.Id] = FilterPositiveDigits(typedAmount, 4);
                    }

                    // 行点击：仅选中 / 关闭其它行 tooltip（不再复制 ID）
                    var selectRect = new Rect(0f, rowY, amountX - U(10f), _queryRowHeight);
                    if (GUI.Button(selectRect, GUIContent.none, GUIStyle.none))
                    {
                        _querySelectedRow = i;
                        if (_queryTooltipRow >= 0 && _queryTooltipRow != i)
                        {
                            _queryTooltipRow = -1;
                        }
                    }

                    DsLine(0f, rowsRect.width, rowY + _queryRowHeight - U(1f), Divider);
                }
            }
            finally
            {
                GUI.EndGroup();
            }

            // 记录选中/激活行的图标位置（供 tooltip 定位与外部点击判断）
            if (_queryTooltipRow >= 0 && _queryTooltipRow < results.Count)
            {
                float rowY = _queryTooltipRow * _queryRowHeight - _queryScroll;
                float circleX = rowsRect.x + infoCxLocal;
                float circleY = rowsRect.y + rowY + _queryRowHeight * 0.5f;
                _queryActiveInfoRect = new Rect(circleX - U(13f), circleY - U(13f), U(26f), U(26f));
            }

            // 滚动条
            if (_queryScrollMax > 0f)
            {
                float trackW = U(3f);
                float trackX = tableRect.xMax - U(8f);
                float trackY = rowsRect.y + U(3f);
                float trackH = rowsRect.height - U(6f);
                DsSq(trackX, trackY, trackW, trackH, 1.5f, new Color(1f, 1f, 1f, 0.06f), 2f);
                float thumbH = Mathf.Clamp(trackH * (rowsRect.height / (results.Count * _queryRowHeight)),
                    U(26f), trackH);
                float thumbY = trackY + (trackH - thumbH) * Mathf.Clamp01(_queryScroll / _queryScrollMax);
                DsSq(trackX, thumbY, trackW, thumbH, 1.5f, new Color(1f, 1f, 1f, 0.32f), 2f);
            }
        }

        private static void ToggleQueryTooltip(int index)
        {
            if (_queryTooltipRow == index)
            {
                _queryTooltipRow = -1;
                return;
            }

            _queryTooltipRow = index;
            _querySelectedRow = index;
            _queryTipScroll = 0f;
        }

        private static void DrawQuerySkeleton(Rect rowsRect)
        {
            float rowH = U(48f);
            float pulse = 0.55f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f);
            int rows = Mathf.CeilToInt(rowsRect.height / rowH);
            for (int i = 0; i < rows; i++)
            {
                float y = rowsRect.y + i * rowH;
                float cy = y + rowH * 0.5f;
                DsSq(rowsRect.x + U(14f), cy - U(6f), rowsRect.width * 0.24f, U(12f), 6f, Surface2, NControl, 15, pulse);
                DsSq(rowsRect.x + rowsRect.width * 0.40f, cy - U(6f), rowsRect.width * 0.32f, U(12f), 6f,
                    Surface2, NControl, 15, pulse);
                DsSq(rowsRect.xMax - U(14f) - U(54f), cy - U(6f), U(54f), U(12f), 6f, Surface2, NControl, 15, pulse);
            }

            DsLabel(rowsRect.x, rowsRect.center.y - U(10f), rowsRect.width, U(20f), "正在读取多语言名称并查询…", 10f,
                TextSecondary, false, TextAnchor.MiddleCenter);
        }

        private static void DrawQueryHintState(Rect rowsRect)
        {
            var icon = new Rect(rowsRect.center.x - U(20f), rowsRect.center.y - U(52f), U(40f), U(40f));
            DsIconBadge(icon, "search.png", AccentSoft, Accent, 12f, NControl, 0.50f);
            DsLabel(rowsRect.x, rowsRect.center.y + U(2f), rowsRect.width, U(20f),
                "输入物品名称或 ID 后按 Enter 或点击「搜索」", 11f, TextPrimary, true, TextAnchor.MiddleCenter);
            DsLabel(rowsRect.x, rowsRect.center.y + U(24f), rowsRect.width, U(18f),
                "先按名称匹配，再按 ID 匹配 · 每次查询整体替换结果", 10f, TextSecondary, false,
                TextAnchor.MiddleCenter);
        }

        private static void DrawQueryEmptyState(Rect rowsRect)
        {
            string err = ItemQueryCatalog.LastError;
            if (!string.IsNullOrEmpty(err))
            {
                DsLabel(rowsRect.x, rowsRect.center.y - U(26f), rowsRect.width, U(20f),
                    "查询失败", 12f, Danger, true, TextAnchor.MiddleCenter);
                DsLabel(rowsRect.x + U(20f), rowsRect.center.y - U(2f), rowsRect.width - U(40f), U(20f),
                    err, 10f, TextSecondary, false, TextAnchor.MiddleCenter, false, true);
                var retry = new Rect(rowsRect.center.x - U(40f), rowsRect.center.y + U(26f), U(80f), U(28f));
                if (DsButton(retry, "重试", false, false, null, 9f))
                {
                    SubmitQuery();
                }

                return;
            }

            DsLabel(rowsRect.x, rowsRect.center.y - U(18f), rowsRect.width, U(22f), "未找到匹配物品", 12f,
                TextPrimary, true, TextAnchor.MiddleCenter);
            DsLabel(rowsRect.x, rowsRect.center.y + U(8f), rowsRect.width, U(18f),
                "请检查名称、ID 或查询范围。", 10f, TextSecondary, false, TextAnchor.MiddleCenter);
        }

        private static void DrawQueryFooter(Rect win, float footerH)
        {
            float y = win.yMax - footerH;
            float cy = y + footerH * 0.5f;
            float x = win.x + U(20f);
            string err = ItemQueryCatalog.LastError;
            if (!string.IsNullOrEmpty(err))
            {
                DsLabel(x, cy - U(8f), win.width - U(40f), U(16f), err, 9.5f, Danger, false, TextAnchor.MiddleLeft,
                    false, true);
                return;
            }

            int total = ItemQueryCatalog.LastTotal;
            bool job = ItemQueryCatalog.JobRunning;
            if (job)
            {
                DsLabel(x, cy - U(8f), U(400f), U(16f), "正在查询…", 9.5f, TextSecondary);
            }
            else if (!string.IsNullOrEmpty(ItemQueryCatalog.LastQuery))
            {
                string countText = total + " 条结果";
                float cw = DsMeasure(countText, 9.5f, true).x;
                DsLabel(x, cy - U(8f), cw + U(6f), U(16f), countText, 9.5f, TextPrimary, true);
                string tail = " · 先按名称匹配，再按 ID 匹配";
                if (total > 200)
                {
                    tail += "（显示前 200 条）";
                }

                DsLabel(x + cw, cy - U(8f), U(380f), U(16f), tail, 9.5f, TextSecondary);
            }

            string scope = "查询范围：" + QueryToolConfig.Current.NameScope;
            DsLabel(win.x, cy - U(8f), win.width - U(20f), U(16f), scope, 9.5f, TextSecondary, false,
                TextAnchor.MiddleRight);
        }

        // ------------------------------------------------------------------ Tooltip

        private static void DrawQueryTooltip(Rect tableRect)
        {
            IReadOnlyList<ItemQueryCatalog.QueryResult> results = ItemQueryCatalog.Results;
            if (_queryTooltipRow < 0 || _queryTooltipRow >= results.Count)
            {
                _queryTooltipRow = -1;
                return;
            }

            if (_queryActiveInfoRect.width <= 0f || _queryActiveInfoRect.y < _queryTableRowsRect.y
                || _queryActiveInfoRect.yMax > _queryTableRowsRect.yMax)
            {
                _queryTooltipRow = -1;
                return;
            }

            ItemQueryCatalog.QueryResult item = results[_queryTooltipRow];
            float tipW = U(300f);
            float pad = U(13f);
            string desc = string.IsNullOrEmpty(item.Description) ? "暂无描述" : item.Description;

            if (!string.Equals(_queryTipForId, item.Id, StringComparison.Ordinal))
            {
                _queryTipForId = item.Id;
                _queryTipScroll = 0f;
                _queryTipLines = WrapQueryText(desc, 10f, tipW - pad * 2f);
            }

            List<string> lines = _queryTipLines ?? new List<string>();
            float lineH = U(16.5f);
            int maxLines = 9;
            int totalLines = lines.Count;
            int maxScroll = Mathf.Max(0, totalLines - maxLines);
            int firstLine = Mathf.Clamp(Mathf.FloorToInt(_queryTipScroll), 0, maxScroll);
            int shown = Mathf.Min(maxLines, totalLines - firstLine);
            float contentH = U(16f) + U(6f) + shown * lineH + U(8f) + U(20f) + pad * 2f;
            float tipH = contentH;

            // 锚定在 ⓘ 图标下方；靠近底部时翻转到上方
            float anchorX = _queryActiveInfoRect.center.x;
            float anchorY = _queryActiveInfoRect.yMax;
            float tx = anchorX - tipW + U(14f);
            float ty = anchorY + U(8f);
            if (ty + tipH > _queryWindowRect.yMax - U(10f))
            {
                ty = _queryActiveInfoRect.y - U(8f) - tipH;
            }

            tx = Mathf.Clamp(tx, _queryWindowRect.x + U(10f), _queryWindowRect.xMax - tipW - U(10f));
            ty = Mathf.Clamp(ty, _queryWindowRect.y + U(10f), _queryWindowRect.yMax - tipH - U(10f));
            var tipRect = new Rect(tx, ty, tipW, tipH);
            _queryTipRect = tipRect;

            // 滚轮滚动长描述
            Event e = Event.current;
            if (e != null && e.type == EventType.ScrollWheel && tipRect.Contains(e.mousePosition) && maxScroll > 0)
            {
                _queryTipScroll = Mathf.Clamp(_queryTipScroll + e.delta.y * 1.5f, 0f, maxScroll);
                e.Use();
                firstLine = Mathf.Clamp(Mathf.FloorToInt(_queryTipScroll), 0, maxScroll);
                shown = Mathf.Min(maxLines, totalLines - firstLine);
            }

            DsSq(tx + U(2f), ty + U(5f), tipW, tipH, 13f, new Color(0f, 0f, 0f, 0.35f), NCard);
            DsCard(tipRect, 13f, QueryTipBg, QueryTipLine, NCard);

            float cy = ty + pad;
            DsLabel(tx + pad, cy, tipW - pad * 2f, U(16f), "物品描述", 9f, Accent, true, TextAnchor.MiddleLeft);
            cy += U(16f) + U(6f);
            for (int i = 0; i < shown; i++)
            {
                DsLabel(tx + pad, cy, tipW - pad * 2f, lineH, lines[firstLine + i], 10f,
                    new Color(0.843f, 0.871f, 0.894f), false, TextAnchor.MiddleLeft, false, true);
                cy += lineH;
            }

            cy = ty + tipH - pad - U(18f);
            DsLine(tx + pad, tx + tipW - pad, cy - U(2f), QueryTipLine);
            DsIcon(tx + pad, cy + U(2f), U(12f), "info.png", TextSecondary);
            DsLabel(tx + pad + U(18f), cy, tipW - pad * 2f - U(18f), U(18f),
                maxScroll > 0 ? "滚轮查看更多 · 再次点击或按 Esc 关闭" : "再次点击同一图标或按 Esc 关闭", 9f,
                TextSecondary);
        }

        private static List<string> WrapQueryText(string text, float designSize, float maxWidthPx)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return lines;
            }

            GUIStyle style = DsStyle(designSize, TextPrimary);
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] paragraphs = normalized.Split('\n');
            for (int p = 0; p < paragraphs.Length; p++)
            {
                string para = paragraphs[p];
                if (para.Length == 0)
                {
                    lines.Add(string.Empty);
                    continue;
                }

                var current = new System.Text.StringBuilder();
                for (int i = 0; i < para.Length; i++)
                {
                    char ch = para[i];
                    current.Append(ch);
                    if (style.CalcSize(new GUIContent(current.ToString())).x > maxWidthPx && current.Length > 1)
                    {
                        current.Length -= 1;
                        lines.Add(current.ToString());
                        current.Length = 0;
                        current.Append(ch);
                    }
                }

                if (current.Length > 0)
                {
                    lines.Add(current.ToString());
                }
            }

            return lines;
        }

        // ------------------------------------------------------------------ 查询设置窗口

        private static void DrawQuerySettingsWindow()
        {
            QueryToolConfig config = QueryToolConfig.Current;
            float sw = U(520f);
            float sh = U(310f);
            float sx = _window.x + (W - sw) * 0.5f;
            float sy = _window.y + (H - sh) * 0.5f;
            var panel = new Rect(sx, sy, sw, sh);

            // 设置窗口出现时，再压暗查询窗口
            if (QueryWindowOpen)
            {
                DsSq(_queryWindowRect, 20f, new Color(0f, 0f, 0f, 0.35f), NWindow);
            }

            DsSq(sx + U(2f), sy + U(8f), sw, sh, 20f, new Color(0f, 0f, 0f, 0.45f), NWindow);
            DsCard(panel, 20f, PanelBg, AppLine, NWindow);

            // 头部
            float headerH = U(64f);
            float cy = sy + headerH * 0.5f;
            float x0 = sx + U(20f);
            var logo = new Rect(x0, cy - U(18f), U(36f), U(36f));
            DsIconBadge(logo, "gear.png", AccentSoft, Accent, 11f, NControl, 0.52f, true,
                new Color(Accent.r, Accent.g, Accent.b, 0.28f));
            DsLabel(x0 + U(48f), cy - U(11f), U(340f), U(22f), "查询设置", 16f, TextPrimary, true);
            var closeRect = new Rect(panel.xMax - U(20f) - U(30f), cy - U(15f), U(30f), U(30f));
            if (DsIconButton(closeRect, "close.png", 9f, false, false, 0.50f, "关闭查询设置"))
            {
                QuerySettingsOpen = false;
                _queryScopeMenuOpen = false;
                return;
            }

            DsLine(sx, sx + sw, sy + headerH, Divider);

            float bodyX = sx + U(20f);
            float bodyW = sw - U(40f);
            float y = sy + headerH + U(8f);

            // 1. 物品名称查询范围
            float item1H = U(80f);
            DsLabel(bodyX, y + U(12f), bodyW - U(150f), U(20f), "物品名称查询范围", 12f, TextPrimary, true);
            DsLabel(bodyX, y + U(34f), bodyW - U(150f), U(34f),
                "简体中文仅匹配中文名；多语言会检查 SPT 支持的全部语言名称。", 10f, TextSecondary, false,
                TextAnchor.UpperLeft);

            float selectW = U(132f);
            float selectH = U(32f);
            var selectRect = new Rect(bodyX + bodyW - selectW, y + U(10f), selectW, selectH);
            bool selectHover = selectRect.Contains(Event.current.mousePosition);
            DsSq(selectRect, 9f, _queryScopeMenuOpen ? Accent : Divider, NControl);
            float ins = U(1f);
            DsSq(selectRect.x + ins, selectRect.y + ins, selectRect.width - ins * 2f, selectRect.height - ins * 2f,
                8f, selectHover ? Surface3 : Surface2, NControl);
            DsLabel(selectRect.x + U(11f), selectRect.y, selectW - U(34f), selectH, config.NameScope, 10.5f,
                TextPrimary);
            DsIcon(selectRect.xMax - U(23f), selectRect.center.y - U(6f), U(12f),
                _queryScopeMenuOpen ? "chevron-up.png" : "chevron-down.png", TextSecondary);
            if (GUI.Button(selectRect, GUIContent.none, GUIStyle.none))
            {
                _queryScopeMenuOpen = !_queryScopeMenuOpen;
            }

            DsLine(bodyX, bodyX + bodyW, y + item1H, Divider);

            // 2. 即时搜索
            float y2 = y + item1H;
            float item2H = U(80f);
            DsLabel(bodyX, y2 + U(12f), bodyW - U(90f), U(20f), "即时搜索", 12f, TextPrimary, true);
            DsLabel(bodyX, y2 + U(34f), bodyW - U(90f), U(20f),
                "开启后禁用搜索键；输入非空白内容并失焦时自动查询。", 10f, TextSecondary);
            var swRect = new Rect(bodyX + bodyW - U(40f), y2 + U(14f), U(40f), U(22f));
            if (DsSwitch("queryInstantSearch", swRect, config.InstantSearch, false))
            {
                config.InstantSearch = !config.InstantSearch;
                config.Save();
                VisionHelperPlugin.Logger?.LogInfo("[物品管理器] 即时搜索=" + config.InstantSearch);
            }

            DsLine(bodyX, bodyX + bodyW, y2 + item2H, Divider);

            // 说明条
            float noteY = y2 + item2H + U(8f);
            var noteRect = new Rect(bodyX, noteY, bodyW, U(50f));
            DsSq(noteRect, 11f, new Color(Accent.r, Accent.g, Accent.b, 0.22f), NControl);
            float ni = U(1f);
            DsSq(noteRect.x + ni, noteRect.y + ni, noteRect.width - ni * 2f, noteRect.height - ni * 2f, 10f,
                Color.Lerp(PanelBg, Accent, 0.06f), NControl);
            DsIcon(noteRect.x + U(12f), noteRect.y + U(11f), U(15f), "info.png", Accent);
            DsLabel(noteRect.x + U(34f), noteRect.y, noteRect.width - U(46f), noteRect.height,
                "设置会自动保存。查询结果仅在提交后整体替换，避免输入过程中闪烁。", 9.5f, TextSecondary);
            // 下拉菜单（画在面板内最上层）
            float menuW = selectW;
            float menuRowH = U(28f);
            float menuH = U(8f) + menuRowH * QueryToolConfig.Scopes.Length;
            var menuRect = new Rect(selectRect.x, selectRect.yMax + U(4f), menuW, menuH);
            if (_queryScopeMenuOpen)
            {
                DsCard(menuRect, 9f, QueryTipBg, QueryTipLine, NControl);
                for (int i = 0; i < QueryToolConfig.Scopes.Length; i++)
                {
                    string scope = QueryToolConfig.Scopes[i];
                    var row = new Rect(menuRect.x + U(4f), menuRect.y + U(4f) + i * menuRowH, menuW - U(8f),
                        menuRowH);
                    bool active = string.Equals(scope, config.NameScope, StringComparison.Ordinal);
                    bool hover = row.Contains(Event.current.mousePosition);
                    if (active || hover)
                    {
                        DsSq(row, 6f, active ? AccentSoft : HoverBg, NControl);
                    }

                    DsLabel(row.x + U(8f), row.y, row.width - U(16f), row.height, scope, 10.5f,
                        active ? Accent : (hover ? TextPrimary : TextSecondary), active);
                    if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                    {
                        config.NameScope = scope;
                        config.Save();
                        _queryScopeMenuOpen = false;
                        VisionHelperPlugin.Logger?.LogInfo("[物品管理器] 名称查询范围=" + scope);
                    }
                }

                if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                    && !menuRect.Contains(Event.current.mousePosition)
                    && !selectRect.Contains(Event.current.mousePosition))
                {
                    _queryScopeMenuOpen = false;
                }
            }
        }
    }
}
