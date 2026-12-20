using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

// 給殭屍身上的腳本（如 ZombieHealth、攻擊腳本、移動腳本）實作的介面
public interface IZombieScalable
{
    void ApplyLevelScaling(ZombieStatMultiplier multiplier);
}

// 每一關計算出來的數值倍率封包
[System.Serializable]
public struct ZombieStatMultiplier
{
    public int levelNumber;        // 第幾關（從 1 開始）
    public float healthMultiplier; // 血量倍率
    public float damageMultiplier; // 攻擊力倍率
    public float speedMultiplier;  // 移動速度倍率
}

// 導演腳本：決定每一關要生成哪些殭屍、一組幾隻、走哪條路線、什麼時候出場。
// 路線沿用 ZombieSpawnManager 的 Spawn Routes（用 Route Name 對應）。
// 使用導演時會自動關掉 ZombieSpawnManager 的 Auto Spawn，避免兩邊同時生成。
public class ZombieDirector : MonoBehaviour
{
    public enum RoutePickMode
    {
        Sequential, // 依清單順序輪流（第 1 隻走第 1 條、第 2 隻走第 2 條…）
        Random,     // 每隻隨機挑清單中的一條
        AllAtOnce   // 每次「出一隻」時，清單裡每條路線各出一隻
    }

    public enum MixOrder
    {
        InOrder,    // 照清單順序：先全部 A，再全部 B…
        Alternate,  // 輪流：A、B、C、A、B、C…（某種出完就跳過）
        Shuffle     // 全部打散隨機順序
    }

    public enum ScalingMode
    {
        Linear,     // 線性成長：1 + (關卡數 - 1) * 增幅（較好控難度）
        Compound    // 複利成長：(1 + 增幅) ^ (關卡數 - 1)（後期指數上升）
    }

    [System.Serializable]
    public class ZombieEntry
    {
        [Tooltip("殭屍 Prefab（留空 = 用 ZombieSpawnManager 的預設 Zombie Prefab）")]
        public GameObject prefab;
        [Tooltip("這種殭屍在這組裡幾隻")]
        [Min(1)] public int count = 3;
    }

    [System.Serializable]
    public class SpawnGroup
    {
        [Tooltip("只是給自己看的備註，例如「左側混合隊」")]
        public string note = "Group";

        [Tooltip("勾選：算作正式的一波，出場前會顯示「第幾波來襲」與倒數 UI（Boss 關的額外小怪組請取消勾選，數量會自動併入同一波）")]
        public bool countAsWave = true;

        [Tooltip("這組包含的殭屍種類與數量（可以放多種）")]
        public List<ZombieEntry> zombies = new List<ZombieEntry> { new ZombieEntry() };

        [Tooltip("多種殭屍的出場順序")]
        public MixOrder mixOrder = MixOrder.Alternate;

        [Tooltip("這組要走的路線（填 ZombieSpawnManager 裡的 Route Name）。留空 = 所有路線")]
        [ZombieRouteName] public string[] routes = new string[0];

        public RoutePickMode routePickMode = RoutePickMode.Sequential;

        [Tooltip("這組內每隻之間間隔幾秒")]
        [Min(0f)] public float spawnInterval = 1f;

        [Tooltip("開始這組之前要等幾秒（從上一組「開始生成」或「全滅」後起算，見下方勾選）")]
        [Min(0f)] public float delayBefore = 2f;

        [Tooltip("勾選：要等場上殭屍全部清光才開始這組。不勾：上一組生完就接著算 Delay Before")]
        public bool waitForClear = false;

        [Tooltip("勾選：這組開始後不等它生完，馬上接著處理下一組（可以讓兩組同時出場）")]
        public bool runInParallel = false;
    }

    [System.Serializable]
    public class Level
    {
        [Tooltip("顯示在畫面上的關卡名稱（留空 = 自動顯示 Level 1、Level 2…）")]
        public string levelName = "Level 1";
        public List<SpawnGroup> groups = new List<SpawnGroup>();

        [Tooltip("整串 Groups 依序跑完後要重複幾次（1 = 只跑一次，3 = 第1組→最後一組 跑 3 輪）")]
        [Min(1)] public int groupRepeatCount = 1;

        [Tooltip("每一輪 Groups 之間額外等幾秒（第 2 輪起，在第一組的 Delay Before 之前）")]
        [Min(0f)] public float delayBetweenRepeats = 0f;

        [Tooltip("勾選：下一輪開始前要等前一輪的殭屍全部清光")]
        public bool waitForClearBetweenRepeats = false;

        [Tooltip("這關所有組都生完、而且殭屍全滅後，等幾秒進下一關")]
        [Min(0f)] public float restAfterClear = 5f;

        [Tooltip("勾選：這關不顯示波數提示文字（第幾波來襲、倒數、剩餘殭屍）")]
        public bool hideWaveBanner = false;
    }

    [Header("References")]
    [Tooltip("留空會自動尋找場景中的 ZombieSpawnManager")]
    public ZombieSpawnManager spawnManager;

    [Header("Wave Banner UI（每波開始前的來襲提示與倒數）")]
    [Tooltip("整塊橫幅 UI 物件（含背景與文字），沒倒數時會自動隱藏")]
    public GameObject waveBannerPanel;

    [Tooltip("顯示「第幾波來襲」的 TMP 文字")]
    public TextMeshProUGUI waveTitleText;

    [Tooltip("顯示「倒數秒數」的 TMP 文字（留空則自動合併顯示在 Wave Title Text 下方）")]
    public TextMeshProUGUI waveCountdownText;

