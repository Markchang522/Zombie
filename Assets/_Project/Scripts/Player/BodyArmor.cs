using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 防彈衣：在血條下面多一條藍色的護甲條，受到攻擊時先扣護甲，扣完才扣血。
/// 掛在玩家身上（GearShop 會自動加上），在商店買防彈衣後才會出現。
/// </summary>
public class BodyArmor : MonoBehaviour
{
    [Tooltip("護甲上限（0 = 還沒有防彈衣）")]
    public int maxArmor = 0;
    public int currentArmor = 0;
    public Color barColor = new Color(0.25f, 0.6f, 1f, 1f);

    private GameObject barRoot;
    private RectTransform fill;

    public bool HasArmor { get { return maxArmor > 0; } }
    public bool IsFull { get { return currentArmor >= maxArmor; } }

    void Start()
    {
        CreateBar();
        UpdateBar();
    }

    /// <summary>吸收傷害，回傳還剩多少傷害要扣血</summary>
    public int Absorb(int damage)
    {
        if (currentArmor <= 0 || damage <= 0) return damage;

        int absorbed = Mathf.Min(currentArmor, damage);
        currentArmor -= absorbed;
        UpdateBar();
        return damage - absorbed;
    }

    /// <summary>提高護甲上限並補滿</summary>
    public void SetMax(int value)
    {
        maxArmor = Mathf.Max(0, value);
        currentArmor = maxArmor;
        UpdateBar();
    }

    public void Repair()
    {
        currentArmor = maxArmor;
        UpdateBar();
    }

    private void CreateBar()
    {
        PlayerHealth health = GetComponent<PlayerHealth>();
        if (health == null || health.healthSlider == null) return;

        RectTransform hp = health.healthSlider.GetComponent<RectTransform>();

        barRoot = new GameObject("ArmorBar", typeof(RectTransform));
        barRoot.layer = hp.gameObject.layer;
        RectTransform rect = barRoot.GetComponent<RectTransform>();
        rect.SetParent(hp.parent, false);
        rect.SetSiblingIndex(hp.GetSiblingIndex() + 1);
        rect.anchorMin = hp.anchorMin;
        rect.anchorMax = hp.anchorMax;
        rect.pivot = hp.pivot;
        rect.sizeDelta = new Vector2(hp.sizeDelta.x, hp.sizeDelta.y * 0.7f);
        // 放在血條正下方
        rect.anchoredPosition = hp.anchoredPosition + new Vector2(0f, -(hp.sizeDelta.y + 6f));

        Image bg = barRoot.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.5f);
        bg.raycastTarget = false;

        GameObject f = new GameObject("Fill", typeof(RectTransform));
        f.layer = barRoot.layer;
        fill = f.GetComponent<RectTransform>();
        fill.SetParent(rect, false);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.pivot = new Vector2(0f, 0.5f);
        fill.offsetMin = new Vector2(2f, 2f);
        fill.offsetMax = new Vector2(-2f, -2f);
        Image fi = f.AddComponent<Image>();
        fi.color = barColor;
        fi.raycastTarget = false;
    }

    private void UpdateBar()
    {
        if (barRoot == null) return;

        barRoot.SetActive(HasArmor);
        if (!HasArmor) return;

        float ratio = Mathf.Clamp01((float)currentArmor / maxArmor);
        fill.anchorMax = new Vector2(ratio, 1f);
    }

    void OnDestroy()
    {
        if (barRoot != null) Destroy(barRoot);
    }
}
