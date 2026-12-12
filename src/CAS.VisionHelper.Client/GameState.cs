using EFT;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 战局状态访问。
    ///
    /// 【为什么不在每个方法里直接 Singleton&lt;GameWorld&gt;.Instance】
    ///   1. 不在战局时它可能是 null，每帧都走一次属性访问没必要；
    ///   2. IL2CPP 下泛型单例的静态属性解析不总是可靠（Oracle 的开发记录里
    ///      Singleton&lt;AbstractGame&gt;.Instance 一直返回 null）。所以这里做两级兜底：
    ///      先 Singleton&lt;GameWorld&gt;，拿不到再 FindObjectOfType&lt;GameWorld&gt;。
    ///
    /// 【藏身处 / 商人界面】
    ///   它们同样有 GameWorld 和 MainPlayer，但不应显示敌人标记。
    ///   判据用地名 LocationId == "hideout"（游戏自己也在用），并额外用类型判断
    ///   HideoutGameWorld / NarrateGameWorld —— 后者是商人访问场景。
    /// </summary>
    internal static class GameState
    {
        private static GameWorld _cached;
        private static GameWorld _captured;
        private static float _nextFindAllowed;
        private static bool _loggedResolvePath;

        /// <summary>由 GameStartPatch 在 GameWorld.OnGameStarted 时调用（最可靠的捕获路径）。</summary>
        internal static void CaptureWorld(GameWorld world)
        {
            if (world == null)
            {
                return;
            }

            _captured = world;
            _cached = world;

            if (!_loggedResolvePath)
            {
                _loggedResolvePath = true;
                VisionHelperPlugin.Logger?.LogInfo("[战局] OnGameStarted 已捕获 GameWorld 实例。");
            }
        }

        internal static GameWorld World()
        {
            // Unity 重载的 == 会把"已销毁"的对象判为 null，因此不需要销毁回调
            GameWorld w = _cached;
            if (w != null)
            {
                return w;
            }

            w = _captured;
            if (w != null)
            {
                _cached = w;
                return w;
            }

            try
            {
                w = Comfort.Common.Singleton<GameWorld>.Instance;
            }
            catch
            {
                w = null;
            }

            if (w == null)
            {
                // FindObjectOfType 是场景级扫描，代价不低：限制到每 2 秒最多一次
                float now = Time.unscaledTime;
                if (now >= _nextFindAllowed)
                {
                    _nextFindAllowed = now + 2f;
                    try
                    {
                        w = Object.FindObjectOfType<GameWorld>();
                    }
                    catch
                    {
                        w = null;
                    }
                }
            }

            _cached = w;

            if (w != null && !_loggedResolvePath)
            {
                _loggedResolvePath = true;
                VisionHelperPlugin.Logger?.LogInfo("[战局] 已捕获 GameWorld 实例。");
            }

            return w;
        }

        /// <summary>把缓存清掉（换局时由调用方触发）。</summary>
        internal static void Invalidate()
        {
            _cached = null;
        }

        /// <summary>是否属于"应当显示敌人标记"的战局。</summary>
        internal static bool IsRaidLike(GameWorld world)
        {
            if (world == null)
            {
                return false;
            }

            try
            {
                if (world.TryCast<HideoutGameWorld>() != null)
                {
                    return false;
                }

                if (world.TryCast<NarrateGameWorld>() != null)
                {
                    return false;
                }
            }
            catch
            {
                // 类型判断失败时退回 LocationId 判据
            }

            try
            {
                string id = world.LocationId;
                if (!string.IsNullOrEmpty(id) &&
                    string.Equals(id, "hideout", System.StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            catch
            {
                // 读不到就放行
            }

            return world.MainPlayer != null;
        }
    }
}
