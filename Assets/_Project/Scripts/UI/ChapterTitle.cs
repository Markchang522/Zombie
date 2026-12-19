using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 每一關開始時，畫面中間跳出「CHAPTER I／- 第一章 -」，上下出現電影黑邊，幾秒後淡出。
/// 會自動接上 ZombieDirector 的 onLevelStart，不用改導演的程式。
/// 用選單 Tools > 加上關卡標題 產生。
/// </summary>
public class ChapterTitle : MonoBehaviour
{
    public ZombieDirector director;
    [Tooltip("每一關的標題圖片，第 1 個對應第 1 關")]
    public Sprite[] chapterSprites;

    [Header("UI")]
    public CanvasGroup group;
    public Image title;
    public RectTransform topBar;
    public RectTransform bottomBar;

    [Header("時間")]
    public float fadeIn = 0.6f;
    public float hold = 2.6f;
    public float fadeOut = 0.9f;
    [Tooltip("黑邊高度")]
    public float barHeight = 110f;

    [Header("音效")]
    public AudioClip sting;
    [Range(0f, 1f)] public float volume = 0.9f;

    private AudioSource audioSource;
    private Coroutine running;

    void Awake()
    {
        if (director == null) director = FindAnyObjectByType<ZombieDirector>();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        if (group != null) group.alpha = 0f;
        SetBars(0f);
    }

    void OnEnable()
    {
        if (director == null) director = FindAnyObjectByType<ZombieDirector>();
        if (director != null) director.onLevelStart.AddListener(Show);
    }

    void OnDisable()
    {
        if (director != null) director.onLevelStart.RemoveListener(Show);
    }

    /// <summary>顯示第 index 關（0 開始）的標題。</summary>
    public void Show(int index)
    {
        if (chapterSprites == null || chapterSprites.Length == 0) return;
        Sprite s = chapterSprites[Mathf.Clamp(index, 0, chapterSprites.Length - 1)];
        if (index >= chapterSprites.Length) return; // 沒準備圖片的關卡就不顯示
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(Play(s));
    }

    private IEnumerator Play(Sprite s)
    {
        title.sprite = s;
        if (sting != null) audioSource.PlayOneShot(sting, volume);

        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / fadeIn);
            Set(k, Mathf.Lerp(1.12f, 1f, k));
            yield return null;
        }
        Set(1f, 1f);

        for (float t = 0f; t < hold; t += Time.unscaledDeltaTime)
        {
            title.rectTransform.localScale = Vector3.one * (1f - 0.02f * t / hold); // 慢慢縮一點點
            yield return null;
        }

        for (float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / fadeOut;
            group.alpha = k;
            SetBars(k);
            yield return null;
        }
        Set(0f, 1f);
        running = null;
    }

    private void Set(float a, float scale)
    {
        group.alpha = a;
        title.rectTransform.localScale = Vector3.one * scale;
        SetBars(a);
    }

    private void SetBars(float k)
    {
        if (topBar != null) topBar.sizeDelta = new Vector2(0f, barHeight * k);
        if (bottomBar != null) bottomBar.sizeDelta = new Vector2(0f, barHeight * k);
    }
}
