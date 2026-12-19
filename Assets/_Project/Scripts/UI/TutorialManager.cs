using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 第 1 關之前的教學關卡：用畫面上方的文字（手把操作）一步一步教
/// 移動 → 射擊 → 建造砲台 → 擊退殭屍 → 恢復血量 → 補給站購買。
/// 由 ZombieDirector 在第 1 關開始前呼叫 Run()，教學結束才開始出殭屍。
/// 場景裡不用另外擺：沒有這個元件時 ZombieDirector 會自動加上（要調參數再手動掛）。
/// </summary>
public class TutorialManager : MonoBehaviour
{
    /// <summary>教學是否正在進行</summary>
    public static bool IsRunning { get; private set; }

    [Header("Steps")]
    [Tooltip("移動步驟要走多遠才算完成（以玩家身高為單位，會自動乘上玩家縮放）")]
    public float moveDistance = 8f;
    [Tooltip("射擊步驟要開幾槍")]
    public int shotsRequired = 5;
    [Tooltip("擊退殭屍步驟要生成幾隻殭屍")]
    [Min(1)] public int tutorialZombieCount = 3;
    [Tooltip("教學殭屍走哪條路線（ZombieSpawnManager 裡的 Route Name），找不到就用第 1 關的路線")]
    public string tutorialRouteName = "0";
    [Tooltip("大地圖步驟：打開大地圖後要看幾秒才算完成")]
    public float fullMapViewTime = 2f;
    [Tooltip("補血步驟開始時，把玩家血量降到最大血量的幾成，讓玩家去補血區補滿")]
    [Range(0.1f, 0.9f)] public float healTestHealthRatio = 0.5f;
    [Tooltip("每一步完成後，顯示「完成」多久才進下一步（秒）")]
    public float stepCompleteDelay = 1.2f;
    [Tooltip("歡迎畫面顯示幾秒（也可以按 A 跳過）")]
    public float welcomeDuration = 5f;
    [Tooltip("教學結束畫面顯示幾秒")]
    public float finishDuration = 3f;

    [Header("3D Arrow（補血、補給步驟的方向箭頭）")]
    [Tooltip("箭頭顏色（Alpha 是透明度）")]
    public Color arrowColor = new Color(1f, 0.84f, 0.2f, 0.45f);
    [Tooltip("箭頭在相機前方多遠（以玩家身高為單位）")]
    public float arrowForwardDistance = 2.5f;
    [Tooltip("箭頭比相機低多少（以玩家身高為單位）")]
    public float arrowDropBelowCamera = 0.55f;
    [Tooltip("箭頭長度（以玩家身高為單位）")]
    public float arrowLength = 0.9f;

    [Header("Skip")]
    [Tooltip("勾選：可以長按手把 B（或鍵盤 Backspace）跳過整個教學")]
    public bool allowSkip = true;
    [Tooltip("要長按 B 幾秒才跳過")]
    public float skipHoldTime = 2f;

    private const int TotalSteps = 8;

    private GameObject uiRoot;
    /// <summary>教學 UI 的根物件（HudVisibility 用來在購買頁面、死亡、遊戲結束時隱藏）</summary>
    public GameObject UIRoot => uiRoot;
    private Text titleText;
    private Text bodyText;
    private Text statusText;
    private Text footerText;

    private ZombieDirector director;
    private PlayerHealth player;
    private float worldScale = 1f;
    private ShootingController[] guns = new ShootingController[0];
    private int shotsFired;
    private bool boughtInShop;
    private bool skipped;
    private float skipHeld;

    // 3D 方向箭頭：指向 arrowTarget()，arrowHide() 為真時隱藏（例如已經走進區域）
    private GameObject arrowObject;
    private MeshRenderer arrowRenderer;
    private Material arrowMaterial;
    private bool arrowVisible;
    private Func<Transform> arrowTarget;
    private Func<bool> arrowHide;
    private Transform cameraTransform;

