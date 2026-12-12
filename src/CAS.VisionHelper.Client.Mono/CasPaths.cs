using System;
using System.IO;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 模组数据目录：&lt;游戏根目录&gt;/CAS_Data/VisionHelper/setup/
    /// 配置文件按功能分文件存放（例如 enemy.json），之后所有配置读写都走这里。
    /// </summary>
    internal static class CasPaths
    {
        private static string _setupDir;

        internal static string GameRoot
        {
            get
            {
                try
                {
                    // Application.dataPath = &lt;游戏根&gt;/EscapeFromTarkov_Data
                    string dataPath = Application.dataPath;
                    if (!string.IsNullOrEmpty(dataPath))
                    {
                        return Path.GetDirectoryName(dataPath) ?? dataPath;
                    }
                }
                catch
                {
                    // 退回当前目录
                }

                return AppDomain.CurrentDomain.BaseDirectory;
            }
        }

        internal static string SetupDir
        {
            get
            {
                if (!string.IsNullOrEmpty(_setupDir))
                {
                    return _setupDir;
                }

                _setupDir = Path.Combine(GameRoot, "CAS_Data", "VisionHelper", "setup");

                try
                {
                    Directory.CreateDirectory(_setupDir);
                }
                catch (Exception ex)
                {
                    VisionHelperPlugin.LogSource?.LogWarning("[配置] 无法创建配置目录：" + ex.Message);
                }

                return _setupDir;
            }
        }

        internal static string SetupFile(string fileName)
        {
            return Path.Combine(SetupDir, fileName);
        }
    }
}
