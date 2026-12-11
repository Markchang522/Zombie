using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 玩家死亡、等待復活時使用的自由移動攝影機。
/// 由 GameOverManager 呼叫 Begin() / End()，場景不需要另外設定（沒指定時會自動產生）。
///
/// 手把：左搖桿移動、右搖桿轉視角、RT 上升、LT 下降、按下左搖桿（L3）加速
/// 鍵鼠：WASD 移動、滑鼠轉視角、E / Space 上升、Q / Ctrl 下降、Shift 加速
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

    private Camera cam;
    private AudioListener listener;
    private Camera playerCamera;
    private AudioListener playerListener;
    private Vector3 startPosition;
    private float yaw;
    private float pitch;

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

        HandleLook();
        HandleMove();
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
