using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 選單 Tools > 加上失敗畫面：在目前開著的遊戲場景（s1）加入通關畫面。
/// 所有關卡（包含 Mapu）打完後自動出現。可以重複執行（會換掉舊的）。
/// 只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class DefeatScreenBuilder
{
    private const string Title = "加上失敗畫面";
    private const string Folder = "Assets/_Project/Sprites/Defeat/";
    private const string MusicPath = "Assets/_Project/Audio/Story/Defeat_Music.wav";
    private const string HitPath = "Assets/_Project/Audio/Story/Chapter_Sting.wav";

    [MenuItem("Tools/加上失敗畫面")]
    private static void Build()
    {
        ZombieDirector director = Object.FindAnyObjectByType<ZombieDirector>();
        if (director == null)
        {
            EditorUtility.DisplayDialog(Title, "目前的場景找不到 ZombieDirector。\n請先打開遊戲場景 s1 再執行。", "OK");
            return;
        }

        Sprite titleSp = Load("DefeatTitle.png"), epiSp = Load("DefeatEpilogue.png"), statsSp = Load("DefeatStats.png");
        Sprite replaySp = Load("RetryButton.png"), menuSp = Load("DefeatMenuButton.png");
        Sprite stampSp = Load("DefeatStamp.png");
        if (titleSp == null || epiSp == null || statsSp == null || replaySp == null || menuSp == null || stampSp == null)
        {
            EditorUtility.DisplayDialog(Title, "找不到失敗畫面的圖片，請確認 " + Folder + " 裡的 PNG 都在。", "OK");
            return;
        }

        foreach (GameObject oldGo in director.gameObject.scene.GetRootGameObjects())
            if (oldGo.name == "DefeatCanvas" || oldGo.name == "DefeatEpilogueCanvas") Object.DestroyImmediate(oldGo);

        GameObject canvasGo = new GameObject("DefeatCanvas", typeof(RectTransform));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110; // 蓋在所有 UI 上面
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        CanvasGroup group = canvasGo.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        Transform root = canvasGo.transform;

        // 變暗用的底（下方帶一點晨光的暖色）
        RectTransform dimRect = NewRect("Dim", root);
        Stretch(dimRect);
        Image dim = dimRect.gameObject.AddComponent<Image>();
        dim.color = new Color(0.07f, 0f, 0f, 0f);

        RectTransform content = NewRect("Content", root);
        Stretch(content);

        RectTransform title = Img("Title", content, titleSp, new Vector2(0f, 380f), 1400f).rectTransform;
        title.gameObject.AddComponent<CanvasGroup>();

        Image epi = Img("Epilogue", content, epiSp, new Vector2(0f, 140f), 1100f);
        CanvasGroup epiGroup = epi.gameObject.AddComponent<CanvasGroup>();

        Image stats = Img("Stats", content, statsSp, new Vector2(-200f, -130f), 820f);
        CanvasGroup statsGroup = stats.gameObject.AddComponent<CanvasGroup>();
        float sc = 820f / statsSp.texture.width;
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        TextMeshProUGUI[] values = new TextMeshProUGUI[4];
        for (int i = 0; i < 4; i++)
        {
            RectTransform r = NewRect("Value" + (i + 1), stats.transform);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(1f, 0.5f);
            r.sizeDelta = new Vector2(420f, 64f);
            r.anchoredPosition = new Vector2((statsSp.texture.width - 80f) * sc, -(88f + i * 78f) * sc);
            TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = 42f;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.MidlineRight;
            t.color = new Color(1f, 0.47f, 0.4f);
            t.raycastTarget = false;
            t.text = "";
            values[i] = t;
        }

        Image stamp = Img("DefeatStamp", content, stampSp, new Vector2(460f, -120f), 330f);

        RectTransform btnRoot = NewRect("Buttons", content);
        Stretch(btnRoot);
        CanvasGroup btnGroup = btnRoot.gameObject.AddComponent<CanvasGroup>();
        Button replay = MakeButton("RetryButton", btnRoot, replaySp, new Vector2(-260f, -435f));
        Button menu = MakeButton("MenuButton", btnRoot, menuSp, new Vector2(260f, -435f));

        DefeatScreen vs = canvasGo.AddComponent<DefeatScreen>();
        vs.director = director;
        vs.group = group;
        vs.dim = dim;
        vs.title = title;
        vs.epilogue = epiGroup;
        vs.statsPanel = statsGroup;
        vs.statValues = values;
        vs.stamp = stamp;
        vs.retryButton = replay;
        vs.menuButton = menu;
        vs.buttons = btnGroup;
        vs.afterStory = BuildDefeatEpilogue();
        vs.music = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
        vs.hit = AssetDatabase.LoadAssetAtPath<AudioClip>(HitPath);

        EditorSceneManager.MarkSceneDirty(canvasGo.scene);
        Selection.activeGameObject = canvasGo;
        EditorUtility.DisplayDialog(Title,
            "完成！基地被破壞後，會先播失敗後序（右下角可以 SKIP），再出現新的失敗畫面。\n\n" +
            "記得按 Ctrl + S 存檔。\n\n" +
            "想直接看效果：按 Play 後，在 Hierarchy 選 DefeatCanvas，\n" +
            "在 Inspector 的 Defeat Screen 元件右上角「⋮」選「測試：顯示失敗畫面」。", "OK");
    }

    // 失敗後序：跟開場劇情一樣的捲動文字，右下角 SKIP
    private static StoryIntro BuildDefeatEpilogue()
    {
        Sprite bg = Load("DefeatEpilogueBackground.png");
        Sprite text = Load("DefeatEpilogueText.png", 4096);
        Sprite skip = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Sprites/Title/SkipButton.png");
        if (bg == null || text == null || skip == null)
        {
            Debug.LogWarning("[Defeat] 找不到失敗後序的圖片，失敗時會直接顯示失敗畫面。");
            return null;
        }

        GameObject canvasGo = new GameObject("DefeatEpilogueCanvas", typeof(RectTransform));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120; // 蓋在失敗畫面上面
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        RectTransform panel = NewRect("Epilogue", canvasGo.transform);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        CanvasGroup group = panel.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Image block = panel.gameObject.AddComponent<Image>();
        block.color = Color.black;

        RectTransform bgRect = NewRect("Background", panel);
        bgRect.anchorMin = bgRect.anchorMax = new Vector2(0.5f, 0.5f);
        bgRect.sizeDelta = new Vector2(1920f, 1080f);
        Image bgImg = bgRect.gameObject.AddComponent<Image>();
        bgImg.sprite = bg;
        bgImg.raycastTarget = false;
        AspectRatioFitter fit = bgRect.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = 1920f / 1080f;

        RectTransform area = NewRect("ScrollArea", panel);
        area.anchorMin = new Vector2(0.5f, 0f);
        area.anchorMax = new Vector2(0.5f, 1f);
        area.offsetMin = new Vector2(-750f, 40f);
        area.offsetMax = new Vector2(750f, -150f);
        RectMask2D mask = area.gameObject.AddComponent<RectMask2D>();
        mask.softness = new Vector2Int(0, 160);

        RectTransform textRect = NewRect("Text", area);
        textRect.anchorMin = textRect.anchorMax = new Vector2(0.5f, 0f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.sizeDelta = new Vector2(1500f, 1500f * text.texture.height / text.texture.width);
        textRect.anchoredPosition = Vector2.zero;
        Image textImg = textRect.gameObject.AddComponent<Image>();
        textImg.sprite = text;
        textImg.raycastTarget = false;

        RectTransform skipRect = NewRect("SkipButton", panel);
        skipRect.anchorMin = skipRect.anchorMax = skipRect.pivot = new Vector2(1f, 0f);
        skipRect.sizeDelta = new Vector2(300f, 300f * skip.texture.height / skip.texture.width);
        skipRect.anchoredPosition = new Vector2(-50f, 45f);
        Image skipImg = skipRect.gameObject.AddComponent<Image>();
        skipImg.sprite = skip;
        Button skipBtn = skipRect.gameObject.AddComponent<Button>();
        skipBtn.targetGraphic = skipImg;
        Navigation nav = skipBtn.navigation;
        nav.mode = Navigation.Mode.None;
        skipBtn.navigation = nav;

        StoryIntro story = panel.gameObject.AddComponent<StoryIntro>();
        story.text = textRect;
        story.background = bgRect;
        story.skipButton = skipBtn;
        story.group = group;
        story.music = null; // 配樂用失敗畫面的音樂，一路播下去
        panel.gameObject.SetActive(false);
        return story;
    }

    private static Button MakeButton(string name, Transform parent, Sprite sp, Vector2 pos)
    {
        Image img = Img(name, parent, sp, pos, 440f);
        img.raycastTarget = true;
        Button b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        ColorBlock cb = b.colors;
        cb.highlightedColor = new Color(1f, 0.9f, 0.55f);
        cb.selectedColor = new Color(1f, 0.8f, 0.3f);
        cb.pressedColor = new Color(0.75f, 0.7f, 0.6f);
        b.colors = cb;
        return b;
    }

    private static Image Img(string name, Transform parent, Sprite sp, Vector2 pos, float width)
    {
        RectTransform r = NewRect(name, parent);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(width, width * sp.texture.height / sp.texture.width);
        r.anchoredPosition = pos;
        Image img = r.gameObject.AddComponent<Image>();
        img.sprite = sp;
        img.raycastTarget = false;
        return img;
    }

    private static Sprite Load(string file, int maxSize = 2048)
    {
        string path = Folder + file;
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || importer.maxTextureSize < maxSize ||
            importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = maxSize;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }
}
