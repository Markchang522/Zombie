using UnityEngine;
using UnityEngine.InputSystem;
using TMPro; // 使用 TextMeshPro 必須引入

public class ShootingController : MonoBehaviour
{
    [Header("Aim & Shooting Settings")]
    [Tooltip("準心所屬攝影機（留空會自動抓 Camera.main）；射線會從畫面正中央射出")]
    public Camera aimCamera;
    [Tooltip("備用射線起點（僅在找不到 aimCamera 時使用，或作為槍口參考）")]
    public Transform firePoint;
    [Tooltip("每秒射擊次數（例如 10 代表每秒約 10 發）")]
    public float fireRate = 10f;
    [Tooltip("射線最大射程")]
    public float fireRange = 25f;
    [Tooltip("每次射擊對殭屍造成的傷害")]
    public int damagePerShot = 10;
    [Tooltip("射線可命中的圖層（建議在 Inspector 取消勾選 Player 圖層）")]
    public LayerMask hitMask = ~0;

    [Header("Fire Mode & Trigger")]
    [Tooltip("勾選為全自動（按住右扳機或滑鼠左鍵連發）；取消勾選為單發")]
    public bool isAuto = false;
    [Tooltip("手把右扳機（RT / R2）的按下門檻（0 到 1 之間）")]
    [Range(0.1f, 0.95f)]
    public float triggerThreshold = 0.5f;
    [Tooltip("單發模式下 shoot 布林維持為 true 的最短秒數，確保射擊動畫能被看見")]
    public float singleShotAnimDuration = 0.12f;

    [Header("Ammo & Reload Settings")]
    [Tooltip("彈匣最大子彈容量")]
    public int maxAmmo = 30;
    [Tooltip("換彈所需時間（秒，建議與 reload 動畫長度對齊）")]
    public float reloadTime = 4f;

    [Header("Spare Magazines（備用彈夾）")]
    [Tooltip("開局有幾個備用彈夾。每次換彈用掉一個，用完就不能換彈，要到補給區買")]
    public int startMagazines = 4;
    [Tooltip("最多能帶幾個備用彈夾")]
    public int maxMagazines = 10;
    [Tooltip("在補給區買一個彈夾的價格")]
    public int magazinePrice = 50;

    [Header("UI")]
    public TextMeshProUGUI ammoText; // 用來綁定畫面上的 AmmoText

    [Header("Animation")]
    [Tooltip("步槍的 Animator 元件（需包含 Bool 參數 shoot 與 Trigger 參數 reload）")]
    public Animator animator;

    [Header("Sound Effects")]
    [Tooltip("播放音效用的 AudioSource 元件")]
    public AudioSource soundAudioSource;
    [Tooltip("射擊音效片段")]
    public AudioClip shootingSoundClip;
    [Tooltip("換彈音效片段")]
    public AudioClip reloadSoundClip;

    private int currentAmmo;
    private float nextFireTime = 0f;
    private float singleShotAnimEndTime = 0f;
    private bool isReloading = false;
    private bool wasTriggerPulledLastFrame = false;

    // 給 WeaponSwitcher 判斷：換彈中不能換槍
    public bool IsReloading { get { return isReloading; } }

    public int CurrentAmmo { get { return currentAmmo; } }

    // 還沒拿出來過的槍不會跑 Start，所以第一次用到時才初始化
    private int spareMagazines = -1;
    public int SpareMagazines
    {
        get
        {
            if (spareMagazines < 0) spareMagazines = Mathf.Clamp(startMagazines, 0, maxMagazines);
            return spareMagazines;
        }
        private set { spareMagazines = value; }
    }

    public bool IsMagazineFull { get { return SpareMagazines >= maxMagazines; } }

    /// <summary>補充備用彈夾，回傳實際加了幾個（不會超過上限）</summary>
    public int AddMagazines(int amount)
    {
        int added = Mathf.Clamp(amount, 0, maxMagazines - SpareMagazines);
        SpareMagazines += added;
        UpdateAmmoUI();
        return added;
    }

