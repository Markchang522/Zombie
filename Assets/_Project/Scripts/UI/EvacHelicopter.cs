using UnityEngine;

/// <summary>
/// 撤離直升機：主旋翼／尾旋翼轉動、導航燈閃爍、引擎聲、旋翼吹起的沙塵。
/// 飛行路線由 EvacuationEnding 控制。
/// </summary>
public class EvacHelicopter : MonoBehaviour
{
    public Transform mainRotor;
    public Transform tailRotor;
    [Tooltip("主旋翼每秒轉幾圈")]
    public float rotorSpeed = 6f;
    public Light[] blinkLights;
    public Renderer[] blinkRenderers;
    public AudioSource engine;
    public ParticleSystem dust;

    [HideInInspector] public float power = 1f; // 0 = 熄火，1 = 全速
    [HideInInspector] public float groundHeight; // 地面高度（世界座標 y）

    void Update()
    {
        float dt = Time.deltaTime;
        if (mainRotor != null) mainRotor.Rotate(0f, rotorSpeed * 360f * power * dt, 0f, Space.Self);
        if (tailRotor != null) tailRotor.Rotate(rotorSpeed * 1700f * power * dt, 0f, 0f, Space.Self);

        bool on = Mathf.Repeat(Time.time, 1.2f) < 0.15f;
        if (blinkLights != null) foreach (Light l in blinkLights) if (l != null) l.enabled = on;
        if (blinkRenderers != null) foreach (Renderer r in blinkRenderers) if (r != null) r.enabled = on;

        if (engine != null)
        {
            engine.volume = Mathf.Lerp(0f, 1f, power);
            engine.pitch = Mathf.Lerp(0.6f, 1f, power);
        }

        // 離地越近，沙塵越多
        if (dust != null)
        {
            float size = transform.lossyScale.y;
            float h = transform.position.y - groundHeight;
            float k = Mathf.Clamp01(1f - h / (size * 2.5f)) * power;
            var em = dust.emission;
            em.rateOverTime = 60f * k;
            Vector3 p = transform.position;
            p.y = groundHeight + size * 0.02f;
            dust.transform.position = p;
            dust.transform.rotation = Quaternion.identity;
        }
    }
}
