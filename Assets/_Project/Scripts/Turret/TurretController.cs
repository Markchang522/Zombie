using UnityEngine;
using UnityEngine.Serialization;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 砲台：自動鎖定射程內最近的殭屍，只在水平面（左右）轉向瞄準，沒有上下仰角。
/// 用「射線」攻擊（與 ShootingController 相同的方式）。
/// </summary>
namespace Mythmatic.TurretSystem
{
    public class TurretController : MonoBehaviour
    {
        #region Turret Movement
        [Space(0)]
        [Header("================ TURRET MOVEMENT ================")]

        [Tooltip("底座左右旋轉速度（度 / 秒）")]
        [Range(0, 720)]
        [SerializeField] private float baseRotationSpeed = 180f;

        [Tooltip("水平瞄準誤差在幾度內就可以開火（殭屍一直在移動，不可能對到 0 度）")]
        [Range(0.5f, 30f)]
        [SerializeField] private float fireAngleTolerance = 5f;
        #endregion

        #region Enemy Detection
        [Space(30)]
        [Header("================ TARGET DETECTION ================")]

        [Tooltip("偵測與攻擊的最大距離（同時也是射線的最大射程）")]
        [Range(1f, 200f)]
        [SerializeField] private float attackRange = 30f;

        [Tooltip("射線瞄準點高度（殭屍的 pivot 在腳底，往上抬才會打到身體）")]
        [SerializeField] private float targetHeightOffset = 1f;
        #endregion

        #region Combat Settings
        [Space(30)]
        [Header("================== COMBAT (Raycast) ===================")]

        [Tooltip("射線發射點（砲口）。可放多個，每次開火會同時從每一個射出。留空則從砲台上方 Default Muzzle Height 的位置射出")]
        [FormerlySerializedAs("projectileSpawnPoints")]
        [SerializeField] private List<Transform> muzzlePoints = new List<Transform>();

        [Tooltip("沒有設定 Muzzle Points 時，射線起點離砲台底部的高度")]
        [SerializeField] private float defaultMuzzleHeight = 1.5f;

        [Tooltip("Shots per second per muzzle")]
        [Range(0.1f, 20f)]
        [SerializeField] private float fireRate = 1f;

        [Tooltip("每發造成的傷害")]
        [FormerlySerializedAs("projectileDamage")]
        [SerializeField] private int damagePerShot = 25;

        [Tooltip("射線可命中的圖層（砲台自己和玩家會自動略過）")]
        [SerializeField] private LayerMask hitMask = ~0;

        [Tooltip("勾選：射線與彈道保持水平，不會往下斜。砲口高度必須落在殭屍身體高度內（約 0.3 到 1.5 公尺）才打得到")]
        [SerializeField] private bool shootHorizontally = true;

        [Tooltip("射擊散布角度（0 = 百發百中）")]
        [Range(0f, 10f)]
        [SerializeField] private float spreadAngle = 0f;

        [Tooltip("開火時在 Console 印出除錯訊息（打到什麼、造成多少傷害）")]
        [SerializeField] private bool logDebug = true;
        #endregion

        #region Effects
        [Space(30)]
        [Header("================== EFFECTS（全部可選） ==================")]

        [Tooltip("開火時在砲口生成的特效（槍口火光）")]
        [SerializeField] private GameObject muzzleFlashPrefab;

        [Tooltip("勾選：槍口火光朝射線方向（會跟著瞄準點上下傾斜）。取消：沿砲台正面水平噴出")]
        [SerializeField] private bool flashFollowsShotDirection = false;

        [Tooltip("槍口火光的旋轉修正（度）。特效朝錯方向時調整，例如特效朝下就試 X = -90 或 90")]
        [SerializeField] private Vector3 muzzleFlashRotationOffset = Vector3.zero;

        [Tooltip("射線命中位置生成的特效")]
        [FormerlySerializedAs("explosionPrefab")]
        [SerializeField] private GameObject impactEffectPrefab;

        [Tooltip("是否顯示一條短暫的彈道線")]
        [SerializeField] private bool showTracer = true;
        [SerializeField] private Color tracerColor = new Color(1f, 0.85f, 0.3f, 1f);
        [SerializeField] private float tracerWidth = 0.05f;
        [SerializeField] private float tracerDuration = 0.05f;
        [Tooltip("彈道線材質（留空會嘗試使用內建的 Sprites/Default）")]
        [SerializeField] private Material tracerMaterial;