    // 每開一槍觸發一次，給 WeaponEffects 播放特效（是否命中、命中資訊、彈道終點）
    public event System.Action<bool, RaycastHit, Vector3> Fired;

    void Start()
    {
        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        if (firePoint == null && aimCamera != null)
        {
            firePoint = aimCamera.transform;
        }

        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }

        currentAmmo = maxAmmo;
        UpdateAmmoUI(); // 遊戲開始時顯示初始子彈數
    }

    void Update()
    {
        bool isTriggerPulled = IsRightTriggerPulled();
        bool isTriggerJustPulled = isTriggerPulled && !wasTriggerPulledLastFrame;
        wasTriggerPulledLastFrame = isTriggerPulled;

        // 正在換彈時不執行射擊與手動換彈
        if (isReloading)
        {
            SetShootAnim(false);
            return;
        }

        // 子彈打光時，一拿到備用彈夾就自動換彈（例如剛在補給區買完）
        if (currentAmmo <= 0 && SpareMagazines > 0)
        {
            Reload();
            return;
        }

        // 換彈鍵：手把 X 鍵（PS 為 □）或鍵盤 R 鍵；子彈未滿時可手動換彈
        if (IsReloadPressed() && currentAmmo < maxAmmo)
        {
            Reload();
            return;
        }

        bool fireInput = isAuto ? isTriggerPulled : isTriggerJustPulled;

        // 完全沒子彈（也沒備用彈夾）時扣板機：喀一聲
        if (isTriggerJustPulled && currentAmmo <= 0 && SpareMagazines <= 0 && !isReloading && GameAudio.Sounds != null)
            GameAudio.PlayUI(GameAudio.Sounds.emptyAmmo);

        // 開火判斷：需符合射速冷卻時間
        if (fireInput && Time.time >= nextFireTime)
        {
            if (currentAmmo > 0)
            {
                float safeFireRate = Mathf.Max(0.01f, fireRate);
                nextFireTime = Time.time + 1f / safeFireRate;
                Shoot();
            }
            else
            {
                // 子彈打光時自動換彈
                Reload();
            }
        }

        UpdateShootAnimationState(isTriggerPulled);
    }

    void UpdateShootAnimationState(bool isTriggerPulled)
    {
        if (isAuto)
        {
            bool shouldShoot = isTriggerPulled && currentAmmo > 0 && !isReloading;
            SetShootAnim(shouldShoot);
        }
        else
        {
            SetShootAnim(Time.time < singleShotAnimEndTime && !isReloading);
        }
    }

    void SetShootAnim(bool value)
    {
        if (animator != null)
        {
            animator.SetBool("shoot", value);
        }
    }

    bool IsRightTriggerPulled()
    {
        bool gamepadFire = Gamepad.current != null && Gamepad.current.rightTrigger.ReadValue() >= triggerThreshold;
        bool mouseFire = Mouse.current != null && Mouse.current.leftButton.isPressed;
        return gamepadFire || mouseFire;
    }

    bool IsReloadPressed()
    {
        bool gamepadReload = Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame;
        bool keyboardReload = Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
        return gamepadReload || keyboardReload;
    }

    Ray GetCenterAimRay()
    {
        if (aimCamera != null)
        {
            return aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        }

        return new Ray(firePoint.position, firePoint.forward);
    }

    void Shoot()
    {
        if (aimCamera == null && firePoint == null) return;

        currentAmmo--;
        UpdateAmmoUI(); // 每次開火更新剩餘子彈

        singleShotAnimEndTime = Time.time + singleShotAnimDuration;
        SetShootAnim(true);

        if (soundAudioSource != null && shootingSoundClip != null)
        {
            soundAudioSource.PlayOneShot(shootingSoundClip);
        }

        Debug.Log($"[Shoot] 剩餘子彈: {currentAmmo}/{maxAmmo}");

        Ray aimRay = GetCenterAimRay();

        RaycastHit hit;
        bool didHit = Physics.Raycast(aimRay, out hit, fireRange, hitMask, QueryTriggerInteraction.Ignore);

        Fired?.Invoke(didHit, hit, didHit ? hit.point : aimRay.origin + aimRay.direction * fireRange);

        // Scene 視窗的除錯線：命中時畫到命中點（綠色），沒命中才畫滿射程（紅色）
        if (didHit)
        {
            Debug.DrawLine(aimRay.origin, hit.point, Color.green, 1f);
        }
        else
        {
            Debug.DrawRay(aimRay.origin, aimRay.direction * fireRange, Color.red, 1f);
        }

        if (didHit)
        {
            Debug.Log($"[Shoot Check] hit.collider.name={hit.collider.name} | hit.transform.name={hit.transform.name} | hit.transform.root.name={hit.transform.root.name}");

            ZombieHealth zombieHealth = hit.collider.GetComponentInParent<ZombieHealth>();
            if (zombieHealth != null)
            {
                if (!zombieHealth.isDead)
                {
                    zombieHealth.TakeDamage(damagePerShot, hit.point, hit.normal);
                    Debug.Log($"[Zombie Hit] 擊中 {zombieHealth.gameObject.name}（部位: {hit.collider.name}），造成 {damagePerShot} 傷害｜剩餘血量: {zombieHealth.currentHealth}/{zombieHealth.maxHealth}");
                }
                else
                {
                    Debug.Log($"[Zombie Hit] {zombieHealth.gameObject.name} 已死亡｜目前血量: {zombieHealth.currentHealth}/{zombieHealth.maxHealth}");
                }
            }
            else
            {
                Debug.Log($"[Shoot] 擊中非殭屍物件: {hit.transform.name}");
            }
        }
        else
        {
            Debug.Log("[Shoot] 未擊中任何物件");
        }

        if (currentAmmo <= 0)
        {
            Reload();
        }
    }

    void Reload()
    {
        if (isReloading || currentAmmo >= maxAmmo) return;
        if (SpareMagazines <= 0) return; // 沒有備用彈夾，不能換彈

        isReloading = true;
        UpdateAmmoUI(); // 顯示換彈中提示
        SetShootAnim(false);

        if (animator != null)
        {
            animator.SetTrigger("reload");
        }

        if (soundAudioSource != null && reloadSoundClip != null)
        {
            soundAudioSource.PlayOneShot(reloadSoundClip);
        }

        Debug.Log($"[Reload] 換彈中...（{reloadTime} 秒）");
        Invoke(nameof(FinishReloading), reloadTime);
    }

    void FinishReloading()
    {
        // 換彈完成才扣彈夾，換彈途中切槍不會白白損失
        if (SpareMagazines > 0) SpareMagazines--;
        currentAmmo = maxAmmo;
        isReloading = false;
        UpdateAmmoUI(); // 換彈完成後恢復顯示滿彈

        if (animator != null)
        {
            animator.ResetTrigger("reload");
        }

        Debug.Log($"[Reload] 換彈完成！目前子彈: {currentAmmo}/{maxAmmo}");
    }

    // 更新子彈 UI 顯示
    void UpdateAmmoUI()
    {
        // 所有槍共用同一個子彈文字，沒拿在手上的槍不能蓋掉它
        if (!gameObject.activeInHierarchy) return;

        if (ammoText != null)
        {
            if (isReloading)
            {
                ammoText.text = "Reloading...";
            }
            else
            {
                // 例：25 / 30  x3（x3 = 剩 3 個備用彈夾）
                string mags = SpareMagazines > 0 ? $"x{SpareMagazines}" : "<color=#FF5050>x0</color>";
                ammoText.text = $"{currentAmmo} / {maxAmmo}  {mags}";
            }
        }
    }
}
