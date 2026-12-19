using TMPro;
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
    [Tooltip("被攻擊時閃爍 BASE UNDER ATTACK!（BaseAttackAlert，沒有的話會自動加上）")]
    public bool enableAttackAlert = true;

    [Tooltip("基地血量數字文字。留空且勾選 Auto Create 時，會複製子彈數文字的樣式放在畫面左下角")]
    public TextMeshProUGUI healthText;
    [Tooltip("勾選：自動在畫面左下角產生基地血量數字，並隱藏原本的基地血條")]
    public bool autoCreateHealthTextBottomLeft = true;
    [Tooltip("左下角數字離畫面邊緣多遠（UI 像素）")]
    public Vector2 healthTextMargin = new Vector2(30f, 30f);
    [Tooltip("基地血量低於這個比例時數字變紅")]
    [Range(0f, 1f)] public float lowHealthRatio = 0.3f;
    public Color healthTextColor = new Color(0.55f, 0.8f, 1f, 1f);
    public Color lowHealthTextColor = new Color(1f, 0.3f, 0.3f, 1f);

    /// <summary>受到傷害時觸發：傷害量</summary>
    public event System.Action<int> Damaged;

    void Awake()
    {
        currentHealth = maxHealth;
        isDestroyed = false;

        if (healthSlider != null)
        {
            healthSlider.maxValue = maxHealth;
            healthSlider.value = currentHealth;
        }

        // 要在 BaseAttackAlert 之前建好，警告文字才能貼在數字上方
        if (healthText == null && autoCreateHealthTextBottomLeft) CreateHealthTextBottomLeft();
        UpdateHealthUI();

        if (enableAttackAlert && GetComponent<BaseAttackAlert>() == null)
        {
            gameObject.AddComponent<BaseAttackAlert>();
        }
    }

    /// <summary>複製子彈數文字（同字型、同大小），放在畫面左下角當基地血量數字，並隱藏基地血條</summary>
    private void CreateHealthTextBottomLeft()
    {
        TextMeshProUGUI text = HudText.CloneAmmoText("BaseHealthText");
        if (text == null)
        {
            Debug.LogWarning("[BaseHealth] 找不到子彈數文字（ShootingController.ammoText），保留原本的基地血條。", this);
            return;
        }

        RectTransform r = text.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0f, 0f);
        r.pivot = new Vector2(0f, 0f);
        r.anchoredPosition = healthTextMargin;
        r.sizeDelta = new Vector2(Mathf.Max(r.sizeDelta.x, 420f), r.sizeDelta.y);
        text.horizontalAlignment = HorizontalAlignmentOptions.Left;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        healthText = text;

        if (healthSlider != null) healthSlider.gameObject.SetActive(false);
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

        if (healthText != null)
        {
            healthText.text = $"BASE {currentHealth} / {maxHealth}";
            bool low = maxHealth > 0 && currentHealth <= maxHealth * lowHealthRatio;
            healthText.color = low ? lowHealthTextColor : healthTextColor;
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
