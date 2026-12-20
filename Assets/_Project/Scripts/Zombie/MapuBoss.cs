using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

/// <summary>
/// 最終 Boss「MAPU」：出場時怒吼；血量剩 66% 與 33% 時各怒吼一次並召喚一群殭屍，
/// 第二次（33%）之後進入狂暴（移動更快、傷害更高）。
/// 畫面上方會顯示 Boss 血條。移動、攻擊玩家與基地沿用 ZombieWaypointPatrol，血量沿用 ZombieHealth。
/// 用選單 Tools > Mapu Boss > 建立 Mapu 產生。
/// </summary>
[RequireComponent(typeof(ZombieHealth))]
public class MapuBoss : MonoBehaviour
{
    [Header("Boss")]
    public string bossName = "MAPU";
    [Tooltip("血量剩幾成時狂暴（0.33 = 跟第二次召喚一起）")]
    [Range(0.1f, 0.9f)]
    public float enrageAtHealth = 0.33f;
    [Tooltip("狂暴後移動速度倍率")]
    public float enrageSpeedMultiplier = 1.4f;
    [Tooltip("狂暴後攻擊傷害倍率")]
    public float enrageDamageMultiplier = 1.5f;

    [Header("World Scale（世界比例）")]
    [Tooltip("勾選：依玩家放大的倍數自動放大 Mapu（這個專案的玩家放大了 10 倍）。下面的距離、速度都是「一般大小」的數值，會自動乘上這個倍數")]
    public bool autoWorldScale = true;
    [Tooltip("不自動偵測時的倍數")]
    public float worldScale = 1f;
    [Tooltip("Mapu 的身高（一般大小，玩家約 2）")]
    public float bossHeight = 4.5f;

    [Header("Movement & Attack（出生時套用到 ZombieWaypointPatrol）")]
    [Tooltip("勾選：用下面的數值覆蓋 AI 設定")]
    public bool overridePatrolStats = true;
    [Tooltip("多近會發現並追擊玩家（水平距離）。Boss 以攻擊基地為主，所以不要太大")]
    public float chaseDistance = 4f;
    [Tooltip("離基地多近時專心打基地：只有玩家貼到身邊才會轉頭打玩家")]
    public float baseFocusDistance = 8f;
    [Tooltip("攻擊距離（水平距離）")]
    public float attackDistance = 1.8f;
    [Tooltip("沿路線／往基地走的速度")]
    public float walkSpeed = 2.2f;
    [Tooltip("追玩家的速度（要比玩家快才追得到）")]
    public float chaseSpeed = 4.5f;
    public int playerDamage = 35;
    public int baseDamage = 60;
    [Tooltip("攻擊動畫（跳躍攻擊）開始後幾秒落地打中，這時才扣血")]
    public float attackHitDelay = 1f;
    [Tooltip("兩次攻擊之間至少間隔幾秒（要比攻擊動畫長，動畫才播得完）")]
    public float attackDuration = 2f;
    [Tooltip("跳躍攻擊落地時畫面震動的秒數")]
    public float attackShakeDuration = 0.45f;
    [Tooltip("跳躍攻擊落地時畫面震動的強度（怒吼是 0.12）")]
    public float attackShakeAmount = 0.18f;
    [Tooltip("畫面震動比落地扣血提早幾秒開始（0 = 落地那一刻才震）")]
    public float attackShakeLead = 0.2f;

    [Header("Unreachable Player（玩家站在走不到的地方）")]
    [Tooltip("追玩家卻走不到超過幾秒，就改去打基地")]
    public float giveUpChaseAfter = 2f;
    [Tooltip("放棄追玩家後，幾秒內不再理玩家")]
    public float ignorePlayerTime = 10f;
    [Tooltip("玩家在這個距離內但走不過去時，用震地攻擊打玩家（公尺）")]
    public float slamRange = 3.5f;
    public int slamDamage = 25;
    public float slamCooldown = 3f;

