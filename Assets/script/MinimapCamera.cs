using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 小地圖攝影機：從正上方往下拍，跟著玩家移動。
/// 掛在小地圖專用的 Camera 上（不是主攝影機）。
///
/// 按 M（手把：十字鍵 ↑）切換大地圖：小地圖的畫面放大到畫面中央，
/// 比例尺、圖示大小、解析度都跟小地圖一樣，只是看得到的範圍變大。再按一次縮回去。
/// </summary>
[RequireComponent(typeof(Camera))]
public class MinimapCamera : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("要跟隨的玩家。留空會自動尋找場景中的 PlayerHealth")]
    public Transform target;

    [Header("View")]
    [Tooltip("攝影機高於玩家多少（要高過場景中最高的建築）")]
    public float height = 100f;
    [Tooltip("小地圖涵蓋的範圍（數字越大看得越廣、東西越小）")]
    public float zoom = 30f;
    [Tooltip("勾選：地圖會隨玩家轉向，玩家永遠朝上。取消：北方固定朝上")]
    public bool rotateWithPlayer = false;

    [Header("Full Map（大地圖）")]
    [Tooltip("顯示小地圖的 RawImage。留空會自動尋找貼著這台攝影機 Render Texture 的 RawImage")]
    public RawImage minimapImage;
    [Tooltip("大地圖佔畫面高度的比例")]
    [Range(0.3f, 1f)] public float fullMapScreenHeight = 0.85f;
    [Tooltip("大地圖額外拉遠的倍率（1 = 跟小地圖同比例尺，越大看得越廣、東西越小）")]
    [Min(1f)] public float fullMapZoomOut = 1.5f;
    [Tooltip("大地圖背後的半透明黑底")]
    [Range(0f, 1f)] public float fullMapBackgroundAlpha = 0.6f;

    /// <summary>目前是否開著大地圖</summary>
    public bool IsFullMap { get; private set; }

    private Camera cam;
    private RectTransform imageRect;
    private Vector2 savedAnchorMin, savedAnchorMax, savedPivot, savedPosition, savedSize;
    private int savedSiblingIndex;
    private GameObject fullMapBackground;
    private GameObject fullMapHint;
    private RenderTexture fullMapTexture;
    private RenderTexture normalTexture;
    private float currentOrthoSize;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = zoom;
        currentOrthoSize = zoom;

        // 遠裁切面要夠遠，才拍得到地面
        if (cam.farClipPlane < height + 50f) cam.farClipPlane = height + 50f;

        // 小地圖攝影機不能有 AudioListener，否則會跟主攝影機衝突
        AudioListener listener = GetComponent<AudioListener>();
        if (listener != null) Destroy(listener);
    }

    void Start()
    {
        if (target == null)
        {
            PlayerHealth player = FindAnyObjectByType<PlayerHealth>();
            if (player != null) target = player.transform;
        }

        normalTexture = cam.targetTexture;
        if (minimapImage == null && normalTexture != null)
        {
            foreach (RawImage img in FindObjectsByType<RawImage>(FindObjectsInactive.Include))
            {
                if (img.texture == normalTexture) { minimapImage = img; break; }
            }
        }
        if (minimapImage != null) imageRect = minimapImage.rectTransform;
    }

    void Update()
    {
        // 遊戲暫停中（商店開著、遊戲結束畫面）不能開大地圖；
        // 手把十字鍵 ↑ 在商店裡是用來移動選項的，不能被大地圖搶走
        if (Time.timeScale == 0f)
        {
            if (IsFullMap) SetFullMap(false);
            return;
        }

        bool togglePressed =
            (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.dpad.up.wasPressedThisFrame);

        if (togglePressed) SetFullMap(!IsFullMap);
    }

    void LateUpdate()
    {
        if (!IsFullMap) currentOrthoSize = zoom;
        cam.orthographicSize = currentOrthoSize;

        if (target == null) return;

        Vector3 pos = target.position;
        pos.y += height;
        transform.position = pos;

        float yaw = rotateWithPlayer ? target.eulerAngles.y : 0f;
        transform.rotation = Quaternion.Euler(90f, yaw, 0f);
    }

    // ---------------- 大地圖 ----------------

    public void SetFullMap(bool full)
    {
        if (full == IsFullMap) return;
        if (full && imageRect == null)
        {
            Debug.LogWarning("[MinimapCamera] 找不到小地圖的 RawImage，請把它拖到 Minimap Image 欄位。", this);
            return;
        }

        IsFullMap = full;
        if (full) ExpandImage();
        else RestoreImage();
    }

    void ExpandImage()
    {
        // 小地圖目前在畫面上的實際大小（不管錨點怎麼設都準）
        Vector2 minimapSize = imageRect.rect.size;

        savedAnchorMin = imageRect.anchorMin;
        savedAnchorMax = imageRect.anchorMax;
        savedPivot = imageRect.pivot;
        savedPosition = imageRect.anchoredPosition;
        savedSize = imageRect.sizeDelta;
        savedSiblingIndex = imageRect.GetSiblingIndex();

        RectTransform parent = imageRect.parent as RectTransform;
        float parentHeight = parent != null && parent.rect.height > 0f ? parent.rect.height : 1080f;
        float fullHeight = parentHeight * fullMapScreenHeight;

        // 維持小地圖的長寬比；放大倍率 = 大地圖高 / 小地圖高
        float aspect = minimapSize.y > 0f ? minimapSize.x / minimapSize.y : 1f;
        float ratio = minimapSize.y > 0f ? fullHeight / minimapSize.y : 1f;
        Vector2 fullSize = new Vector2(fullHeight * aspect, fullHeight);

        if (fullMapBackground == null) fullMapBackground = CreateBackground(parent);
        fullMapBackground.SetActive(true);
        fullMapBackground.transform.SetAsLastSibling();

        imageRect.anchorMin = imageRect.anchorMax = new Vector2(0.5f, 0.5f);
        imageRect.pivot = new Vector2(0.5f, 0.5f);
        imageRect.anchoredPosition = Vector2.zero;
        imageRect.sizeDelta = fullSize;
        imageRect.SetAsLastSibling(); // 畫在其他 HUD 上面

        if (fullMapHint == null) fullMapHint = CreateHint(parent);
        if (fullMapHint != null)
        {
            fullMapHint.SetActive(true);
            fullMapHint.transform.SetAsLastSibling();
            ((RectTransform)fullMapHint.transform).anchoredPosition = new Vector2(0f, -fullHeight * 0.5f - 30f);
        }

        // 範圍跟著畫面一起放大，再額外拉遠一點
        currentOrthoSize = zoom * ratio * fullMapZoomOut;

        // Render Texture 也等比例放大 → 每個像素對應的畫面大小跟小地圖一樣（解析度一樣）
        if (normalTexture != null && ratio > 1f)
        {
            int w = Mathf.Clamp(Mathf.RoundToInt(normalTexture.width * ratio), 1, 4096);
            int h = Mathf.Clamp(Mathf.RoundToInt(normalTexture.height * ratio), 1, 4096);
            if (fullMapTexture == null || fullMapTexture.width != w || fullMapTexture.height != h)
            {
                if (fullMapTexture != null) fullMapTexture.Release();
                fullMapTexture = new RenderTexture(w, h, 24, normalTexture.format);
                fullMapTexture.name = "FullMapRT";
                fullMapTexture.filterMode = normalTexture.filterMode;
            }
            cam.targetTexture = fullMapTexture;
            minimapImage.texture = fullMapTexture;
        }
    }

    void RestoreImage()
    {
        imageRect.anchorMin = savedAnchorMin;
        imageRect.anchorMax = savedAnchorMax;
        imageRect.pivot = savedPivot;
        imageRect.anchoredPosition = savedPosition;
        imageRect.sizeDelta = savedSize;
        imageRect.SetSiblingIndex(savedSiblingIndex);

        if (fullMapBackground != null) fullMapBackground.SetActive(false);
        if (fullMapHint != null) fullMapHint.SetActive(false);

        if (normalTexture != null)
        {
            cam.targetTexture = normalTexture;
            minimapImage.texture = normalTexture;
        }

        currentOrthoSize = zoom;
        cam.orthographicSize = zoom;
    }

    void OnDestroy()
    {
        if (fullMapTexture != null) fullMapTexture.Release();
    }

    GameObject CreateBackground(RectTransform parent)
    {
        GameObject go = new GameObject("FullMapBackground", typeof(RectTransform));
        go.layer = imageRect.gameObject.layer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        Image image = go.AddComponent<Image>();
        image.color = new Color(0f, 0f, 0f, fullMapBackgroundAlpha);
        image.raycastTarget = false;
        return go;
    }

    GameObject CreateHint(RectTransform parent)
    {
        GameObject go = new GameObject("FullMapHint", typeof(RectTransform));
        go.layer = imageRect.gameObject.layer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(800f, 40f);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.text = "MAP    D-Pad Up / M  Close";
        text.fontSize = 28f;
        text.color = new Color(1f, 1f, 1f, 0.85f);
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return go;
    }
}
