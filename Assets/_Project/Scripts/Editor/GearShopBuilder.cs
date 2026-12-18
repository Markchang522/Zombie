using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 選單 Tools > 加上防彈衣與背包：把商店右邊的武器框拉高，在下面加上 GEAR 區的兩個按鈕，並接好 GearShop。
/// 只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class GearShopBuilder
{
    private const string Title = "加上防彈衣與背包";

    [MenuItem("Tools/加上防彈衣與背包")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "請先停止 Play 再執行。", "OK");
            return;
        }

        WeaponUpgradeManager manager = Object.FindAnyObjectByType<WeaponUpgradeManager>();
        if (manager == null || manager.panel == null)
        {
            EditorUtility.DisplayDialog(Title, "找不到 WeaponUpgradeManager，請先打開 s1 場景。", "OK");
            return;
        }
        if (manager.GetComponent<GearShop>() != null)
        {
            EditorUtility.DisplayDialog(Title, "已經加過了。", "OK");
            return;
        }

        RectTransform box = manager.panel.transform.Find("WeaponBox") as RectTransform;
        if (box == null)
        {
            EditorUtility.DisplayDialog(Title, "找不到商店裡的 WeaponBox。", "OK");
            return;
        }

        // 範本按鈕：沿用武器按鈕的外觀
        Button template = box.GetComponentInChildren<Button>(true);
        TextMeshProUGUI titleTemplate = box.Find("Title") != null ? box.Find("Title").GetComponent<TextMeshProUGUI>() : null;
        if (template == null)
        {
            EditorUtility.DisplayDialog(Title, "WeaponBox 裡沒有按鈕可以當範本。", "OK");
            return;
        }

        // 框拉高 220，原本的內容整體往上移 110，下面空出位置
        Undo.RecordObject(box, Title);
        box.sizeDelta += new Vector2(0f, 220f);
        foreach (Transform child in box)
        {
            RectTransform r = (RectTransform)child;
            Undo.RecordObject(r, Title);
            r.anchoredPosition += new Vector2(0f, 110f);
        }

        float bottom = -box.sizeDelta.y * 0.5f;

        if (titleTemplate != null)
        {
            GameObject gearTitle = Object.Instantiate(titleTemplate.gameObject, box);
            gearTitle.name = "GearTitle";
            RectTransform gr = (RectTransform)gearTitle.transform;
            gr.anchoredPosition = new Vector2(0f, bottom + 230f);
            gr.sizeDelta = new Vector2(800f, 50f);
            TextMeshProUGUI t = gearTitle.GetComponent<TextMeshProUGUI>();
            t.text = "GEAR";
            t.fontSize = 36f;
            Undo.RegisterCreatedObjectUndo(gearTitle, Title);
        }

        Button armorBtn = CloneButton(template, box, "ArmorBtn", bottom + 160f, out TextMeshProUGUI armorLabel);
        Button packBtn = CloneButton(template, box, "BackpackBtn", bottom + 65f, out TextMeshProUGUI packLabel);
        armorLabel.text = "Body Armor";
        packLabel.text = "Backpack";

        GearShop shop = Undo.AddComponent<GearShop>(manager.gameObject);
        shop.armorButton = armorBtn;
        shop.armorLabel = armorLabel;
        shop.backpackButton = packBtn;
        shop.backpackLabel = packLabel;

        EditorUtility.SetDirty(shop);
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        EditorUtility.DisplayDialog(Title, "完成！請按 Ctrl + S 存檔，再按 Play 到補給區開商店測試。", "OK");
    }

    private static Button CloneButton(Button template, Transform parent, string name, float y, out TextMeshProUGUI label)
    {
        GameObject go = Object.Instantiate(template.gameObject, parent);
        go.name = name;
        RectTransform r = (RectTransform)go.transform;
        r.anchoredPosition = new Vector2(0f, y);
        Undo.RegisterCreatedObjectUndo(go, "Create Gear Button");

        Button b = go.GetComponent<Button>();
        b.onClick.RemoveAllListeners();
        b.interactable = true;
        label = go.GetComponentInChildren<TextMeshProUGUI>(true);
        return b;
    }
}
