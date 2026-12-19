using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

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
    }

    [Header("References")]
    [Tooltip("留空會自動尋找場景中的 ZombieSpawnManager")]
    public ZombieSpawnManager spawnManager;

    [Tooltip("（選用）顯示關卡／剩餘殭屍的文字")]
    public TextMeshProUGUI statusText;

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

    [Header("Performance")]
    [Tooltip("場上活著的殭屍達到這個數量時暫停生成，降到以下再繼續（手機建議 10~15，0 = 不限制）")]
    public int maxAliveAtOnce = 15;

    [Header("Events")]
    public UnityEvent<int> onLevelStart;     // 參數：關卡索引（0 開始）
    public UnityEvent<int> onLevelCleared;
    public UnityEvent onAllLevelsCleared;

    // ---- 執行中狀態（給 UI 或其他腳本讀）----
    public int CurrentLevelIndex { get; private set; } = -1;
    public bool IsRunning { get; private set; }
    public int AliveCount => CountAlive();
    public int PendingSpawnCount { get; private set; }  // 這關還沒生出來的數量

    private readonly List<ZombieHealth> spawned = new List<ZombieHealth>();
    private readonly Dictionary<SpawnGroup, int> sequentialCursor = new Dictionary<SpawnGroup, int>();
    private int runningGroups = 0;
    // 正在生成中的組各自使用的路線索引（給小地圖畫路線用）
    private readonly List<List<int>> activeRouteSets = new List<List<int>>();
    // 即將生成（還在等待中）的組會用的路線：生成前就先在地圖上標示
    private readonly List<List<int>> upcomingRouteSets = new List<List<int>>();
    private int loopRound = 0;

