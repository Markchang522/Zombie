using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 換槍系統：在升級面板買槍，數字鍵 1~4（手把 LB / RB）切換已擁有的槍。
/// 用選單 Tools > 建立換槍系統 產生，和 WeaponUpgradeManager 掛在同一個物件上。
/// </summary>
public class WeaponSwitcher : MonoBehaviour
{
    [System.Serializable]
    public class WeaponSlot
    {
        [Tooltip("面板上顯示的名稱")]
        public string displayName;
        [Tooltip("這把槍（場景中掛有 ShootingController 的物件）")]
        public ShootingController gun;
        [Tooltip("購買價格")]
        public int cost;
        [Tooltip("勾選：遊戲一開始就擁有")]
        public bool ownedAtStart;

        public Button button;
        public TextMeshProUGUI label;

        [System.NonSerialized] public bool owned;
    }

    public WeaponSlot[] weapons;

    private int currentIndex = -1;
    private WeaponUpgradeManager upgradeManager;
    private PlayerHealth playerHealth;

    public ShootingController CurrentGun
    {
        get { return currentIndex >= 0 ? weapons[currentIndex].gun : null; }
    }

    void Awake()
    {
        upgradeManager = GetComponent<WeaponUpgradeManager>();
        if (weapons == null) weapons = new WeaponSlot[0];

        for (int i = 0; i < weapons.Length; i++)
        {
            int captured = i;
            weapons[i].owned = weapons[i].ownedAtStart;
            if (weapons[i].button != null) weapons[i].button.onClick.AddListener(() => OnWeaponButton(captured));
            if (currentIndex < 0 && weapons[i].owned && weapons[i].gun != null) currentIndex = i;
        }

        ShowCurrentGun();
    }

    void Start()
    {
        playerHealth = FindAnyObjectByType<PlayerHealth>();
    }

    void Update()
    {
        ShootingController gun = CurrentGun;
        if (gun == null) return;

        // 玩家死亡或遊戲暫停時不能開槍
        bool canAct = Time.timeScale > 0f && (playerHealth == null || !playerHealth.isDead);
        if (gun.enabled != canAct) gun.enabled = canAct;
        if (!canAct) return;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame) Equip(0);
            else if (Keyboard.current.digit2Key.wasPressedThisFrame) Equip(1);
            else if (Keyboard.current.digit3Key.wasPressedThisFrame) Equip(2);
            else if (Keyboard.current.digit4Key.wasPressedThisFrame) Equip(3);
        }

        if (Gamepad.current != null)
        {
            if (Gamepad.current.rightShoulder.wasPressedThisFrame) Cycle(1);
            else if (Gamepad.current.leftShoulder.wasPressedThisFrame) Cycle(-1);
        }
    }

    // 換成指定的槍；還沒買、或正在換彈時不能換
    public bool Equip(int index)
    {
        if (index < 0 || index >= weapons.Length || index == currentIndex) return false;
        if (!weapons[index].owned || weapons[index].gun == null) return false;
        if (CurrentGun != null && CurrentGun.IsReloading) return false;

        currentIndex = index;
        ShowCurrentGun();
        return true;
    }

    private void Cycle(int step)
    {
        for (int i = 1; i < weapons.Length; i++)
        {
            int index = (currentIndex + step * i + weapons.Length * i) % weapons.Length;
            if (weapons[index].owned)
            {
                Equip(index);
                return;
            }
        }
    }

    private void ShowCurrentGun()
    {
        for (int i = 0; i < weapons.Length; i++)
        {
            if (weapons[i].gun != null) weapons[i].gun.gameObject.SetActive(i == currentIndex);
        }

        // 更新右下角的子彈數字
        if (CurrentGun != null) CurrentGun.SendMessage("UpdateAmmoUI", SendMessageOptions.DontRequireReceiver);
    }

    // 面板上的武器按鈕：還沒買就購買並裝備，已經有就直接裝備
    private void OnWeaponButton(int index)
    {
        WeaponSlot slot = weapons[index];

        if (!slot.owned)
        {
            if (MoneyManager.Instance == null || !MoneyManager.Instance.SpendMoney(slot.cost)) return;
            slot.owned = true;
        }

        if (Equip(index)) CurrentGun.enabled = false; // 面板還開著，先不能開槍
        if (upgradeManager != null) upgradeManager.Refresh();
    }

    /// <summary>秘技：所有槍直接變成已擁有（免費），不會換掉手上的槍</summary>
    [ContextMenu("秘技：解鎖所有槍枝")]
    public void UnlockAllWeapons()
    {
        if (weapons == null) return;
        foreach (WeaponSlot slot in weapons)
            if (slot != null) slot.owned = true;

        if (currentIndex < 0)
        {
            for (int i = 0; i < weapons.Length; i++)
                if (weapons[i].gun != null) { currentIndex = i; ShowCurrentGun(); break; }
        }
        if (upgradeManager != null) upgradeManager.Refresh();
        else RefreshButtons();
    }

    public void RefreshButtons()
    {
        int money = MoneyManager.Instance != null ? MoneyManager.Instance.currentMoney : 0;

        for (int i = 0; i < weapons.Length; i++)
        {
            WeaponSlot slot = weapons[i];

            string status = i == currentIndex ? "裝備中" : slot.owned ? "已擁有" : "$" + slot.cost;
            if (slot.label != null) slot.label.text = $"{slot.displayName}    {status}";
            if (slot.button != null) slot.button.interactable = i != currentIndex && (slot.owned || money >= slot.cost);
        }
    }
}