    [Tooltip("標題格式：{0}=關卡名稱, {1}=第幾波（若無中文字體請改英文如 {0} - WAVE {1} INCOMING!）")]
    public string waveTitleFormat = "{0} - 第 {1} 波來襲！";

    [Tooltip("倒數格式：{0}=剩餘秒數（若無中文字體可改 Starts in {0}s）")]
    public string waveCountdownFormat = "倒數 {0} 秒";

    [Tooltip("倒數歸零時短暫顯示的文字（留空則直接隱藏）")]
    public string waveStartText = "殭屍來襲！";

    [Tooltip("倒數歸零後，提示文字多停留幾秒再自動隱藏")]
    [Min(0f)] public float waveStartShowDuration = 1.2f;

    [Header("Live Status（戰鬥中常駐在橫幅上，取代舊的 levelstate 文字）")]
    [Tooltip("戰鬥中橫幅持續顯示目前關卡、波數與剩餘殭屍；關掉則倒數結束後自動隱藏")]
    public bool showLiveStatusInBanner = true;

    [Tooltip("戰鬥中標題（多波關卡）：{0}=關卡名稱, {1}=第幾波, {2}=總波數。只有一波時只顯示關卡名稱")]
    public string liveTitleFormat = "{0} - 第 {1}/{2} 波";

    [Tooltip("戰鬥中第二行：{0}=當波剩餘殭屍數")]
    public string liveRemainingFormat = "剩餘殭屍：{0}";

    [Tooltip("倒數時接在倒數文字後面的殭屍數：{0}=這波殭屍數（留空則不顯示）")]
    public string waveZombieCountFormat = "殭屍 {0} 隻";

    [Tooltip("關卡通關後休息時的標題：{0}=剛通關的關卡名稱")]
    public string levelClearedFormat = "{0} 通關！";

    [Tooltip("休息倒數第二行：{0}=下一關名稱, {1}=剩餘秒數, {2}=下一關第一波殭屍數")]
    public string nextLevelCountdownFormat = "下一關 {0}：倒數 {1} 秒（殭屍 {2} 隻）";

    [Tooltip("全部關卡通關時顯示的文字")]
    public string allLevelsClearedText = "全部關卡通關！";

    [Tooltip("全部通關文字顯示幾秒後隱藏")]
    [Min(0f)] public float allClearedShowDuration = 3f;

    [Header("Levels（每一關 = 多組依序出場）")]
    public List<Level> levels = new List<Level>();

    /// <summary>由 GameOverManager.RestartGame 設定：下次載入場景時跳過教學、從第 1 關開始（用一次就清掉）</summary>
    public static bool RestartFromFirstLevel;

    // 編輯器關掉 Domain Reload 時，靜態變數會留到下一次按 Play，這裡每次進入遊戲先清掉
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { RestartFromFirstLevel = false; }

    [Header("Flow")]
    [Tooltip("勾選：從第 1 關開始時，先跑教學（移動、射擊、建砲台、補血、補給），教學結束才出殭屍")]
    public bool runTutorial = true;
    [Tooltip("遊戲開始後等幾秒開始第 1 關")]
    public float startDelay = 3f;
    [Tooltip("從第幾關開始（0 = 第 1 關，測試用）")]
    public int startLevelIndex = 0;
    [Tooltip("全部關卡打完後，是否從第 1 關重來（每輪數量乘上 Loop Count Multiplier）")]
    public bool loopAfterLastLevel = false;
    public float loopCountMultiplier = 1.5f;

    [Header("Level Scaling（每通過一關強化殭屍數值）")]
    [Tooltip("是否啟用隨關卡提升殭屍血量、攻擊力、速度")]
    public bool enableLevelScaling = true;

    [Tooltip("成長計算方式：Linear = 線性累加，Compound = 複利累乘")]
    public ScalingMode scalingMode = ScalingMode.Linear;

    [Tooltip("每過一關血量增加比例（例如 0.25 = 每關 +25%）")]
    [Min(0f)] public float healthIncreasePerLevel = 0.25f;

    [Tooltip("每過一關攻擊力增加比例（例如 0.15 = 每關 +15%）")]
    [Min(0f)] public float damageIncreasePerLevel = 0.15f;

    [Tooltip("每過一關移動速度增加比例（例如 0.08 = 每關 +8%）")]
    [Min(0f)] public float speedIncreasePerLevel = 0.08f;

    [Tooltip("速度倍率上限，避免後期殭屍跑太快導致穿模（0 = 不限制）")]
    [Min(0f)] public float maxSpeedMultiplier = 1.8f;

    [Tooltip("勾選：自動將速度倍率乘到殭屍的 NavMeshAgent.speed（若移動腳本有自己實作 IZombieScalable 處理速度，請取消勾選避免重複相乘）")]
    public bool autoScaleNavMeshSpeed = false;

    [Tooltip("勾選：Boss 召喚等透過 RegisterExtraZombie 加入的殭屍也一起套用強化")]
    public bool scaleExtraZombies = true;

    [Header("Performance")]
    [Tooltip("場上活著的殭屍達到這個數量時暫停生成，降到以下再繼續（手機建議 10~15，0 = 不限制）")]
    public int maxAliveAtOnce = 15;

    [Header("Events")]
    public UnityEvent<int> onLevelStart;     // 參數：關卡索引（0 開始）
    public UnityEvent<int> onLevelCleared;
    public UnityEvent onAllLevelsCleared;

