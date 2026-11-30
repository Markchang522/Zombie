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

    void Awake()
    {
        currentHealth = maxHealth;
        isDestroyed = false;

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
