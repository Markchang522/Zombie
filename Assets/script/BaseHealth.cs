using UnityEngine;
using UnityEngine.UI;

public class BaseHealth : MonoBehaviour
{
    [Header("Base Health Settings")]
    public int maxHealth = 500;
    public int currentHealth;
    public bool isDestroyed = false;

    [Header("UI")]
    public Slider healthSlider;
    [Tooltip("被攻擊時在血條下方閃爍 BASE UNDER ATTACK!（BaseAttackAlert，沒有的話會自動加上）")]
    public bool enableAttackAlert = true;

    /// <summary>受到傷害時觸發：傷害量</summary>
    public event System.Action<int> Damaged;

    void Awake()
    {
        currentHealth = maxHealth;
        isDestroyed = false;

        if (enableAttackAlert && GetComponent<BaseAttackAlert>() == null)
        {
            gameObject.AddComponent<BaseAttackAlert>();
        }

        if (healthSlider != null)
        {
            healthSlider.maxValue = maxHealth;
            healthSlider.value = currentHealth;
        }
    }

    public void TakeDamage(int damageAmount)
    {
        if (isDestroyed || damageAmount <= 0) return;

        currentHealth -= damageAmount;
        Damaged?.Invoke(damageAmount);

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            UpdateHealthUI();
            OnBaseDestroyed();
        }
        else
        {
            UpdateHealthUI();
        }
    }

    public void ReviveBase()
    {
        isDestroyed = false;
        currentHealth = maxHealth;
        UpdateHealthUI();
    }

    private void UpdateHealthUI()
    {
        if (healthSlider != null)
        {
            healthSlider.value = currentHealth;
        }
    }

    private void OnBaseDestroyed()
    {
        if (isDestroyed) return;
        isDestroyed = true;

        if (GameOverManager.Instance != null)
        {
            GameOverManager.Instance.TriggerGameOver("BASE DESTROYED");
        }
    }
}
