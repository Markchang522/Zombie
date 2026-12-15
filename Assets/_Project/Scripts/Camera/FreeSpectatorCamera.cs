using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 玩家死亡、等待復活時使用的自由移動攝影機。
/// 由 GameOverManager 呼叫 Begin() / End()，場景不需要另外設定（沒指定時會自動產生）。
///
/// 手把：左搖桿移動、右搖桿轉視角、RT 上升、LT 下降、按下左搖桿（L3）加速
/// 鍵鼠：WASD 移動、滑鼠轉視角、E / Space 上升、Q / Ctrl 下降、Shift 加速
///
/// 死亡時的鏡頭跟活著時有明顯區別：
/// 1. 開頭有一段「靈魂出竅」：鏡頭往後上方飄起並低頭看著倒下的位置，之後才能自由移動
/// 2. 畫面變成灰白、四周暗紅色暗角（URP 後製，自動產生，不用設定）
/// </summary>
[RequireComponent(typeof(Camera))]
public class FreeSpectatorCamera : MonoBehaviour
{
    [Header("Movement")]
    [Tooltip("移動速度（公尺 / 秒）")]
    public float moveSpeed = 40f;
    [Tooltip("上升／下降速度（公尺 / 秒）")]
    public float verticalSpeed = 30f;
    [Tooltip("按住加速鍵時的速度倍率")]
    public float fastMultiplier = 3f;

    [Header("Look")]
    [Tooltip("右搖桿轉向速度（度 / 秒）")]
    public float lookSensitivity = 120f;
    [Tooltip("滑鼠靈敏度（每移動 1 像素轉幾度）")]
    public float mouseSensitivity = 0.1f;
    [Tooltip("搖桿死區")]
    public float stickDeadzone = 0.15f;
    public bool invertY = false;

    [Header("Limits")]
    [Tooltip("離地面（Terrain）最少要多高，避免鑽到地底")]
    public float minHeightAboveGround = 5f;
    [Tooltip("最多能離死亡位置多遠（水平距離），0 = 不限制")]
    public float maxDistanceFromStart = 400f;
    [Tooltip("最高能飛到比死亡位置高多少")]
    public float maxHeightAboveStart = 200f;

    [Header("Death Intro（死亡開場鏡頭）")]
    [Tooltip("勾選：死亡時鏡頭先往後上方飄起、看著倒下的位置，結束後才能自由移動")]
    public bool playDeathIntro = true;
    [Tooltip("飄起來要花多久（秒）")]
    public float introDuration = 1.8f;
    [Tooltip("往上飄多高")]
    public float introRise = 25f;
    [Tooltip("往後退多遠")]
    public float introBack = 20f;
    [Tooltip("飄起來時鏡頭左右傾斜的角度（像倒下去的感覺），結束時回正")]
    public float introRoll = 25f;
    [Tooltip("倒下的位置在鏡頭往下多少（大約是玩家眼睛到腳底的高度）")]
    public float eyeHeight = 2f;

    [Header("Death Look（死亡畫面色調）")]
    [Tooltip("勾選：死亡時畫面變灰、四周暗紅，跟活著時區分")]
    public bool useDeathLook = true;
    [Tooltip("飽和度（-100 = 完全黑白）")]
    [Range(-100f, 0f)] public float deathSaturation = -85f;
    [Tooltip("整體色調（稍微偏紅）")]
    public Color deathColorFilter = new Color(1f, 0.85f, 0.85f, 1f);
    [Tooltip("曝光（負數變暗）")]
    public float deathExposure = -0.4f;
    public Color deathVignetteColor = new Color(0.35f, 0f, 0f, 1f);
    [Range(0f, 1f)] public float deathVignetteIntensity = 0.5f;
    [Tooltip("色調淡入的時間（秒）")]
    public float deathLookFadeTime = 1f;

    [Header("Free Move Look（開場鏡頭結束、可以移動後的色調，比剛死時白一點）")]
    [Tooltip("可以移動後的曝光（比 Death Exposure 高 = 比較亮、比較白）")]
    public float freeMoveExposure = 0.25f;
    [Tooltip("可以移動後的對比（越低畫面越灰白）")]
    public float freeMoveContrast = -10f;
    [Tooltip("可以移動後的暗角強度（越低四周越不暗）")]
    [Range(0f, 1f)] public float freeMoveVignetteIntensity = 0.3f;
    [Tooltip("從剛死的色調轉成可以移動後色調的時間（秒）")]
    public float freeMoveLookFadeTime = 1f;

