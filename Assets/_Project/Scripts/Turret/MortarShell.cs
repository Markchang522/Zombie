using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 榴彈砲彈：沿拋物線飛向目標落點，落地時對半徑範圍內的所有殭屍造成範圍爆炸傷害。
/// </summary>
namespace Mythmatic.TurretSystem
{
    public class MortarShell : MonoBehaviour
    {
        [Header("================ EXPLOSION EFFECTS ================")]
        [Tooltip("爆炸粒子特效（可留空，留空時會自動產生短暫的橘紅衝擊波球體提示）")]
        [SerializeField] private GameObject explosionEffectPrefab;

        [Tooltip("爆炸音效（可留空）")]
        [SerializeField] private AudioClip explosionSound;
        [Tooltip("爆炸聲音量（1 = 原本大小）")]
        [Range(0f, 1f)] [SerializeField] private float explosionVolume = 0.4f;

        [Tooltip("距離衰減：勾選後離爆炸中心越遠傷害越低；取消則範圍內全額傷害")]
        [SerializeField] private bool damageFalloff = true;

        private Vector3 startPos;
        private Vector3 targetPos;
        private float arcHeight;
        private float duration;
        private int maxDamage;
        private float radius;
        private bool logDebug;

        private float elapsed = 0f;
        private bool launched = false;

        public void Launch(Vector3 start, Vector3 target, float arc, float speed, int dmg, float explosionRadius, bool debugLog = false)
        {
            startPos = start;
            targetPos = target;
            arcHeight = arc;
            maxDamage = dmg;
            radius = explosionRadius;
            logDebug = debugLog;

            float flatDist = Vector3.Distance(new Vector3(start.x, 0f, start.z), new Vector3(target.x, 0f, target.z));
            duration = Mathf.Max(0.25f, flatDist / Mathf.Max(1f, speed));
            elapsed = 0f;
            launched = true;
        }

        private void Update()
        {
            if (!launched) return;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            Vector3 pos = EvaluateParabola(t);
            Vector3 nextPos = EvaluateParabola(Mathf.Min(1f, t + 0.02f));
            Vector3 dir = nextPos - pos;
            if (dir.sqrMagnitude > 0.00001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized);
            }
            transform.position = pos;

            if (t >= 1f)
            {
                Explode();
            }
        }

        private Vector3 EvaluateParabola(float t)
        {
            Vector3 p = Vector3.Lerp(startPos, targetPos, t);
            p.y += 4f * arcHeight * t * (1f - t);
            return p;
        }

        private void Explode()
        {
            launched = false;

            if (explosionEffectPrefab != null)
            {
                GameObject fx = Instantiate(explosionEffectPrefab, targetPos, Quaternion.identity);
                Destroy(fx, 2.5f);
            }
            else
            {
                SpawnFallbackExplosionVisual(targetPos, radius);
            }

            // 爆炸聲：Prefab 有指定就用自己的，沒有就用 GameSounds 的（用 GameAudio 播，遠處才聽得到）
            AudioClip boomClip = explosionSound != null ? explosionSound : (GameAudio.Sounds != null ? GameAudio.Sounds.mortarExplosion : null);
            GameAudio.PlayAt(boomClip, targetPos, explosionVolume);

            int hitCount = 0;
            List<ZombieHealth> zombies = ZombieHealth.All;
            foreach (ZombieHealth z in zombies)
            {
                if (z == null || z.isDead) continue;

                float dist = Vector3.Distance(targetPos, z.transform.position);
                if (dist <= radius)
                {
                    float mult = damageFalloff ? Mathf.Lerp(1f, 0.4f, dist / radius) : 1f;
                    int finalDmg = Mathf.Max(1, Mathf.RoundToInt(maxDamage * mult));
                    Vector3 hitPoint = z.transform.position + Vector3.up * 1f;
                    Vector3 pushDir = (z.transform.position - targetPos).normalized;
                    if (pushDir.sqrMagnitude < 0.001f) pushDir = Vector3.up;

                    z.TakeDamage(finalDmg, hitPoint, pushDir);
                    hitCount++;
                }
            }

            if (logDebug)
            {
                Debug.Log($"[MortarShell] 榴彈於 {targetPos} 爆炸（半徑 {radius}m），波及 {hitCount} 隻殭屍！");
            }

            Destroy(gameObject);
        }

        private void SpawnFallbackExplosionVisual(Vector3 center, float blastRadius)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "ExplosionBlastVisual";
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.position = center;
            sphere.transform.localScale = Vector3.one * (blastRadius * 1.6f);

            Renderer rend = sphere.GetComponent<Renderer>();
            if (rend != null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    Material mat = new Material(shader);
                    mat.color = new Color(1f, 0.4f, 0.05f, 0.45f);
                    rend.material = mat;
                }
            }

            Destroy(sphere, 0.25f);
        }
    }
}
