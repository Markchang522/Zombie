using UnityEngine;

// 手機正式版（非 Development Build）關閉 Debug.Log；電腦版照常輸出到 Player.log。
// 手機上每次 Debug.Log 都會組字串、抓 stack trace，殭屍／砲塔一多就會明顯掉幀。
// 編輯器與勾選 Development Build 時照常輸出，不影響除錯。
public static class ReleaseLogDisabler
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        // 只在手機上關（電腦版保留 log，出問題時才能從 Player.log 查原因）
        if (!Application.isEditor && !Debug.isDebugBuild && Application.isMobilePlatform)
        {
            Debug.unityLogger.logEnabled = false;
        }
    }
}
