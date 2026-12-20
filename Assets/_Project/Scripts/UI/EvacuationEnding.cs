using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 結局演出：所有關卡打完後 → 天慢慢變亮（日出）→ 救援直升機飛進基地降落在停機坪 →
/// 玩家走到直升機旁就上機 → 鏡頭切到外面看直升機起飛 → 跳出通關畫面（VictoryScreen）。
/// 用選單 Tools > 加上結局：天亮與直升機撤離 產生。
/// </summary>
public class EvacuationEnding : MonoBehaviour
{
    public ZombieDirector director;
    public VictoryScreen victory;
    public EvacHelicopter helicopter;
    [Tooltip("直升機降落的位置（停機坪中間），可以在 Scene 視窗拖動")]
    public Transform landingPoint;
    [Tooltip("天亮時換上的溫和音樂（留空會自動用 Resources/Music/Dawn_Music）")]
    public AudioClip dawnMusic;
    [Tooltip("結局開始後幾秒，Boss 音樂慢慢換成溫和的音樂")]
    public float musicChangeDelay = 4f;
    [Tooltip("起飛後畫面變暗接著播的結局劇情（右下角可以 SKIP）")]
    public StoryIntro epilogue;
    [Tooltip("起飛後幾秒開始變暗（大約飛到最高點的時候）")]
    public float fadeOutAfter = 4.5f;
    [Tooltip("直升機最高飛到幾倍機身長度的高度")]
    public float maxAltitude = 4f;
    public float fadeOutTime = 2.5f;
    [Tooltip("結局劇情文字播完後，畫面慢慢變暗的秒數")]
    public float epilogueFadeOutTime = 2f;
    [Tooltip("綠色信號煙")]
    public ParticleSystem signalSmoke;

    [Header("提示（跟教學一樣的樣式）")]
    public Color arrowColor = new Color(1f, 0.84f, 0.2f, 0.45f);

    [Header("天亮")]
    [Tooltip("日出用的天空材質")]
    public Material dawnSkybox;
    public float dawnDuration = 12f;
    public Color dawnFogColor = new Color(0.78f, 0.66f, 0.56f);
    [Tooltip("天亮後霧的結束距離會乘上這個倍數（數字越大看得越遠）")]
    public float fogDistanceMultiplier = 6f;
    public Color dawnAmbient = new Color(0.62f, 0.57f, 0.52f);
    public Color dawnSunColor = new Color(1f, 0.82f, 0.62f);
    public float dawnSunIntensity = 1.4f;
    [Tooltip("太陽最後的仰角（度）")]
    public float dawnSunElevation = 14f;

    [Header("直升機")]
    [Tooltip("開始天亮後幾秒，直升機開始飛進來")]
    public float helicopterDelay = 4f;
    public float approachTime = 13f;
    public float descendTime = 5f;
    [Tooltip("玩家離機艙門多近（直升機長度的倍數）就會登機")]
    public float boardDistance = 0.4f;

    private bool started;
    private bool boarded;
    private Transform player;
    private float playerScale = 1f;
    private float worldScale = 1f;

    // 教學樣式的提示面板
    private GameObject uiRoot;
    private Text titleText, bodyText, statusText;
    // 3D 方向箭頭
    private GameObject arrowObject;
    private MeshRenderer arrowRenderer;
    private Material arrowMaterial;
    private Transform cameraTransform;

    void Awake()
    {
        if (director == null) director = FindAnyObjectByType<ZombieDirector>();
        if (victory == null) victory = FindAnyObjectByType<VictoryScreen>();
        if (helicopter != null) helicopter.gameObject.SetActive(false);
        if (signalSmoke != null) signalSmoke.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        if (director == null) director = FindAnyObjectByType<ZombieDirector>();
        if (director != null) director.onAllLevelsCleared.AddListener(Begin);
    }

    void OnDisable()
    {
        if (director != null) director.onAllLevelsCleared.RemoveListener(Begin);
    }

    [ContextMenu("測試：直接開始結局")]
    public void Begin()
    {
        if (started || GameOverManager.GameIsOver) return;
        started = true;
        Debug.Log("[Evac] 結局開始：天亮、直升機準備起飛");

        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc != null)
        {
            player = pc.transform;
            CharacterController cc = pc.GetComponent<CharacterController>();
            playerScale = cc != null ? cc.height * pc.transform.lossyScale.y / 1.8f : pc.transform.lossyScale.y;
            worldScale = Mathf.Max(0.01f, pc.transform.lossyScale.y);
            cameraTransform = pc.cameraTransform;
        }
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;

