using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerHealth : MonoBehaviour
{
    [Header("Health Settings")]
    public int maxHealth = 100;
    public int currentHealth;
    public bool isDead = false;

    [Header("Auto Regen Settings")]
    public bool enableAutoRegen = false; // 是否開啟自動回血
    public float regenDelay = 3f;       // 受傷後隔幾秒開始回血
    public float regenRate = 5f;        // 每秒回復幾點血量

    [Header("UI")]
    public Slider healthSlider;
    [Tooltip("血量數字文字。留空且勾選 Auto Create 時，會複製子彈數文字放在它正上方")]
    public TextMeshProUGUI healthText;
    [Tooltip("勾選：自動在子彈數上方產生血量數字，並隱藏原本的血條")]
    public bool autoCreateHealthTextAboveAmmo = true;
    [Tooltip("血量數字跟子彈數之間的間距（UI 像素）")]
    public float healthTextSpacing = 6f;
    [Tooltip("血量低於這個比例時數字變紅")]
    [Range(0f, 1f)] public float lowHealthRatio = 0.3f;
    public Color healthTextColor = Color.white;
    public Color lowHealthTextColor = new Color(1f, 0.3f, 0.3f, 1f);

    [Header("Hit Effect")]
    [Tooltip("受傷時畫面閃紅、鏡頭晃動、手把震動、顯示受攻擊方向（PlayerHitEffect，沒有的話會自動加上）")]
    public bool enableHitEffect = true;

    /// <summary>受到傷害時觸發：傷害量、攻擊來源位置（不知道來源時為 null）</summary>
    public event System.Action<int, Vector3?> Damaged;

    private float lastDamageTime;
    private float regenBuffer = 0f;

    void Awake()
    {
        currentHealth = maxHealth;
        isDead = false;

        if (enableHitEffect && GetComponent<PlayerHitEffect>() == null)
        {
            gameObject.AddComponent<PlayerHitEffect>();
        }

        if (healthSlider != null)
        {
            healthSlider.maxValue = maxHealth;
            healthSlider.value = currentHealth;
        }
    }

    void Update()
    {
        if (!enableAutoRegen || isDead || currentHealth >= maxHealth) return;

        // 距離上次受傷超過指定秒數才開始回血
        if (Time.time - lastDamageTime >= regenDelay)
        {
            regenBuffer += regenRate * Time.deltaTime;

            if (regenBuffer >= 1f)
            {
                int healAmount = Mathf.FloorToInt(regenBuffer);
                regenBuffer -= healAmount;

                currentHealth = Mathf.Min(currentHealth + healAmount, maxHealth);
                UpdateHealthUI();
            }
        }
    }

    public void TakeDamage(int damageAmount)
    {
        ApplyDamage(damageAmount, null);
    }

    // 帶有攻擊者位置的版本：畫面上會顯示從哪個方向被打
    public void TakeDamage(int damageAmount, Vector3 sourcePosition)
    {
        ApplyDamage(damageAmount, sourcePosition);
    }

    private void ApplyDamage(int damageAmount, Vector3? sourcePosition)
    {
        if (isDead || damageAmount <= 0) return;

        // 有防彈衣時先扣護甲，扣完才扣血（受傷特效照樣播放）
        BodyArmor armor = GetComponent<BodyArmor>();
        if (armor != null)
        {
            int remaining = armor.Absorb(damageAmount);
            if (remaining <= 0)
            {
                Damaged?.Invoke(damageAmount, sourcePosition);
                return;
            }
            damageAmount = remaining;
        }

        currentHealth -= damageAmount;
        lastDamageTime = Time.time; // 重置回血倒數計時
        regenBuffer = 0f;

        Damaged?.Invoke(damageAmount, sourcePosition);

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            UpdateHealthUI();
            Die();
        }
        else
        {
            UpdateHealthUI();
        }
    }

    /// <summary>回復指定血量（供醫療站補血區、補血道具呼叫）</summary>
    public void Heal(float amount)
    {
        if (isDead || amount <= 0f || currentHealth >= maxHealth) return;

        int healInt = Mathf.RoundToInt(amount);
        if (healInt <= 0) return;

        currentHealth = Mathf.Min(currentHealth + healInt, maxHealth);
        UpdateHealthUI();
    }

    public void RevivePlayer()
    {
        isDead = false;
        currentHealth = maxHealth;
        regenBuffer = 0f;
        lastDamageTime = Time.time;
        UpdateHealthUI();
    }

    void Start()
    {
        if (healthText == null && autoCreateHealthTextAboveAmmo) CreateHealthTextAboveAmmo();
        UpdateHealthUI();
    }

    /// <summary>複製子彈數文字（同字型、同樣式、同父物件），放在它正上方當血量數字，並隱藏血條</summary>
    private void CreateHealthTextAboveAmmo()
    {
        TextMeshProUGUI ammo = HudText.FindAmmoText();
        TextMeshProUGUI copy = HudText.CloneAmmoText("HealthText");
        if (ammo == null || copy == null)
        {
            Debug.LogWarning("[PlayerHealth] 找不到子彈數文字（ShootingController.ammoText），保留原本的血條。", this);
            return;
        }

        copy.rectTransform.anchoredPosition = ammo.rectTransform.anchoredPosition
                                              + new Vector2(0f, HudText.HeightOf(ammo) + healthTextSpacing);
        healthText = copy;

        if (healthSlider != null) healthSlider.gameObject.SetActive(false);
    }

    private void UpdateHealthUI()
    {
        if (healthSlider != null)
        {
            healthSlider.value = currentHealth;
        }

        if (healthText != null)
        {
            healthText.text = $"HP {currentHealth} / {maxHealth}";
            bool low = maxHealth > 0 && currentHealth <= maxHealth * lowHealthRatio;
            healthText.color = low ? lowHealthTextColor : healthTextColor;
        }
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        Debug.Log("Player has died!");

        if (GameOverManager.Instance != null)
        {
            GameOverManager.Instance.TriggerPlayerDied();
        }
    }
}
