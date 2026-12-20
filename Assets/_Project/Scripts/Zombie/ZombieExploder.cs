using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 自爆殭屍（zombie3）：巡邏、追擊、攻擊基地的流程沿用 ZombieWaypointPatrol，
/// 只把「近戰攻擊」改成「靠近後點燃引信 → 爆炸」，爆炸後自己也會死掉。
/// 傷害沿用父類別的 Damage（爆炸中心打玩家的傷害）與 Base Damage（爆炸打基地的傷害）。
/// 被玩家打死時也會爆炸（Explode On Death），所以最好遠遠就把它打掉。
/// </summary>
public class ZombieExploder : ZombieWaypointPatrol
{
    [Header("Explosion Settings（自爆）")]
    [Tooltip("觸發攻擊後，引信燒多久才爆炸（秒）。這段時間殭屍會閃紅光、身體膨脹")]
    public float fuseTime = 0.8f;
    [Tooltip("爆炸半徑。在半徑內的玩家、基地、其他殭屍都會受傷")]
    public float explosionRadius = 25f;
    [Tooltip("爆炸中心離腳底的高度")]
    public float explosionHeight = 8f;
    [Tooltip("在爆炸半徑邊緣時，傷害剩下中心傷害的幾 %（越靠近中心越痛）")]
    [Range(0f, 1f)]
    public float edgeDamagePercent = 0.4f;
    [Tooltip("勾選：被玩家打死時也會爆炸")]
    public bool explodeOnDeath = true;
    [Tooltip("勾選：爆炸也會炸傷附近的其他殭屍")]
    public bool damageOtherZombies = true;
    [Tooltip("爆炸中心對其他殭屍的傷害")]
    public int zombieDamage = 60;
    [Tooltip("自己引爆時不給錢（只有被玩家打死才給 Money Reward）")]
    public bool noRewardWhenSelfExplode = true;

    [Header("Explosion Effects（全部可選）")]
    [Tooltip("爆炸特效 Prefab。留空會使用程式產生的預設火球與煙霧")]
    public GameObject explosionEffectPrefab;
    public AudioClip explosionSound;
    [Range(0f, 1f)]
    public float explosionVolume = 1f;
    public AudioSource audioSource;
    [Tooltip("點燃引信時播放的音效（例如嘶吼或滴滴聲）")]
    public AudioClip fuseSound;

    [Header("Glow（讓玩家一眼認出自爆殭屍）")]
    [Tooltip("身上常駐一顆紅色小燈")]
    public bool useGlowLight = true;
    public Color glowColor = new Color(1f, 0.25f, 0.1f, 1f);
    public float glowIntensity = 3f;
    public float glowRange = 12f;
    [Tooltip("引信燃燒時身體閃爍的顏色")]
    public Color fuseFlashColor = new Color(1f, 0.1f, 0.05f, 1f);
    [Tooltip("引信燒完時身體膨脹到原本的幾倍")]
    public float fuseSwellScale = 1.2f;

    [Header("Blink（平常身上一閃一閃，越靠近玩家閃越快）")]
    public bool useIdleBlink = true;
    [Tooltip("離玩家很遠時多久閃一次（秒）")]
    public float blinkIntervalFar = 1.2f;
    [Tooltip("貼近玩家時多久閃一次（秒）")]
    public float blinkIntervalNear = 0.2f;
    [Tooltip("每次閃爍亮多久（秒）")]
    public float blinkOnTime = 0.1f;
    [Tooltip("離玩家這麼遠以內，閃爍開始變快")]
    public float blinkSpeedUpDistance = 80f;
    [Tooltip("胸前加一顆會閃的紅色警示燈（像炸彈）")]
    public bool useBombLight = true;
    [Tooltip("警示燈大小（以身高的比例）")]
    public float bombLightSize = 0.08f;
    [Tooltip("每次閃爍播放的滴聲（可選，建議很短的音效）")]
    public AudioClip blinkBeepSound;
    [Range(0f, 1f)]
    public float blinkBeepVolume = 0.5f;

