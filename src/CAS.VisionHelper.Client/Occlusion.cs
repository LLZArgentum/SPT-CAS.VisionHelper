using System;
using System.Collections.Generic;
using EFT;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 视线遮挡判定。
    ///
    /// 【判定流程】相机 → 头 / 胸椎 / 骨盆 三条射线，任意一条畅通即视为"看得见"。
    ///   · 只采样躯干三点，不采四肢 —— 四肢常常从掩体后探出来，采了就等于永远可见；
    ///   · 三点各自独立求值（不做 headClear || chestClear 这种短路），
    ///     否则每帧射线数量会随上一次结果变化，掩体边缘会以刷新频率反复翻转。
    ///
    /// 【透明 / 无厚度障碍物例外】命中后不是立刻判定"被挡"，而是先分类：
    ///   1. 名称关键字：glass / wire / netting / chain / curtain / canvas / poster ...
    ///      —— 玻璃、铁丝网、纱网、帘布、海报这类在 EFT 里名字很直白；
    ///   2. 包围盒厚度：沿射线方向的 AABB 厚度 ≤ ThinThreshold（默认 6cm）视为无厚度片状物。
    ///      这一条覆盖没有起好名字的玻璃 / 薄板，也避免"路灯、海报、帐篷布"错误遮挡。
    ///   命中被判定为"可透视"时，把射线起点推进到命中点之后继续找下一个障碍，
    ///   因此玻璃后面还有一堵墙时依然会被正确判定为"被挡"。
    ///
    /// 【层级】默认只看 HighPolyCollider + Terrain（与 Oracle 的 ESP 一致）。
    ///   玩家自身碰撞体在 HitCollider 层，不在掩码里 —— 否则射线会停在目标自己的
    ///   头盔/胸口上，把"看得见"误判成"被挡"。
    /// </summary>
    internal static class Occlusion
    {
        /// <summary>单条射线最多穿透多少个"可透视"命中（防止极端场景里无限循环）。</summary>
        private const int MaxScanHits = 8;

        /// <summary>穿透一步后重新发射时的最小前移量（米），避免又命中同一个面。</summary>
        private const float Epsilon = 0.02f;

        private static readonly string[] SeeThroughKeywords =
        {
            "glass", "window", "wire", "netting", "lattice", "grate", "grill",
            "chain", "curtain", "canvas", "tarp", "poster", "banner", "bulb",
            "railing", "handrail", "mesh_fence", "fence_mesh", "wiremesh"
        };

        private static readonly Dictionary<int, bool> SeeThroughCache = new Dictionary<int, bool>();

        /// <summary>本统计周期内发射的射线数量（性能日志用）。</summary>
        internal static long RaycastCount;

        internal static void ResetRaycastCount()
        {
            RaycastCount = 0;
        }
        private static int _cachedMask = -1;
        private static string _cachedMaskSpec;
        private static int _cachedWorldId;

        /// <summary>换局时清空碰撞体缓存（实例 ID 会被复用）。</summary>
        internal static void ResetForWorld(GameWorld world)
        {
            int id = 0;
            try
            {
                id = world == null ? 0 : world.GetInstanceID();
            }
            catch
            {
                id = 0;
            }

            if (id != _cachedWorldId)
            {
                _cachedWorldId = id;
                SeeThroughCache.Clear();
            }
        }

        private static int Mask()
        {
            string spec = Settings.OccluderLayers != null ? Settings.OccluderLayers.Value : "HighPolyCollider,Terrain";
            if (_cachedMask >= 0 && string.Equals(spec, _cachedMaskSpec, StringComparison.Ordinal))
            {
                return _cachedMask;
            }

            int mask = 0;
            if (!string.IsNullOrEmpty(spec))
            {
                foreach (string part in spec.Split(','))
                {
                    string name = part.Trim();
                    if (name.Length == 0)
                    {
                        continue;
                    }

                    int layer = LayerMask.NameToLayer(name);
                    if (layer >= 0)
                    {
                        mask |= 1 << layer;
                    }
                    else
                    {
                        VisionHelperPlugin.Logger?.LogWarning($"[遮挡] 未知物理层：{name}（已忽略）");
                    }
                }
            }

            _cachedMask = mask;
            _cachedMaskSpec = spec;
            VisionHelperPlugin.Logger?.LogInfo($"[遮挡] 物理层掩码：{spec} -> {mask}");
            return mask;
        }

        internal static bool HasLineOfSight(Vector3 camPos, Player target)
        {
            if (target == null)
            {
                return false;
            }

            PlayerBones bones;
            try
            {
                bones = target.PlayerBones;
            }
            catch
            {
                return false;
            }

            if (bones == null)
            {
                return false;
            }

            bool visible = false;
            Vector3 pos;

            if (TryBonePos(bones.Head, out pos) && IsClear(camPos, pos, null))
            {
                visible = true;
            }

            if (TryBonePos(bones.Spine3, out pos) && IsClear(camPos, pos, null))
            {
                visible = true;
            }

            if (TryBonePos(bones.Pelvis, out pos) && IsClear(camPos, pos, null))
            {
                visible = true;
            }

            return visible;
        }

        private static bool TryBonePos(BifacialTransform bone, out Vector3 position)
        {
            position = Vector3.zero;
            if (bone == null)
            {
                return false;
            }

            Transform original;
            try
            {
                original = bone.Original;
            }
            catch
            {
                return false;
            }

            if (original == null)
            {
                return false;
            }

            position = original.position;
            return true;
        }

        /// <summary>单个世界坐标点的视线判定（任务物品用）。</summary>
        internal static bool HasLineOfSight(Vector3 camPos, Vector3 point)
        {
            return IsClear(camPos, point, null);
        }

        /// <summary>
        /// 单个世界坐标点的视线判定；<paramref name="ignoreRoot"/> 及其子物体上的碰撞体会被忽略
        /// （容器标记指向容器自身，射线不能停在容器自己的碰撞体上）。
        /// </summary>
        internal static bool HasLineOfSight(Vector3 camPos, Vector3 point, Transform ignoreRoot)
        {
            return IsClear(camPos, point, ignoreRoot);
        }

        /// <summary>两点之间是否畅通（可透视命中会被跳过）。</summary>
        private static bool IsClear(Vector3 from, Vector3 to, Transform ignoreRoot)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 0.05f)
            {
                return true;
            }

            Vector3 dir = delta / distance;
            int mask = Mask();
            float traveled = 0f;

            for (int i = 0; i < MaxScanHits; i++)
            {
                float remain = distance - traveled;
                if (remain <= Epsilon)
                {
                    return true;
                }

                RaycastHit hit;
                Vector3 origin = from + dir * traveled;

                RaycastCount++;

                if (!Physics.Raycast(origin, dir, out hit, remain, mask))
                {
                    return true;
                }

                Collider collider = hit.collider;
                if (collider != null && ignoreRoot != null && IsUnderRoot(collider.transform, ignoreRoot))
                {
                    // 目标自身的碰撞体（例如容器外壳）：直接穿过，不算遮挡
                    traveled += hit.distance + Epsilon;
                    continue;
                }

                bool transparent = collider != null && IsSeeThrough(collider, origin, dir);
                if (!transparent)
                {
                    return false;
                }

                traveled += hit.distance + Epsilon;
            }

            // 连续穿透次数用尽：按"被挡"处理（宁可少标，不可穿墙）
            return false;
        }

        private static bool IsSeeThrough(Collider collider, Vector3 rayOrigin, Vector3 rayDir)
        {
            int id;
            try
            {
                id = collider.GetInstanceID();
            }
            catch
            {
                return false;
            }

            bool cached;
            if (SeeThroughCache.TryGetValue(id, out cached))
            {
                return cached;
            }

            bool result = ComputeSeeThrough(collider, rayOrigin, rayDir);

            if (SeeThroughCache.Count > 8192)
            {
                SeeThroughCache.Clear();
            }

            SeeThroughCache[id] = result;
            return result;
        }

        private static bool IsUnderRoot(Transform node, Transform root)
        {
            if (node == null || root == null)
            {
                return false;
            }

            try
            {
                for (int depth = 0; depth < 6 && node != null; depth++)
                {
                    if (node == root)
                    {
                        return true;
                    }

                    node = node.parent;
                }
            }
            catch
            {
                // 忽略层级读取失败
            }

            return false;
        }

        private static bool ComputeSeeThrough(Collider collider, Vector3 rayOrigin, Vector3 rayDir)
        {
            // 1) 名称关键字
            string haystack = BuildNameHaystack(collider);
            for (int i = 0; i < SeeThroughKeywords.Length; i++)
            {
                if (haystack.IndexOf(SeeThroughKeywords[i], StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }

            // 2) 薄片（沿射线的包围盒厚度）
            float thin = Settings.ThinThreshold != null ? Settings.ThinThreshold.Value : 0.06f;
            if (thin > 0f && IsThinAlongRay(collider, rayOrigin, rayDir, thin))
            {
                return true;
            }

            return false;
        }

        private static string BuildNameHaystack(Collider collider)
        {
            var sb = new System.Text.StringBuilder(96);

            try
            {
                sb.Append(collider.name).Append(' ');

                Transform t = collider.transform;
                for (int depth = 0; depth < 3 && t != null; depth++)
                {
                    t = t.parent;
                    if (t != null)
                    {
                        sb.Append(t.name).Append(' ');
                    }
                }
            }
            catch
            {
                // 名字取不到就只靠厚度判定
            }

            try
            {
                PhysicsMaterial mat = collider.sharedMaterial;
                if (mat != null)
                {
                    sb.Append(mat.name);
                }
            }
            catch
            {
                // 忽略
            }

            return sb.ToString().ToLowerInvariant();
        }

        /// <summary>
        /// 沿射线的包围盒厚度。远小于墙体厚度的面片（玻璃 / 铁丝网 / 布幔 / 海报）
        /// 会被判为"无厚度"，不参与遮挡。
        /// </summary>
        private static bool IsThinAlongRay(Collider collider, Vector3 origin, Vector3 dir, float threshold)
        {
            Bounds bounds;
            try
            {
                bounds = collider.bounds;
            }
            catch
            {
                return false;
            }

            Vector3 min = bounds.min;
            Vector3 max = bounds.max;

            float enter = float.NegativeInfinity;
            float exit = float.PositiveInfinity;

            for (int axis = 0; axis < 3; axis++)
            {
                float o = axis == 0 ? origin.x : (axis == 1 ? origin.y : origin.z);
                float d = axis == 0 ? dir.x : (axis == 1 ? dir.y : dir.z);
                float lo = axis == 0 ? min.x : (axis == 1 ? min.y : min.z);
                float hi = axis == 0 ? max.x : (axis == 1 ? max.y : max.z);

                if (Mathf.Abs(d) < 1e-5f)
                {
                    if (o < lo || o > hi)
                    {
                        return false;
                    }

                    continue;
                }

                float t1 = (lo - o) / d;
                float t2 = (hi - o) / d;
                if (t1 > t2)
                {
                    float tmp = t1;
                    t1 = t2;
                    t2 = tmp;
                }

                if (t1 > enter)
                {
                    enter = t1;
                }

                if (t2 < exit)
                {
                    exit = t2;
                }

                if (enter > exit)
                {
                    return false;
                }
            }

            float thickness = exit - enter;
            return thickness >= 0f && thickness <= threshold;
        }
    }
}
