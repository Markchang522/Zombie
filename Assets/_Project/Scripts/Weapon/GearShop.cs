using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 商店的裝備區：防彈衣（多一條護甲條）與背包（增加每把槍能帶的備用彈夾數）。
/// 掛在 WeaponUpgradeManager 同一個物件上，用選單 Tools > 加上防彈衣與背包 產生。
/// </summary>
public class GearShop : MonoBehaviour
{
    [Header("Body Armor（防彈衣）")]
    public Button armorButton;
    public TextMeshProUGUI armorLabel;
    [Tooltip("每一級增加多少護甲（玩家血量是 100）")]
    public int armorPerLevel = 50;
    public int armorMaxLevel = 3;
    [Tooltip("每一級的價格")]
    public int[] armorCosts = { 400, 800, 1200 };
    [Tooltip("修補護甲：每少 1 點護甲要多少錢")]
    public float repairCostPerPoint = 3f;

    [Header("Backpack（背包）")]
    public Button backpackButton;
    public TextMeshProUGUI backpackLabel;
    [Tooltip("每一級每把槍多帶幾個備用彈夾")]
    public int magazinesPerLevel = 4;
    [Tooltip("買背包時，每把槍順便送幾個彈夾")]
    public int bonusMagazines = 2;
    public int backpackMaxLevel = 3;
    public int[] backpackCosts = { 300, 600, 900 };

    private BodyArmor armor;
    private ShootingController[] guns;
    private WeaponUpgradeManager upgradeManager;
    private int armorLevel;
    private int backpackLevel;

    void Start()
    {
        PlayerHealth player = FindAnyObjectByType<PlayerHealth>();
        if (player != null)
        {
            armor = player.GetComponent<BodyArmor>();
            if (armor == null) armor = player.gameObject.AddComponent<BodyArmor>();
            guns = player.GetComponentsInChildren<ShootingController>(true);
        }
        upgradeManager = GetComponent<WeaponUpgradeManager>();

        if (armorButton != null) armorButton.onClick.AddListener(BuyArmor);
        if (backpackButton != null) backpackButton.onClick.AddListener(BuyBackpack);
    }

    // 商店開著時（遊戲暫停中）持續更新按鈕文字與能不能按
    void Update()
    {
        if (upgradeManager != null && upgradeManager.panel != null && upgradeManager.panel.activeInHierarchy)
        {
            RefreshButtons();
        }
    }

    private int Money { get { return MoneyManager.Instance != null ? MoneyManager.Instance.currentMoney : 0; } }

    private int Cost(int[] costs, int level)
    {
        if (costs == null || costs.Length == 0) return 0;
        return costs[Mathf.Clamp(level, 0, costs.Length - 1)];
    }

    private int RepairCost
    {
        get { return armor == null ? 0 : Mathf.CeilToInt((armor.maxArmor - armor.currentArmor) * repairCostPerPoint); }
    }

    private void BuyArmor()
    {
        if (armor == null || MoneyManager.Instance == null) return;

        if (armorLevel < armorMaxLevel)
        {
            if (!MoneyManager.Instance.SpendMoney(Cost(armorCosts, armorLevel))) return;
            armorLevel++;
            armor.SetMax(armorPerLevel * armorLevel); // 升級時順便補滿
        }
        else if (!armor.IsFull)
        {
            // 已經最高級：修補護甲
            if (!MoneyManager.Instance.SpendMoney(RepairCost)) return;
            armor.Repair();
        }
        AfterPurchase();
    }

    private void BuyBackpack()
    {
        if (guns == null || backpackLevel >= backpackMaxLevel || MoneyManager.Instance == null) return;
        if (!MoneyManager.Instance.SpendMoney(Cost(backpackCosts, backpackLevel))) return;

        backpackLevel++;
        foreach (ShootingController gun in guns)
        {
            gun.maxMagazines += magazinesPerLevel;
            gun.AddMagazines(bonusMagazines); // 會更新右下角的 x 數字
        }
        AfterPurchase();
    }

    /// <summary>秘技：防彈衣、背包直接升到滿級並補滿護甲，所有槍的備用彈夾補滿（免費）</summary>
    [ContextMenu("秘技：防彈衣、背包、備用彈夾全滿")]
    public void MaxAllGear()
    {
        if (armor != null)
        {
            armorLevel = armorMaxLevel;
            armor.SetMax(armorPerLevel * armorLevel); // 會順便補滿護甲
        }

        if (guns != null)
        {
            int addLevels = Mathf.Max(0, backpackMaxLevel - backpackLevel);
            backpackLevel = backpackMaxLevel;
            foreach (ShootingController gun in guns)
            {
                if (gun == null) continue;
                gun.maxMagazines += magazinesPerLevel * addLevels;
                gun.AddMagazines(gun.maxMagazines); // 補到上限，會更新右下角的 x 數字
            }
        }
        AfterPurchase();
    }

    private void AfterPurchase()
    {
        if (upgradeManager != null) upgradeManager.Refresh(); // 更新商店上方的金錢
        RefreshButtons();
    }

    public void RefreshButtons()
    {
        int money = Money;

        if (armorLabel != null && armor != null)
        {
            if (armorLevel < armorMaxLevel)
            {
                int cost = Cost(armorCosts, armorLevel);
                armorLabel.text = $"防彈衣  Lv.{armorLevel}    {armor.maxArmor} > {armorPerLevel * (armorLevel + 1)}    ${cost}";
                if (armorButton != null) armorButton.interactable = money >= cost;
            }
            else if (!armor.IsFull)
            {
                armorLabel.text = $"修補防彈衣    {armor.currentArmor}/{armor.maxArmor}    ${RepairCost}";
                if (armorButton != null) armorButton.interactable = money >= RepairCost;
            }
            else
            {
                armorLabel.text = $"防彈衣  Lv.{armorLevel}    {armor.maxArmor}    已滿級";
                if (armorButton != null) armorButton.interactable = false;
            }
        }

        if (backpackLabel != null && guns != null && guns.Length > 0)
        {
            int capacity = guns[0].maxMagazines;
            if (backpackLevel < backpackMaxLevel)
            {
                int cost = Cost(backpackCosts, backpackLevel);
                backpackLabel.text = $"背包  Lv.{backpackLevel}    彈匣上限 {capacity} > {capacity + magazinesPerLevel}    ${cost}";
                if (backpackButton != null) backpackButton.interactable = money >= cost;
            }
            else
            {
                backpackLabel.text = $"背包  Lv.{backpackLevel}    彈匣上限 {capacity}    已滿級";
                if (backpackButton != null) backpackButton.interactable = false;
            }
        }
    }
}