    [Header("Roar（怒吼）")]
    public AudioClip roarClip;
    [Tooltip("怒吼時停下來幾秒")]
    public float roarDuration = 2.8f;
    [Tooltip("出場時是否先怒吼")]
    public bool roarOnSpawn = true;
    [Tooltip("怒吼時離玩家多近會讓畫面震動（公尺）")]
    public float shakeRange = 15f;

    [Header("Summon（召喚殭屍）")]
    [Tooltip("血量剩幾成時怒吼並召喚（由高到低）")]
    public float[] summonAtHealth = { 0.66f, 0.33f };
    [Tooltip("每次召喚幾隻")]
    public int summonCount = 6;
    [Tooltip("召喚在 Mapu 周圍多遠（公尺）")]
    public float summonRadius = 2.5f;
    [Tooltip("要召喚的殭屍種類。留空 = 用 ZombieSpawnManager 裡的一般殭屍")]
    public GameObject[] summonPrefabs;
    [Tooltip("怒吼開始後幾秒殭屍出現")]
    public float summonDelay = 1f;

    [Header("難度（第四關）")]
    [Tooltip("Mapu 的血量（0 = 用 Prefab 上 ZombieHealth 的 Max Health）")]
    public int bossHealth = 8000;
    [Tooltip("每次怒吼召喚幾隻（0 = 用上面的 Summon Count）")]
    public int summonAmount = 12;
    [Tooltip("戰鬥中每隔幾秒，就有一批小怪從 Mapu 身邊冒出來（0 = 關閉）")]
    public float reinforceInterval = 20f;
    [Tooltip("每批幾隻")]
    public int reinforceCount = 6;
    [Tooltip("場上召喚出來的小怪超過這個數量就先不再增援")]
    public int reinforceMaxAlive = 30;

    [Header("Debug")]
    [Tooltip("每 2 秒在 Console 印出 Mapu 的狀態，找問題用，確定沒問題後可以取消勾選")]
    public bool logStatus = true;

    [Header("Health Bar")]
    public Color barColor = new Color(0.75f, 0.05f, 0.05f, 1f);

    private ZombieHealth health;
    private ZombieWaypointPatrol patrol;
    private NavMeshAgent agent;
    private Animator animator;
    private AudioSource audioSource;

    private bool enraged;
    private bool roaring;
    private int nextSummon;
    private float nextLogTime;
    private Transform playerTransform;
    private PlayerHealth playerHealth;
    private float blockedTimer;
    private float ignorePlayerUntil;
    private float nextSlamTime;
    private BaseHealth baseHealth;
    private Collider[] baseColliders;
    private float playerHalfHeight = -1f;

    private GameObject barRoot;
    private Canvas barCanvas;
    private RectTransform barFill;
    private RectTransform barTrail;
    private float trailRatio = 1f;
    private bool hidingBar;
    private bool summonsKilled;
    // 自己召喚出來的殭屍，Mapu 死掉時一起倒下
    private readonly System.Collections.Generic.List<ZombieHealth> summoned = new System.Collections.Generic.List<ZombieHealth>();

    void Awake()
    {
        health = GetComponent<ZombieHealth>();
        patrol = GetComponent<ZombieWaypointPatrol>();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        audioSource = GetComponent<AudioSource>();

        // 難度：血量與召喚數量
        if (bossHealth > 0 && health != null)
        {
            health.maxHealth = bossHealth;
            health.currentHealth = bossHealth;
        }
        if (summonAmount > 0) summonCount = summonAmount;

        FindPlayer();
        if (autoWorldScale && playerTransform != null) worldScale = Mathf.Max(0.01f, playerTransform.lossyScale.y);
        ApplyBodySize();

        if (overridePatrolStats && patrol != null)
        {
            patrol.chaseDistance = chaseDistance * worldScale;
            patrol.attackDistance = attackDistance * worldScale;
            patrol.patrolSpeed = walkSpeed * worldScale;
            patrol.chaseSpeed = chaseSpeed * worldScale;
            patrol.damage = playerDamage;
            patrol.baseDamage = baseDamage;
            patrol.hitDelay = attackHitDelay;
            patrol.attackDelay = Mathf.Max(attackDuration, attackHitDelay);
            patrol.baseAttackDistance = 2.5f * worldScale;  // 體型大、手長，離圍牆遠一點就打得到
            patrol.baseStuckAttackDistance = 4f * worldScale;
            patrol.arrivalThreshold = 0.5f * worldScale;
            patrol.waypointRandomRadius = 0.5f * worldScale;
        }
    }

