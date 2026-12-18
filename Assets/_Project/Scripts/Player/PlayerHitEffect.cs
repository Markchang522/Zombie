using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 玩家受攻擊特效：畫面四周紅框閃一下、鏡頭晃動、手把震動、
/// 紅色方向指示（從哪裡被打），以及低血量時持續的紅框心跳。
/// PlayerHealth 會自動加上這個元件，畫面由程式產生，場景不需要設定。
/// </summary>
[RequireComponent(typeof(PlayerHealth))]
public class PlayerHitEffect : MonoBehaviour
{
    [Header("Screen Flash（畫面紅框）")]
    public Color flashColor = new Color(0.75f, 0f, 0f, 1f);
    [Tooltip("每次受傷紅框最少多亮（0 ~ 1）")]
    [Range(0f, 1f)] public float minFlashAlpha = 0.35f;
    [Tooltip("紅框消退速度（每秒減少的不透明度）")]
    public float flashFadeSpeed = 1.5f;

    [Header("Low Health（低血量）")]
    [Tooltip("血量低於這個比例時，畫面四周持續泛紅並跳動")]
    [Range(0f, 1f)] public float lowHealthThreshold = 0.3f;
    [Range(0f, 1f)] public float lowHealthMaxAlpha = 0.45f;
    [Tooltip("心跳速度（每秒幾下）")]
    public float heartbeatRate = 1.2f;

    [Header("Camera Shake（鏡頭晃動）")]
    public bool enableShake = true;
    [Tooltip("晃動幅度（攝影機的 Local 座標單位）")]
    public float shakeAmount = 0.03f;
    public float shakeDuration = 0.2f;

    [Header("Gamepad Rumble（手把震動）")]
    public bool enableRumble = true;
    [Range(0f, 1f)] public float rumbleLow = 0.4f;
    [Range(0f, 1f)] public float rumbleHigh = 0.6f;
    public float rumbleDuration = 0.15f;

    [Header("Damage Direction（受攻擊方向）")]
    public bool showDirection = true;
    [Tooltip("指示離畫面中心多遠（像素，以 1080p 為準）")]
    public float indicatorRadius = 300f;
    public float indicatorDuration = 1.2f;

    [Header("Sound（可選）")]
    public AudioClip hitSound;
    [Range(0f, 1f)] public float hitSoundVolume = 0.8f;

    private class Indicator
    {
        public RectTransform pivot;
        public Image image;
        public Vector3 source;
        public float timeLeft;
    }

    private PlayerHealth health;
    private PlayerController controller;
    private Transform cameraTransform;
    private Vector3 cameraBasePosition;
    private bool hasCameraBase;

    private Canvas canvas;
    private Image vignette;
    private float flashAlpha;
    private float shakeTimeLeft;
    private float rumbleTimeLeft;
    private readonly List<Indicator> indicators = new List<Indicator>();

    private static Sprite vignetteSprite;
    private static Sprite indicatorSprite;

    void Awake()
    {
        health = GetComponent<PlayerHealth>();
        controller = GetComponent<PlayerController>();
    }

    void OnEnable()
    {
        if (health != null) health.Damaged += OnDamaged;
    }

    void OnDisable()
    {
        if (health != null) health.Damaged -= OnDamaged;
        StopRumble();
    }

    void Start()
    {
        cameraTransform = controller != null && controller.cameraTransform != null
            ? controller.cameraTransform
            : (Camera.main != null ? Camera.main.transform : null);

        if (cameraTransform != null)
        {
            cameraBasePosition = cameraTransform.localPosition;
            hasCameraBase = true;
        }

        BuildUI();
    }