        [Tooltip("開火音效播放用的 AudioSource（可留空）")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip shootSound;
        [Tooltip("開火聲音量（1 = 原本大小）")]
        [Range(0f, 1f)] [SerializeField] private float shootVolume = 0.1f;
        #endregion

        #region Animation
        [Space(30)]
        [Header("================== ANIMATION ==================")]

        [SerializeField] private Animator animator;

        [Tooltip("Speed multiplier for attack animation")]
        [Range(0.1f, 10f)]
        public float animationSpeed = 1f;
        #endregion

        // Private tracking variables
        private GameObject enemy;
        private ZombieHealth enemyHealth;
        private float nextFireTime = 0f;
        private bool isFiring = false;
        private float nextSearchTime = 0f;
        private float nextDiagTime = 0f;
        private Material runtimeTracerMaterial;

        private Vector3 TargetPoint
        {
            get { return enemy.transform.position + Vector3.up * targetHeightOffset; }
        }

        private void Start()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }

            // 沒有手動指定 Animator 時，自動從自己或子物件尋找
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            if (animator == null)
            {
                Debug.LogWarning($"[Turret] {name} 找不到 Animator，攻擊動畫不會播放。", this);
            }
            else
            {
                if (animator.runtimeAnimatorController == null)
                {
                    Debug.LogWarning($"[Turret] {name} 的 Animator 沒有指定 Controller，攻擊動畫不會播放。", this);
                }
                else if (!HasAnimatorParameter("Attack", AnimatorControllerParameterType.Bool))
                {
                    Debug.LogWarning($"[Turret] {name} 的 Animator Controller 沒有名為 Attack 的 Bool 參數（名稱需完全一致）。", this);
                }
            }
        }

