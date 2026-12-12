using System;
using EFT.CameraControl;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 相机与投影。
    ///
    /// 只做两件事：
    ///   1. 取主相机：`CameraManager.instance.Camera`，拿不到退回 `Camera.main`；
    ///   2. 视口投影：`WorldToViewportPoint`（归一化、与分辨率无关）→ 屏幕像素，
    ///      兼容 DLSS / FSR 超分（渲染分辨率 ≠ 显示分辨率）。
    ///
    /// 开镜时游戏自己会改主相机 FOV，投影跟着相机 FOV 走即可。
    /// </summary>
    internal static class CameraResolver
    {
        private static bool _loggedCamera;

        internal static Camera Resolve()
        {
            Camera camera = null;

            try
            {
                // 1.3.5 起 CameraManager 是静态类，摄像机挂在 Instance（ICameraManager）上
                var manager = CameraManager.Instance;
                if (manager != null)
                {
                    camera = manager.Camera;
                }
            }
            catch
            {
                camera = null;
            }

            if (!IsUsable(camera))
            {
                camera = Camera.main;
            }

            if (!IsUsable(camera))
            {
                return null;
            }

            LogOnce(camera);
            return camera;
        }

        /// <summary>
        /// 世界坐标 → 屏幕像素（左上原点、y 向下，与 IMGUI 一致）。
        /// 走视口映射：与渲染分辨率解耦，DLSS / FSR 下不会整层缩放偏移。
        /// </summary>
        internal static bool TryProject(Camera camera, Vector3 world, out float screenX, out float screenY)
        {
            screenX = 0f;
            screenY = 0f;

            if (camera == null)
            {
                return false;
            }

            Vector3 viewport = camera.WorldToViewportPoint(world);
            if (viewport.z <= 0.01f)
            {
                return false;
            }

            screenX = viewport.x * Screen.width;
            screenY = (1f - viewport.y) * Screen.height;
            return true;
        }

        private static bool IsUsable(Camera camera)
        {
            if (camera == null)
            {
                return false;
            }

            try
            {
                return camera.isActiveAndEnabled;
            }
            catch
            {
                return false;
            }
        }

        private static void LogOnce(Camera camera)
        {
            if (_loggedCamera)
            {
                return;
            }

            _loggedCamera = true;

            try
            {
                LogCameraOnce(camera);
            }
            catch
            {
                // 忽略
            }
        }

        private static void LogCameraOnce(Camera camera)
        {
            string target = "屏幕";
            try
            {
                RenderTexture rt = camera.targetTexture;
                if (rt != null)
                {
                    target = $"RT {rt.width}x{rt.height}";
                }
            }
            catch
            {
                // 忽略
            }

            VisionHelperPlugin.Logger?.LogInfo(
                $"[相机] 使用主相机：name={camera.name} fov={camera.fieldOfView:0.##} " +
                $"target={target} 屏幕={Screen.width}x{Screen.height} 投影=视口");
        }
    }
}
