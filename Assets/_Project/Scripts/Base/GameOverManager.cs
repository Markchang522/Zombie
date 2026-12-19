using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class GameOverManager : MonoBehaviour
{
    public static GameOverManager Instance;

    /// <summary>遊戲是否已經結束（基地被破壞）：商店、砲台選單看到這個就關掉、不能再開</summary>
    public static bool GameIsOver => Instance != null && Instance.isGameOver;

    [Header("Game Over UI (基地血量歸零)")]
    public GameObject gameOverPanel;
    public TextMeshProUGUI gameOverTitleText;

    [Header("Base Destroyed（基地被破壞的演出）")]
    [Tooltip("勾選：基地被破壞時先播連環爆炸、鏡頭晃動、畫面變灰（跟死亡一樣），再顯示 Game Over")]
    public bool playBaseDestroyedSequence = true;
    [Tooltip("演出期間的慢動作倍率（1 = 正常速度）")]
    [Range(0.1f, 1f)] public float baseDestroyedSlowMotion = 0.5f;
    [Tooltip("爆炸結束後，停在俯視畫面多久才跳出 Game Over（秒，真實時間）")]
    public float baseDestroyedHoldTime = 3f;
    [Tooltip("Game Over 面板背景的不透明度（調低才看得到後面的灰色畫面，1 = 原本的不透明底色）")]
    [Range(0f, 1f)] public float gameOverPanelAlpha = 0.2f;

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

    [Header("Death Spectator Camera（死亡等待時的自由攝影機）")]
    [Tooltip("勾選：死亡等待復活時改成可以自由移動的攝影機，不再是黑畫面")]
    public bool useSpectatorCamera = true;
    [Tooltip("可選：不指定會在遊戲開始時自動產生一台")]
    public FreeSpectatorCamera spectatorCamera;
    [Tooltip("自由攝影機時，You Died 面板背景的不透明度（0 = 完全透明，1 = 原本的黑底）")]
    [Range(0f, 1f)]
    public float spectatorPanelAlpha = 0.15f;
    [Tooltip("在畫面下方顯示自由攝影機的操作提示")]
    public bool showSpectatorHint = true;

    private Vector3 initialPlayerPos;
    private Quaternion initialPlayerRot;

    private bool isGameOver = false;
    private bool isPlayerDead = false;
    private Coroutine reviveCoroutine;
    private Image youDiedBackground;
    private Color youDiedBackgroundColor;
    private GameObject spectatorHint;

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

        if (youDiedPanel != null)
        {
            youDiedBackground = youDiedPanel.GetComponent<Image>();
            if (youDiedBackground != null) youDiedBackgroundColor = youDiedBackground.color;
        }

        if (useSpectatorCamera && spectatorCamera == null)
        {
            // 先關掉再加元件，避免和玩家的攝影機同時有兩個 AudioListener
            GameObject camObj = new GameObject("SpectatorCamera");
            camObj.SetActive(false);
            camObj.AddComponent<Camera>();
            spectatorCamera = camObj.AddComponent<FreeSpectatorCamera>();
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

        CloseGameplayMenus();

        bool baseDestroyed = baseHealth != null && baseHealth.isDestroyed;
        if (baseDestroyed && playBaseDestroyedSequence)
        {
            StartCoroutine(BaseDestroyedSequence(reason));
            return;
        }

        StopSpectating();
        ShowGameOverPanel(reason, false);
    }

    // 基地被破壞：爆炸 + 鏡頭晃動 + 畫面變灰（慢動作），播完才跳出 Game Over
    private IEnumerator BaseDestroyedSequence(string reason)
    {
        SetPlayerControl(false);

        // 死亡等待中就沿用自由攝影機（已經是灰色畫面），否則用玩家的攝影機
        bool spectating = spectatorCamera != null && spectatorCamera.IsActive;
        Camera cam = spectating ? spectatorCamera.GetComponent<Camera>() : (playerHealth != null ? GetPlayerCamera() : Camera.main);
        float playerScale = playerHealth != null ? playerHealth.transform.lossyScale.y : 1f;

        BaseDestroyedEffect fx = gameObject.AddComponent<BaseDestroyedEffect>();
        fx.CopyLookFrom(spectatorCamera);
        fx.Play(baseHealth.transform, cam, playerScale);

        Time.timeScale = baseDestroyedSlowMotion;
        yield return new WaitForSecondsRealtime(fx.Duration + Mathf.Max(0f, baseDestroyedHoldTime));

        ShowGameOverPanel(reason, true);
    }

    private void ShowGameOverPanel(string reason, bool seeThrough)
    {
        if (gameOverTitleText != null)
            gameOverTitleText.text = reason;

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);

            // 背景調成半透明，看得到後面灰掉的戰場（跟死亡畫面一樣）
            Image bg = gameOverPanel.GetComponent<Image>();
            if (bg != null && seeThrough)
            {
                Color c = bg.color;
                c.a = gameOverPanelAlpha;
                bg.color = c;
            }
        }

        // 暫停遊戲並顯示滑鼠游標
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SetupGamepadButtons();
        SelectFirstGameOverButton();

        if (GameAudio.Sounds != null) GameAudio.PlayUI(GameAudio.Sounds.gameOver);
    }

    // 關掉補給商店和砲台建造選單（只關畫面，不恢復時間和操作）
    private void CloseGameplayMenus()
    {
        foreach (WeaponUpgradeManager shop in FindObjectsByType<WeaponUpgradeManager>(FindObjectsSortMode.None))
            shop.ForceClose();
        if (TurretBuildUI.Instance != null) TurretBuildUI.Instance.ForceClose();
    }

    // ---------------- Game Over 畫面的手把操作 ----------------

    private Button[] gameOverButtons = new Button[0];

    // 選取中的按鈕要看得出來（預設的選取色幾乎是白色），手把才知道現在停在哪個按鈕
    private void SetupGamepadButtons()
    {
        if (gameOverPanel == null) return;
        gameOverButtons = gameOverPanel.GetComponentsInChildren<Button>(false);
        foreach (Button b in gameOverButtons)
        {
            ColorBlock colors = b.colors;
            colors.selectedColor = new Color(1f, 0.8f, 0.3f, 1f);
            colors.highlightedColor = new Color(1f, 0.9f, 0.55f, 1f);
            b.colors = colors;

            Navigation nav = b.navigation;
            nav.mode = Navigation.Mode.Automatic;
            b.navigation = nav;
        }
    }

    private void SelectFirstGameOverButton()
    {
        if (UnityEngine.EventSystems.EventSystem.current == null) return;
        foreach (Button b in gameOverButtons)
        {
            if (b != null && b.IsInteractable() && b.gameObject.activeInHierarchy)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(b.gameObject);
                return;
            }
        }
    }

    void Update()
    {
        // Game Over 畫面：滑鼠點到空白處會取消選取，手把一動就重新選第一個按鈕
        if (!isGameOver || gameOverPanel == null || !gameOverPanel.activeInHierarchy) return;
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null || es.currentSelectedGameObject != null) return;

        var pad = UnityEngine.InputSystem.Gamepad.current;
        bool padUsed = pad != null && (pad.leftStick.ReadValue().sqrMagnitude > 0.25f ||
                                       pad.dpad.ReadValue().sqrMagnitude > 0.25f ||
                                       pad.buttonSouth.wasPressedThisFrame);
        if (padUsed) SelectFirstGameOverButton();
    }

    public void TriggerPlayerDied()
    {
        if (isGameOver || isPlayerDead) return;
        isPlayerDead = true;

        // 要在傳送之前開始，自由攝影機才會從玩家死掉的位置出發
        bool spectating = StartSpectating();

        // 傳送到等待區，並暫時停用玩家操作
        if (respawnWaitPoint != null)
            TeleportPlayer(respawnWaitPoint.position, respawnWaitPoint.rotation);

        SetPlayerControl(false);

        // 可選：You Died 面板只當作倒數提示用
        if (youDiedPanel != null)
            youDiedPanel.SetActive(true);

        // 自由攝影機時把黑底調成半透明，看得到外面的戰場
        if (youDiedBackground != null)
        {
            Color c = youDiedBackgroundColor;
            if (spectating) c.a = spectatorPanelAlpha;
            youDiedBackground.color = c;
        }

        if (spectatorHint == null && spectating && showSpectatorHint)
            spectatorHint = CreateSpectatorHint();
        if (spectatorHint != null)
            spectatorHint.SetActive(spectating);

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

        StopSpectating();
        SetPlayerControl(true);
        isPlayerDead = false;

        if (youDiedPanel != null)
            youDiedPanel.SetActive(false);
    }

    private bool StartSpectating()
    {
        if (!useSpectatorCamera || spectatorCamera == null || playerHealth == null) return false;

        Camera playerCamera = GetPlayerCamera();
        if (playerCamera == null) return false;

        spectatorCamera.Begin(playerCamera);
        return true;
    }

    private void StopSpectating()
    {
        if (spectatorCamera != null) spectatorCamera.End();
    }

    private Camera GetPlayerCamera()
    {
        PlayerController pc = playerHealth.GetComponent<PlayerController>();
        if (pc != null && pc.cameraTransform != null)
        {
            Camera cam = pc.cameraTransform.GetComponent<Camera>();
            if (cam != null) return cam;
        }

        Camera child = playerHealth.GetComponentInChildren<Camera>();
        return child != null ? child : Camera.main;
    }

    // 在 You Died 面板下方加一行操作提示（字型沿用倒數文字）
    private GameObject CreateSpectatorHint()
    {
        if (youDiedPanel == null) return null;

        GameObject go = new GameObject("SpectatorHint", typeof(RectTransform));
        go.layer = youDiedPanel.layer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(youDiedPanel.transform, false);
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 40f);
        rect.sizeDelta = new Vector2(0f, 60f);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        if (reviveCountdownText != null) text.font = reviveCountdownText.font;
        text.text = "LS Move    RS Look    RT / LT Up / Down    L3 Fast";
        text.fontSize = 30f;
        text.color = new Color(1f, 1f, 1f, 0.85f);
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return go;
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
        // 重新開始：跳過教學，直接從第 1 關開始（ZombieDirector 載入後會讀這個旗標）
        ZombieDirector.RestartFromFirstLevel = true;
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