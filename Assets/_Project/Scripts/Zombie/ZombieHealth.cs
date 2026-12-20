using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Collider))]
public class ZombieHealth : MonoBehaviour, IZombieScalable
{
    [Header("Health Settings")]
    public int maxHealth = 100;
    public int currentHealth;
    public bool isDead = false;

    [Header("Reward Settings")]
    public int moneyReward = 50; // 打倒這隻殭屍獲得的金錢

    [Header("Animation")]
    [Tooltip("殭屍模型上的 Animator（留空會自動從子物件尋找）。需包含 Trigger 參數 Die")]
    public Animator animator;
    [Tooltip("死亡後多久銷毀物件（秒，請略長於死亡動畫長度）")]
    public float destroyDelay = 4f;

    [Header("Hit Effect (Blood)")]
    [Tooltip("被擊中時在命中點生成的血液特效 Prefab（Particle System）。留空會使用程式自動產生的預設血霧")]
    public GameObject bloodEffectPrefab;
    [Tooltip("沒有指定 Prefab 時，是否使用程式產生的預設血霧")]
    public bool useDefaultBlood = true;
    [Tooltip("預設血霧每次噴出的粒子數量")]
    public int defaultBloodCount = 18;
    [Tooltip("特效存在多久後銷毀（秒）")]
    public float bloodEffectLifetime = 2f;

    // 場景中所有殭屍（含剛死亡、尚未銷毀的），給砲塔／生成器使用，取代每次 FindObjectsByType 掃整個場景
    public static readonly List<ZombieHealth> All = new List<ZombieHealth>();

    private static Material defaultBloodMaterial;
    private NavMeshAgent agent;
    private Collider zombieCollider;
    private ZombieWaypointPatrol waypointPatrol;

    void Awake()
    {
        currentHealth = maxHealth;
        isDead = false;

        agent = GetComponent<NavMeshAgent>();
        zombieCollider = GetComponent<Collider>();
        waypointPatrol = GetComponent<ZombieWaypointPatrol>();

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        All.Add(this);
    }

    void OnDestroy()
    {
        All.Remove(this);
    }

    /// <summary>被 Kill() 直接殺死：不給錢、不觸發死亡特效（例如自爆殭屍不會爆炸）</summary>
    public bool SuppressDeathEffects { get; private set; }

    /// <summary>直接讓這隻殭屍死亡（例如 Boss 死掉時，牠召喚的殭屍跟著倒下）</summary>
    public void Kill(bool giveReward = false)
    {
        if (isDead) return;
        SuppressDeathEffects = true;
        skipReward = !giveReward;
        currentHealth = 0;
        Die();
    }

    private bool skipReward;

    public void TakeDamage(int damageAmount)
    {
        if (isDead || damageAmount <= 0) return;

        currentHealth -= damageAmount;

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            Die();
        }
        else if (Time.time - lastHurtSoundTime > 0.4f && GameAudio.Sounds != null)
        {
            // 受傷音效：機槍連續打中時不要每發都叫
            lastHurtSoundTime = Time.time;
            GameAudio.PlayAt(GameAudio.Pick(GameAudio.Sounds.zombieHurt), transform.position + Vector3.up * 5f, 0.8f);
        }
    }

    private float lastHurtSoundTime = -999f;

    // 帶有命中位置的版本：扣血的同時在命中點噴出血液
    public void TakeDamage(int damageAmount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (isDead || damageAmount <= 0) return;

        SpawnBlood(hitPoint, hitNormal);
        TakeDamage(damageAmount);
    }

    private void SpawnBlood(Vector3 point, Vector3 normal)
    {
        if (normal == Vector3.zero) normal = Vector3.up;
        Quaternion rotation = Quaternion.LookRotation(normal);

        if (bloodEffectPrefab != null)
        {
            GameObject fx = Instantiate(bloodEffectPrefab, point, rotation);
            Destroy(fx, bloodEffectLifetime);
            return;
        }

        if (!useDefaultBlood) return;

        // 沒有指定特效 Prefab：用程式產生一團往外噴的紅色粒子
        GameObject go = new GameObject("BloodFX");
        go.transform.SetPositionAndRotation(point, rotation);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0f, 0f, 1f), new Color(0.85f, 0.05f, 0.05f, 1f));
        main.gravityModifier = 1.5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)defaultBloodCount) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 30f;
        shape.radius = 0.02f;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.material = GetDefaultBloodMaterial();

        ps.Play();
        Destroy(go, bloodEffectLifetime);
    }

    private static Material GetDefaultBloodMaterial()
    {
        if (defaultBloodMaterial != null) return defaultBloodMaterial;

        // URP 專案優先使用 URP 的粒子 Shader，找不到再退回 Sprites/Default
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        if (shader != null)
        {
            defaultBloodMaterial = new Material(shader);
            defaultBloodMaterial.color = Color.white;
        }
        return defaultBloodMaterial;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        if (GameAudio.Sounds != null)
            GameAudio.PlayAt(GameAudio.Pick(GameAudio.Sounds.zombieDeath), transform.position + Vector3.up * 5f);

        // 播放死亡動畫
        if (animator != null)
        {
            animator.SetTrigger("Die");
        }

        if (agent != null)
        {
            agent.isStopped = true;
            agent.ResetPath();
            agent.enabled = false;
        }

        // 關閉所有碰撞體，死亡後子彈與玩家都不會被擋住
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            c.enabled = false;
        }

        if (waypointPatrol != null)
        {
            waypointPatrol.enabled = false;
        }

        // 打倒殭屍時增加金錢
        if (MoneyManager.Instance != null && !skipReward)
        {
            MoneyManager.Instance.AddMoney(moneyReward);
        }

        this.enabled = false;
        Destroy(gameObject, destroyDelay);
    }
        private bool hasScaled = false;

    public void ApplyLevelScaling(ZombieStatMultiplier mult)
    {
        if (hasScaled || isDead) return;
        hasScaled = true;

        int oldMax = maxHealth;
        maxHealth = Mathf.Max(1, Mathf.RoundToInt(maxHealth * mult.healthMultiplier));

        if (currentHealth >= oldMax)
            currentHealth = maxHealth;
        else
            currentHealth = Mathf.Clamp(Mathf.RoundToInt(currentHealth * mult.healthMultiplier), 1, maxHealth);
    }

}
