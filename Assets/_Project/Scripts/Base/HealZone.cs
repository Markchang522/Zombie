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

    private GameObject currentPlayer;
    private float timer = 0f;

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
