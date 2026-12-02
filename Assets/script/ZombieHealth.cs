using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Collider))]
public class ZombieHealth : MonoBehaviour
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
    }

    public void TakeDamage(int damageAmount)
    {
        if (isDead || damageAmount <= 0) return;

        currentHealth -= damageAmount;

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            Die();
        }
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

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
        if (MoneyManager.Instance != null)
        {
            MoneyManager.Instance.AddMoney(moneyReward);
        }

        this.enabled = false;
        Destroy(gameObject, destroyDelay);
    }
}