using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 狙擊槍開鏡：按住滑鼠右鍵（手把 LT）放大畫面並顯示狙擊鏡，放開就收鏡。
/// 掛在狙擊槍上，用選單 Tools > 建立狙擊鏡 產生。
/// </summary>
[RequireComponent(typeof(ShootingController))]
public class SniperScope : MonoBehaviour
{
    [Header("Zoom")]
    [Tooltip("開鏡時的視野角度，數字越小放越大（平常是 60）")]
    [Range(3f, 50f)]
    public float scopedFov = 15f;
    [Tooltip("開鏡時的視角靈敏度倍率（0.3 = 平常的 30%）")]
    [Range(0.05f, 1f)]
    public float sensitivityMultiplier = 0.3f;

    [Header("UI")]
    [Tooltip("狙擊鏡畫面")]
    public GameObject scopeOverlay;
    [Tooltip("開鏡時要隱藏的準星")]
    public GameObject crosshair;

    private const float TriggerThreshold = 0.5f;

    private ShootingController gun;
    private PlayerController player;
    private Camera cam;
    private Renderer[] gunRenderers;

    private bool isScoped = false;
    public bool IsScoped { get { return isScoped; } }
    private float normalFov;
    private float normalLookSensitivity;
    private float normalMouseSensitivity;

    void Awake()
    {
        gun = GetComponent<ShootingController>();
        player = GetComponentInParent<PlayerController>();
        cam = GetComponentInParent<Camera>();
        // 只藏槍的模型，不動 WeaponEffects 產生的粒子與彈道線
        gunRenderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(),
            r => r is SkinnedMeshRenderer || r is MeshRenderer);

        if (scopeOverlay != null) scopeOverlay.SetActive(false);
    }

    void Update()
    {
        bool aimHeld =
            (Mouse.current != null && Mouse.current.rightButton.isPressed) ||
            (Gamepad.current != null && Gamepad.current.leftTrigger.ReadValue() >= TriggerThreshold);

        // 換彈、死亡、開面板或遊戲結束時自動收鏡（後三種情況槍會被停用）
        bool canScope = gun.enabled && !gun.IsReloading && Time.timeScale > 0f;

        SetScoped(aimHeld && canScope);
    }

    // 換成別把槍時這個物件會被關閉，要記得收鏡
    void OnDisable()
    {
        SetScoped(false);
    }

    private void SetScoped(bool value)
    {
        if (isScoped == value || cam == null) return;
        isScoped = value;

        if (value)
        {
            normalFov = cam.fieldOfView;
            cam.fieldOfView = scopedFov;

            if (player != null)
            {
                normalLookSensitivity = player.lookSensitivity;
                normalMouseSensitivity = player.mouseSensitivity;
                player.lookSensitivity *= sensitivityMultiplier;
                player.mouseSensitivity *= sensitivityMultiplier;
            }
        }
        else
        {
            cam.fieldOfView = normalFov;

            if (player != null)
            {
                player.lookSensitivity = normalLookSensitivity;
                player.mouseSensitivity = normalMouseSensitivity;
            }
        }

        if (scopeOverlay != null) scopeOverlay.SetActive(value);
        if (crosshair != null) crosshair.SetActive(!value);

        // 開鏡時把槍藏起來，才不會擋住鏡頭
        foreach (Renderer r in gunRenderers)
        {
            if (r != null) r.enabled = !value;
        }
    }
}
