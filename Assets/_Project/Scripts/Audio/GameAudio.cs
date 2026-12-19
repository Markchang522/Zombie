using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// 全遊戲音效播放器：讀取 Resources/GameSounds，提供 PlayUI（2D）／PlayAt（3D）／音樂播放，
/// 並自動監聽遊戲事件播音效，原本的腳本不用改：
///   花錢（購買／建造砲台）、錢不夠、賺錢、選單開關、選項移動、玩家受傷／死亡、基地被攻擊、
///   關卡開始／過關／全破、Boss 出場換音樂、遊戲結束停音樂。
/// 遊戲開始時自動產生（跨場景保留），場景不需要設定。
/// </summary>
public class GameAudio : MonoBehaviour
{
    private static GameAudio instance;
    private static GameSounds sounds;
    private static bool soundsLoaded;

    /// <summary>音效設定檔（Resources/GameSounds），沒有的話回傳 null</summary>
    public static GameSounds Sounds
    {
        get
        {
            if (!soundsLoaded)
            {
                soundsLoaded = true;
                sounds = Resources.Load<GameSounds>("GameSounds");
                if (sounds == null) Debug.LogWarning("[GameAudio] 找不到 Resources/GameSounds，所有額外音效都不會播。");
            }
            return sounds;
        }
    }