    // 把模型、碰撞體、NavMeshAgent 調成跟世界比例相符的大小
    private void ApplyBodySize()
    {
        float target = bossHeight * worldScale;

        // Mapu 本身的 Scale 不是 1 時，碰撞體與 Agent 的數值會被放大，要先除掉
        float s = Mathf.Max(0.001f, transform.lossyScale.y);
        if (Mathf.Abs(s - 1f) > 0.01f)
        {
            Debug.LogWarning($"[Mapu] Mapu 的 Scale 是 {s:0.##}，建議改回 1。要改大小請調 Mapu Boss 的 Boss Height。", this);
        }

        if (animator != null)
        {
            Transform model = animator.transform;
            Bounds b;
            if (GetModelBounds(out b) && b.size.y > 0.001f)
            {
                model.localScale *= target / b.size.y;
                if (GetModelBounds(out b))
                {
                    model.position += Vector3.up * (transform.position.y - b.min.y); // 腳踩在地上
                }
            }
        }

        CapsuleCollider col = GetComponent<CapsuleCollider>();
        if (col != null)
        {
            col.height = target / s;
            col.radius = target * 0.18f / s;
            col.center = new Vector3(0f, target * 0.5f / s, 0f);
        }

        if (agent != null)
        {
            agent.radius = Mathf.Min(0.5f * worldScale, target * 0.2f) / s;
            agent.height = target / s;
            agent.stoppingDistance = 0.5f * worldScale;
            agent.acceleration = 10f * worldScale;
            agent.speed = walkSpeed * worldScale;
        }

        if (audioSource != null)
        {
            audioSource.minDistance = 8f * worldScale;
            audioSource.maxDistance = 120f * worldScale;
        }
    }

