using UnityEngine;

/// <summary>爆炸閃光逐漸變暗。</summary>
public class ExplosionLightFader : MonoBehaviour
{
    public float duration = 0.3f;
    private Light lightComp;
    private float startIntensity;
    private float timer;

    void Start()
    {
        lightComp = GetComponent<Light>();
        if (lightComp != null) startIntensity = lightComp.intensity;
    }

    void Update()
    {
        if (lightComp == null) return;
        timer += Time.deltaTime;
        lightComp.intensity = Mathf.Lerp(startIntensity, 0f, duration > 0f ? timer / duration : 1f);
        if (timer >= duration) lightComp.enabled = false;
    }
}
