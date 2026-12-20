using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 一鍵輸出 Windows exe：選單「Build / Windows EXE」。
/// 輸出到專案根目錄的 Builds/Windows/Zombie.exe，場景使用 Build Settings 裡有勾選的場景。
/// 也可以從命令列呼叫：Unity.exe -batchmode -quit -projectPath . -executeMethod WindowsExeBuilder.Build
/// </summary>
public static class WindowsExeBuilder
{
    const string OutputDir = "Builds/Windows";
    const string ExeName = "Zombie.exe";

    [MenuItem("Build/Windows EXE")]
    public static void Build()
    {
        // 先存檔，避免建置到舊的場景內容
        if (!Application.isBatchMode && !UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.LogError("[WindowsExeBuilder] Build Settings 裡沒有勾選任何場景。");
            return;
        }

        Directory.CreateDirectory(OutputDir);
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(OutputDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary sum = report.summary;
        if (sum.result == BuildResult.Succeeded)
        {
            string full = Path.GetFullPath(options.locationPathName);
            Debug.Log($"[WindowsExeBuilder] 建置完成：{full}（{sum.totalSize / (1024f * 1024f):F1} MB，{sum.totalTime.TotalSeconds:F0} 秒）");
            if (!Application.isBatchMode) EditorUtility.RevealInFinder(full);
        }
        else
        {
            Debug.LogError($"[WindowsExeBuilder] 建置失敗：{sum.result}，錯誤數 {sum.totalErrors}");
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