    // ---- 執行中狀態（給 UI 或其他腳本讀）----
    public int CurrentLevelIndex { get; private set; } = -1;
    public int CurrentWaveNumber { get; private set; } = 0;
    public int CurrentLevelTotalWaves { get; private set; } = 0;
    public bool IsRunning { get; private set; }
    public int AliveCount => CountAlive();
    public int PendingSpawnCount { get; private set; }      // 整關還沒生出來的數量
    public int WavePendingSpawnCount { get; private set; }  // 這一波還沒生出來的數量
    public int WaveRemainingCount => AliveCount + WavePendingSpawnCount; // 這一波剩餘殭屍（場上活著 + 還沒生完）
    public ZombieStatMultiplier CurrentStatMultiplier => GetCurrentStatMultiplier();

    private readonly List<ZombieHealth> spawned = new List<ZombieHealth>();
    private readonly Dictionary<SpawnGroup, int> sequentialCursor = new Dictionary<SpawnGroup, int>();
    private int runningGroups = 0;
    // 正在生成中的組各自使用的路線索引（給小地圖畫路線用）
    private readonly List<List<int>> activeRouteSets = new List<List<int>>();
    // 即將生成（還在等待中）的組會用的路線：生成前就先在地圖上標示
    private readonly List<List<int>> upcomingRouteSets = new List<List<int>>();
    private int loopRound = 0;
    private Coroutine hideBannerCoroutine;
    private bool nextLevelFirstWaveAnnounced = false;
    private bool isShowingStatusCountdown = false;

#if UNITY_EDITOR
    void Reset()
    {
        if (levels == null || levels.Count == 0) FillExampleLevel();
    }