    private bool GetModelBounds(out Bounds bounds)
    {
        bounds = new Bounds();
        if (animator == null) return false;
        bool found = false;
        foreach (SkinnedMeshRenderer r in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found;
    }

    void OnEnable()
    {
        if (patrol != null)
        {
            patrol.AttackStarted += OnAttackStarted;
            patrol.AttackLanded += OnAttackLanded;
        }
    }

    void OnDisable()
    {
        if (patrol != null)
        {
            patrol.AttackStarted -= OnAttackStarted;
            patrol.AttackLanded -= OnAttackLanded;
        }
    }

    // 跳躍攻擊開始：排好時間，在落地前一點點開始震動
    private void OnAttackStarted(bool attackingPlayer)
    {
        if (health.isDead || attackShakeLead <= 0f) return;
        StartCoroutine(ShakeBeforeLanding());
    }

    private IEnumerator ShakeBeforeLanding()
    {
        // 狂暴後動畫變快，提前量也跟著縮短
        float speed = animator != null && animator.speed > 0f ? animator.speed : 1f;
        float wait = Mathf.Max(0f, patrol.hitDelay - attackShakeLead / speed);
        if (wait > 0f) yield return new WaitForSeconds(wait);
        if (health.isDead) yield break;
        ShakePlayerCamera(attackShakeDuration + attackShakeLead, attackShakeAmount);
    }

    // 跳躍攻擊落地：落地點揚起塵土（沒有設定提前量時，這時才震動）
    private void OnAttackLanded(bool attackingPlayer)
    {
        if (health.isDead) return;
        if (attackShakeLead <= 0f) ShakePlayerCamera(attackShakeDuration, attackShakeAmount);
        SpawnDust(transform.position + transform.forward * attackDistance * worldScale * 0.6f);
    }

    void Start()
    {
        if (reinforceInterval > 0f && reinforceCount > 0) StartCoroutine(Reinforce());
        CreateHealthBar();
        if (roarOnSpawn) StartCoroutine(Roar(false));
    }

    void OnDestroy()
    {
        if (barRoot != null) Destroy(barRoot);
    }

    void Update()
    {
        UpdateHealthBar();
        Watchdog();
        CompensatePlayerHeight();
        HandleUnreachablePlayer();
        LogStatus();

        if (health.isDead)
        {
            if (!summonsKilled)
            {
                summonsKilled = true;
                KillSummons();

                // Mapu 倒下 = 遊戲勝利：場上所有殭屍一起倒下、停止出怪，直接進結局
                ZombieDirector director = FindFirstObjectByType<ZombieDirector>();
                if (director != null) director.ForceVictory();
                else ZombieDirector.KillAllZombies();
            }

            // 只啟動一次（以前每幀都開一個新的協程）
            if (!hidingBar && barRoot != null && barRoot.activeSelf)
            {
                hidingBar = true;
                StartCoroutine(HideBarLater());
            }
            return;
        }

        float ratio = (float)health.currentHealth / health.maxHealth;

        // 血量到 66%、33%：怒吼 + 召喚殭屍（一次掉很多血跨過兩個門檻時，只算一次）
        bool summon = false;
        while (summonAtHealth != null && nextSummon < summonAtHealth.Length && ratio <= summonAtHealth[nextSummon])
        {
            nextSummon++;
            summon = true;
        }

        bool enrageNow = !enraged && ratio <= enrageAtHealth;
        if (enrageNow) Enrage();

        if (summon || enrageNow) StartCoroutine(Roar(summon));
    }

    // 保險：不是在怒吼、也沒死，AI 卻被關掉了，就重新打開
    private void Watchdog()
    {
        if (health.isDead || roaring || patrol == null) return;
        if (!patrol.enabled)
        {
            patrol.enabled = true;
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
            Debug.LogWarning("[Mapu] AI 被關掉了，已重新開啟", this);
        }
    }

    // 玩家物件的中心點比地面高很多（玩家被放大），AI 用直線距離判斷會永遠差一截。
    // 這裡把高度差補進 AI 的距離設定，等於只看水平距離。
    private void CompensatePlayerHeight()
    {
        if (patrol == null || health.isDead) return;
        FindPlayer();
        if (playerTransform == null) return;

        // 只補「玩家中心點離地的高度」，玩家死亡被移到半空中等待時不會誤判
        if (playerHalfHeight < 0f)
        {
            CharacterController cc = playerTransform.GetComponent<CharacterController>();
            playerHalfHeight = cc != null ? cc.height * 0.5f * playerTransform.lossyScale.y : worldScale;
        }
        float dy = Mathf.Min(Mathf.Abs(playerTransform.position.y - transform.position.y), playerHalfHeight * 1.5f);
        float attack = attackDistance * worldScale;
        patrol.attackDistance = Mathf.Sqrt(attack * attack + dy * dy);

        float chase = ignorePlayerUntil > 0f ? 0f : chaseDistance * worldScale;

        // 靠近基地：專心打基地，只有玩家在攻擊範圍內才打玩家
        if (DistanceToBase() <= baseFocusDistance * worldScale) chase = Mathf.Min(chase, attack * 1.1f);

        patrol.chaseDistance = chase > 0f ? Mathf.Sqrt(chase * chase + dy * dy) : 0f;
    }

    private float DistanceToBase()
    {
        if (baseHealth == null)
        {
            baseHealth = FindFirstObjectByType<BaseHealth>();
            if (baseHealth == null) return Mathf.Infinity;
            baseColliders = baseHealth.GetComponentsInChildren<Collider>();
        }
        if (baseHealth.isDestroyed) return Mathf.Infinity;

        Vector3 from = transform.position;
        float best = Vector3.Distance(from, baseHealth.transform.position);
        if (baseColliders != null)
        {
            foreach (Collider c in baseColliders)
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                MeshCollider mc = c as MeshCollider;
                Vector3 p = (mc != null && !mc.convex) ? c.bounds.ClosestPoint(from) : c.ClosestPoint(from);
                p.y = from.y;
                best = Mathf.Min(best, Vector3.Distance(from, p));
            }
        }
        return best;
    }

