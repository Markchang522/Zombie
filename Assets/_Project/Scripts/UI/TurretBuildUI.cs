using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[System.Serializable]
public class TurretBuildOption
{
    public string turretName = "重機槍砲台";
    public string description = "快速單體射擊";
    public int cost = 200;
    public GameObject turretPrefab;
}

public class TurretBuildUI : MonoBehaviour
{
    public static TurretBuildUI Instance;

    [Header("================ TURRET OPTIONS ================")]
    public List<TurretBuildOption> turretOptions = new List<TurretBuildOption>();

    [Header("================ UI REFERENCES ================")]
    public GameObject buildPanel;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI moneyText;
    public TextMeshProUGUI promptText;
    public Button closeButton;

    [Header("================ OPTION ROW UI ================")]
    public List<Image> optionBackgrounds = new List<Image>();
    public List<TextMeshProUGUI> optionNameTexts = new List<TextMeshProUGUI>();
    public List<TextMeshProUGUI> optionDescTexts = new List<TextMeshProUGUI>();
    public List<TextMeshProUGUI> optionCostTexts = new List<TextMeshProUGUI>();

    [Header("================ COLORS (參考 WEAPON UPGRADE) ================")]
    public Color normalRowColor = new Color(0.24f, 0.24f, 0.24f, 0.95f);
    public Color selectedRowColor = new Color(0.56f, 0.14f, 0.14f, 0.98f);
    public Color disabledTextColor = new Color(0.55f, 0.55f, 0.55f, 1f);

    private TurretBuildSpot currentSpot;
    private int selectedIndex = 0;
    private bool isMenuOpen = false;
    private float nextStickNavTime = 0f;
    private float menuOpenedTime = 0f;

    private MoneyManager moneyManager;
    private PlayerController playerController;
    private ShootingController shootingController;

    public bool IsMenuOpen => isMenuOpen;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        moneyManager = FindFirstObjectByType<MoneyManager>();
        playerController = FindFirstObjectByType<PlayerController>();
        shootingController = FindFirstObjectByType<ShootingController>();

