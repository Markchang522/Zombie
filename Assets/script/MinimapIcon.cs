using UnityEngine;

/// <summary>
/// 小地圖圖示：在物件上方自動產生一個只有小地圖攝影機看得到的色塊。
/// 掛在玩家、殭屍 Prefab、基地、砲台上，各自設定顏色與大小。
/// </summary>
public class MinimapIcon : MonoBehaviour
{
    [Header("Icon")]
    public Color color = Color.red;
    [Tooltip("圖示大小（世界單位，小地圖範圍 30 時殭屍建議 2 到 3、基地 8 到 10）")]
    public float size = 3f;
    [Tooltip("圖示離物件的高度（要高過建築，才不會被屋頂擋住）")]
    public float iconHeight = 40f;
    [Tooltip("可選：圖示貼圖（例如圓形或箭頭）。留空就是純色方塊")]
    public Texture iconTexture;
    [Tooltip("勾選：圖示會跟著物件轉向（用箭頭貼圖表示玩家面向時使用）")]
    public bool rotateWithObject = false;

    [Header("Layer")]
    [Tooltip("小地圖專用的 Layer 名稱，需要先在 Project Settings 的 Tags and Layers 建立")]
    public string layerName = "Minimap";

    private Transform icon;

    void Start()
    {
        int layer = LayerMask.NameToLayer(layerName);
        if (layer < 0)
        {
            Debug.LogWarning($"[MinimapIcon] 找不到名為 {layerName} 的 Layer，請先建立。", this);
            return;
        }

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "MinimapIcon";
        quad.layer = layer;

        // 圖示不需要碰撞，免得擋到射線
        Collider col = quad.GetComponent<Collider>();
        if (col != null) Destroy(col);

        icon = quad.transform;
        icon.SetParent(transform, false);
        icon.localScale = Vector3.one * size;

        Renderer r = quad.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            Material mat = new Material(shader);
            mat.color = color;
            if (iconTexture != null) mat.mainTexture = iconTexture;
            r.material = mat;
        }
    }

    void LateUpdate()
    {
        if (icon == null) return;

        // 固定在物件正上方；朝下的方塊從正上方看才看得到
        float yaw = rotateWithObject ? transform.eulerAngles.y : 0f;
        icon.position = transform.position + Vector3.up * iconHeight;
        icon.rotation = Quaternion.Euler(90f, yaw, 0f);

        // 開大地圖時鏡頭拉很遠，圖示跟著放大才看得到
        icon.localScale = Vector3.one * size * MinimapCamera.IconScale;
    }
}
