using UnityEngine;

public class HealZone : MonoBehaviour
{
    [Header("補血數值設定")]
    [Tooltip("每次觸發補血的量")]
    public float healAmount = 10f;

    [Tooltip("每隔幾秒補一次血")]
    public float healInterval = 1.0f;

    [Header("選用特效")]
    [Tooltip("玩家站在補血區內時播放的粒子特效（可留空）")]
    public ParticleSystem healEffect;

    [Header("小地圖圖示")]
    [Tooltip("小地圖／大地圖上補血區的圖示顏色")]
    public Color minimapColor = new Color(0.1f, 0.85f, 0.25f, 0.8f);

    [Tooltip("自動產生圖示時的大小（世界單位）；物件上已經手動掛了 MinimapIcon 時只會改顏色")]
    public float minimapIconSize = 8f;

    private GameObject currentPlayer;
    private float timer = 0f;

    private void Awake()
    {
        // 物件上已經有 MinimapIcon 就只改顏色，沒有就自動加一個（要在 MinimapIcon.Start 產生圖示之前設定好）
        MinimapIcon icon = GetComponent<MinimapIcon>();
        if (icon == null)
        {
            icon = gameObject.AddComponent<MinimapIcon>();
            // MinimapIcon 的 size 是本地大小，換算成世界大小（補血區放在有縮放的醫療站底下）
            Vector3 s = transform.lossyScale;
            float scale = Mathf.Max(Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)), 0.0001f);
            icon.size = minimapIconSize / scale;
            icon.minScreenSizeOnFullMap = 14f;
        }
        icon.color = minimapColor;
    }

    private void Start()
    {
        if (healEffect != null)
            healEffect.Stop();
    }

    private void Update()
    {
        if (currentPlayer == null) return;

        timer += Time.deltaTime;
        if (timer >= healInterval)
        {
            timer = 0f;
            // 自動呼叫玩家身上任何腳本的 Heal(float) 方法，不會因腳本名稱不同而報錯
            currentPlayer.SendMessage("Heal", healAmount, SendMessageOptions.DontRequireReceiver);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // 兼容玩家本體或子物件碰撞器進入
        if (other.CompareTag("Player") || other.transform.root.CompareTag("Player"))
        {
            currentPlayer = other.transform.root.gameObject;
            timer = 0f; // 剛走進去時先歸零，若想一踩進去立刻補第一口可改成 healInterval

            if (healEffect != null && !healEffect.isPlaying)
                healEffect.Play();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player") || other.transform.root.CompareTag("Player"))
        {
            if (other.transform.root.gameObject == currentPlayer)
            {
                currentPlayer = null;
                timer = 0f;

                if (healEffect != null && healEffect.isPlaying)
                    healEffect.Stop();
            }
        }
    }
}
