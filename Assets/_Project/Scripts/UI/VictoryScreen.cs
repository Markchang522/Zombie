using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 通關畫面：所有關卡打完（ZombieDirector 的 onAllLevelsCleared）後，
/// 畫面慢動作變暗 → 跳出 MISSION COMPLETE → 結語 → 戰績一行一行跑出來 → 評價印章蓋下去 → 按鈕。
/// 用選單 Tools > 加上通關畫面 產生。
/// </summary>
public class VictoryScreen : MonoBehaviour
{
    public ZombieDirector director;
    [Tooltip("所有關卡打完就直接跳出通關畫面（有直升機撤離結局時會關掉，改由結局演完再跳）")]
    public bool autoShowWhenCleared = true;
    [Tooltip("按「回到主畫面」要載入的場景")]
    public string titleSceneName = "Title";

    [Header("UI")]
    public CanvasGroup group;
    public Image dim;
    public RectTransform title;
    public CanvasGroup epilogue;
    public CanvasGroup statsPanel;
    public TextMeshProUGUI[] statValues = new TextMeshProUGUI[4];
    public Image rankStamp;
    [Tooltip("S、A、B、C 四張印章")]
    public Sprite[] rankSprites = new Sprite[4];
    public Button replayButton;
    public Button menuButton;
    public CanvasGroup buttons;

    [Tooltip("背景變暗的程度（0 = 不變暗，1 = 全黑）")]
    [Range(0f, 1f)] public float dimAmount = 0.7f;

    [Header("評價（基地剩餘血量比例）")]
    [Range(0f, 1f)] public float rankS = 0.9f;
    [Range(0f, 1f)] public float rankA = 0.7f;
    [Range(0f, 1f)] public float rankB = 0.4f;

    [Header("聲音")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.8f;
    [Tooltip("標題跳出、蓋印章時的重擊聲")]
    public AudioClip hit;

    private AudioSource musicSource;
    private AudioSource sfxSource;
    private bool shown;
    /// <summary>通關畫面已經出現（商店、砲台選單看到這個就不再開啟，避免關選單時把滑鼠鎖住）</summary>
    public static bool IsShowing { get; private set; }
    private float startTime = -1f;
    private int kills;
    private int deaths;
    private PlayerHealth playerHealth;
    private bool playerWasDead;
    private readonly HashSet<ZombieHealth> counted = new HashSet<ZombieHealth>();

    void Awake()
    {
        if (director == null) director = FindAnyObjectByType<ZombieDirector>();
        musicSource = gameObject.AddComponent<AudioSource>();
        sfxSource = gameObject.AddComponent<AudioSource>();
        foreach (AudioSource a in new[] { musicSource, sfxSource })
        {
            a.playOnAwake = false;
            a.spatialBlend = 0f;
            a.ignoreListenerPause = true; // 通關時其他聲音會暫停，這兩個照常播放
        }
        if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; }
        gameObject.SetActive(true);
    }

    void OnEnable()
    {
        if (director == null) director = FindAnyObjectByType<ZombieDirector>();
        if (director != null)
        {
            if (autoShowWhenCleared) director.onAllLevelsCleared.AddListener(Show);
            director.onLevelStart.AddListener(OnLevelStart);
        }
    }

    void OnDisable()
    {
        if (director != null)
        {
            director.onAllLevelsCleared.RemoveListener(Show);
            director.onLevelStart.RemoveListener(OnLevelStart);
        }
    }

    private void OnLevelStart(int index)
    {
        if (startTime < 0f) startTime = Time.time; // 從第一關開打開始計時
    }

    void Update()
    {
        if (shown) return;
        // 數死亡次數：玩家從活著變成倒地時記一次
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerHealth != null)
        {
            if (playerHealth.isDead && !playerWasDead) deaths++;
            playerWasDead = playerHealth.isDead;
        }