    private Camera cam;
    private AudioListener listener;
    private Camera playerCamera;
    private AudioListener playerListener;
    private Vector3 startPosition;
    private float yaw;
    private float pitch;
    private Volume deathVolume;
    private ColorAdjustments deathColor;
    private Vignette deathVignette;
    private float freeMoveTimer;
    private float lookTimer;
    private float introTimer;
    private Vector3 introFrom;
    private Vector3 introTo;
    private Quaternion introFromRot;
    private Quaternion introToRot;
    private float introRollSign = 1f;

    public bool IsActive { get; private set; }

    void Awake()
    {
        cam = GetComponent<Camera>();
        listener = GetComponent<AudioListener>();
        if (listener == null) listener = gameObject.AddComponent<AudioListener>();
    }

    // 從玩家攝影機目前的位置開始自由移動
    public void Begin(Camera source)
    {
        if (cam == null) Awake();
        if (source == null) return;

        playerCamera = source;

        // 複製畫面設定（視野、遠近裁切、圖層、後製效果），畫面看起來才會跟遊戲中一樣
        cam.CopyFrom(source);
        cam.targetTexture = null;
        UniversalAdditionalCameraData sourceData = source.GetComponent<UniversalAdditionalCameraData>();
        if (sourceData != null)
        {
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = sourceData.renderPostProcessing;
            data.antialiasing = sourceData.antialiasing;
            data.renderShadows = sourceData.renderShadows;
            data.volumeLayerMask = sourceData.volumeLayerMask;
        }

        transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        startPosition = transform.position;

        Vector3 euler = transform.eulerAngles;
        yaw = euler.y;
        pitch = euler.x > 180f ? euler.x - 360f : euler.x;
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f); // 拿掉 roll

        SetupDeathIntro();
        SetupDeathLook();

        // 關掉玩家的攝影機與收音，改用這一台
        playerCamera.enabled = false;
        playerListener = playerCamera.GetComponent<AudioListener>();
        if (playerListener != null) playerListener.enabled = false;

