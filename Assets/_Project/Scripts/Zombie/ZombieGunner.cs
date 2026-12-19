using System.Linq;
using System.Collections;
using UnityEngine;

/// <summary>
/// 遠程殭屍（zombie2）：巡邏、追擊、攻擊基地的流程沿用 ZombieWaypointPatrol，
/// 只把「近戰攻擊」改成「丟石頭」。石頭沿拋物線飛向丟出當下的位置，玩家移動就能閃開。
/// 傷害 = 父類別的 Damage（打玩家）／Base Damage（打基地）× Damage Multiplier。
/// （類別名稱保留 ZombieGunner，場景和 Prefab 的設定才不會掉）
/// </summary>
public class ZombieGunner : ZombieWaypointPatrol
{
    [Header("Rock Throw（丟石頭）")]
    [Tooltip("石頭出手的位置（手的位置）。留空則從殭屍身上 Muzzle Height 的高度丟出")]
    public Transform muzzlePoint;
    [Tooltip("沒有設定出手位置時，石頭離腳底的高度")]
    public float muzzleHeight = 14f;
    [Tooltip("每次攻擊丟幾顆石頭")]
    [Min(1)] public int rocksPerAttack = 1;
    [Tooltip("一次丟多顆時，每顆的間隔（秒）")]
    public float timeBetweenRocks = 0.35f;
    [Tooltip("觸發攻擊動畫後，等多久才出手（配合揮手動作）")]
    public float aimTime = 0.4f;
    [Tooltip("石頭飛行速度（每秒水平前進多遠）")]
    public float rockSpeed = 70f;
    [Tooltip("拋物線高度佔距離的比例（越大丟得越高）")]
    [Range(0f, 0.6f)] public float arcHeightRatio = 0.2f;
    [Tooltip("石頭半徑")]
    public float rockRadius = 1.5f;
    [Tooltip("落點隨機偏移（以石頭半徑為單位），0 = 每顆都丟向正中間")]
    public float aimInaccuracy = 1.5f;
    [Tooltip("石頭傷害倍率（乘上 Damage / Base Damage）。原本連射 3 發，改成丟 1 顆所以預設 3 倍")]
    public float damageMultiplier = 3f;
    [Tooltip("最遠丟多遠")]
    public float fireRange = 150f;
    [Tooltip("瞄準玩家時，瞄準點相對玩家中心的高度")]
    public float targetHeightOffset = 0f;
    [Tooltip("石頭可以撞到的圖層")]
    public LayerMask hitMask = ~0;
    [Tooltip("勾選：要看得到玩家才會丟，被牆、房子擋住會繼續走近")]
    public bool requireLineOfSight = true;

    [Header("Model（模型）")]
    [Tooltip("勾選：把手上的槍模型（名稱為 Gun 的子物件）藏起來")]
    public bool hideGunModel = true;

    [Header("Sound（可選）")]
    public AudioSource audioSource;
    [Tooltip("丟出石頭時的聲音（例如揮動的風聲），留空不播")]
    public AudioClip throwSound;

    private float nextSightCheckTime = 0f;
    private bool canSeePlayer = false;

