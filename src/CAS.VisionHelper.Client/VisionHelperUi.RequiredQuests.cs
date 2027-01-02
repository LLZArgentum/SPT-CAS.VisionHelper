using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 物品标记 →「任务需求物品」类别 →「任务管理」窗口。
    /// 列出当前进行中的、有未完成"上交 / 寻找"物品条件的支线任务，可逐个启用 / 禁用其需求物品标记。
    /// 列表在打开时强制刷新，打开期间由 RequiredQuestDirectory 每 1.5 秒复查（任务开始 / 完成时自动更新）。
    /// </summary>
    internal static partial class VisionHelperUi
    {
        internal static bool RequiredQuestManagerOpen;

        private static string _rqSearch = string.Empty;
        private static float _rqScroll;
        private static float _rqScrollMax;
        private static int _rqDirectoryRevision = -1;
        private static string _rqToast;
        private static float _rqToastUntil;
        private static float _rqRowHeight;

        // ------------------------------------------------------------------ 打开 / 关闭

        internal static void OpenRequiredQuestManager()
        {
            RequiredQuestManagerOpen = true;
            _rqSearch = string.Empty;
            _rqScroll = 0f;
            _rqScrollMax = 0f;
            _rqToast = null;
            _rqToastUntil = 0f;
            try
            {
                GUI.FocusControl(string.Empty);
            }
            catch
            {
                // 忽略
            }

            RequiredQuestDirectory.Refresh(Time.unscaledTime, true);
            _rqDirectoryRevision = RequiredQuestDirectory.Revision;
            VisionHelperPlugin.Logger?.LogInfo(
                $"[任务管理] 打开任务管理：当前 {RequiredQuestDirectory.Current.Count} 个支线需求任务（数据源：{RequiredQuestDirectory.Source}）");
        }

        internal static void CloseRequiredQuestManager()
        {
            RequiredQuestManagerOpen = false;
            try
            {
                GUI.FocusControl(string.Empty);
            }
            catch
            {
                // 忽略
            }
        }

        // ------------------------------------------------------------------ 浮层 / 窗口

        private static void DrawRequiredQuestOverlay()
        {
            if (!RequiredQuestManagerOpen)
            {
                return;
            }

            RequiredQuestDirectory.Refresh(Time.unscaledTime);
            int rev = RequiredQuestDirectory.Revision;
            if (rev != _rqDirectoryRevision)
            {
                _rqDirectoryRevision = rev;
                VisionHelperPlugin.Logger?.LogInfo(
                    $"[任务管理] 任务列表已刷新：{RequiredQuestDirectory.Current.Count} 个支线需求任务（数据源：{RequiredQuestDirectory.Source}）");
            }

            DsSq(_window, 22f, new Color(0f, 0f, 0f, 0.55f), NWindow);
            DrawRequiredQuestWindow();
        }

        private static void DrawRequiredQuestWindow()
        {
            float qw = U(600f);
            float qh = U(460f);
            float wx = _window.x + (W - qw) * 0.5f;
            float wy = _window.y + (H - qh) * 0.5f;
            var win = new Rect(wx, wy, qw, qh);

            // 阴影 + 窗口
            DsSq(wx + U(2f), wy + U(8f), qw, qh, 20f, new Color(0f, 0f, 0f, 0.45f), NWindow);
            DsCard(win, 20f, PanelBg, AppLine, NWindow);

            float headerH = U(72f);
            DrawRequiredQuestHeader(win, headerH);
            if (!RequiredQuestManagerOpen)
            {
                return;
            }

            IReadOnlyList<RequiredQuestEntry> all = RequiredQuestDirectory.Current;
            string filter = (_rqSearch ?? string.Empty).Trim();
            var shown = new List<RequiredQuestEntry>(all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                RequiredQuestEntry entry = all[i];
                if (entry == null)
                {
                    continue;
                }

                if (filter.Length == 0
                    || (!string.IsNullOrEmpty(entry.Name)
                        && entry.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    || (!string.IsNullOrEmpty(entry.QuestId)
                        && entry.QuestId.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    shown.Add(entry);
                }
            }

            float cx = win.x + U(20f);
            float cw = qw - U(40f);
            float ty = wy + headerH + U(14f);

            // 工具条：搜索（左） + 刷新 / 全部启用 / 全部停用（右）
            var searchRect = new Rect(cx, ty, U(200f), U(28f));
            string typed = DsSearchField(searchRect, "cas_rq_search", _rqSearch, "搜索支线任务");
            if (!string.Equals(typed, _rqSearch, StringComparison.Ordinal))
            {
                _rqSearch = typed;
                _rqScroll = 0f;
            }

            float btnH = U(26f);
            float btnY = ty + U(1f);
            float bulkW = U(64f);
            float refreshW = U(44f);
            float xr = cx + cw;
            var disableRect = new Rect(xr - bulkW, btnY, bulkW, btnH);
            xr -= bulkW + U(6f);
            var enableRect = new Rect(xr - bulkW, btnY, bulkW, btnH);
            xr -= bulkW + U(8f);
            var refreshRect = new Rect(xr - refreshW, btnY, refreshW, btnH);

            bool bulkDisabled = _closing || shown.Count == 0;
            if (DsMiniButton(refreshRect, "刷新", false, _closing))
            {
                RequiredQuestDirectory.Refresh(Time.unscaledTime, true);
                _rqDirectoryRevision = RequiredQuestDirectory.Revision;
                _rqToast = "已刷新任务列表";
                _rqToastUntil = Time.unscaledTime + 1.6f;
                VisionHelperPlugin.Logger?.LogInfo(
                    $"[任务管理] 手动刷新：{RequiredQuestDirectory.Current.Count} 个支线需求任务");
            }

            if (DsMiniButton(enableRect, "全部启用", false, bulkDisabled))
            {
                var ids = new List<string>();
                for (int i = 0; i < shown.Count; i++)
                {
                    if (!RequiredQuestConfig.IsEnabled(shown[i].QuestId))
                    {
                        ids.Add(shown[i].QuestId);
                    }
                }

                int changed = RequiredQuestConfig.SetEnabledMany(ids, true);
                _rqToast = changed > 0 ? $"已启用 {changed} 个任务" : "列表中的任务已全部启用";
                _rqToastUntil = Time.unscaledTime + 1.8f;
                if (changed > 0)
                {
                    VisionHelperPlugin.Logger?.LogInfo($"[任务管理] 批量启用任务标记：{changed} 个");
                }
            }

            if (DsMiniButton(disableRect, "全部停用", false, bulkDisabled))
            {
                var ids = new List<string>();
                for (int i = 0; i < shown.Count; i++)
                {
                    if (RequiredQuestConfig.IsEnabled(shown[i].QuestId))
                    {
                        ids.Add(shown[i].QuestId);
                    }
                }

                int changed = RequiredQuestConfig.SetEnabledMany(ids, false);
                _rqToast = changed > 0 ? $"已停用 {changed} 个任务" : "列表中的任务已全部停用";
                _rqToastUntil = Time.unscaledTime + 1.8f;
                if (changed > 0)
                {
                    VisionHelperPlugin.Logger?.LogInfo($"[任务管理] 批量停用任务标记：{changed} 个");
                }
            }

            // 列表卡片
            float listTop = ty + U(28f) + U(10f);
            float footerH = U(40f);
            var listRect = new Rect(cx, listTop, cw, Mathf.Max(U(80f), win.yMax - footerH - listTop));
            DsCard(listRect, 12f, PanelBg, Divider, NCard);

            float rowsTop = listRect.y + U(1f);
            var rowsRect = new Rect(listRect.x + U(1f), rowsTop, listRect.width - U(2f),
                Mathf.Max(1f, listRect.height - U(2f)));
            _rqRowHeight = U(46f);

            if (all.Count == 0)
            {
                if (!RequiredQuestDirectory.ControllerAvailable)
                {
                    DrawRequiredQuestState(rowsRect, "暂时无法读取任务列表",
                        "请进入主菜单、藏身处或战局后再打开任务管理（列表会自动重试）");
                }
                else
                {
                    DrawRequiredQuestState(rowsRect, "当前没有需要上交 / 寻找物品的支线任务",
                        "接取相关支线任务后会自动出现在这里");
                }
            }
            else if (shown.Count == 0)
            {
                DrawRequiredQuestState(rowsRect, "没有匹配的任务", "换个关键词试试");
            }
            else
            {
                DrawRequiredQuestRows(listRect, rowsRect, shown);
            }

            // 页脚：左侧提示 / 右侧计数（或短暂提示）
            float footY = win.yMax - footerH + U(6f);
            bool markersOff = Settings.QuestItemMarkers == null || !Settings.QuestItemMarkers.Value
                              || !ItemPageConfig.CategoryVisible("SideRequiredItem");
            if (markersOff)
            {
                DsLabel(cx, footY, cw - U(190f), U(24f), "提示：「任务需求物品」标记当前已关闭，开关会在启用后生效。",
                    9.5f, Warning, false, TextAnchor.MiddleLeft, false, true);
            }
            else
            {
                DsLabel(cx, footY, cw - U(190f), U(24f),
                    "开关立即生效并保存；箱子图标 = 标记含目标物品的容器（默认关闭，开启越多扫描越重）。",
                    9.5f, TextSecondary, false, TextAnchor.MiddleLeft, false, true);
            }

            int enabledCount = 0;
            int disabledCount = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (RequiredQuestConfig.IsEnabled(all[i].QuestId))
                {
                    enabledCount++;
                }
                else
                {
                    disabledCount++;
                }
            }

            string rightText;
            Color rightColor;
            if (!string.IsNullOrEmpty(_rqToast) && Time.unscaledTime < _rqToastUntil)
            {
                rightText = _rqToast;
                rightColor = Accent;
            }
            else
            {
                rightText = "已启用 " + enabledCount + " / " + all.Count
                            + (disabledCount > 0 ? " · 已停用 " + disabledCount : string.Empty);
                rightColor = TextSecondary;
            }

            DsLabel(cx + cw - U(250f), footY, U(250f), U(24f), rightText, 9.5f, rightColor, false,
                TextAnchor.MiddleRight, false, true);
        }

        private static void DrawRequiredQuestHeader(Rect win, float headerH)
        {
            float x = win.x + U(20f);
            float cy = win.y + headerH * 0.5f;
            var logo = new Rect(x, cy - U(18f), U(36f), U(36f));
            DsIconBadge(logo, "flag.png", AccentSoft, Accent, 11f, NControl, 0.52f, true,
                new Color(Accent.r, Accent.g, Accent.b, 0.28f));
            DsLabel(x + U(48f), cy - U(15f), U(420f), U(22f), "任务管理", 17f, TextPrimary, true);
            DsLabel(x + U(48f), cy + U(2f), U(460f), U(16f), "支线任务需求物品 · 按任务启用 / 禁用标记显示", 10f,
                TextSecondary);

            float btn = U(30f);
            var closeRect = new Rect(win.xMax - U(20f) - btn, cy - btn * 0.5f, btn, btn);
            if (DsIconButton(closeRect, "close.png", 9f, false, false, 0.52f, "关闭任务管理"))
            {
                CloseRequiredQuestManager();
                return;
            }

            DsLine(win.x, win.xMax, win.y + headerH, Divider);
        }

        private static void DrawRequiredQuestRows(Rect listRect, Rect rowsRect, List<RequiredQuestEntry> shown)
        {
            float rowH = _rqRowHeight;
            _rqScrollMax = Mathf.Max(0f, shown.Count * rowH - rowsRect.height);
            Event e = Event.current;
            if (e != null && e.type == EventType.ScrollWheel && rowsRect.Contains(e.mousePosition))
            {
                _rqScroll = Mathf.Clamp(_rqScroll + e.delta.y * U(24f), 0f, _rqScrollMax);
                e.Use();
            }

            _rqScroll = Mathf.Clamp(_rqScroll, 0f, _rqScrollMax);

            int first = Mathf.Clamp(Mathf.FloorToInt(_rqScroll / rowH), 0, Mathf.Max(0, shown.Count - 1));
            int last = Mathf.Min(shown.Count - 1, Mathf.CeilToInt((_rqScroll + rowsRect.height) / rowH));

            Vector2 mouseGroup = e != null
                ? e.mousePosition - new Vector2(rowsRect.x, rowsRect.y)
                : new Vector2(-1f, -1f);

            float pad = U(14f);
            GUI.BeginGroup(rowsRect);
            try
            {
                for (int i = first; i <= last; i++)
                {
                    RequiredQuestEntry entry = shown[i];
                    float rowY = i * rowH - _rqScroll;
                    var rowRect = new Rect(0f, rowY, rowsRect.width, rowH);
                    bool hover = rowRect.Contains(mouseGroup);
                    if (hover)
                    {
                        DsFill(rowRect, new Color(1f, 1f, 1f, 0.03f));
                    }

                    bool enabled = RequiredQuestConfig.IsEnabled(entry.QuestId);
                    bool containerOn = RequiredQuestConfig.IsContainerEnabled(entry.QuestId);
                    var swRect = new Rect(rowsRect.width - pad - U(40f), rowY + (rowH - U(22f)) * 0.5f, U(40f),
                        U(22f));
                    var boxRect = new Rect(swRect.x - U(8f) - U(26f), rowY + (rowH - U(26f)) * 0.5f, U(26f),
                        U(26f));

                    float countW = U(70f);
                    float countX = boxRect.x - U(10f) - countW;
                    DsLabel(countX, rowY, countW, rowH, entry.ItemCount + " 种物品", 9f,
                        enabled ? TextSecondary : TextFaint, false, TextAnchor.MiddleRight);

                    float nameW = Mathf.Max(U(40f), countX - U(8f) - pad);
                    DsLabel(pad, rowY, nameW, rowH, entry.Name ?? string.Empty, 11f,
                        enabled ? TextPrimary : TextFaint, false, TextAnchor.MiddleLeft, false, true);

                    // 箱子图标开关：标记含该任务所需物品的容器（默认关闭，主标记关闭时不可用）
                    if (DsRowIconButton(boxRect, "box.png", containerOn, !enabled,
                        enabled ? "标记含目标物品的容器（箱子）" : "请先启用该任务的标记",
                        new Vector2(rowsRect.x, rowsRect.y)))
                    {
                        bool newContainer = !containerOn;
                        if (RequiredQuestConfig.SetContainerEnabled(entry.QuestId, newContainer))
                        {
                            _rqToast = (newContainer ? "已开启容器标记：" : "已关闭容器标记：") + (entry.Name ?? entry.QuestId);
                            _rqToastUntil = Time.unscaledTime + 1.8f;
                            VisionHelperPlugin.Logger?.LogInfo(
                                $"[任务管理] {(newContainer ? "开启" : "关闭")}容器标记：{entry.Name}（{entry.QuestId}）");
                        }
                    }

                    if (DsSwitch("rq_" + entry.QuestId, swRect, enabled, _closing))
                    {
                        bool newEnabled = !enabled;
                        if (RequiredQuestConfig.SetEnabled(entry.QuestId, newEnabled))
                        {
                            _rqToast = (newEnabled ? "已启用：" : "已停用：") + (entry.Name ?? entry.QuestId);
                            _rqToastUntil = Time.unscaledTime + 1.8f;
                            VisionHelperPlugin.Logger?.LogInfo(
                                $"[任务管理] {(newEnabled ? "启用" : "停用")}任务标记：{entry.Name}（{entry.QuestId}）");
                        }
                    }

                    DsLine(pad, rowsRect.width - pad, rowY + rowH - U(1f), Divider);
                }
            }
            finally
            {
                GUI.EndGroup();
            }

            // 滚动条
            if (_rqScrollMax > 0f)
            {
                float trackW = U(3f);
                float trackX = listRect.xMax - U(8f);
                float trackY = rowsRect.y + U(3f);
                float trackH = rowsRect.height - U(6f);
                DsSq(trackX, trackY, trackW, trackH, 1.5f, new Color(1f, 1f, 1f, 0.06f), 2f);
                float thumbH = Mathf.Clamp(trackH * (rowsRect.height / (shown.Count * rowH)), U(26f), trackH);
                float thumbY = trackY + (trackH - thumbH) * Mathf.Clamp01(_rqScroll / _rqScrollMax);
                DsSq(trackX, thumbY, trackW, thumbH, 1.5f, new Color(1f, 1f, 1f, 0.32f), 2f);
            }
        }

        private static void DrawRequiredQuestState(Rect rowsRect, string title, string subtitle)
        {
            float cy = rowsRect.y + rowsRect.height * 0.5f;
            DsLabel(rowsRect.x, cy - U(22f), rowsRect.width, U(22f), title, 11f, TextPrimary, true,
                TextAnchor.MiddleCenter);
            DsLabel(rowsRect.x, cy + U(4f), rowsRect.width, U(18f), subtitle, 9.5f, TextSecondary, false,
                TextAnchor.MiddleCenter);
        }
    }
}
