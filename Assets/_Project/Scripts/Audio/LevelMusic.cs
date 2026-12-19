using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 關卡音樂：每一關有自己的背景音樂，進到下一關時慢慢換歌。
///  - 教學和第 1 關：Level1_Music
///  - 第 2 關：Level2_Music
///  - 第 3 關：Level3_Music
///  - Boss 關：音樂先淡出，Mapu 出場後由 GameAudio 播 Boss 音樂
/// 音樂放在 Resources/Music/ 裡，會自動執行，不用掛在物件上。
/// </summary>
public static class LevelMusic
{
    /// <summary>換歌時淡出＋淡入總共幾秒</summary>
    public const float CrossfadeTime = 4f;

    private static ZombieDirector director;
    private static AudioClip[] clips;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Setup();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Setup(); }

    static void Setup()
    {
        if (director != null) director.onLevelStart.RemoveListener(OnLevelStart);
        director = Object.FindAnyObjectByType<ZombieDirector>();
        if (director == null) return; // 開始畫面之類沒有關卡的場景

        clips = new[]
        {
            Resources.Load<AudioClip>("Music/Level1_Music"),
            Resources.Load<AudioClip>("Music/Level2_Music"),
            Resources.Load<AudioClip>("Music/Level3_Music"),
        };
        director.onLevelStart.AddListener(OnLevelStart);

        // 一進遊戲（教學、倒數）就先播第一首；從後面關卡開始測試時播那一關的
        // （等一幀再播，避免被 GameAudio 換場景時的重設蓋掉）
        int start = Mathf.Clamp(director.startLevelIndex, 0, 99);
        if (ZombieDirector.RestartFromFirstLevel) start = 0;
        GameObject go = new GameObject("LevelMusicStarter");
        go.AddComponent<LevelMusicStarter>().clip = ClipFor(start);
    }

    static void OnLevelStart(int index)
    {
        GameAudio.CrossfadeMusic(ClipFor(index), CrossfadeTime);
    }

    static AudioClip ClipFor(int index)
    {
        if (director == null || clips == null) return null;
        if (index >= 0 && index < director.levels.Count)
        {
            string name = director.levels[index].levelName;
            if (!string.IsNullOrEmpty(name) && name.ToUpper().Contains("BOSS")) return null; // Boss 關交給 Boss 音樂
        }
        return index >= 0 && index < clips.Length ? clips[index] : null;
    }
}

/// <summary>場景開始後播第一首關卡音樂，播完就把自己刪掉</summary>
public class LevelMusicStarter : MonoBehaviour
{
    public AudioClip clip;

    System.Collections.IEnumerator Start()
    {
        yield return null;
        GameAudio.CrossfadeMusic(clip, 2f);
        Destroy(gameObject);
    }
}
