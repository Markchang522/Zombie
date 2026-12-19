using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 小地圖攝影機：從正上方往下拍，跟著玩家移動。
/// 掛在小地圖專用的 Camera 上（不是主攝影機）。
///
/// 按 M（手把：十字鍵 ↑）切換大地圖：小地圖放大到畫面中央，
/// 固定顯示整張地圖、北方朝上（不跟玩家移動或轉向）。再按一次縮回去。
/// </summary>
[RequireComponent(typeof(Camera))]
public class MinimapCamera : MonoBehaviour
{
    /// <summary>場景中的小地圖攝影機（給 MinimapIcon 算圖示大小用）</summary>
    public static MinimapCamera Instance { get; private set; }

    [Header("Target")]
    [Tooltip("要跟隨的玩家。留空會自動尋找場景中的 PlayerHealth")]
    public Transform target;

    [Header("View")]
    [Tooltip("攝影機高於玩家多少（要高過場景中最高的建築）")]
    public float height = 100f;
    [Tooltip("小地圖涵蓋的範圍（數字越大看得越廣、東西越小）")]
    public float zoom = 30f;
    [Tooltip("勾選：小地圖會隨玩家轉向，玩家永遠朝上。取消：北方固定朝上（大地圖一律北方朝上）")]
    public bool rotateWithPlayer = false;

    [Header("Full Map（大地圖）")]
    [Tooltip("顯示小地圖的 RawImage。留空會自動尋找貼著這台攝影機 Render Texture 的 RawImage")]
    public RawImage minimapImage;
    [Tooltip("大地圖佔畫面高度的比例")]
    [Range(0.3f, 1f)] public float fullMapScreenHeight = 0.85f;
    [Tooltip("大地圖最多佔畫面寬度的比例")]
    [Range(0.3f, 1f)] public float fullMapScreenWidth = 0.9f;
    [Tooltip("大地圖背後的半透明黑底")]
    [Range(0f, 1f)] public float fullMapBackgroundAlpha = 0.6f;

    [Header("Map Bounds（大地圖範圍）")]
    [Tooltip("勾選：開始時自動用殭屍路線、出生點、基地、玩家與小地圖圖示算出地圖範圍。取消：使用下面手動設定的中心與大小")]
    public bool autoMapBounds = true;
    [Tooltip("地圖中心（世界座標 X, Z）")]
    public Vector2 mapCenter = Vector2.zero;
    [Tooltip("地圖大小（世界單位 X 寬, Z 長）")]
    public Vector2 mapSize = new Vector2(200f, 200f);
    [Tooltip("自動範圍四周多留的邊（佔地圖大小的比例）")]
    [Range(0f, 0.5f)] public float mapEdgeMargin = 0.08f;
    [Tooltip("大地圖四周留白的比例（1 = 剛好貼齊）")]
    [Min(1f)] public float fullMapPadding = 1.05f;

    [Header("Routes & Markers（路線與標記）")]
    [Tooltip("在地圖上畫出殭屍路線（出生點 → 航點 → 基地），只顯示正在生成殭屍、或路上還有殭屍的路線")]
    public bool showRouteLines = true;
    public Color routeLineColor = new Color(1f, 0.72f, 0.58f, 0.7f);
    [Tooltip("路線在畫面上的粗細（UI 像素，大地圖和小地圖都一樣粗）")]
    public float routeLineScreenWidth = 4f;
    [Tooltip("勾選：路線畫成虛線")]
    public bool routeLineDashed = true;
    [Tooltip("虛線每一段實線的長度（UI 像素）")]
    [Min(1f)] public float routeDashScreenLength = 12f;
    [Tooltip("虛線每段之間空白的長度（UI 像素）")]
    [Min(0f)] public float routeGapScreenLength = 8f;
    [Tooltip("殭屍還沒生成、即將從這條路線出現時，路線會閃爍預告")]
    public bool showUpcomingRoutes = true;
    [Tooltip("預告路線閃爍的速度（每秒幾次）")]
    public float upcomingBlinkRate = 1.5f;
    [Tooltip("自動在基地上加標記（基地沒有 MinimapIcon 時）")]
    public bool showBaseMarker = true;
    public Color baseMarkerColor = new Color(0.2f, 0.55f, 1f, 1f);
    [Tooltip("基地標記在大地圖上的畫面大小（UI 像素）")]
    public float baseMarkerScreenSize = 26f;
    [Tooltip("自動在殭屍出生點加標記（只顯示正在使用的出生點）")]
    public bool showSpawnMarkers = true;
    public Color spawnMarkerColor = new Color(0.9f, 0.1f, 0.1f, 1f);
    [Tooltip("出生點標記在大地圖上的畫面大小（UI 像素）")]
    public float spawnMarkerScreenSize = 14f;
    [Tooltip("小地圖專用的 Layer 名稱（跟 MinimapIcon 一樣）")]
    public string minimapLayerName = "Minimap";

