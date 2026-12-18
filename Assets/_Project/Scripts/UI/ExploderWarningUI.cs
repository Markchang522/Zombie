using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 自爆殭屍畫面提示：
/// 1. 有自爆殭屍接近時，畫面上方閃爍 "EXPLODER INCOMING" 與最近的距離；快爆炸時改成 "TAKE COVER!"
/// 2. 自爆殭屍在畫面內：頭上顯示閃爍的紅色 ▼ 標記
/// 3. 自爆殭屍在畫面外：畫面中央周圍顯示指向牠的箭頭
/// 第一隻自爆殭屍出現時由 ZombieExploder 自動產生，場景不需要設定。
/// </summary>
public class ExploderWarningUI : MonoBehaviour
{
    private static ExploderWarningUI instance;

    [Header("Range")]
    [Tooltip("自爆殭屍離玩家多近才開始提示")]
    public float warnDistance = 120f;
    [Tooltip("最多同時顯示幾個標記／箭頭")]
    public int maxMarkers = 8;

    [Header("Look")]
    public Color warnColor = new Color(1f, 0.55f, 0.1f, 1f);
    public Color dangerColor = new Color(1f, 0.1f, 0.05f, 1f);
    public float fontSize = 40f;
    [Tooltip("提示文字離畫面中心的高度（像素，以 1080p 為準）")]
    public float textOffsetY = 300f;
    [Tooltip("畫面外箭頭離畫面中心多遠（像素，以 1080p 為準）")]
    public float arrowRadius = 260f;
    [Tooltip("頭上標記比殭屍頭頂再高多少（世界單位）")]
    public float markerHeightOffset = 3f;

    private class Marker
    {
        public RectTransform rect;
        public Image image;
    }

    private RectTransform canvasRect;
    private TextMeshProUGUI warningText;
    private readonly List<Marker> markers = new List<Marker>();
    private readonly List<ZombieExploder> nearby = new List<ZombieExploder>();
    private PlayerHealth playerHealth;
    private Camera playerCamera;
    private static Sprite triangleSprite;

    public static void Ensure()
    {
        if (instance != null) return;
        instance = new GameObject("ExploderWarningUI").AddComponent<ExploderWarningUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        BuildUI();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void LateUpdate()
    {
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        playerCamera = GetPlayerCamera();

        nearby.Clear();
        bool playerAlive = playerHealth != null && !playerHealth.isDead && playerCamera != null && playerCamera.isActiveAndEnabled;
        float nearest = Mathf.Infinity;
        bool danger = false;

        if (playerAlive)
        {
            Vector3 p = playerHealth.transform.position;
            foreach (ZombieExploder z in ZombieExploder.Active)
            {
                if (z == null || !z.IsAlive) continue;
                float d = Vector3.Distance(p, z.transform.position);
                if (d > warnDistance) continue;

                nearby.Add(z);
                nearest = Mathf.Min(nearest, d);
                if (z.IsFusing && d <= z.explosionRadius * 1.3f) danger = true;
            }
            nearby.Sort((a, b) =>
                (a.transform.position - p).sqrMagnitude.CompareTo((b.transform.position - p).sqrMagnitude));
        }

        UpdateText(nearest, danger);
        UpdateMarkers();
    }

    private void UpdateText(float nearest, bool danger)
    {
        if (nearby.Count == 0)
        {
            warningText.enabled = false;
            return;
        }

        float blinkRate = danger ? 8f : 3f;
        float alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * blinkRate * Mathf.PI);
        Color c = danger ? dangerColor : warnColor;
        c.a = alpha;

        warningText.enabled = true;
        warningText.color = c;
        warningText.text = danger
            ? "!! TAKE COVER !!"
            : $"! EXPLODER INCOMING !  {Mathf.RoundToInt(nearest)}m" + (nearby.Count > 1 ? $"  x{nearby.Count}" : "");
    }