        if (buildPanel != null) buildPanel.SetActive(false);
        if (promptText != null) promptText.gameObject.SetActive(false);

        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(CloseMenu);
        }

        // 支援滑鼠點擊選項列直接建造
        for (int i = 0; i < optionBackgrounds.Count; i++)
        {
            int idx = i;
            Button btn = optionBackgrounds[i].GetComponent<Button>();
            if (btn == null) btn = optionBackgrounds[i].gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                selectedIndex = idx;
                RefreshUI();
                TryBuildSelectedTurret();
            });
        }
    }

    [Header("================ 秘技：R3 連按三下全部蓋噴火槍 ================")]
    [Tooltip("三下要在幾秒內按完")]
    public float cheatTapWindow = 0.8f;
    private int cheatTapCount = 0;
    private float cheatFirstTapTime = -10f;

    private void CheckBuildAllFlameCheat()
    {
#if ENABLE_INPUT_SYSTEM
        Gamepad pad = Gamepad.current;
        if (pad == null || !pad.rightStickButton.wasPressedThisFrame) return;

        if (Time.unscaledTime - cheatFirstTapTime > cheatTapWindow)
        {
            cheatTapCount = 0;
            cheatFirstTapTime = Time.unscaledTime;
        }
        cheatTapCount++;
        if (cheatTapCount < 3) return;

        cheatTapCount = 0;
        cheatFirstTapTime = -10f;
        BuildFlamethrowerOnAllSpots();
        MaxAllShopUpgrades();
#endif
    }

    [ContextMenu("秘技：所有底座蓋噴火槍")]
    public void BuildFlamethrowerOnAllSpots()
    {
        GameObject flamePrefab = null;
        foreach (TurretBuildOption opt in turretOptions)
        {
            if (opt != null && opt.turretPrefab != null &&
                opt.turretPrefab.GetComponentInChildren<Mythmatic.TurretSystem.FlamethrowerTurret>(true) != null)
            {
                flamePrefab = opt.turretPrefab;
                break;
            }
        }
        if (flamePrefab == null)
        {
            Debug.LogWarning("[TurretBuildUI] 砲台選項裡找不到噴火槍，無法使用秘技。", this);
            return;
        }

        int built = 0;
        foreach (TurretBuildSpot spot in FindObjectsByType<TurretBuildSpot>(FindObjectsSortMode.None))
        {
            if (spot == null || spot.HasTurret) continue;
            spot.BuildTurret(flamePrefab);
            built++;
        }

        if (built > 0)
        {
            if (isMenuOpen) CloseMenu();
            if (promptText != null) promptText.gameObject.SetActive(false);
            if (GameAudio.Sounds != null) GameAudio.PlayUI(GameAudio.Sounds.uiOpen);
        }
        Debug.Log($"[TurretBuildUI] 秘技：蓋了 {built} 座噴火槍。");
    }

    [ContextMenu("秘技：商店全部升級滿")]
    public void MaxAllShopUpgrades()
    {
        foreach (WeaponSwitcher switcher in FindObjectsByType<WeaponSwitcher>(FindObjectsSortMode.None))
            if (switcher != null) switcher.UnlockAllWeapons();
        foreach (WeaponUpgradeManager shop in FindObjectsByType<WeaponUpgradeManager>(FindObjectsSortMode.None))
            if (shop != null) shop.MaxAllUpgrades();
        foreach (GearShop gear in FindObjectsByType<GearShop>(FindObjectsSortMode.None))
            if (gear != null) gear.MaxAllGear();
        // 場景沒有裝備區時也照樣把備用彈夾補滿
        ShootingController[] allGuns = FindObjectsByType<ShootingController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (ShootingController gun in allGuns)
            if (gun != null) gun.AddMagazines(gun.maxMagazines);
        // 沒拿在手上的槍也會改到右下角的子彈文字，最後用手上的槍再更新一次
        foreach (ShootingController gun in allGuns)
            if (gun != null && gun.gameObject.activeInHierarchy) gun.AddMagazines(0);
        Debug.Log("[TurretBuildUI] 秘技：所有槍枝解鎖、商店升級全部滿級、防彈衣／背包／備用彈夾全滿。");
    }

    public void SetNearbySpot(TurretBuildSpot spot)
    {
        currentSpot = spot;
        if (promptText != null)
        {
            bool show = (currentSpot != null && !currentSpot.HasTurret && !isMenuOpen && !GameOverManager.GameIsOver);
            promptText.gameObject.SetActive(show);
            if (show)
            {
                promptText.text = "按 Y 建造砲台";
            }
        }
    }

    public void ClearNearbySpot(TurretBuildSpot spot)
    {
        if (currentSpot == spot)
        {
            currentSpot = null;
            if (promptText != null) promptText.gameObject.SetActive(false);
            if (isMenuOpen) CloseMenu();
        }
    }

    void Update()
    {
        // 0. 基地被破壞後：選單和提示都關掉，不能再開
        if (GameOverManager.GameIsOver || VictoryScreen.IsShowing)
        {
            ForceClose();
            return;
        }

        // 秘技：手把右搖桿（R3）連按三下 → 所有空的底座都蓋噴火槍、解鎖所有槍枝、商店升級全部滿級、防彈衣／背包／備用彈夾全滿（免費）
        CheckBuildAllFlameCheat();

        // 1. 靠近未建造的地基時，按下手把 Y（或鍵盤 E / Y）開啟選單
        if (!isMenuOpen)
        {
            if (currentSpot != null && !currentSpot.HasTurret && WasOpenPressed())
            {
                OpenMenu();
            }
            return;
        }

        // 避免開啟選單的同一幀誤觸確認建造
        if (Time.unscaledTime - menuOpenedTime < 0.15f) return;

        // 2. 選單開啟中：上下切換選項
        int moveDir = ReadVerticalNavigation();
        if (moveDir != 0 && turretOptions.Count > 0)
        {
            selectedIndex = (selectedIndex + moveDir + turretOptions.Count) % turretOptions.Count;
            if (GameAudio.Sounds != null) GameAudio.PlayUI(GameAudio.Sounds.uiMove);
            RefreshUI();
        }

        // 3. 按下 A 或 Y 確認建造
        if (WasConfirmPressed())
        {
            TryBuildSelectedTurret();
        }
        // 4. 按下 B 或 Esc 關閉選單
        else if (WasCancelPressed())
        {
            CloseMenu();
        }
    }

    public void OpenMenu()
    {
        if (currentSpot == null || currentSpot.HasTurret || turretOptions.Count == 0) return;

        isMenuOpen = true;
        selectedIndex = 0;
        menuOpenedTime = Time.unscaledTime;

        if (promptText != null) promptText.gameObject.SetActive(false);
        if (buildPanel != null) buildPanel.SetActive(true);

        RefreshUI();

        // 暫停遊戲並鎖定角色移動與射擊，防止推搖桿選塔時角色走開
        Time.timeScale = 0f;
        if (playerController != null) playerController.enabled = false;
        if (shootingController != null) shootingController.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>只關掉建造選單和提示，不恢復時間、操作和滑鼠（遊戲結束時用，交給 Game Over 畫面處理）</summary>
    public void ForceClose()
    {
        isMenuOpen = false;
        if (buildPanel != null && buildPanel.activeSelf) buildPanel.SetActive(false);
        if (promptText != null && promptText.gameObject.activeSelf) promptText.gameObject.SetActive(false);
    }

    public void CloseMenu()
    {
        isMenuOpen = false;

        if (buildPanel != null) buildPanel.SetActive(false);

        Time.timeScale = 1f;
        if (playerController != null) playerController.enabled = true;
        if (shootingController != null) shootingController.enabled = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (currentSpot != null && !currentSpot.HasTurret && promptText != null)
        {
            promptText.gameObject.SetActive(true);
            promptText.text = "按 Y 建造砲台";
        }
    }

    public void RefreshUI()
    {
        int currentMoney = GetCurrentMoney();
        if (moneyText != null)
        {
            moneyText.text = currentMoney >= 0 ? $"$ {currentMoney}" : "";
        }

        for (int i = 0; i < optionBackgrounds.Count; i++)
        {
            if (i >= turretOptions.Count)
            {
                optionBackgrounds[i].gameObject.SetActive(false);
                continue;
            }

            optionBackgrounds[i].gameObject.SetActive(true);
            TurretBuildOption opt = turretOptions[i];
            bool isSelected = (i == selectedIndex);
            bool canAfford = (currentMoney < 0 || currentMoney >= opt.cost);

            optionBackgrounds[i].color = isSelected ? selectedRowColor : normalRowColor;

            Color textCol = canAfford ? Color.white : disabledTextColor;
            if (i < optionNameTexts.Count && optionNameTexts[i] != null)
            {
                optionNameTexts[i].text = opt.turretName;
                optionNameTexts[i].color = textCol;
            }
            if (i < optionDescTexts.Count && optionDescTexts[i] != null)
            {
                optionDescTexts[i].text = opt.description;
                optionDescTexts[i].color = textCol;
            }
            if (i < optionCostTexts.Count && optionCostTexts[i] != null)
            {
                optionCostTexts[i].text = $"${opt.cost}";
                optionCostTexts[i].color = canAfford ? Color.white : new Color(0.95f, 0.35f, 0.35f, 1f);
            }
        }
    }

    public void TryBuildSelectedTurret()
    {
        if (currentSpot == null || currentSpot.HasTurret) return;
        if (selectedIndex < 0 || selectedIndex >= turretOptions.Count) return;

        TurretBuildOption opt = turretOptions[selectedIndex];
        if (opt.turretPrefab == null)
        {
            Debug.LogWarning($"[TurretBuildUI] {opt.turretName} 尚未指定 Prefab！");
            return;
        }

        if (moneyManager == null) moneyManager = FindFirstObjectByType<MoneyManager>();
        if (moneyManager != null)
        {
            bool paid = moneyManager.SpendMoney(opt.cost);
            if (!paid)
            {
                Debug.Log($"[TurretBuildUI] 金錢不足，無法建造 {opt.turretName}（需要 ${opt.cost}）");
                RefreshUI();
                return;
            }
        }

        currentSpot.BuildTurret(opt.turretPrefab);
        CloseMenu();
    }

    private int GetCurrentMoney()
    {
        if (moneyManager == null) moneyManager = FindFirstObjectByType<MoneyManager>();
        if (moneyManager == null) return -1;

        var type = moneyManager.GetType();
        string[] candidates = { "currentMoney", "money", "Money", "CurrentMoney" };
        foreach (string name in candidates)
        {
            FieldInfo f = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null && f.FieldType == typeof(int)) return (int)f.GetValue(moneyManager);

            PropertyInfo p = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (p != null && p.PropertyType == typeof(int)) return (int)p.GetValue(moneyManager);
        }
        return -1;
    }

    private bool WasOpenPressed()
    {
#if ENABLE_INPUT_SYSTEM
        bool padY = Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame;
        bool keyY = Keyboard.current != null && (Keyboard.current.yKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame);
        return padY || keyY;
#else
        return Input.GetKeyDown(KeyCode.Y) || Input.GetKeyDown(KeyCode.E);
#endif
    }

    private bool WasConfirmPressed()
    {
#if ENABLE_INPUT_SYSTEM
        bool padConfirm = Gamepad.current != null &&
            (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.buttonNorth.wasPressedThisFrame);
        bool keyConfirm = Keyboard.current != null &&
            (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.yKey.wasPressedThisFrame);
        return padConfirm || keyConfirm;
#else
        return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Y);
