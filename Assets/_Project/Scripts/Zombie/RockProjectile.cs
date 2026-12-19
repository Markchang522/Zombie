using UnityEngine;

/// <summary>
/// 遠程殭屍丟出的石頭：沿拋物線飛向丟出當下的目標位置（不會追蹤，玩家移動就能閃開）。
/// 飛行中撞到玩家扣玩家血；撞到牆、地面就碎掉；丟向基地的石頭落地（或撞到東西）時扣基地血。
/// 外觀、碎石特效都是程式產生的，不需要 Prefab。
/// </summary>
public class RockProjectile : MonoBehaviour
{
    private Vector3 start;
    private Vector3 target;
    private float arcHeight;
    private float flightTime;
    private float elapsed;
    private float radius;
    private int playerDamage;
    private int baseDamage;
    private BaseHealth baseTarget;
    private Transform thrower;
    private LayerMask hitMask;
    private Vector3 spinAxis;
    private float spinSpeed;
    private Vector3 lastPosition;
    private bool finished;

    private static Material rockMaterial;
    private static Material dustMaterial;

    /// <summary>
    /// 丟出一顆石頭。baseTarget 不為 null 時代表丟向基地：落地或撞到東西都會扣基地血。
    /// </summary>
    public static RockProjectile Throw(Vector3 from, Vector3 to, float speed, float arcRatio, float rockRadius,
                                       int damageToPlayer, int damageToBase, BaseHealth baseTarget,
                                       Transform thrower, LayerMask mask)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "ZombieRock";
        Object.Destroy(go.GetComponent<Collider>()); // 碰撞自己用射線判斷，不用物理

        // 稍微壓扁、拉長，看起來比較像石頭不像球
        go.transform.localScale = new Vector3(
            rockRadius * 2f * Random.Range(0.8f, 1.15f),
            rockRadius * 2f * Random.Range(0.65f, 0.9f),
            rockRadius * 2f * Random.Range(0.85f, 1.2f));
        go.transform.rotation = Random.rotation;

        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = GetRockMaterial();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        RockProjectile rock = go.AddComponent<RockProjectile>();
        float distance = Vector3.Distance(from, to);
        rock.start = from;
        rock.target = to;
        rock.flightTime = Mathf.Max(0.25f, distance / Mathf.Max(1f, speed));
        rock.arcHeight = distance * arcRatio;
        rock.radius = rockRadius;
        rock.playerDamage = damageToPlayer;
        rock.baseDamage = damageToBase;
        rock.baseTarget = baseTarget;
        rock.thrower = thrower;
        rock.hitMask = mask;
        rock.spinAxis = Random.onUnitSphere;
        rock.spinSpeed = Random.Range(360f, 720f);
        rock.lastPosition = from;
        go.transform.position = from;

