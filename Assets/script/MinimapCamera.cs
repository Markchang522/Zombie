using UnityEngine;

/// <summary>
/// 小地圖攝影機：從正上方往下拍，跟著玩家移動。
/// 掛在小地圖專用的 Camera 上（不是主攝影機）。
/// </summary>
[RequireComponent(typeof(Camera))]
public class MinimapCamera : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("要跟隨的玩家。留空會自動尋找場景中的 PlayerHealth")]
    public Transform target;

    [Header("View")]
    [Tooltip("攝影機高於玩家多少（要高過場景中最高的建築）")]
    public float height = 100f;
    [Tooltip("小地圖涵蓋的範圍（數字越大看得越廣、東西越小）")]
    public float zoom = 30f;
    [Tooltip("勾選：地圖會隨玩家轉向，玩家永遠朝上。取消：北方固定朝上")]
    public bool rotateWithPlayer = false;

    private Camera cam;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = zoom;

        // 遠裁切面要夠遠，才拍得到地面
        if (cam.farClipPlane < height + 50f) cam.farClipPlane = height + 50f;

        // 小地圖攝影機不能有 AudioListener，否則會跟主攝影機衝突
        AudioListener listener = GetComponent<AudioListener>();
        if (listener != null) Destroy(listener);
    }

    void Start()
    {
        if (target == null)
        {
            PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
            if (player != null) target = player.transform;
        }
    }

    void LateUpdate()
    {
        if (target == null) return;

        cam.orthographicSize = zoom;

        Vector3 pos = target.position;
        pos.y += height;
        transform.position = pos;

        float yaw = rotateWithPlayer ? target.eulerAngles.y : 0f;
        transform.rotation = Quaternion.Euler(90f, yaw, 0f);
    }
}
