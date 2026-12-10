using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 槍械升級系統：按 Tab（手把 Select / View 鍵）開關升級面板，花錢升級槍械。
/// 開啟面板時遊戲會暫停。面板請用選單 Tools > 建立槍械升級面板 產生。
/// </summary>
public class WeaponUpgradeManager : MonoBehaviour
{
    public enum UpgradeType
    {
        Damage,      // 傷害
        FireRate,    // 射速
        MagazineSize // 彈匣容量
    }

    [System.Serializable]
    public class UpgradeOption
    {
        public UpgradeType type;
        [Tooltip("面板上顯示的名稱（目前的字型不支援中文，請用英文）")]
        public string displayName;
        [Tooltip("每升一級，增加槍械原本數值的百分之幾（對所有槍都有效）")]
        public float percentPerLevel = 20f;
        [Tooltip("最多可以升幾級")]
        public int maxLevel = 5;
        [Tooltip("第一級的價格")]
        public int baseCost = 150;
        [Tooltip("每升一級，下一級的價格增加多少")]
        public int costIncrease = 100;

        public Button button;
        public TextMeshProUGUI label;

        [System.NonSerialized] public int level;

        public int CurrentCost
        {
            get { return baseCost + costIncrease * level; }
        }

        public bool IsMaxed
        {
            get { return level >= maxLevel; }
        }
    }

    [Header("UI")]
    public GameObject panel;
    public TextMeshProUGUI moneyLabel;
    public Button closeButton;

    [Header("Upgrades")]
    public UpgradeOption[] options;

    private PlayerHealth playerHealth;
    private PlayerController playerController;
    private ShootingController gun;          // 目前手上的槍
    private ShootingController[] guns;       // 玩家擁有的所有槍（包含還沒拿出來的）
    private float[] baseDamage;              // 每把槍升級前的原始數值
    private float[] baseFireRate;
    private float[] baseMaxAmmo;
    private WeaponSwitcher switcher;
    private bool isOpen = false;

    void Start()
    {
        playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerHealth != null)
        {
            playerController = playerHealth.GetComponent<PlayerController>();
            guns = playerHealth.GetComponentsInChildren<ShootingController>(true);
        }

        switcher = GetComponent<WeaponSwitcher>();
        UpdateCurrentGun();
        RecordBaseStats();

        if (gun == null)
        {
            Debug.LogWarning("[WeaponUpgrade] 找不到玩家的 ShootingController，升級不會有效果。", this);
        }

        if (options != null)
        {
            foreach (UpgradeOption option in options)
            {
                if (option == null || option.button == null) continue;
                option.level = 0;
                UpgradeOption captured = option;
                option.button.onClick.AddListener(() => Buy(captured));
            }
        }

        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (panel != null) panel.SetActive(false);
    }

    void Update()
    {
        bool togglePressed =
            (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame);

        bool backPressed = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        if (isOpen)
        {
            if (togglePressed || backPressed) Close();
        }
        else if (togglePressed)
        {
            Open();
        }
    }

    public void Open()
    {
        UpdateCurrentGun();
        if (isOpen || panel == null || gun == null) return;
        if (playerHealth.isDead) return;     // 死亡等待復活時不能開
        if (Time.timeScale == 0f) return;    // 遊戲結束畫面時不能開

        isOpen = true;
        Time.timeScale = 0f;
        SetPlayerControl(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        panel.SetActive(true);
        Refresh();
        SelectFirstButton();
    }

    public void Close()
    {
        if (!isOpen) return;

        isOpen = false;
        panel.SetActive(false);
        Time.timeScale = 1f;
        SetPlayerControl(true);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Buy(UpgradeOption option)
    {
        if (!isOpen || option.IsMaxed || MoneyManager.Instance == null) return;

        // SpendMoney 會檢查餘額並扣款，錢不夠會回傳 false
        if (!MoneyManager.Instance.SpendMoney(option.CurrentCost)) return;

        option.level++;

        ApplyUpgrade(option);

        Refresh();
    }

    private void UpdateCurrentGun()
    {
        if (switcher != null && switcher.CurrentGun != null)
        {
            gun = switcher.CurrentGun;
        }
        else if (guns != null && guns.Length > 0)
        {
            gun = guns[0];
        }
    }

    private void RecordBaseStats()
    {
        if (guns == null) return;

        baseDamage = new float[guns.Length];
        baseFireRate = new float[guns.Length];
        baseMaxAmmo = new float[guns.Length];

        for (int i = 0; i < guns.Length; i++)
        {
            baseDamage[i] = guns[i].damagePerShot;
            baseFireRate[i] = guns[i].fireRate;
            baseMaxAmmo[i] = guns[i].maxAmmo;
        }
    }

    // 升級對所有槍都有效，換槍後不用重新升級
    private void ApplyUpgrade(UpgradeOption option)
    {
        for (int i = 0; i < guns.Length; i++)
        {
            float value = GetValueAtLevel(i, option, option.level);

            switch (option.type)
            {
                case UpgradeType.Damage: guns[i].damagePerShot = Mathf.RoundToInt(value); break;
                case UpgradeType.FireRate: guns[i].fireRate = value; break;
                case UpgradeType.MagazineSize: guns[i].maxAmmo = Mathf.RoundToInt(value); break;
            }
        }

        // 讓右下角的子彈數字馬上更新
        gun.SendMessage("UpdateAmmoUI", SendMessageOptions.DontRequireReceiver);
    }

    private float GetValueAtLevel(int gunIndex, UpgradeOption option, int level)
    {
        float baseValue;
        switch (option.type)
        {
            case UpgradeType.Damage: baseValue = baseDamage[gunIndex]; break;
            case UpgradeType.FireRate: baseValue = baseFireRate[gunIndex]; break;
            default: baseValue = baseMaxAmmo[gunIndex]; break;
        }
        return baseValue * (1f + option.percentPerLevel / 100f * level);
    }

    // 更新面板上的文字，以及哪些按鈕可以按
    public void Refresh()
    {
        UpdateCurrentGun();

        int money = MoneyManager.Instance != null ? MoneyManager.Instance.currentMoney : 0;

        if (moneyLabel != null) moneyLabel.text = "$ " + money;
        if (switcher != null) switcher.RefreshButtons();
        if (options == null || gun == null) return;

        int gunIndex = System.Array.IndexOf(guns, gun);
        if (gunIndex < 0) return;

        foreach (UpgradeOption option in options)
        {
            if (option == null) continue;

            float current = GetValueAtLevel(gunIndex, option, option.level);
            float next = GetValueAtLevel(gunIndex, option, option.level + 1);

            if (option.label != null)
            {
                option.label.text = option.IsMaxed
                    ? $"{option.displayName}  Lv.{option.level}    {current:0.#}    MAX"
                    : $"{option.displayName}  Lv.{option.level}    {current:0.#} > {next:0.#}    ${option.CurrentCost}";
            }

            if (option.button != null)
            {
                option.button.interactable = !option.IsMaxed && money >= option.CurrentCost;
            }
        }
    }

    // 手把需要有一個預設選取的按鈕才能操作選單
    private void SelectFirstButton()
    {
        if (EventSystem.current == null) return;

        GameObject target = closeButton != null ? closeButton.gameObject : null;

        if (options != null)
        {
            foreach (UpgradeOption option in options)
            {
                if (option != null && option.button != null && option.button.interactable)
                {
                    target = option.button.gameObject;
                    break;
                }
            }
        }

        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(target);
    }

    private void SetPlayerControl(bool value)
    {
        if (playerController != null) playerController.enabled = value;
        if (gun != null) gun.enabled = value;
    }
}
