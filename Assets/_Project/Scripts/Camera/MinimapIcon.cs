using UnityEngine;

/// <summary>
/// 小地圖圖示：在物件上方自動產生一個只有小地圖攝影機看得到的色塊。
/// 掛在玩家、殭屍 Prefab、基地、砲台上，各自設定顏色與大小。
/// </summary>
public class MinimapIcon : MonoBehaviour
{
    [Header("Icon")]
    public Color color = Color.red;
    [Tooltip("圖示大小（世界單位，小地圖範圍 30 時殭屍建議 2 到 3、基地 8 到 10）")]
    public float size = 3f;
    [Tooltip("圖示離物件的高度（要高過建築，才不會被屋頂擋住）")]
    public float iconHeight = 40f;
    [Tooltip("可選：圖示貼圖（例如圓形或箭頭）。留空就是純色方塊")]
    public Texture iconTexture;
    [Tooltip("勾選：圖示會跟著物件轉向（用箭頭貼圖表示玩家面向時使用）")]
    public bool rotateWithObject = false;

    [Tooltip("大地圖上圖示在畫面上至少多大（1920x1080 基準的 UI 像素），地圖縮很小時才看得到。0 = 不放大")]
    public float minScreenSizeOnFullMap = 8f;

    [Header("Arrow（玩家用）")]
    [Tooltip("勾選：圖示變成箭頭，指向物件面向的方向，而且在小地圖和大地圖上都維持固定的畫面大小")]
    public bool useArrow = false;
    [Tooltip("箭頭在畫面上的大小（1920x1080 基準的 UI 像素）")]
    public float arrowScreenSize = 28f;

    [Header("Layer")]
    [Tooltip("小地圖專用的 Layer 名稱，需要先在 Project Settings 的 Tags and Layers 建立")]
    public string layerName = "Minimap";

    private Transform icon;
    private bool visible = true;

    /// <summary>顯示或隱藏這個圖示（例如沒在用的出生點）</summary>
    public void SetVisible(bool value)
    {
        visible = value;
        if (icon != null && icon.gameObject.activeSelf != value) icon.gameObject.SetActive(value);
    }

