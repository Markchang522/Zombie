using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 榴彈砲塔：自動鎖定射程內最近的殭屍，朝目標位置發射拋物線榴彈，落地時造成範圍爆炸傷害。
/// </summary>
namespace Mythmatic.TurretSystem
{
    public class MortarTurret : MonoBehaviour
    {
        #region Turret Movement
        [Header("================ TURRET MOVEMENT ================")]
        [Tooltip("底座左右旋轉速度（度 / 秒）")]
        [Range(0, 720)]
        [SerializeField] private float baseRotationSpeed = 150f;

        [Tooltip("水平瞄準誤差在幾度內可以開火")]
        [Range(0.5f, 30f)]
        [SerializeField] private float fireAngleTolerance = 6f;
        #endregion

        #region Target Detection
        [Space(20)]
        [Header("================ TARGET DETECTION ================")]
        [Tooltip("最大攻擊射程")]
        [Range(5f, 250f)]
        [SerializeField] private float attackRange = 110f;

        [Tooltip("最小安全射程（太近的目標不射擊）")]
        [Range(0f, 30f)]
        [SerializeField] private float minRange = 5f;
        #endregion

        #region Combat Settings
        [Space(20)]
        [Header("================== COMBAT (Mortar Shell) ===================")]
        [Tooltip("砲口發射點（muzzle_node）")]
        [SerializeField] private Transform muzzlePoint;

        [Tooltip("沒有設定 Muzzle Point 時的預設砲口高度")]
        [SerializeField] private float defaultMuzzleHeight = 2.8f;

        [Tooltip("榴彈 Prefab（必須掛有 MortarShell 腳本）")]
        [SerializeField] private GameObject shellPrefab;

        [Tooltip("每秒發射次數（例如 0.5 = 每 2 秒一發）")]
        [Range(0.1f, 10f)]
        [SerializeField] private float fireRate = 0.5f;

        [Tooltip("爆炸中心最大傷害")]
        [SerializeField] private int explosionDamage = 80;

        [Tooltip("爆炸範圍半徑（公尺）")]
        [Range(1f, 30f)]
        [SerializeField] private float explosionRadius = 8f;

        [Tooltip("拋物線最高抬升高度（公尺）")]
        [Range(1f, 50f)]
        [SerializeField] private float arcHeight = 12f;

        [Tooltip("砲彈水平飛行速度（公尺 / 秒）")]
        [Range(5f, 100f)]
        [SerializeField] private float shellSpeed = 30f;

        [Tooltip("落點隨機散布半徑（0 = 精準命中目標腳下）")]
        [Range(0f, 10f)]
        [SerializeField] private float impactSpreadRadius = 1.0f;

        [Tooltip("開火時在 Console 印出除錯訊息")]
        [SerializeField] private bool logDebug = true;
        #endregion

        #region Effects & Animation
        [Space(20)]
        [Header("================== EFFECTS & ANIMATION ==================")]
        [SerializeField] private GameObject muzzleFlashPrefab;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip shootSound;
        [Tooltip("發射聲音量（1 = 原本大小）")]
        [Range(0f, 1f)] [SerializeField] private float shootVolume = 0.3f;

        [SerializeField] private Animator animator;
        [Range(0.1f, 10f)]
        public float animationSpeed = 1f;
        #endregion

        private GameObject enemy;
        private ZombieHealth enemyHealth;
        private float nextFireTime = 0f;
        private float nextSearchTime = 0f;
        private bool isFiring = false;

