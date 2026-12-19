using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 統一管理 HUD 在不同狀態下要不要顯示，讓不該出現的 UI 消失：
///   購買頁面（補給商店、砲台建造選單）／玩家死亡／基地被破壞（遊戲結束）。
/// 用 CanvasGroup 的透明度隱藏，不改物件的開關，所以不會跟各腳本自己的 SetActive 打架。
/// 遊戲開始時自動產生，場景不需要設定。
///
/// 顯示規則（✓ 顯示、✗ 隱藏）：
///                       一般  購買頁面  玩家死亡  遊戲結束
///   準心、狙擊鏡          ✓      ✗        ✗        ✗
///   小地圖                ✓      ✗        ✗        ✗
///   關卡提示              ✓      ✗        ✓        ✗
///   HP、基地血量          ✓      ✗        ✗        ✗
///   子彈、金錢            ✓      ✓        ✗        ✗
///   基地被攻擊警告        ✓      ✗        ✓        ✗
///   按鍵提示              ✓      ✗        ✗        ✗
///   教學（文字＋箭頭）    ✓      ✗        ✗        ✗
///   自爆殭屍警告          ✓      ✗        ✗        ✗
///   受傷畫面效果          ✓      ✓        ✓        ✗
/// </summary>
public class HudVisibility : MonoBehaviour
{
    public enum HudState { Normal, PurchaseMenu, PlayerDead, GameOver }

    /// <summary>目前的 HUD 狀態（其他腳本可以查，例如教學的 3D 箭頭）</summary>
    public static HudState State { get; private set; } = HudState.Normal;

    private static HudVisibility instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        State = HudState.Normal;
        if (instance != null) return;
        GameObject go = new GameObject("HudVisibility");
        instance = go.AddComponent<HudVisibility>();
        // 重新載入場景（Restart）時物件會被刪掉，下次載入場景再產生
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        State = HudState.Normal;
        if (instance == null) instance = new GameObject("HudVisibility").AddComponent<HudVisibility>();
    }

    [System.Flags]
    enum Show
    {
        None = 0,
        Normal = 1,
        Menu = 2,
        Dead = 4,
        GameOver = 8,
        All = Normal | Menu | Dead | GameOver
    }

    private struct Element
    {
        public GameObject target;
        public Show visibleIn;
    }

    private readonly List<Element> elements = new List<Element>();
    private readonly Dictionary<GameObject, CanvasGroup> groups = new Dictionary<GameObject, CanvasGroup>();
    private float nextRefresh;

    private PlayerHealth player;
    private WeaponUpgradeManager[] shops = new WeaponUpgradeManager[0];

    void LateUpdate()
    {
        // 有些 UI 是遊戲中才產生的（血量數字、教學、自爆警告…），每 0.5 秒重新收集一次
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.5f;
            Collect();
        }

        State = ComputeState();
        Show current = ToFlag(State);

        foreach (Element e in elements)
        {
            if (e.target == null) continue;
            SetVisible(e.target, (e.visibleIn & current) != 0);
        }

        // 不是一般狀態時，大地圖一定收起來
        if (State != HudState.Normal && MinimapCamera.Instance != null && MinimapCamera.Instance.IsFullMap)
            MinimapCamera.Instance.SetFullMap(false);
    }

    HudState ComputeState()
    {
        if (GameOverManager.GameIsOver) return HudState.GameOver;
        if (player != null && player.isDead) return HudState.PlayerDead;
        if (TurretBuildUI.Instance != null && TurretBuildUI.Instance.IsMenuOpen) return HudState.PurchaseMenu;
        foreach (WeaponUpgradeManager shop in shops)
            if (shop != null && shop.IsOpen) return HudState.PurchaseMenu;
        return HudState.Normal;
    }

    static Show ToFlag(HudState s)
    {
        switch (s)
        {
            case HudState.PurchaseMenu: return Show.Menu;
            case HudState.PlayerDead: return Show.Dead;
            case HudState.GameOver: return Show.GameOver;
            default: return Show.Normal;
        }
    }

    void Collect()
    {
        elements.Clear();
        if (player == null) player = FindFirstObjectByType<PlayerHealth>();
        shops = FindObjectsByType<WeaponUpgradeManager>(FindObjectsSortMode.None);

        Show aim = Show.Normal;                                  // 準心、狙擊鏡、小地圖、提示、教學
        Show health = Show.Normal;                               // HP、基地血量
        Show stats = Show.Normal | Show.Menu;                    // 子彈、金錢
        Show levelInfo = Show.Normal | Show.Dead;                // 關卡提示、基地被攻擊警告

        foreach (SniperScope scope in FindObjectsByType<SniperScope>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Add(scope.crosshair, aim);
            Add(scope.scopeOverlay, aim);
        }

        if (MinimapCamera.Instance != null && MinimapCamera.Instance.minimapImage != null)
            Add(MinimapCamera.Instance.minimapImage.gameObject, aim);

        foreach (ZombieDirector d in FindObjectsByType<ZombieDirector>(FindObjectsSortMode.None))
            if (d.statusText != null) Add(d.statusText.gameObject, levelInfo);

        if (player != null && player.healthText != null) Add(player.healthText.gameObject, health);
        TextMeshProUGUI ammo = HudText.FindAmmoText();
        if (ammo != null) Add(ammo.gameObject, stats);
        if (MoneyManager.Instance != null && MoneyManager.Instance.moneyText != null)
            Add(MoneyManager.Instance.moneyText.gameObject, stats);

        foreach (BaseHealth b in FindObjectsByType<BaseHealth>(FindObjectsSortMode.None))
        {
            if (b.healthText != null) Add(b.healthText.gameObject, health);
            else if (b.healthSlider != null) Add(b.healthSlider.gameObject, health);
            BaseAttackAlert alert = b.GetComponent<BaseAttackAlert>();
            if (alert != null && alert.AlertText != null) Add(alert.AlertText.gameObject, levelInfo);
        }

        foreach (WeaponUpgradeManager shop in shops)
            if (shop.zonePrompt != null) Add(shop.zonePrompt.gameObject, aim);
        if (TurretBuildUI.Instance != null && TurretBuildUI.Instance.promptText != null)
            Add(TurretBuildUI.Instance.promptText.gameObject, aim);

        TutorialManager tutorial = FindFirstObjectByType<TutorialManager>();
        if (tutorial != null && tutorial.UIRoot != null) Add(tutorial.UIRoot, aim);

        Add(GameObject.Find("ExploderWarningCanvas"), aim);
        Add(GameObject.Find("PlayerHitEffectCanvas"), Show.All & ~Show.GameOver);
    }

    void Add(GameObject go, Show visibleIn)
    {
        if (go != null) elements.Add(new Element { target = go, visibleIn = visibleIn });
    }

    void SetVisible(GameObject go, bool visible)
    {
        if (!groups.TryGetValue(go, out CanvasGroup g) || g == null)
        {
            g = go.GetComponent<CanvasGroup>();
            if (g == null)
            {
                if (visible) return; // 要顯示又沒有 CanvasGroup：本來就看得到，不用加
                g = go.AddComponent<CanvasGroup>();
            }
            groups[go] = g;
        }

        float alpha = visible ? 1f : 0f;
        if (!Mathf.Approximately(g.alpha, alpha)) g.alpha = alpha;
        g.blocksRaycasts = visible;
        g.interactable = visible;
    }
}