    /// <summary>場上所有還活著的自爆殭屍（畫面提示用）</summary>
    public static readonly List<ZombieExploder> Active = new List<ZombieExploder>();

    /// <summary>是否正在點燃引信（快爆炸了）</summary>
    public bool IsFusing { get; private set; }
    public bool IsAlive => !hasExploded && (selfHealth == null || !selfHealth.isDead);

    private bool hasExploded = false;
    private ZombieHealth selfHealth;
    private Light glowLight;
    private Renderer[] bodyRenderers;
    private MaterialPropertyBlock flashBlock;
    private Transform modelTransform;
    private Vector3 modelBaseScale;
    private bool flashState = false;
    private float blinkTimer = 0f;
    private Renderer bombLightRenderer;
    private static Material bombLightOnMaterial;
    private static Material bombLightOffMaterial;

    void OnEnable()
    {
        if (selfHealth == null) selfHealth = GetComponent<ZombieHealth>();
        if (useGlowLight) EnsureGlowLight();
        if (!Active.Contains(this)) Active.Add(this);
        ExploderWarningUI.Ensure();
    }

    // 被打死時 ZombieHealth 會把這個元件關掉，藉此偵測死亡並引爆
    void OnDisable()
    {
        Active.Remove(this);
        if (hasExploded || !explodeOnDeath) return;
        if (!gameObject.scene.isLoaded) return; // 關閉遊戲／切換場景時不要爆

        if (selfHealth == null) selfHealth = GetComponent<ZombieHealth>();
        // 被直接殺死（例如 Boss 死掉時一起倒下）不爆炸，免得一群一起爆炸炸到玩家
        if (selfHealth != null && selfHealth.isDead && !selfHealth.SuppressDeathEffects)
        {
            Explode();
            HideBody();
            Destroy(gameObject, 0.05f);
        }
    }

    protected override IEnumerator AttackWithDelay()
    {
        yield return FuseThenExplode();
    }

    protected override IEnumerator AttackBaseWithDelay()
    {
        yield return FuseThenExplode();
    }

    protected override void OnApplyLevelScaling(ZombieStatMultiplier mult)
    {
        zombieDamage = Mathf.Max(1, Mathf.RoundToInt(zombieDamage * mult.damageMultiplier));
    }


    private IEnumerator FuseThenExplode()
    {
        SetAttackState(true);
        IsFusing = true;
        if (animator != null) animator.SetTrigger("Attack");
        AudioClip fuse = fuseSound != null ? fuseSound : (GameAudio.Sounds != null ? GameAudio.Sounds.exploderFuse : null);
        if (audioSource != null && fuse != null) audioSource.PlayOneShot(fuse);

        CacheBody();

        // 引信：越接近爆炸閃得越快，身體慢慢膨脹
        float t = 0f;
        while (t < fuseTime)
        {
            // 被打死時元件會被關掉，但協程不會自動停，要自己檢查（死亡時 OnDisable 已經引爆）
            if (!isActiveAndEnabled || hasExploded) yield break;

            float p = fuseTime > 0f ? t / fuseTime : 1f;
            float blinkSpeed = Mathf.Lerp(6f, 30f, p);
            bool flashOn = Mathf.Sin(t * blinkSpeed) > 0f;
            SetFlash(flashOn);

            if (modelTransform != null)
            {
                modelTransform.localScale = modelBaseScale * Mathf.Lerp(1f, fuseSwellScale, p);
            }
            if (glowLight != null)
            {
                glowLight.intensity = glowIntensity * (flashOn ? 4f : 1f);
            }

            t += Time.deltaTime;
            yield return null;
        }

        if (!isActiveAndEnabled || hasExploded) yield break;
        SelfDestruct();
    }

    // 自己引爆：先把自己殺掉（不給錢），再造成爆炸傷害
    private void SelfDestruct()
    {
        hasExploded = true; // 先標記，ZombieHealth 死亡時呼叫的 OnDisable 才不會重複爆炸

        if (selfHealth == null) selfHealth = GetComponent<ZombieHealth>();
        if (selfHealth != null && !selfHealth.isDead)
        {
            if (noRewardWhenSelfExplode) selfHealth.moneyReward = 0;
            selfHealth.TakeDamage(Mathf.Max(1, selfHealth.currentHealth));
        }

        DealExplosion();
        HideBody();
        Destroy(gameObject, 0.05f);
    }