        Object.Destroy(go, rock.flightTime + 5f); // 保險：怎樣都會被清掉
        return rock;
    }

    void Update()
    {
        if (finished) return;

        elapsed += Time.deltaTime;
        float u = Mathf.Clamp01(elapsed / flightTime);

        // 拋物線：直線前進 + 中間最高 arcHeight
        Vector3 pos = Vector3.Lerp(start, target, u) + Vector3.up * (4f * arcHeight * u * (1f - u));
        transform.position = pos;
        transform.Rotate(spinAxis, spinSpeed * Time.deltaTime, Space.World);

        // 這一幀走過的路徑上有沒有撞到東西
        Vector3 step = pos - lastPosition;
        if (step.sqrMagnitude > 0.000001f && CheckHit(lastPosition, step, out RaycastHit hit))
        {
            HandleHit(hit.collider, hit.point);
            return;
        }
        lastPosition = pos;

        if (u >= 1f)
        {
            // 落地：附近有玩家也算打中（射線可能剛好擦過）
            PlayerHealth nearby = FindPlayerNear(pos, radius * 2.5f);
            if (nearby != null) DamagePlayer(nearby);
            if (baseTarget != null && !baseTarget.isDestroyed) baseTarget.TakeDamage(baseDamage);
            Shatter(pos);
        }
    }

    bool CheckHit(Vector3 from, Vector3 step, out RaycastHit result)
    {
        RaycastHit[] hits = Physics.SphereCastAll(from, radius, step.normalized, step.magnitude, hitMask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        result = default;
        bool found = false;
        foreach (RaycastHit h in hits)
        {
            if (h.collider == null) continue;
            if (thrower != null && h.collider.transform.IsChildOf(thrower)) continue;
            if (h.collider.GetComponentInParent<ZombieHealth>() != null) continue; // 不會砸到同伴
            // SphereCast 一開始就重疊時 distance = 0、point = 0，用目前位置代替
            float d = h.distance;
            if (d < best) { best = d; result = h; found = true; if (d <= 0f) result.point = from; }
        }
        return found;
    }

    void HandleHit(Collider col, Vector3 point)
    {
        PlayerHealth p = col.GetComponentInParent<PlayerHealth>();
        if (p != null) DamagePlayer(p);

        // 丟向基地的石頭撞到任何東西都算打中基地（基地圍牆常常很薄或在地形裡）
        if (baseTarget != null && !baseTarget.isDestroyed) baseTarget.TakeDamage(baseDamage);

        Shatter(point);
    }

    void DamagePlayer(PlayerHealth p)
    {
        if (p == null || p.isDead || playerDamage <= 0) return;
        p.TakeDamage(playerDamage, thrower != null ? thrower.position : start);
        playerDamage = 0; // 一顆石頭只打一次
    }

    PlayerHealth FindPlayerNear(Vector3 pos, float range)
    {
        foreach (Collider c in Physics.OverlapSphere(pos, range, hitMask, QueryTriggerInteraction.Ignore))
        {
            PlayerHealth p = c.GetComponentInParent<PlayerHealth>();
            if (p != null) return p;
        }
        return null;
    }

    // 碎掉：一團灰塵 + 噴出的小碎石
    void Shatter(Vector3 point)
    {
        finished = true;
        SpawnImpactEffect(point, radius);
        if (GameAudio.Sounds != null) GameAudio.PlayAt(GameAudio.Sounds.rockImpact, point);
        Destroy(gameObject);
    }

    static void SpawnImpactEffect(Vector3 point, float rockRadius)
    {
        GameObject root = new GameObject("RockImpact");
        root.transform.position = point;

        // 灰塵
        ParticleSystem dust = CreateBurst(root.transform, "Dust", 12, GetDustMaterial(),
            new Vector2(0.6f, 1.1f), new Vector2(rockRadius * 1f, rockRadius * 3f), new Vector2(rockRadius * 2f, rockRadius * 4f),
            new Color(0.55f, 0.5f, 0.42f, 0.7f), 0f);
        var dustSize = dust.sizeOverLifetime;
        dustSize.enabled = true;
        dustSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));

        // 碎石（用石頭的材質，受重力落下）
        CreateBurst(root.transform, "Chips", 10, GetRockMaterial(),
            new Vector2(0.5f, 0.9f), new Vector2(rockRadius * 4f, rockRadius * 9f), new Vector2(rockRadius * 0.25f, rockRadius * 0.5f),
            new Color(0.45f, 0.4f, 0.35f, 1f), 3f, true);

        Object.Destroy(root, 2.5f);
    }

    static ParticleSystem CreateBurst(Transform parent, string name, int count, Material mat,
                                      Vector2 lifetime, Vector2 speed, Vector2 size, Color color, float gravity, bool meshChips = false)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.3f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.1f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // 半球朝上，往上噴

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = g;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = mat;
        if (meshChips)
        {
            // 碎石用小方塊網格，有立體感
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            psr.mesh = cube.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(cube);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        }

        ps.Play();
        return ps;
    }

    static Material GetRockMaterial()
    {
        if (rockMaterial != null) return rockMaterial;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        rockMaterial = new Material(shader) { name = "ZombieRockMat" };
        Color c = new Color(0.42f, 0.38f, 0.33f, 1f);
        rockMaterial.color = c;
        if (rockMaterial.HasProperty("_BaseColor")) rockMaterial.SetColor("_BaseColor", c);
        if (rockMaterial.HasProperty("_Smoothness")) rockMaterial.SetFloat("_Smoothness", 0.1f);
        if (rockMaterial.HasProperty("_Glossiness")) rockMaterial.SetFloat("_Glossiness", 0.1f);
        return rockMaterial;
    }

    static Material GetDustMaterial()
    {
        if (dustMaterial != null) return dustMaterial;
        Shader shader = Shader.Find("Sprites/Default");
        dustMaterial = new Material(shader) { name = "ZombieRockDustMat", mainTexture = CreateSoftCircle(64) };
        return dustMaterial;
    }

    static Texture2D CreateSoftCircle(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01(1f - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        tex.Apply();
        return tex;
    }
}
