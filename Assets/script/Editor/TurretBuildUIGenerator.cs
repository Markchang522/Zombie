#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;

public static class TurretBuildUIGenerator
{
    [MenuItem("Tools/Turret/Create Turret Build UI")]
    public static void CreateTurretBuildUI()
    {
        // 1. 建立獨立 Canvas
        GameObject canvasObj = new GameObject("TurretSelectionCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();
        TurretBuildUI buildUI = canvasObj.AddComponent<TurretBuildUI>();

        // 2. 靠近地基時的提示文字（畫面中下方）
        TextMeshProUGUI promptTMP = CreateTMP("PromptText", canvasObj.transform, "Press Y to build turret", 34, Color.white, TextAlignmentOptions.Center);
        RectTransform promptRect = promptTMP.GetComponent<RectTransform>();
        promptRect.anchorMin = new Vector2(0.5f, 0.5f);
        promptRect.anchorMax = new Vector2(0.5f, 0.5f);
        promptRect.anchoredPosition = new Vector2(0f, -110f);
        promptRect.sizeDelta = new Vector2(600f, 60f);
        buildUI.promptText = promptTMP;

        // 3. 半透明全螢幕黑底面板（與 WEAPON UPGRADE 相同）
        GameObject panelObj = new GameObject("TurretBuildPanel");
        panelObj.transform.SetParent(canvasObj.transform, false);
        Image panelImg = panelObj.AddComponent<Image>();
        panelImg.color = new Color(0f, 0f, 0f, 0.78f);
        RectTransform panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;
        buildUI.buildPanel = panelObj;

        // 4. 標題：BUILD TURRET
        TextMeshProUGUI titleTMP = CreateTMP("TitleText", panelObj.transform, "BUILD TURRET", 56, Color.white, TextAlignmentOptions.Center);
        RectTransform titleRect = titleTMP.GetComponent<RectTransform>();
        titleRect.anchoredPosition = new Vector2(0f, 270f);
        titleRect.sizeDelta = new Vector2(800f, 80f);
        buildUI.titleText = titleTMP;

        // 5. 黃色金錢顯示：$ 100000
        TextMeshProUGUI moneyTMP = CreateTMP("MoneyText", panelObj.transform, "$ 100000", 36, new Color(1f, 0.84f, 0f, 1f), TextAlignmentOptions.Center);
        RectTransform moneyRect = moneyTMP.GetComponent<RectTransform>();
        moneyRect.anchoredPosition = new Vector2(0f, 200f);
        moneyRect.sizeDelta = new Vector2(500f, 55f);
        buildUI.moneyText = moneyTMP;

        // 6. 建立三條砲塔選項列
        buildUI.turretOptions.Add(new TurretBuildOption
        {
            turretName = "Heavy Machine Gun",
            description = "Rapid Single-Target",
            cost = 200,
            turretPrefab = FindPrefab("Turret_HeavyMachine01_Prefab")
        });
        buildUI.turretOptions.Add(new TurretBuildOption
        {
            turretName = "Flamethrower Turret",
            description = "Close Range AoE Burn",
            cost = 300,
            turretPrefab = FindPrefab("Turret_Flamethrower01_Prefab")
        });
        buildUI.turretOptions.Add(new TurretBuildOption
        {
            turretName = "Mortar Turret",
            description = "Long Range Explosive",
            cost = 400,
            turretPrefab = FindPrefab("Turret_Mortar01_Prefab")
        });

        float startY = 105f;
        float rowSpacing = 92f;
        for (int i = 0; i < 3; i++)
        {
            TurretBuildOption opt = buildUI.turretOptions[i];
            GameObject rowObj = new GameObject($"OptionRow_{i + 1}");
            rowObj.transform.SetParent(panelObj.transform, false);

            Image rowBg = rowObj.AddComponent<Image>();
            rowBg.color = (i == 0) ? buildUI.selectedRowColor : buildUI.normalRowColor;
            RectTransform rowRect = rowObj.GetComponent<RectTransform>();
            rowRect.anchoredPosition = new Vector2(0f, startY - i * rowSpacing);
            rowRect.sizeDelta = new Vector2(960f, 72f);

            // 左欄：砲塔名稱
            TextMeshProUGUI nameTMP = CreateTMP("NameText", rowObj.transform, opt.turretName, 30, Color.white, TextAlignmentOptions.Left);
            RectTransform nameRect = nameTMP.GetComponent<RectTransform>();
            nameRect.anchoredPosition = new Vector2(-240f, 0f);
            nameRect.sizeDelta = new Vector2(380f, 60f);

            // 中欄：攻擊特色
            TextMeshProUGUI descTMP = CreateTMP("DescText", rowObj.transform, opt.description, 26, Color.white, TextAlignmentOptions.Center);
            RectTransform descRect = descTMP.GetComponent<RectTransform>();
            descRect.anchoredPosition = new Vector2(110f, 0f);
            descRect.sizeDelta = new Vector2(320f, 60f);

            // 右欄：價格
            TextMeshProUGUI costTMP = CreateTMP("CostText", rowObj.transform, $"${opt.cost}", 30, Color.white, TextAlignmentOptions.Right);
            RectTransform costRect = costTMP.GetComponent<RectTransform>();
            costRect.anchoredPosition = new Vector2(360f, 0f);
            costRect.sizeDelta = new Vector2(160f, 60f);

            buildUI.optionBackgrounds.Add(rowBg);
            buildUI.optionNameTexts.Add(nameTMP);
            buildUI.optionDescTexts.Add(descTMP);
            buildUI.optionCostTexts.Add(costTMP);
        }

        // 7. 底部關閉按鈕：Close (B)
        GameObject closeObj = new GameObject("CloseButton");
        closeObj.transform.SetParent(panelObj.transform, false);
        Image closeImg = closeObj.AddComponent<Image>();
        closeImg.color = buildUI.normalRowColor;
        Button closeBtn = closeObj.AddComponent<Button>();
        RectTransform closeRect = closeObj.GetComponent<RectTransform>();
        closeRect.anchoredPosition = new Vector2(0f, -210f);
        closeRect.sizeDelta = new Vector2(420f, 68f);

        TextMeshProUGUI closeTMP = CreateTMP("CloseText", closeObj.transform, "Close (B)", 32, Color.white, TextAlignmentOptions.Center);
        RectTransform closeTextRect = closeTMP.GetComponent<RectTransform>();
        closeTextRect.anchorMin = Vector2.zero;
        closeTextRect.anchorMax = Vector2.one;
        closeTextRect.offsetMin = Vector2.zero;
        closeTextRect.offsetMax = Vector2.zero;
        buildUI.closeButton = closeBtn;

        Selection.activeGameObject = canvasObj;
        EditorUtility.DisplayDialog(
            "建立完成",
            "已自動生成 TurretSelectionCanvas 與參考圖風格的砲塔建造介面，並自動綁定三種砲塔 Prefab！\n\n接下來請把地基（TurretBase）上的舊建造腳本移除，改掛 TurretBuildSpot.cs 即可。",
            "確定"
        );
    }

    private static TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float fontSize, Color color, TextAlignmentOptions align)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = align;
        return tmp;
    }

    private static GameObject FindPrefab(string prefabName)
    {
        string[] guids = AssetDatabase.FindAssets($"{prefabName} t:Prefab");
        if (guids.Length == 0) return null;
        return AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guids[0]));
    }
}
#endif