    private void OnDamaged(int amount, Vector3? source)
    {
        float ratio = health.maxHealth > 0 ? (float)amount / health.maxHealth : 0.1f;
        flashAlpha = Mathf.Clamp01(Mathf.Max(flashAlpha, minFlashAlpha + ratio * 2f));

        if (enableShake) Shake(shakeDuration, shakeAmount);

        if (enableRumble && Gamepad.current != null)
        {
            Gamepad.current.SetMotorSpeeds(rumbleLow, rumbleHigh);
            rumbleTimeLeft = rumbleDuration;
        }

        if (showDirection && source.HasValue) ShowIndicator(source.Value);

        if (hitSound != null) AudioSource.PlayClipAtPoint(hitSound, transform.position, hitSoundVolume);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;

        // 紅框：受傷閃光逐漸消退，低血量時保持一個跳動的底色
        flashAlpha = Mathf.Max(0f, flashAlpha - flashFadeSpeed * dt);
        float lowAlpha = 0f;
        if (!health.isDead && health.maxHealth > 0)
        {
            float hp = (float)health.currentHealth / health.maxHealth;
            if (hp < lowHealthThreshold)
            {
                float severity = 1f - hp / lowHealthThreshold;
                float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * heartbeatRate * Mathf.PI * 2f);
                lowAlpha = lowHealthMaxAlpha * severity * pulse;
            }
        }
        if (health.isDead) flashAlpha = 0f; // 死亡後交給 You Died 畫面

        if (vignette != null)
        {
            Color c = flashColor;
            c.a = Mathf.Max(flashAlpha, lowAlpha);
            vignette.color = c;
            vignette.enabled = c.a > 0.001f;
        }

        UpdateIndicators(dt);