    // 父類別的 Awake / Start 是 private，這裡不能再寫同名方法，所以用 OnEnable 藏槍
    void OnEnable()
    {
        if (!hideGunModel) return;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == "Gun") t.gameObject.SetActive(false);
    }

    // 遠程殭屍：距離夠近，而且（需要的話）看得到玩家，才進入攻擊
    protected override bool IsInAttackRange(float distToPlayer)
    {
        if (distToPlayer > attackDistance) return false;
        if (!requireLineOfSight) return true;

        // 每 0.2 秒檢查一次視線，避免每幀都打射線
        if (Time.time >= nextSightCheckTime)
        {
            nextSightCheckTime = Time.time + 0.2f;
            canSeePlayer = HasLineOfSightToPlayer();
        }
        return canSeePlayer;
    }

    protected override IEnumerator AttackWithDelay()
    {
        BeginAttack();
        yield return new WaitForSeconds(aimTime);

        for (int i = 0; i < rocksPerAttack; i++)
        {
            // 被打死時元件會被關掉，但協程不會自動停，要自己檢查
            if (!isActiveAndEnabled) break;
            if (player == null || (playerHealth != null && playerHealth.isDead)) break;

            ThrowRock(GetPlayerAimPoint(), null);
            if (i < rocksPerAttack - 1) yield return new WaitForSeconds(timeBetweenRocks);
        }

        yield return EndAttack();
    }

    protected override IEnumerator AttackBaseWithDelay()
    {
        BeginAttack();
        yield return new WaitForSeconds(aimTime);

        for (int i = 0; i < rocksPerAttack; i++)
        {
            if (!isActiveAndEnabled) break;
            if (baseHealth == null || baseHealth.isDestroyed) break;

            ThrowRock(GetClosestPointOnBase() + Vector3.up * 2f, baseHealth);
            if (i < rocksPerAttack - 1) yield return new WaitForSeconds(timeBetweenRocks);
        }

        yield return EndAttack();
    }

    private void BeginAttack()
    {
        SetAttackState(true);
        if (animator != null) animator.SetTrigger("Attack");
    }

    private IEnumerator EndAttack()
    {
        // 父類別的 Attack Delay 當作丟完後的收手時間
        yield return new WaitForSeconds(attackDelay);
        SetAttackState(false);
    }

    private void ThrowRock(Vector3 target, BaseHealth baseTarget)
    {
        Vector3 origin = GetMuzzlePosition();

        // 太遠就丟到最遠距離為止
        Vector3 toTarget = target - origin;
        if (toTarget.magnitude > fireRange) target = origin + toTarget.normalized * fireRange;

        // 落點隨機偏一點，不會每顆都正中
        if (aimInaccuracy > 0f)
        {
            Vector2 r = Random.insideUnitCircle * rockRadius * aimInaccuracy;
            target += new Vector3(r.x, 0f, r.y);
        }

        int toPlayer = baseTarget == null ? Mathf.RoundToInt(damage * damageMultiplier) : 0;
        int toBase = baseTarget != null ? Mathf.RoundToInt(baseDamage * damageMultiplier) : 0;

        RockProjectile.Throw(origin, target, rockSpeed, arcHeightRatio, rockRadius,
                             toPlayer, toBase, baseTarget, transform, hitMask);

        // 丟出的聲音：Prefab 自己有指定就用自己的，沒有就用 GameSounds 的
        AudioClip clip = throwSound != null ? throwSound : (GameAudio.Sounds != null ? GameAudio.Sounds.rockThrow : null);
        if (clip != null)
        {
            if (audioSource != null) audioSource.PlayOneShot(clip);
            else GameAudio.PlayAt(clip, origin);
        }
    }

    private Vector3 GetMuzzlePosition()
    {
        return muzzlePoint != null ? muzzlePoint.position : transform.position + Vector3.up * muzzleHeight;
    }

    private Vector3 GetPlayerAimPoint()
    {
        return player.position + Vector3.up * targetHeightOffset;
    }

    private bool HasLineOfSightToPlayer()
    {
        if (player == null) return false;

        Vector3 origin = GetMuzzlePosition();
        Vector3 toTarget = GetPlayerAimPoint() - origin;
        if (!TryGetFirstHit(origin, toTarget.normalized, toTarget.magnitude + 1f, out RaycastHit hit))
        {
            return true; // 中間什麼都沒有
        }
        return hit.collider.GetComponentInParent<PlayerHealth>() != null;
    }

    // 取射線上最近、不是自己也不是其他殭屍的碰撞體（同伴不會擋住視線）
    private bool TryGetFirstHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit result)
    {
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, hitMask, QueryTriggerInteraction.Ignore)
                                   .OrderBy(h => h.distance).ToArray();
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.collider.GetComponentInParent<ZombieHealth>() != null) continue;
            result = hit;
            return true;
        }
        result = default;
        return false;
    }
}