    private float HorizontalDistanceToPlayer()
    {
        if (playerTransform == null) return Mathf.Infinity;
        Vector3 d = playerTransform.position - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    // 玩家站在圍牆內、高台上等走不到的地方：靠近就震地攻擊，太遠就放棄改打基地
    private void HandleUnreachablePlayer()
    {
        if (health.isDead || roaring || patrol == null || agent == null || !agent.enabled || !agent.isOnNavMesh) return;

        FindPlayer();

        // 放棄追擊的時間到了，恢復正常
        if (ignorePlayerUntil > 0f && Time.time >= ignorePlayerUntil)
        {
            ignorePlayerUntil = 0f;
        }

        if (playerTransform == null || patrol.currentState != ZombieWaypointPatrol.AIState.Chase)
        {
            blockedTimer = 0f;
            return;
        }

        float dist = HorizontalDistanceToPlayer();
        bool cannotReach = !agent.pathPending &&
            (agent.pathStatus != NavMeshPathStatus.PathComplete ||
             (agent.velocity.magnitude < 0.3f * worldScale && dist > attackDistance * worldScale));

        blockedTimer = cannotReach ? blockedTimer + Time.deltaTime : 0f;
        if (blockedTimer < 0.8f) return;

        // 很近但過不去：震地攻擊
        if (dist <= slamRange * worldScale)
        {
            if (Time.time >= nextSlamTime) StartCoroutine(Slam());
            return;
        }

        // 太遠又過不去：暫時不理玩家，去打基地
        if (blockedTimer >= giveUpChaseAfter)
        {
            blockedTimer = 0f;
            ignorePlayerUntil = Time.time + ignorePlayerTime;
            patrol.chaseDistance = 0f;
            Debug.Log("[Mapu] 走不到玩家，改去攻擊基地", this);
        }
    }

    private IEnumerator Slam()
    {
        nextSlamTime = Time.time + slamCooldown;

        if (playerTransform != null)
        {
            Vector3 look = playerTransform.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
        }
        if (animator != null) animator.SetTrigger("Attack");

        yield return new WaitForSeconds(0.6f); // 等手揮下來
        if (health.isDead) yield break;

        ShakePlayerCamera();
        SpawnDust(transform.position + transform.forward * attackDistance * worldScale);

        if (playerTransform != null && playerHealth != null && !playerHealth.isDead &&
            HorizontalDistanceToPlayer() <= slamRange * worldScale)
        {
            playerHealth.TakeDamage(slamDamage, transform.position);
            Debug.Log($"[Mapu] 震地攻擊命中玩家，造成 {slamDamage} 傷害", this);
        }
    }

    private void FindPlayer()
    {
        if (playerTransform != null) return;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;
        playerTransform = p.transform;
        playerHealth = p.GetComponent<PlayerHealth>();
    }

    private void LogStatus()
    {
        if (!logStatus || health.isDead || Time.time < nextLogTime) return;
        nextLogTime = Time.time + 2f;

        FindPlayer();
        float distPlayer = HorizontalDistanceToPlayer();

        string agentInfo = agent == null ? "無 Agent"
            : !agent.enabled ? "Agent 關閉"
            : !agent.isOnNavMesh ? "不在 NavMesh 上（不會動！）"
            : $"速度 {agent.velocity.magnitude:0.0}/{agent.speed:0.0}｜停止={agent.isStopped}｜有路徑={agent.hasPath}｜{agent.pathStatus}";

        Debug.Log($"[Mapu] 比例 x{worldScale:0.#}｜離基地 {DistanceToBase():0.0}m｜血量 {health.currentHealth}/{health.maxHealth}｜狀態 {(patrol != null ? patrol.currentState.ToString() : "無 AI")}" +
                  $"{(patrol != null && !patrol.enabled ? "(AI 暫停)" : "")}｜離玩家 {distPlayer:0.0}m｜{agentInfo}", this);
    }

    private void Enrage()
    {
        enraged = true;
        if (patrol != null)
        {
            patrol.patrolSpeed *= enrageSpeedMultiplier;
            patrol.chaseSpeed *= enrageSpeedMultiplier;
            patrol.damage = Mathf.RoundToInt(patrol.damage * enrageDamageMultiplier);
            patrol.baseDamage = Mathf.RoundToInt(patrol.baseDamage * enrageDamageMultiplier);

            // AI 只在「切換狀態」時才套用速度，一直走向基地的話狂暴速度永遠不會生效 → 這裡直接套用
            if (agent != null)
            {
                agent.speed = patrol.currentState == ZombieWaypointPatrol.AIState.Chase
                    ? patrol.chaseSpeed
                    : patrol.patrolSpeed;
            }
        }
        if (animator != null)
        {
            animator.speed = 1.15f;
            // 動畫變快，落地的時間點也跟著提早
            if (patrol != null) patrol.hitDelay = attackHitDelay / animator.speed;
        }
    }

    private IEnumerator Roar(bool summon)
    {
        // 正在吼的時候又到門檻：吼完再召喚
        while (roaring) yield return null;
        if (health.isDead) yield break;
        roaring = true;

        // 怒吼時停下腳步，暫停 AI
        if (patrol != null) patrol.enabled = false;
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        if (animator != null)
        {
            animator.SetFloat("Speed", 0f);
            animator.SetTrigger("Roar");
        }
        if (audioSource != null && roarClip != null) audioSource.PlayOneShot(roarClip);

        yield return new WaitForSeconds(0.4f);
        ShakePlayerCamera();

        float waited = 0.4f;
        if (summon)
        {
            float wait = Mathf.Max(0f, summonDelay - waited);
            yield return new WaitForSeconds(wait);
            waited += wait;
            if (!health.isDead) SummonZombies();
        }
        yield return new WaitForSeconds(Mathf.Max(0f, roarDuration - waited));

        if (!health.isDead)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
            if (patrol != null) patrol.enabled = true;
        }

        roaring = false;
    }

