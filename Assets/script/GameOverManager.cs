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

    // 當玩家血量歸零時呼叫（遊戲持續進行，不暫停 Time.timeScale）
    public void TriggerPlayerDied()
    {
        if (isGameOver || isPlayerDead) return;
        isPlayerDead = true;

        if (youDiedPanel != null)
            youDiedPanel.SetActive(true);

        // 解鎖游標讓玩家等倒數完可以點按鈕
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (reviveCoroutine != null)
            StopCoroutine(reviveCoroutine);

        reviveCoroutine = StartCoroutine(ReviveCountdownRoutine());
    }

    private IEnumerator ReviveCountdownRoutine()
    {
        // 一開始鎖定按鈕（變暗、無法點選）
        if (reviveButton != null)
            reviveButton.interactable = false;

        float timer = reviveDelay;
        while (timer > 0f)
        {
            if (reviveCountdownText != null)
                reviveCountdownText.text = Mathf.CeilToInt(timer).ToString();

            timer -= Time.deltaTime;
            yield return null;
        }

        // 倒數結束：顯示 0 並亮起按鈕（若希望倒數完直接隱藏數字，可把 "0" 改成 ""）
        if (reviveCountdownText != null)
            reviveCountdownText.text = "0";

        if (reviveButton != null)
            reviveButton.interactable = true;

        reviveCoroutine = null;
    }

    // 綁定到 You Died 介面的 Revive 按鈕
    public void RevivePlayer()
    {
        if (isGameOver || !isPlayerDead) return;

        if (playerHealth != null)
        {
            Vector3 spawnPos = customSpawnPoint != null ? customSpawnPoint.position : initialPlayerPos;
            Quaternion spawnRot = customSpawnPoint != null ? customSpawnPoint.rotation : initialPlayerRot;

            // 若玩家有掛 CharacterController，傳送位置前需先暫時關閉再開啟，避免座標被覆蓋
            CharacterController cc = playerHealth.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            playerHealth.transform.SetPositionAndRotation(spawnPos, spawnRot);

            if (cc != null) cc.enabled = true;

            // 呼叫 PlayerHealth 裡的復活方法回滿血量（不動基地血量）
            playerHealth.SendMessage("RevivePlayer", SendMessageOptions.DontRequireReceiver);
        }

        isPlayerDead = false;

        if (youDiedPanel != null)
            youDiedPanel.SetActive(false);

        // 恢復鎖定準心游標
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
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