        StartCoroutine(Dawn());
        StartCoroutine(Run());
        StartCoroutine(ChangeMusic());
    }

    // Boss 倒下後音樂繼續播，天亮時慢慢換成溫和的音樂
    private IEnumerator ChangeMusic()
    {
        yield return new WaitForSeconds(musicChangeDelay);
        if (dawnMusic == null) dawnMusic = Resources.Load<AudioClip>("Music/Dawn_Music");
        GameAudio.CrossfadeMusic(dawnMusic, 8f);
    }

    // ---------------- 天亮 ----------------
    private IEnumerator Dawn()
    {
        Light sun = RenderSettings.sun;
        if (sun == null)
            foreach (Light l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional) { sun = l; break; }

        Color fog0 = RenderSettings.fogColor;
        float fogEnd0 = RenderSettings.fogEndDistance;
        float fogDensity0 = RenderSettings.fogDensity;
        Color amb0 = RenderSettings.ambientLight;
        Color sky0 = RenderSettings.ambientSkyColor, eq0 = RenderSettings.ambientEquatorColor, gr0 = RenderSettings.ambientGroundColor;
        Color sunCol0 = sun != null ? sun.color : Color.white;
        float sunInt0 = sun != null ? sun.intensity : 1f;
        Quaternion sunRot0 = sun != null ? sun.transform.rotation : Quaternion.identity;
        // 太陽從地平線下方慢慢升起（方位維持原本的方向）
        Vector3 f = sun != null ? sun.transform.forward : Vector3.forward;
        float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        Quaternion sunRotLow = Quaternion.Euler(-4f, yaw, 0f);
        Quaternion sunRot1 = Quaternion.Euler(dawnSunElevation, yaw, 0f);

        // 1. 先把原本的血月天空慢慢調暗（用複製品，不會改到原本的材質）
        Material night = RenderSettings.skybox != null ? new Material(RenderSettings.skybox) : null;
        if (night != null) RenderSettings.skybox = night;
        float exp0 = night != null && night.HasProperty("_Exposure") ? night.GetFloat("_Exposure") : 1f;
        for (float t = 0f; t < 2f; t += Time.deltaTime)
        {
            if (night != null && night.HasProperty("_Exposure")) night.SetFloat("_Exposure", Mathf.Lerp(exp0, 0f, t / 2f));
            yield return null;
        }

        // 2. 換成日出天空，從暗慢慢變亮
        Material dawn = dawnSkybox != null ? new Material(dawnSkybox) : null;
        if (dawn != null)
        {
            RenderSettings.skybox = dawn;
            if (sun != null) RenderSettings.sun = sun;
        }
        float dawnExp = dawn != null && dawn.HasProperty("_Exposure") ? dawn.GetFloat("_Exposure") : 1.3f;

        for (float t = 0f; t < dawnDuration; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / dawnDuration);
            if (dawn != null && dawn.HasProperty("_Exposure")) dawn.SetFloat("_Exposure", Mathf.Lerp(0.05f, dawnExp, k));
            RenderSettings.fogColor = Color.Lerp(fog0, dawnFogColor, k);
            RenderSettings.fogEndDistance = Mathf.Lerp(fogEnd0, fogEnd0 * fogDistanceMultiplier, k);
            RenderSettings.fogDensity = Mathf.Lerp(fogDensity0, fogDensity0 / fogDistanceMultiplier, k);
            RenderSettings.ambientLight = Color.Lerp(amb0, dawnAmbient, k);
            RenderSettings.ambientSkyColor = Color.Lerp(sky0, dawnAmbient, k);
            RenderSettings.ambientEquatorColor = Color.Lerp(eq0, dawnAmbient * 0.85f, k);
            RenderSettings.ambientGroundColor = Color.Lerp(gr0, dawnAmbient * 0.5f, k);
            if (sun != null)
            {
                sun.color = Color.Lerp(sunCol0, dawnSunColor, k);
                sun.intensity = Mathf.Lerp(sunInt0, dawnSunIntensity, k);
                sun.transform.rotation = k < 0.15f ? Quaternion.Slerp(sunRot0, sunRotLow, k / 0.15f)
                                                   : Quaternion.Slerp(sunRotLow, sunRot1, (k - 0.15f) / 0.85f);
            }
            if ((int)(t * 4f) != (int)((t - Time.deltaTime) * 4f)) DynamicGI.UpdateEnvironment();
            yield return null;
        }
        DynamicGI.UpdateEnvironment();
    }

    // ---------------- 直升機 ----------------
    private IEnumerator Run()
    {
        yield return new WaitForSeconds(1.5f);
        BuildUI();
        SetTexts("撤離行動",
            "天亮了，你撐過來了！\n救援直升機正在趕來，準備撤離。",
            "直升機抵達中…");

        yield return new WaitForSeconds(Mathf.Max(0f, helicopterDelay - 1.5f));
        if (helicopter == null || landingPoint == null) yield break;

        Transform heli = helicopter.transform;
        float size = heli.localScale.y;
        Vector3 land = GroundAt(landingPoint.position, size);
        helicopter.groundHeight = land.y;

        // 從太陽的方向飛進來
        Vector3 from = RenderSettings.sun != null ? -RenderSettings.sun.transform.forward : -landingPoint.forward;
        from.y = 0f;
        if (from.sqrMagnitude < 0.01f) from = Vector3.forward;
        from.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, from);
        Vector3 start = land + from * size * 28f + side * size * 6f + Vector3.up * size * 7f;
        Vector3 hover = land + Vector3.up * size * 1.6f;

        heli.position = start;
        heli.rotation = Quaternion.LookRotation(-from);
        helicopter.power = 1f;
        SetBlockers(heli, false); // 飛行和降落時不擋人，避免把玩家壓在底下
        helicopter.gameObject.SetActive(true);
        Debug.Log($"[Evac] 直升機出發｜大小 {size:0}｜降落點 {land}");

        // 飛進來（曲線，越接近越慢）
        Vector3 c1 = start - from * size * 10f;
        Vector3 c2 = hover + from * size * 8f + Vector3.up * size * 1f;
        Vector3 prev = start;
        for (float t = 0f; t < approachTime; t += Time.deltaTime)
        {
            Vector3 toPad = heli.position - land; toPad.y = 0f;
            SetTexts("撤離行動", "天亮了，你撐過來了！\n救援直升機正在趕來，準備撤離。",
                     $"直升機抵達中…　距離基地 {toPad.magnitude / playerScale:0} 公尺");
            float u = 1f - Mathf.Pow(1f - t / approachTime, 2.2f);
            Vector3 p = Bezier(start, c1, c2, hover, u);
            Vector3 v = (p - prev) / Mathf.Max(Time.deltaTime, 0.0001f);
            prev = p;
            heli.position = p;
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            if (flat.sqrMagnitude > 0.0001f)
            {
                float speed = flat.magnitude / size;
                Quaternion look = Quaternion.LookRotation(flat);
                heli.rotation = Quaternion.Slerp(heli.rotation, look * Quaternion.Euler(Mathf.Clamp(speed * 2.5f, 0f, 15f), 0f, 0f), Time.deltaTime * 3f);
            }
            yield return null;
        }

        // 降落
        Quaternion level = Quaternion.LookRotation(Vector3.ProjectOnPlane(heli.forward, Vector3.up).normalized);
        Quaternion rot0 = heli.rotation;
        for (float t = 0f; t < descendTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / descendTime);
            heli.position = Vector3.Lerp(hover, land, k) + Vector3.up * Mathf.Sin(t * 2.3f) * size * 0.03f * (1f - k);
            heli.rotation = Quaternion.Slerp(rot0, level, k);
            yield return null;
        }
        heli.position = land;
        Debug.Log("[Evac] 直升機降落完成");
        PushPlayerOut(heli, size);
        SetBlockers(heli, true);
        heli.rotation = level;
        helicopter.power = 0.75f;

        // 提示玩家上機
        PlayStepSound();
        if (signalSmoke != null)
        {
            signalSmoke.transform.position = land + heli.right * size * 0.75f;
            signalSmoke.gameObject.SetActive(true);
            signalSmoke.Play();
        }

        string body = "直升機已降落在<b>停機坪</b>！\n跟著箭頭走到直升機側邊的<b>機艙門</b>旁就會登機。";
        while (!boarded)
        {
            if (player != null)
            {
                Vector3 door = NearestDoor(heli, size);
                Vector3 d = player.position - door;
                d.y = 0f;
                float dist = d.magnitude;
                SetTexts("撤離行動　搭上直升機", body, $"機艙門：{Mathf.Max(0f, dist / playerScale):0} 公尺");
                UpdateArrow(door);
                if (dist < size * boardDistance) boarded = true;
            }
            yield return null;
        }
        SetArrowVisible(false);
        SetTexts("撤離行動　搭上直升機", body, "<color=#7CFC7C>✔ 登機完成！</color>");
        PlayStepSound();

        Debug.Log("[Evac] 玩家登機，開始起飛");
        SetBlockers(heli, false);
        yield return TakeOff(heli, land, size);
    }

    private IEnumerator TakeOff(Transform heli, Vector3 land, float size)
    {

        // 玩家上機：停止操作、藏起武器和 HUD，把攝影機拿出來拍外面
        Camera cam = null;
        PlayerController pc = player != null ? player.GetComponent<PlayerController>() : null;
        if (pc != null)
        {
            if (pc.cameraTransform != null) cam = pc.cameraTransform.GetComponent<Camera>();
            DisablePlayer(pc);
        }
        if (cam == null) cam = Camera.main;
        CloseMenus();
        Time.timeScale = 1f;
        HideHud();

        // 用一台新的攝影機拍登機後的畫面（玩家的攝影機會被其他腳本每幀拉回原位，所以不動它）
        Transform camT = CreateRideCamera(cam);
        rideCam = camT;
        if (player != null)
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

        // 坐在機艙門口（靠玩家那一側），眼睛平視往外看
        float side = 1f;
        if (player != null) side = Vector3.Dot(player.position - heli.position, heli.right) >= 0f ? 1f : -1f;
        Vector3 seatLocal = new Vector3(0.115f * side, 0.2f, 0.02f);
        Vector3 camStart = camT.position;
        Quaternion camRotStart = camT.rotation;

        helicopter.power = 1f;
        outroStarted = false;
        blackReached = false;
        for (float t = 0f; t < 30f && !blackReached; t += Time.deltaTime)
        {
            // 商店／砲台選單之類的會把時間暫停，起飛途中不准暫停
            if (Time.timeScale < 0.99f) { CloseMenus(); Time.timeScale = 1f; }
            // 先垂直升空，再慢慢爬到最高點（只往前飄一點點，不會飛出地圖）
            float up = t < 2.5f ? Mathf.SmoothStep(0f, 1.5f, t / 2.5f)
                                : Mathf.Lerp(1.5f, maxAltitude, 1f - Mathf.Pow(1f - Mathf.Clamp01((t - 2.5f) / 4f), 2f));
            float fwd = t < 2.5f ? 0f : Mathf.SmoothStep(0f, 1.5f, (t - 2.5f) / 6f);
            Vector3 dir = Vector3.ProjectOnPlane(heli.forward, Vector3.up).normalized;
            heli.position = land + Vector3.up * up * size + dir * fwd * size;
            float pitch = t < 2.5f ? 0f : Mathf.Min(8f, (t - 2.5f) * 4f);
            heli.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(pitch, 0f, 0f);

            // 鏡頭跟著直升機，但一直保持水平（不會跟著機身傾斜）
            Vector3 seat = heli.position + Quaternion.LookRotation(dir) * Vector3.Scale(seatLocal, Vector3.one * size);
            Vector3 outward = Vector3.Cross(Vector3.up, dir) * side; // 門外的方向
            Vector3 lookDir = Quaternion.AngleAxis(-25f * side, Vector3.up) * outward; // 稍微偏向機頭
            // 越飛越高，視線越往下看基地，不會看到地圖外面
            float lookDown = Mathf.Lerp(6f, 24f, Mathf.Clamp01((t - 1f) / 3.5f));
            Quaternion level = Quaternion.LookRotation(lookDir) * Quaternion.Euler(lookDown, 0f, 0f);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1f));
            camT.position = Vector3.Lerp(camStart, seat, k);
            camT.rotation = Quaternion.Slerp(camRotStart, level, k);

            if (uiRoot != null && uiRoot.activeSelf && t > 1.2f)
            {
                uiRoot.SetActive(false);
                Debug.Log($"[Evac] 起飛中｜直升機高度 {heli.position.y - land.y:0}｜鏡頭 {camT.position}｜時間倍率 {Time.timeScale}");
            }
            if (!outroStarted && t > fadeOutAfter)
            {
                outroStarted = true;
                StartCoroutine(Outro());
            }
            yield return null;
        }
        // 畫面全黑後直升機就停在那裡，之後通關畫面的背景就是直升機上看出去的天空
    }

    private Transform rideCam;
    private bool outroStarted;
    private bool blackReached;
    private Image fadeImage;

    // 畫面慢慢變暗 → 結局劇情（可跳過）→ 通關畫面
    private IEnumerator Outro()
    {
        Debug.Log("[Evac] 畫面變暗，準備播結局劇情");
        GameAudio.CrossfadeMusic(null, fadeOutTime * 2f); // 遊戲音樂跟著畫面一起淡出
        EnsureFade();
        float vol0 = helicopter.engine != null ? helicopter.engine.volume : 1f;
        for (float t = 0f; t < fadeOutTime; t += Time.unscaledDeltaTime)
        {
            float k = t / fadeOutTime;
            SetFade(k);
            if (helicopter.engine != null) helicopter.engine.volume = vol0 * (1f - k);
            yield return null;
        }
        SetFade(1f);
        blackReached = true;
        AudioListener.pause = true; // 遊戲裡的聲音先停，劇情音樂照常
        yield return new WaitForSecondsRealtime(0.6f);

        if (epilogue != null)
        {
            epilogue.Play();
            yield return FadeImage(1f, 0f, 1f);
            while (!epilogue.IsDone) yield return null;
            // 劇情文字播完：劇情畫面本身慢慢變暗到全黑（黑幕在劇情下面，先鋪好）
            SetFade(1f);
            if (epilogue.group != null)
            {
                float a0 = epilogue.group.alpha;
                for (float t = 0f; t < epilogueFadeOutTime; t += Time.unscaledDeltaTime)
                {
                    epilogue.group.alpha = Mathf.Lerp(a0, 0f, Mathf.SmoothStep(0f, 1f, t / epilogueFadeOutTime));
                    yield return null;
                }
                epilogue.group.alpha = 0f;
            }
            epilogue.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(0.4f);
        }

        // 通關畫面的背景：鏡頭移到可以看到整個基地的位置（天亮後的基地）
        BaseShot();
        Debug.Log("[Evac] 結局劇情結束，顯示通關畫面");
        if (victory != null) victory.Show();
        yield return FadeImage(1f, 0f, 1.2f);
        if (fadeImage != null) fadeImage.transform.parent.gameObject.SetActive(false);
    }

    private void BaseShot()
    {
        if (rideCam == null) return;
        if (helicopter != null) helicopter.gameObject.SetActive(false); // 直升機已經飛走了
        if (signalSmoke != null) signalSmoke.gameObject.SetActive(false);

        BaseHealth b = FindAnyObjectByType<BaseHealth>();
        Bounds bb = new Bounds(landingPoint != null ? landingPoint.position : Vector3.zero, Vector3.one);
        if (b != null)
        {
            bb = new Bounds(b.transform.position, Vector3.zero);
            foreach (Renderer r in b.GetComponentsInChildren<Renderer>()) bb.Encapsulate(r.bounds);
        }
        float extent = Mathf.Max(bb.extents.x, bb.extents.z, 1f);

        // 太陽在鏡頭背後，基地是被照亮的那一面
        Vector3 dir = RenderSettings.sun != null ? RenderSettings.sun.transform.forward : Vector3.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
        dir = Quaternion.AngleAxis(25f, Vector3.up) * dir.normalized; // 斜一點比較有立體感
        Vector3 target = new Vector3(bb.center.x, bb.min.y + bb.size.y * 0.25f, bb.center.z);
        Vector3 want = target - dir * extent * 2.2f + Vector3.up * extent * 0.9f;

        // 中間如果有東西擋住就往前靠
        Vector3 to = want - target;
        float dist = to.magnitude;
        foreach (RaycastHit h in Physics.RaycastAll(target + Vector3.up * extent * 0.3f, to.normalized, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            if (b != null && h.transform.IsChildOf(b.transform)) continue;
            if (player != null && h.transform.IsChildOf(player)) continue;
            dist = Mathf.Min(dist, h.distance * 0.9f);
        }
        rideCam.position = target + to.normalized * Mathf.Max(dist, extent * 0.8f);
        rideCam.rotation = Quaternion.LookRotation(target - rideCam.position);
        Camera c = rideCam.GetComponent<Camera>();
        if (c != null) c.fieldOfView = 55f;
    }

    private void EnsureFade()
    {
        if (fadeImage != null) return;
        GameObject root = new GameObject("EvacFade", typeof(RectTransform));
        Canvas c = root.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 450; // 在通關畫面上面、結局劇情下面
        GameObject img = new GameObject("Black", typeof(RectTransform));
        img.transform.SetParent(root.transform, false);
        RectTransform r = img.GetComponent<RectTransform>();
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        fadeImage = img.AddComponent<Image>();
        fadeImage.color = new Color(0f, 0f, 0f, 0f);
        fadeImage.raycastTarget = false;
    }

    private void SetFade(float a)
    {
        if (fadeImage == null) return;
        Color c = fadeImage.color;
        c.a = a;
        fadeImage.color = c;
    }

    private IEnumerator FadeImage(float from, float to, float time)
    {
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            SetFade(Mathf.Lerp(from, to, t / time));
            yield return null;
        }
        SetFade(to);
    }

    private void DisablePlayer(PlayerController pc)
    {
        pc.enabled = false;
        foreach (MonoBehaviour m in pc.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (m is ShootingController || m is WeaponSwitcher || m is WeaponAimRecoil || m is SniperScope || m is CameraViewSwitcher)
                m.enabled = false;
        }
        CharacterController cc = pc.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
    }

    // 關掉遊戲中的 HUD（結局、通關畫面、這個提示自己除外）
    private void HideHud()
    {
        Canvas mine = uiRoot != null ? uiRoot.GetComponent<Canvas>() : null;
        foreach (Canvas c in FindObjectsByType<Canvas>())
        {
            if (!c.isRootCanvas || c == mine) continue;
            if (victory != null && c.transform == victory.transform) continue;
            if (c.GetComponent<ChapterTitle>() != null) continue;
            if (epilogue != null && epilogue.transform.IsChildOf(c.transform)) continue; // 結局劇情
            if (c.renderMode == RenderMode.WorldSpace) continue;
            c.enabled = false;
        }
    }

    private Vector3 GroundAt(Vector3 p, float size)
    {
        RaycastHit[] hits = Physics.RaycastAll(p + Vector3.up * size * 5f, Vector3.down, size * 15f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 result = p;
        foreach (RaycastHit h in hits)
        {
            if (helicopter != null && h.transform.IsChildOf(helicopter.transform)) continue;
            if (player != null && h.transform.IsChildOf(player)) continue;
            if (h.rigidbody != null) continue;
            float d = Mathf.Abs(h.point.y - p.y);
            if (d < best) { best = d; result = h.point; }
        }
        if (result.y < p.y) result.y = p.y; // 停機坪比地面高時，停在停機坪上面
        return result;
    }

    private Transform CreateRideCamera(Camera playerCam)
    {
        GameObject go = new GameObject("EvacRideCamera");
        Camera c = go.AddComponent<Camera>();
        if (playerCam != null)
        {
            c.CopyFrom(playerCam);
            go.transform.SetPositionAndRotation(playerCam.transform.position, playerCam.transform.rotation);
            var src = playerCam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var dst = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (src != null)
            {
                dst.renderPostProcessing = src.renderPostProcessing;
                dst.antialiasing = src.antialiasing;
            }
        }
        c.fieldOfView = 65f;
        c.depth = 100f;
        c.rect = new Rect(0f, 0f, 1f, 1f);
        c.targetTexture = null;
        go.tag = "MainCamera";

        // 關掉其他會畫到主畫面的攝影機和聲音接收器（小地圖那種畫到貼圖上的不管）
        foreach (Camera other in FindObjectsByType<Camera>())
            if (other != c && other.targetTexture == null) other.enabled = false;
        foreach (AudioListener l in FindObjectsByType<AudioListener>()) l.enabled = false;
        go.AddComponent<AudioListener>();
        return go.transform;
    }

    private static void CloseMenus()
    {
        foreach (WeaponUpgradeManager shop in FindObjectsByType<WeaponUpgradeManager>()) shop.ForceClose();
        if (TurretBuildUI.Instance != null) TurretBuildUI.Instance.ForceClose();
    }

    private static void SetBlockers(Transform heli, bool on)
    {
        foreach (Collider c in heli.GetComponentsInChildren<Collider>(true)) c.enabled = on;
    }

    // 降落時玩家如果被壓在直升機底下，把他移到最近的機艙門外面
    private void PushPlayerOut(Transform heli, float size)
    {
        if (player == null) return;
        Vector3 local = heli.InverseTransformPoint(player.position);
        bool under = Mathf.Abs(local.x) < 0.14f && local.z > -0.65f && local.z < 0.35f;
        if (!under) return;
        float side = local.x >= 0f ? 1f : -1f;
        Vector3 spot = heli.TransformPoint(new Vector3(0.3f * side, 0f, 0f));
        spot.y = player.position.y;
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.position = spot;
        if (cc != null) cc.enabled = true;
        Debug.Log("[Evac] 玩家被壓在直升機底下，已移到機艙門外");
    }

    // 兩側機艙門（直升機座標 ±0.1, 0.11, 0），回傳離玩家比較近的那一個
    private Vector3 NearestDoor(Transform heli, float size)
    {
        Vector3 left = heli.TransformPoint(new Vector3(-0.13f, 0.11f, 0f));
        Vector3 right = heli.TransformPoint(new Vector3(0.13f, 0.11f, 0f));
        if (player == null) return right;
        return (player.position - left).sqrMagnitude < (player.position - right).sqrMagnitude ? left : right;
    }

    private Vector3 SafeCameraSpot(Transform heli, Vector3 land, float size)
    {
        Vector3 f = Vector3.ProjectOnPlane(heli.forward, Vector3.up).normalized;
        Vector3 r = Vector3.Cross(Vector3.up, f);
        Vector3 from = land + Vector3.up * size * 0.4f;
        Vector3[] offsets =
        {
            f * 1.6f + r * 2.0f + Vector3.up * 0.9f,
            f * 1.6f - r * 2.0f + Vector3.up * 0.9f,
            f * 2.6f + Vector3.up * 1.1f,
            -f * 2.4f + r * 0.8f + Vector3.up * 1.2f,
            r * 0.6f + f * 0.8f + Vector3.up * 2.6f
        };
        Vector3 best = from + offsets[0] * size;
        float bestFree = -1f;
        foreach (Vector3 o in offsets)
        {
            Vector3 dir = o.normalized;
            float want = o.magnitude * size;
            float free = want;
            foreach (RaycastHit h in Physics.SphereCastAll(from, size * 0.15f, dir, want, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.transform.IsChildOf(heli)) continue;
                if (player != null && h.transform.IsChildOf(player)) continue;
                if (h.distance > 0f) free = Mathf.Min(free, h.distance);
            }
            if (free >= want * 0.98f) return from + dir * want; // 完全沒擋到
            if (free > bestFree) { bestFree = free; best = from + dir * Mathf.Max(size * 0.8f, free - size * 0.2f); }
        }
        return best;
    }

    // ---------------- 教學樣式的提示 ----------------
    private void BuildUI()
    {
        if (uiRoot != null) { uiRoot.SetActive(true); return; }

        // TMP 預設字型沒有中文，跟教學一樣用系統字型的舊版 Text
        Font font = Font.CreateDynamicFontFromOSFont(new[]
        {
            "Microsoft JhengHei UI", "Microsoft JhengHei", "Microsoft YaHei",
            "PingFang TC", "Noto Sans CJK TC", "Noto Sans TC", "Noto Sans CJK SC", "Arial"
        }, 28);

        uiRoot = new GameObject("EvacuationUI", typeof(RectTransform));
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
        pr.sizeDelta = new Vector2(1320f, 310f);

        titleText = CreateText(panel.transform, "Title", font, 48, FontStyle.Bold, new Color(1f, 0.84f, 0.2f), -18f, 60f);
        bodyText = CreateText(panel.transform, "Body", font, 34, FontStyle.Normal, Color.white, -86f, 150f);
        statusText = CreateText(panel.transform, "Status", font, 34, FontStyle.Bold, new Color(0.55f, 0.9f, 1f), -248f, 46f);
    }

    private Text CreateText(Transform parent, string name, Font font, int size, FontStyle style, Color color, float y, float height)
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

    private void SetTexts(string title, string body, string status)
    {
        if (titleText != null) titleText.text = title;
        if (bodyText != null) bodyText.text = body;
        if (statusText != null) statusText.text = status;
    }

    private void PlayStepSound()
    {
        if (GameAudio.Sounds != null) GameAudio.PlayUI(GameAudio.Sounds.tutorialStep);
    }

    // ---------------- 3D 方向箭頭（跟教學一樣）----------------
    private void UpdateArrow(Vector3 target)
    {
        if (arrowObject == null) BuildArrow();
        Transform view = cameraTransform != null ? cameraTransform : player;
        if (view == null) return;

        Vector3 flat = target - player.position; flat.y = 0f;
        bool show = flat.magnitude > worldScale * 3f && HudVisibility.State == HudVisibility.HudState.Normal;
        SetArrowVisible(show);
        if (!show) return;

        Vector3 forward = view.forward; forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = player.forward;
        forward.Normalize();
        float bob = Mathf.Sin(Time.time * 3f) * 0.05f;
        Vector3 pos = view.position + forward * (2.5f * worldScale) + Vector3.down * ((0.55f - bob) * worldScale);
        arrowObject.transform.position = pos;
        arrowObject.transform.localScale = Vector3.one * (0.9f * worldScale);
        Vector3 dir = target - pos; dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f) arrowObject.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

        if (arrowMaterial != null)
        {
            Color c = arrowColor;
            c.a *= Mathf.Lerp(0.7f, 1f, (Mathf.Sin(Time.time * 4f) + 1f) * 0.5f);
            arrowMaterial.color = c;
        }
    }

    private void SetArrowVisible(bool v)
    {
        if (arrowObject != null && arrowObject.activeSelf != v) arrowObject.SetActive(v);
    }

    private void BuildArrow()
    {
        arrowObject = new GameObject("EvacArrow3D");
        arrowObject.AddComponent<MeshFilter>().sharedMesh = CreateArrowMesh();
        arrowRenderer = arrowObject.AddComponent<MeshRenderer>();
        arrowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        arrowRenderer.receiveShadows = false;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            arrowMaterial = new Material(shader) { color = arrowColor, renderQueue = 3100 };
            arrowRenderer.sharedMaterial = arrowMaterial;
        }
        // 不讓小地圖攝影機拍到箭頭
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCam;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnEndCam;
        arrowObject.SetActive(false);
    }

    void OnDestroy()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCam;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnEndCam;
        if (arrowMaterial != null) Destroy(arrowMaterial);
    }

    private void OnBeginCam(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
    {
        if (arrowRenderer != null && cam != null && cam.GetComponent<MinimapCamera>() != null) arrowRenderer.enabled = false;
    }

    private void OnEndCam(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
    {
        if (arrowRenderer != null) arrowRenderer.enabled = true;
    }

    /// <summary>有厚度的平面箭頭，指向 +Z，長度 1（跟教學的箭頭一樣）</summary>
    private static Mesh CreateArrowMesh()
    {
        Vector2[] outline =
        {
            new Vector2(-0.12f, -0.5f), new Vector2(0.12f, -0.5f), new Vector2(0.12f, 0.05f),
            new Vector2(0.32f, 0.05f), new Vector2(0f, 0.5f), new Vector2(-0.32f, 0.05f),
            new Vector2(-0.12f, 0.05f)
        };
        const float half = 0.06f;
        int n = outline.Length;
        var verts = new List<Vector3>();
        var tris = new List<int>();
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
        Mesh mesh = new Mesh { name = "EvacArrow" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
    }

    private static IEnumerator Fade(CanvasGroup g, float from, float to, float time)
    {
        if (g == null) yield break;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            g.alpha = Mathf.Lerp(from, to, t / time);
            yield return null;
        }
        g.alpha = to;
    }
}