        // 數擊殺：殭屍死掉時記一次
        List<ZombieHealth> all = ZombieHealth.All;
        for (int i = 0; i < all.Count; i++)
        {
            ZombieHealth z = all[i];
            if (z != null && z.isDead && counted.Add(z)) kills++;
        }
    }

    /// <summary>顯示通關畫面（也可以從別的地方呼叫來測試）。</summary>
    [ContextMenu("測試：顯示通關畫面")]
    public void Show()
    {
        if (shown || GameOverManager.GameIsOver) return;
        shown = true;
        IsShowing = true;
        StartCoroutine(Sequence());
    }

    private IEnumerator Sequence()
    {
        LockGameplay();

        // 戰績（在暫停前先算好）
        float played = startTime >= 0f ? Time.time - startTime : Time.timeSinceLevelLoad;
        BaseHealth baseHp = FindAnyObjectByType<BaseHealth>();
        int hp = baseHp != null ? Mathf.Max(0, baseHp.currentHealth) : 0;
        int maxHp = baseHp != null ? Mathf.Max(1, baseHp.maxHealth) : 1;
        string[] values =
        {
            $"{(int)played / 60:00}:{(int)played % 60:00}",
            kills.ToString(),
            deaths.ToString(),
            $"{hp} / {maxHp}"
        };
        float ratio = (float)hp / maxHp;
        int rank = ratio >= rankS ? 0 : ratio >= rankA ? 1 : ratio >= rankB ? 2 : 3;

        // 準備畫面
        group.alpha = 1f;
        group.blocksRaycasts = true;
        SetAlpha(dim, 0f);
        title.gameObject.SetActive(false);
        epilogue.alpha = 0f;
        statsPanel.alpha = 0f;
        foreach (TextMeshProUGUI v in statValues) if (v != null) v.text = "";
        rankStamp.gameObject.SetActive(false);
        buttons.alpha = 0f;
        buttons.interactable = false;

        // 1. 慢動作，畫面慢慢變暗
        Time.timeScale = 0.3f;
        AudioListener.pause = true;
        if (music != null)
        {
            musicSource.clip = music;
            musicSource.loop = true;
            musicSource.volume = 0f;
            musicSource.Play();
            StartCoroutine(FadeVolume(musicVolume, 2f));
        }
        for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime)
        {
            SetAlpha(dim, Mathf.Lerp(0f, dimAmount, t / 1.5f));
            yield return null;
        }
        SetAlpha(dim, dimAmount);
        Time.timeScale = 0f;

        // 2. MISSION COMPLETE 砸下來
        title.gameObject.SetActive(true);
        if (hit != null) sfxSource.PlayOneShot(hit, 0.9f);
        CanvasGroup tg = title.GetComponent<CanvasGroup>();
        for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.45f);
            title.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, k);
            if (tg != null) tg.alpha = k;
            yield return null;
        }
        title.localScale = Vector3.one;
        if (tg != null) tg.alpha = 1f;
        yield return Wait(0.5f);

        // 3. 結語
        yield return FadeGroup(epilogue, 0.9f);
        yield return Wait(0.4f);

        // 4. 戰績一行一行跑出來
        yield return FadeGroup(statsPanel, 0.4f);
        for (int i = 0; i < statValues.Length && i < values.Length; i++)
        {
            if (statValues[i] == null) continue;
            yield return CountUp(statValues[i], values[i], i);
            yield return Wait(0.25f);
        }

        // 5. 蓋印章
        rankStamp.sprite = rankSprites[Mathf.Clamp(rank, 0, rankSprites.Length - 1)];
        rankStamp.gameObject.SetActive(true);
        if (hit != null) sfxSource.PlayOneShot(hit, 1f);
        for (float t = 0f; t < 0.22f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.22f;
            rankStamp.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.6f, 1f, k * k);
            SetAlpha(rankStamp, k);
            yield return null;
        }
        rankStamp.rectTransform.localScale = Vector3.one;
        SetAlpha(rankStamp, 1f);
        yield return Shake(statsPanel.transform.parent as RectTransform, 0.25f, 12f);

        // 6. 按鈕
        yield return Wait(0.3f);
        MakeClickable();
        if (replayButton != null) { replayButton.onClick.RemoveListener(Replay); replayButton.onClick.AddListener(Replay); }
        if (menuButton != null) { menuButton.onClick.RemoveListener(BackToMenu); menuButton.onClick.AddListener(BackToMenu); }
        buttons.interactable = true;
        buttons.blocksRaycasts = true;
        yield return FadeGroup(buttons, 0.5f);
        SelectReplay();
    }

    // 結局演出時產生的黑幕、劇情、提示等畫布可能蓋在通關畫面上面擋住滑鼠，
    // 按鈕出現時把通關畫面移到最上層，並確認滑鼠和 EventSystem 都可以用
    private void MakeClickable()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            canvas = canvas.rootCanvas;
            canvas.enabled = true;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 1000;
            if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
        }
        if (group != null)
        {
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
        }

        if (EventSystem.current == null)
        {
            EventSystem es = FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include);
            if (es != null) { es.gameObject.SetActive(true); es.enabled = true; }
            else new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        }
        UnlockCursor();
    }

    private static void UnlockCursor()
    {
        if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
        if (!Cursor.visible) Cursor.visible = true;
    }

    // 數字從 0 跑到最後的值（時間和文字直接打字效果）
    private IEnumerator CountUp(TextMeshProUGUI label, string final, int row)
    {
        float time = 0.6f;
        string digits = System.Text.RegularExpressions.Regex.Match(final, @"\d[\d,]*").Value.Replace(",", "");
        if (row == 1 || row == 2)
        {
            int target = 0;
            int.TryParse(digits, out target);
            for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
            {
                int v = Mathf.RoundToInt(target * (t / time));
                label.text = v.ToString();
                yield return null;
            }
        }
        else
        {
            for (float t = 0f; t < time * 0.5f; t += Time.unscaledDeltaTime)
            {
                label.text = final.Substring(0, Mathf.Clamp(Mathf.CeilToInt(final.Length * t / (time * 0.5f)), 0, final.Length));
                yield return null;
            }
        }
        label.text = final;
    }

    private IEnumerator Shake(RectTransform r, float time, float power)
    {
        if (r == null) yield break;
        Vector2 start = r.anchoredPosition;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            r.anchoredPosition = start + Random.insideUnitCircle * power * (1f - t / time);
            yield return null;
        }
        r.anchoredPosition = start;
    }

    private IEnumerator FadeGroup(CanvasGroup g, float time)
    {
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            g.alpha = t / time;
            yield return null;
        }
        g.alpha = 1f;
    }

    private IEnumerator FadeVolume(float to, float time)
    {
        float from = musicSource.volume;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            musicSource.volume = Mathf.Lerp(from, to, t / time);
            yield return null;
        }
        musicSource.volume = to;
    }

    private static IEnumerator Wait(float s)
    {
        yield return new WaitForSecondsRealtime(s);
    }

    private static void SetAlpha(Graphic g, float a)
    {
        if (g == null) return;
        Color c = g.color;
        c.a = a;
        g.color = c;
    }

    // 通關後不能再移動、開槍、開商店
    private void LockGameplay()
    {
        foreach (WeaponUpgradeManager shop in FindObjectsByType<WeaponUpgradeManager>())
            shop.ForceClose();
        if (TurretBuildUI.Instance != null) TurretBuildUI.Instance.ForceClose();

        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc != null)
        {
            pc.enabled = false;
            foreach (ShootingController sc in pc.GetComponentsInChildren<ShootingController>(true)) sc.enabled = false;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // 手把／鍵盤目前選的按鈕：0 = 再玩一次，1 = 回到主畫面
    private int choice;
    private bool stickHeld;
    private bool leaving;

    private void SelectReplay()
    {
        SetChoice(0);
    }

    private Button ChoiceButton(int i) { return i == 0 ? replayButton : menuButton; }

    private void SetChoice(int i)
    {
        choice = Mathf.Clamp(i, 0, 1);
        Button b = ChoiceButton(choice);
        if (b != null && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != b.gameObject)
            EventSystem.current.SetSelectedGameObject(b.gameObject); // GameAudio 會播選項移動音效
    }

    void LateUpdate()
    {
        if (!shown || leaving || buttons == null || !buttons.interactable) return;
        UnlockCursor(); // 其他腳本（關選單等）可能又把滑鼠鎖起來

        // 滑鼠點到別的按鈕時，跟著更新目前的選項
        if (EventSystem.current != null)
        {
            GameObject sel = EventSystem.current.currentSelectedGameObject;
            if (menuButton != null && sel == menuButton.gameObject) choice = 1;
            else if (replayButton != null && sel == replayButton.gameObject) choice = 0;
        }

        // 手把／鍵盤自己處理左右切換和確認，不依賴 EventSystem 的導覽（結局演出後有時候會失效）
        Gamepad pad = Gamepad.current;
        Keyboard kb = Keyboard.current;

        float x = 0f;
        if (pad != null) x = pad.leftStick.ReadValue().x + pad.dpad.ReadValue().x;
        bool left = x < -0.5f, right = x > 0.5f;
        if (kb != null)
        {
            left |= kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame;
            right |= kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;
        }
        if (left || right)
        {
            if (!stickHeld) SetChoice(left ? 0 : 1);
            stickHeld = Mathf.Abs(x) > 0.5f; // 搖桿要回中才能再切換
        }
        else stickHeld = false;

        // 選取被滑鼠點掉時，一動搖桿就選回目前的按鈕
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null &&
            pad != null && pad.leftStick.ReadValue().sqrMagnitude > 0.25f)
            SetChoice(choice);

        // 高亮目前的選項（稍微放大），手把才看得出選到哪一個
        for (int i = 0; i < 2; i++)
        {
            Button b = ChoiceButton(i);
            if (b == null) continue;
            float target = i == choice ? 1.08f : 1f;
            b.transform.localScale = Vector3.Lerp(b.transform.localScale, Vector3.one * target, Time.unscaledDeltaTime * 12f);
        }

        bool confirm = (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) ||
                       (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame));
        if (confirm)
        {
            if (choice == 0) Replay();
            else BackToMenu();
        }
    }

    public void Replay()
    {
        if (leaving) return; // EventSystem 和上面的手把處理可能同一幀都觸發
        Leave();
        ZombieDirector.RestartFromFirstLevel = true; // 從第 1 關重來，不跑教學
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void BackToMenu()
    {
        if (leaving) return;
        Leave();
        SceneManager.LoadScene(titleSceneName);
    }

    void OnDestroy()
    {
        IsShowing = false; // 重新載入場景時清掉
    }

    private void Leave()
    {
        leaving = true;
        IsShowing = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }
}
