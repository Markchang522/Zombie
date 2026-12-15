using System.Collections;
using System.Linq;
using UnityEngine;

/// <summary>
/// 遠程殭屍（zombie2）：巡邏、追擊、攻擊基地的流程沿用 ZombieWaypointPatrol，
/// 只把「近戰攻擊」改成「拿槍連射」。
/// 傷害沿用父類別的 Damage（每發打玩家）與 Base Damage（每發打基地）。
/// </summary>
public class ZombieGunner : ZombieWaypointPatrol
{
    [Header("Gun Settings（遠程攻擊）")]
    [Tooltip("槍口位置（子彈與火光從這裡射出）。留空則從殭屍身上 Muzzle Height 的高度射出")]
    public Transform muzzlePoint;
    [Tooltip("沒有設定槍口時，射擊起點離腳底的高度")]
    public float muzzleHeight = 14f;
    [Tooltip("每次攻擊連射幾發")]
    public int shotsPerBurst = 3;
    [Tooltip("連射時每發的間隔（秒）")]
    public float timeBetweenShots = 0.2f;
    [Tooltip("觸發攻擊動畫後，等多久才開第一槍（配合舉槍動作）")]
    public float aimTime = 0.4f;
    [Tooltip("射擊散布角度（度）。越大越容易打偏，0 = 百發百中")]
    [Range(0f, 15f)]
    public float spreadAngle = 3f;
    [Tooltip("子彈最遠距離")]
    public float fireRange = 150f;
    [Tooltip("瞄準玩家時，瞄準點相對玩家中心的高度")]
    public float targetHeightOffset = 0f;
    [Tooltip("子彈可以打到的圖層")]
    public LayerMask hitMask = ~0;
    [Tooltip("勾選：要看得到玩家才會開槍，被牆、房子擋住會繼續走近")]
    public bool requireLineOfSight = true;

    [Header("Gun Effects（全部可選）")]
    public GameObject muzzleFlashPrefab;
    public GameObject impactEffectPrefab;
    [Tooltip("開槍時槍口閃一下光")]
    public bool useMuzzleLight = true;
    public Color muzzleLightColor = new Color(1f, 0.75f, 0.35f, 1f);
    public bool showTracer = true;
    public Color tracerColor = new Color(1f, 0.5f, 0.3f, 1f);
    public float tracerWidth = 0.15f;
    public float tracerDuration = 0.05f;
    public AudioSource audioSource;
    public AudioClip shootSound;

    private float nextSightCheckTime = 0f;
    private bool canSeePlayer = false;
    private Light muzzleLight;
    private static Material tracerMaterial;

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
        BeginBurst();
        yield return new WaitForSeconds(aimTime);

        for (int i = 0; i < shotsPerBurst; i++)
        {
            // 被打死時元件會被關掉，但協程不會自動停，要自己檢查
            if (!isActiveAndEnabled) break;
            if (player == null || (playerHealth != null && playerHealth.isDead)) break;

            FireShot(GetPlayerAimPoint(), true);
            if (i < shotsPerBurst - 1) yield return new WaitForSeconds(timeBetweenShots);
        }

