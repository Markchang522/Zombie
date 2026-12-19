using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 遊戲開始畫面：標題輕輕上下浮動、按鈕呼吸閃爍，按「遊戲開始」後畫面淡出並載入遊戲場景。
/// 可用滑鼠點按鈕、鍵盤 Enter／空白鍵、手把 A／Start。
/// 用選單 Tools > 建立開始畫面 產生。
/// </summary>
public class TitleScreen : MonoBehaviour
{
    [Tooltip("按下遊戲開始後要載入的場景（要加在 Build Settings 裡）")]
    public string gameSceneName = "s1";

    [Header("UI")]
    public Button startButton;
    public RectTransform logo;
    [Tooltip("背景圖（會慢慢推近）")]
    public RectTransform background;
    [Tooltip("火星粒子放這底下（程式自動產生）")]
    public RectTransform embersRoot;
    public int emberCount = 40;
    [Tooltip("全螢幕黑色圖片，用來淡出")]
    public Image fade;
    [Tooltip("開場劇情（可留空，留空就直接進遊戲）")]
    public StoryIntro story;

    [Header("Animation")]
    public float logoBobHeight = 6f;
    public float logoBobSpeed = 1.5f;
    public float buttonPulse = 0.04f;
    public float fadeTime = 0.8f;

    [Header("Sound")]
    [Tooltip("按下遊戲開始時播放（例如殭屍吼叫）")]
    public AudioClip startSound;

    private Vector2 logoStart;
    private RectTransform[] embers;
    private Vector2[] emberVel;
    private bool starting;
    private AudioSource audioSource;

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (logo != null) logoStart = logo.anchoredPosition;
        if (startButton != null) startButton.onClick.AddListener(StartGame);

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        if (fade != null)
        {
            fade.raycastTarget = false;
            StartCoroutine(Fade(1f, 0f, 0.6f)); // 進場淡入
        }

        if (story != null) story.gameObject.SetActive(false);
        CreateEmbers();
        SelectStartButton();
    }

    private void CreateEmbers()
    {
        if (embersRoot == null) return;
        embers = new RectTransform[emberCount];
        emberVel = new Vector2[emberCount];
        for (int i = 0; i < emberCount; i++)
        {
            GameObject go = new GameObject("Ember", typeof(RectTransform));
            RectTransform r = go.GetComponent<RectTransform>();
            r.SetParent(embersRoot, false);
            float s = Random.Range(3f, 8f);
            r.sizeDelta = new Vector2(s, s);
            Image img = go.AddComponent<Image>();
            img.color = new Color(1f, Random.Range(0.35f, 0.7f), 0.1f, Random.Range(0.4f, 0.9f));
            img.raycastTarget = false;
            embers[i] = r;
            ResetEmber(i, true);
        }
    }

    private void ResetEmber(int i, bool anywhere)
    {
        Rect area = embersRoot.rect;
        float x = Random.Range(area.xMin, area.xMax);
        float y = anywhere ? Random.Range(area.yMin, area.yMax) : area.yMin - 10f;
        embers[i].anchoredPosition = new Vector2(x, y);
        emberVel[i] = new Vector2(Random.Range(-20f, 20f), Random.Range(40f, 120f));
    }

    private void UpdateEmbers(float dt)
    {
        if (embers == null) return;
        Rect area = embersRoot.rect;
        for (int i = 0; i < embers.Length; i++)
        {
            Vector2 p = embers[i].anchoredPosition + emberVel[i] * dt;
            p.x += Mathf.Sin(Time.unscaledTime * 2f + i) * 15f * dt;
            embers[i].anchoredPosition = p;
            if (p.y > area.yMax + 10f) ResetEmber(i, false);
        }
    }

    void Update()
    {
        float t = Time.unscaledTime;

        // 背景慢慢推近又拉遠
        if (background != null)
        {
            float z = 1.03f + Mathf.Sin(t * 0.08f) * 0.03f;
            background.localScale = new Vector3(z, z, 1f);
        }
        UpdateEmbers(Time.unscaledDeltaTime);

        if (logo != null)
        {
            logo.anchoredPosition = logoStart + Vector2.up * Mathf.Sin(t * logoBobSpeed) * logoBobHeight;
            logo.localRotation = Quaternion.identity;
        }

        if (startButton != null && !starting)
        {
            float s = 1f + Mathf.Sin(t * 4f) * buttonPulse;
            startButton.transform.localScale = new Vector3(s, s, 1f);
        }

        if (starting) return;

        bool keyboard = Keyboard.current != null &&
            (Keyboard.current.enterKey.wasPressedThisFrame ||
             Keyboard.current.numpadEnterKey.wasPressedThisFrame ||
             Keyboard.current.spaceKey.wasPressedThisFrame);
        bool pad = Gamepad.current != null &&
            (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame);

        if (keyboard || pad) StartGame();

        // 手把：選取被滑鼠點掉時重新選回按鈕
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null) SelectStartButton();
    }

    public void StartGame()
    {
        if (starting) return;
        starting = true;

        if (startButton != null)
        {
            startButton.interactable = false;
            startButton.transform.localScale = Vector3.one * 0.95f; // 按下去的感覺
        }
        if (startSound != null) audioSource.PlayOneShot(startSound);

        StartCoroutine(LoadGame());
    }

    private IEnumerator LoadGame()
    {
        yield return Fade(0f, 1f, fadeTime);

        // 先播開場劇情，播完或按 SKIP 才開始載入遊戲場景
        // （在編輯器裡載入 s1 會卡住畫面一下，放在黑幕後面才不會卡在開始畫面）
        if (story != null)
        {
            // 開場劇情的配樂：有放 Resources/Music/Prologue_Music 就用它（末日來臨的感覺）
            AudioClip prologue = Resources.Load<AudioClip>("Music/Prologue_Music");
            if (prologue != null) story.music = prologue;
            story.Play();
            yield return Fade(1f, 0f, 0.6f);
            while (!story.IsDone) yield return null;
            yield return Fade(0f, 1f, fadeTime);
            story.gameObject.SetActive(false);
        }

        yield return null; // 讓黑幕先畫出來
        AsyncOperation op = SceneManager.LoadSceneAsync(gameSceneName);
        if (op == null)
        {
            Debug.LogError($"[Title] 找不到場景 {gameSceneName}，請確認它有加在 Build Settings 裡。", this);
            yield return Fade(1f, 0f, 0.3f);
            starting = false;
            if (startButton != null) startButton.interactable = true;
        }
    }

    private IEnumerator Fade(float from, float to, float time)
    {
        if (fade == null) yield break;
        fade.gameObject.SetActive(true);
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            SetFade(Mathf.Lerp(from, to, t / time));
            yield return null;
        }
        SetFade(to);
    }

    private void SetFade(float a)
    {
        Color c = fade.color;
        c.a = a;
        fade.color = c;
    }

    private void SelectStartButton()
    {
        if (startButton != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(startButton.gameObject);
        }
    }
}
