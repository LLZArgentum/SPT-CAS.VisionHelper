using System.Collections.Generic;
using EFT;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>地点标记的类别；None = 非地点目标。</summary>
    internal enum LocationKind
    {
        None = 0,
        Quest = 1,
        Extract = 2,
        Transit = 3,
        Waypoint = 4
    }

    /// <summary>
    /// 一个待绘制的条目：敌人或任务物品。
    ///
    /// 两条绘制路径共用这份数据：
    ///   · 三角标记：锚点再往上抬 <see cref="TriangleOffset"/>；
    ///   · 标记点：直接画在 Anchor + <see cref="AnchorOffset"/> 处（敌人=头部，物品=物品位置）。
    /// </summary>
    internal sealed class TargetInfo
    {
        internal string Id;

        /// <summary>敌人对应的 Player；任务物品为 null。</summary>
        internal Player Player;

        /// <summary>位置来源：敌人的头部骨骼 / 任务物品的 Transform。</summary>
        internal Transform Anchor;

        /// <summary>精确标记点相对 Anchor 的偏移（敌人通常是 0，物品略微抬高）。</summary>
        internal Vector3 AnchorOffset;

        /// <summary>三角锚点相对精确点的额外抬高量。</summary>
        internal float TriangleOffset = 0.34f;

        /// <summary>是否为任务物品。</summary>
        internal bool IsQuestItem;

        /// <summary>是否为敌人尸体标记（骷髅图标 + 灰色，按阵营使用独立的遮挡开关）。</summary>
        internal bool IsCorpse;

        /// <summary>是否为"含目标物品的容器"标记（强制使用箱子图标，遮挡判定忽略容器自身碰撞体）。</summary>
        internal bool IsContainer;

        /// <summary>尸体标记是否忽略遮挡剔除（由所属阵营的尸体遮挡开关决定）。</summary>
        internal bool CorpseIgnoreOcclusion;

        /// <summary>是否为"进行中任务的地点"。</summary>
        internal bool IsQuestLocation;

        /// <summary>地点类别（任务地点 / 撤离点 / 转移点 / 路径点）。</summary>
        internal LocationKind Location = LocationKind.None;

        /// <summary>撤离点 / 转移点当前是否可用（决定用 A 色还是 U 色）。</summary>
        internal bool LocationAvailable = true;

        /// <summary>地点标记的第二行说明（任务要求条目）。</summary>
        internal string Info;

        internal FactionKind Kind;
        internal Color Color;
        internal string FactionLabel;
        internal string Name;
        internal bool Teammate;

        /// <summary>标签缓存签名（颜色 / 名称 / 说明 / 阵营），变化时才重建富文本。</summary>
        internal int LabelHash;

        /// <summary>自定义物品：没有 Transform，直接用世界坐标静态定位。</summary>
        internal bool UseStaticPosition;
        internal Vector3 StaticPosition;

        /// <summary>刷新节拍时的世界坐标快照（周期/从不模式下使用，避免标记跟着目标跑）。</summary>
        internal Vector3 FrozenExact;
        internal bool HasFrozen;
        internal bool FrozenVisible = true;

        /// <summary>富文本标签（含颜色标签），用于正式绘制。</summary>
        internal string Rich = string.Empty;

        /// <summary>去掉富文本标签的同一段文字，用于黑色描边/阴影。</summary>
        internal string Plain = string.Empty;

        /// <summary>按颜色拆分的标签段（不用富文本 color 标签，保证透明度能整体淡出）。</summary>
        internal struct LabelSegment
        {
            internal string Text;
            internal Color Color;
        }

        internal readonly List<LabelSegment> Segments = new List<LabelSegment>(4);

        internal void ClearSegments()
        {
            Segments.Clear();
        }

        internal void AddSegment(string text, Color color)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (Segments.Count > 0)
            {
                text = " " + text;
            }

            Segments.Add(new LabelSegment { Text = text, Color = color });
        }

        internal void SetLabels(string rich, string plain)
        {
            Rich = rich ?? string.Empty;
            Plain = plain ?? string.Empty;
        }
    }
}