    [ContextMenu("填入範例關卡")]
    void FillExampleLevel()
    {
        const string dir = "Assets/_Project/Prefabs/Zombies/";
        GameObject melee  = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(dir + "zombie1.prefab");
        GameObject gunner = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(dir + "zombie2.prefab");
        GameObject bomber = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(dir + "zombie3.prefab");

        if (spawnManager == null) spawnManager = FindFirstObjectByType<ZombieSpawnManager>();
        UnityEditor.Undo.RecordObject(this, "填入範例關卡");

        Level level = new Level
        {
            levelName = $"Level {levels.Count + 1}",
            restAfterClear = 5f,
            groups = new List<SpawnGroup>
            {
                new SpawnGroup
                {
                    note = "暖身：近戰小隊",
                    zombies = new List<ZombieEntry> { new ZombieEntry { prefab = melee, count = 4 } },
                    routes = new[] { "5" },
                    routePickMode = RoutePickMode.Sequential,
                    spawnInterval = 1.5f,
                    delayBefore = 0f
                },
                new SpawnGroup
                {
                    note = "雙路線：近戰 + 遠程",
                    zombies = new List<ZombieEntry>
                    {
                        new ZombieEntry { prefab = melee,  count = 4 },
                        new ZombieEntry { prefab = gunner, count = 2 }
                    },
                    mixOrder = MixOrder.Alternate,
                    routes = new[] { "0", "1" },
                    routePickMode = RoutePickMode.Sequential,
                    spawnInterval = 1.2f,
                    delayBefore = 4f
                },
                new SpawnGroup
                {
                    note = "側翼突襲（平行出場）",
                    zombies = new List<ZombieEntry>
                    {
                        new ZombieEntry { prefab = melee,  count = 3 },
                        new ZombieEntry { prefab = bomber, count = 1 }
                    },
                    mixOrder = MixOrder.Shuffle,
                    routes = new[] { "6_1", "6_2" },
                    routePickMode = RoutePickMode.Random,
                    spawnInterval = 1f,
                    delayBefore = 3f,
                    runInParallel = true
                },
                new SpawnGroup
                {
                    note = "壓軸：清場後全種類夾擊",
                    zombies = new List<ZombieEntry>
                    {
                        new ZombieEntry { prefab = melee,  count = 3 },
                        new ZombieEntry { prefab = gunner, count = 2 },
                        new ZombieEntry { prefab = bomber, count = 2 }
                    },
                    mixOrder = MixOrder.Alternate,
                    routes = new[] { "3", "4" },
                    routePickMode = RoutePickMode.AllAtOnce,
                    spawnInterval = 2f,
                    delayBefore = 3f,
                    waitForClear = true
                }
            }
        };

        levels.Add(level);
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    void Awake()
    {
        if (spawnManager == null) spawnManager = FindFirstObjectByType<ZombieSpawnManager>();

        if (spawnManager != null) spawnManager.autoSpawn = false;

        FitBannerText(waveTitleText);
        FitBannerText(waveCountdownText);
        HideWaveBannerImmediate();
    }

    void Start()
    {
        if (spawnManager == null)
        {
            Debug.LogWarning("[ZombieDirector] 找不到 ZombieSpawnManager，導演無法生成殭屍。", this);
            return;
        }
        if (levels == null || levels.Count == 0)
        {
            Debug.LogWarning("[ZombieDirector] 沒有設定任何關卡。", this);
            return;
        }

        StartCoroutine(RunAllLevels());
    }

    private bool forcedVictory;

    /// <summary>
    /// Boss（Mapu）倒下時呼叫：停止所有出怪、場上殭屍全部倒下，直接算全部通關（觸發 onAllLevelsCleared → 結局／通關畫面）。
    /// </summary>
    public void ForceVictory()
    {
        if (forcedVictory || GameOverManager.GameIsOver) return;
        forcedVictory = true;

        StopAllCoroutines(); // 關卡流程、每組出怪、橫幅隱藏倒數全部停掉
        hideBannerCoroutine = null;
        isShowingStatusCountdown = false;
        runningGroups = 0;
        PendingSpawnCount = 0;
        WavePendingSpawnCount = 0;

        KillAllZombies();

        IsRunning = false;
        onAllLevelsCleared?.Invoke();
        ShowMessageThenHide(allLevelsClearedText, "", allClearedShowDuration);
    }

    /// <summary>場上所有還活著的殭屍直接倒下（不給錢、自爆殭屍不爆炸）</summary>
    public static int KillAllZombies()
    {
        int count = 0;
        // 先複製一份，Kill 時清單可能會被改動
        List<ZombieHealth> alive = new List<ZombieHealth>(ZombieHealth.All);
        foreach (ZombieHealth zh in alive)
        {
            if (zh == null || zh.isDead) continue;
            zh.Kill(false);
            count++;
        }
        return count;
    }

    IEnumerator RunAllLevels()
    {
        IsRunning = true;

        int i = Mathf.Clamp(startLevelIndex, 0, levels.Count - 1);

        bool restarted = RestartFromFirstLevel;
        RestartFromFirstLevel = false;
        if (restarted) i = 0;

        if (runTutorial && i == 0 && !restarted)
        {
            HideWaveBannerImmediate();
            TutorialManager tutorial = FindFirstObjectByType<TutorialManager>();
            if (tutorial == null) tutorial = gameObject.AddComponent<TutorialManager>();
            yield return tutorial.Run(this);
        }

        // 開場倒數期間先標示第一組路線，顯示「第 1 波」的殭屍數與倒數
        List<int> firstUpcoming = MarkUpcoming(FirstGroup(i));
        string firstLevelName = LevelDisplayName(i);
        int firstWaveTotal = FirstWaveTotal(i);

        if (startDelay > 0f)
        {
            isShowingStatusCountdown = true;
            float countdown = startDelay;
            while (countdown > 0f)
            {
                int sec = Mathf.CeilToInt(countdown);
                ShowWaveCountdown(firstLevelName, 1, sec, firstWaveTotal);
                countdown -= Time.deltaTime;
                yield return null;
            }
            isShowingStatusCountdown = false;
            ShowWaveStartedThenHide(firstLevelName, 1);
            nextLevelFirstWaveAnnounced = true;
        }
        else
        {
            nextLevelFirstWaveAnnounced = false;
        }
        UnmarkUpcoming(firstUpcoming);

        while (true)
        {
            yield return RunLevel(i);

            i++;
            if (i >= levels.Count)
            {
                onAllLevelsCleared?.Invoke();
                if (!loopAfterLastLevel) break;

                loopRound++;
                i = 0;
            }
        }

        IsRunning = false;
        ShowMessageThenHide(allLevelsClearedText, "", allClearedShowDuration);
    }

    IEnumerator RunLevel(int index)
    {
        Level level = levels[index];
        CurrentLevelIndex = index;
        CurrentWaveNumber = 0;
        spawned.Clear();
        sequentialCursor.Clear();
        runningGroups = 0;
        WavePendingSpawnCount = 0;

        int repeats = Mathf.Max(1, level.groupRepeatCount);
        CurrentLevelTotalWaves = CountWavesInSinglePass(level) * repeats;
        string levelName = LevelDisplayName(index);
        bool skipFirstZeroDelayBanner = nextLevelFirstWaveAnnounced;
        nextLevelFirstWaveAnnounced = false;

        PendingSpawnCount = 0;
        foreach (SpawnGroup g in level.groups)
        {
            if (g != null) PendingSpawnCount += GroupTotal(g) * RoutesPerSpawn(g);
        }
        PendingSpawnCount *= repeats;

        if (enableLevelScaling)
        {
            ZombieStatMultiplier m = GetCurrentStatMultiplier();
            Debug.Log($"[ZombieDirector] {levelName} 開始 | 血量 x{m.healthMultiplier:F2}, 攻擊 x{m.damageMultiplier:F2}, 速度 x{m.speedMultiplier:F2}");
        }

        onLevelStart?.Invoke(index);

        int waveNumber = 0;
        int firstNonNullIdx = FindFirstNonNullGroupIndex(level);

        for (int rep = 0; rep < repeats; rep++)
        {
            if (rep > 0)
            {
                List<int> repeatUpcoming = MarkUpcoming(FirstGroup(index));
                if (level.waitForClearBetweenRepeats)
                {
                    while (runningGroups > 0) yield return null;
                    while (CountAlive() > 0) yield return null;
                }
                if (level.delayBetweenRepeats > 0f)
                {
                    yield return CountdownWaveAndStatus(
                        levelName, waveNumber + 1, CurrentLevelTotalWaves,
                        FirstWaveTotal(index), level.delayBetweenRepeats);
                    skipFirstZeroDelayBanner = true;
                }
                UnmarkUpcoming(repeatUpcoming);
            }

            for (int gIdx = 0; gIdx < level.groups.Count; gIdx++)
            {
                SpawnGroup group = level.groups[gIdx];
                if (group == null) continue;

                bool startsWaveBlock = group.countAsWave || gIdx == firstNonNullIdx;

                // 等待生成的期間先在地圖上標示這組的路線
                List<int> upcoming = MarkUpcoming(group);

                // 先等前一波真正清光，才切換波數與載入下一波數量
                if (group.waitForClear)
                {
                    while (runningGroups > 0) yield return null;
                    while (CountAlive() > 0) yield return null;
                }

                int thisWaveNumber = waveNumber;
                int waveBlockTotal = 0;
                if (startsWaveBlock)
                {
                    waveNumber++;
                    thisWaveNumber = waveNumber;
                    CurrentWaveNumber = thisWaveNumber;
                    waveBlockTotal = WaveBlockTotal(level, gIdx);
                }

                if (group.delayBefore > 0f)
                {
                    if (startsWaveBlock)
                    {
                        yield return CountdownWaveAndStatus(
                            levelName, thisWaveNumber, CurrentLevelTotalWaves,
                            waveBlockTotal, group.delayBefore);
                    }
                    else
                    {
                        yield return new WaitForSeconds(group.delayBefore);
                    }
                }
                else if (startsWaveBlock && !skipFirstZeroDelayBanner)
                {
                    ShowWaveStartedThenHide(levelName, thisWaveNumber);
                }

                if (startsWaveBlock)
                {
                    WavePendingSpawnCount += waveBlockTotal;
                    skipFirstZeroDelayBanner = false;
                }

                UnmarkUpcoming(upcoming);

                if (group.runInParallel)
                {
                    StartCoroutine(RunGroup(group));
                }
                else
                {
                    yield return RunGroup(group);
                }
            }
        }

        // 等所有組生完、殭屍全滅
        while (runningGroups > 0 || CountAlive() > 0) yield return null;

        onLevelCleared?.Invoke(index);

        if (level.restAfterClear > 0f)
        {
            int nextIndex = index + 1 < levels.Count ? index + 1 : (loopAfterLastLevel ? 0 : -1);
            List<int> nextUpcoming = nextIndex >= 0 ? MarkUpcoming(FirstGroup(nextIndex)) : null;
            string nextName = nextIndex >= 0 ? LevelDisplayName(nextIndex) : "";
            int nextFirstWaveTotal = nextIndex >= 0 ? FirstWaveTotal(nextIndex) : 0;

            isShowingStatusCountdown = true;
            float t = level.restAfterClear;
            while (t > 0f)
            {
                int sec = Mathf.CeilToInt(t);
                ShowRestCountdown(levelName, nextIndex >= 0, nextName, sec, nextFirstWaveTotal);
                t -= Time.deltaTime;
                yield return null;
            }
            isShowingStatusCountdown = false;

            if (nextIndex >= 0)
            {
                ShowWaveStartedThenHide(nextName, 1);
                nextLevelFirstWaveAnnounced = true;
            }

            UnmarkUpcoming(nextUpcoming);
        }
    }

    // ---- Wave Banner & Status 文字控制 ----

    IEnumerator CountdownWaveAndStatus(string levelName, int waveNum, int totalWaves, int waveZombieCount, float duration)
    {
        isShowingStatusCountdown = true;
        float t = duration;
        while (t > 0f)
        {
            int sec = Mathf.CeilToInt(t);
            ShowWaveCountdown(levelName, waveNum, sec, waveZombieCount);
            t -= Time.deltaTime;
            yield return null;
        }
        isShowingStatusCountdown = false;
        ShowWaveStartedThenHide(levelName, waveNum);
    }

    bool HasBanner => waveBannerPanel != null || waveTitleText != null || waveCountdownText != null;

    string LiveTitle(string levelName, int waveNum, int totalWaves)
    {
        return totalWaves > 1 ? SafeFormat(liveTitleFormat, levelName, waveNum, totalWaves) : levelName;
    }

    // 每波開始前：標題「第 N 波來襲」＋ 倒數秒數與這波殭屍數
    void ShowWaveCountdown(string levelName, int waveNum, int secondsLeft, int zombieCount)
    {
        if (!HasBanner) return;
        StopHideBannerCoroutine();
        SetWaveBannerVisible(true);

        string cd = SafeFormat(waveCountdownFormat, secondsLeft);
        string count = SafeFormat(waveZombieCountFormat, zombieCount);
        if (!string.IsNullOrEmpty(count)) cd = string.IsNullOrEmpty(cd) ? count : $"{cd}   {count}";

        SetBannerText(SafeFormat(waveTitleFormat, levelName, waveNum), cd);
    }

    // 關卡通關後的休息倒數：標題「XX 通關！」＋ 下一關倒數
    void ShowRestCountdown(string clearedLevelName, bool hasNext, string nextName, int secondsLeft, int nextZombieCount)
    {
        if (!HasBanner) return;
        StopHideBannerCoroutine();
        SetWaveBannerVisible(true);

        string title = SafeFormat(levelClearedFormat, clearedLevelName);
        string line2 = hasNext ? SafeFormat(nextLevelCountdownFormat, nextName, secondsLeft, nextZombieCount) : "";
        SetBannerText(title, line2);
    }

    // 倒數歸零：短暫顯示「殭屍來襲！」，之後切回戰鬥中狀態（或隱藏）
    void ShowWaveStartedThenHide(string levelName, int waveNum)
    {
        if (!HasBanner) return;

        if (waveStartShowDuration <= 0f || string.IsNullOrEmpty(waveStartText))
        {
            StopHideBannerCoroutine();
            if (showLiveStatusInBanner) RefreshLiveStatus();
            else SetWaveBannerVisible(false);
            return;
        }

        ShowMessageThenHide(SafeFormat(waveTitleFormat, levelName, waveNum), waveStartText, waveStartShowDuration);
    }

    void ShowMessageThenHide(string title, string line2, float duration)
    {
        if (!HasBanner) return;
        StopHideBannerCoroutine();
        SetWaveBannerVisible(true);
        SetBannerText(title, line2);
        hideBannerCoroutine = StartCoroutine(HideBannerAfterDelay(duration));
    }

    IEnumerator HideBannerAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        hideBannerCoroutine = null;

        // 戰鬥中常駐模式：不隱藏，直接換回關卡狀態
        if (showLiveStatusInBanner && IsRunning && CurrentLevelIndex >= 0)
            RefreshLiveStatus();
        else
            SetWaveBannerVisible(false);
    }

