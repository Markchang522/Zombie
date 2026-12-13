using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 補給區：玩家站進這個範圍才能開商店（Tab / 手把 Select）買升級、買槍、買彈夾。
/// 地上會畫出一圈半透明的範圍，小地圖上也看得到。
/// 用選單 Tools > 建立補給區 產生，產生後可以自己拖到想要的位置，場景裡可以放好幾個。
/// </summary>
public class SupplyZone : MonoBehaviour
{
    [Tooltip("補給區半徑（公尺）")]
    public float radius = 6f;
    [Tooltip("玩家跟補給區中心的高度差超過這個值就不算在裡面（避免樓上樓下也算）")]
    public float heightTolerance = 4f;
    [Tooltip("地上範圍圈的顏色")]
    public Color zoneColor = new Color(0.2f, 0.85f, 1f, 0.3f);

    private static readonly List<SupplyZone> zones = new List<SupplyZone>();

    /// <summary>場景裡有沒有任何補給區（沒有的話商店到哪都能開）</summary>
    public static bool AnyZoneExists { get { return zones.Count > 0; } }

    /// <summary>玩家現在是否站在任何一個補給區裡</summary>
    public static bool IsPlayerInside
    {
        get
        {
            foreach (SupplyZone zone in zones)
            {
                if (zone.Contains()) return true;
            }
            return false;
        }
    }

    private Transform player;

    void OnEnable() { zones.Add(this); }
    void OnDisable() { zones.Remove(this); }

    void Start()
    {
        PlayerHealth p = FindAnyObjectByType<PlayerHealth>();
        if (p != null) player = p.transform;

        CreateGroundMarker();
    }

    private bool Contains()
    {
        if (player == null) return false;

        Vector3 offset = player.position - transform.position;
        if (Mathf.Abs(offset.y) > heightTolerance) return false;
        offset.y = 0f;
        return offset.sqrMagnitude <= radius * radius;
    }

    // 地上的半透明圓盤，讓玩家看得出補給區在哪
    private void CreateGroundMarker()
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "SupplyZoneMarker";

        Collider col = disc.GetComponent<Collider>();
        if (col != null) Destroy(col); // 不能擋路也不能擋子彈

        Transform t = disc.transform;
        t.SetParent(transform, false);
        t.localPosition = new Vector3(0f, 0.05f, 0f);
        t.localRotation = Quaternion.identity;
        // Cylinder 原本直徑 1、高 2
        t.localScale = new Vector3(radius * 2f, 0.02f, radius * 2f);

        Renderer r = disc.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            Material mat = new Material(shader);
            mat.color = zoneColor;
            r.material = mat;
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b, 1f);
        const int segments = 48;
        Vector3 prev = transform.position + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector3 next = transform.position + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}
