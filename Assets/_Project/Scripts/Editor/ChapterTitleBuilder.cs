using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 選單 Tools > 加上關卡標題：在目前開著的遊戲場景（s1）加入每關開始時的「CHAPTER I」標題。
/// 可以重複執行（會換掉舊的）。只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class ChapterTitleBuilder
{
    private const string Title = "加上關卡標題";
    private const string Folder = "Assets/_Project/Sprites/Chapter/";
    private const string StingPath = "Assets/_Project/Audio/Story/Chapter_Sting.wav";

    [MenuItem("Tools/加上關卡標題")]
    private static void Build()
    {
        ZombieDirector director = Object.FindAnyObjectByType<ZombieDirector>();
        if (director == null)
        {
            EditorUtility.DisplayDialog(Title, "目前的場景找不到 ZombieDirector。\n請先打開遊戲場景 s1 再執行。", "OK");
            return;
        }

        Sprite[] sprites = new Sprite[4];
        for (int i = 0; i < sprites.Length; i++)
        {
            sprites[i] = LoadSprite($"Chapter_{i + 1}.png");
            if (sprites[i] == null)
            {
                EditorUtility.DisplayDialog(Title, $"找不到 {Folder}Chapter_{i + 1}.png", "OK");
                return;
            }
        }

        GameObject old = GameObject.Find("ChapterTitleCanvas");
        if (old != null) Object.DestroyImmediate(old);

        // 獨立的 Canvas，蓋在 HUD 上面，不會擋到滑鼠
        GameObject canvasGo = new GameObject("ChapterTitleCanvas", typeof(RectTransform));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        CanvasGroup group = canvasGo.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        // 中間淡淡的暗帶，讓字在亮的畫面也看得清楚
        RectTransform shade = NewRect("Shade", canvasGo.transform);
        shade.anchorMin = new Vector2(0f, 0.5f);
        shade.anchorMax = new Vector2(1f, 0.5f);
        shade.sizeDelta = new Vector2(0f, 420f);
        shade.anchoredPosition = new Vector2(0f, 20f);
        Image shadeImg = shade.gameObject.AddComponent<Image>();
        shadeImg.color = new Color(0f, 0f, 0f, 0.35f);
        shadeImg.raycastTarget = false;

        RectTransform top = Bar("TopBar", canvasGo.transform, 1f);
        RectTransform bottom = Bar("BottomBar", canvasGo.transform, 0f);

        RectTransform titleRect = NewRect("Title", canvasGo.transform);
        titleRect.anchorMin = titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.sizeDelta = new Vector2(1700f, 1700f * sprites[0].texture.height / sprites[0].texture.width);
        titleRect.anchoredPosition = new Vector2(0f, 30f);
        Image titleImg = titleRect.gameObject.AddComponent<Image>();
        titleImg.sprite = sprites[0];
        titleImg.raycastTarget = false;

        ChapterTitle ct = canvasGo.AddComponent<ChapterTitle>();
        ct.director = director;
        ct.chapterSprites = sprites;
        ct.group = group;
        ct.title = titleImg;
        ct.topBar = top;
        ct.bottomBar = bottom;
        ct.sting = AssetDatabase.LoadAssetAtPath<AudioClip>(StingPath);

        EditorSceneManager.MarkSceneDirty(canvasGo.scene);
        Selection.activeGameObject = canvasGo;
        EditorUtility.DisplayDialog(Title,
            "完成！每一關開始時會跳出 CHAPTER I ~ IV 的標題。\n\n記得按 Ctrl + S 存檔。\n" +
            "標題停留時間可以在 ChapterTitleCanvas 的 Hold 調整。", "OK");
    }

    private static RectTransform Bar(string name, Transform parent, float y)
    {
        RectTransform r = NewRect(name, parent);
        r.anchorMin = new Vector2(0f, y);
        r.anchorMax = new Vector2(1f, y);
        r.pivot = new Vector2(0.5f, y);
        r.sizeDelta = new Vector2(0f, 0f);
        Image img = r.gameObject.AddComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false;
        return r;
    }

    private static Sprite LoadSprite(string file)
    {
        string path = Folder + file;
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled ||
            importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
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