    public IEnumerator Run(ZombieDirector owner)
    {
        IsRunning = true;
        skipped = false;
        director = owner;

        player = FindFirstObjectByType<PlayerHealth>();
        worldScale = player != null ? Mathf.Max(0.01f, player.transform.lossyScale.y) : 1f;

        guns = FindObjectsByType<ShootingController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (ShootingController g in guns) g.Fired += OnFired;
        MoneyManager.MoneySpent += OnMoneySpent;

        BuildUI();

        yield return Welcome();
        if (!skipped) yield return HudStep();
        if (!skipped) yield return MoveStep();
        if (!skipped) yield return ShootStep();
        if (!skipped) yield return TurretStep();
        if (!skipped) yield return CombatStep();
        if (!skipped) yield return HealStep();
        if (!skipped) yield return SupplyStep();
        yield return Finish();

        Cleanup();
    }

    void OnDestroy()
    {
        Cleanup();
    }

    void Cleanup()
    {
        foreach (ShootingController g in guns) if (g != null) g.Fired -= OnFired;
        MoneyManager.MoneySpent -= OnMoneySpent;
        if (uiRoot != null) Destroy(uiRoot);
        DestroyArrow();
        IsRunning = false;
    }

    // ---------------- 各步驟 ----------------

    IEnumerator Welcome()
    {
        float end = Time.time + welcomeDuration;
        yield return RunStep(0, "歡迎來到基地防衛戰！",
            "殭屍會沿著地圖上的路線進攻基地。\n開戰前，先花一分鐘熟悉基本操作。",
            () => Time.time >= end || ConfirmPressed(),
            () => "按 A 開始", false);
    }

