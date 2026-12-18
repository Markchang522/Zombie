using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 槍械後座力 + 一般開鏡（瞄準）。
/// 後座力：每開一槍視角往上跳、左右微晃，槍身往後頂；停火後視角慢慢回來一部分。
/// 開鏡：按住滑鼠右鍵（手把 LT）畫面放大、槍移到畫面中間、視角變慢、後座力變小。
/// M82 用原本的 SniperScope 開鏡，這裡只負責後座力（enableAim 取消勾選）。
/// 用選單 Tools > 加上後座力與開鏡 產生。
/// </summary>
[RequireComponent(typeof(ShootingController))]
public class WeaponAimRecoil : MonoBehaviour
{
    [Header("Recoil（後座力）")]
    [Tooltip("每發子彈視角往上跳幾度")]
    public float recoilUp = 0.6f;
    [Tooltip("每發子彈視角左右隨機晃幾度")]
    public float recoilSide = 0.2f;
    [Tooltip("後座力跳上去的速度，越大越瞬間")]
    public float recoilSnap = 25f;
    [Tooltip("停火後視角回來的比例（0 = 不回來，1 = 完全回到原位）")]
    [Range(0f, 1f)]
    public float recoverAmount = 0.6f;
    [Tooltip("停火多久後開始回正（秒）")]
    public float recoverDelay = 0.1f;
    [Tooltip("回正速度")]
    public float recoverSpeed = 6f;

    [Header("Gun Kick（槍身後頂）")]
    [Tooltip("每發槍身往後退多少（公尺）")]
    public float kickBack = 0.03f;
    [Tooltip("每發槍口往上抬幾度")]
    public float kickRotation = 3f;
    [Tooltip("槍身回到原位的速度")]
    public float kickReturnSpeed = 14f;

    [Header("Aim（開鏡）")]
    [Tooltip("取消勾選就不能開鏡（M82 用狙擊鏡，所以不勾）")]
    public bool enableAim = true;
    [Tooltip("開鏡時的視野角度，數字越小放越大（平常是 60）")]
    [Range(10f, 60f)]
    public float aimFov = 40f;
    [Tooltip("開鏡時槍移動多少（本地座標）。槍沒有對到畫面中間就調這個")]
    public Vector3 aimPositionOffset = new Vector3(-0.08f, 0.03f, 0f);
    [Tooltip("開鏡動作的速度")]
    public float aimSpeed = 12f;
    [Tooltip("開鏡時視角靈敏度倍率")]
    [Range(0.1f, 1f)]
    public float aimSensitivity = 0.6f;
    [Tooltip("開鏡時後座力剩幾成")]
    [Range(0f, 1f)]
    public float aimRecoilMultiplier = 0.5f;

    private const float TriggerThreshold = 0.5f;

    private ShootingController gun;
    private SniperScope scope;
    private PlayerController player;
    private Camera cam;

    private Vector3 basePosition;
    private Quaternion baseRotation;

    private float pendingUp;
    private float pendingSide;
    private float recoverable;
    private float lastShotTime = -10f;

    private float kickPos;
    private float kickRot;

    private bool isAiming;
    private float aimBlend;
    private float normalFov = 60f;
    private float normalLookSensitivity;
    private float normalMouseSensitivity;

    public bool IsAiming { get { return isAiming; } }

    void Awake()
    {
        gun = GetComponent<ShootingController>();
        scope = GetComponent<SniperScope>();
        player = GetComponentInParent<PlayerController>();
        cam = GetComponentInParent<Camera>();
        basePosition = transform.localPosition;
        baseRotation = transform.localRotation;
    }

    void OnEnable()
    {
        gun.Fired += OnFired;
    }

    // 換成別把槍時會被關閉：收鏡並把槍、視角都恢復
    void OnDisable()
    {
        gun.Fired -= OnFired;
        SetAiming(false);
        aimBlend = 0f;
        if (cam != null && enableAim) cam.fieldOfView = normalFov;
        pendingUp = pendingSide = recoverable = 0f;
        kickPos = kickRot = 0f;
        transform.localPosition = basePosition;
        transform.localRotation = baseRotation;
    }

    private void OnFired(bool didHit, RaycastHit hit, Vector3 endPoint)
    {
        bool aimed = isAiming || (scope != null && scope.IsScoped);
        float m = aimed ? aimRecoilMultiplier : 1f;

        pendingUp += recoilUp * m;
        pendingSide += Random.Range(-recoilSide, recoilSide) * m;
        lastShotTime = Time.time;

        kickPos += kickBack * m;
        kickRot += kickRotation * m;
    }

    void Update()
    {
        UpdateAim();
        UpdateRecoil();
    }

    void UpdateAim()
    {
        if (!enableAim) return;

        bool aimHeld =
            (Mouse.current != null && Mouse.current.rightButton.isPressed) ||
            (Gamepad.current != null && Gamepad.current.leftTrigger.ReadValue() >= TriggerThreshold);

        // 換彈、跑步、死亡、開面板或遊戲結束時不能開鏡（後三種情況槍會被停用）
        bool canAim = gun.enabled && !gun.IsReloading && Time.timeScale > 0f &&
                      (player == null || !player.IsSprinting);

        SetAiming(aimHeld && canAim);

        if (cam == null) return;

        // 完全沒開鏡時記住目前的視野，收鏡時才回得去
        if (aimBlend <= 0f && !isAiming) normalFov = cam.fieldOfView;

        aimBlend = Mathf.MoveTowards(aimBlend, isAiming ? 1f : 0f, aimSpeed * Time.deltaTime);
        cam.fieldOfView = Mathf.Lerp(normalFov, aimFov, Smooth(aimBlend));
    }

    void UpdateRecoil()
    {
        if (player == null) return;

        // 後座力分幾幀推上去，不會一瞬間跳太突兀
        float t = 1f - Mathf.Exp(-recoilSnap * Time.deltaTime);
        float up = pendingUp * t;
        float side = pendingSide * t;
        pendingUp -= up;
        pendingSide -= side;
        if (up != 0f || side != 0f) player.AddRecoil(up, side);
        recoverable += up * recoverAmount;

        // 停火後慢慢回正一部分
        if (Time.time > lastShotTime + recoverDelay && recoverable > 0.001f)
        {
            float back = recoverable * (1f - Mathf.Exp(-recoverSpeed * Time.deltaTime));
            recoverable -= back;
            player.AddRecoil(-back, 0f);
        }
    }

    // 在動畫之後才設定槍的位置，才不會被蓋掉
    void LateUpdate()
    {
        float r = 1f - Mathf.Exp(-kickReturnSpeed * Time.deltaTime);
        kickPos -= kickPos * r;
        kickRot -= kickRot * r;

        Vector3 aim = enableAim ? aimPositionOffset * Smooth(aimBlend) : Vector3.zero;
        transform.localPosition = basePosition + aim + Vector3.back * kickPos;
        transform.localRotation = baseRotation * Quaternion.Euler(-kickRot, 0f, 0f);
    }

    private void SetAiming(bool value)
    {
        if (isAiming == value) return;
        isAiming = value;

        if (player == null) return;

        if (value)
        {
            normalLookSensitivity = player.lookSensitivity;
            normalMouseSensitivity = player.mouseSensitivity;
            player.lookSensitivity *= aimSensitivity;
            player.mouseSensitivity *= aimSensitivity;
        }
        else
        {
            player.lookSensitivity = normalLookSensitivity;
            player.mouseSensitivity = normalMouseSensitivity;
        }
    }

    private static float Smooth(float x)
    {
        return x * x * (3f - 2f * x);
    }
}
