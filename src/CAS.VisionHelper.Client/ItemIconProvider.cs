using System;
using System.Collections.Generic;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 物品管理器结果行的物品图标（参考 Oracle 物品实例管理器的实现方式）：
    ///   · 用 ItemFactory 按模板 ID 创建一个只读 Item 实例（不进入背包 / 世界）；
    ///   · 先尝试 ItemViewFactory.LoadItemIcon(item, 1, false) 同步取缓存图标；
    ///   · 取不到时调用 ItemViewFactory.GetItemSpriteAsync(item, 1) 异步加载 / 生成图标；
    ///   · 按模板 ID 缓存 Texture2D 与精灵 UV（只缓存贴图，不长期持有 ItemIcon / Sprite）。
    ///
    /// 所有加载动作只在 OnGUI 的 Repaint 事件里推进，每帧最多推进一步，避免卡顿。
    /// </summary>
    internal static class ItemIconProvider
    {
        private sealed class Entry
        {
            internal Texture2D Texture;
            internal Rect Uv;
            internal bool FullTexture;
        }

        private sealed class Pending
        {
            internal Item Item;
            internal Il2CppSystem.Threading.Tasks.Task<Sprite> Task;
            internal float StartedAt;
            internal bool TriedForced;
        }

        private static readonly Dictionary<string, Entry> Cache =
            new Dictionary<string, Entry>(StringComparer.Ordinal);

        private static readonly Dictionary<string, Pending> Pendings =
            new Dictionary<string, Pending>(StringComparer.Ordinal);

        private static readonly HashSet<string> Failed = new HashSet<string>(StringComparer.Ordinal);

        private static int _syncHits;
        private static int _asyncHits;
        private static int _failLogs;
        private static bool _loggedFirstSync;

        internal static int CacheCount => Cache.Count;

        /// <summary>窗口重新打开时允许对之前失败的条目再试一次。</summary>
        internal static void ResetFailures()
        {
            Failed.Clear();
        }

        /// <summary>
        /// 取物品图标（不阻塞）。返回 true 时 texture / uv 可用；
        /// 返回 false 表示正在加载或已失败，调用方画占位图标即可。
        /// </summary>
        internal static bool TryGet(string templateId, out Texture2D texture, out Rect uv, out bool fullTexture)
        {
            texture = null;
            uv = new Rect(0f, 0f, 1f, 1f);
            fullTexture = true;

            if (string.IsNullOrEmpty(templateId))
            {
                return false;
            }

            Entry entry;
            if (Cache.TryGetValue(templateId, out entry))
            {
                if (entry != null && entry.Texture != null)
                {
                    texture = entry.Texture;
                    uv = entry.Uv;
                    fullTexture = entry.FullTexture;
                    return true;
                }

                // 贴图被卸载（伪 null）：移除后重建
                Cache.Remove(templateId);
            }

            if (Failed.Contains(templateId))
            {
                return false;
            }

            // 只在 Repaint 事件里推进加载（Layout 阶段不触发）
            Event e = Event.current;
            if (e != null && e.type != EventType.Repaint)
            {
                return false;
            }

            Pending pending;
            if (Pendings.TryGetValue(templateId, out pending))
            {
                PollPending(templateId, pending);
                if (Cache.TryGetValue(templateId, out entry) && entry != null && entry.Texture != null)
                {
                    texture = entry.Texture;
                    uv = entry.Uv;
                    fullTexture = entry.FullTexture;
                    return true;
                }

                return false;
            }

            StartLoad(templateId);
            return false;
        }

        private static void StartLoad(string templateId)
        {
            float t0 = Time.realtimeSinceStartup;
            Item item = ItemSpawner.CreateTemplateItem(templateId, out string error);
            if (item == null)
            {
                MarkFailed(templateId, "创建物品实例失败：" + (error ?? "unknown"));
                return;
            }

            // ① 同步取缓存图标（Oracle 同款调用）
            try
            {
                ItemIcon icon = ItemViewFactory.LoadItemIcon(item, 1, false);
                Sprite sprite = icon != null ? icon.Sprite : null;
                if (sprite != null && sprite.texture != null)
                {
                    Store(templateId, sprite);
                    _syncHits++;
                    if (!_loggedFirstSync)
                    {
                        _loggedFirstSync = true;
                        VisionHelperPlugin.Logger?.LogInfo(
                            $"[物品管理器] 物品图标同步命中：{templateId}（{sprite.texture.width}×{sprite.texture.height}，耗时 {ElapsedMs(t0):0.0}ms）");
                    }

                    return;
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning(
                    $"[物品管理器] LoadItemIcon 同步取图标异常：{templateId} {ex.Message}");
            }

            // ② 异步加载 / 生成图标
            try
            {
                Il2CppSystem.Threading.Tasks.Task<Sprite> task = ItemViewFactory.GetItemSpriteAsync(item, 1);
                if (task == null)
                {
                    MarkFailed(templateId, "GetItemSpriteAsync 返回 null");
                    return;
                }

                if (task.IsCompleted)
                {
                    if (TryComplete(templateId, task, out string failReason))
                    {
                        return;
                    }

                    MarkFailed(templateId, failReason);
                    return;
                }

                Pendings[templateId] = new Pending
                {
                    Item = item,
                    Task = task,
                    StartedAt = Time.realtimeSinceStartup,
                    TriedForced = false
                };
            }
            catch (Exception ex)
            {
                MarkFailed(templateId, "GetItemSpriteAsync 异常：" + ex.Message);
            }
        }

        private static void PollPending(string templateId, Pending pending)
        {
            if (pending == null || pending.Task == null)
            {
                Pendings.Remove(templateId);
                return;
            }

            bool done;
            try
            {
                done = pending.Task.IsCompleted;
            }
            catch
            {
                done = false;
            }

            if (!done)
            {
                if (Time.realtimeSinceStartup - pending.StartedAt > 20f)
                {
                    Pendings.Remove(templateId);
                    MarkFailed(templateId, "异步加载超时（20s）");
                }

                return;
            }

            Pendings.Remove(templateId);
            if (TryComplete(templateId, pending.Task, out string failReason))
            {
                return;
            }

            // 异步失败时再试一次强制生成（仅一次）
            if (!pending.TriedForced && pending.Item != null)
            {
                pending.TriedForced = true;
                try
                {
                    ItemIcon icon = ItemViewFactory.LoadItemIcon(pending.Item, 1, true);
                    Sprite sprite = icon != null ? icon.Sprite : null;
                    if (sprite != null && sprite.texture != null)
                    {
                        Store(templateId, sprite);
                        _syncHits++;
                        VisionHelperPlugin.Logger?.LogInfo(
                            $"[物品管理器] 物品图标强制生成成功：{templateId}（{sprite.texture.width}×{sprite.texture.height}）");
                        return;
                    }
                }
                catch (Exception ex)
                {
                    failReason = failReason + "；强制生成异常：" + ex.Message;
                }
            }

            MarkFailed(templateId, failReason);
        }

        private static bool TryComplete(string templateId, Il2CppSystem.Threading.Tasks.Task<Sprite> task,
            out string failReason)
        {
            failReason = null;
            bool faulted = false;
            try
            {
                faulted = task.IsFaulted || task.IsCanceled;
            }
            catch
            {
                // 忽略状态读取异常，继续尝试取 Result
            }

            if (faulted)
            {
                failReason = "异步图标任务失败";
                return false;
            }

            try
            {
                Sprite sprite = task.Result;
                if (sprite != null && sprite.texture != null)
                {
                    Store(templateId, sprite);
                    _asyncHits++;
                    if (_asyncHits <= 3)
                    {
                        VisionHelperPlugin.Logger?.LogInfo(
                            $"[物品管理器] 物品图标异步加载完成：{templateId}（{sprite.texture.width}×{sprite.texture.height}，累计 {_asyncHits} 个）");
                    }

                    return true;
                }

                failReason = "异步图标结果为空";
                return false;
            }
            catch (Exception ex)
            {
                failReason = "读取异步图标结果异常：" + ex.Message;
                return false;
            }
        }

        private static void Store(string templateId, Sprite sprite)
        {
            Texture2D tex = sprite.texture;
            Rect tr = sprite.textureRect;
            float tw = Mathf.Max(1, tex.width);
            float th = Mathf.Max(1, tex.height);
            bool full = tr.width <= 0f || tr.height <= 0f
                        || (tr.x <= 0.5f && tr.y <= 0.5f && tr.width >= tw - 0.5f && tr.height >= th - 0.5f);
            Rect uv = full
                ? new Rect(0f, 0f, 1f, 1f)
                : new Rect(tr.x / tw, 1f - (tr.y + tr.height) / th, tr.width / tw, tr.height / th);
            Cache[templateId] = new Entry { Texture = tex, Uv = uv, FullTexture = full };
        }

        private static void MarkFailed(string templateId, string reason)
        {
            Failed.Add(templateId);
            if (_failLogs < 12)
            {
                _failLogs++;
                VisionHelperPlugin.Logger?.LogWarning($"[物品管理器] 物品图标不可用：{templateId}（{reason}）");
            }
        }

        private static double ElapsedMs(float t0)
        {
            return (Time.realtimeSinceStartup - t0) * 1000.0;
        }
    }
}
