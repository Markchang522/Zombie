using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 噴火塔：自動鎖定射程內最近的殭屍並水平轉向，只要目標進入前方扇形火焰範圍就持續噴火造成範圍持續傷害。
/// </summary>
namespace Mythmatic.TurretSystem
{
    public class FlamethrowerTurret : MonoBehaviour
    {
        #region Turret Movement
        [Header("================ TURRET MOVEMENT ================")]
        [Tooltip("底座左右旋轉速度（度 / 秒）")]
        [Range(0, 720)]
        [SerializeField] private float baseRotationSpeed = 240f;

        [Tooltip("水平瞄準誤差在幾度內開始噴火")]
        [Range(1f, 45f)]
        [SerializeField] private float fireAngleTolerance = 18f;
        #endregion

        #region Target Detection
        [Space(20)]
        [Header("================ TARGET DETECTION ================")]
        [Tooltip("噴火偵測與攻擊的最大水平距離")]
        [Range(1f, 150f)]
        [SerializeField] private float attackRange = 50f;

        [Tooltip("火焰扇形擴散總角度（度）")]
        [Range(5f, 120f)]
        [SerializeField] private float flameConeAngle = 45f;
        #endregion

        #region Combat Settings
        [Space(20)]
        [Header("================== COMBAT (Flame AoE) ===================")]
        [Tooltip("噴火口位置（建議設在槍管前端 muzzle_node）")]
        [SerializeField] private Transform muzzlePoint;

        [Tooltip("沒有設定 Muzzle Point 時的預設槍口高度")]
        [SerializeField] private float defaultMuzzleHeight = 1.7f;

        [Tooltip("每秒造成的火焰總傷害")]
        [SerializeField] private float damagePerSecond = 60f;

        [Tooltip("傷害判定間隔（秒），越小跳傷越密集")]
        [Range(0.05f, 1f)]
        [SerializeField] private float damageInterval = 0.2f;

        [Tooltip("開火時在 Console 印出除錯訊息")]
        [SerializeField] private bool logDebug = true;
        #endregion

        #region Effects & Animation
        [Space(20)]
        [Header("================== EFFECTS & ANIMATION ==================")]
        [Tooltip("噴火粒子特效（ParticleSystem）")]
        [SerializeField] private ParticleSystem flameParticleSystem;

        [Tooltip("噴火循環音效播放用的 AudioSource")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip flameSound;
        [Tooltip("噴火聲音量（1 = 原本大小）")]
        [Range(0f, 1f)] [SerializeField] private float soundVolume = 0.25f;

        [SerializeField] private Animator animator;
        [Range(0.1f, 10f)]
        public float animationSpeed = 1f;
        #endregion

        private GameObject enemy;
        private ZombieHealth enemyHealth;
        private float nextSearchTime = 0f;
        private float nextDamageTime = 0f;
        private bool isFiring = false;

        private void Start()
        {
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (audioSource != null) audioSource.volume *= soundVolume;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (flameParticleSystem == null) flameParticleSystem = GetComponentInChildren<ParticleSystem>();

            if (flameParticleSystem != null)
            {
                flameParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private float GetFlatDistance(Vector3 targetPos)
        {
            Vector2 a = new Vector2(transform.position.x, transform.position.z);
            Vector2 b = new Vector2(targetPos.x, targetPos.z);
            return Vector2.Distance(a, b);
        }

        private void AcquireTarget()
        {
            ZombieHealth best = null;
            float bestDist = attackRange;

            List<ZombieHealth> zombies = ZombieHealth.All;
            foreach (ZombieHealth z in zombies)
            {
                if (z == null || z.isDead) continue;

                float d = GetFlatDistance(z.transform.position);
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
            return GetFlatDistance(enemy.transform.position) <= attackRange;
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
            UpdateFiringState(readyToFire);

            if (readyToFire && Time.time >= nextDamageTime)
            {
                nextDamageTime = Time.time + damageInterval;
                BurnEnemiesInCone();
            }
        }

        private void UpdateFiringState(bool firing)
        {
            if (isFiring == firing) return;
            isFiring = firing;

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.SetBool("Attack", firing);
                animator.speed = animationSpeed;
            }

            if (flameParticleSystem != null)
            {
                if (firing)
                {
                    if (!flameParticleSystem.isPlaying) flameParticleSystem.Play();
                }
                else
                {
                    flameParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            // 噴火聲：Prefab 有指定就用自己的，沒有就用 GameSounds 的
            AudioClip flameClip = flameSound != null ? flameSound : (GameAudio.Sounds != null ? GameAudio.Sounds.turretFlame : null);
            if (audioSource == null && flameClip != null && firing) audioSource = CreateLoopSource();
            if (audioSource != null && flameClip != null)
            {
                if (firing)
                {
                    audioSource.clip = flameClip;
                    audioSource.loop = true;
                    if (!audioSource.isPlaying) audioSource.Play();
                }
                else
                {
                    audioSource.Stop();
                }
            }
        }

        private void BurnEnemiesInCone()
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();

            int tickDamage = Mathf.Max(1, Mathf.RoundToInt(damagePerSecond * damageInterval));
            int hitCount = 0;

            List<ZombieHealth> zombies = ZombieHealth.All;
            foreach (ZombieHealth z in zombies)
            {
                if (z == null || z.isDead) continue;

                Vector3 toZombie = z.transform.position - transform.position;
                toZombie.y = 0f;
                float dist = toZombie.magnitude;

                if (dist <= attackRange && dist > 0.01f)
                {
                    float angle = Vector3.Angle(forward, toZombie.normalized);
                    if (angle <= flameConeAngle * 0.5f)
                    {
                        Vector3 hitPoint = z.transform.position + Vector3.up * 1f;
                        z.TakeDamage(tickDamage, hitPoint, -toZombie.normalized);
                        hitCount++;
                    }
                }
            }

            if (logDebug && hitCount > 0)
            {
                Debug.Log($"[FlamethrowerTurret] {name} 持續噴火命中 {hitCount} 隻殭屍，每隻造成 {tickDamage} 傷害", this);
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.85f);
            DrawWireDisc(transform.position, attackRange);

            Vector3 leftDir = Quaternion.Euler(0f, -flameConeAngle * 0.5f, 0f) * transform.forward;
            Vector3 rightDir = Quaternion.Euler(0f, flameConeAngle * 0.5f, 0f) * transform.forward;
            Gizmos.DrawLine(transform.position, transform.position + leftDir * attackRange);
            Gizmos.DrawLine(transform.position, transform.position + rightDir * attackRange);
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

        // 沒有 AudioSource 時自己加一個 3D 的，用來循環播放噴火聲
        private AudioSource CreateLoopSource()
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = GameAudio.Sounds != null ? GameAudio.Sounds.minDistance : 20f;
            src.maxDistance = GameAudio.Sounds != null ? GameAudio.Sounds.maxDistance : 400f;
            src.volume = (GameAudio.Sounds != null ? GameAudio.Sounds.sfxVolume : 1f) * soundVolume;
            return src;
        }
    }
}
