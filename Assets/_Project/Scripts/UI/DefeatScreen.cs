using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 遊戲失敗畫面（跟通關畫面同一套風格）：基地被破壞、GameOverManager 跳出 Game Over 時，
/// 改成顯示這個畫面：MISSION FAILED → 結語 → 戰績 → 「失守」印章 → 再試一次／回到主畫面。
/// 用選單 Tools > 加上失敗畫面 產生。
/// </summary>
public class DefeatScreen : MonoBehaviour
{
    public ZombieDirector director;
    public string titleSceneName = "Title";

    [Header("UI")]
    public CanvasGroup group;
    public Image dim;
    public RectTransform title;
    public CanvasGroup epilogue;
    public CanvasGroup statsPanel;
    public TextMeshProUGUI[] statValues = new TextMeshProUGUI[4];
    public Image stamp;
    public Button retryButton;
    public Button menuButton;
    public CanvasGroup buttons;
    [Range(0f, 1f)] public float dimAmount = 0.75f;
    [Tooltip("失敗後先播的後序劇情（右下角可以 SKIP），留空就直接顯示失敗畫面")]
    public StoryIntro afterStory;

    [Header("聲音")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.8f;
    public AudioClip hit;

    private AudioSource musicSource, sfxSource;
    private bool shown;
    private float startTime = -1f;
    private int kills, deaths;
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
            a.ignoreListenerPause = true;
        }
        if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; }
    }

    void Start()
    {
        HideOldPanel();
    }

    // 原本的 Game Over 面板改成永遠看不到（不用刪掉也不會閃一下）
    private void HideOldPanel()
    {
        GameOverManager gm = GameOverManager.Instance;
        if (gm == null || gm.gameOverPanel == null) return;
        CanvasGroup cg = gm.gameOverPanel.GetComponent<CanvasGroup>();
        if (cg == null) cg = gm.gameOverPanel.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.interactable = false;
        cg.blocksRaycasts = false;
    }

    void OnEnable()
    {
        if (director == null) director = FindAnyObjectByType<ZombieDirector>();
        if (director != null) director.onLevelStart.AddListener(OnLevelStart);
    }

    void OnDisable()
    {
        if (director != null) director.onLevelStart.RemoveListener(OnLevelStart);
    }

    private void OnLevelStart(int index)
    {
        if (startTime < 0f) startTime = Time.time;
    }

    void Update()
    {
        if (shown) return;

        // 戰績：擊殺、死亡次數
        List<ZombieHealth> all = ZombieHealth.All;
        for (int i = 0; i < all.Count; i++)
        {
            ZombieHealth z = all[i];
            if (z != null && z.isDead && counted.Add(z)) kills++;
        }
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerHealth != null)
        {
            if (playerHealth.isDead && !playerWasDead) deaths++;
            playerWasDead = playerHealth.isDead;
        }

        // 遊戲失敗：GameOverManager 演完基地爆炸、把時間停住的時候，換成這個畫面
        //（原本的 Game Over 面板還在的話會自動藏起來；刪掉也沒關係）
        GameOverManager gm = GameOverManager.Instance;
        bool panelShown = gm != null && gm.gameOverPanel != null && gm.gameOverPanel.activeSelf;
        if (GameOverManager.GameIsOver && (panelShown || Time.timeScale == 0f))
        {
            if (panelShown) { HideOldPanel(); gm.gameOverPanel.SetActive(false); }
            Show();
        }
    }

    [ContextMenu("測試：顯示失敗畫面")]
    public void Show()
    {
        if (shown) return;
        shown = true;
        StartCoroutine(Sequence());
    }

    private IEnumerator Sequence()
    {
        Time.timeScale = 0f;
        // 遊戲裡的聲音（砲台循環噴火聲、殭屍、槍聲…）全部暫停；失敗音樂、劇情音樂有 ignoreListenerPause 照常播放
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        float played = startTime >= 0f ? Time.time - startTime : Time.timeSinceLevelLoad;
        int total = director != null ? director.levels.Count : 0;
        int reached = director != null ? Mathf.Clamp(director.CurrentLevelIndex + 1, 0, total) : 0;
        string[] values =
        {
            $"{(int)played / 60:00}:{(int)played % 60:00}",
            kills.ToString(),
            deaths.ToString(),
            $"{reached} / {total}"
        };

        group.alpha = 1f;
        group.blocksRaycasts = true;
        SetAlpha(dim, 0f);
        title.gameObject.SetActive(false);
        epilogue.alpha = 0f;
        statsPanel.alpha = 0f;
        foreach (TextMeshProUGUI v in statValues) if (v != null) v.text = "";
        stamp.gameObject.SetActive(false);
        buttons.alpha = 0f;
        buttons.interactable = false;

        if (music != null)
        {
            musicSource.clip = music;
            musicSource.loop = true;
            musicSource.volume = 0f;
            musicSource.Play();
            StartCoroutine(FadeVolume(musicVolume, 2.5f));
        }

        if (afterStory != null)
        {
            // 0. 畫面慢慢變黑 → 失敗後序劇情（可跳過）→ 再慢慢亮回來
            for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime)
            {
                SetAlpha(dim, Mathf.Lerp(0f, 1f, t / 1.5f));
                yield return null;
            }
            SetAlpha(dim, 1f);
            afterStory.Play();
            while (!afterStory.IsDone) yield return null;
            if (afterStory.group != null)
            {
                for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime)
                {
                    afterStory.group.alpha = 1f - t / 0.8f;
                    yield return null;
                }
            }
            afterStory.gameObject.SetActive(false);
            for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime)
            {
                SetAlpha(dim, Mathf.Lerp(1f, dimAmount, t / 1.2f));
                yield return null;
            }
            SetAlpha(dim, dimAmount);
        }
        else
        {
            // 1. 畫面變暗（帶一點血紅）
            for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime)
            {
                SetAlpha(dim, Mathf.Lerp(0f, dimAmount, t / 1.2f));
                yield return null;
            }
            SetAlpha(dim, dimAmount);
        }

        // 2. MISSION FAILED 砸下來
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
        yield return Shake(title, 0.3f, 14f);
        yield return Wait(0.4f);

        // 3. 結語
        yield return FadeGroup(epilogue, 0.9f);
        yield return Wait(0.4f);

        // 4. 戰績
        yield return FadeGroup(statsPanel, 0.4f);
        for (int i = 0; i < statValues.Length && i < values.Length; i++)
        {
            if (statValues[i] == null) continue;
            yield return CountUp(statValues[i], values[i], i);
            yield return Wait(0.25f);
        }

        // 5. 「失守」印章
        stamp.gameObject.SetActive(true);
        if (hit != null) sfxSource.PlayOneShot(hit, 1f);
        for (float t = 0f; t < 0.22f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.22f;
            stamp.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.6f, 1f, k * k);
            SetAlpha(stamp, k);
            yield return null;
        }
        stamp.rectTransform.localScale = Vector3.one;
        SetAlpha(stamp, 1f);
        yield return Shake(statsPanel.transform.parent as RectTransform, 0.25f, 12f);

        // 6. 按鈕
        yield return Wait(0.3f);
        buttons.interactable = true;
        yield return FadeGroup(buttons, 0.5f);
        if (retryButton != null) retryButton.onClick.AddListener(Retry);
        if (menuButton != null) menuButton.onClick.AddListener(BackToMenu);
        SelectRetry();
    }

    private IEnumerator CountUp(TextMeshProUGUI label, string final, int row)
    {
        if (row == 1 || row == 2)
        {
            int target;
            int.TryParse(final, out target);
            for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                label.text = Mathf.RoundToInt(target * (t / 0.6f)).ToString();
                yield return null;
            }
        }
        else
        {
            for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                label.text = final.Substring(0, Mathf.Clamp(Mathf.CeilToInt(final.Length * t / 0.3f), 0, final.Length));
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

    private static IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

    private static void SetAlpha(Graphic g, float a)
    {
        if (g == null) return;
        Color c = g.color;
        c.a = a;
        g.color = c;
    }

    private void SelectRetry()
    {
        if (retryButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(retryButton.gameObject);
    }

    void LateUpdate()
    {
        if (!shown || buttons == null || !buttons.interactable || EventSystem.current == null) return;
        if (EventSystem.current.currentSelectedGameObject != null) return;
        Gamepad pad = Gamepad.current;
        if (pad != null && (pad.leftStick.ReadValue().sqrMagnitude > 0.25f || pad.dpad.ReadValue().sqrMagnitude > 0.25f ||
                            pad.buttonSouth.wasPressedThisFrame))
            SelectRetry();
    }

    public void Retry()
    {
        musicSource.Stop();
        AudioListener.pause = false;
        if (GameOverManager.Instance != null) { GameOverManager.Instance.RestartGame(); return; }
        Time.timeScale = 1f;
        ZombieDirector.RestartFromFirstLevel = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void BackToMenu()
    {
        musicSource.Stop();
        AudioListener.pause = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(titleSceneName);
    }
}