    private void Explode()
    {
        if (hasExploded) return;
        hasExploded = true;
        DealExplosion();
    }

    private void DealExplosion()
    {
        Vector3 center = transform.position + Vector3.up * explosionHeight;

        // ---------- 玩家 ----------
        if (player != null)
        {
            if (playerHealth == null) playerHealth = player.GetComponent<PlayerHealth>();
            if (playerHealth != null && !playerHealth.isDead)
            {
                float dist = Vector3.Distance(center, player.position);
                if (dist <= explosionRadius)
                {
                    playerHealth.TakeDamage(ScaleDamage(damage, dist), transform.position);
                }
            }
        }

        // ---------- 基地 ----------
        if (baseHealth != null && !baseHealth.isDestroyed)
        {
            float dist = Vector3.Distance(center, GetClosestPointOnBase());
            if (dist <= explosionRadius)
            {
                baseHealth.TakeDamage(baseDamage);
            }
        }

        // ---------- 其他殭屍（其他自爆殭屍被炸死也會跟著爆，形成連鎖） ----------
        if (damageOtherZombies && zombieDamage > 0)
        {
            HashSet<ZombieHealth> damaged = new HashSet<ZombieHealth>();
            Collider[] hits = Physics.OverlapSphere(center, explosionRadius, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider c in hits)
            {
                ZombieHealth zh = c.GetComponentInParent<ZombieHealth>();
                if (zh == null || zh.isDead || zh.gameObject == gameObject || !damaged.Add(zh)) continue;

                Vector3 hitPoint = c.ClosestPoint(center);
                float dist = Vector3.Distance(center, hitPoint);
                Vector3 normal = (hitPoint - center).sqrMagnitude > 0.001f ? (hitPoint - center).normalized : Vector3.up;
                zh.TakeDamage(ScaleDamage(zombieDamage, dist), hitPoint, normal);
            }
        }

        SpawnExplosionEffect(center);
    }

    private int ScaleDamage(int fullDamage, float dist)
    {
        float p = explosionRadius > 0f ? Mathf.Clamp01(dist / explosionRadius) : 0f;
        return Mathf.Max(1, Mathf.RoundToInt(fullDamage * Mathf.Lerp(1f, edgeDamagePercent, p)));
    }

    // ---------------------------------------------------------------
    // 外觀

    // 平常的閃爍（引信燃燒時改由 FuseThenExplode 控制）。
    // 注意：父類別已經有 private Update，這裡用 LateUpdate，避免蓋掉父類別的 AI。
    void LateUpdate()
    {
        if (IsFusing || !IsAlive || !useIdleBlink) return;

        CacheBody();
        if (useBombLight) EnsureBombLight();

        // 越靠近玩家閃越快
        float interval = blinkIntervalFar;
        if (player != null && blinkSpeedUpDistance > 0f)
        {
            float dist = Vector3.Distance(transform.position, player.position);
            float closeness = 1f - Mathf.Clamp01(dist / blinkSpeedUpDistance);
            interval = Mathf.Lerp(blinkIntervalFar, blinkIntervalNear, closeness);
        }

        blinkTimer += Time.deltaTime;
        if (blinkTimer >= interval)
        {
            blinkTimer = 0f;
            AudioClip beep = blinkBeepSound != null ? blinkBeepSound : (GameAudio.Sounds != null ? GameAudio.Sounds.exploderBeep : null);
            if (beep != null && audioSource != null) audioSource.PlayOneShot(beep, blinkBeepVolume);
        }

        bool on = blinkTimer < Mathf.Min(blinkOnTime, interval * 0.5f);
        SetFlash(on);
        if (glowLight != null) glowLight.intensity = glowIntensity * (on ? 3f : 0.6f);
    }

