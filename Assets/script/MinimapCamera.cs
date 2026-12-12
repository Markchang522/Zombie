using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 小地圖攝影機：從正上方往下拍，跟著玩家移動。
/// 掛在小地圖專用的 Camera 上（不是主攝影機）。
///
/// 按 M（手把：十字鍵 ↑）切換大地圖：小地圖放大到畫面中央，鏡頭拉高看整張遊戲地圖，再按一次縮回去。
/// 大地圖的範圍預設自動抓場景裡的 Terrain，也可以勾 Use Manual Map Bounds 自己設定。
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
    [Tooltip("大地圖四周多留一點空白（1 = 剛好整張地圖）")]
    public float fullMapPadding = 1.05f;
    [Tooltip("大地圖時圖示放大倍率的上限（地圖很大時圖示會自動放大才看得到）")]
    public float maxIconScale = 8f;
    [Tooltip("大地圖背後的半透明黑底")]
    [Range(0f, 1f)] public float fullMapBackgroundAlpha = 0.6f;
    [Tooltip("勾選：自己設定大地圖的中心與大小；不勾：自動抓場景裡所有 Terrain 的範圍")]
    public bool useManualMapBounds = false;
    public Vector3 manualMapCenter = Vector3.zero;
    public Vector2 manualMapSize = new Vector2(1000f, 1000f);

    /// <summary>小地圖圖示目前要放大幾倍（MinimapIcon 會讀這個值）</summary>
    public static float IconScale { get; private set; } = 1f;

    /// <summary>目前是否開著大地圖</summary>
    public bool IsFullMap { get; private set; }

    private Camera cam;
    private RectTransform imageRect;
    private Vector2 savedAnchorMin, savedAnchorMax, savedPivot, savedPosition, savedSize;
    private int savedSiblingIndex;
    private GameObject fullMapBackground;
    private GameObject fullMapHint;
    private Bounds mapBounds;
    private RenderTexture fullMapTexture;
    private RenderTexture normalTexture;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = zoom;

        // 遠裁切面要夠遠，才拍得到地面
        if (cam.farClipPlane < height + 50f) cam.farClipPlane = height + 50f;

        // 小地圖攝影機不能有 AudioListener，否則會跟主攝影機衝突
        AudioListener listener = GetComponent<AudioListener>();
        if (listener != null) Destroy(listener);

        IconScale = 1f;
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

        mapBounds = CalculateMapBounds();
    }

    void Update()
    {
        bool togglePressed =
            (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.dpad.up.wasPressedThisFrame);

        if (togglePressed) SetFullMap(!IsFullMap);
    }

    void LateUpdate()
    {
        if (IsFullMap)
        {
            UpdateFullMapCamera();
            return;
        }

        if (target == null) return;

        cam.orthographicSize = zoom;
        IconScale = 1f;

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

    void UpdateFullMapCamera()
    {
        float halfSize = Mathf.Max(mapBounds.size.x, mapBounds.size.z) * 0.5f * fullMapPadding;
        cam.orthographicSize = halfSize;
        IconScale = Mathf.Clamp(halfSize / Mathf.Max(1f, zoom), 1f, maxIconScale);

        // 要高過地圖最高點（含小地圖圖示），遠裁切面要拍得到地面
        float camY = mapBounds.max.y + height;
        transform.position = new Vector3(mapBounds.center.x, camY, mapBounds.center.z);
        transform.rotation = Quaternion.Euler(90f, 0f, 0f); // 大地圖固定北方朝上
        cam.farClipPlane = Mathf.Max(cam.farClipPlane, camY - mapBounds.min.y + 50f);
    }

    void ExpandImage()
    {
        savedAnchorMin = imageRect.anchorMin;
        savedAnchorMax = imageRect.anchorMax;
        savedPivot = imageRect.pivot;
        savedPosition = imageRect.anchoredPosition;
        savedSize = imageRect.sizeDelta;
        savedSiblingIndex = imageRect.GetSiblingIndex();

        RectTransform parent = imageRect.parent as RectTransform;
        float parentHeight = parent != null && parent.rect.height > 0f ? parent.rect.height : 1080f;
        float side = parentHeight * fullMapScreenHeight;

        if (fullMapBackground == null) fullMapBackground = CreateBackground(parent);
        fullMapBackground.SetActive(true);
        fullMapBackground.transform.SetAsLastSibling();

        imageRect.anchorMin = imageRect.anchorMax = new Vector2(0.5f, 0.5f);
        imageRect.pivot = new Vector2(0.5f, 0.5f);
        imageRect.anchoredPosition = Vector2.zero;
        imageRect.sizeDelta = new Vector2(side, side);
        imageRect.SetAsLastSibling(); // 畫在其他 HUD 上面

        if (fullMapHint == null) fullMapHint = CreateHint(parent);
        if (fullMapHint != null)
        {
            fullMapHint.SetActive(true);
            fullMapHint.transform.SetAsLastSibling();
            ((RectTransform)fullMapHint.transform).anchoredPosition = new Vector2(0f, -side * 0.5f - 30f);
        }

        // 放大後用比較高解析度的畫面，不然會糊
        if (normalTexture != null)
        {
            int res = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.RoundToInt(Screen.height * fullMapScreenHeight)), 512, 2048);
            if (res > normalTexture.width)
            {
                if (fullMapTexture == null || fullMapTexture.width != res)
                {
                    if (fullMapTexture != null) fullMapTexture.Release();
                    fullMapTexture = new RenderTexture(res, res, 24);
                    fullMapTexture.name = "FullMapRT";
                }
                cam.targetTexture = fullMapTexture;
                minimapImage.texture = fullMapTexture;
            }
        }

        mapBounds = CalculateMapBounds();
        UpdateFullMapCamera();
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

        cam.orthographicSize = zoom;
        IconScale = 1f;
    }

    void OnDestroy()
    {
        IconScale = 1f;
        if (fullMapTexture != null) fullMapTexture.Release();
    }

    Bounds CalculateMapBounds()
    {
        if (useManualMapBounds)
        {
            return new Bounds(manualMapCenter, new Vector3(manualMapSize.x, 1f, manualMapSize.y));
        }

        Terrain[] terrains = Terrain.activeTerrains;
        if (terrains != null && terrains.Length > 0)
        {
            Bounds b = TerrainBounds(terrains[0]);
            for (int i = 1; i < terrains.Length; i++) b.Encapsulate(TerrainBounds(terrains[i]));
            return b;
        }

        // 沒有 Terrain：以玩家為中心，用小地圖範圍的 10 倍
        Vector3 center = target != null ? target.position : transform.position;
        return new Bounds(center, new Vector3(zoom * 20f, 1f, zoom * 20f));
    }

    static Bounds TerrainBounds(Terrain t)
    {
        Vector3 size = t.terrainData.size;
        return new Bounds(t.transform.position + size * 0.5f, size);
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
