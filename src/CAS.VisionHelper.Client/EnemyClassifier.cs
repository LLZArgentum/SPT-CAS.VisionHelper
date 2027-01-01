using System;
using EFT;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 敌人身份判定：阵营、标签、昵称、队友关系。
    ///
    /// 【SPT 5.0 的真实坑：不能只看 Info.Side】
    ///   bot 的基础档案 bots/base.json 把 Info.Side 固定写成 Savage，而
    ///   types/pmcbear.json、pmcusec.json 并不覆盖该字段。于是 PMC bot 在运行时
    ///   Side 仍然是 Savage，真正的身份只在 Role 上：
    ///     WildSpawnType.pmcBEAR / pmcUSEC。
    ///   只看 Side 的后果是"所有 PMC 都显示成 SCAV"。
    ///   因此这里先用 Side，再回落到 Role（与 Oracle 的处理一致）。
    /// </summary>
    internal static class EnemyClassifier
    {
        internal static string RoleOf(ProfileInfo info)
        {
            if (info == null)
            {
                return string.Empty;
            }

            try
            {
                ProfileSettings settings = info.Settings;
                if (settings == null)
                {
                    return string.Empty;
                }

                return settings.Role.ToString().ToLowerInvariant();
            }
            catch
            {
                return string.Empty;
            }
        }

        internal static bool IsPmc(ProfileInfo info)
        {
            if (info == null)
            {
                return false;
            }

            try
            {
                EPlayerSide side = info.Side;
                if (side == EPlayerSide.Usec || side == EPlayerSide.Bear)
                {
                    return true;
                }
            }
            catch
            {
                // 继续用 Role 判断
            }

            string role = RoleOf(info);
            return role == "pmcbear" || role == "pmcusec";
        }

        /// <summary>修正 PMC bot 的 Side 被基础模板固定为 Savage 的问题。</summary>
        internal static EPlayerSide EffectiveSide(ProfileInfo info)
        {
            if (info == null)
            {
                return EPlayerSide.Savage;
            }

            try
            {
                EPlayerSide side = info.Side;
                if (side == EPlayerSide.Usec || side == EPlayerSide.Bear)
                {
                    return side;
                }
            }
            catch
            {
                // 落到 Role 推断
            }

            string role = RoleOf(info);
            if (role == "pmcusec")
            {
                return EPlayerSide.Usec;
            }

            if (role == "pmcbear")
            {
                return EPlayerSide.Bear;
            }

            return EPlayerSide.Savage;
        }

        /// <summary>分类并给出显示标签（英文短标签，跨语言环境都能读）。</summary>
        internal static FactionKind Classify(ProfileInfo info, out string label)
        {
            label = "SCAV";

            if (info == null)
            {
                label = "未知";
                return FactionKind.Other;
            }

            EPlayerSide side = EffectiveSide(info);
            if (side == EPlayerSide.Usec)
            {
                label = "USEC";
                return FactionKind.Usec;
            }

            if (side == EPlayerSide.Bear)
            {
                label = "BEAR";
                return FactionKind.Bear;
            }

            string role = RoleOf(info);
            if (role.Length == 0)
            {
                return FactionKind.Scav;
            }

            // 先精确匹配，避免 "bossboarsniper" 之类被 "boss" 粗略规则吃掉
            switch (role)
            {
                case "pmcbot":
                    label = "RAIDER";
                    return FactionKind.Raider;

                case "pmcbotblackdiv":
                case "pmcbotblackdivseason":
                    label = "BLACK DIV";
                    return FactionKind.Raider;

                case "exusec":
                case "exusecfree":
                    label = "ROGUE";
                    return FactionKind.Rogue;

                case "marksman":
                    label = "MARKSMAN";
                    return FactionKind.Sniper;

                case "shooterbtr":
                    label = "BTR";
                    return FactionKind.Btr;

                case "gifter":
                    label = "SANTA";
                    return FactionKind.Other;

                case "civilian":
                    label = "CIVILIAN";
                    return FactionKind.Civilian;

                case "sentry":
                    label = "SENTRY";
                    return FactionKind.Raider;

                case "blackdivision":
                    label = "BLACK DIV";
                    return FactionKind.Boss;

                case "spiritwinter":
                case "spiritspring":
                    label = "SPIRIT";
                    return FactionKind.Other;

                case "peacemaker":
                    label = "PEACEKEEPER";
                    return FactionKind.Other;
            }

            if (role.IndexOf("infected", StringComparison.Ordinal) >= 0)
            {
                label = "INFECTED";
                return FactionKind.Infected;
            }

            if (role.IndexOf("sectant", StringComparison.Ordinal) >= 0)
            {
                label = "CULTIST";
                return FactionKind.Cultist;
            }

            if (role.IndexOf("follower", StringComparison.Ordinal) >= 0 ||
                role == "tagillahelperagro")
            {
                label = "GUARD";
                return FactionKind.Guard;
            }

            if (role.IndexOf("boss", StringComparison.Ordinal) >= 0)
            {
                label = "BOSS";
                return FactionKind.Boss;
            }

            if (role.IndexOf("vsrf", StringComparison.Ordinal) >= 0)
            {
                label = role == "vsrfsniper" ? "SNIPER" : "MILITARY";
                return role == "vsrfsniper" ? FactionKind.Sniper : FactionKind.Raider;
            }

            if (role.IndexOf("assault", StringComparison.Ordinal) >= 0 ||
                role == "crazyassaultevent" ||
                role == "assaultgroup")
            {
                label = "SCAV";
                return FactionKind.Scav;
            }

            if (role.IndexOf("arena", StringComparison.Ordinal) >= 0)
            {
                label = "ARENA";
                return FactionKind.Raider;
            }

            return FactionKind.Scav;
        }

        /// <summary>
        /// 把内部英文阵营标签翻译为标记上显示的中文名。
        /// 已有预设项的阵营复用 EnemyPageConfig.PresetFactionName（与设置页保持一致），
        /// 其余未单列到预设里的角色给出对应的中文名。
        /// </summary>
        internal static string DisplayLabel(string label)
        {
            switch (label)
            {
                case "USEC":
                    return EnemyPageConfig.PresetFactionName("Usec");
                case "BEAR":
                    return EnemyPageConfig.PresetFactionName("Bear");
                case "SCAV":
                    return EnemyPageConfig.PresetFactionName("Scav");
                case "RAIDER":
                    return EnemyPageConfig.PresetFactionName("Raider");
                case "BLACK DIV":
                    return EnemyPageConfig.PresetFactionName("BlackDiv");
                case "ROGUE":
                    return EnemyPageConfig.PresetFactionName("Rogue");
                case "MARKSMAN":
                    return EnemyPageConfig.PresetFactionName("Sniper");
                case "BTR":
                    return EnemyPageConfig.PresetFactionName("Btr");
                case "CIVILIAN":
                    return EnemyPageConfig.PresetFactionName("Civilian");
                case "BOSS":
                    return EnemyPageConfig.PresetFactionName("Boss");
                case "GUARD":
                    return EnemyPageConfig.PresetFactionName("Guard");
                case "CULTIST":
                    return EnemyPageConfig.PresetFactionName("Cultist");
                case "INFECTED":
                    return EnemyPageConfig.PresetFactionName("Infected");
                case "SANTA":
                    return "圣诞老人（SANTA）";
                case "SENTRY":
                    return "哨兵（SENTRY）";
                case "SPIRIT":
                    return "幽灵（SPIRIT）";
                case "PEACEKEEPER":
                    return "维和者（PEACEKEEPER）";
                case "SNIPER":
                    return "狙击手（SNIPER）";
                case "MILITARY":
                    return "军方（MILITARY）";
                case "ARENA":
                    return "竞技场（ARENA）";
                default:
                    return label ?? string.Empty;
            }
        }

        internal static string NameOf(ProfileInfo info)
        {
            if (info == null)
            {
                return string.Empty;
            }

            try
            {
                string nick = info.Nickname;
                return string.IsNullOrEmpty(nick) ? string.Empty : nick.Trim();
            }
            catch
            {
                return string.Empty;
            }
        }

        internal static string GroupOf(ProfileInfo info)
        {
            if (info == null)
            {
                return string.Empty;
            }

            try
            {
                return info.GroupId ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        internal static bool IsTeammate(ProfileInfo info, string myGroupId)
        {
            if (info == null || string.IsNullOrEmpty(myGroupId))
            {
                return false;
            }

            string group = GroupOf(info);
            return !string.IsNullOrEmpty(group) &&
                   string.Equals(group, myGroupId, StringComparison.Ordinal);
        }
    }
}