    // 戰鬥中：標題「關卡 - 第 N/M 波」＋「剩餘殭屍：X」
    void RefreshLiveStatus()
    {
        if (!HasBanner || CurrentLevelIndex < 0 || CurrentLevelIndex >= levels.Count) return;

        SetWaveBannerVisible(true);
        string title = LiveTitle(LevelDisplayName(CurrentLevelIndex), Mathf.Max(1, CurrentWaveNumber), CurrentLevelTotalWaves);
        SetBannerText(title, SafeFormat(liveRemainingFormat, WaveRemainingCount));
    }

    void StopHideBannerCoroutine()
    {
        if (hideBannerCoroutine != null)
        {
            StopCoroutine(hideBannerCoroutine);
            hideBannerCoroutine = null;
        }
    }

    void HideWaveBannerImmediate()
    {
        StopHideBannerCoroutine();
        SetWaveBannerVisible(false);
    }

    // 橫幅文字太長（例如「下一關 BOSS - MAPU：倒數 10 秒（殭屍 1 隻）」）時不換行、自動縮小字體，不會超出橫幅
    static void FitBannerText(TextMeshProUGUI t)
    {
        if (t == null) return;
        float size = t.fontSize;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = Mathf.Min(18f, size);
    }

    void SetBannerText(string title, string line2)
    {
        if (waveTitleText != null && waveCountdownText != null)
        {
            waveTitleText.text = title;
            waveCountdownText.text = line2;
            return;
        }

        string merged = string.IsNullOrEmpty(line2) ? title : $"{title}\n{line2}";
        if (waveTitleText != null) waveTitleText.text = merged;
        else if (waveCountdownText != null) waveCountdownText.text = merged;
    }

