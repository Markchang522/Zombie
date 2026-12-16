#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 一鍵打包手機 VR 版本。
/// 選單：Tools → VR 手機打包 → ...
///  - 自動切換到 Android 平台
///  - 場景清單設為 s1
///  - 畫面方向設為 Landscape Left、IL2CPP + ARM64
///  - 產生 APK 到專案資料夾下的 Builds/
/// </summary>
public static class AndroidVRBuilder
{
    const string ScenePath = "Assets/_Project/Scenes/s1.unity";
    const string TemplatePackagePrefix = "com.UnityTechnologies.com.unity.template";
    const string DefaultPackageName = "com.DefaultCompany.Zombie";

    static string OutputPath =>
        Path.Combine(Path.GetDirectoryName(Application.dataPath), "Builds", "Zombie.apk");

    [MenuItem("Tools/VR 手機打包/1. 只套用設定（切換 Android、場景、方向）")]
    public static void ApplySettingsOnly()
    {
        if (ApplySettings())
        {
            EditorUtility.DisplayDialog("VR 手機打包", "設定完成！\n\n平台：Android\n場景：s1\n方向：Landscape Left", "OK");
        }
    }

    [MenuItem("Tools/VR 手機打包/2. 打包並安裝到手機（Build And Run）")]
    public static void BuildAndRun()
    {
        Build(BuildOptions.AutoRunPlayer);
    }

    [MenuItem("Tools/VR 手機打包/3. 只產生 APK 檔（Build）")]
    public static void BuildApkOnly()
    {
        Build(BuildOptions.None);
    }

    [MenuItem("Tools/VR 手機打包/開啟 APK 所在資料夾")]
    public static void OpenOutputFolder()
    {
        string dir = Path.GetDirectoryName(OutputPath);
        Directory.CreateDirectory(dir);
        EditorUtility.RevealInFinder(dir);
    }

    static void Build(BuildOptions options)
    {
        if (!ApplySettings()) return;

        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

        BuildPlayerOptions bpo = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = OutputPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = options
        };

        BuildReport report = BuildPipeline.BuildPlayer(bpo);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            double mb = summary.totalSize / (1024.0 * 1024.0);
            Debug.Log($"[VR 打包] 成功！{OutputPath}（{mb:F1} MB，花了 {summary.totalTime:mm\\:ss}）");
            string msg = options.HasFlag(BuildOptions.AutoRunPlayer)
                ? "打包成功，已安裝到手機並啟動。"
                : $"打包成功！\n\nAPK 位置：\n{OutputPath}";
            if (EditorUtility.DisplayDialog("VR 手機打包", msg, "開啟資料夾", "OK"))
            {
                EditorUtility.RevealInFinder(OutputPath);
            }
        }
        else
        {
            Debug.LogError($"[VR 打包] 失敗：{summary.result}，錯誤數 {summary.totalErrors}。請看 Console 上方的紅字錯誤。");
            EditorUtility.DisplayDialog("VR 手機打包",
                "打包失敗，請看 Console 視窗裡的紅字錯誤訊息。\n\n" +
                "常見原因：手機沒接好／沒允許 USB 偵錯（Build And Run 時）、程式有編譯錯誤。", "OK");
        }
    }

    static bool ApplySettings()
    {
        if (!File.Exists(Path.Combine(Path.GetDirectoryName(Application.dataPath), ScenePath)))
        {
            EditorUtility.DisplayDialog("VR 手機打包", $"找不到場景：{ScenePath}", "OK");
            return false;
        }

        // 1. 切換平台（第一次會重新匯入資源，要等一下）
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
            {
                EditorUtility.DisplayDialog("VR 手機打包",
                    "切換到 Android 失敗。請到 Unity Hub 確認已安裝 Android Build Support。", "OK");
                return false;
            }
        }

        // 2. 場景清單：只放 s1（同時清掉不存在的 SampleScene）
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        // 3. 橫向（VR 雙畫面 + 陀螺儀換算都以 Landscape Left 為準）
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;

        // 4. 64 位元（Google Play 與新手機需要）
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

        // 5. 套件名稱還是範本預設值的話，換成自己的
        string id = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
        if (string.IsNullOrEmpty(id) || id.StartsWith(TemplatePackagePrefix))
        {
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, DefaultPackageName);
        }

        AssetDatabase.SaveAssets();
        return true;
    }
}
#endif