#if UNITY_EDITOR
    // 剛把元件加到物件上時，若沒有任何關卡就自動填入範例
    void Reset()
    {
        if (levels == null || levels.Count == 0) FillExampleLevel();
    }

    // 元件右上角 ⋮ 選單 →「填入範例關卡」，會在清單最後加一關範例
    [ContextMenu("填入範例關卡")]
    void FillExampleLevel()
    {
        const string dir = "Assets/_Project/Prefabs/Zombies/";
        GameObject melee  = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(dir + "zombie1.prefab"); // 近戰
        GameObject gunner = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(dir + "zombie2.prefab"); // 遠程
        GameObject bomber = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(dir + "zombie3.prefab"); // 自爆

        if (spawnManager == null) spawnManager = FindFirstObjectByType<ZombieSpawnManager>();
        UnityEditor.Undo.RecordObject(this, "填入範例關卡");

        Level level = new Level
        {
            levelName = $"Level {levels.Count + 1}",
            restAfterClear = 5f,
            groups = new List<SpawnGroup>
            {
                // 1. 暖身：只有近戰，從單一路線慢慢出
                new SpawnGroup
                {
                    note = "暖身：近戰小隊",
                    zombies = new List<ZombieEntry> { new ZombieEntry { prefab = melee, count = 4 } },
                    routes = new[] { "5" },
                    routePickMode = RoutePickMode.Sequential,
                    spawnInterval = 1.5f,
                    delayBefore = 0f
                },
                // 2. 兩條路線輪流，近戰中夾著遠程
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
                // 3. 側翼突襲：跟下一組同時進行，混一隻自爆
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
                // 4. 清場後的壓軸：兩條路線同時各出一隻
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

        // 由導演接手生成；在 ZombieSpawnManager.Start 之前關掉它的自動生成
        if (spawnManager != null) spawnManager.autoSpawn = false;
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

    IEnumerator RunAllLevels()
    {
        IsRunning = true;

        int i = Mathf.Clamp(startLevelIndex, 0, levels.Count - 1);

        // Game Over 按「重新開始」：一律從第 1 關開始，而且不再跑教學
        bool restarted = RestartFromFirstLevel;
        RestartFromFirstLevel = false;
        if (restarted) i = 0;

        // 第 1 關之前的教學關卡：教學跑完才開始倒數出殭屍
        if (runTutorial && i == 0 && !restarted)
        {
            SetStatus("Tutorial");
            TutorialManager tutorial = FindFirstObjectByType<TutorialManager>();
            if (tutorial == null) tutorial = gameObject.AddComponent<TutorialManager>();
            yield return tutorial.Run(this);
        }

        // 開場倒數期間先標示第一組的路線，並先顯示這關的資訊（殭屍還沒生成就看得到）
        List<int> firstUpcoming = MarkUpcoming(FirstGroup(i));
        float countdown = startDelay;
        do
        {
            SetStatus($"{LevelDisplayName(i)}   Zombies: {LevelTotal(i)}   Starts in {Mathf.CeilToInt(Mathf.Max(countdown, 0f))}s");
            countdown -= Time.deltaTime;
            yield return null;
        } while (countdown > 0f);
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
        SetStatus("All Levels Cleared!");
    }

    IEnumerator RunLevel(int index)
    {
        Level level = levels[index];
        CurrentLevelIndex = index;
        spawned.Clear();
        sequentialCursor.Clear();
        runningGroups = 0;

        int repeats = Mathf.Max(1, level.groupRepeatCount);

        PendingSpawnCount = 0;
        foreach (SpawnGroup g in level.groups)
        {
            if (g != null) PendingSpawnCount += GroupTotal(g) * RoutesPerSpawn(g);
        }
        PendingSpawnCount *= repeats;

        onLevelStart?.Invoke(index);

        for (int rep = 0; rep < repeats; rep++)
        {
            if (rep > 0)
            {
                // 重複前的等待期間，先標示下一輪第一組的路線
                List<int> repeatUpcoming = MarkUpcoming(FirstGroup(index));
                if (level.waitForClearBetweenRepeats)
                {
                    while (runningGroups > 0) yield return null;
                    while (CountAlive() > 0) yield return null;
                }
                if (level.delayBetweenRepeats > 0f) yield return new WaitForSeconds(level.delayBetweenRepeats);
                UnmarkUpcoming(repeatUpcoming);
            }

            foreach (SpawnGroup group in level.groups)
            {
                if (group == null) continue;

                // 等待生成的期間（等清空、開始前延遲）先在地圖上標示這組的路線
                List<int> upcoming = MarkUpcoming(group);

                if (group.waitForClear)
                {
                    // 先等前面平行中的組生完，再等場上清空
                    while (runningGroups > 0) yield return null;
                    while (CountAlive() > 0) yield return null;
                }

                if (group.delayBefore > 0f) yield return new WaitForSeconds(group.delayBefore);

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
            // 休息期間預告下一關第一組的路線
            int nextIndex = index + 1 < levels.Count ? index + 1 : (loopAfterLastLevel ? 0 : -1);
            List<int> nextUpcoming = nextIndex >= 0 ? MarkUpcoming(FirstGroup(nextIndex)) : null;

            float t = level.restAfterClear;
            while (t > 0f)
            {
                SetStatus(nextIndex >= 0
                    ? $"{LevelDisplayName(index)} Cleared!   Next: {LevelDisplayName(nextIndex)}   Zombies: {LevelTotal(nextIndex)}   Starts in {Mathf.CeilToInt(t)}s"
                    : $"{LevelDisplayName(index)} Cleared!  Next level in {Mathf.CeilToInt(t)}s");
                t -= Time.deltaTime;
                yield return null;
            }

            UnmarkUpcoming(nextUpcoming);
        }
    }

    IEnumerator RunGroup(SpawnGroup group)
    {
        runningGroups++;

        List<int> routeIndices = ResolveRoutes(group);
        if (routeIndices.Count == 0)
        {
            Debug.LogWarning($"[ZombieDirector] 「{group.note}」找不到任何可用的路線，略過這組。", this);
            PendingSpawnCount -= GroupTotal(group) * RoutesPerSpawn(group);
            runningGroups--;
            yield break;
        }

        activeRouteSets.Add(routeIndices);

        List<GameObject> sequence = BuildSpawnSequence(group);
        int total = sequence.Count;
        for (int n = 0; n < total; n++)
        {
            // 場上太多就先等（手機效能）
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

    /// <summary>
    /// 把不是導演生出來的殭屍（例如 Boss 召喚的）算進這一關：
    /// 要等牠們也被打倒，這關才算過關。
    /// </summary>
    public void RegisterExtraZombie(ZombieHealth zombie)
    {
        if (zombie == null || zombie.isDead || !IsRunning) return;
        if (!spawned.Contains(zombie)) spawned.Add(zombie);
    }

    /// <summary>
    /// 教學用：生成幾隻殭屍，用第 1 關第一組的第一種殭屍。
    /// 有指定 routeName 而且找得到 → 全部走那條路線；否則走第 1 關第一組的路線。回傳生成的殭屍
    /// </summary>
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

    /// <summary>把「即將生成殭屍」（還在等待中）的路線索引加進 result</summary>
    public void AddUpcomingRoutes(HashSet<int> result)
    {
        if (!isActiveAndEnabled) return;
        foreach (List<int> set in upcomingRouteSets)
            foreach (int r in set) result.Add(r);
    }

    /// <summary>把目前正在生成殭屍的路線索引（ZombieSpawnManager.spawnRoutes 的索引）加進 result</summary>
    public void AddSpawningRoutes(HashSet<int> result)
    {
        if (!isActiveAndEnabled) return;
        foreach (List<int> set in activeRouteSets)
            foreach (int r in set) result.Add(r);
    }

    void SpawnOne(GameObject prefab, int routeIndex)
    {
        PendingSpawnCount = Mathf.Max(0, PendingSpawnCount - 1);

        GameObject go = spawnManager.SpawnZombieOnRoute(prefab, routeIndex);
        if (go == null) return;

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

    // 依 mixOrder 排出這組每一隻的出場順序（null = 用預設 Zombie Prefab）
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
        if (statusText == null || !IsRunning || CurrentLevelIndex < 0) return;

        // 休息倒數期間由 RunLevel 自己寫文字
        if (runningGroups == 0 && AliveCount == 0 && PendingSpawnCount == 0) return;

        SetStatus($"{LevelDisplayName(CurrentLevelIndex)}   Zombies Left: {AliveCount + PendingSpawnCount}");
    }

    /// <summary>這關總共會生成幾隻殭屍（所有組 × 路線數 × 重複輪數）</summary>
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

    void SetStatus(string text)
    {
        if (statusText != null) statusText.text = text;
    }
}

// 標記在 string 欄位上，Inspector 會顯示 ZombieSpawnManager 路線的下拉選單
public class ZombieRouteNameAttribute : PropertyAttribute { }
