using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class GameOverManager : MonoBehaviour
{
    public static GameOverManager Instance;

    [Header("UI References")]
    public GameObject gameOverPanel;
    public TextMeshProUGUI gameOverTitleText;

    [Header("Target References")]
    public BaseHealth baseHealth;
    public PlayerHealth playerHealth;

    private bool isGameOver = false;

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

        if (baseHealth == null)
            baseHealth = FindFirstObjectByType<BaseHealth>();

        if (playerHealth == null)
            playerHealth = FindFirstObjectByType<PlayerHealth>();
    }

    public void TriggerGameOver(string reason = "GAME OVER")
    {
        if (isGameOver) return;
        isGameOver = true;

        if (gameOverTitleText != null)
            gameOverTitleText.text = reason;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        // 暫停遊戲並顯示滑鼠游標
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // 選項 1：重新開始
    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // 選項 2：復活再繼續（回滿城堡與玩家血量並繼續遊戲）
    public void ReviveAndContinue()
    {
        if (baseHealth != null)
        {
            baseHealth.ReviveBase();
        }

        if (playerHealth != null)
        {
            // 若玩家已死亡，這裡會呼叫復活函式（下一步幫你加進 PlayerHealth）
            playerHealth.SendMessage("RevivePlayer", SendMessageOptions.DontRequireReceiver);
        }

        isGameOver = false;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        // 恢復遊戲時間並鎖定準心游標
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // 選項 3：離開遊戲
    public void QuitGame()
    {
        Debug.Log("離開遊戲");
        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}