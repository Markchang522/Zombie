using UnityEngine;
using TMPro; // 使用 TextMeshPro 必須引入

public class MoneyManager : MonoBehaviour
{
    public static MoneyManager Instance; // 讓殭屍腳本可以直接呼叫

    [Header("Money Settings")]
    public int currentMoney = 0;

    [Header("UI")]
    public TextMeshProUGUI moneyText;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void Start()
    {
        UpdateMoneyUI();
    }

    /// <summary>成功花錢時觸發（參數：花了多少），教學用來偵測玩家有沒有買東西</summary>
    public static event System.Action<int> MoneySpent;

    // 增加金錢（打倒殭屍時呼叫）
    public void AddMoney(int amount)
    {
        currentMoney += amount;
        UpdateMoneyUI();
    }

    // 扣除金錢（預留給以後買武器或砲台用）
    public bool SpendMoney(int amount)
    {
        if (currentMoney >= amount)
        {
            currentMoney -= amount;
            UpdateMoneyUI();
            MoneySpent?.Invoke(amount);
            return true;
        }
        return false;
    }

    private void UpdateMoneyUI()
    {
        if (moneyText != null)
        {
            moneyText.text = "$ " + currentMoney;
        }
    }
}
