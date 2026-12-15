using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 選單 Tools > 建立槍械升級面板：在目前場景產生升級面板並接好所有欄位。
/// 只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class WeaponUpgradePanelBuilder
{
    [MenuItem("Tools/建立槍械升級面板")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("建立槍械升級面板", "請先停止 Play 再執行。", "OK");
            return;
        }

        if (Object.FindAnyObjectByType<WeaponUpgradeManager>() != null)
        {
            EditorUtility.DisplayDialog("建立槍械升級面板", "場景裡已經有 WeaponUpgradeManager 了。", "OK");
            return;
        }

        GameObject canvasObject = GameObject.Find("CrosshairDot");
        if (canvasObject == null || canvasObject.GetComponent<Canvas>() == null)
        {
            EditorUtility.DisplayDialog("建立槍械升級面板", "找不到 CrosshairDot 這個 Canvas，請先打開 s1 場景。", "OK");
            return;
        }

        Transform canvas = canvasObject.transform;

        // 全螢幕半透明黑底
        RectTransform panel = CreateRect("UpgradePanel", canvas);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.sizeDelta = Vector2.zero;
        panel.anchoredPosition = Vector2.zero;
        panel.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);

        // 放在 GameOverPanel 前面，遊戲結束畫面才會蓋在最上層
        Transform gameOver = canvas.Find("GameOverPanel");
        if (gameOver != null) panel.SetSiblingIndex(gameOver.GetSiblingIndex());

        RectTransform box = CreateRect("Box", panel);
        box.sizeDelta = new Vector2(900f, 640f);
        Image boxImage = box.gameObject.AddComponent<Image>();
        boxImage.color = new Color(0.12f, 0.12f, 0.12f, 1f);

        CreateText("Title", box, "WEAPON UPGRADE", 52f, Color.white, 250f);
        TextMeshProUGUI money = CreateText("UpgradeMoneyText", box, "$ 0", 36f, new Color(1f, 0.84f, 0f), 180f);

        Button damageButton = CreateButton("DamageBtn", box, "Damage", 80f, 800f, out TextMeshProUGUI damageLabel);
        Button rateButton = CreateButton("FireRateBtn", box, "Fire Rate", -20f, 800f, out TextMeshProUGUI rateLabel);
        Button magButton = CreateButton("MagazineBtn", box, "Magazine", -120f, 800f, out TextMeshProUGUI magLabel);
        Button closeButton = CreateButton("CloseBtn", box, "Close (B)", -240f, 360f, out _);

        GameObject managerObject = new GameObject("WeaponUpgradeManager");
        WeaponUpgradeManager manager = managerObject.AddComponent<WeaponUpgradeManager>();
        manager.panel = panel.gameObject;
        manager.moneyLabel = money;
        manager.closeButton = closeButton;
        manager.options = new[]
        {
            CreateOption(WeaponUpgradeManager.UpgradeType.Damage, "Damage", 50f, damageButton, damageLabel),
            CreateOption(WeaponUpgradeManager.UpgradeType.FireRate, "Fire Rate", 20f, rateButton, rateLabel),
            CreateOption(WeaponUpgradeManager.UpgradeType.MagazineSize, "Magazine", 30f, magButton, magLabel)
        };

        panel.gameObject.SetActive(false);

        Undo.RegisterCreatedObjectUndo(panel.gameObject, "Create Upgrade Panel");
        Undo.RegisterCreatedObjectUndo(managerObject, "Create Upgrade Panel");
        EditorSceneManager.MarkSceneDirty(managerObject.scene);
        Selection.activeGameObject = panel.gameObject;

        EditorUtility.DisplayDialog("建立槍械升級面板", "完成！請按 Ctrl + S 存檔，再按 Play 用 Tab 開啟面板。", "OK");
    }

    private static WeaponUpgradeManager.UpgradeOption CreateOption(
        WeaponUpgradeManager.UpgradeType type, string displayName, float percent, Button button, TextMeshProUGUI label)
    {
        return new WeaponUpgradeManager.UpgradeOption
        {
            type = type,
            displayName = displayName,
            percentPerLevel = percent,
            button = button,
            label = label
        };
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, string content, float fontSize, Color color, float y)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.sizeDelta = new Vector2(800f, 70f);
        rect.anchoredPosition = new Vector2(0f, y);

        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static Button CreateButton(string name, Transform parent, string content, float y, float width, out TextMeshProUGUI label)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.sizeDelta = new Vector2(width, 80f);
        rect.anchoredPosition = new Vector2(0f, y);

        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        image.type = Image.Type.Sliced;

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        // 選到的按鈕變成暗紅色，用手把時才看得出選到哪一個
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.28f, 0.28f, 0.28f, 1f);
        colors.highlightedColor = new Color(0.6f, 0.15f, 0.15f, 1f);
        colors.selectedColor = new Color(0.6f, 0.15f, 0.15f, 1f);
        colors.pressedColor = new Color(0.4f, 0.08f, 0.08f, 1f);
        colors.disabledColor = new Color(0.18f, 0.18f, 0.18f, 1f);
        button.colors = colors;

        label = CreateText("Text (TMP)", rect, content, 32f, Color.white, 0f);
        label.rectTransform.sizeDelta = new Vector2(width - 40f, 70f);
        return button;
    }

    // ==================== 補給區 ====================

    [MenuItem("Tools/建立補給區")]
    private static void BuildSupplyZone()
    {
        const string title = "建立補給區";

        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(title, "請先停止 Play 再執行。", "OK");
            return;
        }

        WeaponUpgradeManager manager = Object.FindAnyObjectByType<WeaponUpgradeManager>();
        if (manager == null || manager.panel == null)
        {
            EditorUtility.DisplayDialog(title, "請先執行 Tools > 建立槍械升級面板。", "OK");
            return;
        }

        // 1. 商店面板加上「買彈夾」按鈕（只加一次）
        if (manager.magazineButton == null)
        {
            Transform box = manager.panel.transform.Find("Box");
            if (box == null)
            {
                EditorUtility.DisplayDialog(title, "升級面板裡找不到 Box。", "OK");
                return;
            }

            // 把原本的按鈕往上挪，空出一格給彈夾按鈕
            MoveChild(box, "DamageBtn", 100f, title);
            MoveChild(box, "FireRateBtn", 10f, title);
            MoveChild(box, "MagazineBtn", -80f, title);
            MoveChild(box, "CloseBtn", -265f, title);

            Button magButton = CreateButton("SpareMagBtn", box, "Spare Mag", -170f, 800f, out TextMeshProUGUI magLabel);
            Undo.RegisterCreatedObjectUndo(magButton.gameObject, title);

            Undo.RecordObject(manager, title);
            manager.magazineButton = magButton;
            manager.magazineLabel = magLabel;
            EditorUtility.SetDirty(manager);
        }

        // 2. 放一個補給區：預設在基地旁邊，沒有基地就放在 Scene 視窗中央
        Vector3 position;
        BaseHealth baseHealth = Object.FindAnyObjectByType<BaseHealth>();
        if (baseHealth != null) position = baseHealth.transform.position + new Vector3(12f, 0f, 0f);
        else if (SceneView.lastActiveSceneView != null) position = SceneView.lastActiveSceneView.pivot;
        else position = Vector3.zero;

        // 貼齊地面
        if (Physics.Raycast(position + Vector3.up * 200f, Vector3.down, out RaycastHit hit, 500f, ~0, QueryTriggerInteraction.Ignore))
        {
            position = hit.point;
        }

        GameObject zoneObject = new GameObject("SupplyZone");
        zoneObject.transform.position = position;
        SupplyZone zone = zoneObject.AddComponent<SupplyZone>();

        // 小地圖上的圖示：比其他圖示低一點，才不會蓋住玩家和殭屍
        MinimapIcon icon = zoneObject.AddComponent<MinimapIcon>();
        icon.color = new Color(zone.zoneColor.r, zone.zoneColor.g, zone.zoneColor.b, 0.6f);
        icon.size = zone.radius * 2f;
        icon.iconHeight = 35f;

        Undo.RegisterCreatedObjectUndo(zoneObject, title);
        EditorSceneManager.MarkSceneDirty(zoneObject.scene);
        Selection.activeGameObject = zoneObject;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();

        EditorUtility.DisplayDialog(title,
            "完成！已選取新的補給區，可以拖到想要的位置（可以重複執行放好幾個）。\n" +
            "請按 Ctrl + S 存檔。", "OK");
    }

    private static void MoveChild(Transform parent, string childName, float y, string undoName)
    {
        RectTransform child = parent.Find(childName) as RectTransform;
        if (child == null) return;
        Undo.RecordObject(child, undoName);
        child.anchoredPosition = new Vector2(child.anchoredPosition.x, y);
    }

    // ==================== 換槍系統 ====================

    private const string GunFolder = "Assets/_Project/Models/Weapons/";
    private const string ControllerFolder = "Assets/_Project/Animators/";

    [MenuItem("Tools/建立換槍系統")]
    private static void BuildWeapons()
    {
        const string title = "建立換槍系統";

        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(title, "請先停止 Play 再執行。", "OK");
            return;
        }

        WeaponUpgradeManager manager = Object.FindAnyObjectByType<WeaponUpgradeManager>();
        if (manager == null || manager.panel == null)
        {
            EditorUtility.DisplayDialog(title, "請先執行 Tools > 建立槍械升級面板。", "OK");
            return;
        }

        if (manager.GetComponent<WeaponSwitcher>() != null)
        {
            EditorUtility.DisplayDialog(title, "換槍系統已經建立過了。", "OK");
            return;
        }

        ShootingController g36 = Object.FindAnyObjectByType<ShootingController>();
        Transform oldBox = manager.panel.transform.Find("Box");
        if (g36 == null || oldBox == null)
        {
            EditorUtility.DisplayDialog(title, "找不到玩家的槍，或升級面板裡的 Box，請先打開 s1 場景。", "OK");
            return;
        }

        // 先確認三把槍的模型都在，缺一個就不動場景
        string m4Path = GunFolder + "m4a1-with-hands-and-animations/source/M4 BY BillyTheKid.fbx";
        string m60Path = GunFolder + "m60-with-hands-and-animation/source/M60 By BillyTheKid.fbx";
        string m82Path = GunFolder + "m82-with-hands-and-animation/source/M82 By BillyTheKid.fbx";
        foreach (string path in new[] { m4Path, m60Path, m82Path })
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                EditorUtility.DisplayDialog(title, "找不到槍的模型：\n" + path, "OK");
                return;
            }
        }

        // 傷害、射速（每秒發數）、彈匣、換彈秒數、射程、是否全自動
        ShootingController m4 = CreateGun(g36, "M4A1", m4Path, "fire1", 14, 13f, 30, 1.5f, 250f, true);
        ShootingController m60 = CreateGun(g36, "M60", m60Path, "fire1", 18, 11f, 100, 4f, 250f, true);
        ShootingController m82 = CreateGun(g36, "M82", m82Path, "shoot", 120, 1.5f, 10, 2.5f, 500f, false);

        // 面板：原本的升級框移到左邊，右邊新增武器框
        RectTransform upgradeBox = (RectTransform)oldBox;
        Undo.RecordObject(upgradeBox, title);
        upgradeBox.anchoredPosition = new Vector2(-460f, 0f);

        RectTransform box = CreateRect("WeaponBox", manager.panel.transform);
        box.sizeDelta = new Vector2(900f, 640f);
        box.anchoredPosition = new Vector2(460f, 0f);
        box.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.12f, 0.12f, 1f);
        CreateText("Title", box, "WEAPONS  (LB / RB)", 52f, Color.white, 250f);

        WeaponSwitcher switcher = Undo.AddComponent<WeaponSwitcher>(manager.gameObject);
        switcher.weapons = new[]
        {
            CreateSlot("G36", g36, 0, true, box, 130f),
            CreateSlot("M4A1", m4, 500, false, box, 30f),
            CreateSlot("M60", m60, 1500, false, box, -70f),
            CreateSlot("M82 Sniper", m82, 2500, false, box, -170f)
        };
        Undo.RegisterCreatedObjectUndo(box.gameObject, title);

        // 升級改成百分比，對每把槍都有效
        Undo.RecordObject(manager, title);
        foreach (WeaponUpgradeManager.UpgradeOption option in manager.options)
        {
            switch (option.type)
            {
                case WeaponUpgradeManager.UpgradeType.Damage: option.percentPerLevel = 50f; break;
                case WeaponUpgradeManager.UpgradeType.FireRate: option.percentPerLevel = 20f; break;
                default: option.percentPerLevel = 30f; break;
            }
        }

        EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog(title, "完成！請按 Ctrl + S 存檔，再按 Play 用 Tab 開啟面板買槍。", "OK");
    }

    private static WeaponSwitcher.WeaponSlot CreateSlot(
        string displayName, ShootingController gun, int cost, bool owned, Transform box, float y)
    {
        Button button = CreateButton(displayName + " Btn", box, displayName, y, 800f, out TextMeshProUGUI label);
        return new WeaponSwitcher.WeaponSlot
        {
            displayName = displayName,
            gun = gun,
            cost = cost,
            ownedAtStart = owned,
            button = button,
            label = label
        };
    }

    // 以 G36 為範本建立一把新槍：同樣的位置、準心、音效與子彈 UI，只換模型、動畫和數值
    private static ShootingController CreateGun(
        ShootingController template, string gunName, string fbxPath, string fireClip,
        int damage, float fireRate, int ammo, float reloadTime, float range, bool isAuto)
    {
        Transform source = template.transform;
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model, source.parent);
        go.name = gunName;
        go.transform.localPosition = source.localPosition;
        go.transform.localRotation = source.localRotation;
        go.transform.localScale = source.localScale;

        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = template.gameObject.layer;
        }

        Animator animator = go.GetComponent<Animator>();
        if (animator == null) animator = go.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.runtimeAnimatorController = CreateGunController(gunName, fbxPath, fireClip, reloadTime, isAuto);

        AudioSource audio = go.AddComponent<AudioSource>();
        if (template.soundAudioSource != null) EditorUtility.CopySerialized(template.soundAudioSource, audio);

        ShootingController gun = go.AddComponent<ShootingController>();
        EditorUtility.CopySerialized(template, gun);
        gun.animator = animator;
        gun.soundAudioSource = audio;
        gun.damagePerShot = damage;
        gun.fireRate = fireRate;
        gun.maxAmmo = ammo;
        gun.reloadTime = reloadTime;
        gun.fireRange = range;
        gun.isAuto = isAuto;

        go.SetActive(false);
        Undo.RegisterCreatedObjectUndo(go, "Create Gun");
        return gun;
    }

    // 動畫：拿出 > 待機，待機 <-> 射擊，待機 > 換彈 > 待機
    private static AnimatorController CreateGunController(
        string gunName, string fbxPath, string fireClip, float reloadTime, bool isAuto)
    {
        AnimationClip draw = FindClip(fbxPath, "draw");
        AnimationClip idle = FindClip(fbxPath, "idle");
        AnimationClip fire = FindClip(fbxPath, fireClip);
        AnimationClip reload = FindClip(fbxPath, "reload");

        string path = ControllerFolder + "Weapon_" + gunName + ".controller";
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("shoot", AnimatorControllerParameterType.Bool);
        controller.AddParameter("reload", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState drawState = AddState(machine, "draw", draw);
        AnimatorState idleState = AddState(machine, "idle", idle);
        AnimatorState fireState = AddState(machine, "fire", fire);
        AnimatorState reloadState = AddState(machine, "reload", reload);
        machine.defaultState = drawState;

        // 讓換彈動畫長度剛好等於換彈時間
        if (reload != null && reloadTime > 0f) reloadState.speed = reload.length / reloadTime;

        AddTransition(drawState, idleState, true, 0.95f);
        AddTransition(reloadState, idleState, true, 0.95f);
        AddTransition(idleState, reloadState, false, 0f).AddCondition(AnimatorConditionMode.If, 0f, "reload");
        AddTransition(fireState, reloadState, false, 0f).AddCondition(AnimatorConditionMode.If, 0f, "reload");
        AddTransition(idleState, fireState, false, 0f).AddCondition(AnimatorConditionMode.If, 0f, "shoot");

        if (isAuto)
        {
            // 連發：放開扳機才停，按住時射擊動畫重複播放
            AddTransition(fireState, idleState, false, 0f).AddCondition(AnimatorConditionMode.IfNot, 0f, "shoot");
            AnimatorStateTransition loop = AddTransition(fireState, fireState, true, 1f);
            loop.duration = 0f;
            loop.AddCondition(AnimatorConditionMode.If, 0f, "shoot");
        }
        else
        {
            // 單發：把射擊動畫播完再回到待機
            AddTransition(fireState, idleState, true, 0.95f);
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AnimatorState AddState(AnimatorStateMachine machine, string name, AnimationClip clip)
    {
        AnimatorState state = machine.AddState(name);
        state.motion = clip;
        return state;
    }

    private static AnimatorStateTransition AddTransition(AnimatorState from, AnimatorState to, bool hasExitTime, float exitTime)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = hasExitTime;
        transition.exitTime = exitTime;
        transition.hasFixedDuration = true;
        transition.duration = 0.05f;
        return transition;
    }

    // FBX 裡的動畫名稱長得像「m82_skeleton|draw」，只比對 | 後面的部分
    private static AnimationClip FindClip(string fbxPath, string clipName)
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__") && c.name.Split('|').Last() == clipName);

        if (clip == null) Debug.LogWarning($"[WeaponBuilder] {fbxPath} 裡找不到動畫 {clipName}");
        return clip;
    }
}
