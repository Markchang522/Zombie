using UnityEngine;

// 正式版（非 Development Build）關閉 Debug.Log。
// 手機上每次 Debug.Log 都會組字串、抓 stack trace，殭屍／砲塔一多就會明顯掉幀。
// 編輯器與勾選 Development Build 時照常輸出，不影響除錯。
public static class ReleaseLogDisabler
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        if (!Application.isEditor && !Debug.isDebugBuild)
        {
            Debug.unityLogger.logEnabled = false;
        }
    }
}