    private AudioSource uiSource;
    private AudioSource musicSource;
    private AudioClip currentMusic;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        sounds = null;
        soundsLoaded = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (instance != null) return;
        GameObject go = new GameObject("GameAudio");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameAudio>();
    }

    void Awake()
    {
        uiSource = gameObject.AddComponent<AudioSource>();
        uiSource.playOnAwake = false;
        uiSource.spatialBlend = 0f;
        uiSource.ignoreListenerPause = true;

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
        musicSource.ignoreListenerPause = true;

        MoneyManager.MoneySpent += OnMoneySpent;
        MoneyManager.MoneyDenied += OnMoneyDenied;
        MoneyManager.MoneyGained += OnMoneyGained;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    void OnDestroy()
    {
        MoneyManager.MoneySpent -= OnMoneySpent;
        MoneyManager.MoneyDenied -= OnMoneyDenied;
        MoneyManager.MoneyGained -= OnMoneyGained;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // ---------------- 對外的播放方法 ----------------

    /// <summary>2D 音效（UI、提示音），暫停時也會播</summary>
    public static void PlayUI(AudioClip clip, float volume = 1f)
    {
        if (clip == null || instance == null) return;
        float v = Sounds != null ? Sounds.uiVolume : 1f;
        instance.uiSource.PlayOneShot(clip, volume * v);
    }

    /// <summary>3D 音效：在指定位置播，距離越遠越小聲</summary>
    public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
    {
        if (clip == null) return;
        GameSounds s = Sounds;
        GameObject go = new GameObject("Sfx_" + clip.name);
        go.transform.position = position;
        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume * (s != null ? s.sfxVolume : 1f);
        src.spatialBlend = 1f;
        src.minDistance = s != null ? s.minDistance : 20f;
        src.maxDistance = s != null ? s.maxDistance : 400f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.dopplerLevel = 0f;
        src.Play();
        Destroy(go, clip.length + 0.2f);
    }

    /// <summary>從陣列裡隨機挑一個，空的回傳 null</summary>
    public static AudioClip Pick(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        return clips[Random.Range(0, clips.Length)];
    }

    /// <summary>換背景音樂（同一首就不重播）；傳 null 停止</summary>
    public static void PlayMusic(AudioClip clip)
    {
        if (instance == null) return;
        if (clip == instance.currentMusic && (clip == null || instance.musicSource.isPlaying)) return;
        if (instance.fadeRoutine != null) { instance.StopCoroutine(instance.fadeRoutine); instance.fadeRoutine = null; } // 換歌時停掉正在淡入淡出的
        instance.currentMusic = clip;
        instance.musicSource.Stop();
        if (clip == null) return;
        instance.musicSource.clip = clip;
        instance.musicSource.volume = Sounds != null ? Sounds.musicVolume : 0.5f;
        instance.musicSource.Play();
    }

    public static void StopMusic() { PlayMusic(null); }

    /// <summary>慢慢淡出目前的音樂，再淡入新的音樂（傳 null 就是淡出後停止）</summary>
    public static void CrossfadeMusic(AudioClip clip, float time)
    {
        if (instance == null) return;
        if (clip != null && clip == instance.currentMusic && instance.musicSource.isPlaying && instance.fadeRoutine == null) return; // 已經在播同一首
        if (instance.fadeRoutine != null) instance.StopCoroutine(instance.fadeRoutine);
        instance.fadeRoutine = instance.StartCoroutine(instance.Crossfade(clip, Mathf.Max(0.01f, time)));
    }

    private Coroutine fadeRoutine;

    private System.Collections.IEnumerator Crossfade(AudioClip clip, float time)
    {
        float target = Sounds != null ? Sounds.musicVolume : 0.5f;
        float from = musicSource.volume;
        if (musicSource.isPlaying)
        {
            for (float t = 0f; t < time * 0.5f; t += Time.unscaledDeltaTime)
            {
                musicSource.volume = Mathf.Lerp(from, 0f, t / (time * 0.5f));
                yield return null;
            }
        }
        musicSource.Stop();
        currentMusic = clip;
        if (clip != null)
        {
            musicSource.clip = clip;
            musicSource.volume = 0f;
            musicSource.Play();
            for (float t = 0f; t < time * 0.5f; t += Time.unscaledDeltaTime)
            {
                musicSource.volume = Mathf.Lerp(0f, target, t / (time * 0.5f));
                yield return null;
            }
            musicSource.volume = target;
        }
        fadeRoutine = null;
    }

    // ---------------- 自動監聽的遊戲事件 ----------------

    private PlayerHealth player;
    private bool playerWasDead;
    private BaseHealth baseHealth;
    private float lastBaseAlertTime = -999f;
    private ZombieDirector director;
    private bool menuWasOpen;
    private float menuOpenedTime;
    private GameObject lastSelected;
    private bool gameWasOver;
    private float nextScan;
    private bool bossMusicOn;
    private float lastCoinTime;
    private WeaponUpgradeManager[] shops = new WeaponUpgradeManager[0];

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        player = null;
        baseHealth = null;
        director = null;
        playerWasDead = false;
        gameWasOver = false;
        bossMusicOn = false;
        menuWasOpen = false;
        nextScan = 0f;
        currentMusic = null;
        if (fadeRoutine != null) { StopCoroutine(fadeRoutine); fadeRoutine = null; }
        if (Sounds != null) PlayMusic(Sounds.musicNormal);
    }

    void Update()
    {
        GameSounds s = Sounds;
        if (s == null) return;

        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 1f;
            ScanScene(s);
        }

        // 玩家死亡
        if (player != null)
        {
            if (player.isDead && !playerWasDead) PlayUI(s.playerDeath);
            playerWasDead = player.isDead;
        }

        // 商店／砲台選單開關
        bool menuOpen = IsMenuOpen();
        if (menuOpen != menuWasOpen)
        {
            if (!GameOverManager.GameIsOver) PlayUI(menuOpen ? s.uiOpen : s.uiClose);
            if (menuOpen) menuOpenedTime = Time.unscaledTime;
            menuWasOpen = menuOpen;
        }

        // UI 選項移動（商店、Game Over 按鈕）：剛打開選單時的自動選取不算
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected != lastSelected)
        {
            if (selected != null && lastSelected != null && Time.unscaledTime - menuOpenedTime > 0.15f) PlayUI(s.uiMove);
            lastSelected = selected;
        }

        // 遊戲結束：停音樂
        bool gameOver = GameOverManager.GameIsOver;
        if (gameOver && !gameWasOver) StopMusic();
        gameWasOver = gameOver;
    }

    void ScanScene(GameSounds s)
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerHealth>();
            if (player != null) player.Damaged += OnPlayerDamaged;
        }
        if (baseHealth == null)
        {
            baseHealth = FindFirstObjectByType<BaseHealth>();
            if (baseHealth != null) baseHealth.Damaged += OnBaseDamaged;
        }
        if (director == null)
        {
            director = FindFirstObjectByType<ZombieDirector>();
            if (director != null)
            {
                director.onLevelStart.AddListener(i => PlayUI(Sounds != null ? Sounds.levelStart : null));
                director.onLevelCleared.AddListener(i => PlayUI(Sounds != null ? Sounds.levelClear : null));
                director.onAllLevelsCleared.AddListener(() => PlayUI(Sounds != null ? Sounds.victory : null));
            }
        }
        shops = FindObjectsByType<WeaponUpgradeManager>(FindObjectsSortMode.None);

        // Boss 出場換音樂
        if (!GameOverManager.GameIsOver)
        {
            MapuBoss boss = FindFirstObjectByType<MapuBoss>();
            ZombieHealth bossHealth = boss != null ? boss.GetComponent<ZombieHealth>() : null;
            bool bossAlive = bossHealth != null && !bossHealth.isDead;
            // Boss 出場換 Boss 音樂；Boss 倒下後音樂繼續播（結局演出會再換成溫和的音樂）
            if (bossAlive && !bossMusicOn)
            {
                bossMusicOn = true;
                PlayMusic(s.musicBoss != null ? s.musicBoss : s.musicNormal);
            }
        }
    }

    bool IsMenuOpen()
    {
        if (TurretBuildUI.Instance != null && TurretBuildUI.Instance.IsMenuOpen) return true;
        foreach (WeaponUpgradeManager shop in shops)
            if (shop != null && shop.IsOpen) return true;
        return false;
    }

    void OnPlayerDamaged(int amount, Vector3? source)
    {
        if (Sounds == null || player == null || player.isDead) return;
        PlayUI(Sounds.playerHurt);
    }

    void OnBaseDamaged(int amount)
    {
        if (Sounds == null || baseHealth == null || baseHealth.isDestroyed) return;
        if (Time.time - lastBaseAlertTime < Sounds.baseAlertCooldown) return;
        lastBaseAlertTime = Time.time;
        PlayUI(Sounds.baseAlert);
    }

    void OnMoneySpent(int amount)
    {
        if (Sounds == null) return;
        // 砲台選單開著時花錢 = 建造砲台
        bool building = TurretBuildUI.Instance != null && TurretBuildUI.Instance.IsMenuOpen;
        PlayUI(building ? Sounds.turretBuild : Sounds.uiBuy);
    }

    void OnMoneyDenied(int amount)
    {
        if (Sounds != null) PlayUI(Sounds.uiDenied);
    }

    void OnMoneyGained(int amount)
    {
        if (Sounds == null || Time.unscaledTime - lastCoinTime < 0.08f) return; // 一次打死很多隻時不要疊太多聲
        lastCoinTime = Time.unscaledTime;
        PlayUI(Sounds.coin, 0.6f);
    }
}