        gameObject.SetActive(true);
        IsActive = true;
    }

    // 還原回玩家攝影機
    public void End()
    {
        if (!IsActive) return;
        IsActive = false;

        if (playerCamera != null) playerCamera.enabled = true;
        if (playerListener != null) playerListener.enabled = true;

        gameObject.SetActive(false);
    }

    void Update()
    {
        if (!IsActive) return;

        UpdateDeathLook();

        if (introTimer < introDuration && playDeathIntro)
        {
            UpdateDeathIntro();
            return; // 開場鏡頭播完前不能操作
        }

        HandleLook();
        HandleMove();
    }

    // ---------------- 死亡開場鏡頭 ----------------

    void SetupDeathIntro()
    {
        introTimer = playDeathIntro ? 0f : introDuration;
        if (!playDeathIntro) return;

        Vector3 deathSpot = transform.position - Vector3.up * eyeHeight;
        Vector3 back = Vector3.ProjectOnPlane(-transform.forward, Vector3.up);
        if (back.sqrMagnitude < 0.001f) back = -Vector3.forward;
        back.Normalize();

        introFrom = transform.position;
        introTo = ClampPosition(deathSpot + back * introBack + Vector3.up * introRise);
        introFromRot = transform.rotation;
        introToRot = Quaternion.LookRotation(deathSpot - introTo, Vector3.up);
        introRollSign = Random.value < 0.5f ? -1f : 1f;
    }

    void UpdateDeathIntro()
    {
        introTimer += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(introTimer / introDuration);
        float eased = 1f - Mathf.Pow(1f - t, 3f); // 一開始快，最後慢慢停下

        transform.position = Vector3.Lerp(introFrom, introTo, eased);

        // 前半段往一邊傾斜（像倒下），後半段慢慢回正
        float roll = introRoll * introRollSign * Mathf.Sin(t * Mathf.PI);
        transform.rotation = Quaternion.Slerp(introFromRot, introToRot, eased) * Quaternion.Euler(0f, 0f, roll);

        if (t >= 1f)
        {
            // 交給自由移動，從現在的朝向開始
            Vector3 euler = introToRot.eulerAngles;
            yaw = euler.y;
            pitch = euler.x > 180f ? euler.x - 360f : euler.x;
            pitch = Mathf.Clamp(pitch, -89f, 89f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }

    // ---------------- 死亡畫面色調 ----------------

    void SetupDeathLook()
    {
        lookTimer = 0f;
        freeMoveTimer = 0f;
        if (!useDeathLook) return;

        if (deathVolume == null)
        {
            GameObject volumeObj = new GameObject("DeathLookVolume");
            volumeObj.transform.SetParent(transform, false); // 跟著這台攝影機開關
            volumeObj.layer = gameObject.layer;

            deathVolume = volumeObj.AddComponent<Volume>();
            deathVolume.isGlobal = true;
            deathVolume.priority = 100f; // 蓋過場景原本的後製
            deathVolume.weight = 0f;

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            ColorAdjustments color = deathColor = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(deathSaturation);
            color.colorFilter.Override(deathColorFilter);
            color.postExposure.Override(deathExposure);
            color.contrast.Override(15f);

            Vignette vignette = deathVignette = profile.Add<Vignette>(true);
            vignette.color.Override(deathVignetteColor);
            vignette.intensity.Override(deathVignetteIntensity);
            vignette.smoothness.Override(0.6f);

            deathVolume.sharedProfile = profile;
        }

        // 這台攝影機要開後製，而且要看得到這個 Volume 的圖層
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.volumeLayerMask |= 1 << deathVolume.gameObject.layer;
    }

    void UpdateDeathLook()
    {
        if (deathVolume == null) return;
        lookTimer += Time.unscaledDeltaTime;
        deathVolume.weight = deathLookFadeTime > 0f ? Mathf.Clamp01(lookTimer / deathLookFadeTime) : 1f;

        // 開場鏡頭播完、可以移動後，慢慢變亮變白一點
        bool canMove = !playDeathIntro || introTimer >= introDuration;
        if (canMove) freeMoveTimer += Time.unscaledDeltaTime;
        float t = !canMove ? 0f : (freeMoveLookFadeTime > 0f ? Mathf.Clamp01(freeMoveTimer / freeMoveLookFadeTime) : 1f);
        t = Mathf.SmoothStep(0f, 1f, t);

        if (deathColor != null)
        {
            deathColor.postExposure.value = Mathf.Lerp(deathExposure, freeMoveExposure, t);
            deathColor.contrast.value = Mathf.Lerp(15f, freeMoveContrast, t);
        }
        if (deathVignette != null)
        {
            deathVignette.intensity.value = Mathf.Lerp(deathVignetteIntensity, freeMoveVignetteIntensity, t);
        }
    }

    void HandleLook()
    {
        float yawDelta = 0f;
        float pitchDelta = 0f;

        if (Gamepad.current != null)
        {
            Vector2 stick = Gamepad.current.rightStick.ReadValue();
            if (stick.magnitude > stickDeadzone)
            {
                yawDelta += stick.x * lookSensitivity * Time.unscaledDeltaTime;
                pitchDelta += stick.y * lookSensitivity * Time.unscaledDeltaTime;
            }
        }

        if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 mouse = Mouse.current.delta.ReadValue();
            yawDelta += mouse.x * mouseSensitivity;
            pitchDelta += mouse.y * mouseSensitivity;
        }

        yaw += yawDelta;
        pitch += invertY ? pitchDelta : -pitchDelta;
        pitch = Mathf.Clamp(pitch, -89f, 89f);
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    void HandleMove()
    {
        Vector2 move = Vector2.zero;
        float vertical = 0f;
        bool fast = false;

        Gamepad pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 stick = pad.leftStick.ReadValue();
            if (stick.magnitude > stickDeadzone) move += stick;
            vertical += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            fast |= pad.leftStickButton.isPressed;
        }

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.isPressed) move.y += 1f;
            if (kb.sKey.isPressed) move.y -= 1f;
            if (kb.dKey.isPressed) move.x += 1f;
            if (kb.aKey.isPressed) move.x -= 1f;
            if (kb.eKey.isPressed || kb.spaceKey.isPressed) vertical += 1f;
            if (kb.qKey.isPressed || kb.leftCtrlKey.isPressed) vertical -= 1f;
            fast |= kb.leftShiftKey.isPressed;
        }

        move = Vector2.ClampMagnitude(move, 1f);
        vertical = Mathf.Clamp(vertical, -1f, 1f);
        float multiplier = fast ? fastMultiplier : 1f;
        float dt = Time.unscaledDeltaTime;

        // 往鏡頭看的方向飛（往上看往前推就會往上飛）
        Vector3 position = transform.position;
        position += (transform.forward * move.y + transform.right * move.x) * moveSpeed * multiplier * dt;
        position += Vector3.up * vertical * verticalSpeed * multiplier * dt;

        transform.position = ClampPosition(position);
    }

    Vector3 ClampPosition(Vector3 position)
    {
        if (maxDistanceFromStart > 0f)
        {
            Vector3 offset = position - startPosition;
            Vector2 flat = Vector2.ClampMagnitude(new Vector2(offset.x, offset.z), maxDistanceFromStart);
            position.x = startPosition.x + flat.x;
            position.z = startPosition.z + flat.y;
        }

        position.y = Mathf.Min(position.y, startPosition.y + maxHeightAboveStart);

        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null)
        {
            float ground = terrain.SampleHeight(position) + terrain.transform.position.y;
            position.y = Mathf.Max(position.y, ground + minHeightAboveGround);
        }

        return position;
    }
}
