using System;
using System.Collections.Generic;
using System.Text;

namespace CAS.VisionHelper.Client
{
    /// <summary>「任务管理」列表中的一行：一个进行中的支线任务。</summary>
    internal sealed class RequiredQuestEntry
    {
        internal string QuestId;
        internal string Name;
        internal int ItemCount;
    }

    /// <summary>
    /// 「任务管理」列表的数据源：读取当前进行中支线任务里存在未完成"上交 / 寻找"物品条件的任务。
    ///   · 任务控制器来源①：当前玩家（战局 / 藏身处）的 QuestController；
    ///   · 任务控制器来源②：主菜单 TarkovApplication._menuOperation.QuestController；
    ///   · 打开窗口时强制刷新，窗口打开期间每 1.5 秒复查一次；任务开始 / 完成导致列表变化时递增 Revision。
    /// </summary>
    internal static class RequiredQuestDirectory
    {
        private const float RefreshInterval = 1.5f;

        private static readonly List<RequiredQuestEntry> Entries = new List<RequiredQuestEntry>();
        private static float _nextRefreshAt;
        private static int _revision;
        private static bool _lastControllerOk;
        private static string _lastSignature = string.Empty;
        private static string _lastSource = string.Empty;

        internal static IReadOnlyList<RequiredQuestEntry> Current => Entries;
        internal static int Revision => _revision;
        internal static bool ControllerAvailable => _lastControllerOk;
        internal static string Source => _lastSource;

        internal static void Invalidate()
        {
            _nextRefreshAt = 0f;
        }

        internal static void Refresh(float now, bool force = false)
        {
            if (!force && now < _nextRefreshAt)
            {
                return;
            }

            _nextRefreshAt = now + RefreshInterval;

            EFT.Quests.QuestController controller = TryGetController(out string source);
            bool ok = controller != null;
            if (string.IsNullOrEmpty(source))
            {
                source = ok ? "未知" : "不可用";
            }

            if (ok != _lastControllerOk || !string.Equals(source, _lastSource, StringComparison.Ordinal))
            {
                _lastControllerOk = ok;
                _lastSource = source;
                VisionHelperPlugin.Logger?.LogInfo(ok
                    ? "[任务管理] 已连接任务数据源：" + source
                    : "[任务管理] 当前无法读取任务控制器（" + source + "），等待重试。");
            }

            List<RequiredQuestEntry> fresh = ok
                ? QuestLocationResolver.CollectSideRequiredQuests(controller)
                : new List<RequiredQuestEntry>();
            string signature = BuildSignature(fresh, ok);
            if (string.Equals(signature, _lastSignature, StringComparison.Ordinal))
            {
                return;
            }

            _lastSignature = signature;
            Entries.Clear();
            Entries.AddRange(fresh);
            _revision++;
        }

        private static string BuildSignature(List<RequiredQuestEntry> list, bool controllerOk)
        {
            var sb = new StringBuilder(64 + list.Count * 40);
            sb.Append(controllerOk ? '1' : '0');
            for (int i = 0; i < list.Count; i++)
            {
                RequiredQuestEntry e = list[i];
                sb.Append('|').Append(e.QuestId).Append(':').Append(e.ItemCount).Append(':').Append(e.Name);
            }

            return sb.ToString();
        }

        private static EFT.Quests.QuestController TryGetController(out string source)
        {
            source = null;

            // ① 当前有玩家对象（战局 / 藏身处）：直接使用玩家自己的任务控制器
            try
            {
                EFT.GameWorld world = GameState.World();
                EFT.Player me = world != null ? world.MainPlayer : null;
                if (me != null)
                {
                    EFT.Quests.QuestController qc = me.QuestController;
                    if (qc != null && qc.Quests != null)
                    {
                        source = "玩家";
                        return qc;
                    }
                }
            }
            catch
            {
                // 忽略，继续尝试主菜单来源
            }

            // ② 主菜单：TarkovApplication 的主菜单操作持有任务控制器
            try
            {
                EFT.TarkovApplication app = null;
                if (EFT.TarkovApplication.Exist(out app) && app != null)
                {
                    EFT.MainMenuShowOperation op = app._menuOperation;
                    if (op != null)
                    {
                        EFT.Quests.QuestController qc = op.QuestController;
                        if (qc != null && qc.Quests != null)
                        {
                            source = "主菜单";
                            return qc;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                source = "主菜单接口异常：" + ex.GetType().Name;
                return null;
            }

            return null;
        }
    }
}