        yield return EndBurst();
    }

    protected override IEnumerator AttackBaseWithDelay()
    {
        BeginBurst();
        yield return new WaitForSeconds(aimTime);

        for (int i = 0; i < shotsPerBurst; i++)
        {
            if (!isActiveAndEnabled) break;
            if (baseHealth == null || baseHealth.isDestroyed) break;

            FireShot(GetClosestPointOnBase() + Vector3.up * 2f, false);
            if (i < shotsPerBurst - 1) yield return new WaitForSeconds(timeBetweenShots);
        }

        yield return EndBurst();
    }

    private void BeginBurst()
    {
        SetAttackState(true);
        if (animator != null) animator.SetTrigger("Attack");
    }

    private IEnumerator EndBurst()
    {
        // 父類別的 Attack Delay 當作打完一輪後的收槍時間
        yield return new WaitForSeconds(attackDelay);
        SetAttackState(false);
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
        RaycastHit hit;
        if (!TryGetFirstHit(origin, toTarget.normalized, toTarget.magnitude + 1f, out hit))
        {
            return true; // 中間什麼都沒有
        }
        return hit.collider.GetComponentInParent<PlayerHealth>() != null;
    }

    // 取射線上最近、不是自己也不是其他殭屍的碰撞體（子彈會穿過殭屍群，不會被同伴擋住）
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

    private void FireShot(Vector3 target, bool shootingPlayer)
    {
        Vector3 origin = GetMuzzlePosition();
        Vector3 direction = target - origin;
        direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;

        if (spreadAngle > 0f)
        {
            Vector3 offset = Random.insideUnitSphere * Mathf.Tan(spreadAngle * Mathf.Deg2Rad);
            direction = (direction + offset).normalized;
        }

        Vector3 endPoint = origin + direction * fireRange;
        RaycastHit hit;
        if (TryGetFirstHit(origin, direction, fireRange, out hit))
        {
            endPoint = hit.point;

            PlayerHealth hitPlayer = hit.collider.GetComponentInParent<PlayerHealth>();
            if (hitPlayer != null && !hitPlayer.isDead)
            {
                hitPlayer.TakeDamage(damage, transform.position);
            }

            if (impactEffectPrefab != null)
            {
                GameObject fx = Instantiate(impactEffectPrefab, hit.point, Quaternion.LookRotation(hit.normal));
                Destroy(fx, 2f);
            }
        }

        // 打基地不看有沒有打中碰撞體（基地圍牆常常很薄或在地形裡），每發固定扣血
        if (!shootingPlayer && baseHealth != null && !baseHealth.isDestroyed)
        {
            baseHealth.TakeDamage(baseDamage);
        }

        PlayShotEffects(origin, direction, endPoint);
    }

    private void PlayShotEffects(Vector3 origin, Vector3 direction, Vector3 endPoint)
    {
        if (muzzleFlashPrefab != null)
        {
            GameObject flash = Instantiate(muzzleFlashPrefab, origin, Quaternion.LookRotation(direction));
            Destroy(flash, 1f);
        }

        if (useMuzzleLight)
        {
            if (muzzleLight == null)
            {
                GameObject lightObj = new GameObject("MuzzleLight");
                lightObj.transform.SetParent(muzzlePoint != null ? muzzlePoint : transform, false);
                muzzleLight = lightObj.AddComponent<Light>();
                muzzleLight.type = LightType.Point;
                muzzleLight.range = 15f;
                muzzleLight.intensity = 8f;
                muzzleLight.color = muzzleLightColor;
                muzzleLight.shadows = LightShadows.None;
            }
            muzzleLight.transform.position = origin;
            muzzleLight.enabled = true;
            CancelInvoke(nameof(HideMuzzleLight));
            Invoke(nameof(HideMuzzleLight), 0.05f);
        }

        if (showTracer)
        {
            DrawTracer(origin, endPoint);
        }

        if (audioSource != null && shootSound != null)
        {
            audioSource.PlayOneShot(shootSound);
        }
    }

    private void HideMuzzleLight()
    {
        if (muzzleLight != null) muzzleLight.enabled = false;
    }

    private void DrawTracer(Vector3 from, Vector3 to)
    {
        GameObject tracer = new GameObject("ZombieTracer");
        LineRenderer lr = tracer.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        lr.startWidth = tracerWidth;
        lr.endWidth = tracerWidth;
        lr.startColor = tracerColor;
        lr.endColor = tracerColor;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;

        if (tracerMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null) tracerMaterial = new Material(shader);
        }
        if (tracerMaterial != null) lr.material = tracerMaterial;

        Destroy(tracer, tracerDuration);
    }
}
