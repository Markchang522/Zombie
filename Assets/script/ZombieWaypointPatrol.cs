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
        Patrol,     // 沿路徑移動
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

    [Header("Attack Settings")]
    public int damage = 10;
    public float attackCooldown = 2f;
    public float attackDelay = 1.5f;
    private float lastAttackTime;
    private bool isAttacking = false;

    [Header("Waypoint Settings")]
    public Transform[] waypoints;
    public PatrolMode patrolMode = PatrolMode.StopAtEnd;
    public float arrivalThreshold = 0.5f;
    public float waitTimeAtPoint = 0.5f;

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

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        zombieHealth = GetComponent<ZombieHealth>();
        lastAttackTime = -attackCooldown;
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
        currentState = AIState.Patrol;

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            if (agent.isOnNavMesh && waypoints != null && waypoints.Length > 0)
            {
                MoveToCurrentWaypoint();
            }
        }
    }

    void Update()
    {
        if (zombieHealth != null && zombieHealth.isDead)
        {
            currentState = AIState.Dead;
            isAttacking = false;
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            return;
        }

        if (agent == null || !agent.enabled || !agent.isOnNavMesh)
            return;

        if (playerHealth != null && playerHealth.isDead)
        {
            agent.isStopped = true;
            agent.ResetPath();
            return;
        }

        UpdateStateTransitions();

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

    void UpdateStateTransitions()
    {
        float distToPlayer = player != null ? Vector3.Distance(transform.position, player.position) : Mathf.Infinity;
        bool canAttackBase = baseHealth != null && !baseHealth.isDestroyed && GetDistanceToBase() <= baseAttackDistance;

        if (currentState == AIState.Patrol)
        {
            if (distToPlayer <= chaseDistance)
            {
                currentState = AIState.Chase;
                isWaiting = false;
                agent.isStopped = false;
            }
            else if (canAttackBase)
            {
                currentState = AIState.AttackBase;
                isWaiting = false;
            }
        }
        else if (currentState == AIState.Chase)
        {
            if (distToPlayer <= attackDistance)
            {
                currentState = AIState.Attack;
            }
            else if (distToPlayer > chaseDistance * loseChaseMultiplier)
            {
                currentState = canAttackBase ? AIState.AttackBase : AIState.Patrol;
                agent.isStopped = false;
                if (currentState == AIState.Patrol && !isFinishedPatrol)
                {
                    MoveToCurrentWaypoint();
                }
            }
        }
        else if (currentState == AIState.Attack)
        {
            if (!isAttacking && distToPlayer > attackDistance)
            {
                currentState = AIState.Chase;
                agent.isStopped = false;
            }
        }
        else if (currentState == AIState.AttackBase)
        {
            if (!isAttacking && distToPlayer <= chaseDistance)
            {
                currentState = AIState.Chase;
                agent.isStopped = false;
            }
            else if (!isAttacking && !canAttackBase)
            {
                currentState = AIState.Patrol;
                agent.isStopped = false;
            }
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

    float GetDistanceToBase()
    {
        if (baseHealth == null) return Mathf.Infinity;
        return Vector3.Distance(transform.position, GetClosestPointOnBase());
    }

    void HandlePatrolState()
    {
        // 新增：走完路線終點後，如果基地還沒被摧毀，自動繼續往基地圍牆走過去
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

        if (!agent.pathPending && agent.remainingDistance <= arrivalThreshold)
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
            StartCoroutine(AttackWithDelay());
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
            StartCoroutine(AttackBaseWithDelay());
        }
    }

    private IEnumerator AttackWithDelay()
    {
        isAttacking = true;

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
        lastAttackTime = Time.time;
    }

    private IEnumerator AttackBaseWithDelay()
    {
        isAttacking = true;

        if (baseHealth != null && !baseHealth.isDestroyed)
        {
            baseHealth.TakeDamage(baseDamage);
            Debug.Log($"{gameObject.name} 攻擊基地造成 {baseDamage} 點傷害！基地剩餘血量: {baseHealth.currentHealth}");
        }

        yield return new WaitForSeconds(attackDelay);

        isAttacking = false;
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
            if (GetDistanceToBase() <= baseAttackDistance)
            {
                agent.isStopped = true;
                agent.ResetPath();
                currentState = AIState.AttackBase;
            }
            else
            {
                agent.isStopped = false;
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