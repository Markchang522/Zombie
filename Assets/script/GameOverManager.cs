using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class GameOverManager : MonoBehaviour
{
    public static GameOverManager Instance;

    [Header("Game Over UI (基地血量歸零)")]
    public GameObject gameOverPanel;
    public TextMeshProUGUI gameOverTitleText;

    [Header("You Died UI (玩家血量歸零)")]
    public GameObject youDiedPanel;
    public Button reviveButton;
    public TextMeshProUGUI reviveCountdownText;
    public float reviveDelay = 10f;

    [Header("Target References")]
    public BaseHealth baseHealth;
    public PlayerHealth playerHealth;
    [Tooltip("可選：不指定則自動記錄遊戲開始時玩家的初始位置")]
    public Transform customSpawnPoint;

    [Header("Respawn Wait Settings")]
    [Tooltip("玩家死亡後被傳送到這裡等待復活（請放在殭屍到不了、且離戰場很遠的地方）")]
    public Transform respawnWaitPoint;

    private Vector3 initialPlayerPos;
    private Quaternion initialPlayerRot;

    private bool isGameOver = false;
    private bool isPlayerDead = false;
    private Coroutine reviveCoroutine;

    void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);

        Time.timeScale = 1f;
    }

    void Start()
    {
        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        if (youDiedPanel != null)
            youDiedPanel.SetActive(false);

        if (baseHealth == null)
            baseHealth = FindFirstObjectByType<BaseHealth>();

        if (playerHealth == null)
            playerHealth = FindFirstObjectByType<PlayerHealth>();

        // 記錄玩家初始位置與朝向
        if (playerHealth != null)
        {
            // 有指定重生點：開局就把玩家傳送到重生點
            if (customSpawnPoint != null)
            {
                TeleportPlayer(customSpawnPoint.position, customSpawnPoint.rotation);
            }

            // 記錄初始位置與朝向（沒指定重生點時復活會用這個）
            initialPlayerPos = playerHealth.transform.position;
            initialPlayerRot = playerHealth.transform.rotation;
        }
    }

    // 當基地血量歸零時呼叫
    public void TriggerGameOver(string reason = "GAME OVER")
    {
        if (isGameOver) return;
        isGameOver = true;
        isPlayerDead = false;

        // 若玩家正在復活倒數中，直接中止並關閉 You Died 介面
        if (reviveCoroutine != null)
        {
            StopCoroutine(reviveCoroutine);
            reviveCoroutine = null;
        }
        if (youDiedPanel != null)
            youDiedPanel.SetActive(false);

        if (gameOverTitleText != null)
            gameOverTitleText.text = reason;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        // 暫停遊戲並顯示滑鼠游標
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void TriggerPlayerDied()
    {
        if (isGameOver || isPlayerDead) return;
        isPlayerDead = true;

        // 傳送到等待區，並暫時停用玩家操作
        if (respawnWaitPoint != null)
            TeleportPlayer(respawnWaitPoint.position, respawnWaitPoint.rotation);

        SetPlayerControl(false);

        // 可選：You Died 面板只當作倒數提示用
        if (youDiedPanel != null)
            youDiedPanel.SetActive(true);

        if (reviveButton != null)
            reviveButton.gameObject.SetActive(false); // 自動復活，不再需要按鈕

        if (reviveCoroutine != null)
            StopCoroutine(reviveCoroutine);

        reviveCoroutine = StartCoroutine(ReviveCountdownRoutine());
    }

    private IEnumerator ReviveCountdownRoutine()
    {
        float timer = reviveDelay;
        while (timer > 0f)
        {
            if (reviveCountdownText != null)
                reviveCountdownText.text = Mathf.CeilToInt(timer).ToString();

            timer -= Time.deltaTime;
            yield return null;
        }

        reviveCoroutine = null;
        RevivePlayer(); // 倒數結束自動復活
    }

    public void RevivePlayer()
    {
        if (isGameOver || !isPlayerDead) return;

        if (playerHealth != null)
        {
            Vector3 spawnPos = customSpawnPoint != null ? customSpawnPoint.position : initialPlayerPos;
            Quaternion spawnRot = customSpawnPoint != null ? customSpawnPoint.rotation : initialPlayerRot;

            TeleportPlayer(spawnPos, spawnRot);
            playerHealth.RevivePlayer();
        }

        SetPlayerControl(true);
        isPlayerDead = false;

        if (youDiedPanel != null)
            youDiedPanel.SetActive(false);
    }

    private void TeleportPlayer(Vector3 pos, Quaternion rot)
    {
        if (playerHealth == null) return;

        CharacterController cc = playerHealth.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        playerHealth.transform.SetPositionAndRotation(pos, rot);

        if (cc != null) cc.enabled = true;
    }

    // 死亡等待期間不讓玩家移動／開槍
    private void SetPlayerControl(bool enabled)
    {
        if (playerHealth == null) return;

        PlayerController pc = playerHealth.GetComponent<PlayerController>();
        if (pc != null) pc.enabled = enabled;

        ShootingController sc = playerHealth.GetComponentInChildren<ShootingController>(true);
        if (sc != null) sc.enabled = enabled;
    }

    // 綁定到 Game Over 介面的 Restart 按鈕
    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // 綁定到 Game Over 介面的離開遊戲按鈕
    public void QuitGame()
    {
        Debug.Log("離開遊戲");
        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}