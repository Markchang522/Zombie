using UnityEngine;

/// <summary>
/// 槍械特效：槍口火光、閃光、煙、彈道線，以及命中地面／殭屍的特效。
/// 掛在每把槍上，用選單 Tools > 加上槍械特效與音效 產生。
/// </summary>
[RequireComponent(typeof(ShootingController))]
public class WeaponEffects : MonoBehaviour
{
    [Header("Muzzle Flash（槍口火光）")]
    [Tooltip("槍口位置")]
    public Transform muzzle;
    public Color flashColor = new Color(1f, 0.75f, 0.3f, 1f);
    [Tooltip("火光大小")]
    public float flashSize = 2f;
    [Tooltip("閃光照亮周圍的強度，0 = 關閉")]
    public float lightIntensity = 150f;

    [Header("Tracer（彈道線）")]
    public bool showTracer = true;
    public float tracerWidth = 0.15f;

    [Header("Hit（命中特效）")]
    [Tooltip("命中特效的大小倍率")]
    public float hitSize = 1f;

    private const float FlashTime = 0.05f;

    private static Texture2D softTexture;
    private static Material particleMaterial;

    private ShootingController gun;
    private SniperScope scope;
    private ParticleSystem flash;
    private ParticleSystem smoke;
    private ParticleSystem hitParticles;
    private Light flashLight;
    private LineRenderer tracer;
    private float flashEndTime;

    void Awake()
    {
        gun = GetComponent<ShootingController>();
        scope = GetComponent<SniperScope>();
        if (muzzle == null) muzzle = transform;

        flash = CreateParticles("MuzzleFlash", muzzle, ParticleSystemSimulationSpace.Local, 0f);
        smoke = CreateParticles("MuzzleSmoke", muzzle, ParticleSystemSimulationSpace.World, 0f);
        hitParticles = CreateParticles("HitParticles", transform, ParticleSystemSimulationSpace.World, 3f);

        GameObject lightObject = CreateChild("MuzzleLight", muzzle);
        flashLight = lightObject.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = flashColor;
        flashLight.intensity = lightIntensity;
        flashLight.range = 40f;
        flashLight.shadows = LightShadows.None;
        flashLight.enabled = false;

        GameObject tracerObject = CreateChild("Tracer", transform);
        tracer = tracerObject.AddComponent<LineRenderer>();
        tracer.useWorldSpace = true;
        tracer.positionCount = 2;
        tracer.startWidth = tracerWidth * 0.4f;
        tracer.endWidth = tracerWidth;
        tracer.material = GetMaterial();
        tracer.startColor = new Color(flashColor.r, flashColor.g, flashColor.b, 0.2f);
        tracer.endColor = new Color(flashColor.r, flashColor.g, flashColor.b, 0.8f);
        tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tracer.receiveShadows = false;
        tracer.enabled = false;
    }

    void OnEnable()
    {
        gun.Fired += OnFired;
    }

    void OnDisable()
    {
        gun.Fired -= OnFired;
        HideFlash();
    }

    void Update()
    {
        if (flashLight.enabled && Time.time >= flashEndTime) HideFlash();
    }

    private void HideFlash()
    {
        if (flashLight != null) flashLight.enabled = false;
        if (tracer != null) tracer.enabled = false;
    }

    private void OnFired(bool didHit, RaycastHit hit, Vector3 endPoint)
    {
        // 開鏡時槍是隱藏的，不顯示槍口火光，才不會擋住視線
        bool scoped = scope != null && scope.IsScoped;
        if (!scoped) PlayMuzzle(endPoint);

        if (!didHit) return;

        if (hit.collider.GetComponentInParent<ZombieHealth>() != null)
        {
            PlayBlood(hit.point, hit.normal);
        }
        else
        {
            PlayDust(hit.point, hit.normal);
        }
    }