        private bool HasAnimatorParameter(string paramName, AnimatorControllerParameterType type)
        {
            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.name == paramName && p.type == type) return true;
            }
            return false;
        }

        // 找射程內最近的活殭屍
        private void AcquireTarget()
        {
            ZombieHealth best = null;
            float bestDist = attackRange;

            List<ZombieHealth> zombies = ZombieHealth.All;
            foreach (ZombieHealth z in zombies)
            {
                if (z == null || z.isDead) continue;

                float d = Vector3.Distance(transform.position, z.transform.position);
                if (d <= bestDist)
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
            return Vector3.Distance(transform.position, enemy.transform.position) <= attackRange;
        }

        private void Update()
        {
            // 目標失效（死亡、消失、跑出射程）時重新找；0.2 秒找一次避免每幀掃描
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

            // 只在水平面（忽略高度）轉向目標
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

            bool isReadyToFire = baseError <= fireAngleTolerance;

            if (isReadyToFire && Time.time >= nextFireTime)
            {
                Fire();
                UpdateFiringState(true);
            }
            else if (!isReadyToFire)
            {
                UpdateFiringState(false);

                // 除錯：已鎖定目標卻還沒對準時，每秒印一次水平誤差
                if (logDebug && Time.time >= nextDiagTime)
                {
                    nextDiagTime = Time.time + 1f;
                    Debug.Log($"[Turret] {name} 已鎖定 {enemy.name}，轉向中｜水平誤差={baseError:F1}°｜容許誤差={fireAngleTolerance}°", this);
                }
            }
        }

        private void UpdateFiringState(bool firing)
        {
            if (isFiring != firing)
            {
                isFiring = firing;
                if (logDebug) Debug.Log($"[Turret] {name} 攻擊動畫 Attack = {firing}", this);
                if (animator != null)
                {
                    animator.SetBool("Attack", firing);
                    animator.speed = animationSpeed;
                }
            }
        }

        // 從每個砲口各射出一條射線
        private void Fire()
        {
            if (muzzlePoints.Count == 0)
            {
                ShootRayFrom(transform.position + Vector3.up * defaultMuzzleHeight, transform.rotation, "預設砲口");
            }
            else
            {
                foreach (Transform muzzle in muzzlePoints)
                {
                    if (muzzle == null) continue;
                    ShootRayFrom(muzzle.position, muzzle.rotation, muzzle.name);
                }
            }

            // 開火聲：Prefab 有指定就用自己的，沒有就用 GameSounds 的
            AudioClip fireClip = shootSound != null ? shootSound : (GameAudio.Sounds != null ? GameAudio.Sounds.turretMachineGun : null);
            if (fireClip != null)
            {
                if (audioSource != null) audioSource.PlayOneShot(fireClip, shootVolume);
                else GameAudio.PlayAt(fireClip, transform.position, 0.7f * shootVolume);
            }

            nextFireTime = Time.time + (1f / fireRate);
        }

        private void ShootRayFrom(Vector3 origin, Quaternion muzzleRotation, string muzzleName)
        {
            // 射線直接朝目標點射出（砲管沒有上下轉動，但射線仍會精準打向目標身體）
            Vector3 direction = TargetPoint - origin;
            if (shootHorizontally)
            {
                direction.y = 0f; // 水平射擊：只取水平方向，彈道不會往下斜
            }
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;

            if (spreadAngle > 0f)
            {
                Vector3 offset = Random.insideUnitSphere * Mathf.Tan(spreadAngle * Mathf.Deg2Rad);
                direction = (direction + offset).normalized;
            }

            if (muzzleFlashPrefab != null)
            {
                // 預設沿砲台正面（水平）噴出；也可選擇跟隨射線方向
                Quaternion baseRotation = flashFollowsShotDirection
                    ? Quaternion.LookRotation(direction)
                    : Quaternion.LookRotation(transform.forward, Vector3.up);
                GameObject flash = Instantiate(muzzleFlashPrefab, origin, baseRotation * Quaternion.Euler(muzzleFlashRotationOffset));
                Destroy(flash, 1f);
            }

            Vector3 endPoint = origin + direction * attackRange;
            string hitLog = "未擊中任何物件";

            // 取射線上最近、而且不是砲台自己或玩家的碰撞體
            RaycastHit[] hits = Physics.RaycastAll(origin, direction, attackRange, hitMask, QueryTriggerInteraction.Ignore)
                                       .OrderBy(h => h.distance).ToArray();

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.collider.GetComponentInParent<PlayerHealth>() != null) continue;

                endPoint = hit.point;

                ZombieHealth zombie = hit.collider.GetComponentInParent<ZombieHealth>();
                if (zombie != null && !zombie.isDead)
                {
                    zombie.TakeDamage(damagePerShot, hit.point, hit.normal);
                    hitLog = $"擊中殭屍 {zombie.gameObject.name}（部位: {hit.collider.name}），造成 {damagePerShot} 傷害｜剩餘血量: {zombie.currentHealth}/{zombie.maxHealth}";
                }
                else if (zombie != null)
                {
                    hitLog = $"擊中已死亡的殭屍 {zombie.gameObject.name}";
                }
                else
                {
                    hitLog = $"擊中非殭屍物件: {hit.collider.name}（距離 {hit.distance:F1}m）";
                }

                if (impactEffectPrefab != null)
                {
                    GameObject fx = Instantiate(impactEffectPrefab, hit.point, Quaternion.LookRotation(hit.normal));
                    Destroy(fx, 2f);
                }

                break;
            }

            if (logDebug)
            {
                string targetName = enemy != null ? enemy.name : "無";
                Debug.Log($"[Turret] {name}（位置 {transform.position}）從 {muzzleName}（位置 {origin}）開火｜鎖定目標: {targetName}｜{hitLog}", this);
            }

            if (showTracer)
            {
                DrawTracer(origin, endPoint);
            }
        }

        private void DrawTracer(Vector3 from, Vector3 to)
        {
            Debug.DrawLine(from, to, Color.red, 0.1f);

            GameObject tracer = new GameObject("Tracer");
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

            if (tracerMaterial != null)
            {
                lr.material = tracerMaterial;
            }
            else
            {
                if (runtimeTracerMaterial == null)
                {
                    Shader shader = Shader.Find("Sprites/Default");
                    if (shader != null) runtimeTracerMaterial = new Material(shader);
                }
                if (runtimeTracerMaterial != null) lr.material = runtimeTracerMaterial;
            }

            Destroy(tracer, tracerDuration);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            DrawWireDisc(transform.position, Vector3.up, attackRange);
        }
#endif

        private void DrawWireDisc(Vector3 center, Vector3 normal, float radius)
        {
            int segments = 32;
            Vector3 previousPoint = center + (Vector3.forward * radius);

            for (int i = 1; i <= segments; i++)
            {
                float angle = i * 2 * Mathf.PI / segments;
                Vector3 newPoint = center + new Vector3(Mathf.Sin(angle) * radius, 0, Mathf.Cos(angle) * radius);
                Gizmos.DrawLine(previousPoint, newPoint);
                previousPoint = newPoint;
            }
        }
    }
}
