using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class ZombieWaypointPatrol : MonoBehaviour, IZombieScalable
{
    public enum PatrolMode
    {
        Loop,       // 走到最後一點後回到起點循環
        PingPong,   // 走到最後一點後反向折返
        StopAtEnd   // 走到最後一點後自動前往攻擊基地
    }

    public enum AIState
    {
        Patrol,     // 沿固定路線移動（或走完終點後前往基地）
        Chase,      // 追擊玩家
        Attack,     // 攻擊玩家
        AttackBase, // 攻擊基地
        Dead        // 死亡狀態
    }

    [Header("Target & Ranges")]
    public Transform player;
    public float chaseDistance = 10f;
    public float attackDistance = 2f;
    public float loseChaseMultiplier = 1.2f;

    [Header("Base Target Settings")]
    public BaseHealth baseHealth;            // 留空會自動尋找場景中的 BaseHealth
    public float baseAttackDistance = 3.5f;  // 距離基地圍牆多近開始攻擊
    public int baseDamage = 10;              // 每次攻擊基地的傷害
    [Tooltip("前往基地時，目的地會吸附到這個半徑內最近的 NavMesh 位置（基地圍牆常在 NavMesh 外，直接設定會導致走不過去）")]
    public float baseNavSampleRadius = 10f;
    [Tooltip("走完路線後卡在基地附近（走不到攻擊距離）時，距離基地在此範圍內就直接開始攻擊基地")]
    public float baseStuckAttackDistance = 8f;

    [Header("Movement Speed")]
    public float patrolSpeed = 1.5f;  // 走固定路線／前往基地時的速度
    public float chaseSpeed = 4.0f;   // 追擊玩家時的速度

    [Header("Attack Settings")]
    public int damage = 10;
    public float attackCooldown = 2f;
    public float attackDelay = 1.5f;
    [Tooltip("攻擊動畫開始後幾秒才造成傷害（對準動畫打中的瞬間）。0 = 一開始就扣血")]
    public float hitDelay = 0f;
    [Tooltip("延遲出手時，玩家要在攻擊距離的幾倍以內才算打中（躲開就打不到）")]
    public float hitRangeTolerance = 1.3f;

    /// <summary>攻擊動畫打中的那一刻（不管有沒有打到人）。參數：true = 攻擊玩家，false = 攻擊基地</summary>
    public event System.Action<bool> AttackLanded;

    /// <summary>攻擊動畫開始的那一刻。參數：true = 攻擊玩家，false = 攻擊基地</summary>
    public event System.Action<bool> AttackStarted;
    private float lastAttackTime;
    private bool isAttacking = false;
    private Coroutine attackCoroutine;

    [Header("Waypoint Settings")]
    public Transform[] waypoints;
    public PatrolMode patrolMode = PatrolMode.StopAtEnd;
    public float arrivalThreshold = 0.5f;
    public float waitTimeAtPoint = 0.5f;

    [Header("Crowd Settings（避免殭屍擠在同一個點）")]
    [Tooltip("每隻殭屍的目標點會在路線點周圍隨機偏移這麼遠（公尺），大家就不會都擠向同一個點。0 = 不偏移")]
    public float waypointRandomRadius = 2f;
    [Tooltip("卡住時，離目標點在「抵達距離 + 這個數值」內就視為已抵達（前面被擠住的殭屍才能放行）")]
    public float crowdArriveExtraDistance = 4f;
    [Tooltip("是否隨機化避障優先順序，讓擠在一起的殭屍有先後，不會互相卡死")]
    public bool randomizeAvoidancePriority = true;

    [Header("Animation")]
    [Tooltip("殭屍模型上的 Animator（留空會自動從子物件尋找）。需包含 Float 參數 Speed、Trigger 參數 Attack")]
    public Animator animator;

    [Header("Current State (Read Only / Debug)")]
    public AIState currentState = AIState.Patrol;

    private NavMeshAgent agent;
    protected PlayerHealth playerHealth;
    private ZombieHealth zombieHealth;
    private Collider[] baseColliders;
    private float nextBaseRepathTime = 0f;
    private float baseStuckTimer = 0f;
    private bool forceAttackBase = false;
    private bool warnedBaseUnreachable = false;
    private int currentIndex = 0;
    private int direction = 1;
    private float waitTimer = 0f;
    private bool isWaiting = false;
    private bool isFinishedPatrol = false;
    private float stuckTimer = 0f;
    private Vector3[] waypointOffsets;   // 這隻殭屍在每個路線點上的隨機偏移
    private bool[] waypointOffsetReady;

    [Header("Performance（殭屍多時降低 CPU 負擔）")]
    [Tooltip("追擊時多久重新計算一次往玩家的路徑（秒）。每幀重算在殭屍多時非常吃 CPU")]
    public float chaseRepathInterval = 0.25f;
    [Tooltip("多久重新計算一次與基地的距離（秒）。基地碰撞體多時每幀計算很貴")]
    public float baseDistanceCheckInterval = 0.25f;
    private float nextChaseRepathTime = 0f;
    private Vector3 lastChaseTarget = new Vector3(float.MaxValue, 0f, 0f);
    private float cachedBaseDistance = Mathf.Infinity;
    private float nextBaseDistanceTime = 0f;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        zombieHealth = GetComponent<ZombieHealth>();
        lastAttackTime = -attackCooldown;

        if (randomizeAvoidancePriority && agent != null)
        {
            // 數字越小優先權越高；隨機化後，擠在一起時會有人先讓路
            agent.avoidancePriority = Random.Range(30, 70);
        }

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
    }

    void Start()
    {
        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                player = playerObj.transform;
            }
        }

        if (player != null)
        {
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        if (baseHealth == null)
        {
            baseHealth = FindFirstObjectByType<BaseHealth>();
        }

        if (baseHealth != null)
        {
            // 基地可能由多個碰撞體組成（圍牆等），全部納入，才能算出真正最近的點
            baseColliders = baseHealth.GetComponentsInChildren<Collider>();
        }

        currentState = AIState.Patrol;
        ApplySpeedForState(currentState);

        if (waypoints != null && waypoints.Length > 0)
        {
            MoveToCurrentWaypoint();
        }
    }

    public void SetPath(Transform[] newWaypoints)
    {
        if (zombieHealth != null && zombieHealth.isDead)
            return;

        waypoints = newWaypoints;
        waypointOffsets = null;
        waypointOffsetReady = null;
        currentIndex = 0;
        direction = 1;
        isWaiting = false;
        waitTimer = 0f;
        isFinishedPatrol = false;
        forceAttackBase = false;
        baseStuckTimer = 0f;
        isAttacking = false;
        StopActiveAttackRoutine();

        SetState(AIState.Patrol);

        if (agent != null && agent.enabled && agent.isOnNavMesh && waypoints != null && waypoints.Length > 0)
        {
            MoveToCurrentWaypoint();
        }
    }

    void Update()
    {
        if (zombieHealth != null && zombieHealth.isDead)
        {
            if (currentState != AIState.Dead)
            {
                EnterDeadState();
            }
            return;
        }

        UpdateGroan();

        if (agent == null || !agent.enabled || !agent.isOnNavMesh)
            return;

        // 注意：玩家死亡時殭屍不再全部停下，
        // 而是在 UpdateStateTransitions 裡把玩家視為「不存在」，殭屍繼續巡邏／攻擊基地

        UpdateStateTransitions();
        UpdateMoveAnimation();

        switch (currentState)
        {
            case AIState.Patrol:
                HandlePatrolState();
                break;

            case AIState.Chase:
                HandleChaseState();
                break;

            case AIState.Attack:
                HandleAttackState();
                break;

            case AIState.AttackBase:
                HandleAttackBaseState();
                break;

            case AIState.Dead:
                break;
        }
    }

    // 用 agent 實際移動速度驅動 Idle / Walk / Run 的混合
    void UpdateMoveAnimation()
    {
        if (animator == null || agent == null || !agent.enabled) return;

        animator.SetFloat("Speed", agent.velocity.magnitude, 0.1f, Time.deltaTime);
    }

    void UpdateStateTransitions()
    {
        if (currentState == AIState.Dead) return;

        // 玩家死亡（正在等待復活）時，視為距離無限遠
        bool playerAlive = player != null && (playerHealth == null || !playerHealth.isDead);
        float distToPlayer = playerAlive
            ? Vector3.Distance(transform.position, player.position)
            : Mathf.Infinity;

        bool canAttackBase = baseHealth != null &&
                             !baseHealth.isDestroyed &&
                             (forceAttackBase || GetDistanceToBaseCached() <= GetBaseAttackRange());

        switch (currentState)
        {
            case AIState.Patrol:
                if (distToPlayer <= chaseDistance)
                {
                    SetState(AIState.Chase);
                }
                else if (canAttackBase)
                {
                    SetState(AIState.AttackBase);
                }
                break;

            case AIState.Chase:
                if (IsInAttackRange(distToPlayer))
                {
                    SetState(AIState.Attack);
                }
                else if (distToPlayer > chaseDistance * loseChaseMultiplier)
                {
                    if (canAttackBase)
                    {
                        SetState(AIState.AttackBase);
                    }
                    else
                    {
                        SetState(AIState.Patrol); // SetState 內會自動恢復移動
                    }
                }
                break;

            case AIState.Attack:
                if (!isAttacking && !IsInAttackRange(distToPlayer))
                {
                    if (distToPlayer <= chaseDistance * loseChaseMultiplier)
                    {
                        SetState(AIState.Chase);
                    }
                    else if (canAttackBase)
                    {
                        SetState(AIState.AttackBase);
                    }
                    else
                    {
                        SetState(AIState.Patrol);
                    }
                }
                break;

            case AIState.AttackBase:
                if (!isAttacking)
                {
                    if (distToPlayer <= chaseDistance)
                    {
                        SetState(AIState.Chase);
                    }
                    else if (!canAttackBase)
                    {
                        SetState(AIState.Patrol);
                    }
                }
                break;
        }
    }

    // 是否能攻擊玩家（近戰殭屍只看距離；子類別可覆寫，例如遠程殭屍還要看得到玩家）
    protected virtual bool IsInAttackRange(float distToPlayer)
    {
        return distToPlayer <= attackDistance;
    }

    void SetState(AIState nextState)
    {
        if (currentState == nextState) return;

        AIState previousState = currentState;
        currentState = nextState;
        ApplySpeedForState(currentState);

        switch (currentState)
        {
            case AIState.Patrol:
                isWaiting = false;
                waitTimer = 0f;
                stuckTimer = 0f;

                // 攻擊玩家結束後，直接前往下一個路線點（不再回頭去原本那個點）
                if (previousState == AIState.Attack && !isFinishedPatrol &&
                    waypoints != null && waypoints.Length > 0)
                {
                    AdvanceWaypoint();
                }

                ResumeMovement();
                break;

            case AIState.Chase:
                isWaiting = false;
                waitTimer = 0f;
                nextChaseRepathTime = 0f;
                lastChaseTarget = new Vector3(float.MaxValue, 0f, 0f);
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                }
                break;

            case AIState.Attack:
            case AIState.AttackBase:
                isWaiting = false;
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                    agent.ResetPath();
                }
                break;

            case AIState.Dead:
                EnterDeadState();
                break;
        }
    }

    // 回到巡邏狀態時，重新指定目的地（攻擊時路徑已被 ResetPath 清掉）
    void ResumeMovement()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;

        agent.isStopped = false;

        if (isFinishedPatrol)
        {
            if (baseHealth != null && !baseHealth.isDestroyed)
            {
                agent.SetDestination(GetBaseNavTarget());
            }
        }
        else if (waypoints != null && waypoints.Length > 0)
        {
            MoveToCurrentWaypoint();
        }
    }

    void ApplySpeedForState(AIState state)
    {
        if (agent == null) return;

        if (state == AIState.Chase)
        {
            agent.speed = chaseSpeed;
        }
        else if (state == AIState.Patrol)
        {
            agent.speed = patrolSpeed;
        }
    }

    // 回傳所有基地碰撞體中，離殭屍最近的那個點
    protected Vector3 GetClosestPointOnBase()
    {
        Vector3 from = transform.position;
        Vector3 best = baseHealth.transform.position;
        float bestSqr = Mathf.Infinity;

        if (baseColliders != null)
        {
            foreach (Collider c in baseColliders)
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;

                Vector3 p;
                MeshCollider mc = c as MeshCollider;
                if (mc != null && !mc.convex)
                {
                    // 非凸面 MeshCollider 不支援 ClosestPoint，改用包圍盒
                    p = c.bounds.ClosestPoint(from);
                }
                else
                {
                    p = c.ClosestPoint(from);
                }

                float d = (p - from).sqrMagnitude;
                if (d < bestSqr)
                {
                    bestSqr = d;
                    best = p;
                }
            }
        }

        return best;
    }

    // 前往基地用的導航目的地：把最近點吸附到附近的 NavMesh 上
    Vector3 GetBaseNavTarget()
    {
        Vector3 point = GetClosestPointOnBase();

        NavMeshHit hit;
        if (NavMesh.SamplePosition(point, out hit, baseNavSampleRadius, NavMesh.AllAreas))
        {
            return hit.position;
        }
        return point;
    }

    // 有效的基地攻擊距離：至少要比 agent 能走到的最近距離（stoppingDistance + 半徑）大一點，
    // 否則殭屍被 NavMesh 擋在基地外停下時，永遠進不了攻擊範圍
    float GetBaseAttackRange()
    {
        float minRange = agent != null ? agent.stoppingDistance + agent.radius + 1f : 0f;
        return Mathf.Max(baseAttackDistance, minRange);
    }

    // 狀態判斷用：每隔 baseDistanceCheckInterval 秒才真的算一次，其他幀用快取值
    float GetDistanceToBaseCached()
    {
        if (Time.time >= nextBaseDistanceTime)
        {
            // 每隻殭屍錯開一點時間，避免全部擠在同一幀計算
            nextBaseDistanceTime = Time.time + baseDistanceCheckInterval * Random.Range(0.8f, 1.2f);
            cachedBaseDistance = GetDistanceToBase();
        }
        return cachedBaseDistance;
    }

    float GetDistanceToBase()
    {
        if (baseHealth == null) return Mathf.Infinity;
        return Vector3.Distance(transform.position, GetClosestPointOnBase());
    }

    void EnterDeadState()
    {
        currentState = AIState.Dead;
        isWaiting = false;
        isAttacking = false;
        StopActiveAttackRoutine();

        if (agent != null && agent.enabled)
        {
            if (agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            agent.enabled = false;
        }
    }

    void StopActiveAttackRoutine()
    {
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }
        isAttacking = false;
    }

    void HandlePatrolState()
    {
        if (isFinishedPatrol)
        {
            if (baseHealth != null && !baseHealth.isDestroyed)
            {
                agent.isStopped = false;

                // 只在「沒有路徑」或「目標點明顯改變」時才重新指定目的地。
                // 重複對同一個目標 SetDestination 會讓路徑每次都重算，Scene 裡的路線會一閃一閃。
                if (Time.time >= nextBaseRepathTime)
                {
                    nextBaseRepathTime = Time.time + 0.5f;
                    Vector3 baseTarget = GetBaseNavTarget();
                    bool needRepath = !agent.hasPath && !agent.pathPending;
                    if (!needRepath && (agent.destination - baseTarget).sqrMagnitude > 1f)
                        needRepath = true;
                    if (needRepath)
                        agent.SetDestination(baseTarget);
                }

                CheckStuckNearBase();
            }
            return;
        }

        if (waypoints == null || waypoints.Length == 0)
            return;

        // 抵達判斷：門檻至少要比 stoppingDistance 大一點，否則 agent 停在 stoppingDistance 就永遠到不了
        float arriveDist = Mathf.Max(arrivalThreshold, agent.stoppingDistance + 0.1f);

        // 用「殭屍實際位置與目標路線點的水平距離」判斷抵達，
        // 不再只看 remainingDistance（攻擊後路徑被清掉時它會是 0，會被誤判成已抵達而跳過路線點）
        Transform currentTarget = waypoints[Mathf.Clamp(currentIndex, 0, waypoints.Length - 1)];
        bool arrived = false;
        if (currentTarget != null && !agent.pathPending)
        {
            Vector3 p = transform.position;
            Vector3 t = GetWaypointPosition(currentIndex);
            p.y = 0f;
            t.y = 0f;
            arrived = Vector3.Distance(p, t) <= arriveDist;
        }

        // 卡住偵測：不在等待、路徑已算好、卻幾乎沒在移動超過 1 秒
        if (!isWaiting && !agent.pathPending && agent.velocity.magnitude < 0.1f)
        {
            stuckTimer += Time.deltaTime;
        }
        else
        {
            stuckTimer = 0f;
        }

        if (!arrived && stuckTimer >= 1f)
        {
            stuckTimer = 0f;

            Transform stuckTarget = waypoints[Mathf.Clamp(currentIndex, 0, waypoints.Length - 1)];
            if (stuckTarget != null)
            {
                Vector3 a = transform.position;
                Vector3 b = GetWaypointPosition(currentIndex);
                a.y = 0f;
                b.y = 0f;

                if (Vector3.Distance(a, b) <= arriveDist + crowdArriveExtraDistance)
                {
                    arrived = true;   // 已經在目標點附近只是停下來，視為抵達
                }
                else
                {
                    MoveToCurrentWaypoint(); // 離得遠，重新指定目的地
                    return;
                }
            }
        }

        if (arrived)
        {
            if (patrolMode == PatrolMode.StopAtEnd && currentIndex >= waypoints.Length - 1)
            {
                if (waitTimeAtPoint > 0f && !isWaiting)
                {
                    isWaiting = true;
                    waitTimer = 0f;
                }

                if (waitTimeAtPoint > 0f && waitTimer < waitTimeAtPoint)
                {
                    waitTimer += Time.deltaTime;
                    return;
                }

                StopAtFinalPoint();
                return;
            }

            if (waitTimeAtPoint > 0f)
            {
                if (!isWaiting)
                {
                    isWaiting = true;
                    waitTimer = 0f;
                }

                waitTimer += Time.deltaTime;
                if (waitTimer >= waitTimeAtPoint)
                {
                    isWaiting = false;
                    AdvanceWaypoint();
                    MoveToCurrentWaypoint();
                }
            }
            else
            {
                AdvanceWaypoint();
                MoveToCurrentWaypoint();
            }
        }
    }

    // 走完路線後卡住（走不到基地攻擊距離）時的保險：
    // 在基地附近就直接攻擊；離基地很遠則印出警告，提示 NavMesh 可能沒連到基地
    void CheckStuckNearBase()
    {
        bool notMoving = !agent.pathPending && agent.velocity.magnitude < 0.1f;
        baseStuckTimer = notMoving ? baseStuckTimer + Time.deltaTime : 0f;

        if (baseStuckTimer < 1.5f) return;
        baseStuckTimer = 0f;

        float dist = GetDistanceToBase();

        if (dist <= baseStuckAttackDistance)
        {
            forceAttackBase = true;
            SetState(AIState.AttackBase);
        }
        else if (!warnedBaseUnreachable)
        {
            warnedBaseUnreachable = true;
            Debug.LogWarning($"[Zombie] {name} 走完路線後停住，無法前往基地｜距離基地={dist:F1}m｜" +
                             $"pathStatus={agent.pathStatus}｜目標點={GetBaseNavTarget()}｜自己位置={transform.position}｜" +
                             "請檢查最後一個路徑點到基地之間 NavMesh 是否連通", this);
        }
    }

    void HandleChaseState()
    {
        if (player == null) return;

        agent.isStopped = false;

        // 不要每幀 SetDestination：隔一段時間、或玩家移動超過 1 公尺、或沒有路徑時才重算
        Vector3 target = player.position;
        bool playerMoved = (target - lastChaseTarget).sqrMagnitude > 1f;
        bool noPath = !agent.hasPath && !agent.pathPending;
        if (noPath || (Time.time >= nextChaseRepathTime && playerMoved))
        {
            nextChaseRepathTime = Time.time + chaseRepathInterval;
            lastChaseTarget = target;
            agent.SetDestination(target);
        }
    }

    void HandleAttackState()
    {
        agent.isStopped = true;
        if (agent.hasPath) agent.ResetPath();

        if (player != null)
        {
            Vector3 lookPos = new Vector3(player.position.x, transform.position.y, player.position.z);
            transform.LookAt(lookPos);
        }

        if (!isAttacking && Time.time - lastAttackTime >= attackCooldown)
        {
            attackCoroutine = StartCoroutine(AttackWithDelay());
        }
    }

    void HandleAttackBaseState()
    {
        agent.isStopped = true;
        if (agent.hasPath) agent.ResetPath();

        if (baseHealth != null)
        {
            Vector3 targetPos = GetClosestPointOnBase();
            Vector3 lookPos = new Vector3(targetPos.x, transform.position.y, targetPos.z);
            transform.LookAt(lookPos);
        }

        if (!isAttacking && Time.time - lastAttackTime >= attackCooldown)
        {
            attackCoroutine = StartCoroutine(AttackBaseWithDelay());
        }
    }

    // 給子類別的自訂攻擊流程使用：開始攻擊時傳 true，攻擊結束時傳 false（會開始計算冷卻）
    protected void SetAttackState(bool attacking)
    {
        isAttacking = attacking;
        if (!attacking)
        {
            attackCoroutine = null;
            lastAttackTime = Time.time;
        }
    }

    // ---------------- 音效（GameSounds 有指定才會播） ----------------

    private float nextGroanTime = -1f;

    /// <summary>平常每隔一段隨機時間發出呻吟／低吼</summary>
    private void UpdateGroan()
    {
        GameSounds s = GameAudio.Sounds;
        if (s == null || s.zombieGroans == null || s.zombieGroans.Length == 0) return;

        if (nextGroanTime < 0f)
        {
            // 第一次：隨機錯開，一大群殭屍同時出生時才不會一起叫
            nextGroanTime = Time.time + Random.Range(0f, s.groanInterval.y);
            return;
        }
        if (Time.time < nextGroanTime) return;
        nextGroanTime = Time.time + Random.Range(s.groanInterval.x, Mathf.Max(s.groanInterval.x, s.groanInterval.y));
        GameAudio.PlayAt(GameAudio.Pick(s.zombieGroans), transform.position + Vector3.up * 5f, 0.7f);
    }

    /// <summary>近戰攻擊的叫聲（遠程殭屍覆寫了攻擊流程，不會播這個）</summary>
    protected void PlayAttackSound()
    {
        GameSounds s = GameAudio.Sounds;
        if (s != null) GameAudio.PlayAt(GameAudio.Pick(s.zombieAttack), transform.position + Vector3.up * 5f);
    }

    protected virtual IEnumerator AttackWithDelay()
    {
        isAttacking = true;
        if (animator != null) animator.SetTrigger("Attack");
        AttackStarted?.Invoke(true);
        PlayAttackSound();

        if (playerHealth == null && player != null)
        {
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        // 等動畫揮到打中的那一刻才扣血
        if (hitDelay > 0f) yield return new WaitForSeconds(hitDelay);

        bool inRange = hitDelay <= 0f ||
            (player != null && Vector3.Distance(transform.position, player.position) <= attackDistance * hitRangeTolerance);
        bool alive = zombieHealth == null || !zombieHealth.isDead;
        if (alive) AttackLanded?.Invoke(true);

        if (alive && inRange && playerHealth != null && !playerHealth.isDead)
        {
            playerHealth.TakeDamage(damage, transform.position);
        }

        yield return new WaitForSeconds(Mathf.Max(0f, attackDelay - hitDelay));

        isAttacking = false;
        attackCoroutine = null;
        lastAttackTime = Time.time;
    }

    protected virtual IEnumerator AttackBaseWithDelay()
    {
        isAttacking = true;
        if (animator != null) animator.SetTrigger("Attack");
        AttackStarted?.Invoke(false);
        PlayAttackSound();

        // 等動畫揮到打中的那一刻才扣血
        if (hitDelay > 0f) yield return new WaitForSeconds(hitDelay);

        bool alive = zombieHealth == null || !zombieHealth.isDead;
        if (alive) AttackLanded?.Invoke(false);
        if (alive && baseHealth != null && !baseHealth.isDestroyed)
        {
            baseHealth.TakeDamage(baseDamage);
        }

        yield return new WaitForSeconds(Mathf.Max(0f, attackDelay - hitDelay));

        isAttacking = false;
        attackCoroutine = null;
        lastAttackTime = Time.time;
    }

    void AdvanceWaypoint()
    {
        if (waypoints.Length <= 1) return;

        if (patrolMode == PatrolMode.Loop)
        {
            currentIndex = (currentIndex + 1) % waypoints.Length;
        }
        else if (patrolMode == PatrolMode.PingPong)
        {
            if (currentIndex == waypoints.Length - 1)
                direction = -1;
            else if (currentIndex == 0)
                direction = 1;

            currentIndex += direction;
        }
        else if (patrolMode == PatrolMode.StopAtEnd)
        {
            if (currentIndex < waypoints.Length - 1)
            {
                currentIndex++;
            }
        }
    }

    void MoveToCurrentWaypoint()
    {
        if (waypoints == null || waypoints.Length == 0) return;

        currentIndex = Mathf.Clamp(currentIndex, 0, waypoints.Length - 1);
        Transform target = waypoints[currentIndex];
        if (target != null)
        {
            agent.isStopped = false;
            agent.SetDestination(GetWaypointPosition(currentIndex));
        }
    }

    // 取得這隻殭屍在某個路線點的目標位置：路線點加上固定的隨機偏移（每個點只抽一次）
    Vector3 GetWaypointPosition(int index)
    {
        Vector3 basePos = waypoints[index].position;

        if (waypointRandomRadius <= 0f) return basePos;

        if (waypointOffsets == null || waypointOffsets.Length != waypoints.Length)
        {
            waypointOffsets = new Vector3[waypoints.Length];
            waypointOffsetReady = new bool[waypoints.Length];
        }

        if (!waypointOffsetReady[index])
        {
            Vector2 r = Random.insideUnitCircle * waypointRandomRadius;
            Vector3 candidate = basePos + new Vector3(r.x, 0f, r.y);

            // 偏移後的點要在 NavMesh 上，否則退回原本的路線點
            NavMeshHit hit;
            if (NavMesh.SamplePosition(candidate, out hit, waypointRandomRadius + 1f, NavMesh.AllAreas))
            {
                waypointOffsets[index] = hit.position - basePos;
            }
            else
            {
                waypointOffsets[index] = Vector3.zero;
            }
            waypointOffsetReady[index] = true;
        }

        return basePos + waypointOffsets[index];
    }

    void StopAtFinalPoint()
    {
        isFinishedPatrol = true;
        isWaiting = false;

        if (baseHealth != null && !baseHealth.isDestroyed)
        {
            if (GetDistanceToBase() <= GetBaseAttackRange())
            {
                SetState(AIState.AttackBase);
            }
            else
            {
                SetState(AIState.Patrol);
                agent.SetDestination(GetBaseNavTarget());
            }
        }
        else
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }
        private bool hasScaled = false;

    public void ApplyLevelScaling(ZombieStatMultiplier mult)
    {
        if (hasScaled) return;
        hasScaled = true;

        damage = Mathf.Max(1, Mathf.RoundToInt(damage * mult.damageMultiplier));
        baseDamage = Mathf.Max(1, Mathf.RoundToInt(baseDamage * mult.damageMultiplier));
        patrolSpeed *= mult.speedMultiplier;
        chaseSpeed *= mult.speedMultiplier;

        if (agent != null)
        {
            agent.acceleration *= mult.speedMultiplier;
            ApplySpeedForState(currentState);
        }

        OnApplyLevelScaling(mult);
    }

    protected virtual void OnApplyLevelScaling(ZombieStatMultiplier mult) { }

}
