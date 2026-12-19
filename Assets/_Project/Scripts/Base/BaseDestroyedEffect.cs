using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 基地被破壞的演出：基地各處連環爆炸 → 最後一次大爆炸，同時鏡頭晃動、畫面漸漸變灰（跟玩家死亡一樣的色調）。
/// 由 GameOverManager 在基地血量歸零時加上並呼叫 Play()，用不受 timeScale 影響的時間跑，
/// 所以最後遊戲暫停（timeScale = 0）時灰色畫面還是會留著。
/// </summary>
public class BaseDestroyedEffect : MonoBehaviour
{
    [Header("Explosions（爆炸）")]
    [Tooltip("大爆炸前的連環小爆炸次數")]
    public int chainExplosions = 5;
    [Tooltip("連環爆炸持續幾秒（真實時間）")]
    public float chainDuration = 2f;
    [Tooltip("小爆炸半徑佔基地大小的比例")]
    public float smallBlastScale = 0.3f;
    [Tooltip("最後大爆炸半徑佔基地大小的比例")]
    public float finalBlastScale = 0.7f;

    [Header("Camera Shake（鏡頭晃動）")]
    [Tooltip("晃動幅度（以玩家身高為單位）")]
    public float shakeAmplitude = 0.25f;
    [Tooltip("晃動時鏡頭左右傾斜的最大角度")]
    public float shakeRoll = 4f;
    [Tooltip("晃動頻率")]
    public float shakeFrequency = 25f;
    [Tooltip("晃動每秒衰減多少（1 = 1 秒內從最大降到 0）")]
    public float shakeDecay = 0.6f;

    [Header("Gray Look（灰色畫面：色調跟玩家死亡一樣，但比較亮，俯視時才看得清楚）")]
    [Range(-100f, 0f)] public float saturation = -85f;
    public Color colorFilter = new Color(1f, 0.85f, 0.85f, 1f);
    public float exposure = 0.3f;
    public Color vignetteColor = new Color(0.35f, 0f, 0f, 1f);
    [Range(0f, 1f)] public float vignetteIntensity = 0.2f;
    [Tooltip("對比（正值會讓暗部更黑）")]
    [Range(-50f, 50f)] public float contrast = 0f;
    [Tooltip("畫面變灰要花幾秒")]
    public float grayFadeTime = 1.5f;

    [Header("Top-Down View（由上往下看）")]
    [Tooltip("勾選：爆炸時鏡頭從玩家視角飛到基地正上方往下看")]
    public bool topDownView = true;
    [Tooltip("鏡頭飛過去要花幾秒（真實時間）")]
    public float cameraMoveTime = 2.5f;
    [Tooltip("俯角（90 = 正上方垂直往下，小一點會帶一點透視感）")]
    [Range(45f, 90f)] public float topDownPitch = 80f;
    [Tooltip("畫面要框住基地大小的幾倍（越大鏡頭越高、看得越廣）")]
    public float viewMargin = 1.2f;

    private Camera targetCamera;
    private Camera sourceCamera;
    private Transform cameraRig;
    private Transform shakeTarget;
    private float trauma;
    private float shakeTime;
    private Vector3 lastPosOffset;
    private Quaternion lastRotOffset = Quaternion.identity;
    private float worldScale = 1f;
    private Volume grayVolume;
    private float grayTimer;

    /// <summary>總演出長度（連環爆炸 + 大爆炸後讓鏡頭晃完的時間）</summary>
    public float Duration => FinalBlastDelay + 1.5f;

    /// <summary>大爆炸在演出開始後幾秒發生：連環爆炸結束、而且鏡頭已經飛到俯視位置</summary>
    private float FinalBlastDelay => Mathf.Max(chainDuration, topDownView ? cameraMoveTime : 0f);

    /// <summary>從玩家死亡畫面（FreeSpectatorCamera）複製灰階和色調；亮度、暗角不複製（死亡畫面刻意壓暗，俯視會看不清楚）</summary>
    public void CopyLookFrom(FreeSpectatorCamera spectator)
    {
        if (spectator == null) return;
        saturation = spectator.deathSaturation;
        colorFilter = spectator.deathColorFilter;
        vignetteColor = spectator.deathVignetteColor;
    }

