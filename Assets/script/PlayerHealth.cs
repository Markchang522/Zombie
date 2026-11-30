using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    [Header("Health Settings")]
    public int maxHealth = 100;
    public int currentHealth;
    public bool isDead = false;

    [Header("Auto Regen Settings")]
    public bool enableAutoRegen = true; // 是否開啟自動回血
    public float regenDelay = 3f;       // 受傷後隔幾秒開始回血
    public float regenRate = 5f;        // 每秒回復幾點血量

    [Header("UI")]
    public Slider healthSlider;

    private float lastDamageTime;
    private float regenBuffer = 0f;

    void Awake()
    {
        currentHealth = maxHealth;
        isDead = false;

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
        if (isDead || damageAmount <= 0) return;

        currentHealth -= damageAmount;
        lastDamageTime = Time.time; // 重置回血倒數計時
        regenBuffer = 0f;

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
            GameOverManager.Instance.TriggerGameOver("YOU DIED");
        }
    }
}