    IEnumerator HudStep()
    {
        PlayerHealth hp = player;
        BaseHealth baseHp = FindFirstObjectByType<BaseHealth>();
        TMPro.TextMeshProUGUI ammo = HudText.FindAmmoText();
        var highlights = new List<RectTransform>();
        if (hp != null && hp.healthText != null) highlights.Add(hp.healthText.rectTransform);
        if (baseHp != null && baseHp.healthText != null) highlights.Add(baseHp.healthText.rectTransform);
        if (ammo != null) highlights.Add(ammo.rectTransform);
        var baseScales = new List<Vector3>();
        foreach (RectTransform r in highlights) baseScales.Add(r.localScale);

        float minTime = Time.time + 2f; // 至少看 2 秒，避免一按就跳過
        yield return RunStep(1, "畫面資訊",
            "右下角 <b>HP</b> 是你的血量，下面是子彈：<b>目前 / 彈匣容量  x備用彈夾</b>\n" +
            "子彈打完會自動換彈夾，備用彈夾 <color=#FF5050>x0</color> 時要去補給區買。\n" +
            "左下角 <b>BASE</b> 是基地血量，被殭屍打到歸零就輸了！",
            () =>
            {
                // 閃動提示：三個數字一起放大縮小
                float pulse = 1f + 0.12f * (0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
                for (int i = 0; i < highlights.Count; i++)
                    if (highlights[i] != null) highlights[i].localScale = baseScales[i] * pulse;
                return Time.time >= minTime && ConfirmPressed();
            },
            () => Time.time >= minTime ? "看清楚了就按 A 繼續" : "看看畫面的右下角和左下角");

        for (int i = 0; i < highlights.Count; i++)
            if (highlights[i] != null) highlights[i].localScale = baseScales[i];
    }

    IEnumerator MoveStep()
    {
        Vector3 last = PlayerPos();
        float walked = 0f;
        float need = moveDistance * worldScale;

        yield return RunStep(2, "移動",
            "<b>左搖桿</b> 移動、<b>右搖桿</b> 轉動視角，\n<b>A</b> 跳躍，按住 <b>左搖桿</b> 衝刺。",
            () =>
            {
                Vector3 p = PlayerPos();
                Vector3 d = p - last; d.y = 0f;
                walked += d.magnitude;
                last = p;
                return walked >= need;
            },
            () => $"移動進度 {Mathf.Clamp01(walked / need) * 100f:0}%");
    }

    IEnumerator ShootStep()
    {
        if (guns.Length == 0) yield break;
        shotsFired = 0;

        yield return RunStep(3, "射擊",
            "<b>RT</b> 開槍、<b>LT</b> 瞄準、<b>X</b> 換彈匣，\n<b>LB / RB</b> 切換武器。",
            () => shotsFired >= shotsRequired,
            () => $"已開槍 {Mathf.Min(shotsFired, shotsRequired)} / {shotsRequired}");
    }

    IEnumerator TurretStep()
    {
        TurretBuildSpot[] spots = FindObjectsByType<TurretBuildSpot>(FindObjectsSortMode.None);
        if (spots.Length == 0 || TurretBuildUI.Instance == null) yield break;

        // 確保玩家買得起最便宜的砲台
        int cheapest = int.MaxValue;
        foreach (TurretBuildOption o in TurretBuildUI.Instance.turretOptions)
            if (o != null && o.cost < cheapest) cheapest = o.cost;
        if (cheapest != int.MaxValue) EnsureMoney(cheapest);

        yield return RunStep(4, "建造砲台",
            "走到空的<b>砲台底座</b>旁，按 <b>Y</b> 打開建造選單，\n<b>十字鍵上下</b> 選擇砲台，<b>A</b> 確認建造，<b>B</b> 取消。",
            () => AnyTurretBuilt(spots),
            () =>
            {
                if (TurretBuildUI.Instance != null && TurretBuildUI.Instance.IsMenuOpen) return "選一座砲台，按 A 建造";
                float d = NearestDistance(spots, s => !s.HasTurret);
                return d < 0f ? "" : $"最近的空底座：{d:0} 公尺";
            });
    }

    IEnumerator CombatStep()
    {
        if (director == null) yield break;
        List<ZombieHealth> zombies = director.SpawnTutorialZombies(tutorialZombieCount, tutorialRouteName);
        if (zombies.Count == 0) yield break;
        int total = zombies.Count;

        // 先教看大地圖：打開後看一下殭屍的紅點和路線
        MinimapCamera map = MinimapCamera.Instance;
        if (map != null)
        {
            float viewed = 0f;
            yield return RunStep(5, "用大地圖找殭屍",
                "有殭屍出現了！按 <b>十字鍵上</b> 打開<b>大地圖</b>，\n<b>紅點</b>是殭屍，<b>虛線</b>是牠們走的路線，<b>箭頭</b>是你自己。",
                () =>
                {
                    if (map == null) return true;
                    if (map.IsFullMap) viewed += Time.deltaTime;
                    return viewed >= fullMapViewTime;
                },
                () => map != null && map.IsFullMap
                    ? "找到紅點了嗎？記住牠們從哪裡來"
                    : "按 十字鍵上 打開大地圖");

            if (skipped) yield break;
        }

        yield return RunStep(6, "擊退殭屍",
            "照著地圖上的位置去攔截殭屍，用 <b>RT</b> 消滅牠們，砲台也會幫你攻擊。\n再按一次 <b>十字鍵上</b> 關閉大地圖，隨時都可以打開確認位置。",
            () => AliveCount(zombies) == 0,
            () =>
            {
                int alive = AliveCount(zombies);
                float d = NearestDistance(zombies.ToArray(), z => !z.isDead);
                string dist = d < 0f ? "" : $"    最近的殭屍：{d:0} 公尺";
                return $"已擊倒 {total - alive} / {total}{dist}";
            });
    }

    IEnumerator HealStep()
    {
        HealZone[] zones = FindObjectsByType<HealZone>(FindObjectsSortMode.None);
        if (zones.Length == 0 || player == null) yield break;

        // 先讓玩家受點傷，才有血可以補
        int target = Mathf.Max(1, Mathf.RoundToInt(player.maxHealth * healTestHealthRatio));
        if (!player.isDead && player.currentHealth > target)
            player.TakeDamage(player.currentHealth - target);

        // 箭頭指向最近的補血區，走進範圍（碰撞框水平範圍內）就隱藏
        SetArrow("補血區",
            () => NearestTransform(zones),
            () =>
            {
                HealZone z = Nearest(zones);
                return z != null && IsInsideHorizontally(z.gameObject);
            });

        yield return RunStep(7, "恢復血量",
            "你受傷了！走進<b>補血區</b>站著不動，血量會慢慢回復。\n把血量補滿就完成這一步。",
            () => player == null || player.currentHealth >= player.maxHealth,
            () =>
            {
                string hp = player != null ? $"血量 {player.currentHealth} / {player.maxHealth}" : "";
                float d = NearestDistance(zones, z => true);
                return d < 0f ? hp : $"{hp}    補血區：{d:0} 公尺";
            });
        ClearArrow();
    }

    IEnumerator SupplyStep()
    {
        SupplyZone[] zones = FindObjectsByType<SupplyZone>(FindObjectsSortMode.None);
        if (guns.Length == 0) yield break;

        int magPrice = 50;
        foreach (ShootingController g in guns)
            if (g != null && g.isActiveAndEnabled) { magPrice = g.magazinePrice; break; }
        EnsureMoney(magPrice);
        boughtInShop = false;

        if (zones.Length > 0)
            SetArrow("補給區", () => NearestTransform(zones), () => SupplyZone.IsPlayerInside);

        yield return RunStep(8, "購買補給",
            "走進<b>補給區</b>（地上的藍色圓圈），按 <b>Select</b> 打開商店，\n<b>十字鍵</b> 選擇、<b>A</b> 購買彈匣或升級，<b>B</b> 關閉。",
            () => boughtInShop,
            () =>
            {
                if (zones.Length > 0 && !SupplyZone.IsPlayerInside)
                {
                    float d = NearestDistance(zones, z => true);
                    return d < 0f ? "" : $"補給區：{d:0} 公尺";
                }
                return "按 Select 打開商店，買一樣東西";
            });
        ClearArrow();
    }

    IEnumerator Finish()
    {
        float end = Time.time + finishDuration;
        string body = skipped
            ? "已跳過教學。\n第一波殭屍即將來襲，守住基地！"
            : "你已經學會所有基本操作。\n第一波殭屍即將來襲，守住基地！";
        SetTexts("教學完成！", body, "", "");
        while (Time.time < end) yield return null;
    }

    // ---------------- 共用流程 ----------------

    /// <summary>顯示一個步驟，直到 done() 為真；完成後顯示打勾再進下一步</summary>
    IEnumerator RunStep(int index, string title, string body, Func<bool> done, Func<string> status, bool showComplete = true)
    {
        string header = index > 0 ? $"教學 {index}/{TotalSteps}　{title}" : title;
        while (true)
        {
            if (allowSkip && SkipHeld()) { skipped = true; ClearArrow(); yield break; }
            if (done()) break;
            SetTexts(header, body, status != null ? status() : "", Footer());
            UpdateArrow();
            yield return null;
        }

        ClearArrow();
        if (!showComplete) yield break;
        SetTexts(header, body, "<color=#7CFC7C>✔ 完成！</color>", Footer());
        if (GameAudio.Sounds != null) GameAudio.PlayUI(GameAudio.Sounds.tutorialStep);
        float end = Time.time + stepCompleteDelay;
        while (Time.time < end) yield return null;
    }

    string Footer()
    {
        if (!allowSkip) return "";
        return skipHeld > 0f
            ? $"跳過教學中… {Mathf.Clamp01(skipHeld / skipHoldTime) * 100f:0}%"
            : $"長按 B {skipHoldTime:0} 秒跳過教學";
    }

    void OnFired(bool hit, RaycastHit info, Vector3 point)
    {
        shotsFired++;
    }

    void OnMoneySpent(int amount)
    {
        // 在補給區裡（或場景沒有補給區）花錢，而且不是在建造砲台 → 算是買到補給
        bool inZone = !SupplyZone.AnyZoneExists || SupplyZone.IsPlayerInside;
        bool building = TurretBuildUI.Instance != null && TurretBuildUI.Instance.IsMenuOpen;
        if (inZone && !building) boughtInShop = true;
    }

    // ---------------- 方向箭頭 ----------------

    void SetArrow(string label, Func<Transform> target, Func<bool> hide)
    {
        arrowTarget = target;
        arrowHide = hide;
        if (arrowObject == null) Build3DArrow();
    }

    void ClearArrow()
    {
        arrowTarget = null;
        arrowHide = null;
        SetArrowVisible(false);
    }

    void SetArrowVisible(bool visible)
    {
        arrowVisible = visible;
        if (arrowObject != null && arrowObject.activeSelf != visible) arrowObject.SetActive(visible);
    }

    /// <summary>箭頭浮在相機前下方，水平轉向目標；會輕微上下浮動、閃爍</summary>
    void UpdateArrow()
    {
        if (arrowObject == null) return;

        Transform target = arrowTarget != null ? arrowTarget() : null;
        bool show = target != null && player != null && (arrowHide == null || !arrowHide())
                    && HudVisibility.State == HudVisibility.HudState.Normal; // 購買頁面、死亡、遊戲結束時不顯示
        SetArrowVisible(show);
        if (!show) return;

        if (cameraTransform == null)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null && pc.cameraTransform != null) cameraTransform = pc.cameraTransform;
            else if (Camera.main != null) cameraTransform = Camera.main.transform;
        }
        Transform view = cameraTransform != null ? cameraTransform : player.transform;