    // 胸前的紅色警示燈：掛在胸口骨頭上，跟著動畫移動
    private void EnsureBombLight()
    {
        if (bombLightRenderer != null) return;

        Transform chest = null;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name.EndsWith("Spine2")) { chest = t; break; }
            if (chest == null && t.name.EndsWith("Spine1")) chest = t;
        }

        float bodyHeight = explosionHeight * 2f;
        GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bulb.name = "BombLight";
        Destroy(bulb.GetComponent<Collider>()); // 不要擋子彈
        bulb.layer = gameObject.layer;

        if (chest != null)
        {
            bulb.transform.SetParent(chest, false);
            bulb.transform.position = chest.position + transform.forward * bodyHeight * 0.1f; // 胸口前面一點
        }
        else
        {
            bulb.transform.SetParent(transform, false);
            bulb.transform.position = transform.position + Vector3.up * explosionHeight * 1.2f + transform.forward * bodyHeight * 0.1f;
        }
        Vector3 parentScale = bulb.transform.parent.lossyScale;
        float worldSize = bodyHeight * bombLightSize;
        bulb.transform.localScale = new Vector3(worldSize / parentScale.x, worldSize / parentScale.y, worldSize / parentScale.z);

        bombLightRenderer = bulb.GetComponent<Renderer>();
        bombLightRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        bombLightRenderer.receiveShadows = false;
        EnsureBombLightMaterials();
        bombLightRenderer.sharedMaterial = bombLightOffMaterial;
    }

    private static void EnsureBombLightMaterials()
    {
        if (bombLightOnMaterial != null) return;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        bombLightOnMaterial = new Material(shader);
        SetMaterialColor(bombLightOnMaterial, new Color(1f, 0.15f, 0.1f, 1f));
        bombLightOffMaterial = new Material(shader);
        SetMaterialColor(bombLightOffMaterial, new Color(0.25f, 0.02f, 0.02f, 1f));
    }

    private static void SetMaterialColor(Material m, Color c)
    {
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
    }

    private void EnsureGlowLight()
    {
        if (glowLight != null) return;

        GameObject lightObj = new GameObject("ExploderGlow");
        lightObj.transform.SetParent(transform, false);
        lightObj.transform.localPosition = Vector3.up * explosionHeight;
        glowLight = lightObj.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = glowColor;
        glowLight.intensity = glowIntensity;
        glowLight.range = glowRange;
        glowLight.shadows = LightShadows.None;
    }

    private void CacheBody()
    {
        if (bodyRenderers != null) return;

        bodyRenderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        flashBlock = new MaterialPropertyBlock();
        if (animator != null)
        {
            modelTransform = animator.transform;
            modelBaseScale = modelTransform.localScale;
        }
    }

    private void SetFlash(bool on)
    {
        if (bombLightRenderer != null)
        {
            bombLightRenderer.sharedMaterial = on ? bombLightOnMaterial : bombLightOffMaterial;
        }

        if (bodyRenderers == null || on == flashState) return;
        flashState = on;

        foreach (Renderer r in bodyRenderers)
        {
            if (r == null) continue;
            if (on)
            {
                r.GetPropertyBlock(flashBlock);
                flashBlock.SetColor("_BaseColor", fuseFlashColor); // URP Lit
                flashBlock.SetColor("_Color", fuseFlashColor);     // Built-in Standard
                flashBlock.SetColor("_EmissionColor", fuseFlashColor * 2f);
                r.SetPropertyBlock(flashBlock);
            }
            else
            {
                r.SetPropertyBlock(null);
            }
        }
    }

    private void HideBody()
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = false;
        }
        if (glowLight != null) glowLight.enabled = false;
    }

    private void SpawnExplosionEffect(Vector3 center)
    {
        if (explosionSound != null)
        {
            // 用獨立的物件播放，殭屍被刪掉聲音也不會斷
            GameObject soundObj = new GameObject("ExplosionSound");
            soundObj.transform.position = center;
            AudioSource src = soundObj.AddComponent<AudioSource>();
            src.clip = explosionSound;
            src.volume = explosionVolume;
            src.spatialBlend = 1f;
            src.minDistance = 20f;
            src.maxDistance = 400f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.Play();
            Destroy(soundObj, explosionSound.length + 0.2f);
        }

        if (explosionEffectPrefab != null)
        {
            GameObject fx = Instantiate(explosionEffectPrefab, center, Quaternion.identity);
            Destroy(fx, 5f);
            return;
        }

        DefaultExplosionEffect.Spawn(center, explosionRadius);
    }
}