        private void Start()
        {
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        private void AcquireTarget()
        {
            ZombieHealth best = null;
            float bestDist = attackRange;

            List<ZombieHealth> zombies = ZombieHealth.All;
            foreach (ZombieHealth z in zombies)
            {
                if (z == null || z.isDead) continue;

                float d = Vector3.Distance(transform.position, z.transform.position);
                if (d >= minRange && d <= bestDist)
                {
                    bestDist = d;
                    best = z;
                }
            }

            enemyHealth = best;
            enemy = best != null ? best.gameObject : null;
        }

        private bool IsTargetValid()
        {
            if (enemy == null || enemyHealth == null || enemyHealth.isDead) return false;
            float d = Vector3.Distance(transform.position, enemy.transform.position);
            return d >= minRange && d <= attackRange;
        }

        private void Update()
        {
            if (!IsTargetValid())
            {
                enemy = null;
                enemyHealth = null;

                if (Time.time >= nextSearchTime)
                {
                    nextSearchTime = Time.time + 0.2f;
                    AcquireTarget();
                }
            }

            if (enemy == null)
            {
                UpdateFiringState(false);
                return;
            }

            Vector3 flatDirection = enemy.transform.position - transform.position;
            flatDirection.y = 0f;

            if (flatDirection.sqrMagnitude < 0.0001f)
            {
                UpdateFiringState(false);
                return;
            }

            Quaternion targetRotation = Quaternion.LookRotation(flatDirection.normalized, Vector3.up);
            float baseError = Quaternion.Angle(transform.rotation, targetRotation);

            if (baseError > 0.01f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    baseRotationSpeed * Time.deltaTime
                );
            }

            bool readyToFire = baseError <= fireAngleTolerance;

            if (readyToFire && Time.time >= nextFireTime)
            {
                FireMortar();
                UpdateFiringState(true);
            }
            else if (!readyToFire)
            {
                UpdateFiringState(false);
            }
        }

        private void UpdateFiringState(bool firing)
        {
            if (isFiring != firing)
            {
                isFiring = firing;
                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    animator.SetBool("Attack", firing);
                    animator.speed = animationSpeed;
                }
            }
        }

        private void FireMortar()
        {
            if (shellPrefab == null)
            {
                Debug.LogWarning($"[MortarTurret] {name} 尚未指定 Shell Prefab，無法發射榴彈！", this);
                nextFireTime = Time.time + (1f / fireRate);
                return;
            }

            Vector3 origin = muzzlePoint != null
                ? muzzlePoint.position
                : transform.position + Vector3.up * defaultMuzzleHeight;

            Vector3 targetPos = enemy.transform.position;
            if (impactSpreadRadius > 0f)
            {
                Vector2 rnd = Random.insideUnitCircle * impactSpreadRadius;
                targetPos += new Vector3(rnd.x, 0f, rnd.y);
            }

            GameObject shellObj = Instantiate(shellPrefab, origin, Quaternion.LookRotation(transform.forward));
            MortarShell shell = shellObj.GetComponent<MortarShell>();
            if (shell == null)
            {
                shell = shellObj.AddComponent<MortarShell>();
            }
            shell.Launch(origin, targetPos, arcHeight, shellSpeed, explosionDamage, explosionRadius, logDebug);

            if (muzzleFlashPrefab != null)
            {
                GameObject flash = Instantiate(muzzleFlashPrefab, origin, Quaternion.LookRotation(transform.forward));
                Destroy(flash, 1.5f);
            }

            // 發射聲：Prefab 有指定就用自己的，沒有就用 GameSounds 的
            AudioClip fireClip = shootSound != null ? shootSound : (GameAudio.Sounds != null ? GameAudio.Sounds.turretMortarFire : null);
            if (fireClip != null)
            {
                if (audioSource != null) audioSource.PlayOneShot(fireClip, shootVolume);
                else GameAudio.PlayAt(fireClip, transform.position, shootVolume);
            }

            if (logDebug)
            {
                Debug.Log($"[MortarTurret] {name} 朝 {enemy.name} 發射榴彈，預計落點 {targetPos}", this);
            }

            nextFireTime = Time.time + (1f / fireRate);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = Color.red;
            DrawWireDisc(transform.position, attackRange);
            if (minRange > 0f)
            {
                Gizmos.color = Color.cyan;
                DrawWireDisc(transform.position, minRange);
            }
        }

        private void DrawWireDisc(Vector3 center, float radius)
        {
            int segments = 32;
            Vector3 prev = center + Vector3.forward * radius;
            for (int i = 1; i <= segments; i++)
            {
                float a = i * 2f * Mathf.PI / segments;
                Vector3 next = center + new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }
#endif
    }
}
