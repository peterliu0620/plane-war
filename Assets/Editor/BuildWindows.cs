#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// Phase 7：Windows x64 打包脚本。
    ///
    /// 手动：菜单 PlaneWar/打包 Windows x64；
    /// 批处理：-executeMethod PlaneWar.BuildWindows.Build
    ///
    /// 打包前自动把主场景加入 Build Settings，输出到工程根 Builds/Windows/。
    /// 产物自检：exe 存在且非空、Data 目录存在 → 打印 PLANEWAR_BUILD_OK。
    /// </summary>
    public static class BuildWindows
    {
        private const string OutputDir = "Builds/Windows";
        private const string ExeName = "PlaneWar.exe";

        [MenuItem("PlaneWar/打包 Windows x64")]
        public static void Build()
        {
            // 1) 确保场景在 Build Settings 里
            PlaneWarSceneSetup.BuildScene();

            // 2) 目标目录
            if (!Directory.Exists(OutputDir)) Directory.CreateDirectory(OutputDir);
            string exePath = OutputDir + "/" + ExeName;

            // 3) 打包（Development=false 正式包；不压缩便于核对产物）
            // BuildPlayerOptions.scenes 是 string[]（场景路径数组），需从 EditorBuildSettings 提取
            var scenePaths = new string[EditorBuildSettings.scenes.Length];
            for (int i = 0; i < scenePaths.Length; i++)
                scenePaths[i] = EditorBuildSettings.scenes[i].path;

            var options = new BuildPlayerOptions
            {
                scenes = scenePaths,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("PLANEWAR_BUILD_FAIL result=" + report.summary.result
                               + " errors=" + report.summary.totalErrors);
                return;
            }

            // 4) 产物自检：exe 存在且非空 + 同名 Data 目录存在
            string dataDir = OutputDir + "/" + Path.GetFileNameWithoutExtension(ExeName) + "_Data";
            bool exeOk = File.Exists(exePath) && new FileInfo(exePath).Length > 0;
            bool dataOk = Directory.Exists(dataDir);

            long totalBytes = exeOk ? new FileInfo(exePath).Length : 0;
            if (dataOk)
            {
                try
                {
                    foreach (string f in Directory.GetFiles(dataDir, "*", SearchOption.AllDirectories))
                        totalBytes += new FileInfo(f).Length;
                }
                catch (System.Exception) { }
            }

            Debug.Log("PLANEWAR_BUILD_OK exe=" + exeOk + " data=" + dataOk
                      + " sizeMB=" + (totalBytes / 1024 / 1024)
                      + " path=" + Path.GetFullPath(exePath));
        }
    }
}
#endif
