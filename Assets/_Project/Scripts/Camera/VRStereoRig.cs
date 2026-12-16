using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 手機 VR（Cardboard 紙盒眼鏡）雙畫面。
/// 掛在第一人稱攝影機（PlayerController 的 cameraTransform）上：
///  - 這台攝影機變成「左眼」，畫在螢幕左半邊；自動產生一台「右眼」子攝影機畫在右半邊
///  - 手機陀螺儀控制轉頭（PlayerController 會讀 HeadRotation）
///  - 把所有 Screen Space 的 UI 轉成 World Space，固定在眼前，兩眼都看得到
///  - 手把 Start / Menu 鍵：把目前面對的方向重設為正前方
///  - 手把 R3（右搖桿按下）／鍵盤 G：開關陀螺儀（會記住設定）
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class VRStereoRig : MonoBehaviour
{
    [Header("VR 開關")]
    [Tooltip("勾選：啟用左右雙畫面")]
    public bool enableVR = true;
    [Tooltip("勾選：只在手機上啟用（在 Editor 裡維持一般畫面）。不勾：Editor 也會分割畫面，方便測試")]
    public bool onlyOnMobile = false;

    [Header("雙眼設定")]
    [Tooltip("兩眼距離（公尺），一般人約 0.064")]
    public float eyeSeparation = 0.064f;
    [Tooltip("近裁切面（公尺）。要比 HUD 距離小，UI 才不會被切掉")]
    public float nearClipPlane = 0.05f;

    [Header("陀螺儀轉頭")]
    [Tooltip("勾選：用手機陀螺儀控制視角（沒有陀螺儀的裝置會自動改回右搖桿）。遊戲中可用手把 R3／鍵盤 G 切換")]
    public bool useGyro = true;
    [Tooltip("勾選：記住玩家在遊戲中切換的設定，下次開遊戲沿用（會覆蓋上面的預設值）")]
    public bool rememberGyroSetting = true;
    [Tooltip("勾選：允許在遊戲中用手把 R3／鍵盤 G 開關陀螺儀")]
    public bool allowToggleInGame = true;
    [Tooltip("切換時畫面提示顯示幾秒")]
    public float toastDuration = 1.5f;
    [Tooltip("提示文字的字型（留空用 TMP 預設字型。預設字型沒有中文，所以提示是英文）")]
    public TMP_FontAsset toastFont;

    [Header("HUD（UI 轉到眼前）")]
    [Tooltip("勾選：把 Screen Space 的 Canvas 自動轉成 World Space 放在眼前")]
    public bool convertScreenSpaceUI = true;
    [Tooltip("UI 離眼睛多遠（公尺）。太近眼睛會累，太遠會被牆壁或槍擋住")]
    public float hudDistance = 0.5f;
    [Tooltip("UI 寬度佔單眼視野的比例（Cardboard 鏡片邊緣會糊，建議 0.6 ~ 0.8）")]
    [Range(0.3f, 1f)]
    public float hudScale = 0.7f;

    /// <summary>目前是否在 VR 雙畫面模式</summary>
    public bool IsVRActive { get; private set; }

    /// <summary>是否由陀螺儀控制轉頭（PlayerController 會參考）</summary>
    public bool IsHeadTracking => IsVRActive && useGyro && gyroAvailable && !needRecenter;

    /// <summary>陀螺儀設定目前是否開啟（不代表裝置一定有陀螺儀）</summary>
    public bool GyroEnabled => useGyro;

    private const string GyroPrefKey = "VR_UseGyro";

    /// <summary>陀螺儀頭部旋轉（相對於玩家身體，已扣掉 Recenter 的偏移）</summary>
    public Quaternion HeadRotation
    {
        get
        {
            if (!IsHeadTracking) return Quaternion.identity;
            return Quaternion.Euler(0f, -recenterYaw, 0f) * ReadGyro();
        }
    }

    private Camera leftEye;
    private Camera rightEye;
    private bool gyroAvailable;
    private float recenterYaw;
    private bool needRecenter = true;

    private readonly List<Canvas> hudCanvases = new List<Canvas>();
    private readonly Dictionary<Canvas, Vector2> hudSizes = new Dictionary<Canvas, Vector2>();
    private float nextCanvasScan;

    private TextMeshProUGUI toastText;
    private float toastHideTime;

    void Awake()
    {
        leftEye = GetComponent<Camera>();
    }

    void Start()
    {
        IsVRActive = enableVR && (!onlyOnMobile || Application.isMobilePlatform);
        if (!IsVRActive) return;

        // VR 一定要橫向（左側朝下，陀螺儀換算也是以這個方向為準），而且不能自動休眠
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        if (rememberGyroSetting && PlayerPrefs.HasKey(GyroPrefKey))
        {
            useGyro = PlayerPrefs.GetInt(GyroPrefKey) == 1;
        }

        gyroAvailable = SystemInfo.supportsGyroscope;
        if (gyroAvailable)
        {
            Input.gyro.updateInterval = 0.0167f;
            Input.gyro.enabled = useGyro;
        }
        needRecenter = true;

        BuildToast();

        if (leftEye.nearClipPlane > nearClipPlane) leftEye.nearClipPlane = nearClipPlane;

        CreateRightEye();
        ApplyViewports();
        ScanCanvases();
    }

    void OnDestroy()
    {
        if (rightEye != null) Destroy(rightEye.gameObject);
    }

    void CreateRightEye()
    {
        GameObject go = new GameObject("RightEye");
        go.transform.SetParent(transform, false);
        // 左眼就是原本的攝影機，右眼往右偏一個眼距
        go.transform.localPosition = new Vector3(eyeSeparation, 0f, 0f);
        go.transform.localRotation = Quaternion.identity;

        rightEye = go.AddComponent<Camera>();
        rightEye.CopyFrom(leftEye);
        rightEye.targetTexture = null;

        // URP 的額外設定（後製、反鋸齒、陰影）也複製過去，兩眼畫面才會一致
        UniversalAdditionalCameraData src = leftEye.GetUniversalAdditionalCameraData();
        UniversalAdditionalCameraData dst = rightEye.GetUniversalAdditionalCameraData();
        if (src != null && dst != null)
        {
            dst.renderPostProcessing = src.renderPostProcessing;
            dst.antialiasing = src.antialiasing;
            dst.antialiasingQuality = src.antialiasingQuality;
            dst.renderShadows = src.renderShadows;
            dst.volumeLayerMask = src.volumeLayerMask;
        }
    }

    void ApplyViewports()
    {
        leftEye.rect = new Rect(0f, 0f, 0.5f, 1f);
        rightEye.rect = new Rect(0.5f, 0f, 0.5f, 1f);
    }

    void Update()
    {
        if (!IsVRActive) return;

        // 手把 Start / Menu 鍵：把現在看的方向設為正前方
        if (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame)
        {
            Recenter();
        }

        // 手把 R3／鍵盤 G：開關陀螺儀
        if (allowToggleInGame)
        {
            bool togglePressed =
                (Gamepad.current != null && Gamepad.current.rightStickButton.wasPressedThisFrame) ||
                (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame);
            if (togglePressed) SetGyroEnabled(!useGyro);
        }

        // 陀螺儀剛啟動的前幾幀可能還是 0，等有數值再校正
        if (needRecenter && useGyro && gyroAvailable && Input.gyro.attitude != Quaternion.identity)
        {
            Recenter();
        }

        if (toastText != null && toastText.enabled && Time.unscaledTime >= toastHideTime)
        {
            toastText.enabled = false;
        }
    }

    /// <summary>開關陀螺儀（也可以從設定選單的按鈕呼叫）</summary>
    public void SetGyroEnabled(bool on)
    {
        useGyro = on;

        if (rememberGyroSetting)
        {
            PlayerPrefs.SetInt(GyroPrefKey, on ? 1 : 0);
            PlayerPrefs.Save();
        }

        if (gyroAvailable)
        {
            Input.gyro.enabled = on;
            // 重新開啟時，以「現在看的方向」當正前方，畫面才不會突然轉一圈
            if (on) needRecenter = true;
        }

        if (!gyroAvailable)
            ShowToast(on ? "GYRO: ON  (no gyroscope on this device)" : "GYRO: OFF");
        else
            ShowToast(on ? "GYRO: ON" : "GYRO: OFF  (right stick look)");
    }

    void ShowToast(string message)
    {
        if (toastText == null) return;
        toastText.text = message;
        toastText.enabled = true;
        toastHideTime = Time.unscaledTime + toastDuration;
    }

    // 畫面中央偏上的提示文字（Screen Space，會被下面的 HUD 轉換一起搬到眼前）
    void BuildToast()
    {
        GameObject canvasObj = new GameObject("VRToastCanvas", typeof(RectTransform));
        canvasObj.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        UnityEngine.UI.CanvasScaler scaler = canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject textObj = new GameObject("Toast", typeof(RectTransform));
        textObj.layer = canvasObj.layer;
        RectTransform rect = textObj.GetComponent<RectTransform>();
        rect.SetParent(canvasObj.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, 200f);
        rect.sizeDelta = new Vector2(1400f, 120f);

        toastText = textObj.AddComponent<TextMeshProUGUI>();
        if (toastFont != null) toastText.font = toastFont;
        toastText.alignment = TextAlignmentOptions.Center;
        toastText.fontSize = 56f;
        toastText.color = Color.white;
        toastText.outlineWidth = 0.2f;
        toastText.outlineColor = Color.black;
        toastText.raycastTarget = false;
        toastText.enabled = false;
    }

    void LateUpdate()
    {
        if (!IsVRActive) return;

        SyncRightEye();

        if (convertScreenSpaceUI)
        {
            if (Time.unscaledTime >= nextCanvasScan) ScanCanvases();
            UpdateHudCanvases();
        }
    }

    /// <summary>把目前面對的方向設為正前方</summary>
    public void Recenter()
    {
        if (!gyroAvailable) return;
        recenterYaw = ReadGyro().eulerAngles.y;
        needRecenter = false;
    }

    // Android / iOS 陀螺儀座標（右手座標）換算成 Unity 座標（左手座標），以橫向（左側朝下）為準
    Quaternion ReadGyro()
    {
        Quaternion a = Input.gyro.attitude;
        return Quaternion.Euler(90f, 0f, 0f) * new Quaternion(a.x, a.y, -a.z, -a.w);
    }

    // 狙擊鏡會改 FOV、死亡時會關掉攝影機，右眼要跟著左眼
    void SyncRightEye()
    {
        if (rightEye == null) return;

        rightEye.enabled = leftEye.enabled;
        rightEye.fieldOfView = leftEye.fieldOfView;
        rightEye.cullingMask = leftEye.cullingMask;
        rightEye.clearFlags = leftEye.clearFlags;
        rightEye.backgroundColor = leftEye.backgroundColor;
        rightEye.nearClipPlane = leftEye.nearClipPlane;
        rightEye.farClipPlane = leftEye.farClipPlane;

        // 其他腳本（例如切換鏡頭）如果改了 rect，再改回左半邊
        if (leftEye.rect.width > 0.5f) ApplyViewports();
    }

    // ---------------- HUD ----------------

    // 找出所有 Screen Space 的 Canvas（包含之後才動態產生的，例如受傷特效、自爆殭屍警示）
    void ScanCanvases()
    {
        nextCanvasScan = Time.unscaledTime + 0.5f;
        if (!convertScreenSpaceUI) return;

        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
        {
            if (c == null || !c.isRootCanvas) continue;
            if (c.renderMode == RenderMode.WorldSpace) continue;
            ConvertCanvas(c);
        }
    }

    void ConvertCanvas(Canvas canvas)
    {
        // 參考解析度：有 CanvasScaler 就用它的設定，沒有就用 1920x1080
        Vector2 size = new Vector2(1920f, 1080f);
        UnityEngine.UI.CanvasScaler scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
        if (scaler != null && scaler.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize)
        {
            size = scaler.referenceResolution;
        }

        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = leftEye;

        RectTransform rt = (RectTransform)canvas.transform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;

        // 攝影機要看得到 UI 所在的 Layer
        leftEye.cullingMask |= 1 << canvas.gameObject.layer;

        hudCanvases.Add(canvas);
        hudSizes[canvas] = size;
    }

    // 每幀把 HUD 擺到兩眼中間的正前方，大小配合目前的 FOV
    void UpdateHudCanvases()
    {
        Transform head = leftEye.transform;
        Vector3 center = head.position + head.right * (eyeSeparation * 0.5f) + head.forward * hudDistance;

        // 單眼的水平視野寬度（在 hudDistance 的距離上）
        float halfV = Mathf.Tan(leftEye.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float viewWidth = 2f * hudDistance * halfV * leftEye.aspect;

        for (int i = hudCanvases.Count - 1; i >= 0; i--)
        {
            Canvas c = hudCanvases[i];
            if (c == null)
            {
                hudCanvases.RemoveAt(i);
                continue;
            }

            Vector2 size = hudSizes[c];
            float worldScale = viewWidth * hudScale / size.x;

            Transform t = c.transform;
            t.SetPositionAndRotation(center, head.rotation);

            Vector3 parentScale = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(
                worldScale / SafeDiv(parentScale.x),
                worldScale / SafeDiv(parentScale.y),
                worldScale / SafeDiv(parentScale.z));
        }
    }

    static float SafeDiv(float v)
    {
        return Mathf.Abs(v) < 0.0001f ? 1f : v;
    }
}
