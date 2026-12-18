using UnityEngine;
using UnityEngine.UI;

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

    private void UpdateHealthUI()
    {
        if (healthSlider != null)
        {
            healthSlider.value = currentHealth;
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