    void SetWaveBannerVisible(bool visible)
    {
        // 設定為隱藏提示的關卡（例如 Boss 關），進行中一律不顯示
        if (visible && IsRunning && CurrentLevelIndex >= 0 && CurrentLevelIndex < levels.Count && levels[CurrentLevelIndex].hideWaveBanner)
            visible = false;

        if (waveBannerPanel != null)
        {
            if (waveBannerPanel.activeSelf != visible) waveBannerPanel.SetActive(visible);
        }
        else
        {
            if (waveTitleText != null) waveTitleText.gameObject.SetActive(visible);
            if (waveCountdownText != null) waveCountdownText.gameObject.SetActive(visible);
        }
    }

    string SafeFormat(string format, params object[] args)
    {
        if (string.IsNullOrEmpty(format)) return string.Empty;
        try { return string.Format(format, args); }
        catch { return format; }
    }

    // ---- 生成與強化邏輯 ----

    IEnumerator RunGroup(SpawnGroup group)
    {
        runningGroups++;

        List<int> routeIndices = ResolveRoutes(group);
        if (routeIndices.Count == 0)
        {
            Debug.LogWarning($"[ZombieDirector] 「{group.note}」找不到任何可用的路線，略過這組。", this);
            int skipped = GroupTotal(group) * RoutesPerSpawn(group);
            PendingSpawnCount = Mathf.Max(0, PendingSpawnCount - skipped);
            WavePendingSpawnCount = Mathf.Max(0, WavePendingSpawnCount - skipped);
            runningGroups--;
            yield break;
        }

        activeRouteSets.Add(routeIndices);

        List<GameObject> sequence = BuildSpawnSequence(group);
        int total = sequence.Count;
        for (int n = 0; n < total; n++)
        {
            while (maxAliveAtOnce > 0 && CountAlive() >= maxAliveAtOnce) yield return null;

            GameObject prefab = sequence[n];
            if (group.routePickMode == RoutePickMode.AllAtOnce)
            {
                foreach (int r in routeIndices) SpawnOne(prefab, r);
            }
            else
            {
                SpawnOne(prefab, PickRoute(group, routeIndices));
            }

            if (n < total - 1 && group.spawnInterval > 0f)
                yield return new WaitForSeconds(group.spawnInterval);
        }

        activeRouteSets.Remove(routeIndices);
        runningGroups--;
    }

    public ZombieStatMultiplier GetCurrentStatMultiplier()
    {
        int levelIdx = Mathf.Max(0, CurrentLevelIndex);
        int totalSteps = loopRound * Mathf.Max(1, levels.Count) + levelIdx;

        if (!enableLevelScaling || totalSteps <= 0)
        {
            return new ZombieStatMultiplier
            {
                levelNumber = totalSteps + 1,
                healthMultiplier = 1f,
                damageMultiplier = 1f,
                speedMultiplier = 1f
            };
        }

        float hpMult, dmgMult, spdMult;
        if (scalingMode == ScalingMode.Compound)
        {
            hpMult = Mathf.Pow(1f + healthIncreasePerLevel, totalSteps);
            dmgMult = Mathf.Pow(1f + damageIncreasePerLevel, totalSteps);
            spdMult = Mathf.Pow(1f + speedIncreasePerLevel, totalSteps);
        }
        else
        {
            hpMult = 1f + healthIncreasePerLevel * totalSteps;
            dmgMult = 1f + damageIncreasePerLevel * totalSteps;
            spdMult = 1f + speedIncreasePerLevel * totalSteps;
        }

        if (maxSpeedMultiplier > 0f)
            spdMult = Mathf.Min(spdMult, maxSpeedMultiplier);

        return new ZombieStatMultiplier
        {
            levelNumber = totalSteps + 1,
            healthMultiplier = Mathf.Max(0.1f, hpMult),
            damageMultiplier = Mathf.Max(0.1f, dmgMult),
            speedMultiplier = Mathf.Max(0.1f, spdMult)
        };
    }

