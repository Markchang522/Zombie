using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 基地受攻擊提示：基地被打時，在基地血條下方閃爍「BASE UNDER ATTACK!」，
/// 血條同時閃紅；持續被打就一直顯示，停止被打幾秒後自動消失。
/// BaseHealth 會自動加上這個元件，文字由程式產生，場景不需要設定。
/// </summary>
[RequireComponent(typeof(BaseHealth))]
public class BaseAttackAlert : MonoBehaviour
{
    [Header("Alert Text（提示文字）")]
    public string message = "BASE UNDER ATTACK!";
    [Tooltip("在提示後面顯示基地剩餘血量百分比")]
    public bool showHealthPercent = true;
    public Color textColor = new Color(1f, 0.25f, 0.2f, 1f);
    public float fontSize = 36f;
    [Tooltip("最後一次被打後，提示還會顯示幾秒")]
    public float holdTime = 3f;
    [Tooltip("閃爍速度（每秒幾下）")]
    public float blinkRate = 2.5f;
    [Tooltip("提示離血條下緣多遠（像素）")]
    public float offsetBelowBar = 10f;

    [Header("Health Bar Flash（血條閃紅）")]
    public bool flashHealthBar = true;
    public Color barFlashColor = new Color(1f, 0.15f, 0.1f, 1f);
    public float barFlashDuration = 0.25f;

    [Header("Sound（可選）")]
    public AudioClip alertSound;
    [Range(0f, 1f)] public float alertVolume = 0.8f;
    [Tooltip("警告音最短間隔（秒），避免一直被打時吵個不停")]
    public float alertSoundCooldown = 6f;

    private BaseHealth baseHealth;
    private TextMeshProUGUI alertText;
    /// <summary>警告文字（HudVisibility 用來在購買頁面、遊戲結束時隱藏）</summary>
    public TextMeshProUGUI AlertText => alertText;
    private Image barFill;
    private Color barFillColor;
    private float lastHitTime = -999f;
    private float lastSoundTime = -999f;
    private float barFlashTimeLeft;

    void Awake()
    {
        baseHealth = GetComponent<BaseHealth>();
    }

    void OnEnable()
    {
        if (baseHealth != null) baseHealth.Damaged += OnDamaged;
    }

    void OnDisable()
    {
        if (baseHealth != null) baseHealth.Damaged -= OnDamaged;
    }

    void Start()
    {
        if (baseHealth.healthSlider != null && baseHealth.healthSlider.gameObject.activeInHierarchy && baseHealth.healthSlider.fillRect != null)
        {
            barFill = baseHealth.healthSlider.fillRect.GetComponent<Image>();
            if (barFill != null) barFillColor = barFill.color;
        }

        alertText = CreateAlertText();
        alertText.gameObject.SetActive(false);
    }

    private void OnDamaged(int amount)
    {
        lastHitTime = Time.time;
        barFlashTimeLeft = barFlashDuration;

        if (alertSound != null && Time.time - lastSoundTime >= alertSoundCooldown)
        {
            lastSoundTime = Time.time;
            AudioSource.PlayClipAtPoint(alertSound, Camera.main != null ? Camera.main.transform.position : transform.position, alertVolume);
        }
    }

    void Update()
    {
        bool alerting = !baseHealth.isDestroyed && Time.time - lastHitTime <= holdTime;

        if (alertText != null)
        {
            if (alertText.gameObject.activeSelf != alerting) alertText.gameObject.SetActive(alerting);

            if (alerting)
            {
                string text = message;
                if (showHealthPercent && baseHealth.maxHealth > 0)
                {
                    int percent = Mathf.CeilToInt(100f * baseHealth.currentHealth / baseHealth.maxHealth);
                    text += $"  {percent}%";
                }
                alertText.text = text;

                // 閃爍：在 35% ~ 100% 不透明之間來回
                float blink = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Cos((Time.time - lastHitTime) * blinkRate * Mathf.PI * 2f));
                Color c = textColor;
                c.a *= blink;
                alertText.color = c;
            }
        }

        if (barFill != null && flashHealthBar)
        {
            if (barFlashTimeLeft > 0f)
            {
                barFlashTimeLeft -= Time.deltaTime;
                barFill.color = Color.Lerp(barFillColor, barFlashColor, Mathf.Clamp01(barFlashTimeLeft / barFlashDuration));
            }
            else if (barFill.color != barFillColor)
            {
                barFill.color = barFillColor;
            }
        }
    }

    private TextMeshProUGUI CreateAlertText()
    {
        GameObject go = new GameObject("BaseAttackAlert", typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        RectTransform rect = go.GetComponent<RectTransform>();

        Slider slider = baseHealth.healthSlider;
        TextMeshProUGUI hpText = baseHealth.healthText;
        bool aboveNumber = hpText != null;
        if (aboveNumber)
        {
            // 有基地血量數字（左下角）：提示放在數字正上方，靠左對齊
            RectTransform hr = hpText.rectTransform;
            rect.SetParent(hr.parent, false);
            rect.anchorMin = hr.anchorMin;
            rect.anchorMax = hr.anchorMax;
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = hr.anchoredPosition + new Vector2(0f, HudText.HeightOf(hpText) + offsetBelowBar);
        }
        else if (slider != null)
        {
            // 掛在基地血條底下，跟著血條的位置走
            rect.SetParent(slider.transform, false);
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -offsetBelowBar);
        }
        else
        {
            // 沒有血條：自己開一個畫布，放在畫面上方中間
            GameObject canvasObj = new GameObject("BaseAttackAlertCanvas", typeof(RectTransform));
            canvasObj.layer = go.layer;
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            rect.SetParent(canvasObj.transform, false);
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -120f);
        }

        // 父物件（血條）可能有縮放，抵銷掉才不會字變形
        Vector3 parentScale = rect.parent.lossyScale;
        Vector3 canvasScale = rect.GetComponentInParent<Canvas>().rootCanvas.transform.lossyScale;
        if (parentScale.x > 0f && parentScale.y > 0f)
        {
            rect.localScale = new Vector3(canvasScale.x / parentScale.x, canvasScale.y / parentScale.y, 1f);
        }
        rect.sizeDelta = new Vector2(700f, fontSize * 1.5f);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.text = message;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.color = textColor;
        text.alignment = aboveNumber ? TextAlignmentOptions.BottomLeft : TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }
}