        if (rumbleTimeLeft > 0f)
        {
            rumbleTimeLeft -= dt;
            if (rumbleTimeLeft <= 0f) StopRumble();
        }
    }

    // 放在 LateUpdate，才不會被 PlayerController 的視角旋轉蓋掉
    void LateUpdate()
    {
        if (!hasCameraBase || cameraTransform == null) return;

        if (shakeTimeLeft > 0f && !health.isDead)
        {
            shakeTimeLeft -= Time.unscaledDeltaTime;
            float strength = currentShakeAmount * Mathf.Clamp01(shakeTimeLeft / Mathf.Max(currentShakeDuration, 0.0001f));
            cameraTransform.localPosition = cameraBasePosition + Random.insideUnitSphere * strength;
        }
        else if (cameraTransform.localPosition != cameraBasePosition)
        {
            shakeTimeLeft = 0f;
            cameraTransform.localPosition = cameraBasePosition;
        }
    }

    private float currentShakeDuration;
    private float currentShakeAmount;

    /// <summary>
    /// 讓畫面震動（其他腳本也可以呼叫，例如 Boss 怒吼）。
    /// 統一由這裡處理，才不會跟受傷震動互相蓋掉、或讓攝影機停在偏移的位置。
    /// </summary>
    public void Shake(float duration, float amount)
    {
        if (duration <= 0f || amount <= 0f) return;
        // 正在震的比較強就保留，不要被比較弱的蓋掉
        float remainingStrength = shakeTimeLeft > 0f
            ? currentShakeAmount * Mathf.Clamp01(shakeTimeLeft / Mathf.Max(currentShakeDuration, 0.0001f))
            : 0f;
        if (amount < remainingStrength) return;

        currentShakeDuration = duration;
        currentShakeAmount = amount;
        shakeTimeLeft = duration;
    }

    private void StopRumble()
    {
        rumbleTimeLeft = 0f;
        if (Gamepad.current != null) Gamepad.current.SetMotorSpeeds(0f, 0f);
    }

    // ---------------- 方向指示 ----------------

    private void ShowIndicator(Vector3 source)
    {
        // 同一個方向附近已經有指示就重複使用，避免連射時疊一堆
        foreach (Indicator existing in indicators)
        {
            if (existing.timeLeft > 0f && Vector3.Distance(existing.source, source) < 5f)
            {
                existing.source = source;
                existing.timeLeft = indicatorDuration;
                return;
            }
        }

        Indicator indicator = indicators.Find(i => i.timeLeft <= 0f);
        if (indicator == null)
        {
            indicator = CreateIndicator();
            indicators.Add(indicator);
        }
        indicator.source = source;
        indicator.timeLeft = indicatorDuration;
    }

    private void UpdateIndicators(float dt)
    {
        Transform view = cameraTransform != null ? cameraTransform : transform;

        foreach (Indicator indicator in indicators)
        {
            if (indicator.timeLeft <= 0f || health.isDead)
            {
                indicator.timeLeft = 0f;
                indicator.image.enabled = false;
                continue;
            }

            indicator.timeLeft -= dt;

            // 以鏡頭水平朝向為準，算攻擊者在左右前後哪個方向
            Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up);
            Vector3 toSource = Vector3.ProjectOnPlane(indicator.source - transform.position, Vector3.up);
            float angle = forward.sqrMagnitude > 0.0001f && toSource.sqrMagnitude > 0.0001f
                ? Vector3.SignedAngle(forward, toSource, Vector3.up)
                : 0f;
            indicator.pivot.localRotation = Quaternion.Euler(0f, 0f, -angle);

            Color c = flashColor;
            c.a = Mathf.Clamp01(indicator.timeLeft / indicatorDuration) * 0.9f;
            indicator.image.color = c;
            indicator.image.enabled = true;
        }
    }

    // ---------------- 產生畫面 ----------------

    private void BuildUI()
    {
        GameObject canvasObj = new GameObject("PlayerHitEffectCanvas", typeof(RectTransform));
        canvasObj.layer = LayerMask.NameToLayer("UI");
        canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1; // 畫在血條、子彈數等 HUD 的下面

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject vignetteObj = new GameObject("Vignette", typeof(RectTransform));
        vignetteObj.layer = canvasObj.layer;
        RectTransform rect = vignetteObj.GetComponent<RectTransform>();
        rect.SetParent(canvasObj.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;

        vignette = vignetteObj.AddComponent<Image>();
        vignette.sprite = GetVignetteSprite();
        vignette.raycastTarget = false;
        vignette.enabled = false;
    }

    private Indicator CreateIndicator()
    {
        GameObject pivotObj = new GameObject("HitDirection", typeof(RectTransform));
        pivotObj.layer = canvas.gameObject.layer;
        RectTransform pivot = pivotObj.GetComponent<RectTransform>();
        pivot.SetParent(canvas.transform, false);
        pivot.anchorMin = pivot.anchorMax = new Vector2(0.5f, 0.5f);
        pivot.sizeDelta = Vector2.zero;

        GameObject imageObj = new GameObject("Arc", typeof(RectTransform));
        imageObj.layer = pivotObj.layer;
        RectTransform imageRect = imageObj.GetComponent<RectTransform>();
        imageRect.SetParent(pivot, false);
        imageRect.sizeDelta = new Vector2(260f, 70f);
        imageRect.anchoredPosition = new Vector2(0f, indicatorRadius); // 在中心正上方，轉 pivot 就會繞著中心轉

        Image image = imageObj.AddComponent<Image>();
        image.sprite = GetIndicatorSprite();
        image.raycastTarget = false;
        image.enabled = false;

        return new Indicator { pivot = pivot, image = image };
    }

    // 中間透明、越靠近畫面邊緣越紅的漸層
    private static Sprite GetVignetteSprite()
    {
        if (vignetteSprite != null) return vignetteSprite;

        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.4142f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        vignetteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return vignetteSprite;
    }

    // 一道往外彎的柔邊弧形
    private static Sprite GetIndicatorSprite()
    {
        if (indicatorSprite != null) return indicatorSprite;

        const int w = 256, h = 64;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f;          // -1 ~ 1
                float v = (y + 0.5f) / h;                     // 0 ~ 1
                float center = 0.35f + 0.3f * (1f - u * u);   // 弧線：中間高、兩邊低
                float band = 1f - Mathf.Clamp01(Mathf.Abs(v - center) / 0.22f);
                float edge = 1f - Mathf.Clamp01((Mathf.Abs(u) - 0.6f) / 0.4f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, band * band * edge));
            }
        }
        tex.Apply();
        indicatorSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        return indicatorSprite;
    }
}
