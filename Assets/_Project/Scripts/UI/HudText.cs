using TMPro;
using UnityEngine;

/// <summary>
/// HUD 文字小工具：複製子彈數文字（同字型、同大小、同父物件）來做新的 HUD 數字，
/// 讓玩家血量、基地血量跟子彈數看起來是同一套樣式。
/// </summary>
public static class HudText
{
    /// <summary>找到場景裡的子彈數文字（ShootingController.ammoText），找不到回傳 null</summary>
    public static TextMeshProUGUI FindAmmoText()
    {
        foreach (ShootingController gun in Object.FindObjectsByType<ShootingController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (gun.ammoText != null) return gun.ammoText;
        return null;
    }

    /// <summary>複製子彈數文字，只留文字本身；位置跟子彈數一樣，由呼叫的人自己調整</summary>
    public static TextMeshProUGUI CloneAmmoText(string name)
    {
        TextMeshProUGUI ammo = FindAmmoText();
        if (ammo == null) return null;

        GameObject copy = Object.Instantiate(ammo.gameObject, ammo.transform.parent, false);
        copy.name = name;
        // 複製過來的其他腳本或子物件都拿掉
        foreach (Transform child in copy.transform) Object.Destroy(child.gameObject);
        foreach (MonoBehaviour mb in copy.GetComponents<MonoBehaviour>())
            if (!(mb is TextMeshProUGUI) && !(mb is UnityEngine.UI.BaseMeshEffect)) Object.Destroy(mb);
        // HudVisibility 可能已經在子彈數上加了 CanvasGroup（而且可能是隱藏狀態），複製品不要帶過去
        CanvasGroup group = copy.GetComponent<CanvasGroup>();
        if (group != null) { group.alpha = 1f; Object.Destroy(group); }

        TextMeshProUGUI text = copy.GetComponent<TextMeshProUGUI>();
        text.raycastTarget = false;
        copy.SetActive(true);
        return text;
    }

    /// <summary>子彈數文字的高度（框沒有高度時用字體大小估）</summary>
    public static float HeightOf(TextMeshProUGUI text)
    {
        if (text == null) return 0f;
        float h = text.rectTransform.rect.height;
        return h > 0f ? h : text.fontSize * 1.2f;
    }
}