    // 戰鬥中定時增援小怪
    private IEnumerator Reinforce()
    {
        while (health != null && !health.isDead)
        {
            yield return new WaitForSeconds(reinforceInterval);
            if (health == null || health.isDead) yield break;
            summoned.RemoveAll(z => z == null || z.isDead);
            if (summoned.Count >= reinforceMaxAlive) continue;
            int keep = summonCount;
            summonCount = Mathf.Min(reinforceCount, reinforceMaxAlive - summoned.Count);
            SummonZombies();
            summonCount = keep;
            if (logStatus) Debug.Log($"[Mapu] 增援 {reinforceCount} 隻小怪（場上召喚的共 {summoned.Count} 隻）", this);
        }
    }

    private void SummonZombies()
    {
        GameObject[] prefabs = GetSummonPrefabs();
        if (prefabs.Length == 0)
        {
            Debug.LogWarning("[Mapu] 沒有可以召喚的殭屍 Prefab", this);
            return;
        }

        // 召喚的殭屍接著走 Mapu 剩下的路線，最後一樣會去打基地
        Transform[] path = GetRemainingPath();
        ZombieDirector director = FindAnyObjectByType<ZombieDirector>();

        for (int i = 0; i < summonCount; i++)
        {
            float angle = (i + Random.value * 0.5f) * Mathf.PI * 2f / summonCount;
            float radius = summonRadius * worldScale;
            Vector3 pos = transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

            if (!NavMesh.SamplePosition(pos, out NavMeshHit hit, radius, NavMesh.AllAreas)) continue;

            GameObject prefab = prefabs[Random.Range(0, prefabs.Length)];
            Quaternion rot = Quaternion.LookRotation(hit.position - transform.position + transform.forward * 0.01f);
            GameObject zombie = Instantiate(prefab, hit.position, Quaternion.Euler(0f, rot.eulerAngles.y, 0f));

            ZombieWaypointPatrol p = zombie.GetComponent<ZombieWaypointPatrol>();
            if (p != null && path.Length > 0) p.SetPath(path);

            // 算進目前關卡，召喚的殭屍沒清完不會過關
            ZombieHealth zh = zombie.GetComponent<ZombieHealth>();
            if (director != null) director.RegisterExtraZombie(zh);
            if (zh != null) summoned.Add(zh);

            SpawnDust(hit.position);
        }
    }