    private void UpdateMarkers()
    {
        int count = Mathf.Min(nearby.Count, maxMarkers);
        while (markers.Count < count) markers.Add(CreateMarker());

        for (int i = 0; i < markers.Count; i++)
        {
            Marker m = markers[i];
            if (i >= count)
            {
                m.image.enabled = false;
                continue;
            }

            ZombieExploder z = nearby[i];
            Vector3 head = z.transform.position + Vector3.up * (z.explosionHeight * 2f + markerHeightOffset);
            // 用 Viewport 判斷（VR 分割畫面時攝影機只佔半個螢幕，用 Screen.width 會判斷錯）
            Vector3 viewport = playerCamera.WorldToViewportPoint(head);
            bool onScreen = viewport.z > 0f && viewport.x > 0f && viewport.x < 1f && viewport.y > 0f && viewport.y < 1f;

            float blinkRate = z.IsFusing ? 10f : 4f;
            Color c = z.IsFusing ? dangerColor : warnColor;
            c.a = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * blinkRate * Mathf.PI);
            m.image.color = c;
            m.image.enabled = true;

            if (onScreen)
            {
                // 頭上的 ▼ 標記，越近越大
                Vector2 local = HeadToCanvasLocal(head);
                float d = Vector3.Distance(playerCamera.transform.position, z.transform.position);
                float size = Mathf.Lerp(46f, 24f, Mathf.Clamp01(d / warnDistance));
                m.rect.anchoredPosition = local;
                m.rect.sizeDelta = new Vector2(size, size);
                m.rect.localRotation = Quaternion.Euler(0f, 0f, 180f);
            }
            else
            {
                // 畫面外：中央周圍的箭頭指向牠
                Vector3 forward = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up);
                Vector3 to = Vector3.ProjectOnPlane(z.transform.position - playerCamera.transform.position, Vector3.up);
                float angle = forward.sqrMagnitude > 0.0001f && to.sqrMagnitude > 0.0001f
                    ? Vector3.SignedAngle(forward, to, Vector3.up)
                    : 0f;
                float rad = -angle * Mathf.Deg2Rad;
                m.rect.anchoredPosition = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad)) * arrowRadius;
                m.rect.sizeDelta = new Vector2(44f, 44f);
                m.rect.localRotation = Quaternion.Euler(0f, 0f, -angle);
            }
        }
    }

    private Camera GetPlayerCamera()
    {
        if (playerHealth != null)
        {
            PlayerController pc = playerHealth.GetComponent<PlayerController>();
            if (pc != null && pc.cameraTransform != null)
            {
                Camera cam = pc.cameraTransform.GetComponent<Camera>();
                if (cam != null) return cam;
            }
        }
        return Camera.main;
    }

    // 殭屍頭頂的世界座標 → Canvas 上的位置
    private Vector2 HeadToCanvasLocal(Vector3 head)
    {
        Canvas canvas = canvasRect.GetComponent<Canvas>();

        // VR：Canvas 被 VRStereoRig 轉成 World Space 放在眼前，
        // 從眼睛往殭屍頭頂拉一條線，看它穿過 Canvas 平面的哪個位置
        if (canvas != null && canvas.renderMode == RenderMode.WorldSpace)
        {
            Vector3 eye = playerCamera.transform.position;
            Ray ray = new Ray(eye, head - eye);
            Plane plane = new Plane(canvasRect.forward, canvasRect.position);
            if (plane.Raycast(ray, out float enter))
            {
                return canvasRect.InverseTransformPoint(ray.GetPoint(enter));
            }
            return Vector2.zero;
        }

        Vector3 screen = playerCamera.WorldToScreenPoint(head);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local);
        return local;
    }

    // ---------------- 產生畫面 ----------------

    private void BuildUI()
    {
        GameObject canvasObj = new GameObject("ExploderWarningCanvas", typeof(RectTransform));
        canvasObj.transform.SetParent(transform, false);
        canvasObj.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = canvasObj.GetComponent<RectTransform>();

        GameObject textObj = new GameObject("WarningText", typeof(RectTransform));
        textObj.layer = canvasObj.layer;
        RectTransform rect = textObj.GetComponent<RectTransform>();
        rect.SetParent(canvasRect, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, textOffsetY);
        rect.sizeDelta = new Vector2(1000f, fontSize * 1.5f);

        warningText = textObj.AddComponent<TextMeshProUGUI>();
        warningText.fontSize = fontSize;
        warningText.fontStyle = FontStyles.Bold;
        warningText.alignment = TextAlignmentOptions.Center;
        warningText.raycastTarget = false;
        warningText.outlineWidth = 0.2f;
        warningText.outlineColor = new Color32(0, 0, 0, 200);
        warningText.enabled = false;
    }

    private Marker CreateMarker()
    {
        GameObject go = new GameObject("ExploderMarker", typeof(RectTransform));
        go.layer = canvasRect.gameObject.layer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(canvasRect, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);

        Image image = go.AddComponent<Image>();
        image.sprite = GetTriangleSprite();
        image.raycastTarget = false;
        image.enabled = false;

        return new Marker { rect = rect, image = image };
    }

    // 朝上的實心三角形
    private static Sprite GetTriangleSprite()
    {
        if (triangleSprite != null) return triangleSprite;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < size; y++)
        {
            float halfWidth = (1f - (float)y / (size - 1)) * (size * 0.5f);
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - (size - 1) * 0.5f);
                float a = Mathf.Clamp01(halfWidth - dx + 0.5f); // 邊緣反鋸齒
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        triangleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return triangleSprite;
    }
}