    void ApplyLevelScaling(GameObject zombieObj)
    {
        if (!enableLevelScaling || zombieObj == null) return;

        ZombieStatMultiplier mult = GetCurrentStatMultiplier();
        if (Mathf.Approximately(mult.healthMultiplier, 1f) &&
            Mathf.Approximately(mult.damageMultiplier, 1f) &&
            Mathf.Approximately(mult.speedMultiplier, 1f))
        {
            return;
        }

        if (autoScaleNavMeshSpeed)
        {
            NavMeshAgent agent = zombieObj.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                agent.speed *= mult.speedMultiplier;
                agent.acceleration *= mult.speedMultiplier;
            }
        }

        IZombieScalable[] scalables = zombieObj.GetComponentsInChildren<IZombieScalable>(true);
        for (int i = 0; i < scalables.Length; i++)
        {
            scalables[i].ApplyLevelScaling(mult);
        }
    }

    public void RegisterExtraZombie(ZombieHealth zombie)
    {
        if (zombie == null || zombie.isDead || !IsRunning) return;
        if (!spawned.Contains(zombie))
        {
            spawned.Add(zombie);
            if (scaleExtraZombies) ApplyLevelScaling(zombie.gameObject);
        }
    }

    public List<ZombieHealth> SpawnTutorialZombies(int count, string routeName = "")
    {
        List<ZombieHealth> result = new List<ZombieHealth>();
        if (spawnManager == null || count <= 0) return result;

        SpawnGroup group = FirstGroup(0);
        List<int> routes = new List<int>();
        int named = string.IsNullOrEmpty(routeName) ? -1 : spawnManager.FindRouteIndex(routeName);
        if (named >= 0) routes.Add(named);
        else
        {
            if (!string.IsNullOrEmpty(routeName))
                Debug.LogWarning($"[ZombieDirector] 找不到教學路線「{routeName}」，改用第 1 關的路線。", this);
            if (group != null) routes = ResolveRoutes(group, false);
        }
        if (routes.Count == 0 && spawnManager.spawnRoutes != null)
            for (int r = 0; r < spawnManager.spawnRoutes.Length; r++) routes.Add(r);
        if (routes.Count == 0) return result;

        GameObject prefab = null;
        if (group != null && group.zombies != null)
            foreach (ZombieEntry e in group.zombies)
                if (e != null && e.prefab != null) { prefab = e.prefab; break; }

        for (int n = 0; n < count; n++)
        {
            GameObject go = spawnManager.SpawnZombieOnRoute(prefab, routes[n % routes.Count]);
            ZombieHealth zh = go != null ? go.GetComponent<ZombieHealth>() : null;
            if (zh != null) result.Add(zh);
        }
        return result;
    }

    SpawnGroup FirstGroup(int levelIndex)
    {
        if (levelIndex < 0 || levelIndex >= levels.Count || levels[levelIndex] == null) return null;
        foreach (SpawnGroup g in levels[levelIndex].groups)
            if (g != null) return g;
        return null;
    }

    int FindFirstNonNullGroupIndex(Level level)
    {
        if (level == null || level.groups == null) return -1;
        for (int i = 0; i < level.groups.Count; i++)
            if (level.groups[i] != null) return i;
        return -1;
    }

    int CountWavesInSinglePass(Level level)
    {
        if (level == null || level.groups == null) return 0;
        int count = 0;
        int firstIdx = FindFirstNonNullGroupIndex(level);
        for (int i = 0; i < level.groups.Count; i++)
        {
            if (level.groups[i] == null) continue;
            if (i == firstIdx || level.groups[i].countAsWave) count++;
        }
        return count;
    }

    int CountLevelWaves(int index)
    {
        if (index < 0 || index >= levels.Count || levels[index] == null) return 0;
        Level level = levels[index];
        return CountWavesInSinglePass(level) * Mathf.Max(1, level.groupRepeatCount);
    }

    // 計算「這一波」的殭屍總數（包含緊跟在後且 countAsWave = false 的附屬群組）
    int WaveBlockTotal(Level level, int startGroupIndex)
    {
        if (level == null || level.groups == null || startGroupIndex < 0 || startGroupIndex >= level.groups.Count)
            return 0;

        SpawnGroup first = level.groups[startGroupIndex];
        if (first == null) return 0;

        int total = GroupTotal(first) * RoutesPerSpawn(first);
        for (int i = startGroupIndex + 1; i < level.groups.Count; i++)
        {
            SpawnGroup g = level.groups[i];
            if (g == null) continue;
            if (g.countAsWave) break;
            total += GroupTotal(g) * RoutesPerSpawn(g);
        }
        return total;
    }

    int FirstWaveTotal(int index)
    {
        if (index < 0 || index >= levels.Count || levels[index] == null) return 0;
        int firstIdx = FindFirstNonNullGroupIndex(levels[index]);
        if (firstIdx < 0) return 0;
        return WaveBlockTotal(levels[index], firstIdx);
    }

    List<int> MarkUpcoming(SpawnGroup group)
    {
        if (group == null || spawnManager == null) return null;
        List<int> routes = ResolveRoutes(group, false);
        upcomingRouteSets.Add(routes);
        return routes;
    }

    void UnmarkUpcoming(List<int> routes)
    {
        if (routes != null) upcomingRouteSets.Remove(routes);
    }

    public void AddUpcomingRoutes(HashSet<int> result)
    {
        if (!isActiveAndEnabled) return;
        foreach (List<int> set in upcomingRouteSets)
            foreach (int r in set) result.Add(r);
    }

    public void AddSpawningRoutes(HashSet<int> result)
    {
        if (!isActiveAndEnabled) return;
        foreach (List<int> set in activeRouteSets)
            foreach (int r in set) result.Add(r);
    }

    void SpawnOne(GameObject prefab, int routeIndex)
    {
        PendingSpawnCount = Mathf.Max(0, PendingSpawnCount - 1);
        WavePendingSpawnCount = Mathf.Max(0, WavePendingSpawnCount - 1);

        GameObject go = spawnManager.SpawnZombieOnRoute(prefab, routeIndex);
        if (go == null) return;

        ApplyLevelScaling(go);

        ZombieHealth zh = go.GetComponent<ZombieHealth>();
        if (zh != null) spawned.Add(zh);
    }

    int PickRoute(SpawnGroup group, List<int> routeIndices)
    {
        if (group.routePickMode == RoutePickMode.Random)
            return routeIndices[Random.Range(0, routeIndices.Count)];

        sequentialCursor.TryGetValue(group, out int cursor);
        sequentialCursor[group] = cursor + 1;
        return routeIndices[cursor % routeIndices.Count];
    }

    List<int> ResolveRoutes(SpawnGroup group, bool warn = true)
    {
        List<int> result = new List<int>();
        var all = spawnManager.spawnRoutes;
        if (all == null) return result;

        if (group.routes == null || group.routes.Length == 0)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].spawnPoint != null) result.Add(i);
            }
            return result;
        }

        foreach (string name in group.routes)
        {
            int idx = spawnManager.FindRouteIndex(name);
            if (idx >= 0) result.Add(idx);
            else if (warn) Debug.LogWarning($"[ZombieDirector] 找不到名為「{name}」的路線（「{group.note}」）", this);
        }
        return result;
    }

    List<GameObject> BuildSpawnSequence(SpawnGroup g)
    {
        List<GameObject> seq = new List<GameObject>();
        if (g.zombies == null) return seq;

        List<ZombieEntry> entries = new List<ZombieEntry>();
        List<int> remaining = new List<int>();
        foreach (ZombieEntry e in g.zombies)
        {
            if (e == null) continue;
            entries.Add(e);
            remaining.Add(ScaledCount(e.count));
        }

        switch (g.mixOrder)
        {
            case MixOrder.InOrder:
            case MixOrder.Shuffle:
                for (int i = 0; i < entries.Count; i++)
                    for (int k = 0; k < remaining[i]; k++) seq.Add(entries[i].prefab);

                if (g.mixOrder == MixOrder.Shuffle)
                {
                    for (int i = seq.Count - 1; i > 0; i--)
                    {
                        int j = Random.Range(0, i + 1);
                        (seq[i], seq[j]) = (seq[j], seq[i]);
                    }
                }
                break;

            case MixOrder.Alternate:
                bool any = true;
                while (any)
                {
                    any = false;
                    for (int i = 0; i < entries.Count; i++)
                    {
                        if (remaining[i] <= 0) continue;
                        seq.Add(entries[i].prefab);
                        remaining[i]--;
                        any = true;
                    }
                }
                break;
        }
        return seq;
    }

    int GroupTotal(SpawnGroup g)
    {
        int total = 0;
        if (g.zombies != null)
            foreach (ZombieEntry e in g.zombies)
                if (e != null) total += ScaledCount(e.count);
        return total;
    }

    int ScaledCount(int count)
    {
        if (loopRound <= 0) return count;
        return Mathf.Max(1, Mathf.RoundToInt(count * Mathf.Pow(loopCountMultiplier, loopRound)));
    }

    int RoutesPerSpawn(SpawnGroup g)
    {
        if (g.routePickMode != RoutePickMode.AllAtOnce) return 1;
        return Mathf.Max(1, ResolveRoutes(g).Count);
    }

    int CountAlive()
    {
        int alive = 0;
        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            ZombieHealth z = spawned[i];
            if (z == null || z.isDead)
            {
                spawned.RemoveAt(i);
                continue;
            }
            alive++;
        }
        return alive;
    }

    void Update()
    {
        if (!showLiveStatusInBanner || !IsRunning || CurrentLevelIndex < 0 || isShowingStatusCountdown) return;

        // 「殭屍來襲！」等短暫訊息顯示中，先不要蓋掉
        if (hideBannerCoroutine != null) return;

        // 休息倒數期間由 RunLevel 自己寫文字
        if (runningGroups == 0 && AliveCount == 0 && PendingSpawnCount == 0) return;

        RefreshLiveStatus();
    }

    int LevelTotal(int index)
    {
        if (index < 0 || index >= levels.Count || levels[index] == null) return 0;
        Level level = levels[index];
        int total = 0;
        foreach (SpawnGroup g in level.groups)
            if (g != null) total += GroupTotal(g) * RoutesPerSpawn(g);
        return total * Mathf.Max(1, level.groupRepeatCount);
    }

    string LevelDisplayName(int index)
    {
        string name = levels[index].levelName;
        return string.IsNullOrWhiteSpace(name) ? $"Level {index + 1}" : name;
    }
}

// 標記在 string 欄位上，Inspector 會顯示 ZombieSpawnManager 路線的下拉選單
public class ZombieRouteNameAttribute : PropertyAttribute { }
