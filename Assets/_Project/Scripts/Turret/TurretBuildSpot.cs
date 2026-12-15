using UnityEngine;

public class TurretBuildSpot : MonoBehaviour
{
    [Tooltip("砲塔相對於地基頂部表面的垂直微調高度（0 = 剛好貼齊地基上表面）")]
    public float spawnYOffset = 0f;

    [Tooltip("玩家靠近地基的水平感應半徑")]
    public float detectRadius = 24f;

    private GameObject builtTurret;
    private Transform playerTransform;
    private bool isPlayerInRange = false;

    public bool HasTurret => builtTurret != null;

    void Start()
    {
        PlayerHealth ph = FindFirstObjectByType<PlayerHealth>();
        if (ph != null) playerTransform = ph.transform;
    }

    void Update()
    {
        if (HasTurret || playerTransform == null || TurretBuildUI.Instance == null) return;

        // 只計算水平（XZ 平面）距離，避免地基高度差吃掉偵測半徑
        Vector3 topCenter = GetBaseTopCenter();
        Vector2 baseXZ = new Vector2(topCenter.x, topCenter.z);
        Vector2 playerXZ = new Vector2(playerTransform.position.x, playerTransform.position.z);

        float flatDist = Vector2.Distance(baseXZ, playerXZ);
        bool inRange = flatDist <= detectRadius;

        if (inRange && !isPlayerInRange)
        {
            isPlayerInRange = true;
            TurretBuildUI.Instance.SetNearbySpot(this);
        }
        else if (!inRange && isPlayerInRange)
        {
            isPlayerInRange = false;
            TurretBuildUI.Instance.ClearNearbySpot(this);
        }
    }

    public Vector3 GetBaseTopCenter()
    {
        Renderer rend = GetComponentInChildren<Renderer>();
        if (rend != null)
        {
            return new Vector3(rend.bounds.center.x, rend.bounds.max.y, rend.bounds.center.z);
        }

        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            return new Vector3(col.bounds.center.x, col.bounds.max.y, col.bounds.center.z);
        }

        return transform.position;
    }

    public void BuildTurret(GameObject turretPrefab)
    {
        if (HasTurret || turretPrefab == null) return;

        Vector3 pos = GetBaseTopCenter() + Vector3.up * spawnYOffset;
        Quaternion rot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        builtTurret = Instantiate(turretPrefab, pos, rot);
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Vector3 center = GetBaseTopCenter();
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(center + Vector3.up * spawnYOffset, 0.8f);

        Gizmos.color = Color.cyan;
        int segments = 32;
        Vector3 prev = center + Vector3.forward * detectRadius;
        for (int i = 1; i <= segments; i++)
        {
            float a = i * 2f * Mathf.PI / segments;
            Vector3 next = center + new Vector3(Mathf.Sin(a) * detectRadius, 0f, Mathf.Cos(a) * detectRadius);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
#endif
}
