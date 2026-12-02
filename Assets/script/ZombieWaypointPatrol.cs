using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class ZombieWaypointPatrol : MonoBehaviour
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

    [Header("Movement Speed")]
    public float patrolSpeed = 1.5f;  // 走固定路線／前往基地時的速度
    public float chaseSpeed = 4.0f;   // 追擊玩家時的速度

    [Header("Attack Settings")]
    public int damage = 10;
    public float attackCooldown = 2f;
    public float attackDelay = 1.5f;
    private float lastAttackTime;
    private bool isAttacking = false;
    private Coroutine attackCoroutine;

    [Header("Waypoint Settings")]
    public Transform[] waypoints;
    public PatrolMode patrolMode = PatrolMode.StopAtEnd;
    public float arrivalThreshold = 0.5f;
    public float waitTimeAtPoint = 0.5f;

    [Header("Animation")]
    [Tooltip("殭屍模型上的 Animator（留空會自動從子物件尋找）。需包含 Float 參數 Speed、Trigger 參數 Attack")]
    public Animator animator;

    [Header("Current State (Read Only / Debug)")]
    public AIState currentState = AIState.Patrol;

    private NavMeshAgent agent;
    private PlayerHealth playerHealth;
    private ZombieHealth zombieHealth;
    private Collider baseCollider;
    private int currentIndex = 0;
    private int direction = 1;
    private float waitTimer = 0f;
    private bool isWaiting = false;
    private bool isFinishedPatrol = false;
    private float stuckTimer = 0f;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        zombieHealth = GetComponent<ZombieHealth>();
        lastAttackTime = -attackCooldown;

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
            baseCollider = baseHealth.GetComponentInChildren<Collider>();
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
        currentIndex = 0;
        direction = 1;
        isWaiting = false;
        waitTimer = 0f;
        isFinishedPatrol = false;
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
                             GetDistanceToBase() <= GetBaseAttackRange();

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
                if (distToPlayer <= attackDistance)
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
                if (!isAttacking && distToPlayer > attackDistance)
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
                agent.SetDestination(GetClosestPointOnBase());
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

    Vector3 GetClosestPointOnBase()
    {
        if (baseCollider != null)
        {
            return baseCollider.ClosestPoint(transform.position);
        }
        return baseHealth.transform.position;
    }

    // 有效的基地攻擊距離：至少要比 agent 能走到的最近距離（stoppingDistance + 半徑）大一點，
    // 否則殭屍被 NavMesh 擋在基地外停下時，永遠進不了攻擊範圍
    float GetBaseAttackRange()
    {
        float minRange = agent != null ? agent.stoppingDistance + agent.radius + 1f : 0f;
        return Mathf.Max(baseAttackDistance, minRange);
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
                agent.SetDestination(GetClosestPointOnBase());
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
            Vector3 t = currentTarget.position;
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
                Vector3 b = stuckTarget.position;
                a.y = 0f;
                b.y = 0f;

                if (Vector3.Distance(a, b) <= arriveDist + 2f)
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

    void HandleChaseState()
    {
        if (player == null) return;

        agent.isStopped = false;
        agent.SetDestination(player.position);
    }

    void HandleAttackState()
    {
        agent.isStopped = true;
        agent.ResetPath();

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
        agent.ResetPath();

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

    private IEnumerator AttackWithDelay()
    {
        isAttacking = true;
        if (animator != null) animator.SetTrigger("Attack");

        if (playerHealth == null && player != null)
        {
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        if (playerHealth != null && !playerHealth.isDead)
        {
            playerHealth.TakeDamage(damage);
            Debug.Log($"{gameObject.name} dealt {damage} damage to player! Current HP: {playerHealth.currentHealth}");
        }

        yield return new WaitForSeconds(attackDelay);

        isAttacking = false;
        attackCoroutine = null;
        lastAttackTime = Time.time;
    }

    private IEnumerator AttackBaseWithDelay()
    {
        isAttacking = true;
        if (animator != null) animator.SetTrigger("Attack");

        if (baseHealth != null && !baseHealth.isDestroyed)
        {
            baseHealth.TakeDamage(baseDamage);
            Debug.Log($"{gameObject.name} 攻擊基地造成 {baseDamage} 點傷害！基地剩餘血量: {baseHealth.currentHealth}");
        }

        yield return new WaitForSeconds(attackDelay);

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
            agent.SetDestination(target.position);
        }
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
                agent.SetDestination(GetClosestPointOnBase());
            }
        }
        else
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }
}