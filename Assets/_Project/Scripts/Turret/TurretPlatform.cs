using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// 固定底座：玩家靠近後按 E（手把 Y 鍵）花錢建造砲台。
/// 掛在底座物件上。
/// </summary>
public class TurretPlatform : MonoBehaviour
{
    [Header("Player")]
    [Tooltip("把場景中的玩家拖進來。留空則自動尋找場景中的 PlayerHealth")]
    public Transform playerTransform;

    [Header("Turret Settings")]
    [Tooltip("要建造的砲台 Prefab（掛有 TurretController 的那個）")]
    public GameObject turretPrefab;
    [Tooltip("建造費用")]
    public int cost = 200;
    [Tooltip("砲台出現的位置與朝向（留空使用底座本身）")]
    public Transform buildPoint;

    [Header("Interaction")]
    [Tooltip("玩家距離底座多近才能建造")]
    public float interactRange = 3f;

    [Header("UI（可選）")]
    [Tooltip("靠近底座時顯示的提示文字，可留空")]
    public TextMeshProUGUI promptText;

    [Header("Visual（可選）")]
    [Tooltip("建造完成後要隱藏的空底座外觀（例如「建造中」標誌），可留空")]
    public GameObject emptyPadVisual;

    [Header("Debug")]
    [Tooltip("Play 時即時顯示玩家與底座的距離")]
    public float currentDistance;
    [Tooltip("勾選後，進入／離開範圍時會在 Console 印出各項條件")]
    public bool logDebug = true;

    public bool isBuilt { get; private set; }
    private bool wasInRange = false;
    private bool showingPrompt = false;

    private PlayerHealth playerHealth;
    private GameObject builtTurret;

    void Start()
    {
        if (playerTransform != null)
        {
            // 手動指定：從該物件或它的父物件上找 PlayerHealth
            playerHealth = playerTransform.GetComponentInParent<PlayerHealth>();
        }
        else
        {
            // 沒指定：自動尋找場景中的 PlayerHealth
            playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerHealth != null) playerTransform = playerHealth.transform;
        }

        if (playerTransform == null)
        {
            Debug.LogWarning("[TurretPlatform] 找不到玩家，請把玩家拖進 Player Transform 欄位。", this);
        }

        if (buildPoint == null) buildPoint = transform;

        // 遊戲開始時先關閉一次（避免顯示編輯時留下的文字）
        if (promptText != null) promptText.gameObject.SetActive(false);
    }

    void OnDisable()
    {
        // 這個底座被停用或銷毀時，如果提示是它開的，就關掉
        SetPrompt(false, "");
    }

    void Update()
    {
        if (playerTransform == null) return;

        currentDistance = Vector3.Distance(playerTransform.position, transform.position);

        bool inRange = currentDistance <= interactRange;
        bool playerAlive = playerHealth == null || !playerHealth.isDead;

        // 除錯：進入／離開範圍時，在 Console 印出各個條件，方便找出提示沒出現的原因
        if (logDebug && inRange != wasInRange)
        {
            wasInRange = inRange;
            Debug.Log($"[TurretPlatform] {(inRange ? "進入" : "離開")}範圍｜" +
                      $"promptText={(promptText != null ? promptText.name : "NULL（沒有拖入）")}｜" +
                      $"isBuilt={isBuilt}｜playerAlive={playerAlive}｜" +
                      $"money={(MoneyManager.Instance != null ? MoneyManager.Instance.currentMoney.ToString() : "沒有 MoneyManager")}｜cost={cost}", this);
        }

        if (isBuilt) return;

        if (!inRange || !playerAlive)
        {
            SetPrompt(false, "");
            return;
        }

        int money = MoneyManager.Instance != null ? MoneyManager.Instance.currentMoney : 0;
        bool canAfford = money >= cost;

        SetPrompt(true, canAfford
            ? $"Press Y to build turret (${cost})"
            : $"Not enough money (need ${cost})");

        bool pressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
                       (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);

        if (pressed && canAfford)
        {
            TryBuild();
        }
    }

    void TryBuild()
    {
        if (isBuilt || turretPrefab == null || MoneyManager.Instance == null) return;

        // SpendMoney 內會檢查餘額並扣款
        if (!MoneyManager.Instance.SpendMoney(cost)) return;

        builtTurret = Instantiate(turretPrefab, buildPoint.position, buildPoint.rotation);
        isBuilt = true;

        if (emptyPadVisual != null) emptyPadVisual.SetActive(false);
        SetPrompt(false, "");
    }

    // 多個底座共用同一個提示文字時，每個底座只負責關閉「自己打開的」提示，
    // 否則範圍外的底座會每幀把範圍內底座打開的提示關掉
    void SetPrompt(bool visible, string message)
    {
        if (promptText == null) return;

        if (visible)
        {
            promptText.gameObject.SetActive(true);
            promptText.text = message;
            showingPrompt = true;
        }
        else if (showingPrompt)
        {
            promptText.gameObject.SetActive(false);
            showingPrompt = false;
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, interactRange);
    }
}