    public void Play(Transform baseTransform, Camera cam, float playerScale)
    {
        worldScale = Mathf.Max(0.01f, playerScale);

        if (topDownView && cam != null && baseTransform != null)
        {
            targetCamera = CreateTopDownCamera(cam);
            StartCoroutine(MoveToTopDown(GetBounds(baseTransform)));
        }
        else
        {
            targetCamera = cam;
        }

        shakeTarget = targetCamera != null ? targetCamera.transform : null;
        CreateGrayVolume();
        if (baseTransform != null) StartCoroutine(ExplosionSequence(baseTransform));
    }

    // 另開一台攝影機（複製玩家攝影機的設定），掛在一個 rig 底下：
    // rig 負責飛到基地上方，攝影機本身只做晃動，兩者互不干擾
    Camera CreateTopDownCamera(Camera source)
    {
        sourceCamera = source;

        cameraRig = new GameObject("BaseDestroyedCameraRig").transform;
        cameraRig.SetPositionAndRotation(source.transform.position, source.transform.rotation);

        GameObject camObj = new GameObject("BaseDestroyedCamera");
        camObj.transform.SetParent(cameraRig, false);
        Camera cam = camObj.AddComponent<Camera>();
        cam.CopyFrom(source);
        cam.targetTexture = null;
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;

        UniversalAdditionalCameraData srcData = source.GetComponent<UniversalAdditionalCameraData>();
        if (srcData != null)
        {
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = srcData.renderPostProcessing;
            data.antialiasing = srcData.antialiasing;
            data.renderShadows = srcData.renderShadows;
            data.volumeLayerMask = srcData.volumeLayerMask;
        }

        source.enabled = false; // 聲音還是從原本的位置聽（AudioListener 不動）
        return cam;
    }

