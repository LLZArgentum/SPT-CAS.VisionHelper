using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 物品管理器「生成」按钮的后端：
    ///   · 不在战局中（主菜单 / 藏身处等）：通过 SPT 的 Commando 机器人发送 <c>spt give &lt;模板ID&gt; &lt;数量&gt;</c>，
    ///     由服务端把物品以邮件发送到邮箱（与客户端同样的打包 + 压缩协议，走 SPTushonka.Common.Http.Client）；
    ///     网络请求在独立的纯 .NET 线程执行，Unity / 会话信息全部在主线程预先取好；
    ///   · 在战局中：通过 <see cref="ItemFactory"/> 创建物品，先让 <see cref="ObjectsFactory"/> 加载物品模型的
    ///     bundle，再用 <see cref="GameWorld.ThrowItem"/> 在玩家位置略高处生成掉落物；
    ///     不可堆叠物品按数量逐个生成，可堆叠物品按堆叠上限拆成多组。
    /// </summary>
    internal static class ItemSpawner
    {
        internal struct Result
        {
            internal bool Success;
            internal string Message;
        }

        internal sealed class MailContext
        {
            internal string Host;
            internal string SessionId;
            internal string CommandoId;
        }

        private sealed class PendingRaidSpawn
        {
            internal GameWorld World;
            internal Player Player;
            internal string TemplateId;
            internal string DisplayName;
            internal int Count;
            internal int StackMax;
            internal Vector3 Origin;
            internal List<Item> Items;
            internal List<int> StackSizes;
            internal Il2CppSystem.Threading.Tasks.Task LoadTask;
        }

        internal const int MaxAmount = 9999;
        internal const int MaxRaidObjectsPerClick = 200;

        private const string DefaultHost = "https://127.0.0.1:6969";
        private const string DefaultCommandoId = "6723fd51c5924c57ce0ca01e";
        private const float SpawnHeight = 1.0f;

        private static bool _loggedFactoryFailure;
        private static EFT.ItemFactory _fallbackFactory;
        private static JsonType.ItemTemplates _fallbackTemplates;

        private static PendingRaidSpawn _pendingRaidSpawn;
        private static bool _hasRaidNotice;
        private static Result _raidNotice;

        /// <summary>当前是否处于战局（藏身处 / 商人场景按"不在战局"处理）。</summary>
        internal static bool IsInRaid()
        {
            try
            {
                GameWorld world = GameState.World();
                return world != null && GameState.IsRaidLike(world);
            }
            catch
            {
                return false;
            }
        }

        internal static bool HasPendingRaidSpawn => _pendingRaidSpawn != null;

        internal static bool TryTakePendingRaidNotice(out Result notice)
        {
            notice = _raidNotice;
            if (!_hasRaidNotice)
            {
                return false;
            }

            _hasRaidNotice = false;
            return true;
        }

        private static void SetRaidNotice(Result notice)
        {
            _raidNotice = notice;
            _hasRaidNotice = true;
        }

        // ------------------------------------------------------------------ 战局内：生成掉落物

        /// <summary>
        /// 战局内生成入口（主线程）：创建物品 → 加载模型 bundle → 生成掉落物。
        /// bundle 已在内存中时同步完成；否则挂起，由 <see cref="TickPendingRaidSpawn"/> 在后续帧完成。
        /// </summary>
        internal static Result GenerateInRaid(string templateId, string displayName, int count)
        {
            if (string.IsNullOrWhiteSpace(templateId))
            {
                return Fail("物品 ID 为空，无法生成");
            }

            if (_pendingRaidSpawn != null)
            {
                return Fail("上一次生成仍在加载物品资源，请稍候…");
            }

            templateId = templateId.Trim();
            count = Mathf.Clamp(count, 1, MaxAmount);
            string name = string.IsNullOrEmpty(displayName) ? templateId : displayName;

            GameWorld world = null;
            try
            {
                world = GameState.World();
            }
            catch
            {
                world = null;
            }

            if (world == null || !GameState.IsRaidLike(world))
            {
                return Fail("当前不在战局中，无法生成掉落物");
            }

            return StartRaidSpawn(world, templateId, name, count);
        }

        private static Result StartRaidSpawn(GameWorld world, string templateId, string displayName, int count)
        {
            ItemFactory factory = ResolveItemFactory(out string factorySource);
            if (factory == null)
            {
                string fallbackNote;
                factory = CreateFallbackFactory(world, out fallbackNote);
                factorySource = factorySource + " -> " + fallbackNote;
            }

            if (factory == null)
            {
                if (!_loggedFactoryFailure)
                {
                    _loggedFactoryFailure = true;
                    VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 无法获取 ItemFactory：" + factorySource);
                }

                return Fail("无法获取物品工厂，生成失败（请查看日志）");
            }

            Player player;
            Vector3 origin;
            try
            {
                player = world.MainPlayer;
                if (player == null)
                {
                    return Fail("当前没有玩家角色，生成失败");
                }

                origin = player.Transform.position;
            }
            catch (Exception ex)
            {
                return Fail("读取玩家位置失败：" + ex.Message);
            }

            Item probe = null;
            try
            {
                probe = factory.CreateItem(factory.NextId.ToString(), templateId, null);
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning(
                    $"[物品管理器] 创建物品失败：template={templateId} err={ex.Message}");
                return Fail("创建物品失败：" + ex.Message);
            }

            if (probe == null)
            {
                return Fail("未知物品模板或无法创建：" + templateId);
            }

            int stackMax;
            try
            {
                stackMax = probe.StackMaxSize;
            }
            catch
            {
                stackMax = 1;
            }

            if (stackMax < 1)
            {
                stackMax = 1;
            }

            // 拆分堆叠：不可堆叠按个数逐个生成；可堆叠按上限分组（最后一组为余数）
            var stackSizes = new List<int>(8);
            if (stackMax <= 1)
            {
                for (int i = 0; i < count; i++)
                {
                    stackSizes.Add(1);
                }
            }
            else
            {
                int remaining = count;
                while (remaining > 0)
                {
                    int size = Mathf.Min(stackMax, remaining);
                    stackSizes.Add(size);
                    remaining -= size;
                }
            }

            if (stackSizes.Count > MaxRaidObjectsPerClick)
            {
                return Fail($"数量过大：战局内单次最多生成 {MaxRaidObjectsPerClick} 个物品（本次需要 {stackSizes.Count} 个），请减少数量分批生成");
            }

            var items = new List<Item>(stackSizes.Count);
            for (int i = 0; i < stackSizes.Count; i++)
            {
                Item item = i == 0 ? probe : factory.CreateItem(factory.NextId.ToString(), templateId, null);
                if (item == null)
                {
                    continue;
                }

                try
                {
                    item.StackObjectsCount = Mathf.Max(1, stackSizes[i]);
                }
                catch
                {
                    // 个别物品没有可写堆叠数，保持默认
                }

                items.Add(item);
            }

            if (items.Count == 0)
            {
                return Fail("生成失败：未能创建物品实例");
            }

            var pending = new PendingRaidSpawn
            {
                World = world,
                Player = player,
                TemplateId = templateId,
                DisplayName = displayName,
                Count = count,
                StackMax = stackMax,
                Origin = origin,
                Items = items,
                StackSizes = stackSizes
            };

            // 确保物品模型对应的 bundle 已加载（否则 CreatePile / ThrowItem 会找不到 prefab）
            Il2CppSystem.Threading.Tasks.Task loadTask = BeginLoadItemBundles(world, items, out int keyCount);
            pending.LoadTask = loadTask;

            bool done = false;
            if (loadTask == null)
            {
                done = true;
            }
            else
            {
                try
                {
                    done = loadTask.IsCompleted;
                }
                catch
                {
                    done = false;
                }
            }

            if (done)
            {
                Result result = FinishRaidSpawn(pending);
                VisionHelperPlugin.Logger?.LogInfo(
                    $"[物品管理器] 战局内生成：{displayName}（{templateId}）×{count}，堆叠上限={stackMax}，" +
                    $"组数={stackSizes.Count}，工厂={factorySource}，bundle 键={keyCount}，结果={result.Message}");
                return result;
            }

            _pendingRaidSpawn = pending;
            VisionHelperPlugin.Logger?.LogInfo(
                $"[物品管理器] 战局内生成：{displayName}（{templateId}）×{count}，堆叠上限={stackMax}，" +
                $"组数={stackSizes.Count}，工厂={factorySource}，正在加载模型 bundle（{keyCount} 个键）…");
            return Ok($"正在加载 {displayName} 的物品模型，完成后自动生成 ×{count}");
        }

        private static Il2CppSystem.Threading.Tasks.Task BeginLoadItemBundles(GameWorld world, List<Item> items,
            out int keyCount)
        {
            keyCount = 0;
            try
            {
                EFT.ObjectsFactory objectsFactory = world != null ? world.ObjectsFactory : null;
                if (objectsFactory == null)
                {
                    try
                    {
                        objectsFactory = Comfort.Common.Singleton<EFT.ObjectsFactory>.Instance;
                    }
                    catch
                    {
                        objectsFactory = null;
                    }
                }

                if (objectsFactory == null)
                {
                    return null;
                }

                var keys = new Il2CppSystem.Collections.Generic.List<EFT.ResourceKey>();
                for (int i = 0; i < items.Count; i++)
                {
                    Item item = items[i];
                    if (item == null)
                    {
                        continue;
                    }

                    ItemTemplate template = null;
                    try
                    {
                        template = item.Template;
                    }
                    catch
                    {
                        template = null;
                    }

                    if (template == null)
                    {
                        continue;
                    }

                    try
                    {
                        EFT.ResourceKey prefab = template.Prefab;
                        if (prefab != null && !keys.Contains(prefab))
                        {
                            keys.Add(prefab);
                        }
                    }
                    catch
                    {
                        // 忽略单个资源键读取失败
                    }

                    try
                    {
                        EFT.ResourceKey usePrefab = template.UsePrefab;
                        if (usePrefab != null && !keys.Contains(usePrefab))
                        {
                            keys.Add(usePrefab);
                        }
                    }
                    catch
                    {
                        // 忽略单个资源键读取失败
                    }
                }

                keyCount = keys.Count;
                if (keys.Count == 0)
                {
                    return null;
                }

                return objectsFactory.LoadBundlesAndCreatePools(
                    EFT.ObjectsFactory.PoolsCategory.Raid,
                    EFT.ObjectsFactory.AssemblyType.Local,
                    keys,
                    Diz.Jobs.JobYieldPriority.Immediate,
                    null,
                    Il2CppSystem.Threading.CancellationToken.None);
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 加载物品 bundle 失败：" + ex.Message);
                return null;
            }
        }

        /// <summary>每帧在主线程调用：bundle 加载完成后真正生成掉落物并写入结果通知。</summary>
        internal static void TickPendingRaidSpawn()
        {
            PendingRaidSpawn pending = _pendingRaidSpawn;
            if (pending == null)
            {
                return;
            }

            bool done;
            try
            {
                done = pending.LoadTask == null || pending.LoadTask.IsCompleted;
            }
            catch (Exception ex)
            {
                _pendingRaidSpawn = null;
                SetRaidNotice(Fail("加载物品资源失败：" + ex.Message));
                return;
            }

            if (!done)
            {
                return;
            }

            _pendingRaidSpawn = null;
            Result result;
            try
            {
                if (pending.LoadTask != null)
                {
                    pending.LoadTask.GetAwaiter().GetResult();
                }

                result = FinishRaidSpawn(pending);
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning(
                    $"[物品管理器] 生成失败（{pending.DisplayName}/{pending.TemplateId}）：{ex}");
                result = Fail("生成失败：" + ex.Message);
            }

            VisionHelperPlugin.Logger?.LogInfo(
                $"[物品管理器] 战局内生成完成：{pending.DisplayName}（{pending.TemplateId}）×{pending.Count}，" +
                $"堆叠上限={pending.StackMax}，组数={pending.StackSizes.Count}，结果={result.Message}");
            SetRaidNotice(result);
        }

        private static Result FinishRaidSpawn(PendingRaidSpawn pending)
        {
            int created = 0;
            int createdQuantity = 0;
            int errorLogged = 0;
            for (int i = 0; i < pending.Items.Count; i++)
            {
                try
                {
                    Item item = pending.Items[i];
                    if (item == null)
                    {
                        continue;
                    }

                    // 在玩家位置略高处生成；多个掉落物用小圆环散开，避免完全重叠
                    float radius = 0.16f + 0.05f * (i / 6);
                    float angle = i * 1.0471976f + 0.35f;
                    Vector3 pos = pending.Origin + new Vector3(
                        Mathf.Cos(angle) * radius, SpawnHeight, Mathf.Sin(angle) * radius);

                    LootItem loot = pending.World.ThrowItem(
                        item,
                        pending.Player,
                        pos,
                        Quaternion.identity,
                        Vector3.zero,
                        Vector3.zero,
                        true,
                        true,
                        0f);
                    if (loot != null)
                    {
                        created++;
                        createdQuantity += i < pending.StackSizes.Count
                            ? Mathf.Max(1, pending.StackSizes[i])
                            : 1;
                    }
                }
                catch (Exception ex)
                {
                    if (errorLogged < 2)
                    {
                        errorLogged++;
                        VisionHelperPlugin.Logger?.LogWarning(
                            $"[物品管理器] 生成掉落物失败（{pending.DisplayName}/{pending.TemplateId} 第 {i + 1} 个）：{ex}");
                    }
                }
            }

            if (created <= 0)
            {
                return Fail("生成失败：未能创建掉落物（请查看日志）");
            }

            string extra = created > 1
                ? $"（{created} 组，堆叠上限 {pending.StackMax}）"
                : string.Empty;
            return Ok($"已在战局内生成 {pending.DisplayName} ×{createdQuantity}{extra}");
        }

        // ------------------------------------------------------------------ 主线程：准备邮件上下文

        /// <summary>
        /// 在主线程读取 TarkovApplication 会话、后端地址与 Commando 配置；
        /// 返回 false 时 <paramref name="error"/> 是给用户看的原因。
        /// </summary>
        internal static bool TryPrepareMail(out MailContext context, out string error)
        {
            context = null;
            error = null;

            string host = DefaultHost;
            string sessionId = null;
            try
            {
                EFT.TarkovApplication app = null;
                if (EFT.TarkovApplication.Exist(out app) && app != null)
                {
                    try
                    {
                        sessionId = app.Session != null ? app.Session.GetPhpSessionId() : null;
                    }
                    catch
                    {
                        sessionId = null;
                    }

                    if (string.IsNullOrEmpty(sessionId))
                    {
                        try
                        {
                            sessionId = app._cachedPhpSessionId;
                        }
                        catch
                        {
                            sessionId = null;
                        }
                    }

                    try
                    {
                        string url = app._backendUrl;
                        if (!string.IsNullOrEmpty(url) && url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                        {
                            host = url.TrimEnd('/');
                        }
                    }
                    catch
                    {
                        // 使用默认地址
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 读取登录会话失败：" + ex.Message);
            }

            if (string.IsNullOrEmpty(sessionId))
            {
                error = "未找到有效的登录会话，请进入主菜单或战局后再试";
                return false;
            }

            string commandoId;
            bool giveEnabled;
            LoadCommandoConfig(out commandoId, out giveEnabled);
            if (!giveEnabled)
            {
                error = "服务端未启用 Commando 的 give 命令（core.json：giveCommandEnabled=false）";
                return false;
            }

            context = new MailContext
            {
                Host = host,
                SessionId = sessionId.Trim(),
                CommandoId = commandoId
            };
            return true;
        }

        /// <summary>
        /// 在独立后台线程发送 spt give（不触碰任何 Unity API，也不会捕获 Unity 同步上下文导致死锁）。
        /// </summary>
        internal static System.Threading.Tasks.Task<Result> StartMailGive(MailContext context, string templateId,
            string displayName, int count)
        {
            var tcs = new System.Threading.Tasks.TaskCompletionSource<Result>();
            var thread = new System.Threading.Thread(() =>
            {
                Result result;
                try
                {
                    result = SendGiveRequest(context, templateId, displayName, count);
                }
                catch (Exception ex)
                {
                    result = Fail("发送 spt give 失败：" + ex.Message);
                }

                tcs.TrySetResult(result);
            });
            thread.IsBackground = true;
            thread.Name = "CAS-ItemGive";
            thread.Start();
            return tcs.Task;
        }

        private static Result SendGiveRequest(MailContext context, string templateId, string displayName, int count)
        {
            string command = "spt give " + templateId + " " + count;
            string json = "{\"dialogId\":\"" + context.CommandoId + "\",\"type\":1,\"text\":\"" + command
                          + "\",\"replyTo\":null}";

            try
            {
                var client = new SPTushonka.Common.Http.Client(context.Host, context.SessionId, 2);
                byte[] response = client.PostAsync("/client/mail/msg/send", Encoding.UTF8.GetBytes(json), true)
                    .GetAwaiter().GetResult();
                string body = response != null ? Encoding.UTF8.GetString(response) : string.Empty;

                int err = 0;
                string errmsg = null;
                try
                {
                    using (JsonDocument doc = JsonDocument.Parse(body))
                    {
                        JsonElement root = doc.RootElement;
                        JsonElement errEl;
                        if (root.TryGetProperty("err", out errEl) && errEl.ValueKind == JsonValueKind.Number)
                        {
                            err = errEl.GetInt32();
                        }

                        JsonElement msgEl;
                        if (root.TryGetProperty("errmsg", out msgEl) && msgEl.ValueKind == JsonValueKind.String)
                        {
                            errmsg = msgEl.GetString();
                        }
                    }
                }
                catch
                {
                    // 响应不是预期 JSON：只记日志，不当作失败
                }

                try
                {
                    VisionHelperPlugin.Logger?.LogInfo(
                        $"[物品管理器] spt give 已发送：{displayName}（{templateId}）×{count} → host={context.Host} " +
                        $"err={err} 响应={Truncate(body, 200)}");
                }
                catch
                {
                    // 日志失败不影响结果
                }

                if (err != 0 || !string.IsNullOrEmpty(errmsg))
                {
                    return Fail("服务端返回错误：" + (string.IsNullOrEmpty(errmsg) ? "err=" + err : errmsg));
                }

                return Ok($"已通过 spt give 发放到邮箱：{displayName} ×{count}");
            }
            catch (Exception ex)
            {
                try
                {
                    VisionHelperPlugin.Logger?.LogWarning(
                        $"[物品管理器] 发送 spt give 失败（{displayName}/{templateId} ×{count}）：{ex}");
                }
                catch
                {
                    // 忽略日志异常
                }

                return Fail("发送 spt give 失败：" + ex.Message);
            }
        }

        private static void LoadCommandoConfig(out string commandoId, out bool giveEnabled)
        {
            commandoId = DefaultCommandoId;
            giveEnabled = true;
            try
            {
                string path = Path.Combine(CasPaths.GameRoot, "SPT_Runtime", "SPT_Data", "configs", "core.json");
                if (!File.Exists(path))
                {
                    return;
                }

                using (JsonDocument doc = JsonDocument.Parse(File.ReadAllBytes(path)))
                {
                    JsonElement root = doc.RootElement;
                    JsonElement features, chat, ids, commandoFeatures;
                    if (root.TryGetProperty("features", out features)
                        && features.TryGetProperty("chatbotFeatures", out chat))
                    {
                        if (chat.TryGetProperty("commandoFeatures", out commandoFeatures))
                        {
                            JsonElement enabledEl;
                            if (commandoFeatures.TryGetProperty("giveCommandEnabled", out enabledEl)
                                && (enabledEl.ValueKind == JsonValueKind.True
                                    || enabledEl.ValueKind == JsonValueKind.False))
                            {
                                giveEnabled = enabledEl.GetBoolean();
                            }
                        }

                        if (chat.TryGetProperty("ids", out ids))
                        {
                            JsonElement idEl;
                            if (ids.TryGetProperty("commando", out idEl) && idEl.ValueKind == JsonValueKind.String)
                            {
                                string value = idEl.GetString();
                                if (!string.IsNullOrEmpty(value) && value.Length >= 12)
                                {
                                    commandoId = value.Trim();
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 读取 core.json 失败，使用默认 Commando 配置：" + ex.Message);
            }
        }

        // ------------------------------------------------------------------ ItemFactory 解析

        private static ItemFactory ResolveItemFactory(out string source)
        {
            source = "start";
            try
            {
                EFT.TarkovApplication app = null;
                if (!EFT.TarkovApplication.Exist(out app) || app == null)
                {
                    source = "no-app";
                    return null;
                }

                // ① 首选 app.Session：运行时类型是 EftClientBackendSession（继承 ClientBackendSession，持有 _profileUpdaters）
                try
                {
                    var appSession = app.Session;
                    if (appSession == null)
                    {
                        source = "session-null";
                    }
                    else
                    {
                        EFT.ClientBackendSession backendSession = appSession.TryCast<EFT.ClientBackendSession>();
                        if (backendSession != null)
                        {
                            string note;
                            ItemFactory factory = FindFactoryInUpdaters(backendSession, out note);
                            if (factory != null)
                            {
                                source = "app.Session(" + note + ")";
                                return factory;
                            }

                            source = "app.Session-updaters:" + note;
                        }
                        else
                        {
                            source = "app.Session-type:" + appSession.GetType().Name;
                        }
                    }
                }
                catch (Exception ex)
                {
                    source = "session-ex:" + ex.Message;
                }

                // ② 备选 app.ClientBackEnd
                try
                {
                    var backend = app.ClientBackEnd;
                    if (backend == null)
                    {
                        source += "; backend-null";
                        return null;
                    }

                    EFT.ClientBackendSession backendSession = backend.TryCast<EFT.ClientBackendSession>();
                    if (backendSession != null)
                    {
                        string note;
                        ItemFactory factory = FindFactoryInUpdaters(backendSession, out note);
                        if (factory != null)
                        {
                            source = "ClientBackEnd(" + note + ")";
                            return factory;
                        }

                        source += "; backend-updaters:" + note;
                        return null;
                    }

                    source += "; backend-type:" + backend.GetType().Name;
                }
                catch (Exception ex)
                {
                    source += "; backend-ex:" + ex.Message;
                }
            }
            catch (Exception ex)
            {
                source = "error:" + ex.Message;
                VisionHelperPlugin.Logger?.LogWarning("[物品管理器] 解析 ItemFactory 异常：" + ex.Message);
            }

            return null;
        }

        /// <summary>
        /// 供只读用途（物品管理器结果行的物品图标）创建一个模板实例：
        /// 不进入背包 / 世界，不修改玩家数据，用完即可丢弃。
        /// </summary>
        internal static Item CreateTemplateItem(string templateId, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(templateId))
            {
                error = "empty-template";
                return null;
            }

            try
            {
                ItemFactory factory = ResolveItemFactory(out string source);
                if (factory == null)
                {
                    factory = CreateFallbackFactory(GameState.World(), out string note);
                    source = source + " -> " + note;
                }

                if (factory == null)
                {
                    error = "no-factory:" + source;
                    return null;
                }

                Item item = factory.CreateItem(factory.NextId.ToString(), templateId, null);
                if (item == null)
                {
                    error = "create-null:" + source;
                }

                return item;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        /// <summary>
        /// 战局内 _profileUpdaters 为空时的兜底：用 ObjectsFactory.CurrentItemTemplates 直接构造一个 ItemFactory。
        /// 主菜单没有 GameWorld 时同样可用（ObjectsFactory 为全局单例 / 静态模板）。
        /// </summary>
        private static ItemFactory CreateFallbackFactory(GameWorld world, out string note)
        {
            try
            {
                EFT.ObjectsFactory objectsFactory = null;
                if (world != null)
                {
                    objectsFactory = world.ObjectsFactory;
                }

                if (objectsFactory == null)
                {
                    try
                    {
                        objectsFactory = Comfort.Common.Singleton<EFT.ObjectsFactory>.Instance;
                    }
                    catch
                    {
                        objectsFactory = null;
                    }
                }

                JsonType.ItemTemplates templates = null;
                try
                {
                    templates = EFT.ObjectsFactory.CurrentItemTemplates;
                }
                catch
                {
                    templates = null;
                }

                if (templates == null)
                {
                    note = "fallback:templates-null";
                    return null;
                }

                if (_fallbackFactory == null || !ReferenceEquals(_fallbackTemplates, templates))
                {
                    _fallbackFactory = new EFT.ItemFactory(templates);
                    _fallbackTemplates = templates;
                }

                note = "fallback:new-ItemFactory";
                return _fallbackFactory;
            }
            catch (Exception ex)
            {
                note = "fallback-ex:" + ex.Message;
                return null;
            }
        }

        private static ItemFactory FindFactoryInUpdaters(EFT.ClientBackendSession session, out string note)
        {
            note = "none";
            try
            {
                var updaters = session._profileUpdaters;
                if (updaters == null)
                {
                    note = "updaters-null";
                    return null;
                }

                int count = 0;
                var types = new StringBuilder();
                foreach (var pair in updaters)
                {
                    count++;
                    EFT.IProfileUpdatesHandler handler = pair.Value;
                    if (handler == null)
                    {
                        continue;
                    }

                    EFT.ProfileUpdatesHandler updates = handler.TryCast<EFT.ProfileUpdatesHandler>();
                    if (updates == null)
                    {
                        types.Append(handler.GetType().Name).Append(',');
                        continue;
                    }

                    ItemFactory factory = updates._itemFactory;
                    if (factory != null)
                    {
                        note = "count=" + count + ",key=" + pair.Key;
                        return factory;
                    }

                    types.Append("ProfileUpdatesHandler(null-factory),");
                }

                note = "count=" + count + ",types=" + types;
            }
            catch (Exception ex)
            {
                note = "ex:" + ex.Message;
            }

            return null;
        }

        private static string Truncate(string text, int max)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            return text.Length <= max ? text : text.Substring(0, max) + "…";
        }

        private static Result Ok(string message)
        {
            return new Result { Success = true, Message = message };
        }

        private static Result Fail(string message)
        {
            return new Result { Success = false, Message = message };
        }
    }
}
