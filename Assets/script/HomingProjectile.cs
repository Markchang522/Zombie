using UnityEngine;

/// <summary>
/// Controls a projectile that follows a target, damages zombies and creates an explosion effect on impact
/// </summary>
namespace Mythmatic.TurretSystem
{
    public class HomingProjectile : MonoBehaviour
    {
        [Header("Target Settings")]
        [Tooltip("The target that this projectile will follow")]
        public GameObject target;
        [Tooltip("瞄準點高度（殭屍的 pivot 在腳底，往上抬才會打到身體）")]
        public float targetHeightOffset = 1f;

        [Header("Damage")]
        [Tooltip("擊中殭屍造成的傷害")]
        public int damage = 25;

        [Header("Movement Settings")]
        [Tooltip("How fast the projectile moves in units per second")]
        [Range(1f, 100f)]
        public float speed = 20f;

        [Tooltip("How quickly the projectile can turn in degrees per second")]
        [Range(0f, 720f)]
        public float rotationSpeed = 360f;

        [Tooltip("How aggressively the projectile tracks the target. Higher values mean tighter tracking")]
        [Range(0f, 10f)]
        public float homingStrength = 10f;

        [Header("Lifetime Settings")]
        [Tooltip("Maximum time in seconds before the projectile self-destructs")]
        [Range(0.1f, 10f)]
        public float maxLifetime = 3f;

        [Header("Effects")]
        [Tooltip("Particle effect prefab spawned when projectile hits target")]
        [SerializeField] private GameObject _explosionPrefab;
        public GameObject explosionPrefab
        {
            get { return _explosionPrefab; }
            set { _explosionPrefab = value; }
        }

        [Tooltip("Number of particles to emit on impact")]
        [Range(1, 100)]
        public int particleCount = 30;

        // Private runtime variables
        private Rigidbody rb;
        private float creationTime;
        private bool hasHit = false;
        private ZombieHealth targetHealth;

        private Vector3 TargetPoint
        {
            get { return target.transform.position + Vector3.up * targetHeightOffset; }
        }

        /// <summary>
        /// Sets up the projectile with its target and optional speed override
        /// </summary>
        public void Initialize(GameObject enemy, float? projectileSpeed = null)
        {
            target = enemy;
            targetHealth = enemy != null ? enemy.GetComponent<ZombieHealth>() : null;

            if (projectileSpeed.HasValue)
            {
                speed = projectileSpeed.Value;
            }

            rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
                rb.useGravity = false;
                rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            }

            creationTime = Time.time;

            if (target != null)
            {
                Vector3 direction = (TargetPoint - transform.position).normalized;
                rb.linearVelocity = direction * speed;
            }
        }

        private void FixedUpdate()
        {
            // 目標消失或已死亡就自毀
            if (target == null || rb == null || (targetHealth != null && targetHealth.isDead))
            {
                DestroyProjectile();
                return;
            }

            if (Time.time - creationTime > maxLifetime)
            {
                DestroyProjectile();
                return;
            }

            Vector3 directionToTarget = (TargetPoint - transform.position).normalized;
            if (directionToTarget == Vector3.zero) return;

            Quaternion targetRotation = Quaternion.LookRotation(directionToTarget);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                rotationSpeed * Time.fixedDeltaTime
            );

            Vector3 newVelocity = Vector3.Lerp(
                rb.linearVelocity.normalized,
                directionToTarget,
                homingStrength * Time.fixedDeltaTime
            ).normalized * speed;

            rb.linearVelocity = newVelocity;
        }

        private void SpawnExplosion(Vector3 position)
        {
            if (_explosionPrefab == null) return;

            GameObject explosion = Instantiate(_explosionPrefab, position, Quaternion.identity);

            ParticleSystem ps = explosion.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                var emission = ps.emission;
                emission.enabled = false;
                ps.Emit(particleCount);
            }

            float lifetime = ps != null ? ps.main.duration : 1f;
            Destroy(explosion, lifetime);
        }

        // 擊中任何東西：對殭屍造成傷害、產生爆炸、自毀
        private void HitSomething(Collider other, Vector3 point)
        {
            if (hasHit) return;
            hasHit = true;

            ZombieHealth zombie = other.GetComponentInParent<ZombieHealth>();
            if (zombie != null && !zombie.isDead)
            {
                zombie.TakeDamage(damage);
            }

            SpawnExplosion(point);
            DestroyProjectile();
        }

        private void OnCollisionEnter(Collision collision)
        {
            HitSomething(collision.collider, collision.contacts[0].point);
        }

        private void OnTriggerEnter(Collider other)
        {
            // 只對殭屍的 Trigger 有反應，避免被感應區等 Trigger 誤觸發
            if (other.GetComponentInParent<ZombieHealth>() == null) return;
            HitSomething(other, transform.position);
        }

        private void DestroyProjectile()
        {
            Destroy(gameObject);
        }
    }
}