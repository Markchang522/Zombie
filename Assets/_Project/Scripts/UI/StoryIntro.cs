using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 開場劇情：按下「遊戲開始」後，文字從畫面下方慢慢往上捲動，右下角有 SKIP 可以跳過。
/// 跳過：點 SKIP、鍵盤 Esc、手把 B／Start。按住 Enter／空白鍵／滑鼠左鍵／手把 A 可以加速。
/// 用選單 Tools > 開始畫面 > 加上開場劇情 產生。
/// </summary>
public class StoryIntro : MonoBehaviour
{
    [Tooltip("會往上捲的劇情文字")]
    public RectTransform text;
    [Tooltip("劇情背景（會慢慢推近）")]
    public RectTransform background;
    public Button skipButton;
    [Tooltip("整個劇情畫面，用來淡入")]
    public CanvasGroup group;

    [Header("捲動")]
    [Tooltip("每秒往上捲幾個像素（以 1920x1080 為準）")]
    public float scrollSpeed = 75f;
    [Tooltip("最後一句停在畫面中間後，再等幾秒才進遊戲")]
    public float holdAtEnd = 2.5f;
    [Tooltip("開始後多久才能跳過（避免按遊戲開始的那一下直接跳過）")]
    public float skipDelay = 0.6f;

    [Header("音樂")]
    [Tooltip("劇情的背景音樂（恐怖、有壓迫感）")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.8f;

    public bool IsDone { get; private set; }

    private float startTime;
    private float endY;
    private float holdTimer;
    private bool playing;
    private AudioSource musicSource;

    /// <summary>開始播放劇情。</summary>
    public void Play()
    {
        gameObject.SetActive(true);
        IsDone = false;
        playing = true;
        holdTimer = 0f;
        startTime = Time.unscaledTime;

        RectTransform area = (RectTransform)text.parent;
        float viewH = area.rect.height;
        // 文字的錨點在畫面底部中間、樞紐在文字頂端：一開始整段文字在畫面下面
        text.anchoredPosition = new Vector2(0f, 0f);
        // 結束時：文字底部（最後一句）大約停在畫面中間
        endY = text.rect.height + viewH * 0.45f;

        if (skipButton != null)
        {
            skipButton.onClick.RemoveListener(Skip);
            skipButton.onClick.AddListener(Skip);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); // 手把 A 用來加速，不要直接按到 SKIP
        }
        StartCoroutine(FadeIn());

        if (music != null)
        {
            if (musicSource == null) musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.clip = music;
            musicSource.loop = true;
            musicSource.playOnAwake = false;
            musicSource.ignoreListenerPause = true; // 結局時其他聲音會暫停，劇情音樂照常播放
            musicSource.volume = 0f;
            musicSource.Play();
            StartCoroutine(FadeMusic(musicVolume, 1.5f));
        }
    }

    private IEnumerator FadeMusic(float to, float time)
    {
        if (musicSource == null) yield break;
        float from = musicSource.volume;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            musicSource.volume = Mathf.Lerp(from, to, t / time);
            yield return null;
        }
        musicSource.volume = to;
    }

    public void Skip()
    {
        if (!playing || Time.unscaledTime - startTime < skipDelay) return;
        Finish();
    }

    private void Finish()
    {
        playing = false;
        IsDone = true;
        if (skipButton != null) skipButton.interactable = false;
        if (musicSource != null)
        {
            StopAllCoroutines();
            StartCoroutine(FadeMusic(0f, 0.8f)); // 跟畫面一起淡出
        }
    }

    private IEnumerator FadeIn()
    {
        if (group == null) yield break;
        for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / 0.8f;
            yield return null;
        }
        group.alpha = 1f;
    }

    void Update()
    {
        if (!playing) return;
        float dt = Time.unscaledDeltaTime;

        if (background != null)
        {
            float z = 1.02f + (Time.unscaledTime - startTime) * 0.004f;
            background.localScale = new Vector3(z, z, 1f);
        }

        Vector2 p = text.anchoredPosition;
        if (p.y < endY)
        {
            // 按住 Enter／A／滑鼠可以加速
            bool fast = (Keyboard.current != null && (Keyboard.current.enterKey.isPressed || Keyboard.current.spaceKey.isPressed)) ||
                        (Gamepad.current != null && Gamepad.current.buttonSouth.isPressed) ||
                        (Mouse.current != null && Mouse.current.leftButton.isPressed);
            if (Time.unscaledTime - startTime < skipDelay) fast = false;
            p.y = Mathf.Min(endY, p.y + scrollSpeed * (fast ? 4f : 1f) * dt);
            text.anchoredPosition = p;
        }
        else
        {
            holdTimer += dt;
            if (holdTimer >= holdAtEnd) Finish();
        }

        bool skipKey = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                       (Gamepad.current != null && (Gamepad.current.buttonEast.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame));
        if (skipKey) Skip();
    }
}
