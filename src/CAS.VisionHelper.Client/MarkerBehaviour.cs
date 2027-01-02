using System;
using System.Collections.Generic;
using System.Text;
using EFT;
using EFT.Interactive;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 每帧驱动 + IMGUI 绘制（敌人标记 / 任务物品标记 / 具体标记点）。
    ///
    /// 【频率分层（性能与稳定性的折中）】
    ///   · 候选重建 5Hz：玩家列表 + 任务物品集合、身份分类、拼标签文字（字符串分配在这里）；
    ///   · 视线判定 15Hz：敌人 3 条射线 / 物品 1 条射线，带翻转确认（抗抖动）；
    ///   · 绘制    每帧：只做投影 + GUI 调用，无物理查询、无字符串拼接（除距离）。
    ///
    /// 【遮挡】"无条件显示标记" 打开时完全跳过视线判定（纯透视）；
    ///   关闭时敌人按 头/胸/骨盆 三点、物品按单点做射线判定。
    ///
    /// 【投影】WorldToViewportPoint（归一化）→ 屏幕像素，兼容 DLSS / FSR 超分。
    /// </summary>
    public class MarkerBehaviour : MonoBehaviour
    {
        /// <summary>Il2CppInterop 注入类型必须提供 (IntPtr) 构造函数。</summary>
        public MarkerBehaviour(IntPtr ptr) : base(ptr) { }

        private const string Tag = "[VisionHelper]";

        private const float EnemyTriangleOffset = 0.34f;
        private const float ItemTriangleOffset = 0.30f;
        private static readonly Vector3 ItemAnchorOffset = new Vector3(0f, 0.06f, 0f);
        private static readonly Vector3 CorpseAnchorOffset = new Vector3(0f, 0.45f, 0f);
        private static readonly Color CorpseMarkerColor = new Color(0.62f, 0.64f, 0.67f, 1f);

        // 任务地点：取区域中点，再把标记抬到地面上方一点，避免贴地看不清
        private static readonly Vector3 QuestLocationAnchorOffset = new Vector3(0f, 0.40f, 0f);
        private const float QuestLocationTriangleOffset = 0.50f;

        // 撤离点 / 转移点 / 路径点：同样抬离地面
        private static readonly Vector3 LocationAnchorOffset = new Vector3(0f, 0.50f, 0f);
        private const float LocationTriangleOffset = 0.50f;

        private List<TargetInfo> _targets;
        private Dictionary<string, TargetInfo> _cache;
        private Dictionary<string, bool> _visible;
        private Dictionary<string, int> _pending;
        private Dictionary<string, bool> _offscreen;

        /// <summary>临时路径点（F7）：只保留最新一个，换局清空。</summary>
        private Vector3 _tempWaypoint;
        private bool _hasTempWaypoint;

        private float _nextCandidateAt;
        private float _nextVisibilityAt;
        private float _lastVisibilityAt = -10f;
        private Quaternion _lastVisibilityRotation = Quaternion.identity;
        private bool _hasVisibilityRotation;

        private bool _hotkeyOn = true;
        private int _lastWorldId;
        private bool _loggedFirstDraw;
        private bool _loggedNoWorld;
        private bool _loggedQuestScan;
        private bool _loggedRequiredScan;
        private readonly HashSet<string> _unmatchedQuestItemTemplates = new HashSet<string>(StringComparer.Ordinal);

        // 「任务管理」按支线任务过滤后的需求物品归属缓存（随需求映射 / 配置 / 类别开关变化重建）
        private Dictionary<string, QuestItemOwnerInfo> _requiredEffective;
        private Dictionary<string, QuestItemOwnerInfo> _requiredEffectiveSource;
        private int _requiredEffectiveRev = -1;
        private int _requiredEffectiveFlags = -1;

        // 「标记含目标物品的容器」：场景容器索引/内容扫描 + 按开关过滤后的支线任务归属缓存
        private static readonly Vector3 ContainerAnchorOffset = new Vector3(0f, 0.30f, 0f);
        private const float ContainerTriangleOffset = 0.36f;
        private ContainerLootScanner _containerScanner;
        private Dictionary<string, ContainerQuestOwner> _containerQuestMap;
        private Dictionary<string, QuestItemOwnerInfo> _containerQuestSource;
        private int _containerQuestRev = -1;
        private bool _loggedContainerScan;
        private int _lastContainerMatched = -1;

        private sealed class ContainerQuestOwner
        {
            internal string Name;
        }

        private static float _lastErrorAt;
        private static GUIStyle _hudStyle;

        // ------------------------------------------------------------------ 状态

        private void EnsureState()
        {
            if (_targets == null)
            {
                _targets = new List<TargetInfo>();
            }

            if (_cache == null)
            {
                _cache = new Dictionary<string, TargetInfo>(StringComparer.Ordinal);
            }

            if (_visible == null)
            {
                _visible = new Dictionary<string, bool>(StringComparer.Ordinal);
            }

            if (_pending == null)
            {
                _pending = new Dictionary<string, int>(StringComparer.Ordinal);
            }

            if (_offscreen == null)
            {
                _offscreen = new Dictionary<string, bool>(StringComparer.Ordinal);
            }
        }

        private bool IsMarkerOn()
        {
            return Settings.Bound && Settings.Enabled.Value && _hotkeyOn;
        }

        // ------------------------------------------------------------------ Update

        private float _refreshAt = -1f;
        private float _refreshAlpha = 1f;
        private string _lastRefreshMode;
        private string _currentMode = "始终";
        private bool _refreshActivated;
        private bool _tickPending;

        private float _itemRefreshAt = -1f;
        private float _itemRefreshAlpha = 1f;
        private string _itemLastMode;
        private bool _itemActivated;
        private bool _itemTickPending;
        private string _itemMode = "始终";

        // 转移点：FindObjectsOfType 会遍历整个场景（实测森林 150–250ms/次），
        // 改为每局只扫描一次并缓存；只有首次结果为空时才短间隔补扫（最多 3 次）
        private EFT.Interactive.TransitPoint[] _transitCache;
        private float _nextTransitScanAt;
        private int _transitScanAttempts;

        // 性能统计（每 10 秒输出一次）
        private float _perfWindowStart = -1f;
        private int _perfFrames;
        private double _perfUpdateMs;
        private double _perfMaxUpdateMs;
        private double _perfRefreshMs;
        private double _perfVisibilityMs;
        private double _perfOnGuiMs;

        // 地点标记的刷新节拍（任务地点 / 撤离点 / 转移点 / 临时路径点共用）
        private float _locRefreshAt = -1f;
        private float _locRefreshAlpha = 1f;
        private string _locLastMode;
        private bool _locActivated;
        private string _locMode = "始终";

        /// <summary>本局是否已经提示过"跳过死亡玩家"（避免刷屏）。</summary>
        private bool _loggedDeadSkip;

        // 刷新跟踪 HUD：最近一次自动 tick / 手动刷新的时间（unscaledTime）
        private float _enemyTickAt = -10f;
        private float _enemyManualAt = -10f;
        private float _itemTickAt = -10f;
        private float _itemManualAt = -10f;
        private float _locTickAt = -10f;
        private float _locManualAt = -10f;

        /// <summary>配置界面打开时调用：把 F8 的临时开关恢复到"开"，避免标记处于关闭状态让人误以为失灵。</summary>
        internal static void EnsureMarkerVisible()
        {
            MarkerBehaviour behaviour = VisionHelperPlugin.Behaviour;
            if (behaviour == null)
            {
                return;
            }

            if (!behaviour._hotkeyOn)
            {
                behaviour._hotkeyOn = true;
                VisionHelperPlugin.Logger?.LogInfo("[标记] 打开配置界面，已自动恢复标记显示");
            }
        }

        private void Update()
        {
            float perfStart = Time.realtimeSinceStartup;

            try
            {
                if (!Settings.Bound)
                {
                    return;
                }

                EnsureState();
                ItemSpawner.TickPendingRaidSpawn();

                if (Settings.ToggleKey != null && Input.GetKeyDown(Settings.ToggleKey.Value))
                {
                    _hotkeyOn = !_hotkeyOn;
                    VisionHelperPlugin.Logger?.LogInfo(
                        _hotkeyOn ? $"{Tag} 标记已开启（热键）" : $"{Tag} 标记已关闭（热键）");
                }

                if (Settings.MasterHotkey != null && Settings.MasterHotkey.Value != KeyCode.None
                    && Time.unscaledTime - EnemyPageConfig.LastBindAt > 0.4f
                    && Input.GetKeyDown(Settings.MasterHotkey.Value))
                {
                    Settings.Enabled.Value = !Settings.Enabled.Value;
                    VisionHelperPlugin.Logger?.LogInfo(
                        Settings.Enabled.Value ? $"{Tag} 模组已开启（总开关热键）" : $"{Tag} 模组已关闭（总开关热键）");
                }

                Policy.Refresh();
                UpdateRefreshCycle();
                UpdateItemRefreshCycle();
                UpdateLocationRefreshCycle();
                HandlePlaceHotkeys();

                if (!IsMarkerOn())
                {
                    if (_targets.Count > 0)
                    {
                        _targets.Clear();
                    }

                    return;
                }

                float now = Time.unscaledTime;
                GameWorld world = GameState.World();
                Camera cam = CameraResolver.Resolve();

                if (world == null || cam == null)
                {
                    if (!_loggedNoWorld)
                    {
                        _loggedNoWorld = true;
                        VisionHelperPlugin.Logger?.LogInfo($"{Tag} 尚未进入战局（等待 GameWorld/相机）。");
                    }

                    _targets.Clear();
                    return;
                }

                _loggedNoWorld = false;

                if (now >= _nextCandidateAt)
                {
                    _nextCandidateAt = now + 0.2f;

                    float refreshStart = Time.realtimeSinceStartup;
                    RefreshTargets(world, cam);
                    _perfRefreshMs += (Time.realtimeSinceStartup - refreshStart) * 1000.0;

                    // 新出现的目标立即补一次视线判定，避免在下一个刷新节拍前先以"可见"状态画出
                    if (_targets != null && _visible != null)
                    {
                        for (int i = 0; i < _targets.Count; i++)
                        {
                            if (!_visible.ContainsKey(_targets[i].Id))
                            {
                                _nextVisibilityAt = 0f;
                                break;
                            }
                        }
                    }
                }

                if (!Policy.NeedsLineOfSight && !AnyCorpseRequiresLineOfSight())
                {
                    return;
                }

                float hz = Settings.RefreshHz != null ? Settings.RefreshHz.Value : 15f;
                hz = Mathf.Clamp(hz, 2f, 30f);
                float interval = 1f / hz;

                bool due = now >= _nextVisibilityAt;
                bool rotationTriggered = false;
                if (!due && now - _lastVisibilityAt >= Mathf.Max(interval * 0.5f, 1f / 30f))
                {
                    try
                    {
                        if (!_hasVisibilityRotation
                            || Quaternion.Angle(_lastVisibilityRotation, cam.transform.rotation) >= 1.5f)
                        {
                            rotationTriggered = true;
                        }
                    }
                    catch
                    {
                        // 相机状态不可读时按固定节拍刷新
                    }
                }

                if (due || rotationTriggered)
                {
                    _nextVisibilityAt = now + interval;
                    _lastVisibilityAt = now;
                    try
                    {
                        _lastVisibilityRotation = cam.transform.rotation;
                        _hasVisibilityRotation = true;
                    }
                    catch
                    {
                        // 忽略
                    }

                    float visibilityStart = Time.realtimeSinceStartup;
                    RefreshVisibility(world, cam);
                    _perfVisibilityMs += (Time.realtimeSinceStartup - visibilityStart) * 1000.0;
                }
            }
            catch (Exception ex)
            {
                LogErrorThrottled("Update", ex);
            }
            finally
            {
                PerfFrame(perfStart);
            }
        }

        /// <summary>组件销毁时清一下状态，避免换局/卸载后持有引用。</summary>
        private void OnDestroy()
        {
            try
            {
                _targets?.Clear();
                _cache?.Clear();
                _visible?.Clear();
                _pending?.Clear();
                _offscreen?.Clear();
            }
            catch
            {
                // 退出阶段忽略
            }
        }

        /// <summary>每帧计时与 10 秒一次的统计输出（仅在"性能日志"开启时打日志）。</summary>
        private void PerfFrame(float start)
        {
            double ms = (Time.realtimeSinceStartup - start) * 1000.0;
            _perfUpdateMs += ms;
            if (ms > _perfMaxUpdateMs)
            {
                _perfMaxUpdateMs = ms;
            }

            _perfFrames++;

            if (Settings.PerfLog == null || !Settings.PerfLog.Value)
            {
                _perfWindowStart = -1f;
                return;
            }

            float now = Time.unscaledTime;
            if (_perfWindowStart < 0f)
            {
                BeginPerfWindow(now);
                return;
            }

            float seconds = now - _perfWindowStart;
            if (seconds < 10f)
            {
                return;
            }

            int frames = Mathf.Max(1, _perfFrames);
            VisionHelperPlugin.Logger?.LogInfo(
                $"[性能] {seconds:0.0}s 帧={frames} 帧时/峰={_perfUpdateMs / frames:0.00}/{_perfMaxUpdateMs:0.00}ms " +
                $"候选={_perfRefreshMs / seconds:0.0}ms/s 遮挡={_perfVisibilityMs / seconds:0.0}ms/s " +
                $"OnGUI={_perfOnGuiMs / seconds:0.0}ms/s 目标={_targets.Count} 射线={Occlusion.RaycastCount}");

            BeginPerfWindow(now);
        }

        private void BeginPerfWindow(float now)
        {
            _perfWindowStart = now;
            _perfFrames = 0;
            _perfUpdateMs = 0;
            _perfMaxUpdateMs = 0;
            _perfRefreshMs = 0;
            _perfVisibilityMs = 0;
            _perfOnGuiMs = 0;
            Occlusion.ResetRaycastCount();
        }

        // ------------------------------------------------------------------ 候选

        private void RefreshTargets(GameWorld world, Camera cam)
        {
            _targets.Clear();

            if (!GameState.IsRaidLike(world))
            {
                return;
            }

            Player me;
            try
            {
                me = world.MainPlayer;
            }
            catch
            {
                me = null;
            }

            if (me == null)
            {
                return;
            }

            int worldId;
            try
            {
                worldId = world.GetInstanceID();
            }
            catch
            {
                worldId = 0;
            }

            if (worldId != _lastWorldId)
            {
                _lastWorldId = worldId;
                _cache.Clear();
                _visible.Clear();
                _pending.Clear();
                _offscreen.Clear();
                _lastVisibilityAt = -10f;
                _hasVisibilityRotation = false;
                _lastVisibilityRotation = Quaternion.identity;
                QuestLocationResolver.ResetForWorld(worldId);
                _tempWaypoint = Vector3.zero;
                _hasTempWaypoint = false;
                _loggedDeadSkip = false;
                _loggedQuestScan = false;
                _loggedRequiredScan = false;
                _unmatchedQuestItemTemplates.Clear();
                _requiredEffective = null;
                _requiredEffectiveSource = null;
                _requiredEffectiveRev = -1;
                _requiredEffectiveFlags = -1;
                _transitCache = null;
                _nextTransitScanAt = 0f;
                _transitScanAttempts = 0;
                if (_containerScanner != null)
                {
                    _containerScanner.ResetForWorld(worldId);
                }
                else
                {
                    _containerScanner = new ContainerLootScanner();
                    _containerScanner.ResetForWorld(worldId);
                }

                _containerQuestMap = null;
                _containerQuestSource = null;
                _containerQuestRev = -1;
                _loggedContainerScan = false;
                _lastContainerMatched = -1;
                _perfWindowStart = -1f;
                Occlusion.ResetForWorld(world);
                Occlusion.ResetRaycastCount();
                VisionHelperPlugin.Logger?.LogInfo($"{Tag} 检测到新战局，已清空上一局的缓存。");
            }

            Settings.RefreshColors();

            Vector3 mePos;
            try
            {
                mePos = me.Transform.position;
            }
            catch
            {
                return;
            }

            if (Settings.EnemyMarkersEnabled == null || Settings.EnemyMarkersEnabled.Value)
            {
                RefreshEnemies(world, me, mePos);
                RefreshCorpses(world, me, mePos);
            }

            if (Settings.QuestItemMarkers != null && Settings.QuestItemMarkers.Value)
            {
                RefreshQuestItems(world, me, mePos);
                RefreshCustomItems(world, mePos);
                RefreshContainerItems(me, mePos);
            }

            if (Settings.LocationMarkersEnabled != null && Settings.LocationMarkersEnabled.Value)
            {
                PlacePageConfig place = PlacePageConfig.Current;

                if (place.QuestEnabled || place.StoryQuestEnabled)
                {
                    RefreshQuestLocations(me, mePos);
                }

                if (place.ExtractEnabled || place.ExtractUnavailableEnabled)
                {
                    RefreshExtractPoints(world, me, mePos);
                }

                if (place.TransitEnabled || place.TransitUnavailableEnabled)
                {
                    RefreshTransitPoints(mePos);
                }

                if (place.TempWaypointEnabled)
                {
                    RefreshWaypoints(mePos);
                }
            }
        }

        /// <summary>
        /// 进行中任务的地点：读取 QuestBook 中 Started 任务的条件（到达 / 埋放物品 / 放置信标 / 区域内击杀等），
        /// 再匹配场景中的区域触发器（QuestTrigger / PlaceItemTrigger / 任务对象）的位置作为标记锚点。
        /// </summary>
        private void RefreshQuestLocations(Player me, Vector3 mePos)
        {
            if (me == null)
            {
                return;
            }

            List<QuestLocationPlacement> placements = QuestLocationResolver.GetPlacements(me, Time.unscaledTime);
            if (placements == null || placements.Count == 0)
            {
                return;
            }

            PlacePageConfig place = PlacePageConfig.Current;
            float limit = Policy.MaxDistance;
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < placements.Count; i++)
            {
                QuestLocationPlacement placement = placements[i];
                Transform anchor = placement.Anchor;
                if (anchor == null)
                {
                    continue;
                }

                Vector3 position;
                try
                {
                    position = anchor.position;
                }
                catch
                {
                    continue;
                }

                float distance;
                try
                {
                    distance = Vector3.Distance(mePos, position);
                }
                catch
                {
                    continue;
                }

                if (distance > limit)
                {
                    continue;
                }

                bool storyPlace = placement.Story;
                if (storyPlace ? !place.StoryQuestEnabled : !place.QuestEnabled)
                {
                    continue;
                }

                string questName = placement.QuestName;
                string info = placement.Info;

                // 同一任务可能有多个地点（不同区域 / 多条条件指向同一位置），按"任务名 + 位置"去重
                string dedupeKey = (storyPlace ? "story|" : "side|") + questName + "@" +
                                   Mathf.RoundToInt(position.x / 2f) + "," +
                                   Mathf.RoundToInt(position.y / 2f) + "," +
                                   Mathf.RoundToInt(position.z / 2f);
                if (!seen.Add(dedupeKey))
                {
                    continue;
                }

                string id = "qloc:" + placement.Key + ":" + SafeInstanceId(anchor);

                TargetInfo entry;
                if (!_cache.TryGetValue(id, out entry))
                {
                    entry = new TargetInfo { Id = id };
                    _cache[id] = entry;
                }

                bool labelChanged = !string.Equals(entry.Name, questName, StringComparison.Ordinal)
                                    || !string.Equals(entry.Info, info, StringComparison.Ordinal);

                entry.Player = null;
                entry.Anchor = anchor;
                entry.AnchorOffset = QuestLocationAnchorOffset;
                entry.TriangleOffset = QuestLocationTriangleOffset;
                entry.IsQuestItem = false;
                entry.IsQuestLocation = true;
                entry.Location = LocationKind.Quest;
                entry.LocationAvailable = true;
                entry.Kind = FactionKind.Other;
                entry.Color = storyPlace ? place.StoryQuestColorValue : place.QuestColorValue;
                entry.FactionLabel = string.Empty;
                entry.Name = questName;
                entry.Info = info;
                entry.Teammate = false;

                if (labelChanged || string.IsNullOrEmpty(entry.Rich))
                {
                    BuildLocationLabels(entry);
                }

                _targets.Add(entry);
            }
        }

        /// <summary>
        /// 撤离点：读 GameWorld.ExfiltrationController 的撤离点数组。
        /// 可用性按 EExfiltrationStatus 判定（RegularMode / Countdown 视为可用），
        /// 颜色分别取 place.json 的 A / U 色。
        /// </summary>
        private void RefreshExtractPoints(GameWorld world, Player me, Vector3 mePos)
        {
            CommonAssets.Scripts.Game.ExfiltrationController controller;
            try
            {
                controller = world.ExfiltrationController;
            }
            catch
            {
                return;
            }

            if (controller == null)
            {
                return;
            }

            bool scav = false;
            try
            {
                scav = me != null && me.Profile != null && me.Profile.Side == EPlayerSide.Savage;
            }
            catch
            {
                scav = false;
            }

            PlacePageConfig place = PlacePageConfig.Current;
            float limit = Policy.MaxDistance;

            if (scav)
            {
                Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<EFT.Interactive.ScavExfiltrationPoint> scavPoints;
                try
                {
                    scavPoints = controller.ScavExfiltrationPoints;
                }
                catch
                {
                    return;
                }

                if (scavPoints == null)
                {
                    return;
                }

                int scavCount;
                try
                {
                    scavCount = scavPoints.Length;
                }
                catch
                {
                    return;
                }

                for (int i = 0; i < scavCount; i++)
                {
                    EFT.Interactive.ScavExfiltrationPoint point;
                    try
                    {
                        point = scavPoints[i];
                    }
                    catch
                    {
                        continue;
                    }

                    CollectExfiltrationPoint(point, "exfilS:", mePos, limit, place);
                }

                return;
            }

            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<EFT.Interactive.ExfiltrationPoint> points;
            try
            {
                points = controller.ExfiltrationPoints;
            }
            catch
            {
                return;
            }

            if (points == null)
            {
                return;
            }

            int count;
            try
            {
                count = points.Length;
            }
            catch
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                EFT.Interactive.ExfiltrationPoint point;
                try
                {
                    point = points[i];
                }
                catch
                {
                    continue;
                }

                CollectExfiltrationPoint(point, "exfil:", mePos, limit, place);
            }
        }

        /// <summary>把单个撤离点转成绘制条目（PMC / Scav 两条数组共用）。</summary>
        private void CollectExfiltrationPoint(EFT.Interactive.ExfiltrationPoint point, string keyPrefix,
            Vector3 mePos, float limit, PlacePageConfig place)
        {
            if (point == null)
            {
                return;
            }

            Transform anchor;
            try
            {
                anchor = point.transform;
            }
            catch
            {
                anchor = null;
            }

            if (anchor == null)
            {
                return;
            }

            Vector3 position;
            try
            {
                position = anchor.position;
            }
            catch
            {
                return;
            }

            if (Vector3.Distance(mePos, position) > limit)
            {
                return;
            }

            bool available = IsExfiltrationAvailable(point);
            if ((available && !place.ExtractEnabled) || (!available && !place.ExtractUnavailableEnabled))
            {
                return;
            }

            string id = keyPrefix + SafeInstanceId(point);

            TargetInfo entry;
            if (!_cache.TryGetValue(id, out entry))
            {
                entry = new TargetInfo { Id = id };
                _cache[id] = entry;
            }

            entry.Player = null;
            entry.Anchor = anchor;
            entry.AnchorOffset = LocationAnchorOffset;
            entry.TriangleOffset = LocationTriangleOffset;
            entry.IsQuestItem = false;
            entry.IsQuestLocation = true;
            entry.Location = LocationKind.Extract;
            entry.LocationAvailable = available;
            entry.Kind = FactionKind.Other;
            entry.Color = available ? place.ExtractAvailableColorValue : place.ExtractUnavailableColorValue;
            entry.FactionLabel = string.Empty;
            entry.Name = SafeExfiltrationName(point);
            entry.Info = null;
            entry.Teammate = false;
            BuildLocationLabels(entry);

            _targets.Add(entry);
        }

        private static bool IsExfiltrationAvailable(EFT.Interactive.ExfiltrationPoint point)
        {
            try
            {
                EFT.Interactive.EExfiltrationStatus status = point.Status;
                return status == EFT.Interactive.EExfiltrationStatus.RegularMode
                       || status == EFT.Interactive.EExfiltrationStatus.Countdown;
            }
            catch
            {
                // 读不到状态时按可用处理，避免把能走的点标成红的
                return true;
            }
        }

        private static string SafeExfiltrationName(EFT.Interactive.ExfiltrationPoint point)
        {
            try
            {
                EFT.Interactive.ExitTriggerSettings settings = point.Settings;
                if (settings != null && !string.IsNullOrEmpty(settings.Name))
                {
                    return Sanitize(LocalizeGameText(settings.Name));
                }
            }
            catch
            {
                // 退回 Description
            }

            try
            {
                if (!string.IsNullOrEmpty(point.Description))
                {
                    return Sanitize(LocalizeGameText(point.Description));
                }
            }
            catch
            {
                // 退回通用名
            }

            return "撤离点";
        }

        /// <summary>
        /// 用游戏本地化表把撤离点 / 转移点的名称键（如 "Gate 3"、"FAC_TRANSIT_12"）翻成当前语言。
        /// 键不存在或本地化异常时原样返回，不会丢名称。
        /// </summary>
        private static string LocalizeGameText(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return key;
            }

            try
            {
                string localized = key.Localized();
                if (!string.IsNullOrEmpty(localized))
                {
                    return localized;
                }
            }
            catch
            {
                // 忽略，退回原名
            }

            return key;
        }

        /// <summary>
        /// 转移点：场景里数量很少，FindObjectsOfType（带 inactive）只在进局后扫描一次并缓存，
        /// 之后每帧只读取缓存对象的实时状态（IsActive && Enabled）。
        /// 之前每 3 秒重扫一次，在大地图上每次要 150–250ms，是「每 10 秒峰值帧时」的主因。
        /// </summary>
        private void RefreshTransitPoints(Vector3 mePos)
        {
            float now = Time.unscaledTime;
            bool needScan = _transitCache == null
                            || (_transitCache.Length == 0 && _transitScanAttempts < 3 && now >= _nextTransitScanAt);
            if (needScan)
            {
                _transitScanAttempts++;
                _nextTransitScanAt = now + 20f;
                try
                {
                    _transitCache = UnityEngine.Object.FindObjectsOfType<EFT.Interactive.TransitPoint>(true);
                }
                catch
                {
                    _transitCache = null;
                    return;
                }
            }

            EFT.Interactive.TransitPoint[] points = _transitCache;

            if (points == null || points.Length == 0)
            {
                return;
            }

            PlacePageConfig place = PlacePageConfig.Current;
            float limit = Policy.MaxDistance;

            for (int i = 0; i < points.Length; i++)
            {
                EFT.Interactive.TransitPoint point = points[i];
                if (point == null)
                {
                    continue;
                }

                Transform anchor;
                try
                {
                    anchor = point.transform;
                }
                catch
                {
                    anchor = null;
                }

                if (anchor == null)
                {
                    continue;
                }

                Vector3 position;
                try
                {
                    position = anchor.position;
                }
                catch
                {
                    continue;
                }

                if (Vector3.Distance(mePos, position) > limit)
                {
                    continue;
                }

                bool available = IsTransitAvailable(point);
                if ((available && !place.TransitEnabled) || (!available && !place.TransitUnavailableEnabled))
                {
                    continue;
                }

                string id = "transit:" + SafeInstanceId(point);

                TargetInfo entry;
                if (!_cache.TryGetValue(id, out entry))
                {
                    entry = new TargetInfo { Id = id };
                    _cache[id] = entry;
                }

                entry.Player = null;
                entry.Anchor = anchor;
                entry.AnchorOffset = LocationAnchorOffset;
                entry.TriangleOffset = LocationTriangleOffset;
                entry.IsQuestItem = false;
                entry.IsQuestLocation = true;
                entry.Location = LocationKind.Transit;
                entry.LocationAvailable = available;
                entry.Kind = FactionKind.Other;
                entry.Color = available ? place.TransitAvailableColorValue : place.TransitUnavailableColorValue;
                entry.FactionLabel = string.Empty;
                entry.Name = SafeTransitName(point);
                entry.Info = null;
                entry.Teammate = false;
                BuildLocationLabels(entry);

                _targets.Add(entry);
            }
        }

        private static bool IsTransitAvailable(EFT.Interactive.TransitPoint point)
        {
            try
            {
                return point.IsActive && point.Enabled;
            }
            catch
            {
                return true;
            }
        }

        private static string SafeTransitName(EFT.Interactive.TransitPoint point)
        {
            try
            {
                if (point.parameters != null)
                {
                    // 转移点名称键（如 tr_interchange_customs → "转移点01"）只给编号，
                    // 目标描述键（*_desc / description → "前往海关"）才是有意义的目的地文本。
                    string target = LocalizeGameKey(point.parameters.description);
                    if (!string.IsNullOrEmpty(target))
                    {
                        return Sanitize(target);
                    }

                    string name = LocalizeGameKey(point.parameters.name);
                    if (!string.IsNullOrEmpty(name))
                    {
                        return Sanitize(name);
                    }

                    if (!string.IsNullOrEmpty(point.parameters.description))
                    {
                        return Sanitize(point.parameters.description);
                    }

                    if (!string.IsNullOrEmpty(point.parameters.name))
                    {
                        return Sanitize(point.parameters.name);
                    }
                }
            }
            catch
            {
                // 退回 Description
            }

            try
            {
                if (!string.IsNullOrEmpty(point.Description))
                {
                    return Sanitize(LocalizeGameText(point.Description));
                }
            }
            catch
            {
                // 退回通用名
            }

            return "转移点";
        }

        /// <summary>
        /// 尝试把本地化键翻成当前语言；键在语言表中缺失（游戏会原样返回键）时返回 null。
        /// </summary>
        private static string LocalizeGameKey(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            try
            {
                string localized = key.Localized();
                if (!string.IsNullOrEmpty(localized) && !string.Equals(localized, key, StringComparison.Ordinal))
                {
                    return localized;
                }
            }
            catch
            {
                // 忽略，按缺失处理
            }

            return null;
        }

        /// <summary>临时路径点：只画最新记录的那一个（F7 在脚下记录/更新）。</summary>
        private void RefreshWaypoints(Vector3 mePos)
        {
            if (!_hasTempWaypoint)
            {
                return;
            }

            PlacePageConfig place = PlacePageConfig.Current;
            if (!place.TempWaypointEnabled)
            {
                return;
            }

            Vector3 position = _tempWaypoint;
            if (Vector3.Distance(mePos, position) > Policy.MaxDistance)
            {
                return;
            }

            const string id = "wp:temp";

            TargetInfo entry;
            if (!_cache.TryGetValue(id, out entry))
            {
                entry = new TargetInfo { Id = id };
                _cache[id] = entry;
            }

            entry.Player = null;
            entry.Anchor = null;
            entry.UseStaticPosition = true;
            entry.StaticPosition = position;
            entry.AnchorOffset = LocationAnchorOffset;
            entry.TriangleOffset = LocationTriangleOffset;
            entry.IsQuestItem = false;
            entry.IsQuestLocation = true;
            entry.Location = LocationKind.Waypoint;
            entry.LocationAvailable = true;
            entry.Kind = FactionKind.Other;
            entry.Color = place.TempWaypointColorValue;
            entry.FactionLabel = string.Empty;
            entry.Name = "临时路径点";
            entry.Info = null;
            entry.Teammate = false;
            BuildLocationLabels(entry);

            _targets.Add(entry);
        }

        /// <summary>地点标记热键：F6 开关地点标记；F7 记录/更新临时路径点。</summary>
        private void HandlePlaceHotkeys()
        {
            if (Settings.LocationMarkersEnabled == null)
            {
                return;
            }

            PlacePageConfig place = PlacePageConfig.Current;

            KeyCode toggle = EnemyPageConfig.ParseKey(place.Hotkey);
            if (toggle != KeyCode.None
                && Time.unscaledTime - EnemyPageConfig.LastBindAt > 0.4f
                && Input.GetKeyDown(toggle))
            {
                Settings.LocationMarkersEnabled.Value = !Settings.LocationMarkersEnabled.Value;
                VisionHelperPlugin.Logger?.LogInfo(
                    Settings.LocationMarkersEnabled.Value
                        ? $"{Tag} 地点标记已开启（热键）"
                        : $"{Tag} 地点标记已关闭（热键）");
                return;
            }

            if (!Settings.LocationMarkersEnabled.Value || !place.TempWaypointEnabled || !IsMarkerOn())
            {
                return;
            }

            KeyCode waypointKey = EnemyPageConfig.ParseKey(place.TempWaypointHotkey);
            if (waypointKey == KeyCode.None
                || Time.unscaledTime - EnemyPageConfig.LastBindAt < 0.4f
                || !Input.GetKeyDown(waypointKey))
            {
                return;
            }

            GameWorld world = GameState.World();
            Player me = world != null ? world.MainPlayer : null;
            if (me == null)
            {
                return;
            }

            Vector3 position;
            try
            {
                position = me.Transform.position;
            }
            catch
            {
                return;
            }

            _tempWaypoint = position;
            _hasTempWaypoint = true;
            VisionHelperPlugin.Logger?.LogInfo($"{Tag} 临时路径点已更新：{position}");
        }

        private static string SafeInstanceId(UnityEngine.Object obj)
        {
            try
            {
                return obj.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            catch
            {
                return "0";
            }
        }

        /// <summary>自定义物品：遍历 GameWorld.AllLoot，把模板 ID 命中的战利品做成标记。</summary>
        private void RefreshCustomItems(GameWorld world, Vector3 mePos)
        {
            if (Settings.QuestItemMarkers == null || !Settings.QuestItemMarkers.Value)
            {
                return;
            }

            CustomItemStore store = CustomItemStore.Current;
            if (store == null || store.Items == null || store.Items.Count == 0)
            {
                return;
            }

            var lookup = new System.Collections.Generic.Dictionary<string, CustomItemStore.CustomItem>(
                store.Items.Count, StringComparer.Ordinal);
            for (int i = 0; i < store.Items.Count; i++)
            {
                CustomItemStore.CustomItem custom = store.Items[i];
                if (custom == null || !custom.Visible || string.IsNullOrEmpty(custom.Id))
                {
                    continue;
                }

                if (!lookup.ContainsKey(custom.Id))
                {
                    lookup[custom.Id] = custom;
                }
            }

            if (lookup.Count == 0)
            {
                return;
            }

            // 用"场景里还存在的战利品"而不是 AllLoot 快照：物品被捡走后 LootItem 会被销毁/移除，
            // 标记也会随之消失。
            var lootItems = world.LootItems;
            if (lootItems == null)
            {
                return;
            }

            int lootCount = lootItems.Count;
            for (int i = 0; i < lootCount; i++)
            {
                EFT.Interactive.LootItem loot = lootItems.GetByIndex(i);
                if (loot == null)
                {
                    continue;
                }

                string templateId = loot.TemplateId;
                CustomItemStore.CustomItem custom;
                if (string.IsNullOrEmpty(templateId) || !lookup.TryGetValue(templateId, out custom))
                {
                    continue;
                }

                Vector3 position;
                try
                {
                    position = loot.transform.position;
                }
                catch
                {
                    continue;
                }

                if (Vector3.Distance(mePos, position) > Policy.MaxDistance)
                {
                    continue;
                }

                string lootKey = string.IsNullOrEmpty(loot.ItemId) ? loot.StaticId : loot.ItemId;
                string id = "custom:" + lootKey;
                TargetInfo entry;
                if (!_cache.TryGetValue(id, out entry))
                {
                    entry = new TargetInfo { Id = id };
                    _cache[id] = entry;
                }

                entry.Player = null;
                entry.Anchor = null;
                entry.UseStaticPosition = true;
                entry.StaticPosition = position;
                entry.AnchorOffset = ItemAnchorOffset;
                entry.TriangleOffset = ItemTriangleOffset;
                entry.IsQuestItem = true;
                entry.Kind = FactionKind.Other;
                entry.FactionLabel = string.Empty;
                entry.Teammate = false;

                Color parsed;
                entry.Color = EnemyPageConfig.TryParseHex(custom.Color, out parsed) ? parsed : Settings.QuestItemColor;
                entry.Name = custom.Name;
                BuildItemLabels(entry);

                _targets.Add(entry);
            }
        }

        /// <summary>
        /// 「标记含目标物品的容器」：
        ///   · 支线任务：任务管理里同时启用"任务标记"与"容器标记（箱子图标）"的任务，
        ///     容器内含有其未完成需求物品时，只标记这一个容器（箱子图标 + 支线任务配色）；
        ///   · 自定义物品：显示开关与容器开关都打开时，容器内含有该物品则标记容器（自定义配色）；
        ///   · 容器内容扫描由 <see cref="ContainerLootScanner"/> 分帧限量缓存，开关全关时完全不扫描。
        /// </summary>
        private void RefreshContainerItems(EFT.Player me, Vector3 mePos)
        {
            bool sideRequiredVisible = ItemPageConfig.CategoryVisible("SideRequiredItem");
            Dictionary<string, ContainerQuestOwner> questMap = null;
            if (sideRequiredVisible)
            {
                Dictionary<string, QuestItemOwnerInfo> requiredMap = null;
                try
                {
                    requiredMap = QuestLocationResolver.GetRequiredItemMap(me, Time.unscaledTime);
                }
                catch
                {
                    requiredMap = null;
                }

                if (requiredMap != null && requiredMap.Count > 0)
                {
                    int rev = RequiredQuestConfig.Revision;
                    if (!ReferenceEquals(_containerQuestSource, requiredMap) || _containerQuestRev != rev)
                    {
                        _containerQuestMap = BuildContainerQuestMap(requiredMap);
                        _containerQuestSource = requiredMap;
                        _containerQuestRev = rev;
                    }

                    questMap = _containerQuestMap;
                }
                else
                {
                    _containerQuestMap = null;
                    _containerQuestSource = null;
                    _containerQuestRev = -1;
                }
            }

            Dictionary<string, CustomItemStore.CustomItem> customMap = BuildCustomContainerMap();
            bool hasQuest = questMap != null && questMap.Count > 0;
            bool hasCustom = customMap.Count > 0;
            if (!hasQuest && !hasCustom)
            {
                return;
            }

            if (_containerScanner == null)
            {
                _containerScanner = new ContainerLootScanner();
            }

            float now = Time.unscaledTime;
            float limit = Policy.MaxDistance;
            _containerScanner.Tick(mePos, now, limit);

            Color sideColor = ItemPageConfig.CategoryColor("SideRequiredItem",
                ItemPageConfig.DefaultCategoryColorValue("SideRequiredItem"));
            List<ContainerLootScanner.Entry> entries = _containerScanner.Entries;
            int matched = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                ContainerLootScanner.Entry scan = entries[i];
                if (scan == null || scan.Templates.Count == 0)
                {
                    continue;
                }

                Transform anchor = scan.Transform;
                if (anchor == null)
                {
                    continue;
                }

                Vector3 pos;
                try
                {
                    pos = anchor.position;
                }
                catch
                {
                    continue;
                }

                float distance;
                try
                {
                    distance = Vector3.Distance(mePos, pos);
                }
                catch
                {
                    continue;
                }

                if (distance > limit)
                {
                    continue;
                }

                // 支线任务命中：合并所有"启用且开了容器标记"的任务名，并收集命中的物品名
                string questNames = null;
                List<string> itemNames = null;
                if (hasQuest)
                {
                    foreach (string templateId in scan.Templates)
                    {
                        ContainerQuestOwner owner;
                        if (string.IsNullOrEmpty(templateId) || !questMap.TryGetValue(templateId, out owner)
                            || owner == null)
                        {
                            continue;
                        }

                        AppendRequiredOwnerName(ref questNames, owner.Name, false);
                        string itemName = ItemQueryCatalog.GetDisplayName(templateId);
                        if (string.IsNullOrEmpty(itemName))
                        {
                            itemName = templateId;
                        }

                        if (itemNames == null)
                        {
                            itemNames = new List<string>(4);
                        }

                        if (!itemNames.Contains(itemName))
                        {
                            itemNames.Add(itemName);
                        }
                    }
                }

                bool questMatched = !string.IsNullOrEmpty(questNames);

                CustomItemStore.CustomItem custom = null;
                if (!questMatched && hasCustom)
                {
                    foreach (string templateId in scan.Templates)
                    {
                        if (string.IsNullOrEmpty(templateId))
                        {
                            continue;
                        }

                        if (customMap.TryGetValue(templateId, out custom) && custom != null)
                        {
                            break;
                        }

                        custom = null;
                    }
                }

                if (!questMatched && custom == null)
                {
                    continue;
                }

                string title;
                string subtitle;
                Color color;
                if (questMatched)
                {
                    title = questNames;
                    subtitle = itemNames != null ? string.Join(" / ", itemNames.ToArray()) : null;
                    color = sideColor;
                }
                else
                {
                    title = string.IsNullOrEmpty(custom.Name) ? custom.Id : custom.Name;
                    subtitle = null;
                    Color parsed;
                    color = EnemyPageConfig.TryParseHex(custom.Color, out parsed) ? parsed : Settings.QuestItemColor;
                }

                string id = "box:" + scan.Key;
                TargetInfo entry;
                if (!_cache.TryGetValue(id, out entry))
                {
                    entry = new TargetInfo { Id = id };
                    _cache[id] = entry;
                }

                bool nameChanged = !string.Equals(entry.Name, title, StringComparison.Ordinal);
                bool infoChanged = !string.Equals(entry.Info, subtitle, StringComparison.Ordinal);
                entry.Player = null;
                entry.Anchor = anchor;
                entry.UseStaticPosition = false;
                entry.AnchorOffset = ContainerAnchorOffset;
                entry.TriangleOffset = ContainerTriangleOffset;
                entry.IsQuestItem = true;
                entry.IsContainer = true;
                entry.IsCorpse = false;
                entry.IsQuestLocation = false;
                entry.Location = LocationKind.None;
                entry.LocationAvailable = true;
                entry.Kind = FactionKind.Other;
                entry.Color = color;
                entry.FactionLabel = string.Empty;
                entry.Name = title;
                entry.Info = subtitle;
                entry.Teammate = false;

                if (nameChanged || infoChanged || string.IsNullOrEmpty(entry.Rich))
                {
                    BuildItemLabels(entry);
                }

                _targets.Add(entry);
                matched++;
            }

            if (_containerScanner.Indexed && (!_loggedContainerScan || matched != _lastContainerMatched))
            {
                _loggedContainerScan = true;
                _lastContainerMatched = matched;
                int scanned = 0;
                int nonEmpty = 0;
                for (int i = 0; i < entries.Count; i++)
                {
                    ContainerLootScanner.Entry e = entries[i];
                    if (e == null)
                    {
                        continue;
                    }

                    if (e.Scanned)
                    {
                        scanned++;
                    }

                    if (e.Templates.Count > 0)
                    {
                        nonEmpty++;
                    }
                }

                VisionHelperPlugin.Logger?.LogInfo(
                    $"{Tag} [容器标记] 命中 {matched} 个容器（已扫描 {scanned}/{entries.Count}，有物品 {nonEmpty}，上限 {limit:0}m）；" +
                    $"支线任务需求物品 {questMap?.Count ?? 0} 种 / 自定义物品 {customMap.Count} 种。");
            }
        }

        private static Dictionary<string, ContainerQuestOwner> BuildContainerQuestMap(
            Dictionary<string, QuestItemOwnerInfo> requiredMap)
        {
            var result = new Dictionary<string, ContainerQuestOwner>(StringComparer.OrdinalIgnoreCase);
            if (requiredMap == null)
            {
                return result;
            }

            foreach (KeyValuePair<string, QuestItemOwnerInfo> kv in requiredMap)
            {
                QuestItemOwnerInfo owner = kv.Value;
                if (owner == null || owner.Refs == null || owner.Refs.Count == 0)
                {
                    continue;
                }

                string combined = null;
                for (int i = 0; i < owner.Refs.Count; i++)
                {
                    QuestItemOwnerRef r = owner.Refs[i];
                    if (r == null || r.Story)
                    {
                        continue;
                    }

                    if (!RequiredQuestConfig.IsEnabled(r.QuestId) || !RequiredQuestConfig.IsContainerEnabled(r.QuestId))
                    {
                        continue;
                    }

                    AppendRequiredOwnerName(ref combined, r.Name, false);
                }

                if (string.IsNullOrEmpty(combined))
                {
                    continue;
                }

                result[kv.Key] = new ContainerQuestOwner { Name = combined };
            }

            return result;
        }

        private static Dictionary<string, CustomItemStore.CustomItem> BuildCustomContainerMap()
        {
            var result = new Dictionary<string, CustomItemStore.CustomItem>(StringComparer.OrdinalIgnoreCase);
            CustomItemStore store = CustomItemStore.Current;
            if (store == null || store.Items == null)
            {
                return result;
            }

            for (int i = 0; i < store.Items.Count; i++)
            {
                CustomItemStore.CustomItem custom = store.Items[i];
                if (custom == null || !custom.Visible || !custom.ContainerVisible
                    || string.IsNullOrEmpty(custom.Id))
                {
                    continue;
                }

                if (!result.ContainsKey(custom.Id))
                {
                    result[custom.Id] = custom;
                }
            }

            return result;
        }

        /// <summary>
        /// AllAlivePlayersList 只按"注册状态"维护：AI 死亡后仍可能留在列表里，
        /// 这里用生命值状态兜底，避免尸体继续被标记。
        /// </summary>
        private bool IsPlayerDead(Player player)
        {
            try
            {
                var health = player.HealthController;
                if (health != null && !health.IsAlive)
                {
                    if (!_loggedDeadSkip)
                    {
                        _loggedDeadSkip = true;
                        VisionHelperPlugin.Logger?.LogInfo("[标记] 已跳过死亡玩家（AllAlivePlayersList 未及时移除）");
                    }

                    return true;
                }
            }
            catch
            {
                // 读取失败按存活处理，避免误伤
            }

            return false;
        }

        private void RefreshEnemies(GameWorld world, Player me, Vector3 mePos)
        {
            string myId = SafeProfileId(me);

            string myGroup = string.Empty;
            try
            {
                var myProfile = me.Profile;
                myGroup = myProfile != null ? EnemyClassifier.GroupOf(myProfile.Info) : string.Empty;
            }
            catch
            {
                myGroup = string.Empty;
            }

            Il2CppSystem.Collections.Generic.List<Player> players;
            try
            {
                players = world.AllAlivePlayersList;
            }
            catch
            {
                players = null;
            }

            int count = players == null ? 0 : players.Count;

            for (int i = 0; i < count; i++)
            {
                Player player;
                try
                {
                    player = players[i];
                }
                catch
                {
                    continue;
                }

                if (player == null || player == me)
                {
                    continue;
                }

                // AllAlivePlayersList 只按"注册"维护：AI 死亡不一定会立刻注销，
                // 用生命值状态兜底，避免尸体继续被标记
                if (IsPlayerDead(player))
                {
                    continue;
                }

                string id = SafeProfileId(player);
                if (id.Length == 0)
                {
                    try
                    {
                        id = "obj:" + player.GetInstanceID();
                    }
                    catch
                    {
                        continue;
                    }
                }

                if (myId.Length > 0 && string.Equals(id, myId, StringComparison.Ordinal))
                {
                    continue;
                }

                Transform head = null;
                try
                {
                    PlayerBones bones = player.PlayerBones;
                    if (bones != null)
                    {
                        BifacialTransform headBone = bones.Head;
                        if (headBone != null)
                        {
                            head = headBone.Original;
                        }
                    }
                }
                catch
                {
                    head = null;
                }

                if (head == null)
                {
                    continue;
                }

                ProfileInfo info = null;
                try
                {
                    Profile profile = player.Profile;
                    if (profile != null)
                    {
                        info = profile.Info;
                    }
                }
                catch
                {
                    info = null;
                }

                string role = EnemyClassifier.RoleOf(info);
                if (role.Length > 0 && Policy.IgnoreRoles.Contains(role))
                {
                    continue;
                }

                bool teammate = EnemyClassifier.IsTeammate(info, myGroup);
                if (teammate && !Policy.ShowTeammates)
                {
                    continue;
                }

                float distance;
                try
                {
                    distance = Vector3.Distance(mePos, player.Transform.position);
                }
                catch
                {
                    continue;
                }

                if (distance < 0.3f || distance > Policy.MaxDistance)
                {
                    continue;
                }

                string label;
                FactionKind kind = EnemyClassifier.Classify(info, out label);

                // 预设里按阵营关闭显示 / 自定义颜色（BLACK DIV 单独成项）
                string factionKey = EnemyPageConfig.KeyFor(kind, label);
                if (!EnemyPageConfig.IsKeyVisible(factionKey))
                {
                    continue;
                }

                Color color = EnemyPageConfig.ColorForKey(factionKey, Settings.ColorOf(kind));
                string name = Sanitize(EnemyClassifier.NameOf(info));

                TargetInfo entry;
                if (!_cache.TryGetValue(id, out entry))
                {
                    entry = new TargetInfo { Id = id };
                    _cache[id] = entry;
                }

                entry.Player = player;
                entry.Anchor = head;
                entry.AnchorOffset = Vector3.zero;
                entry.TriangleOffset = EnemyTriangleOffset;
                entry.IsQuestItem = false;
                entry.Kind = kind;
                entry.Color = color;
                entry.FactionLabel = EnemyClassifier.DisplayLabel(label);
                entry.Name = name;
                entry.Teammate = teammate;

                BuildEnemyLabels(entry, teammate);
                _targets.Add(entry);
            }
        }

        /// <summary>
        /// 目标尸体：遍历世界中出现过的玩家（GameWorld.AllPlayersEverExisted），
        /// 取其 Corpse 并按阵营/角色（与存活敌人相同的分类）归类；
        /// 受"显示目标尸体"总开关与各阵营的显示 / 遮挡开关独立控制，
        /// 固定使用灰色骷髅标记。
        /// </summary>
        private void RefreshCorpses(GameWorld world, EFT.Player me, Vector3 mePos)
        {
            EnemyPageConfig config = EnemyPageConfig.Current;
            if (config == null || !config.ShowCorpses)
            {
                return;
            }

            string myGroup = string.Empty;
            try
            {
                Profile myProfile = me.Profile;
                myGroup = myProfile != null ? EnemyClassifier.GroupOf(myProfile.Info) : string.Empty;
            }
            catch
            {
                myGroup = string.Empty;
            }

            Il2CppSystem.Collections.Generic.IEnumerable<Player> allPlayers = null;
            try
            {
                allPlayers = world.AllPlayersEverExisted;
            }
            catch
            {
                allPlayers = null;
            }

            if (allPlayers == null)
            {
                return;
            }

            var enumerator = allPlayers.GetEnumerator();
            try
            {
                while (enumerator != null && enumerator.MoveNext())
                {
                    Player player = enumerator.Current;
                    if (player == null || player == me)
                    {
                        continue;
                    }

                    Corpse corpse = null;
                    try
                    {
                        corpse = player.Corpse;
                    }
                    catch
                    {
                        corpse = null;
                    }

                    if (corpse == null)
                    {
                        continue;
                    }

                    bool active = true;
                    try
                    {
                        var go = corpse.gameObject;
                        active = go != null && go.activeSelf;
                    }
                    catch
                    {
                        active = false;
                    }

                    if (!active)
                    {
                        continue;
                    }

                    Transform anchor = null;
                    try
                    {
                        anchor = corpse.TrackableTransform;
                    }
                    catch
                    {
                        anchor = null;
                    }

                    if (anchor == null)
                    {
                        try
                        {
                            anchor = corpse.transform;
                        }
                        catch
                        {
                            anchor = null;
                        }
                    }

                    if (anchor == null)
                    {
                        continue;
                    }

                    ProfileInfo info = null;
                    try
                    {
                        Profile profile = player.Profile;
                        info = profile != null ? profile.Info : null;
                    }
                    catch
                    {
                        info = null;
                    }

                    string role = EnemyClassifier.RoleOf(info);
                    if (role.Length > 0 && Policy.IgnoreRoles.Contains(role))
                    {
                        continue;
                    }

                    bool teammate = EnemyClassifier.IsTeammate(info, myGroup);
                    if (teammate && !Policy.ShowTeammates)
                    {
                        continue;
                    }

                    string label;
                    FactionKind kind;
                    if (info != null)
                    {
                        kind = EnemyClassifier.Classify(info, out label);
                    }
                    else
                    {
                        // 拿不到 Profile 时退回尸体自身的 EPlayerSide
                        kind = FactionKind.Scav;
                        label = "SCAV";
                        try
                        {
                            EPlayerSide side = corpse.Side;
                            if (side == EPlayerSide.Usec)
                            {
                                kind = FactionKind.Usec;
                                label = "USEC";
                            }
                            else if (side == EPlayerSide.Bear)
                            {
                                kind = FactionKind.Bear;
                                label = "BEAR";
                            }
                        }
                        catch
                        {
                            // 保持默认 SCAV
                        }
                    }

                    string factionKey = EnemyPageConfig.KeyFor(kind, label);
                    if (!EnemyPageConfig.IsCorpseVisible(factionKey))
                    {
                        continue;
                    }

                    Vector3 corpsePos;
                    try
                    {
                        corpsePos = anchor.position;
                    }
                    catch
                    {
                        continue;
                    }

                    float distance;
                    try
                    {
                        distance = Vector3.Distance(mePos, corpsePos + CorpseAnchorOffset);
                    }
                    catch
                    {
                        continue;
                    }

                    if (distance > Policy.MaxDistance)
                    {
                        continue;
                    }

                    string corpseId = SafeProfileId(player);
                    if (corpseId.Length == 0)
                    {
                        try
                        {
                            corpseId = "obj:" + corpse.GetInstanceID().ToString(
                                System.Globalization.CultureInfo.InvariantCulture);
                        }
                        catch
                        {
                            continue;
                        }
                    }

                    string id = "corpse:" + corpseId;
                    TargetInfo entry;
                    if (!_cache.TryGetValue(id, out entry))
                    {
                        entry = new TargetInfo { Id = id };
                        _cache[id] = entry;
                    }

                    entry.Player = player;
                    entry.Anchor = anchor;
                    entry.AnchorOffset = CorpseAnchorOffset;
                    entry.TriangleOffset = EnemyTriangleOffset;
                    entry.UseStaticPosition = false;
                    entry.IsQuestItem = false;
                    entry.IsQuestLocation = false;
                    entry.IsCorpse = true;
                    // 尸体标记始终参与遮挡剔除（遮挡开关已去掉）
                    entry.CorpseIgnoreOcclusion = false;
                    entry.Kind = kind;
                    entry.Color = CorpseMarkerColor;
                    entry.FactionLabel = EnemyClassifier.DisplayLabel(label);
                    entry.Name = Sanitize(EnemyClassifier.NameOf(info));
                    entry.Teammate = teammate;

                    BuildEnemyLabels(entry, teammate);
                    _targets.Add(entry);
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogDebug($"{Tag} 扫描目标尸体异常：" + ex.Message);
            }
            finally
            {
                try
                {
                    enumerator?.Dispose();
                }
                catch
                {
                    // 忽略
                }
            }
        }

        /// <summary>当全局都关闭遮挡、但仍有可见阵营的尸体标记时，仍需要运行视线判定。</summary>
        private static bool AnyCorpseRequiresLineOfSight()
        {
            EnemyPageConfig config = EnemyPageConfig.Current;
            if (config == null || !config.ShowCorpses)
            {
                return false;
            }

            string[] keys = EnemyPageConfig.PresetFactionKeys;
            for (int i = 0; i < keys.Length; i++)
            {
                EnemyPageConfig.FactionPreset preset = config.GetFaction(keys[i]);
                if (preset != null && preset.CorpseVisible)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 任务物品：直接读游戏自己的 <c>GameWorld.QuestItemsList</c>，
        /// 这是本局地图上被视为"任务物品"的战利品集合，不需要自己解析任务条件。
        /// </summary>
        private void RefreshQuestItems(GameWorld world, EFT.Player me, Vector3 mePos)
        {
            bool storyVisible = ItemPageConfig.CategoryVisible("StoryQuestItem");
            bool sideVisible = ItemPageConfig.CategoryVisible("SideQuestItem");
            bool storyRequiredVisible = ItemPageConfig.CategoryVisible("StoryRequiredItem");
            bool sideRequiredVisible = ItemPageConfig.CategoryVisible("SideRequiredItem");
            bool requiredVisible = storyRequiredVisible || sideRequiredVisible;
            if (!storyVisible && !sideVisible && !requiredVisible)
            {
                return;
            }

            Il2CppSystem.Collections.Generic.HashSet<LootItem> questItems = null;

            try
            {
                questItems = world.QuestItemsList;
            }
            catch
            {
                questItems = null;
            }

            // 进行中任务里物品条件（FindItem / HandoverItem / CompletableItem）→ 归属任务/章节
            Dictionary<string, QuestItemOwnerInfo> itemQuestMap = null;
            if (storyVisible || sideVisible)
            {
                try
                {
                    itemQuestMap = QuestLocationResolver.GetItemQuestMap(me, Time.unscaledTime);
                }
                catch
                {
                    itemQuestMap = null;
                }
            }

            // 任务需求物品：普通战利品，但被进行中任务要求上交 / 寻找（HandoverItem / FindItem）
            Dictionary<string, QuestItemOwnerInfo> requiredMap = null;
            if (requiredVisible)
            {
                try
                {
                    requiredMap = QuestLocationResolver.GetRequiredItemMap(me, Time.unscaledTime);
                }
                catch
                {
                    requiredMap = null;
                }
            }

            int seen = 0;
            var dedicatedIds = new System.Collections.Generic.HashSet<int>();

            if (questItems != null && (storyVisible || sideVisible))
            {
                try
                {
                    foreach (LootItem loot in questItems)
                    {
                        if (loot == null)
                        {
                            continue;
                        }

                        try
                        {
                            dedicatedIds.Add(loot.GetInstanceID());
                        }
                        catch
                        {
                            // 忽略
                        }

                        Transform anchor;
                        try
                        {
                            anchor = loot.transform;
                        }
                        catch
                        {
                            continue;
                        }

                        if (anchor == null)
                        {
                            continue;
                        }

                        string id = "quest:" + SafeLootId(loot);
                        if (id.Length <= 6)
                        {
                            continue;
                        }

                        Vector3 itemPos;
                        try
                        {
                            itemPos = anchor.position + ItemAnchorOffset;
                        }
                        catch
                        {
                            continue;
                        }

                        float distance;
                        try
                        {
                            distance = Vector3.Distance(mePos, itemPos);
                        }
                        catch
                        {
                            continue;
                        }

                        if (distance > Policy.MaxDistance)
                        {
                            continue;
                        }

                        string name = SafeItemName(loot);
                        seen++;

                        QuestItemOwnerInfo owner = null;
                        string lootTemplateId = SafeLootTemplateId(loot);
                        if (itemQuestMap != null && !string.IsNullOrEmpty(lootTemplateId))
                        {
                            itemQuestMap.TryGetValue(lootTemplateId, out owner);
                        }

                        if (owner == null && _unmatchedQuestItemTemplates.Add(lootTemplateId ?? "?")
                            && _unmatchedQuestItemTemplates.Count <= 6)
                        {
                            VisionHelperPlugin.Logger?.LogInfo(
                                $"{Tag} [任务物品] 未匹配归属：{name} template={lootTemplateId ?? "null"}");
                        }

                        bool storyItem = owner != null && owner.Story;
                        string categoryKey = storyItem ? "StoryQuestItem" : "SideQuestItem";
                        if (storyItem ? !storyVisible : !sideVisible)
                        {
                            continue;
                        }

                        // 主线物品：第一行章节名、第二行物品名；支线物品：第一行任务名、第二行物品名；
                        // 无法识别归属时退回仅显示物品名
                        string title = owner != null && !string.IsNullOrEmpty(owner.Name) ? owner.Name : name;
                        string subtitle = owner != null && !string.IsNullOrEmpty(owner.Name) ? name : null;

                        TargetInfo entry;
                        if (!_cache.TryGetValue(id, out entry))
                        {
                            entry = new TargetInfo { Id = id };
                            _cache[id] = entry;
                        }

                        bool nameChanged = !string.Equals(entry.Name, title, StringComparison.Ordinal);
                        bool infoChanged = !string.Equals(entry.Info, subtitle, StringComparison.Ordinal);
                        entry.Player = null;
                        entry.Anchor = anchor;
                        entry.AnchorOffset = ItemAnchorOffset;
                        entry.TriangleOffset = ItemTriangleOffset;
                        entry.IsQuestItem = true;
                        entry.Kind = FactionKind.Other;
                        entry.Color = ItemPageConfig.CategoryColor(categoryKey,
                            ItemPageConfig.DefaultCategoryColorValue(categoryKey));
                        entry.FactionLabel = string.Empty;
                        entry.Name = title;
                        entry.Info = subtitle;
                        entry.Teammate = false;

                        if (nameChanged || infoChanged || string.IsNullOrEmpty(entry.Rich))
                        {
                            BuildItemLabels(entry);
                        }

                        _targets.Add(entry);
                    }
                }
                catch (Exception ex)
                {
                    if (!_loggedQuestScan)
                    {
                        _loggedQuestScan = true;
                        VisionHelperPlugin.Logger?.LogWarning(
                            $"{Tag} 任务物品遍历异常（后续不再重复）：{ex.Message}");
                    }
                }
            }

            if (requiredVisible)
            {
                int requiredSeen = 0;
                int storyRequiredSeen = 0;
                int sideRequiredSeen = 0;
                try
                {
                    requiredSeen = RefreshRequiredQuestItems(world, mePos, requiredMap, dedicatedIds,
                        storyRequiredVisible, sideRequiredVisible, out storyRequiredSeen, out sideRequiredSeen);
                }
                catch (Exception ex)
                {
                    if (!_loggedRequiredScan)
                    {
                        _loggedRequiredScan = true;
                        VisionHelperPlugin.Logger?.LogWarning(
                            $"{Tag} 任务需求物品遍历异常（后续不再重复）：{ex.Message}");
                    }
                }

                if (!_loggedRequiredScan)
                {
                    _loggedRequiredScan = true;
                    VisionHelperPlugin.Logger?.LogInfo(
                        $"{Tag} 任务需求物品标记已启用：进行中任务需求模板 {requiredMap?.Count ?? 0} 个，" +
                        $"本次扫描范围内 {requiredSeen} 个（主线剧情 {storyRequiredSeen} / 任务 {sideRequiredSeen}，" +
                        $"上限 {Policy.MaxDistance:0}m）。");
                }
            }

            if (!_loggedQuestScan && (storyVisible || sideVisible))
            {
                _loggedQuestScan = true;
                VisionHelperPlugin.Logger?.LogInfo(
                    $"{Tag} 任务物品标记已启用，本次扫描范围内 {seen} 个（上限 {Policy.MaxDistance:0}m）。");
            }
        }

        /// <summary>
        /// 任务需求物品：遍历场景中现存的普通战利品（world.LootItems），
        /// 命中"进行中任务尚未完成的上交 / 寻找条件"的模板，且不是专有任务物品（QuestItem）。
        /// 按归属区分「主线剧情需求物品」（Story=true，章节名）与「任务需求物品」（任务名），
        /// 两类各自独立开关与配色；样式与专有任务物品一致：第一行归属任务/章节名，第二行物品名。
        /// </summary>
        private int RefreshRequiredQuestItems(GameWorld world, Vector3 mePos,
            Dictionary<string, QuestItemOwnerInfo> requiredMap,
            System.Collections.Generic.HashSet<int> dedicatedIds,
            bool storyVisible, bool sideVisible,
            out int storyMatched, out int sideMatched)
        {
            storyMatched = 0;
            sideMatched = 0;

            if ((!storyVisible && !sideVisible) || requiredMap == null || requiredMap.Count == 0)
            {
                return 0;
            }

            // 按「任务管理」里各支线任务的启用状态过滤归属（主线剧情归属始终参与）
            int flags = (storyVisible ? 1 : 0) | (sideVisible ? 2 : 0);
            int configRev = RequiredQuestConfig.Revision;
            if (!ReferenceEquals(_requiredEffectiveSource, requiredMap) || _requiredEffectiveRev != configRev
                || _requiredEffectiveFlags != flags)
            {
                _requiredEffective = BuildEffectiveRequiredMap(requiredMap, storyVisible, sideVisible);
                _requiredEffectiveSource = requiredMap;
                _requiredEffectiveRev = configRev;
                _requiredEffectiveFlags = flags;
            }

            Dictionary<string, QuestItemOwnerInfo> effectiveMap = _requiredEffective;
            if (effectiveMap == null || effectiveMap.Count == 0)
            {
                return 0;
            }

            var lootItems = world.LootItems;
            if (lootItems == null)
            {
                return 0;
            }

            Color storyColor = ItemPageConfig.CategoryColor("StoryRequiredItem",
                ItemPageConfig.DefaultCategoryColorValue("StoryRequiredItem"));
            Color sideColor = ItemPageConfig.CategoryColor("SideRequiredItem",
                ItemPageConfig.DefaultCategoryColorValue("SideRequiredItem"));
            int lootCount = lootItems.Count;
            int matched = 0;

            for (int i = 0; i < lootCount; i++)
            {
                LootItem loot = lootItems.GetByIndex(i);
                if (loot == null || loot is Corpse)
                {
                    continue;
                }

                int instanceId = 0;
                try
                {
                    instanceId = loot.GetInstanceID();
                }
                catch
                {
                    instanceId = 0;
                }

                if (instanceId != 0 && dedicatedIds != null && dedicatedIds.Contains(instanceId))
                {
                    continue;
                }

                string templateId = SafeLootTemplateId(loot);
                if (string.IsNullOrEmpty(templateId))
                {
                    continue;
                }

                QuestItemOwnerInfo owner;
                if (!effectiveMap.TryGetValue(templateId, out owner) || owner == null)
                {
                    continue;
                }

                // 类别开关与「任务管理」的支线任务禁用已在 BuildEffectiveRequiredMap 中过滤
                bool story = owner.Story;

                // 专有任务物品仍由任务物品标记处理，避免重复标记
                if (IsDedicatedQuestLoot(loot))
                {
                    continue;
                }

                Transform anchor;
                try
                {
                    anchor = loot.transform;
                }
                catch
                {
                    continue;
                }

                if (anchor == null)
                {
                    continue;
                }

                Vector3 itemPos;
                try
                {
                    itemPos = anchor.position + ItemAnchorOffset;
                }
                catch
                {
                    continue;
                }

                float distance;
                try
                {
                    distance = Vector3.Distance(mePos, itemPos);
                }
                catch
                {
                    continue;
                }

                if (distance > Policy.MaxDistance)
                {
                    continue;
                }

                string lootKey = SafeLootId(loot);
                if (string.IsNullOrEmpty(lootKey))
                {
                    continue;
                }

                string itemName = SafeItemName(loot);
                string title = !string.IsNullOrEmpty(owner.Name) ? owner.Name : itemName;
                string subtitle = !string.IsNullOrEmpty(owner.Name) ? itemName : null;
                string id = "need:" + lootKey;

                TargetInfo entry;
                if (!_cache.TryGetValue(id, out entry))
                {
                    entry = new TargetInfo { Id = id };
                    _cache[id] = entry;
                }

                bool nameChanged = !string.Equals(entry.Name, title, StringComparison.Ordinal);
                bool infoChanged = !string.Equals(entry.Info, subtitle, StringComparison.Ordinal);
                entry.Player = null;
                entry.Anchor = anchor;
                entry.AnchorOffset = ItemAnchorOffset;
                entry.TriangleOffset = ItemTriangleOffset;
                entry.IsQuestItem = true;
                entry.Kind = FactionKind.Other;
                entry.Color = story ? storyColor : sideColor;
                entry.FactionLabel = string.Empty;
                entry.Name = title;
                entry.Info = subtitle;
                entry.Teammate = false;

                if (nameChanged || infoChanged || string.IsNullOrEmpty(entry.Rich))
                {
                    BuildItemLabels(entry);
                }

                _targets.Add(entry);
                matched++;
                if (story)
                {
                    storyMatched++;
                }
                else
                {
                    sideMatched++;
                }
            }

            return matched;
        }

        /// <summary>
        /// 按「任务管理」里各支线任务的启用状态，把原始需求映射过滤成实际要显示的归属：
        ///   · 主线剧情归属始终参与（不受任务管理影响）；
        ///   · 支线任务归属仅在启用时参与；
        ///   · 同一物品被多个任务要求时，用剩余启用任务的名称重新合并显示名；全部被禁用则整条隐藏；
        ///   · 只要仍有主线剧情要求，颜色类别仍按主线剧情。
        /// </summary>
        private static Dictionary<string, QuestItemOwnerInfo> BuildEffectiveRequiredMap(
            Dictionary<string, QuestItemOwnerInfo> requiredMap, bool storyVisible, bool sideVisible)
        {
            var result = new Dictionary<string, QuestItemOwnerInfo>(StringComparer.OrdinalIgnoreCase);
            if (requiredMap == null)
            {
                return result;
            }

            foreach (KeyValuePair<string, QuestItemOwnerInfo> kv in requiredMap)
            {
                QuestItemOwnerInfo owner = kv.Value;
                if (owner == null)
                {
                    continue;
                }

                bool story;
                string name;

                if (owner.Refs == null || owner.Refs.Count == 0)
                {
                    // 没有逐任务信息（旧数据兜底）：保持原有行为
                    story = owner.Story;
                    name = owner.Name;
                }
                else
                {
                    bool anyStory = false;
                    bool anySide = false;
                    string combined = null;
                    for (int i = 0; i < owner.Refs.Count; i++)
                    {
                        QuestItemOwnerRef r = owner.Refs[i];
                        if (r == null)
                        {
                            continue;
                        }

                        bool enabled = r.Story || RequiredQuestConfig.IsEnabled(r.QuestId);
                        if (!enabled)
                        {
                            continue;
                        }

                        if (r.Story)
                        {
                            anyStory = true;
                        }
                        else
                        {
                            anySide = true;
                        }

                        AppendRequiredOwnerName(ref combined, r.Name, r.Story);
                    }

                    if (!anyStory && !anySide)
                    {
                        continue;
                    }

                    story = anyStory;
                    name = combined;
                    if (string.IsNullOrEmpty(name) || IsGenericOwnerName(name))
                    {
                        name = story ? "主线剧情" : "支线任务";
                    }
                }

                if (story ? !storyVisible : !sideVisible)
                {
                    continue;
                }

                result[kv.Key] = new QuestItemOwnerInfo { Name = name, Story = story };
            }

            return result;
        }

        private static void AppendRequiredOwnerName(ref string combined, string name, bool story)
        {
            if (string.IsNullOrEmpty(name))
            {
                name = story ? "主线剧情" : "支线任务";
            }

            if (IsGenericOwnerName(name))
            {
                if (string.IsNullOrEmpty(combined))
                {
                    combined = name;
                }

                return;
            }

            if (string.IsNullOrEmpty(combined) || IsGenericOwnerName(combined))
            {
                combined = name;
                return;
            }

            string[] parts = combined.Split(new[] { " / " }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.Equals(parts[i], name, StringComparison.Ordinal))
                {
                    return;
                }
            }

            combined = combined + " / " + name;
        }

        private static bool IsGenericOwnerName(string name)
        {
            return string.Equals(name, "主线剧情", StringComparison.Ordinal)
                   || string.Equals(name, "支线任务", StringComparison.Ordinal);
        }

        private static bool IsDedicatedQuestLoot(LootItem loot)
        {
            try
            {
                var item = loot.Item;
                if (item != null && item.Template != null && item.Template.QuestItem)
                {
                    return true;
                }
            }
            catch
            {
                // 读取失败按普通物品处理
            }

            return false;
        }

        private static string SafeLootTemplateId(LootItem loot)
        {
            try
            {
                if (!string.IsNullOrEmpty(loot.TemplateId))
                {
                    return loot.TemplateId;
                }
            }
            catch
            {
                // 忽略
            }

            try
            {
                var item = loot.Item;
                if (item != null)
                {
                    return item.TemplateId.ToString();
                }
            }
            catch
            {
                // 忽略
            }

            return null;
        }

        private static string SafeLootId(LootItem loot)
        {
            try
            {
                if (!string.IsNullOrEmpty(loot.ItemId))
                {
                    return loot.ItemId;
                }
            }
            catch
            {
                // 忽略
            }

            try
            {
                if (!string.IsNullOrEmpty(loot.StaticId))
                {
                    return loot.StaticId;
                }
            }
            catch
            {
                // 忽略
            }

            try
            {
                return loot.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string SafeItemName(LootItem loot)
        {
            try
            {
                var item = loot.Item;
                if (item != null)
                {
                    string name = EFT.LocalizationExtensions.LocalizedShortName(item);
                    if (!string.IsNullOrEmpty(name))
                    {
                        return Sanitize(name);
                    }
                }
            }
            catch
            {
                // 退回 loot.Name
            }

            try
            {
                string fallback = loot.Name;
                if (!string.IsNullOrEmpty(fallback))
                {
                    return Sanitize(fallback);
                }
            }
            catch
            {
                // 忽略
            }

            return "任务物品";
        }

        private static string Sanitize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            // Unity 富文本没有转义语法，尖括号会破坏 <color> 标签，直接剔除
            if (text.IndexOf('<') >= 0 || text.IndexOf('>') >= 0)
            {
                return text.Replace("<", string.Empty).Replace(">", string.Empty);
            }

            return text;
        }

        internal static void BuildEnemyLabels(TargetInfo target, bool teammate)
        {
            bool showFaction = Settings.ShowFaction != null && Settings.ShowFaction.Value;
            bool showName = Settings.ShowName != null && Settings.ShowName.Value;

            var rich = new StringBuilder(96);
            var plain = new StringBuilder(48);

            if (teammate)
            {
                rich.Append("<color=").Append(Textures.ToHex(Settings.TeammateColor)).Append(">[队友] </color>");
                plain.Append("[队友] ");
            }

            if (showFaction)
            {
                rich.Append("<color=").Append(Textures.ToHex(target.Color)).Append('>')
                    .Append(target.FactionLabel).Append("</color>");
                plain.Append(target.FactionLabel);
            }

            if (showName && !string.IsNullOrEmpty(target.Name))
            {
                if (plain.Length > 0)
                {
                    rich.Append(' ');
                    plain.Append(' ');
                }

                rich.Append("<color=").Append(Textures.ToHex(Settings.NameColor)).Append('>')
                    .Append(target.Name).Append("</color>");
                plain.Append(target.Name);
            }

            target.ClearSegments();
            if (teammate)
            {
                target.AddSegment("[队友]", Settings.TeammateColor);
            }

            if (showFaction)
            {
                target.AddSegment(target.FactionLabel, target.Color);
            }

            if (showName && !string.IsNullOrEmpty(target.Name))
            {
                target.AddSegment(target.Name, Settings.NameColor);
            }

            target.SetLabels(rich.ToString(), plain.ToString());
        }

        internal static void BuildItemLabels(TargetInfo target)
        {
            string name = string.IsNullOrEmpty(target.Name) ? "任务物品" : target.Name;

            // 任务物品没有阵营，只有名字（颜色取物品类别配色）
            Color color = target.Color;
            string rich = "<color=" + Textures.ToHex(color) + ">" + name + "</color>";
            target.ClearSegments();
            target.AddSegment(name, color);
            target.SetLabels(rich, name);
        }

        private static void BuildLocationLabels(TargetInfo target)
        {
            string name = string.IsNullOrEmpty(target.Name)
                ? (target.Location == LocationKind.Extract ? "撤离点"
                    : target.Location == LocationKind.Transit ? "转移点"
                    : target.Location == LocationKind.Waypoint ? "路径点" : "任务地点")
                : target.Name;

            Color color = target.Color;
            string rich = "<color=" + Textures.ToHex(color) + ">" + name + "</color>";
            target.ClearSegments();
            target.AddSegment(name, color);
            target.SetLabels(rich, name);
        }

        private static string SafeProfileId(Player player)
        {
            try
            {
                string id = player.ProfileId;
                return id ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        // ------------------------------------------------------------------ 视线

        private void RefreshVisibility(GameWorld world, Camera cam)
        {
            if (_targets.Count == 0)
            {
                return;
            }

            Vector3 camPos;
            try
            {
                camPos = cam.transform.position;
            }
            catch
            {
                return;
            }

            int confirm = Settings.ConfirmReads != null ? Settings.ConfirmReads.Value : 2;
            confirm = Mathf.Clamp(confirm, 1, 10);

            for (int i = 0; i < _targets.Count; i++)
            {
                TargetInfo target = _targets[i];

                // 分类别判断：敌人 / 任务物品 / 任务地点各有独立的"无条件显示"开关；
                // 尸体标记按所属阵营的"遮挡剔除"开关单独决定
                bool ignore = target.IsCorpse
                    ? target.CorpseIgnoreOcclusion
                    : target.IsQuestLocation
                        ? Policy.IgnoreQuestLocationOcclusion
                        : target.IsQuestItem ? Policy.IgnoreQuestOcclusion : Policy.IgnoreOcclusion;
                if (ignore)
                {
                    _visible[target.Id] = true;
                    _pending[target.Id] = 0;
                    _offscreen[target.Id] = false;
                    continue;
                }

                // 屏幕外的目标不参与遮挡判定（画不到，射线纯属浪费）
                Vector3 approx;
                try
                {
                    approx = target.UseStaticPosition
                        ? target.StaticPosition + target.AnchorOffset
                        : target.Anchor.position + target.AnchorOffset;
                }
                catch
                {
                    approx = camPos;
                }

                float px;
                float py;
                if (!CameraResolver.TryProject(cam, approx, out px, out py)
                    || px < -120f || px > Screen.width + 120f
                    || py < -120f || py > Screen.height + 120f)
                {
                    // 屏幕外只标记状态，不覆盖已有可见性：
                    // 之前强制设为 true 会在快速转头时让重新入屏的遮挡目标先显示一帧/数帧再消失
                    _offscreen[target.Id] = true;
                    _pending[target.Id] = 0;
                    continue;
                }

                bool wasOffscreen;
                _offscreen.TryGetValue(target.Id, out wasOffscreen);
                _offscreen[target.Id] = false;

                bool raw;
                try
                {
                    if (target.IsCorpse)
                    {
                        Vector3 point = target.Anchor.position + target.AnchorOffset;
                        raw = Occlusion.HasLineOfSight(camPos, point);
                    }
                    else if (target.IsContainer && target.Anchor != null)
                    {
                        Vector3 point = target.Anchor.position + target.AnchorOffset;
                        raw = Occlusion.HasLineOfSight(camPos, point, target.Anchor);
                    }
                    else if (target.IsQuestItem || target.IsQuestLocation)
                    {
                        Vector3 point = target.UseStaticPosition
                            ? target.StaticPosition + target.AnchorOffset
                            : target.Anchor.position + target.AnchorOffset;
                        raw = Occlusion.HasLineOfSight(camPos, point);
                    }
                    else
                    {
                        raw = Occlusion.HasLineOfSight(camPos, target.Player);
                    }
                }
                catch
                {
                    raw = true;
                }

                bool previous;
                if (wasOffscreen || !_visible.TryGetValue(target.Id, out previous))
                {
                    // 新出现或刚从屏幕外回到视野内的目标：直接采用本次判定结果，
                    // 不再走"翻转确认"的额外延迟，避免快速转头时短暂显示遮挡目标
                    _visible[target.Id] = raw;
                    _pending[target.Id] = 0;
                    continue;
                }

                if (raw == previous)
                {
                    _pending[target.Id] = 0;
                    continue;
                }

                int streak;
                _pending.TryGetValue(target.Id, out streak);
                streak++;

                if (streak >= confirm)
                {
                    _visible[target.Id] = raw;
                    _pending[target.Id] = 0;
                }
                else
                {
                    _pending[target.Id] = streak;
                }
            }
        }

        // ------------------------------------------------------------------ 绘制

        private void OnGUI()
        {
            try
            {
                if (!Settings.Bound)
                {
                    return;
                }

                // OnGUI 每帧会被调用多次（Layout / Repaint / 事件），只在重绘阶段绘制
                if (Event.current == null || Event.current.type != EventType.Repaint)
                {
                    return;
                }

                if (!IsMarkerOn())
                {
                    return;
                }

                EnsureState();

                Textures.Ensure();
                if (Textures.NameStyle == null)
                {
                    return;
                }

                float guiStart = Time.realtimeSinceStartup;
                Matrix4x4 oldMatrix = GUI.matrix;
                Color oldColor = GUI.color;

                try
                {
                    GUI.matrix = Matrix4x4.identity;

                    // 刷新状态 HUD：只在战局内显示，且不受目标数量影响
                    GameWorld hudWorld = GameState.World();
                    if (hudWorld != null && GameState.IsRaidLike(hudWorld))
                    {
                        DrawRefreshHud();
                        DrawPainkillerHud(hudWorld);
                    }

                    if (_targets.Count == 0)
                    {
                        return;
                    }

                    Camera cam = CameraResolver.Resolve();
                    if (cam == null)
                    {
                        return;
                    }

                    GameWorld world = GameState.World();
                    if (world == null)
                    {
                        return;
                    }

                    Player me;
                    try
                    {
                        me = world.MainPlayer;
                    }
                    catch
                    {
                        me = null;
                    }

                    if (me == null)
                    {
                        return;
                    }

                    Vector3 mePos;
                    try
                    {
                        mePos = me.Transform.position;
                    }
                    catch
                    {
                        return;
                    }

                    DrawMarkers(cam, mePos);
                }
                finally
                {
                    GUI.color = oldColor;
                    GUI.matrix = oldMatrix;
                    _perfOnGuiMs += (Time.realtimeSinceStartup - guiStart) * 1000.0;
                }
            }
            catch (Exception ex)
            {
                LogErrorThrottled("OnGUI", ex);
            }
        }

        /// <summary>
        /// 刷新节拍：始终（持续显示）/ 周期（按周期重置显示并渐隐）/ 从不（仅热键刷新）。
        /// </summary>
        private void UpdateRefreshCycle()
        {
            EnemyPageConfig config = EnemyPageConfig.Current;
            if (config == null)
            {
                _refreshAlpha = 1f;
                return;
            }

            float now = Time.unscaledTime;
            float period = Mathf.Clamp(config.RefreshSeconds, 1f, 100f);
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);

            // 刚绑定完的 0.4s 内不响应热键，避免"设置时按下的那次键"被当成触发
            bool suppressHotkeys = Time.unscaledTime - EnemyPageConfig.LastBindAt < 0.4f;

            KeyCode enemyKey = EnemyPageConfig.ParseKey(config.EnemyHotkey);
            if (!suppressHotkeys && enemyKey != KeyCode.None && Settings.EnemyMarkersEnabled != null
                && Input.GetKeyDown(enemyKey))
            {
                Settings.EnemyMarkersEnabled.Value = !Settings.EnemyMarkersEnabled.Value;
            }

            _currentMode = mode;

            if (mode == "始终")
            {
                _lastRefreshMode = mode;
                _refreshAlpha = 1f;
                return;
            }

            if (!string.Equals(_lastRefreshMode, mode, StringComparison.Ordinal))
            {
                _lastRefreshMode = mode;
                _refreshAt = now;
                _refreshActivated = mode == "周期";
                _tickPending = mode == "周期";
            }

            KeyCode refreshKey = EnemyPageConfig.ParseKey(config.RefreshHotkey);

            if (!suppressHotkeys && refreshKey != KeyCode.None && Input.GetKeyDown(refreshKey))
            {
                _refreshAt = now;
                _refreshActivated = true;
                _tickPending = true;
                _enemyTickAt = now;
                _enemyManualAt = now;
                VisionHelperPlugin.Logger?.LogDebug("[标记] 强制刷新：" + refreshKey);
            }

            if (_refreshAt < 0f)
            {
                _refreshAt = now;
            }

            if (mode == "周期")
            {
                _refreshActivated = true;
                if (now - _refreshAt >= period)
                {
                    _refreshAt = now;
                    _tickPending = true;
                    _enemyTickAt = now;
                }
            }

            if (!_refreshActivated)
            {
                _refreshAlpha = 0f;
                return;
            }

            float fade = EnemyPageConfig.FadeSeconds(config);
            _refreshAlpha = fade > 0f ? Mathf.Clamp01(1f - (now - _refreshAt) / fade) : 1f;
        }

        /// <summary>在刷新节拍上冻结所有目标的世界坐标（周期/从不模式）。</summary>
        private void SnapshotFrozenTargets(bool onlyItems)
        {
            for (int i = 0; i < _targets.Count; i++)
            {
                TargetInfo target = _targets[i];

                if (onlyItems)
                {
                    if (!target.IsQuestItem)
                    {
                        continue;
                    }
                }
                else if (target.IsQuestItem || target.IsQuestLocation)
                {
                    continue;
                }

                if (target.UseStaticPosition)
                {
                    target.FrozenExact = target.StaticPosition + target.AnchorOffset;
                    target.HasFrozen = true;
                    target.FrozenVisible = true;
                    continue;
                }

                if (target.Anchor == null)
                {
                    target.HasFrozen = false;
                    continue;
                }

                try
                {
                    target.FrozenExact = target.Anchor.position + target.AnchorOffset;
                    target.HasFrozen = true;

                    bool visible;
                    target.FrozenVisible = !_visible.TryGetValue(target.Id, out visible) || visible;
                }
                catch
                {
                    target.HasFrozen = false;
                }
            }
        }

        /// <summary>物品标记的刷新节拍（与敌人页独立）。</summary>
        private void UpdateItemRefreshCycle()
        {
            ItemPageConfig config = ItemPageConfig.Current;
            if (config == null)
            {
                _itemRefreshAlpha = 1f;
                return;
            }

            float now = Time.unscaledTime;
            float period = Mathf.Clamp(config.RefreshSeconds, 1f, 100f);
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            _itemMode = mode;

            bool suppress = Time.unscaledTime - EnemyPageConfig.LastBindAt < 0.4f;

            KeyCode itemKey = EnemyPageConfig.ParseKey(config.ItemHotkey);
            if (!suppress && itemKey != KeyCode.None && Settings.QuestItemMarkers != null
                && Input.GetKeyDown(itemKey))
            {
                Settings.QuestItemMarkers.Value = !Settings.QuestItemMarkers.Value;
            }

            KeyCode refreshKey = EnemyPageConfig.ParseKey(config.RefreshHotkey);

            if (!suppress && refreshKey != KeyCode.None && Input.GetKeyDown(refreshKey))
            {
                _itemRefreshAt = now;
                _itemActivated = true;
                _itemTickPending = true;
                _itemTickAt = now;
                _itemManualAt = now;
                VisionHelperPlugin.Logger?.LogDebug("[标记] 物品强制刷新：" + refreshKey);
            }

            if (mode == "始终")
            {
                _itemLastMode = mode;
                _itemRefreshAlpha = 1f;
                return;
            }

            if (!string.Equals(_itemLastMode, mode, StringComparison.Ordinal))
            {
                _itemLastMode = mode;
                _itemRefreshAt = now;
                _itemActivated = mode == "周期";
                _itemTickPending = mode == "周期";
            }

            if (_itemRefreshAt < 0f)
            {
                _itemRefreshAt = now;
            }

            if (mode == "周期")
            {
                _itemActivated = true;
                if (now - _itemRefreshAt >= period)
                {
                    _itemRefreshAt = now;
                    _itemTickPending = true;
                    _itemTickAt = now;
                }
            }

            if (!_itemActivated)
            {
                _itemRefreshAlpha = 0f;
                return;
            }

            float fade = EnemyPageConfig.FadeSeconds(config.RefreshMode, config.Fade, config.RefreshSeconds);
            _itemRefreshAlpha = fade > 0f ? Mathf.Clamp01(1f - (now - _itemRefreshAt) / fade) : 1f;
        }

        /// <summary>地点标记的刷新节拍（策略 / 热键 / 周期 / 渐隐），与敌人、物品同一套语义。</summary>
        private void UpdateLocationRefreshCycle()
        {
            if (Settings.LocationMarkersEnabled == null || !Settings.LocationMarkersEnabled.Value)
            {
                _locRefreshAlpha = 1f;
                return;
            }

            PlacePageConfig config = PlacePageConfig.Current;
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            _locMode = mode;

            float now = Time.unscaledTime;
            float period = config.EffectivePeriod;

            KeyCode refreshKey = EnemyPageConfig.ParseKey(config.RefreshHotkey);
            if (refreshKey != KeyCode.None
                && Time.unscaledTime - EnemyPageConfig.LastBindAt > 0.4f
                && Input.GetKeyDown(refreshKey))
            {
                _locRefreshAt = now;
                _locActivated = true;
                _locTickAt = now;
                _locManualAt = now;
                VisionHelperPlugin.Logger?.LogDebug("[标记] 地点强制刷新：" + refreshKey);
            }

            if (mode == "始终")
            {
                _locLastMode = mode;
                _locRefreshAlpha = 1f;
                return;
            }

            if (!string.Equals(_locLastMode, mode, StringComparison.Ordinal))
            {
                _locLastMode = mode;
                _locRefreshAt = now;
                _locActivated = mode == "周期";
            }

            if (_locRefreshAt < 0f)
            {
                _locRefreshAt = now;
            }

            if (mode == "周期")
            {
                _locActivated = true;
                if (now - _locRefreshAt >= period)
                {
                    _locRefreshAt = now;
                    _locTickAt = now;
                }
            }

            if (!_locActivated)
            {
                _locRefreshAlpha = 0f;
                return;
            }

            float fade = EnemyPageConfig.FadeSeconds(config.RefreshMode, config.Fade, config.RefreshSeconds);
            _locRefreshAlpha = fade > 0f ? Mathf.Clamp01(1f - (now - _locRefreshAt) / fade) : 1f;
        }

        /// <summary>标签内容签名：颜色 / 名称 / 说明 / 阵营变化时才重建富文本。</summary>
        private static int LabelSignature(TargetInfo target)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + (target.Name ?? string.Empty).GetHashCode();
                h = h * 31 + (target.Info ?? string.Empty).GetHashCode();
                h = h * 31 + (target.FactionLabel ?? string.Empty).GetHashCode();
                h = h * 31 + target.Kind.GetHashCode();
                h = h * 31 + target.Location.GetHashCode();
                h = h * 31 + (target.Teammate ? 1 : 0);
                h = h * 31 + (target.LocationAvailable ? 1 : 0);
                h = h * 31 + target.Color.r.GetHashCode();
                h = h * 31 + target.Color.g.GetHashCode();
                h = h * 31 + target.Color.b.GetHashCode();
                return h;
            }
        }

        private void DrawMarkers(Camera cam, Vector3 mePos)
        {            float screenW = Screen.width;
            float screenH = Screen.height;

            float size = Mathf.Clamp(Settings.MarkerSize != null ? Settings.MarkerSize.Value : 18f, 6f, 48f);
            float baseOpacity = Mathf.Clamp01(Settings.Opacity != null ? Settings.Opacity.Value : 1f);
            float pointRadius = Mathf.Clamp(Settings.MarkerPointSize != null ? Settings.MarkerPointSize.Value : 6f, 2f, 48f);
            bool glyphStyle = IsGlyphStyle();
            bool showPoint = Settings.ShowMarkerPoint != null && Settings.ShowMarkerPoint.Value;

            // 周期/从不：位置只取刷新那一刻的快照，不随目标移动（敌人 / 物品各自独立）
            bool enemyFreeze = _currentMode != "始终";
            bool itemFreeze = _itemMode != "始终";

            if (_tickPending)
            {
                SnapshotFrozenTargets(false);
                _tickPending = false;
            }

            if (_itemTickPending)
            {
                SnapshotFrozenTargets(true);
                _itemTickPending = false;
            }

            int shown = 0;
            int shownEnemies = 0;
            int shownItems = 0;
            int shownLocations = 0;

            for (int i = 0; i < _targets.Count; i++)
            {
                TargetInfo target = _targets[i];

                bool freeze = target.IsQuestItem
                    ? itemFreeze
                    : (!target.IsQuestLocation && enemyFreeze);

                float refreshAlpha = target.IsQuestItem
                    ? _itemRefreshAlpha
                    : (target.IsQuestLocation ? _locRefreshAlpha : _refreshAlpha);

                if (refreshAlpha <= 0.001f)
                {
                    continue;
                }

                float opacity = baseOpacity * refreshAlpha;

                Vector3 exact;

                if (freeze)
                {
                    if (!target.HasFrozen)
                    {
                        continue;
                    }

                    exact = target.FrozenExact;
                }
                else if (target.UseStaticPosition)
                {
                    exact = target.StaticPosition + target.AnchorOffset;
                }
                else
                {
                    Transform anchor = target.Anchor;
                    if (anchor == null)
                    {
                        continue;
                    }

                    try
                    {
                        exact = anchor.position + target.AnchorOffset;
                    }
                    catch
                    {
                        continue;
                    }
                }

                bool requireLos = target.IsCorpse
                    ? !target.CorpseIgnoreOcclusion
                    : target.IsQuestLocation
                        ? Policy.RequireQuestLocationLineOfSight
                        : target.IsQuestItem ? Policy.RequireQuestLineOfSight : Policy.RequireLineOfSight;

                if (requireLos)
                {
                    if (freeze)
                    {
                        if (!target.FrozenVisible)
                        {
                            continue;
                        }
                    }
                    else
                    {
                        bool visible;
                        if (!_visible.TryGetValue(target.Id, out visible) || !visible)
                        {
                            continue;
                        }

                        // 上一轮还在屏幕外的目标：等待重新入屏后的视线判定结果，避免用旧状态闪现
                        bool offscreen;
                        if (_offscreen.TryGetValue(target.Id, out offscreen) && offscreen)
                        {
                            continue;
                        }
                    }
                }

                float distance;
                try
                {
                    distance = Vector3.Distance(mePos, exact);
                }
                catch
                {
                    distance = 0f;
                }

                // 具体标记点：敌人头部 / 物品位置
                if (showPoint)
                {
                    float px;
                    float py;
                    if (CameraResolver.TryProject(cam, exact, out px, out py)
                        && px >= -40f && px <= screenW + 40f && py >= -40f && py <= screenH + 40f)
                    {
                        DrawPoint(px, py, pointRadius, target.Color, opacity);
                    }
                }

                // 三角锚点：精确点再往上抬一点，尖端指向标记点
                Vector3 trianglePos = exact + new Vector3(0f, target.TriangleOffset, 0f);

                float sx;
                float sy;
                if (!CameraResolver.TryProject(cam, trianglePos, out sx, out sy))
                {
                    continue;
                }

                // 视口外留 60px 余量，避免刚出屏时标记在边缘"贴住"
                if (sx < -60f || sx > screenW + 60f || sy < -60f || sy > screenH + 60f)
                {
                    continue;
                }

                // 阵营/名称/配色可能随时被改，绘制前重建标签，保证即时生效
                int labelHash = LabelSignature(target);
                if (target.LabelHash != labelHash)
                {
                    target.LabelHash = labelHash;

                    if (target.Location != LocationKind.None)
                    {
                        BuildLocationLabels(target);
                    }
                    else if (!target.IsQuestItem)
                    {
                        BuildEnemyLabels(target, target.Teammate);
                    }
                }

                DrawOne(target, sx, sy, size, opacity, glyphStyle, distance);
                shown++;

                if (target.IsQuestLocation)
                {
                    shownLocations++;
                }
                else if (target.IsQuestItem)
                {
                    shownItems++;
                }
                else
                {
                    shownEnemies++;
                }
            }

            if (!_loggedFirstDraw && shown > 0)
            {
                _loggedFirstDraw = true;
                VisionHelperPlugin.Logger?.LogInfo(
                    $"{Tag} 首个标记已绘制：画布={screenW}x{screenH} 目标数={_targets.Count} " +
                    $"敌人={shownEnemies} 任务物品={shownItems} 策略={Policy.Source}");
            }

            if (Settings.DebugHud != null && Settings.DebugHud.Value)
            {
                DrawDebugHud(shown, shownEnemies, shownItems, shownLocations);
            }
        }

        /// <summary>小圆点：黑色描边 + 目标色本体。radius 为半径（像素）。</summary>
        private static void DrawPoint(float sx, float sy, float radius, Color color, float opacity)
        {
            if (Textures.Dot == null)
            {
                return;
            }

            float diameter = radius * 2f;
            float half = radius;

            Color old = GUI.color;

            GUI.color = new Color(0f, 0f, 0f, 0.7f * opacity);
            GUI.DrawTexture(new Rect(sx - half - 1.5f, sy - half - 1.5f, diameter + 3f, diameter + 3f), Textures.Dot);

            GUI.color = new Color(color.r, color.g, color.b, opacity);
            GUI.DrawTexture(new Rect(sx - half, sy - half, diameter, diameter), Textures.Dot);

            GUI.color = old;
        }

        private void DrawOne(
            TargetInfo target,
            float sx,
            float sy,
            float size,
            float opacity,
            bool glyphStyle,
            float distance)
        {
            MarkerPainter.DrawMarker(target, sx, sy, size, opacity, glyphStyle, distance);
        }
        private static void DrawLabel(
            Rect rect,
            string richText,
            string plainText,
            GUIStyle style,
            GUIStyle shadowStyle,
            Color color,
            float opacity)
        {
            // 每帧从配置取色：这样在 F1 面板里改颜色能立即生效，不必重建样式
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

        private bool IsGlyphStyle()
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

        // ------------------------------------------------------------------ 刷新跟踪 HUD

        /// <summary>手动刷新时图标/颜色的过渡时长。</summary>
        private const float HudManualFlash = 1.1f;

        /// <summary>自动刷新后倒计时由绿转白的时长。</summary>
        private const float HudTickFlash = 1.2f;

        private static readonly Color HudGreen = new Color(0.46f, 0.78f, 0.12f);
        private static readonly Color HudOrange = new Color(1f, 0.62f, 0.18f);
        private static readonly Color HudRed = new Color(1f, 0.32f, 0.32f);

        private static GUIStyle _trackStyle;
        private static GUIStyle _trackShadowStyle;

        // 止疼药生效中倒计时（辅助 HUD · 健康状态显示）
        private float _painkillerCheckAt;
        private bool _painkillerActive;
        private float _painkillerRemaining;

        private static void EnsureHudStyles()
        {
            if (_trackStyle != null)
            {
                return;
            }

            GUIStyle basis = GUI.skin != null ? GUI.skin.label : new GUIStyle();

            _trackStyle = new GUIStyle(basis)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                richText = false,
                clipping = TextClipping.Overflow
            };

            _trackShadowStyle = new GUIStyle(_trackStyle);

            if (Textures.UiFont != null)
            {
                _trackStyle.font = Textures.UiFont;
                _trackShadowStyle.font = Textures.UiFont;
            }
        }

        /// <summary>右下角刷新状态：敌人 / 物品 / 地点各一行；未开启"启用刷新跟踪"的那一侧整行隐藏（不显示图标和文字）。</summary>
        private void DrawRefreshHud()
        {
            bool enemyOn = Settings.EnemyMarkersEnabled != null && Settings.EnemyMarkersEnabled.Value;
            bool itemOn = Settings.QuestItemMarkers != null && Settings.QuestItemMarkers.Value;
            bool locationOn = Settings.LocationMarkersEnabled != null && Settings.LocationMarkersEnabled.Value;

            ItemPageConfig itemConfig = itemOn ? ItemPageConfig.Current : null;
            EnemyPageConfig enemyConfig = enemyOn ? EnemyPageConfig.Current : null;
            PlacePageConfig locConfig = locationOn ? PlacePageConfig.Current : null;

            bool showItem = itemConfig != null && itemConfig.TrackRefresh;
            bool showEnemy = enemyConfig != null && enemyConfig.TrackRefresh;
            bool showLocation = locConfig != null && locConfig.TrackRefresh;

            if (!showItem && !showEnemy && !showLocation)
            {
                return;
            }

            EnsureHudStyles();

            const float rowH = 30f;
            const float rowGap = 5f;

            float right = Screen.width - 28f;
            float bottom = Screen.height - 26f;

            int index = 0;

            if (showItem)
            {
                DrawHudRow(right, bottom - rowH * (index + 1) - rowGap * index, rowH, "box.png",
                    true, EnemyPageConfig.NormalizeMode(itemConfig.RefreshMode),
                    Mathf.Clamp(itemConfig.RefreshSeconds, 1f, 100f), _itemRefreshAt, _itemTickAt, _itemManualAt);
                index++;
            }

            if (showEnemy)
            {
                DrawHudRow(right, bottom - rowH * (index + 1) - rowGap * index, rowH, "person.png",
                    true, EnemyPageConfig.NormalizeMode(enemyConfig.RefreshMode),
                    Mathf.Clamp(enemyConfig.RefreshSeconds, 1f, 100f), _refreshAt, _enemyTickAt, _enemyManualAt);
                index++;
            }

            if (showLocation)
            {
                DrawHudRow(right, bottom - rowH * (index + 1) - rowGap * index, rowH, "flag.png",
                    true, EnemyPageConfig.NormalizeMode(locConfig.RefreshMode),
                    locConfig.EffectivePeriod, _locRefreshAt, _locTickAt, _locManualAt);
            }
        }

        // ------------------------------------------------------------------ 健康状态显示（止疼药生效中）

        /// <summary>
        /// 左上角"止疼药生效中"效果剩余倒计时：仅当玩家身上存在该活动效果/Buff 时显示；
        /// 剩余时间少于 30 秒时数字变红。可在"辅助HUD → 健康状态显示"中关闭。
        /// </summary>
        private void DrawPainkillerHud(GameWorld world)
        {
            AssistHudConfig config = AssistHudConfig.Current;
            if (Settings.HealthStatusHudEnabled == null || !Settings.HealthStatusHudEnabled.Value
                || !config.PainkillerEnabled)
            {
                _painkillerActive = false;
                _painkillerRemaining = 0f;
                return;
            }

            float now = Time.unscaledTime;
            if (now >= _painkillerCheckAt)
            {
                _painkillerCheckAt = now + 0.2f;
                RefreshPainkillerStatus(world);
            }

            if (!_painkillerActive)
            {
                return;
            }

            float remaining = Mathf.Max(0f, _painkillerRemaining);
            int seconds = Mathf.Max(0, Mathf.FloorToInt(remaining));
            bool warning = remaining < 30f;
            string secondsText = HealthHudRenderer.FormatSeconds(seconds);
            bool iconStyle = config.IsIconStyle;

            Vector2 position = config.ScreenPosition(Screen.width, Screen.height);
            Vector2 size = HealthHudRenderer.Measure(secondsText, iconStyle);
            position = AssistHudConfig.ClampPosition(position, size);

            HealthHudRenderer.Draw(position.x, position.y, secondsText, warning, iconStyle, 1f);
        }

        private void RefreshPainkillerStatus(GameWorld world)
        {
            _painkillerActive = false;
            _painkillerRemaining = 0f;

            try
            {
                Player me = world != null ? world.MainPlayer : null;
                if (me == null)
                {
                    return;
                }

                EFT.HealthSystem.ActiveHealthController controller = me.ActiveHealthController;
                if (controller == null)
                {
                    return;
                }

                float best = -1f;
                var effects = controller.GetAllActiveEffects();
                if (effects != null)
                {
                    var enumerator = effects.GetEnumerator();
                    while (enumerator != null && enumerator.MoveNext())
                    {
                        EFT.HealthSystem.IHealthEffect effect = enumerator.Current;
                        if (effect == null)
                        {
                            continue;
                        }

                        try
                        {
                            var variations = effect.DisplayableVariations;
                            if (variations == null)
                            {
                                continue;
                            }

                            for (int i = 0; i < variations.Length; i++)
                            {
                                EFT.HealthSystem.EffectDescription desc = variations[i];
                                if (desc == null)
                                {
                                    continue;
                                }

                                var buffs = desc.Buffs;
                                if (buffs == null)
                                {
                                    continue;
                                }

                                for (int j = 0; j < buffs.Count; j++)
                                {
                                    EFT.HealthSystem.SimpleBuffDescription buff = buffs[j];
                                    if (buff == null)
                                    {
                                        continue;
                                    }

                                    string name = null;
                                    string text = null;
                                    try { name = buff.NameDisplay; } catch { }
                                    try { text = buff.Text; } catch { }

                                    if (!ContainsPainkillerText(name) && !ContainsPainkillerText(text))
                                    {
                                        continue;
                                    }

                                    float remain = 0f;
                                    try { remain = buff.TimeLeft; } catch { }
                                    if (remain <= 0f)
                                    {
                                        try { remain = desc.TimeLeft; } catch { }
                                    }
                                    if (remain <= 0f)
                                    {
                                        try { remain = effect.TimeLeft; } catch { }
                                    }

                                    if (remain > best)
                                    {
                                        best = remain;
                                    }
                                }
                            }
                        }
                        catch
                        {
                            // 单个效果读取失败不影响其他效果
                        }
                    }
                }

                if (best > 0f)
                {
                    _painkillerActive = true;
                    _painkillerRemaining = best;
                }
            }
            catch
            {
                // 战局切换阶段忽略
            }
        }

        private static bool ContainsPainkillerText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            // 中文当前语言文本 / 键名 / 英文文本兜底
            return text.IndexOf("止疼药", StringComparison.Ordinal) >= 0
                   || text.IndexOf("止痛药", StringComparison.Ordinal) >= 0
                   || text.IndexOf("Painkiller", StringComparison.OrdinalIgnoreCase) >= 0
                   || text.IndexOf("On painkillers", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void DrawHudRow(float right, float top, float rowH, string moduleIcon, bool tracked,
            string mode, float period, float cycleAt, float tickAt, float manualAt)
        {
            Texture2D statusIcon;
            string statusText;
            Color color;
            ResolveHudStatus(tracked, mode, period, cycleAt, tickAt, manualAt,
                out statusIcon, out statusText, out color);

            float iconSize = rowH - 6f;
            float slot = 50f;
            float gap = 8f;

            float slotX = right - slot;
            float iconX = slotX - gap - iconSize;
            float iconY = top + (rowH - iconSize) * 0.5f;

            GUI.color = new Color(1f, 1f, 1f, tracked ? 0.95f : 0.55f);
            Texture2D module = UiTextures.FromResource(moduleIcon);
            if (module != null)
            {
                GUI.DrawTexture(new Rect(iconX, iconY, iconSize, iconSize), module);
            }

            GUI.color = color;

            if (statusIcon != null)
            {
                // 右对齐到状态列右边缘，保证两行图标在同一竖线上
                GUI.DrawTexture(new Rect(right - iconSize, iconY, iconSize, iconSize), statusIcon);
            }
            else if (!string.IsNullOrEmpty(statusText))
            {
                _trackShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
                GUI.Label(new Rect(slotX + 1f, top + 1f, slot, rowH), statusText, _trackShadowStyle);

                _trackStyle.normal.textColor = color;
                GUI.Label(new Rect(slotX, top, slot, rowH), statusText, _trackStyle);
            }

            GUI.color = Color.white;
        }

        private static void ResolveHudStatus(bool tracked, string mode, float period, float cycleAt,
            float tickAt, float manualAt, out Texture2D icon, out string text, out Color color)
        {
            float now = Time.unscaledTime;
            icon = null;
            text = null;

            if (!tracked)
            {
                // 不启用刷新跟踪时整行已在 DrawRefreshHud 隐藏，这里保持空状态兜底
                color = HudRed;
                return;
            }

            float manual = Mathf.Clamp01((now - manualAt) / HudManualFlash);

            if (mode == "始终")
            {
                icon = UiTextures.FromResource("refresh-manual.png");
                color = HudGreen;
                return;
            }

            if (mode == "从不")
            {
                icon = UiTextures.FromResource("refresh-blocked.png");
                color = HudOrange;

                if (manual < 1f)
                {
                    icon = UiTextures.FromResource("refresh-manual.png");
                    color = Color.Lerp(HudGreen, HudOrange, manual);
                }

                return;
            }

            // 周期：手动刷新期间显示刷新图标，之后回落到倒计时
            if (manual < 1f)
            {
                icon = UiTextures.FromResource("refresh-manual.png");
                color = Color.Lerp(HudGreen, Color.white, manual);
                return;
            }

            float remain = cycleAt < 0f ? period : Mathf.Clamp(period - (now - cycleAt), 0f, period);
            text = remain.ToString("0.0") + "s";
            color = Color.Lerp(HudGreen, Color.white, Mathf.Clamp01((now - tickAt) / HudTickFlash));
        }

        private void DrawDebugHud(int shown, int enemies, int items, int locations)
        {
            if (_hudStyle == null)
            {
                _hudStyle = new GUIStyle(GUI.skin != null ? GUI.skin.label : new GUIStyle())
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold
                };
                _hudStyle.normal.textColor = new Color(0.45f, 1f, 0.45f);
            }

            int hidden = 0;
            for (int i = 0; i < _targets.Count; i++)
            {
                bool vis;
                if (_visible.TryGetValue(_targets[i].Id, out vis) && !vis)
                {
                    hidden++;
                }
            }

            GUI.Label(
                new Rect(10f, 10f, 900f, 24f),
                $"{Tag} 候选={_targets.Count} 绘制={shown}（敌 {enemies} / 物 {items} / 地点 {locations}） 遮挡={hidden} " +
                $"上限={Policy.MaxDistance:0}m 无条件(敌)={Policy.IgnoreOcclusion} " +
                $"无条件(物)={Policy.IgnoreQuestOcclusion} 标记点={Settings.ShowMarkerPoint?.Value}",
                _hudStyle);
        }

        // ------------------------------------------------------------------ 日志

        private static void LogErrorThrottled(string where, Exception ex)
        {
            float now = Time.unscaledTime;
            if (now - _lastErrorAt < 5f)
            {
                return;
            }

            _lastErrorAt = now;
            VisionHelperPlugin.Logger?.LogError($"{Tag} {where} 异常（同类异常 5 秒内不再重复）：{ex}");
        }
    }
}