    IEnumerator MoveToTopDown(Bounds b)
    {
        // 依視野算出要多高，才能把基地（乘上邊界倍率）整個框進畫面
        float size = Mathf.Max(b.size.x, b.size.z, 1f) * viewMargin;
        float halfFov = targetCamera.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float aspect = Mathf.Max(0.1f, targetCamera.aspect);
        float halfFit = Mathf.Min(Mathf.Tan(halfFov), Mathf.Tan(halfFov) * aspect);
        float distance = size * 0.5f / Mathf.Max(0.01f, halfFit);

        // 保留玩家原本面對的水平方向，畫面的「上」就是玩家原本看的方向
        Vector3 flatForward = cameraRig.forward; flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
        flatForward.Normalize();

        Quaternion toRot = Quaternion.LookRotation(flatForward, Vector3.up) * Quaternion.Euler(topDownPitch, 0f, 0f);
        Vector3 toPos = b.center - (toRot * Vector3.forward) * distance;
        targetCamera.farClipPlane = Mathf.Max(targetCamera.farClipPlane, distance * 3f);

        Vector3 fromPos = cameraRig.position;
        Quaternion fromRot = cameraRig.rotation;
        float t = 0f;
        while (t < 1f)
        {
            t = cameraMoveTime > 0f ? Mathf.Min(1f, t + Time.unscaledDeltaTime / cameraMoveTime) : 1f;
            float e = Mathf.SmoothStep(0f, 1f, t);
            cameraRig.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, e), Quaternion.Slerp(fromRot, toRot, e));
            yield return null;
        }
    }

    IEnumerator ExplosionSequence(Transform baseTransform)
    {
        Bounds b = GetBounds(baseTransform);
        float size = Mathf.Max(b.size.x, b.size.z, 1f);
        float startTime = Time.unscaledTime;

        for (int i = 0; i < chainExplosions; i++)
        {
            // 在基地範圍內、偏上半部隨機挑位置
            Vector3 p = new Vector3(
                Random.Range(b.min.x, b.max.x),
                Mathf.Lerp(b.center.y, b.max.y, Random.value),
                Random.Range(b.min.z, b.max.z));
            DefaultExplosionEffect.Spawn(p, size * smallBlastScale, false);
            if (GameAudio.Sounds != null) GameAudio.PlayUI(GameAudio.Sounds.baseChainExplosion, 0.7f);
            AddTrauma(0.45f);

            float wait = chainExplosions > 1 ? chainDuration / chainExplosions * Random.Range(0.6f, 1.4f) : 0f;
            yield return new WaitForSecondsRealtime(wait);
        }

        // 等鏡頭飛到俯視位置，大爆炸才發生，玩家才看得到整個基地炸開
        while (Time.unscaledTime - startTime < FinalBlastDelay) yield return null;

        // 最後的大爆炸：中心一顆加周圍幾顆，鏡頭晃到最大
        DefaultExplosionEffect.Spawn(b.center + Vector3.up * b.extents.y * 0.5f, size * finalBlastScale, false);
        for (int i = 0; i < 3; i++)
        {
            Vector2 r = Random.insideUnitCircle * size * 0.35f;
            DefaultExplosionEffect.Spawn(b.center + new Vector3(r.x, 0f, r.y), size * smallBlastScale * 1.3f, false);
        }
        AddTrauma(1f);
        if (GameAudio.Sounds != null) GameAudio.PlayUI(GameAudio.Sounds.baseExplosion);
    }

    void AddTrauma(float amount)
    {
        trauma = Mathf.Clamp01(trauma + amount);
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;

        // 灰色畫面慢慢淡入
        if (grayVolume != null)
        {
            grayTimer += dt;
            grayVolume.weight = grayFadeTime > 0f ? Mathf.Clamp01(grayTimer / grayFadeTime) : 1f;
        }

        if (shakeTarget == null) return;

        // 先把上一幀加上去的晃動拿掉，才不會累積
        shakeTarget.localPosition -= lastPosOffset;
        shakeTarget.localRotation *= Quaternion.Inverse(lastRotOffset);
        lastPosOffset = Vector3.zero;
        lastRotOffset = Quaternion.identity;

        if (trauma <= 0f) return;
        trauma = Mathf.Max(0f, trauma - shakeDecay * dt);
        shakeTime += dt * shakeFrequency;

        float strength = trauma * trauma; // 平方：大爆炸很晃，小晃動很快就停
        float amp = shakeAmplitude * worldScale * strength;
        // localPosition 的單位受父物件縮放影響，換算回世界單位
        Vector3 parentScale = shakeTarget.parent != null ? shakeTarget.parent.lossyScale : Vector3.one;
        float scaleFix = Mathf.Max(0.0001f, parentScale.y);

        lastPosOffset = new Vector3(
            (Mathf.PerlinNoise(shakeTime, 0.1f) - 0.5f) * 2f,
            (Mathf.PerlinNoise(0.2f, shakeTime) - 0.5f) * 2f,
            0f) * (amp / scaleFix);
        lastRotOffset = Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(shakeTime, 0.7f) - 0.5f) * 2f * shakeRoll * strength);

        shakeTarget.localPosition += lastPosOffset;
        shakeTarget.localRotation *= lastRotOffset;
    }

    void OnDestroy()
    {
        if (shakeTarget != null)
        {
            shakeTarget.localPosition -= lastPosOffset;
            shakeTarget.localRotation *= Quaternion.Inverse(lastRotOffset);
        }
        if (grayVolume != null) Destroy(grayVolume.gameObject);
        if (cameraRig != null) Destroy(cameraRig.gameObject);
        if (sourceCamera != null) sourceCamera.enabled = true;
    }

    // 跟 FreeSpectatorCamera 的死亡畫面同一種做法：全域 Volume（飽和度、色調、暗角）
    void CreateGrayVolume()
    {
        GameObject volumeObj = new GameObject("BaseDestroyedGrayVolume");
        volumeObj.layer = targetCamera != null ? targetCamera.gameObject.layer : 0;

        grayVolume = volumeObj.AddComponent<Volume>();
        grayVolume.isGlobal = true;
        grayVolume.priority = 100f;
        grayVolume.weight = 0f;

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        ColorAdjustments color = profile.Add<ColorAdjustments>(true);
        color.saturation.Override(saturation);
        color.colorFilter.Override(colorFilter);
        color.postExposure.Override(exposure);
        color.contrast.Override(contrast);

        Vignette vignette = profile.Add<Vignette>(true);
        vignette.color.Override(vignetteColor);
        vignette.intensity.Override(vignetteIntensity);
        vignette.smoothness.Override(0.6f);

        grayVolume.sharedProfile = profile;

        // 攝影機要開後製，而且要看得到這個 Volume 的圖層
        if (targetCamera != null)
        {
            UniversalAdditionalCameraData data = targetCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.volumeLayerMask |= 1 << volumeObj.layer;
        }
    }

    static Bounds GetBounds(Transform root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            Collider col = root.GetComponentInChildren<Collider>();
            return col != null ? col.bounds : new Bounds(root.position, Vector3.one * 10f);
        }
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }
}