    /// <summary>目前是否開著大地圖</summary>
    public bool IsFullMap { get; private set; }

    /// <summary>小地圖畫面上 1 個 UI 單位（1920x1080 基準）對應多少世界單位</summary>
    public float WorldUnitsPerUIPixel { get; private set; } = 0.1f;

    private Camera cam;
    private RectTransform imageRect;
    private Vector2 savedAnchorMin, savedAnchorMax, savedPivot, savedPosition, savedSize;
    private int savedSiblingIndex;
    private GameObject fullMapBackground;
    private GameObject fullMapHint;
    private RenderTexture fullMapTexture;
    private RenderTexture normalTexture;
    private float savedFarClip;
    private float mapTopY;
    private float mapBottomY;
    private readonly System.Collections.Generic.List<LineRenderer> routeLines = new System.Collections.Generic.List<LineRenderer>();
    private struct RouteLine { public ZombieSpawnManager manager; public int index; public LineRenderer line; }
    private readonly System.Collections.Generic.List<RouteLine> routeLineInfo = new System.Collections.Generic.List<RouteLine>();
    private readonly System.Collections.Generic.HashSet<int> spawningRoutes = new System.Collections.Generic.HashSet<int>();
    private ZombieDirector[] directors;
    private ZombieSpawnManager[] spawnManagers;
    private struct SpawnMarker { public ZombieSpawnManager manager; public Transform point; public MinimapIcon icon; }
    private readonly System.Collections.Generic.List<SpawnMarker> spawnMarkers = new System.Collections.Generic.List<SpawnMarker>();
    private readonly System.Collections.Generic.HashSet<Transform> activeSpawnPoints = new System.Collections.Generic.HashSet<Transform>();
    private float nextRouteRefresh;
    private readonly System.Collections.Generic.HashSet<int> upcomingRoutes = new System.Collections.Generic.HashSet<int>();
    private readonly System.Collections.Generic.List<LineRenderer> blinkingLines = new System.Collections.Generic.List<LineRenderer>();
    private float routeLineWorldWidth = -1f;
    private Material routeLineMaterial;

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = zoom;

        // 遠裁切面要夠遠，才拍得到地面
        if (cam.farClipPlane < height + 50f) cam.farClipPlane = height + 50f;
        savedFarClip = cam.farClipPlane;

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

        directors = FindObjectsByType<ZombieDirector>(FindObjectsSortMode.None);
        spawnManagers = FindObjectsByType<ZombieSpawnManager>(FindObjectsSortMode.None);

        ComputeMapBounds();
        CreateMarkers();
        CreateRouteLines();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (fullMapTexture != null) fullMapTexture.Release();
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
        if (IsFullMap)
        {
            // 固定拍整張地圖，北方朝上
            transform.position = new Vector3(mapCenter.x, mapTopY + height, mapCenter.y);
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.orthographicSize = FullMapOrthoSize();
        }
        else
        {
            cam.orthographicSize = zoom;
            if (target != null)
            {
                Vector3 pos = target.position;
                pos.y += height;
                transform.position = pos;

                float yaw = rotateWithPlayer ? target.eulerAngles.y : 0f;
                transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            }
        }

        float imageHeight = imageRect != null ? imageRect.rect.height : 0f;
        if (imageHeight > 0f) WorldUnitsPerUIPixel = cam.orthographicSize * 2f / imageHeight;