    // ---------- 主鏡頭看不到小地圖圖示 ----------
    // 有些攝影機的 Culling Mask 是 Everything，會連小地圖圖示一起拍進去（從底下看得到）。
    // 每台攝影機開始畫之前，只要它不是小地圖攝影機，就把 Minimap 圖層拿掉。
    private static int hiddenLayerMask;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterCameraFilter()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        Camera.onPreCull -= HideIconsFrom;
        Camera.onPreCull += HideIconsFrom;
    }

    private static void OnBeginCameraRendering(UnityEngine.Rendering.ScriptableRenderContext context, Camera cam)
    {
        HideIconsFrom(cam);
    }

    private static void HideIconsFrom(Camera cam)
    {
        if (hiddenLayerMask == 0 || cam == null || cam.cameraType != CameraType.Game) return;
        if ((cam.cullingMask & hiddenLayerMask) == 0) return;
        if (cam.GetComponent<MinimapCamera>() != null) return;

        cam.cullingMask &= ~hiddenLayerMask;
    }

    void Start()
    {
        int layer = LayerMask.NameToLayer(layerName);
        if (layer < 0)
        {
            Debug.LogWarning($"[MinimapIcon] 找不到名為 {layerName} 的 Layer，請先建立。", this);
            return;
        }
        hiddenLayerMask |= 1 << layer;

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "MinimapIcon";
        quad.layer = layer;

        // 圖示不需要碰撞，免得擋到射線
        Collider col = quad.GetComponent<Collider>();
        if (col != null) Destroy(col);

        icon = quad.transform;
        icon.SetParent(transform, false);
        icon.localScale = Vector3.one * size;

        Renderer r = quad.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            Material mat = new Material(shader);
            mat.color = color;
            if (useArrow) mat.mainTexture = iconTexture != null ? iconTexture : GetArrowTexture();
            else if (iconTexture != null) mat.mainTexture = iconTexture;
            r.material = mat;
        }
    }

    void LateUpdate()
    {
        if (icon == null) return;
        if (icon.gameObject.activeSelf != visible) icon.gameObject.SetActive(visible);
        if (!visible) return;

        // 固定在物件正上方；朝下的方塊從正上方看才看得到
        float yaw = (rotateWithObject || useArrow) ? transform.eulerAngles.y : 0f;
        // 箭頭稍微高一點，才會蓋在其他圖示上面
        icon.position = transform.position + Vector3.up * (iconHeight + (useArrow ? 1f : 0f));
        icon.rotation = Quaternion.Euler(90f, yaw, 0f);

        MinimapCamera cam = MinimapCamera.Instance;
        if (!useArrow && cam != null)
        {
            // 大地圖範圍很大時，小東西會縮到看不見 → 至少維持 minScreenSizeOnFullMap 的畫面大小
            float s = size;
            if (cam.IsFullMap && minScreenSizeOnFullMap > 0f)
            {
                Vector3 ps = transform.lossyScale;
                float parentScale = Mathf.Max(Mathf.Max(Mathf.Abs(ps.x), Mathf.Abs(ps.z)), 0.0001f);
                float minWorld = minScreenSizeOnFullMap * cam.WorldUnitsPerUIPixel;
                s = Mathf.Max(size, minWorld / parentScale);
            }
            icon.localScale = Vector3.one * s;
        }

        if (useArrow)
        {
            // 依照小地圖目前的比例尺換算，讓箭頭在畫面上永遠一樣大（大地圖也看得清楚）
            MinimapCamera mc = MinimapCamera.Instance;
            float worldSize = mc != null ? arrowScreenSize * mc.WorldUnitsPerUIPixel : size;
            Vector3 parentScale = transform.lossyScale;
            icon.localScale = new Vector3(
                worldSize / Mathf.Max(Mathf.Abs(parentScale.x), 0.0001f),
                worldSize / Mathf.Max(Mathf.Abs(parentScale.z), 0.0001f), // Quad 的上下轉成世界的 Z
                1f);
        }
    }

    // ---------- 程式產生的箭頭貼圖（白色箭身 + 深色外框，顏色由材質的 color 決定） ----------
    private static Texture2D arrowTexture;

    private static Texture2D GetArrowTexture()
    {
        if (arrowTexture != null) return arrowTexture;

        const int res = 64;
        const int ss = 4; // 每個像素取樣 4x4 做反鋸齒
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.name = "MinimapArrow";

        Vector2 tip = new Vector2(0.5f, 0.96f), left = new Vector2(0.1f, 0.06f),
                notch = new Vector2(0.5f, 0.3f), right = new Vector2(0.9f, 0.06f);
        Vector2 center = new Vector2(0.5f, 0.42f);
        const float innerScale = 0.68f;

        Color[] pixels = new Color[res * res];
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float fill = 0f, outline = 0f;
                for (int sy = 0; sy < ss; sy++)
                {
                    for (int sx = 0; sx < ss; sx++)
                    {
                        Vector2 p = new Vector2((x + (sx + 0.5f) / ss) / res, (y + (sy + 0.5f) / ss) / res);
                        if (!InArrow(p, tip, left, notch, right)) continue;
                        Vector2 inner = center + (p - center) / innerScale;
                        if (InArrow(inner, tip, left, notch, right)) fill++; else outline++;
                    }
                }
                float n = ss * ss;
                float a = (fill + outline) / n;
                float shade = a > 0f ? Mathf.Lerp(0.12f, 1f, fill / (fill + outline)) : 0f;
                pixels[y * res + x] = new Color(shade, shade, shade, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        arrowTexture = tex;
        return tex;
    }

    private static bool InArrow(Vector2 p, Vector2 tip, Vector2 left, Vector2 notch, Vector2 right)
    {
        return InTriangle(p, tip, left, notch) || InTriangle(p, tip, notch, right);
    }

    private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
        bool neg = d1 < 0f || d2 < 0f || d3 < 0f;
        bool pos = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(neg && pos);
    }

    private static float Cross(Vector2 p, Vector2 a, Vector2 b)
    {
        return (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
    }
}