        Vector3 forward = view.forward; forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = player.transform.forward;
        forward.Normalize();

        float bob = Mathf.Sin(Time.time * 3f) * 0.05f;
        Vector3 pos = view.position + forward * (arrowForwardDistance * worldScale)
                      + Vector3.down * ((arrowDropBelowCamera - bob) * worldScale);
        arrowObject.transform.position = pos;
        arrowObject.transform.localScale = Vector3.one * (arrowLength * worldScale);

        Vector3 dir = target.position - pos; dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f)
            arrowObject.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

        if (arrowMaterial != null)
        {
            Color c = arrowColor;
            c.a *= Mathf.Lerp(0.7f, 1f, (Mathf.Sin(Time.time * 4f) + 1f) * 0.5f);
            arrowMaterial.color = c;
        }
    }

    void Build3DArrow()
    {
        arrowObject = new GameObject("TutorialArrow3D");
        arrowObject.AddComponent<MeshFilter>().sharedMesh = CreateArrowMesh();
        arrowRenderer = arrowObject.AddComponent<MeshRenderer>();
        arrowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        arrowRenderer.receiveShadows = false;

        // Sprites/Default：不受光、支援透明、雙面，內建和 URP 都能用（專案其他地方也用這個）
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            arrowMaterial = new Material(shader) { color = arrowColor, renderQueue = 3100 };
            arrowRenderer.sharedMaterial = arrowMaterial;
        }

        // 不讓小地圖攝影機拍到箭頭
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        Camera.onPreCull += OnCameraPreCull;
        Camera.onPostRender += OnCameraPostRender;

        SetArrowVisible(false);
    }

    void DestroyArrow()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
        Camera.onPreCull -= OnCameraPreCull;
        Camera.onPostRender -= OnCameraPostRender;
        if (arrowObject != null) Destroy(arrowObject);
        if (arrowMaterial != null) Destroy(arrowMaterial);
        arrowObject = null;
    }

    void OnBeginCameraRendering(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam) { OnCameraPreCull(cam); }
    void OnEndCameraRendering(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam) { OnCameraPostRender(cam); }

    void OnCameraPreCull(Camera cam)
    {
        if (arrowRenderer != null && arrowVisible && cam != null && cam.GetComponent<MinimapCamera>() != null)
            arrowRenderer.enabled = false;
    }

    void OnCameraPostRender(Camera cam)
    {
        if (arrowRenderer != null) arrowRenderer.enabled = true;
    }

    /// <summary>有厚度的平面箭頭，指向 +Z，長度 1（z -0.5 ~ 0.5）</summary>
    static Mesh CreateArrowMesh()
    {
        // 輪廓（XZ 平面，逆時針從上往下看）
        Vector2[] outline =
        {
            new Vector2(-0.12f, -0.5f), new Vector2(0.12f, -0.5f), new Vector2(0.12f, 0.05f),
            new Vector2(0.32f, 0.05f), new Vector2(0f, 0.5f), new Vector2(-0.32f, 0.05f),
            new Vector2(-0.12f, 0.05f)
        };
        const float half = 0.06f; // 厚度一半
        int n = outline.Length;

        var verts = new System.Collections.Generic.List<Vector3>();
        var tris = new System.Collections.Generic.List<int>();

        // 上下面（扇形三角化：箭身矩形 + 箭頭三角形）
        int[][] faces = { new[] { 0, 1, 2 }, new[] { 0, 2, 6 }, new[] { 3, 4, 5 }, new[] { 2, 3, 5 }, new[] { 2, 5, 6 } };
        for (int side = 0; side < 2; side++)
        {
            float y = side == 0 ? half : -half;
            int start = verts.Count;
            foreach (Vector2 v in outline) verts.Add(new Vector3(v.x, y, v.y));
            foreach (int[] f in faces)
            {
                if (side == 0) { tris.Add(start + f[0]); tris.Add(start + f[2]); tris.Add(start + f[1]); }
                else { tris.Add(start + f[0]); tris.Add(start + f[1]); tris.Add(start + f[2]); }
            }
        }

        // 側面
        for (int i = 0; i < n; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % n];
            int start = verts.Count;
            verts.Add(new Vector3(a.x, half, a.y));
            verts.Add(new Vector3(b.x, half, b.y));
            verts.Add(new Vector3(b.x, -half, b.y));
            verts.Add(new Vector3(a.x, -half, a.y));
            tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
            tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
        }

        Mesh mesh = new Mesh { name = "TutorialArrow" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    Transform NearestTransform<T>(T[] targets) where T : Component
    {
        T nearest = Nearest(targets);
        return nearest != null ? nearest.transform : null;
    }

    T Nearest<T>(T[] targets) where T : Component
    {
        if (player == null) return null;
        Vector3 p = PlayerPos();
        T best = null;
        float bestDist = float.MaxValue;
        foreach (T t in targets)
        {
            if (t == null) continue;
            Vector3 d = t.transform.position - p; d.y = 0f;
            if (d.sqrMagnitude < bestDist) { bestDist = d.sqrMagnitude; best = t; }
        }
        return best;
    }

    /// <summary>玩家是否在物件碰撞框的水平範圍內（補血區用 Trigger，抓不到進出事件時用這個判斷）</summary>
    bool IsInsideHorizontally(GameObject zone)
    {
        Collider col = zone.GetComponentInChildren<Collider>();
        if (col == null || player == null) return false;
        Bounds b = col.bounds;
        Vector3 p = PlayerPos();
        return p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z;
    }

    void EnsureMoney(int amount)
    {
        MoneyManager mm = MoneyManager.Instance;
        if (mm != null && mm.currentMoney < amount) mm.AddMoney(amount - mm.currentMoney);
    }

    bool AnyTurretBuilt(TurretBuildSpot[] spots)
    {
        foreach (TurretBuildSpot s in spots) if (s != null && s.HasTurret) return true;
        return false;
    }

    int AliveCount(List<ZombieHealth> zombies)
    {
        int alive = 0;
        foreach (ZombieHealth z in zombies) if (z != null && !z.isDead) alive++;
        return alive;
    }

    Vector3 PlayerPos()
    {
        return player != null ? player.transform.position : Vector3.zero;
    }

    /// <summary>玩家到最近目標的水平距離（換算成玩家身高比例的「公尺」），找不到回傳 -1</summary>
    float NearestDistance<T>(T[] targets, Func<T, bool> filter) where T : Component
    {
        if (player == null) return -1f;
        Vector3 p = PlayerPos();
        float best = float.MaxValue;
        foreach (T t in targets)
        {
            if (t == null || !filter(t)) continue;
            Vector3 d = t.transform.position - p; d.y = 0f;
            best = Mathf.Min(best, d.magnitude);
        }
        return best == float.MaxValue ? -1f : best / worldScale;
    }

    /// <summary>長按手把 B 一段時間才跳過（B 平常也用來關選單，避免誤觸）；鍵盤 Backspace 直接跳過</summary>
    bool SkipHeld()
    {
        if (Keyboard.current != null && Keyboard.current.backspaceKey.wasPressedThisFrame) return true;

        bool holding = Gamepad.current != null && Gamepad.current.buttonEast.isPressed;
        skipHeld = holding ? skipHeld + Time.unscaledDeltaTime : 0f;
        return skipHeld >= skipHoldTime;
    }

    bool ConfirmPressed()
    {
        return (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame) ||
               (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame));
    }

    // ---------------- UI ----------------

    void SetTexts(string title, string body, string status, string footer)
    {
        if (titleText != null) titleText.text = title;
        if (bodyText != null) bodyText.text = body;
        if (statusText != null) statusText.text = status;
        if (footerText != null) footerText.text = footer;
    }

    void BuildUI()
    {
        // TMP 預設字型沒有中文，用系統字型的舊版 Text 顯示
        Font font = Font.CreateDynamicFontFromOSFont(new[]
        {
            "Microsoft JhengHei UI", "Microsoft JhengHei", "Microsoft YaHei",
            "PingFang TC", "Noto Sans CJK TC", "Noto Sans TC", "Noto Sans CJK SC", "Arial"
        }, 28);

        uiRoot = new GameObject("TutorialUI", typeof(RectTransform));
        Canvas canvas = uiRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = uiRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panel = new GameObject("Panel", typeof(RectTransform));
        panel.transform.SetParent(uiRoot.transform, false);
        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.7f);
        bg.raycastTarget = false;
        RectTransform pr = panel.GetComponent<RectTransform>();
        pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 1f);
        pr.pivot = new Vector2(0.5f, 1f);
        pr.anchoredPosition = new Vector2(0f, -110f);
        pr.sizeDelta = new Vector2(1320f, 360f);

        titleText = CreateText(panel.transform, "Title", font, 48, FontStyle.Bold, new Color(1f, 0.84f, 0.2f), -18f, 60f);
        bodyText = CreateText(panel.transform, "Body", font, 34, FontStyle.Normal, Color.white, -86f, 150f);
        statusText = CreateText(panel.transform, "Status", font, 34, FontStyle.Bold, new Color(0.55f, 0.9f, 1f), -248f, 46f);
        footerText = CreateText(panel.transform, "Footer", font, 24, FontStyle.Normal, new Color(0.7f, 0.7f, 0.7f), -310f, 34f);

    }

    Text CreateText(Transform parent, string name, Font font, int size, FontStyle style, Color color, float y, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAnchor.UpperCenter;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = new Vector2(0f, 1f);
        r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = new Vector2(0f, y);
        r.sizeDelta = new Vector2(-40f, height);
        return t;
    }
}
