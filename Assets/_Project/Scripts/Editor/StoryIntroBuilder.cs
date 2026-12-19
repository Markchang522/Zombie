using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 選單 Tools > 開始畫面 > 加上開場劇情：
/// 在 Title 場景加入開場劇情（按遊戲開始後播放，右下角 SKIP 可跳過）。
/// 不會動到原本的背景、標題和按鈕，可以重複執行（會換掉舊的劇情畫面）。
/// 只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class StoryIntroBuilder
{
    private const string Title = "加上開場劇情";
    private const string ScenePath = "Assets/_Project/Scenes/Title.unity";
    private const string SpriteFolder = "Assets/_Project/Sprites/Title/";
    private const string MusicPath = "Assets/_Project/Audio/Story/Story_Horror.wav";

    [MenuItem("Tools/開始畫面/加上開場劇情")]
    private static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                EditorUtility.DisplayDialog(Title, "找不到 Title 場景，請先執行 Tools > 開始畫面 > 建立開始畫面。", "OK");
                return;
            }
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        TitleScreen screen = Object.FindAnyObjectByType<TitleScreen>();
        if (screen == null)
        {
            EditorUtility.DisplayDialog(Title, "Title 場景裡找不到 TitleScreen，請先執行 Tools > 開始畫面 > 建立開始畫面。", "OK");
            return;
        }

        if (!AddTo(screen)) return;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EditorUtility.DisplayDialog(Title,
            "完成！按 Play，再按「遊戲開始」就會先播開場劇情。\n\n" +
            "右下角 SKIP（或 Esc、手把 B）可以跳過；按住 Enter／滑鼠左鍵／手把 A 會加速。\n" +
            "捲動速度可以在 TitleCanvas > StoryIntro 的 Scroll Speed 調整。", "OK");
    }

    /// <summary>在開始畫面的 Canvas 底下建立劇情畫面，並接到 TitleScreen。</summary>
    public static bool AddTo(TitleScreen screen)
    {
        Sprite bg = LoadSprite("StoryBackground.png");
        Sprite text = LoadSprite("StoryText.png");
        Sprite skip = LoadSprite("SkipButton.png");
        if (bg == null || text == null || skip == null)
        {
            EditorUtility.DisplayDialog(Title, "找不到劇情圖片，請確認 " + SpriteFolder + " 裡有 StoryBackground、StoryText、SkipButton 三張 PNG。", "OK");
            return false;
        }

        Transform root = screen.transform;
        Transform old = root.Find("StoryIntro");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        // 整個劇情畫面（全螢幕，蓋在開始畫面上面、黑幕下面）
        RectTransform panel = NewRect("StoryIntro", root);
        Stretch(panel);
        CanvasGroup group = panel.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        if (screen.fade != null) panel.SetSiblingIndex(screen.fade.transform.GetSiblingIndex());
        Image block = panel.gameObject.AddComponent<Image>(); // 黑底，也擋住後面開始畫面的點擊
        block.color = Color.black;

        // 背景
        RectTransform bgRect = NewRect("StoryBackground", panel);
        bgRect.anchorMin = bgRect.anchorMax = new Vector2(0.5f, 0.5f);
        bgRect.sizeDelta = new Vector2(1920f, 1080f);
        Image bgImg = bgRect.gameObject.AddComponent<Image>();
        bgImg.sprite = bg;
        bgImg.raycastTarget = false;
        AspectRatioFitter fit = bgRect.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = 1920f / 1080f;

        // 捲動區：上下邊緣柔和淡出
        RectTransform area = NewRect("ScrollArea", panel);
        area.anchorMin = new Vector2(0.5f, 0f);
        area.anchorMax = new Vector2(0.5f, 1f);
        area.sizeDelta = new Vector2(1500f, 0f);
        area.offsetMin = new Vector2(-750f, 40f);
        area.offsetMax = new Vector2(750f, -150f);
        RectMask2D mask = area.gameObject.AddComponent<RectMask2D>();
        mask.softness = new Vector2Int(0, 160);

        // 劇情文字（樞紐在頂端，錨在捲動區底部：一開始整段在畫面下面）
        RectTransform textRect = NewRect("StoryText", area);
        textRect.anchorMin = textRect.anchorMax = new Vector2(0.5f, 0f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.sizeDelta = new Vector2(1500f, 1500f * text.texture.height / text.texture.width);
        textRect.anchoredPosition = Vector2.zero;
        Image textImg = textRect.gameObject.AddComponent<Image>();
        textImg.sprite = text;
        textImg.raycastTarget = false;

        // 右下角 SKIP
        RectTransform skipRect = NewRect("SkipButton", panel);
        skipRect.anchorMin = skipRect.anchorMax = skipRect.pivot = new Vector2(1f, 0f);
        skipRect.sizeDelta = new Vector2(300f, 300f * skip.texture.height / skip.texture.width);
        skipRect.anchoredPosition = new Vector2(-50f, 45f);
        Image skipImg = skipRect.gameObject.AddComponent<Image>();
        skipImg.sprite = skip;
        Button skipBtn = skipRect.gameObject.AddComponent<Button>();
        skipBtn.targetGraphic = skipImg;
        ColorBlock cb = skipBtn.colors;
        cb.highlightedColor = new Color(1f, 0.92f, 0.75f);
        cb.pressedColor = new Color(0.75f, 0.7f, 0.6f);
        skipBtn.colors = cb;
        Navigation nav = skipBtn.navigation;
        nav.mode = Navigation.Mode.None;
        skipBtn.navigation = nav;

        StoryIntro story = panel.gameObject.AddComponent<StoryIntro>();
        story.text = textRect;
        story.background = bgRect;
        story.skipButton = skipBtn;
        story.group = group;
        story.music = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);

        screen.story = story;
        EditorUtility.SetDirty(screen);
        panel.gameObject.SetActive(false);
        return true;
    }

    private static Sprite LoadSprite(string file)
    {
        string path = SpriteFolder + file;
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;

        if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled ||
            importer.maxTextureSize < 4096 || importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 4096; // 劇情文字是一張很長的圖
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