    // Mapu 死掉：牠召喚出來、還活著的殭屍全部一起倒下（不給錢、自爆殭屍不爆炸）
    private void KillSummons()
    {
        int count = 0;
        foreach (ZombieHealth zh in summoned)
        {
            if (zh == null || zh.isDead) continue;
            zh.Kill(false);
            count++;
        }
        summoned.Clear();
        if (count > 0 && logStatus) Debug.Log($"[Mapu] 倒下了，召喚的 {count} 隻殭屍一起倒下", this);
    }

    private GameObject[] GetSummonPrefabs()
    {
        System.Collections.Generic.List<GameObject> list = new System.Collections.Generic.List<GameObject>();

        if (summonPrefabs != null)
        {
            foreach (GameObject p in summonPrefabs) if (p != null) list.Add(p);
        }

        if (list.Count == 0)
        {
            ZombieSpawnManager spawner = FindAnyObjectByType<ZombieSpawnManager>();
            if (spawner != null)
            {
                if (spawner.zombiePrefab != null) list.Add(spawner.zombiePrefab);
                if (spawner.extraZombieTypes != null)
                {
                    foreach (var t in spawner.extraZombieTypes) if (t != null && t.prefab != null) list.Add(t.prefab);
                }
            }
        }

        // 不要召喚出另一隻 Boss
        list.RemoveAll(p => p.GetComponent<MapuBoss>() != null);
        return list.ToArray();
    }

    private Transform[] GetRemainingPath()
    {
        if (patrol == null || patrol.waypoints == null || patrol.waypoints.Length == 0) return new Transform[0];

        // 找離 Mapu 最近的路線點，從那裡開始往後走
        Transform[] wp = patrol.waypoints;
        int nearest = 0;
        float best = float.MaxValue;
        for (int i = 0; i < wp.Length; i++)
        {
            if (wp[i] == null) continue;
            float d = (wp[i].position - transform.position).sqrMagnitude;
            if (d < best) { best = d; nearest = i; }
        }

        // 最近的點已經走過了（Mapu 在它和下一個點之間）就從下一個點開始，召喚的殭屍才不會先往回走
        if (nearest < wp.Length - 1 && wp[nearest] != null && wp[nearest + 1] != null)
        {
            Vector3 a = wp[nearest].position, b = wp[nearest + 1].position, m = transform.position;
            a.y = b.y = m.y = 0f;
            if (Vector3.Dot(b - a, m - a) > 0f) nearest++;
        }

        Transform[] rest = new Transform[wp.Length - nearest];
        System.Array.Copy(wp, nearest, rest, 0, rest.Length);
        return rest;
    }