#endif
    }

    private bool WasCancelPressed()
    {
#if ENABLE_INPUT_SYSTEM
        bool padB = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
        bool keyEsc = Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.bKey.wasPressedThisFrame);
        return padB || keyEsc;
#else
        return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.B);
#endif
    }

    private int ReadVerticalNavigation()
    {
#if ENABLE_INPUT_SYSTEM
        if (Gamepad.current != null)
        {
            if (Gamepad.current.dpad.up.wasPressedThisFrame) return -1;
            if (Gamepad.current.dpad.down.wasPressedThisFrame) return 1;

            float stickY = Gamepad.current.leftStick.y.ReadValue();
            if (Time.unscaledTime >= nextStickNavTime)
            {
                if (stickY > 0.6f)
                {
                    nextStickNavTime = Time.unscaledTime + 0.22f;
                    return -1;
                }
                if (stickY < -0.6f)
                {
                    nextStickNavTime = Time.unscaledTime + 0.22f;
                    return 1;
                }
            }
        }
        if (Keyboard.current != null)
        {
            if (Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.wKey.wasPressedThisFrame) return -1;
            if (Keyboard.current.downArrowKey.wasPressedThisFrame || Keyboard.current.sKey.wasPressedThisFrame) return 1;
        }
        return 0;
#else
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) return -1;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) return 1;
        return 0;
#endif
    }
}
