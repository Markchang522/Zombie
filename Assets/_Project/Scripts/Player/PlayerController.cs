using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float movementSpeed = 5f;
    [Tooltip("左搖桿死區門檻，避免輕微偏移導致角色自己走動")]
    public float moveDeadzone = 0.15f;

    [Header("Sprint Settings（跑步）")]
    [Tooltip("跑步時速度是走路的幾倍")]
    public float sprintMultiplier = 1.8f;
    [Tooltip("鍵盤左 Shift — 勾選：按一下開始跑，跑步中再按一下取消（停下來或不再往前走也會取消）。不勾：按住才跑")]
    public bool keyboardSprintToggle = true;
    [Tooltip("手把 L3 — 勾選：按一下開始跑、再按一下取消。不勾：按住 L3 才跑，放開就停")]
    public bool gamepadSprintToggle = false;
    [Tooltip("只有往前推（左搖桿 / W）才能跑，往旁邊或往後走不會加速")]
    public bool sprintForwardOnly = true;
    [Tooltip("跑步時腳步聲的間隔會乘上這個數值（越小腳步越快）")]
    public float sprintStepIntervalMultiplier = 0.6f;

    [Header("Camera Look Settings")]
    [Tooltip("將第一人稱攝影機（Main Camera）拖曳到此欄位")]
    public Transform cameraTransform;
    [Tooltip("右搖桿轉向速度（度 / 秒）")]
    public float lookSensitivity = 180f;
    [Tooltip("右搖桿死區門檻")]
    public float lookDeadzone = 0.15f;
    [Tooltip("滑鼠靈敏度（每移動 1 像素轉幾度，建議 0.05 ~ 0.3）")]
    public float mouseSensitivity = 0.1f;
    [Tooltip("是否反轉上下視角（勾選後往上推會低頭）")]
    public bool invertY = false;

    [Header("Gravity & Ground Check")]
    [Tooltip("重力加速度，預設為 -9.81")]
    public float gravity = -9.81f;
    [Tooltip("將玩家腳底的 GroundCheck 空物件拖曳到此欄位")]
    public Transform groundCheck;
    [Tooltip("勾選要視為地面的 Layer（例如 Ground）")]
    public LayerMask groundMask;
    [Tooltip("腳底偵測球體的半徑")]
    public float groundDistance = 0.4f;

    [Header("Jump Settings")]
    [Tooltip("跳躍高度／力道，教學中調整為 1.5 左右")]
    public float jumpForce = 1.5f;

    [Header("Footsteps")]
    [Tooltip("左腳 AudioSource 元件")]
    public AudioSource leftFootAudioSource;
    [Tooltip("右腳 AudioSource 元件")]
    public AudioSource rightFootAudioSource;
    [Tooltip("腳步音效片段陣列（可放入多個音效隨機播放）")]
    public AudioClip[] footstepSounds;
    [Tooltip("每次腳步聲的時間間隔（秒）")]
    public float stepInterval = 0.5f;

    private CharacterController controller;
    private Vector3 velocity;
    private Vector2 moveInput;
    private bool isGrounded;
    private float xRotation = 0f;
    private float nextFootstepTime = 0f;
    private bool isLeftFootstep = true;
    private bool sprintLatched = false;
    private VRStereoRig vrRig; // 攝影機上有掛 VRStereoRig 時，改用陀螺儀轉頭
    private bool wasHeadTracking = false;

    /// <summary>目前是否在跑步（其他腳本可讀取，例如跑步時不能開鏡）</summary>
    public bool IsSprinting { get; private set; }

    void Start()
    {
        controller = GetComponent<CharacterController>();

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (cameraTransform != null)
        {
            vrRig = cameraTransform.GetComponent<VRStereoRig>();
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void OnDisable()
    {
        // 死亡等被停用時，復活後不要還在跑
        IsSprinting = false;
        sprintLatched = false;
    }

    /// <summary>後座力用（WeaponAimRecoil 呼叫）：視角往上 up 度、往右 side 度</summary>
    public void AddRecoil(float up, float side)
    {
        xRotation = Mathf.Clamp(xRotation - up, -90f, 90f);
        transform.Rotate(Vector3.up * side);
    }

    void CheckGround()
    {
        if (groundCheck == null) return;

        isGrounded = Physics.CheckSphere(groundCheck.position, groundDistance, groundMask);

        // 踩在地面且垂直速度小於 0 時，給予一個小的負值讓角色穩穩貼合地面
        if (isGrounded && velocity.y < 0f)
        {
            velocity.y = -2f;
        }
    }

    void HandleMovement()
    {
        moveInput = Vector2.zero;

        // 1. 讀取手把左搖桿（前後左右移動）
        if (Gamepad.current != null)
        {
            Vector2 stick = Gamepad.current.leftStick.ReadValue();
            if (stick.magnitude > moveDeadzone)
            {
                moveInput = stick;
            }
        }

        // 2. 鍵盤 WASD / 方向鍵
        if (Keyboard.current != null)
        {
            float x = 0f;
            float y = 0f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) y -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) y += 1f;

            if (x != 0f || y != 0f)
            {
                moveInput = new Vector2(x, y);
            }
        }

        UpdateSprint();

        if (controller == null) return;

        Vector3 forward = transform.forward;
        Vector3 right = transform.right;

        // VR：往「頭看的方向」走，而不是身體的方向
        if (vrRig != null && vrRig.IsHeadTracking && cameraTransform != null)
        {
            Vector3 headForward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
            if (headForward.sqrMagnitude > 0.0001f)
            {
                forward = headForward.normalized;
                right = Vector3.Cross(Vector3.up, forward);
            }
        }

        Vector3 movement = right * moveInput.x + forward * moveInput.y;
        movement.y = 0f;

        if (movement.magnitude > 1f)
        {
            movement.Normalize();
        }

        float speed = movementSpeed * (IsSprinting ? sprintMultiplier : 1f);
        controller.Move(movement * speed * Time.deltaTime);
    }

    // 跑步：鍵盤左 Shift／手把 L3（左搖桿按下去）
    void UpdateSprint()
    {
        bool movingForward = sprintForwardOnly ? moveInput.y > 0.5f : moveInput.magnitude > 0.1f;

        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        // 切換式：按一下開始跑，跑步中再按一下取消
        bool togglePressed =
            (keyboardSprintToggle && kb != null && kb.leftShiftKey.wasPressedThisFrame) ||
            (gamepadSprintToggle && pad != null && pad.leftStickButton.wasPressedThisFrame);
        if (togglePressed) sprintLatched = !sprintLatched;

        // 停下來或不再往前走，就自動取消
        if (!movingForward) sprintLatched = false;

        // 按住式：按著才跑，放開就停
        bool held =
            (!keyboardSprintToggle && kb != null && kb.leftShiftKey.isPressed) ||
            (!gamepadSprintToggle && pad != null && pad.leftStickButton.isPressed);

        IsSprinting = sprintLatched || (movingForward && held);

        // 用按住式跑步時，把切換狀態清掉，放開後才不會繼續跑
        if (held) sprintLatched = false;
    }

    void HandleLook()
    {
        if (cameraTransform == null) return;

        // 遊戲中關掉陀螺儀時：把頭目前的方向交給身體與右搖桿，畫面才不會突然跳回去
        bool headTracking = vrRig != null && vrRig.IsHeadTracking;
        if (wasHeadTracking && !headTracking)
        {
            Vector3 head = cameraTransform.localEulerAngles;
            transform.Rotate(Vector3.up * head.y);
            float pitch = head.x > 180f ? head.x - 360f : head.x;
            xRotation = Mathf.Clamp(pitch, -90f, 90f);
        }
        wasHeadTracking = headTracking;

        float yaw = 0f;
        float pitchDelta = 0f;

        // 1. 手把右搖桿（單位：度 / 秒，所以要乘 deltaTime）
        if (Gamepad.current != null)
        {
            Vector2 stick = Gamepad.current.rightStick.ReadValue();
            if (stick.magnitude > lookDeadzone)
            {
                yaw += stick.x * lookSensitivity * Time.deltaTime;
                pitchDelta += stick.y * lookSensitivity * Time.deltaTime;
            }
        }

        // 2. 滑鼠（delta 本身就是這一幀的位移，不能再乘 deltaTime）
        //    只有游標被鎖定時才轉動視角，避免在選單／死亡畫面時鏡頭亂轉
        if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();
            yaw += mouseDelta.x * mouseSensitivity;
            pitchDelta += mouseDelta.y * mouseSensitivity;
        }

        // 左右轉向：旋轉玩家本體（Y 軸），讓 transform.forward 跟著轉
        transform.Rotate(Vector3.up * yaw);

        // VR：上下左右看都交給陀螺儀，右搖桿只負責左右轉身（坐著玩也能轉向後方）
        if (headTracking)
        {
            cameraTransform.localRotation = vrRig.HeadRotation;
            return;
        }

        // 上下轉向：只旋轉攝影機（X 軸），並限制在 -90 到 +90 度之間
        if (invertY)
        {
            xRotation += pitchDelta;
        }
        else
        {
            xRotation -= pitchDelta;
        }

        xRotation = Mathf.Clamp(xRotation, -90f, 90f);
        cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }

    void HandleFootsteps()
    {
        if (!isGrounded) return;
        if (moveInput.magnitude <= 0.1f) return;
        if (Time.time < nextFootstepTime) return;

        PlayFootstepSound();
        nextFootstepTime = Time.time + stepInterval * (IsSprinting ? sprintStepIntervalMultiplier : 1f);
    }

    void PlayFootstepSound()
    {
        if (footstepSounds == null || footstepSounds.Length == 0) return;

        int index = Random.Range(0, footstepSounds.Length);
        AudioClip footstepClip = footstepSounds[index];
        if (footstepClip == null) return;

        if (isLeftFootstep)
        {
            if (leftFootAudioSource != null)
            {
                leftFootAudioSource.PlayOneShot(footstepClip);
            }
        }
        else
        {
            if (rightFootAudioSource != null)
            {
                rightFootAudioSource.PlayOneShot(footstepClip);
            }
        }

        isLeftFootstep = !isLeftFootstep;
    }

    void HandleJump()
    {
        bool jumpPressed = false;

        // 1. 手把南向鍵（Xbox 的 A 鍵 / PlayStation 的 Cross ✕ 鍵）剛按下的那一幀
        if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
        {
            jumpPressed = true;
        }

        // 2. 鍵盤 Space 鍵
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            jumpPressed = true;
        }

        if (jumpPressed && isGrounded)
        {
            velocity.y = Mathf.Sqrt(jumpForce * -2f * gravity);
        }
    }

    void HandleGravity()
    {
        if (controller == null) return;

        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }

    void Update()
    {
        CheckGround();
        HandleMovement();
        HandleLook();
        HandleFootsteps();
        HandleJump();
        HandleGravity();
    }
}