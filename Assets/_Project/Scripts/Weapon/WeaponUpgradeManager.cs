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
        [Tooltip("面板上顯示的名稱")]
        public string displayName;
        [Tooltip("每升一級，增加槍械原本數值的百分之幾（對所有槍都有效）")]
        public float percentPerLevel = 20f;
        [Tooltip("最多可以升幾級")]
        public int maxLevel = 7;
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

    [Header("Magazines（買彈夾）")]
    [Tooltip("買彈夾的按鈕（用 Tools > 建立補給區 產生）。價格看每把槍的 Magazine Price")]
    public Button magazineButton;
    public TextMeshProUGUI magazineLabel;
    [Tooltip("勾選：站在補給區裡、手上的槍完全沒子彈也沒彈夾時，免費送一個彈夾（避免沒錢又沒子彈卡關）")]
    public bool freeMagazineWhenEmpty = true;

    [Header("Supply Zone Prompt")]
    [Tooltip("畫面下方的提示文字。留空會自動產生")]
    public TextMeshProUGUI zonePrompt;

    private PlayerHealth playerHealth;
    private PlayerController playerController;
    private ShootingController gun;          // 目前手上的槍
    private ShootingController[] guns;       // 玩家擁有的所有槍（包含還沒拿出來的）
    private float[] baseDamage;              // 每把槍升級前的原始數值
    private float[] baseFireRate;
    private float[] baseMaxAmmo;
    private WeaponSwitcher switcher;
    private bool isOpen = false;
    /// <summary>商店畫面是否開著（關卡提示等 HUD 會看這個決定要不要隱藏）</summary>
    public bool IsOpen => isOpen;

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
        if (magazineButton != null) magazineButton.onClick.AddListener(BuyMagazine);
        if (panel != null) panel.SetActive(false);

        if (zonePrompt == null) zonePrompt = CreatePrompt();
        if (zonePrompt != null) zonePrompt.gameObject.SetActive(false);
    }

    void Update()
    {
        // 基地被破壞後：商店關掉、提示收起來，不能再開
        if (GameOverManager.GameIsOver || VictoryScreen.IsShowing)
        {
            ForceClose();
            if (zonePrompt != null && zonePrompt.gameObject.activeSelf) zonePrompt.gameObject.SetActive(false);
            return;
        }

        bool togglePressed =
            (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame);

        bool backPressed = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        if (isOpen)
        {
            if (togglePressed || backPressed) Close();
            else KeepSelection();
        }
        else if (togglePressed)
        {
            if (CanShopHere()) Open();
            else if (playerHealth != null && !playerHealth.isDead && Time.timeScale > 0f)
                outsideMessageUntil = Time.unscaledTime + 2f; // 不在補給區：提示玩家去補給區
        }

        if (!isOpen) GiveEmergencyMagazine();
        UpdatePrompt();
    }

    // 場景裡有補給區時，只有站在裡面才能開商店；沒放補給區的話到哪都能開
    private bool CanShopHere()
    {
        return !SupplyZone.AnyZoneExists || SupplyZone.IsPlayerInside;
    }

    private float outsideMessageUntil;
    private static readonly Color ZoneColor = new Color(0.4f, 0.9f, 1f, 1f);
    private static readonly Color WarningColor = new Color(1f, 0.35f, 0.3f, 1f);

    private void UpdatePrompt()
    {
        if (zonePrompt == null) return;

        bool canShow = !isOpen && playerHealth != null && !playerHealth.isDead && Time.timeScale > 0f;
        string message = null;
        Color color = ZoneColor;

        UpdateCurrentGun();
        bool noMagazines = gun != null && gun.SpareMagazines <= 0;
        bool outOfAmmo = noMagazines && gun.CurrentAmmo <= 0 && !gun.IsReloading;
        string where = SupplyZone.AnyZoneExists ? "請到補給區購買" : "請到商店購買";

        if (!canShow)
        {
            // 商店開著、死亡、暫停時都不顯示
        }
        else if (SupplyZone.AnyZoneExists && SupplyZone.IsPlayerInside)
        {
            message = "補給區    [Tab / Select]  打開商店";
            if (noMagazines) message += "\n<color=#FF5050>沒有備用彈匣</color>";
        }
        else if (Time.unscaledTime < outsideMessageUntil)
        {
            message = "請到補給區打開商店";
        }
        else if (outOfAmmo)
        {
            message = "子彈用完了    " + where + "彈匣";
            color = WarningColor;
        }
        else if (noMagazines)
        {
            message = "沒有備用彈匣    " + where;
            color = WarningColor;
        }

        zonePrompt.gameObject.SetActive(message != null);
        if (message != null)
        {
            zonePrompt.text = message;
            zonePrompt.color = color;
        }
    }

    // 沒錢又沒子彈會卡關：在補給區裡、手上的槍完全打光時，送一個彈夾
    private void GiveEmergencyMagazine()
    {
        if (!freeMagazineWhenEmpty || !SupplyZone.AnyZoneExists || !SupplyZone.IsPlayerInside) return;

        UpdateCurrentGun();
        if (gun == null || gun.IsReloading) return;
        if (gun.CurrentAmmo > 0 || gun.SpareMagazines > 0) return;

        int money = MoneyManager.Instance != null ? MoneyManager.Instance.currentMoney : 0;
        if (money >= gun.magazinePrice) return; // 買得起就自己買

        gun.AddMagazines(1);
    }

    private void BuyMagazine()
    {
        UpdateCurrentGun();
        if (!isOpen || gun == null || gun.IsMagazineFull || MoneyManager.Instance == null) return;
        if (!MoneyManager.Instance.SpendMoney(gun.magazinePrice)) return;

        gun.AddMagazines(1);
        Refresh();
    }

    private TextMeshProUGUI CreatePrompt()
    {
        if (panel == null || panel.transform.parent == null) return null;

        GameObject go = new GameObject("SupplyZonePrompt", typeof(RectTransform));
        go.layer = panel.layer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(panel.transform.parent, false);
        rect.SetSiblingIndex(panel.transform.GetSiblingIndex()); // 在商店面板底下
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 160f);
        rect.sizeDelta = new Vector2(1000f, 100f);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = 32f;
        text.color = new Color(0.4f, 0.9f, 1f, 1f);
        text.alignment = TextAlignmentOptions.Bottom;
        text.raycastTarget = false;
        return text;
    }

    public void Open()
    {
        UpdateCurrentGun();
        if (isOpen || panel == null || gun == null) return;
        if (playerHealth.isDead) return;     // 死亡等待復活時不能開
        if (Time.timeScale == 0f) return;    // 遊戲結束畫面時不能開
        if (!CanShopHere()) return;          // 要站在補給區裡

        isOpen = true;
        Time.timeScale = 0f;
        SetPlayerControl(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        panel.SetActive(true);
        Refresh();
        SelectFirstButton();
    }

    /// <summary>只關掉商店畫面，不恢復時間、操作和滑鼠（遊戲結束時用，交給 Game Over 畫面處理）</summary>
    public void ForceClose()
    {
        if (!isOpen) return;
        isOpen = false;
        if (panel != null) panel.SetActive(false);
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

    /// <summary>秘技：所有升級直接升到滿級（免費），由 TurretBuildUI 的 R3 連按三下呼叫</summary>
    [ContextMenu("秘技：全部升級滿")]
    public void MaxAllUpgrades()
    {
        if (options == null || guns == null || guns.Length == 0 || baseDamage == null) return;
        UpdateCurrentGun();

        foreach (UpgradeOption option in options)
        {
            if (option == null || option.IsMaxed) continue;
            option.level = option.maxLevel;
            ApplyUpgrade(option);
        }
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
        if (gun != null) gun.SendMessage("UpdateAmmoUI", SendMessageOptions.DontRequireReceiver);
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

        // 彈夾：買給目前手上的槍
        if (gun != null)
        {
            if (magazineLabel != null)
            {
                magazineLabel.text = gun.IsMagazineFull
                    ? $"備用彈匣  x{gun.SpareMagazines}/{gun.maxMagazines}    已滿"
                    : $"備用彈匣  x{gun.SpareMagazines}/{gun.maxMagazines}    +1  ${gun.magazinePrice}";
            }
            if (magazineButton != null)
            {
                magazineButton.interactable = !gun.IsMagazineFull && money >= gun.magazinePrice;
            }
        }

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
                    ? $"{option.displayName}  Lv.{option.level}    {current:0.#}    已滿級"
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

    // 按鈕升滿級或錢不夠時會變成不能按，Unity 會順便把選取清掉，
    // 手把就沒有東西可以移動。這裡記住上一個選取的按鈕，選取消失時改選它旁邊還能按的按鈕。
    private GameObject lastSelected;

    private void KeepSelection()
    {
        if (EventSystem.current == null) return;

        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (IsUsable(current))
        {
            lastSelected = current;
            return;
        }

        Selectable from = lastSelected != null ? lastSelected.GetComponent<Selectable>() : null;
        Selectable next = null;
        if (from != null)
        {
            next = from.FindSelectableOnDown();
            if (next == null) next = from.FindSelectableOnUp();
            if (next == null) next = from.FindSelectableOnRight();
            if (next == null) next = from.FindSelectableOnLeft();
        }

        if (next != null)
        {
            EventSystem.current.SetSelectedGameObject(next.gameObject);
            lastSelected = next.gameObject;
        }
        else
        {
            SelectFirstButton();
            lastSelected = EventSystem.current.currentSelectedGameObject;
        }
    }

    private static bool IsUsable(GameObject go)
    {
        if (go == null || !go.activeInHierarchy) return false;
        Selectable s = go.GetComponent<Selectable>();
        return s != null && s.IsInteractable();
    }

    private void SetPlayerControl(bool value)
    {
        if (playerController != null) playerController.enabled = value;
        if (gun != null) gun.enabled = value;
    }
}