    private void PlayMuzzle(Vector3 endPoint)
    {
        for (int i = 0; i < 3; i++)
        {
            flash.Emit(new ParticleSystem.EmitParams
            {
                position = Vector3.zero,
                velocity = Vector3.zero,
                startSize = flashSize * Random.Range(0.6f, 1.2f),
                startLifetime = Random.Range(0.03f, FlashTime),
                rotation = Random.Range(0f, 360f),
                startColor = Color.Lerp(flashColor, Color.white, i * 0.4f)
            }, 1);
        }

        smoke.Emit(new ParticleSystem.EmitParams
        {
            position = muzzle.position,
            velocity = Vector3.up * Random.Range(1f, 3f),
            startSize = flashSize * Random.Range(0.5f, 0.9f),
            startLifetime = Random.Range(0.3f, 0.6f),
            rotation = Random.Range(0f, 360f),
            startColor = new Color(0.6f, 0.6f, 0.6f, 0.12f)
        }, 1);

        flashEndTime = Time.time + FlashTime;
        flashLight.enabled = true;

        if (showTracer)
        {
            tracer.SetPosition(0, muzzle.position);
            tracer.SetPosition(1, endPoint);
            tracer.enabled = true;
        }
    }

    // 打到地面或建築：火花 + 一團灰塵
    private void PlayDust(Vector3 point, Vector3 normal)
    {
        for (int i = 0; i < 8; i++)
        {
            EmitHit(point, normal, 12f, 0.3f, 0.3f, new Color(1f, 0.7f, 0.25f, 1f));
        }
        for (int i = 0; i < 3; i++)
        {
            EmitHit(point, normal, 4f, 2f, 0.4f, new Color(0.45f, 0.38f, 0.3f, 0.5f));
        }
    }

    private void PlayBlood(Vector3 point, Vector3 normal)
    {
        for (int i = 0; i < 12; i++)
        {
            EmitHit(point, normal, 10f, 0.8f, 0.45f, new Color(Random.Range(0.4f, 0.8f), 0f, 0f, 0.9f));
        }
    }

    private void EmitHit(Vector3 point, Vector3 normal, float speed, float size, float lifetime, Color color)
    {
        hitParticles.Emit(new ParticleSystem.EmitParams
        {
            position = point + normal * 0.1f,
            velocity = (normal + Random.insideUnitSphere * 0.8f) * speed * Random.Range(0.4f, 1f) * hitSize,
            startSize = size * Random.Range(0.6f, 1.2f) * hitSize,
            startLifetime = lifetime * Random.Range(0.6f, 1.2f),
            rotation = Random.Range(0f, 360f),
            startColor = color
        }, 1);
    }

    private GameObject CreateChild(string childName, Transform parent)
    {
        GameObject go = new GameObject(childName);
        go.layer = gameObject.layer;
        go.transform.SetParent(parent, false);
        return go;
    }

    private ParticleSystem CreateParticles(string childName, Transform parent, ParticleSystemSimulationSpace space, float gravity)
    {
        ParticleSystem ps = CreateChild(childName, parent).AddComponent<ParticleSystem>();

        var main = ps.main;
        main.simulationSpace = space;
        main.scalingMode = ParticleSystemScalingMode.Local; // 大小不受槍模型縮放影響
        main.gravityModifier = gravity;
        main.maxParticles = 300;

        var emission = ps.emission;
        emission.enabled = false; // 只由程式控制噴發

        var shape = ps.shape;
        shape.enabled = false;

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.material = GetMaterial();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    private static Material GetMaterial()
    {
        if (particleMaterial != null) return particleMaterial;

        particleMaterial = new Material(Shader.Find("Sprites/Default"));
        particleMaterial.mainTexture = GetSoftTexture();
        return particleMaterial;
    }

    // 程式產生一張邊緣柔和的圓點，不需要額外的圖片檔
    private static Texture2D GetSoftTexture()
    {
        if (softTexture != null) return softTexture;

        const int size = 64;
        softTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        softTexture.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                softTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        softTexture.Apply();
        return softTexture;
    }
}