        RefreshRouteVisibility();
        BlinkUpcomingLines();

        // 路線粗細跟著比例尺換算，畫面上永遠一樣粗
        float width = routeLineScreenWidth * WorldUnitsPerUIPixel;
        if (!Mathf.Approximately(width, routeLineWorldWidth))
        {
            routeLineWorldWidth = width;
            foreach (LineRenderer lr in routeLines)
                if (lr != null) lr.widthMultiplier = width;
            UpdateRouteDashScale();
        }
    }

    // ---------------- 路線與標記 ----------------

    void CreateMarkers()
    {
        if (showBaseMarker)
        {
            foreach (BaseHealth bh in FindObjectsByType<BaseHealth>(FindObjectsSortMode.None))
            {
                if (bh.GetComponentInChildren<MinimapIcon>() != null) continue;
                AddMarker(bh.transform, baseMarkerColor, 12f, baseMarkerScreenSize);
            }
        }

        if (showSpawnMarkers)
        {
            foreach (ZombieSpawnManager sm in spawnManagers)
            {
                if (sm.spawnRoutes == null) continue;
                foreach (ZombieSpawnManager.SpawnRoute route in sm.spawnRoutes)
                {
                    if (route == null || route.spawnPoint == null) continue;
                    if (route.spawnPoint.GetComponent<MinimapIcon>() != null) continue; // 多條路線共用同一個出生點
                    MinimapIcon icon = AddMarker(route.spawnPoint, spawnMarkerColor, 6f, spawnMarkerScreenSize);
                    icon.SetVisible(false); // 等確認正在使用才顯示
                    spawnMarkers.Add(new SpawnMarker { manager = sm, point = route.spawnPoint, icon = icon });
                }
            }
        }
    }

    MinimapIcon AddMarker(Transform t, Color color, float worldSize, float screenSize)
    {
        MinimapIcon icon = t.gameObject.AddComponent<MinimapIcon>();
        Vector3 s = t.lossyScale;
        float scale = Mathf.Max(Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)), 0.0001f);
        icon.color = color;
        icon.size = worldSize / scale; // MinimapIcon 的 size 是本地大小，換算成世界大小
        icon.minScreenSizeOnFullMap = screenSize;
        icon.layerName = minimapLayerName;
        return icon;
    }

    /// <summary>
    /// 只顯示「使用中」的路線與出生點（每 0.2 秒檢查一次）：
    /// 正在生成殭屍的路線，或是路上還有這條路線生出來、還活著的殭屍。
    /// </summary>
    void RefreshRouteVisibility()
    {
        if (spawnManagers == null || Time.unscaledTime < nextRouteRefresh) return;
        nextRouteRefresh = Time.unscaledTime + 0.2f;

        foreach (ZombieSpawnManager sm in spawnManagers)
        {
            if (sm == null) continue;

            spawningRoutes.Clear();
            // 導演（ZombieDirector）正在跑的組所用的路線
            if (directors != null)
                foreach (ZombieDirector d in directors)
                    if (d != null && d.spawnManager == sm) d.AddSpawningRoutes(spawningRoutes);
            // 沒有導演、由生成管理器自己自動生成時：已勾選 Is Enabled 的路線
            if (sm.IsAutoSpawning)
                foreach (int r in sm.GetEnabledRouteIndices()) spawningRoutes.Add(r);
            // 路上還有活著的殭屍
            sm.AddRoutesWithAliveZombies(spawningRoutes);

            // 即將生成（導演還在等待中）的路線：先閃爍預告
            upcomingRoutes.Clear();
            if (showUpcomingRoutes && directors != null)
                foreach (ZombieDirector d in directors)
                    if (d != null && d.spawnManager == sm) d.AddUpcomingRoutes(upcomingRoutes);

            foreach (RouteLine info in routeLineInfo)
            {
                if (info.manager != sm || info.line == null) continue;
                bool active = spawningRoutes.Contains(info.index);
                bool upcoming = !active && upcomingRoutes.Contains(info.index);
                bool show = active || upcoming;
                if (info.line.enabled != show) info.line.enabled = show;

                if (upcoming)
                {
                    if (!blinkingLines.Contains(info.line)) blinkingLines.Add(info.line);
                }
                else if (blinkingLines.Remove(info.line))
                {
                    info.line.startColor = info.line.endColor = Color.white; // 變回實線
                }
            }

            // 出生點：只要有一條使用中或即將使用的路線從這裡出發就顯示
            activeSpawnPoints.Clear();
            if (sm.spawnRoutes != null)
            {
                foreach (int r in spawningRoutes)
                    if (r >= 0 && r < sm.spawnRoutes.Length && sm.spawnRoutes[r] != null && sm.spawnRoutes[r].spawnPoint != null)
                        activeSpawnPoints.Add(sm.spawnRoutes[r].spawnPoint);
                foreach (int r in upcomingRoutes)
                    if (r >= 0 && r < sm.spawnRoutes.Length && sm.spawnRoutes[r] != null && sm.spawnRoutes[r].spawnPoint != null)
                        activeSpawnPoints.Add(sm.spawnRoutes[r].spawnPoint);
            }

            foreach (SpawnMarker m in spawnMarkers)
                if (m.manager == sm && m.icon != null) m.icon.SetVisible(activeSpawnPoints.Contains(m.point));
        }
    }

    /// <summary>即將生成的路線一閃一閃（每幀更新透明度）</summary>
    void BlinkUpcomingLines()
    {
        if (blinkingLines.Count == 0) return;
        float t = Mathf.PingPong(Time.unscaledTime * upcomingBlinkRate * 2f, 1f);
        Color c = new Color(1f, 1f, 1f, Mathf.Lerp(0.15f, 1f, t));
        foreach (LineRenderer lr in blinkingLines)
            if (lr != null) lr.startColor = lr.endColor = c;
    }

    /// <summary>一段實線 + 一段透明的橫向貼圖，比例依 dash / gap 長度決定</summary>
    Texture2D CreateDashTexture()
    {
        const int w = 32;
        float period = routeDashScreenLength + routeGapScreenLength;
        int filled = Mathf.Clamp(Mathf.RoundToInt(w * routeDashScreenLength / period), 1, w);
        Texture2D tex = new Texture2D(w, 1, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Point,
            name = "MinimapRouteDash"
        };
        for (int x = 0; x < w; x++)
            tex.SetPixel(x, 0, x < filled ? Color.white : Color.clear);
        tex.Apply();
        return tex;
    }

    /// <summary>虛線長度跟著比例尺換算，大地圖和小地圖上看起來一樣長</summary>
    void UpdateRouteDashScale()
    {
        if (!routeLineDashed || routeLineMaterial == null || WorldUnitsPerUIPixel <= 0f) return;
        float periodWorld = (routeDashScreenLength + routeGapScreenLength) * WorldUnitsPerUIPixel;
        if (periodWorld <= 0f) return;
        routeLineMaterial.mainTextureScale = new Vector2(1f / periodWorld, 1f);
    }

    void CreateRouteLines()
    {
        if (!showRouteLines) return;
        int layer = LayerMask.NameToLayer(minimapLayerName);
        if (layer < 0) return;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) return;
        Material mat = new Material(shader) { color = routeLineColor };
        if (routeLineDashed) mat.mainTexture = CreateDashTexture();
        routeLineMaterial = mat;
        UpdateRouteDashScale();

        GameObject root = new GameObject("MinimapRouteLines");
        root.layer = layer;

        foreach (ZombieSpawnManager sm in FindObjectsByType<ZombieSpawnManager>(FindObjectsSortMode.None))
        {
            if (sm.spawnRoutes == null) continue;
            for (int routeIndex = 0; routeIndex < sm.spawnRoutes.Length; routeIndex++)
            {
                ZombieSpawnManager.SpawnRoute route = sm.spawnRoutes[routeIndex];
                if (route == null) continue;
                var points = new System.Collections.Generic.List<Vector3>();
                if (route.spawnPoint != null) points.Add(route.spawnPoint.position);
                if (route.waypoints != null)
                    foreach (Transform wp in route.waypoints)
                        if (wp != null) points.Add(wp.position);
                if (points.Count < 2) continue;

                GameObject go = new GameObject("Route_" + route.routeName);
                go.layer = layer;
                go.transform.SetParent(root.transform, false);
                // TransformZ 對齊：線的正面朝向物件的 Z 軸 → 轉成朝上，從正上方才看得到
                go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.alignment = LineAlignment.TransformZ;
                lr.useWorldSpace = true;
                lr.sharedMaterial = mat;
                lr.startColor = lr.endColor = Color.white;
                // 虛線：貼圖沿著線每個世界單位重複一次，再用材質的 Tiling 換算成畫面上的長度
                lr.textureMode = routeLineDashed ? LineTextureMode.Tile : LineTextureMode.Stretch;
                lr.numCapVertices = routeLineDashed ? 0 : 4; // 圓頭會把虛線貼圖拉歪
                lr.numCornerVertices = 4;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.positionCount = points.Count;
                for (int i = 0; i < points.Count; i++)
                    lr.SetPosition(i, points[i] + Vector3.up * 38f); // 比圖示（高 40）低一點，圖示會蓋在線上
                lr.widthMultiplier = routeLineScreenWidth * WorldUnitsPerUIPixel;
                lr.enabled = false; // 等確認這條路線正在生成殭屍才顯示
                routeLines.Add(lr);
                routeLineInfo.Add(new RouteLine { manager = sm, index = routeIndex, line = lr });
            }
        }
    }

    // ---------------- 地圖範圍 ----------------

    /// <summary>
    /// 算出大地圖範圍：只框住遊戲中重要的地方（殭屍出生點、路線、基地、玩家、有小地圖圖示的設施），
    /// 不用整塊 Terrain，否則外圍空地太大，路線和基地會縮到看不清楚。
    /// </summary>
    public void ComputeMapBounds()
    {
        Bounds b = new Bounds();
        bool found = false;
        void Add(Vector3 p)
        {
            if (found) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); found = true; }
        }

        if (autoMapBounds)
        {
            // 殭屍路線：出生點 + 每個航點
            foreach (ZombieSpawnManager sm in FindObjectsByType<ZombieSpawnManager>(FindObjectsSortMode.None))
            {
                if (sm.spawnRoutes == null) continue;
                foreach (ZombieSpawnManager.SpawnRoute route in sm.spawnRoutes)
                {
                    if (route == null) continue;
                    if (route.spawnPoint != null) Add(route.spawnPoint.position);
                    if (route.waypoints == null) continue;
                    foreach (Transform wp in route.waypoints)
                        if (wp != null) Add(wp.position);
                }
            }

            // 基地
            foreach (BaseHealth bh in FindObjectsByType<BaseHealth>(FindObjectsSortMode.None))
                Add(bh.transform.position);

            // 有小地圖圖示的設施（補給區、砲台位置等）
            foreach (MinimapIcon icon in FindObjectsByType<MinimapIcon>(FindObjectsSortMode.None))
                Add(icon.transform.position);

            if (target != null) Add(target.position);

            if (found)
            {
                // 四周留邊，免得出生點、基地剛好貼在地圖邊緣
                float margin = Mathf.Max(b.size.x, b.size.z) * mapEdgeMargin + 10f;
                b.Expand(new Vector3(margin * 2f, 0f, margin * 2f));
                mapCenter = new Vector2(b.center.x, b.center.z);
                mapSize = new Vector2(b.size.x, b.size.z);
            }
        }

        // 高度：要高過所有建築，攝影機才不會被擋住
        float top = found ? b.max.y : 0f, bottom = found ? b.min.y : 0f;
        Bounds area = new Bounds(new Vector3(mapCenter.x, 0f, mapCenter.y), new Vector3(mapSize.x, 100000f, mapSize.y));
        foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (!c.enabled || c.isTrigger || c is TerrainCollider) continue;
            Bounds cb = c.bounds;
            if (!area.Intersects(cb)) continue;
            top = Mathf.Max(top, cb.max.y);
            bottom = Mathf.Min(bottom, cb.min.y);
        }
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null)
        {
            float ty = terrain.SampleHeight(new Vector3(mapCenter.x, 0f, mapCenter.y)) + terrain.transform.position.y;
            top = Mathf.Max(top, ty);
            bottom = Mathf.Min(bottom, ty);
        }
        mapTopY = top;
        mapBottomY = bottom;
    }

    float MapAspect() => mapSize.y > 0.01f ? Mathf.Max(mapSize.x, 0.01f) / mapSize.y : 1f;

    float FullMapOrthoSize()
    {
        float aspect = cam.aspect > 0f ? cam.aspect : 1f;
        float halfZ = mapSize.y * 0.5f;
        float halfXAsZ = mapSize.x * 0.5f / aspect;
        return Mathf.Max(halfZ, halfXAsZ, 1f) * fullMapPadding;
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
        float parentWidth = parent != null && parent.rect.width > 0f ? parent.rect.width : 1920f;

        // 大地圖的長寬比跟地圖一樣，塞進畫面允許的範圍
        float aspect = MapAspect();
        float fullHeight = parentHeight * fullMapScreenHeight;
        float fullWidth = fullHeight * aspect;
        float maxWidth = parentWidth * fullMapScreenWidth;
        if (fullWidth > maxWidth)
        {
            fullWidth = maxWidth;
            fullHeight = fullWidth / aspect;
        }
        Vector2 fullSize = new Vector2(fullWidth, fullHeight);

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

        // Render Texture 解析度：每個像素涵蓋的世界大小跟小地圖一樣，
        // 拍整張地圖時細節才不會變糊（地圖越大，貼圖越大）
        float imageAspect = fullWidth / fullHeight;
        float viewWorldHeight = Mathf.Max(mapSize.y, mapSize.x / imageAspect, 1f) * fullMapPadding;
        float texelsPerWorld = normalTexture != null && zoom > 0f ? normalTexture.height / (zoom * 2f) : 1f;
        float h = viewWorldHeight * texelsPerWorld;

        // 至少跟畫面上的 UI 像素一樣細（跟舊版大地圖一樣的下限）
        float pixelsPerUI = normalTexture != null && minimapSize.y > 0f ? normalTexture.height / minimapSize.y : 1f;
        h = Mathf.Max(h, fullHeight * pixelsPerUI);

        // 不能超過顯示卡支援的最大貼圖
        float w = h * imageAspect;
        float maxSide = Mathf.Min(SystemInfo.maxTextureSize, 8192);
        float shrink = Mathf.Min(1f, maxSide / Mathf.Max(w, h));
        int texW = Mathf.Max(64, Mathf.RoundToInt(w * shrink));
        int texH = Mathf.Max(64, Mathf.RoundToInt(h * shrink));

        if (fullMapTexture == null || fullMapTexture.width != texW || fullMapTexture.height != texH)
        {
            if (fullMapTexture != null) fullMapTexture.Release();
            RenderTextureFormat format = normalTexture != null ? normalTexture.format : RenderTextureFormat.Default;
            fullMapTexture = new RenderTexture(texW, texH, 24, format);
            fullMapTexture.name = "FullMapRT";
            // 大貼圖縮小顯示在畫面上，開 Mipmap 才不會有鋸齒、閃爍
            fullMapTexture.useMipMap = true;
            fullMapTexture.autoGenerateMips = true;
            fullMapTexture.filterMode = FilterMode.Trilinear;
            fullMapTexture.anisoLevel = 4;
        }
        cam.targetTexture = fullMapTexture;
        minimapImage.texture = fullMapTexture;

        // 拍整張地圖時，遠裁切面要涵蓋最高到最低的地方
        cam.farClipPlane = Mathf.Max(savedFarClip, height + (mapTopY - mapBottomY) + 50f);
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

        cam.farClipPlane = savedFarClip;
        cam.orthographicSize = zoom;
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

    void OnDrawGizmosSelected()
    {
        // 在 Scene 視窗畫出大地圖範圍（黃框），方便手動調整
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(new Vector3(mapCenter.x, transform.position.y - height, mapCenter.y),
                            new Vector3(mapSize.x, 0.1f, mapSize.y));
    }
}
