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
    public int moneyReward = 50; // 新增：打倒這隻殭屍獲得的金錢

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

        // 之後可在此觸發死亡動畫

        if (agent != null)
        {
            agent.isStopped = true;
            agent.ResetPath();
            agent.enabled = false;
        }

        if (zombieCollider != null)
        {
            zombieCollider.enabled = false;
        }

        if (waypointPatrol != null)
        {
            waypointPatrol.enabled = false;
        }

        // 新增：打倒殭屍時增加金錢
        if (MoneyManager.Instance != null)
        {
            MoneyManager.Instance.AddMoney(moneyReward);
        }

        this.enabled = false;
        Destroy(gameObject, 2f);
    }
}