using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ZombieSpawnManager : MonoBehaviour
{
    [System.Serializable]
    public class SpawnRoute
    {
        public string routeName = "Route";
        [Tooltip("勾選才會使用這條路線生成殭屍；取消勾選就暫停這條路線")]
        public bool isEnabled = true;
        [Tooltip("這個路線的殭屍生成點")]
        public Transform spawnPoint;
        [Tooltip("這個生成點對應的固定路徑點（依順序排好）")]
        public Transform[] waypoints;
    }

    public enum SpawnOrderMode
    {
        RandomRoute, // 每次隨機挑 1 組（只在已啟用的路線中挑）
        Sequential   // 依序輪流（只輪流已啟用的路線）
    }

    [Header("Zombie Prefab")]
    [Tooltip("殭屍 Prefab（需包含 NavMeshAgent 與 ZombieWaypointPatrol）")]
    public GameObject zombiePrefab;

    [System.Serializable]
    public class ExtraZombieType
    {
        [Tooltip("其他種類的殭屍 Prefab，例如遠程殭屍 zombie2")]
        public GameObject prefab;
        [Tooltip("每次生成時改生這種殭屍的機率（0 ~ 1）")]
        [Range(0f, 1f)]
        public float spawnChance = 0.25f;
    }

    [Header("Extra Zombie Types（其他種類殭屍，沒抽中就生成上面的 Zombie Prefab）")]
    public ExtraZombieType[] extraZombieTypes;

    [Header("Spawn Routes（每組 = 1 個生成點 + 1 條路徑）")]
    [Tooltip("每條路線都有「Is Enabled」，只有勾選的路線會生成殭屍")]
    public SpawnRoute[] spawnRoutes;
    public SpawnOrderMode orderMode = SpawnOrderMode.RandomRoute;

    [Header("Auto Spawn Settings")]
    public bool autoSpawn = true;
    public float spawnInterval = 5f;
    public int maxActiveZombies = 12;

    [Header("Markers（路線點、生成點的方塊）")]
    [Tooltip("勾選：遊戲執行時把生成點和路線點的方塊隱藏（編輯器的 Scene 裡照樣看得到，方便調路線）")]
    public bool hideMarkersInGame = true;

    private int nextRouteIndex = 0;

    /// <summary>自動生成迴圈是否在跑（被 ZombieDirector 接管時為 false）</summary>
    public bool IsAutoSpawning { get; private set; }

    // 每隻生出來的殭屍走的是哪條路線（給小地圖判斷「路上還有殭屍」）
    private struct TrackedZombie { public ZombieHealth health; public int routeIndex; }
    private readonly List<TrackedZombie> trackedZombies = new List<TrackedZombie>();

    void TrackZombie(GameObject zombieObj, int routeIndex)
    {
        ZombieHealth zh = zombieObj != null ? zombieObj.GetComponent<ZombieHealth>() : null;
        if (zh != null) trackedZombies.Add(new TrackedZombie { health = zh, routeIndex = routeIndex });
    }

    /// <summary>把還有活著的殭屍的路線索引加進 result（順便清掉已死亡的）</summary>
    public void AddRoutesWithAliveZombies(HashSet<int> result)
    {
        for (int i = trackedZombies.Count - 1; i >= 0; i--)
        {
            ZombieHealth zh = trackedZombies[i].health;
            if (zh == null || zh.isDead) { trackedZombies.RemoveAt(i); continue; }
            result.Add(trackedZombies[i].routeIndex);
        }
    }

    void Awake()
    {
        if (hideMarkersInGame) HideRouteMarkers();
    }

    // 只關掉點本身的 Renderer，物件和位置都保留，殭屍照樣走這些點
    void HideRouteMarkers()
    {
        if (spawnRoutes == null) return;
        foreach (SpawnRoute route in spawnRoutes)
        {
            if (route == null) continue;
            HideMarker(route.spawnPoint);
            if (route.waypoints == null) continue;
            foreach (Transform wp in route.waypoints) HideMarker(wp);
        }
    }

    static void HideMarker(Transform t)
    {
        if (t == null) return;
        Renderer r = t.GetComponent<Renderer>();
        if (r != null) r.enabled = false;
    }

    void Start()
    {
        if (autoSpawn)
        {
            StartCoroutine(SpawnLoop());
        }
    }

    IEnumerator SpawnLoop()
    {
        IsAutoSpawning = true;
        while (true)
        {
            yield return new WaitForSeconds(spawnInterval);

            if (ZombieHealth.All.Count < maxActiveZombies)
            {
                SpawnZombie();
            }
        }
    }

    void OnDisable()
    {
        // 物件被關掉時協程會停止（只停用元件的話協程會繼續跑）
        if (!gameObject.activeInHierarchy) IsAutoSpawning = false;
    }

    // 目前可用的路線（已啟用、有生成點）的索引清單
    public List<int> GetEnabledRouteIndices()
    {
        List<int> indices = new List<int>();

        if (spawnRoutes == null) return indices;

        for (int i = 0; i < spawnRoutes.Length; i++)
        {
            SpawnRoute route = spawnRoutes[i];
            if (route != null && route.isEnabled && route.spawnPoint != null)
            {
                indices.Add(i);
            }
        }

        return indices;
    }

    public void SpawnZombie()
    {
        if (zombiePrefab == null) return;

        List<int> candidates = GetEnabledRouteIndices();
        if (candidates.Count == 0) return; // 沒有任何啟用的路線，不生成

        int chosenIndex;
        if (orderMode == SpawnOrderMode.RandomRoute)
        {
            chosenIndex = candidates[Random.Range(0, candidates.Count)];
        }
        else
        {
            chosenIndex = candidates[nextRouteIndex % candidates.Count];
            nextRouteIndex++;
        }

        SpawnRoute route = spawnRoutes[chosenIndex];

        GameObject zombieObj = Instantiate(ChooseZombiePrefab(), route.spawnPoint.position, route.spawnPoint.rotation);
        TrackZombie(zombieObj, chosenIndex);
        ZombieWaypointPatrol patrol = zombieObj.GetComponent<ZombieWaypointPatrol>();
        if (patrol != null)
        {
            patrol.SetPath(route.waypoints);
        }
    }

    // 依序擲骰，抽中哪一種就生成哪一種；都沒抽中就用預設的 zombiePrefab
    GameObject ChooseZombiePrefab()
    {
        if (extraZombieTypes != null)
        {
            foreach (ExtraZombieType type in extraZombieTypes)
            {
                if (type != null && type.prefab != null && Random.value < type.spawnChance)
                {
                    return type.prefab;
                }
            }
        }
        return zombiePrefab;
    }

    // ---- 給 ZombieDirector 使用：指定種類與路線生成 ----

    // 依名稱找路線索引；找不到回傳 -1
    public int FindRouteIndex(string routeName)
    {
        if (spawnRoutes == null) return -1;
        for (int i = 0; i < spawnRoutes.Length; i++)
        {
            if (spawnRoutes[i] != null && spawnRoutes[i].routeName == routeName) return i;
        }
        return -1;
    }

    // 在指定路線生成指定 Prefab（不看 isEnabled，由導演決定）；prefab 為 null 時用預設 zombiePrefab
    public GameObject SpawnZombieOnRoute(GameObject prefab, int routeIndex)
    {
        if (prefab == null) prefab = zombiePrefab;
        if (prefab == null || spawnRoutes == null || routeIndex < 0 || routeIndex >= spawnRoutes.Length) return null;

        SpawnRoute route = spawnRoutes[routeIndex];
        if (route == null || route.spawnPoint == null) return null;

        GameObject zombieObj = Instantiate(prefab, route.spawnPoint.position, route.spawnPoint.rotation);
        TrackZombie(zombieObj, routeIndex);
        ZombieWaypointPatrol patrol = zombieObj.GetComponent<ZombieWaypointPatrol>();
        if (patrol != null)
        {
            patrol.SetPath(route.waypoints);
        }
        return zombieObj;
    }

    // ---- 遊戲中動態開關路線（給其他腳本呼叫，例如依波次解鎖新路線）----

    public void SetRouteEnabled(int index, bool value)
    {
        if (spawnRoutes == null || index < 0 || index >= spawnRoutes.Length) return;
        if (spawnRoutes[index] != null) spawnRoutes[index].isEnabled = value;
    }

    public void SetRouteEnabled(string routeName, bool value)
    {
        if (spawnRoutes == null) return;

        foreach (SpawnRoute route in spawnRoutes)
        {
            if (route != null && route.routeName == routeName)
            {
                route.isEnabled = value;
            }
        }
    }
}