    // 殭屍從地面冒出來的一團塵土
    private void SpawnDust(Vector3 position)
    {
        GameObject go = new GameObject("SummonDust");
        go.transform.position = position;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1f * worldScale, 3f * worldScale);
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f * worldScale, 1.8f * worldScale);
        main.startColor = new Color(0.35f, 0.3f, 0.25f, 0.6f);
        main.gravityModifier = -0.05f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.6f * worldScale;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader != null) go.GetComponent<ParticleSystemRenderer>().material = new Material(shader);

        ps.Play();
        Destroy(go, 3f);
    }

    private void ShakePlayerCamera()
    {
        ShakePlayerCamera(0.6f, 0.12f);
    }

    private void ShakePlayerCamera(float duration, float amount)
    {
        // 場景裡的玩家攝影機沒有 MainCamera 標籤（Camera.main 是 null），所以改用玩家的位置判斷距離
        FindPlayer();
        if (playerTransform == null) return;
        if (HorizontalDistanceToPlayer() > shakeRange * worldScale) return;

        // 玩家身上的 PlayerHitEffect 每幀都會把攝影機拉回原位，自己震會被蓋掉 → 交給它震
        PlayerHitEffect hitEffect = playerTransform.GetComponentInChildren<PlayerHitEffect>();
        if (hitEffect == null) hitEffect = FindAnyObjectByType<PlayerHitEffect>();
        if (hitEffect != null)
        {
            hitEffect.Shake(duration, amount);
            return;
        }

        // 沒有 PlayerHitEffect 時自己震：攝影機用 PlayerController 指定的那台
        PlayerController controller = playerTransform.GetComponent<PlayerController>();
        Transform cam = controller != null && controller.cameraTransform != null
            ? controller.cameraTransform
            : (Camera.main != null ? Camera.main.transform : null);
        if (cam != null) StartCoroutine(Shake(cam, duration, amount));
    }

    private IEnumerator Shake(Transform cam, float time, float strength)
    {
        // 只動位置，不動旋轉，不會跟玩家視角打架
        Vector3 origin = cam.localPosition;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float s = strength * (1f - t / time);
            cam.localPosition = origin + Random.insideUnitSphere * s;
            yield return null;
        }
        cam.localPosition = origin;
    }

    // ===== Boss 血條（畫面上方，基地血條下面）=====

    private void CreateHealthBar()
    {
        barRoot = new GameObject("MapuBossBar");
        Canvas canvas = barRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;
        barCanvas = canvas;
        CanvasScaler scaler = barRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform panel = NewRect("Panel", barRoot.transform);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.sizeDelta = new Vector2(900f, 70f);
        panel.anchoredPosition = new Vector2(0f, -75f);

        RectTransform nameRect = NewRect("Name", panel);
        nameRect.anchorMin = new Vector2(0f, 1f);
        nameRect.anchorMax = new Vector2(1f, 1f);
        nameRect.pivot = new Vector2(0.5f, 1f);
        nameRect.sizeDelta = new Vector2(0f, 36f);
        TextMeshProUGUI nameText = nameRect.gameObject.AddComponent<TextMeshProUGUI>();
        nameText.text = bossName;
        nameText.fontSize = 32;
        nameText.fontStyle = FontStyles.Bold;
        nameText.alignment = TextAlignmentOptions.Center;
        nameText.color = new Color(1f, 0.85f, 0.75f);
        nameText.raycastTarget = false;

        RectTransform frame = NewRect("Frame", panel);
        frame.anchorMin = new Vector2(0f, 0f);
        frame.anchorMax = new Vector2(1f, 0f);
        frame.pivot = new Vector2(0.5f, 0f);
        frame.sizeDelta = new Vector2(0f, 26f);
        AddImage(frame, new Color(0f, 0f, 0f, 0.75f));

        barTrail = NewRect("Trail", frame);
        Stretch(barTrail, 3f);
        AddImage(barTrail, new Color(1f, 0.9f, 0.6f, 0.9f));

        barFill = NewRect("Fill", frame);
        Stretch(barFill, 3f);
        AddImage(barFill, barColor);
    }

    private void UpdateHealthBar()
    {
        if (barFill == null) return;

        // 開大地圖、商店、砲台選單、遊戲結束畫面時（遊戲暫停）不顯示，跟玩家血條一樣被蓋掉
        bool fullMap = MinimapCamera.Instance != null && MinimapCamera.Instance.IsFullMap;
        bool show = !fullMap && Time.timeScale > 0f;
        if (barCanvas != null && barCanvas.enabled != show) barCanvas.enabled = show;

        float ratio = health.maxHealth > 0 ? Mathf.Clamp01((float)health.currentHealth / health.maxHealth) : 0f;
        barFill.anchorMax = new Vector2(ratio, 1f);

        // 黃色殘影慢慢追上，看得出剛剛掉了多少血
        trailRatio = Mathf.MoveTowards(trailRatio, ratio, Time.deltaTime * 0.25f);
        if (trailRatio < ratio) trailRatio = ratio;
        barTrail.anchorMax = new Vector2(trailRatio, 1f);

        Image fill = barFill.GetComponent<Image>();
        fill.color = enraged ? Color.Lerp(barColor, new Color(1f, 0.4f, 0f), Mathf.PingPong(Time.time * 2f, 1f)) : barColor;
    }

    private IEnumerator HideBarLater()
    {
        yield return new WaitForSeconds(2f);
        if (barRoot != null) barRoot.SetActive(false);
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0f, 0.5f);
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }

    private static void AddImage(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }
}