/// <summary>
/// 沒有指定爆炸特效 Prefab 時，用程式產生的預設爆炸：火球 + 火花 + 煙 + 閃光。
/// </summary>
public static class DefaultExplosionEffect
{
    private static Material particleMaterial;

    /// <param name="withLight">要不要加閃光燈。很大的爆炸（例如基地被破壞）建議關掉，不然整片場景會被打亮</param>
    public static void Spawn(Vector3 center, float radius, bool withLight = true)
    {
        GameObject root = new GameObject("ExplosionFX");
        root.transform.position = center;

        float s = Mathf.Max(1f, radius / 10f); // 依爆炸半徑縮放

        // 火球
        CreateBurst(root.transform, "Fire", 40,
            new Vector2(0.3f, 0.6f), new Vector2(2f, 8f) * s, new Vector2(3f, 7f) * s,
            new Color(1f, 0.85f, 0.3f, 1f), new Color(1f, 0.35f, 0.05f, 1f), 0f, 0.5f * s);

        // 火花
        CreateBurst(root.transform, "Sparks", 30,
            new Vector2(0.4f, 0.9f), new Vector2(10f, 25f) * s, new Vector2(0.3f, 0.7f) * s,
            new Color(1f, 0.9f, 0.5f, 1f), new Color(1f, 0.5f, 0.1f, 1f), 2f, 0.3f * s);

        // 煙
        ParticleSystem smoke = CreateBurst(root.transform, "Smoke", 25,
            new Vector2(1.2f, 2.2f), new Vector2(1f, 4f) * s, new Vector2(5f, 10f) * s,
            new Color(0.25f, 0.25f, 0.25f, 0.7f), new Color(0.1f, 0.1f, 0.1f, 0.5f), -0.1f, 1f * s);
        var smokeMain = smoke.main;
        smokeMain.startDelay = 0.1f;

        // 閃光
        if (withLight)
        {
            Light flash = root.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.6f, 0.25f, 1f);
            flash.range = radius * 2f;
            flash.intensity = 20f;
            flash.shadows = LightShadows.None;
            root.AddComponent<ExplosionLightFader>().duration = 0.35f;
        }

        Object.Destroy(root, 4f);
    }

    private static ParticleSystem CreateBurst(Transform parent, string name, int count,
        Vector2 lifetime, Vector2 speed, Vector2 size, Color colorA, Color colorB, float gravity, float shapeRadius)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = shapeRadius;

        // 慢慢變透明
        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.3f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);

        // 稍微變大
        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.4f));

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.material = GetMaterial();
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Play();
        return ps;
    }

    private static Material GetMaterial()
    {
        if (particleMaterial != null) return particleMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;

        particleMaterial = new Material(shader);
        Texture2D tex = CreateSoftCircle(64);
        particleMaterial.mainTexture = tex;
        if (particleMaterial.HasProperty("_BaseMap")) particleMaterial.SetTexture("_BaseMap", tex);

        // URP 粒子預設不透明，改成透明混合，圓形邊緣才會柔和
        if (particleMaterial.HasProperty("_Surface"))
        {
            particleMaterial.SetFloat("_Surface", 1f);
            particleMaterial.SetFloat("_Blend", 0f);
            particleMaterial.SetOverrideTag("RenderType", "Transparent");
            particleMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            particleMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            particleMaterial.SetInt("_ZWrite", 0);
            particleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            particleMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        return particleMaterial;
    }

    private static Texture2D CreateSoftCircle(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                float a = Mathf.Clamp01(1f - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }
        tex.Apply();
        return tex;
    }
}
