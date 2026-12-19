using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 選單 Tools > 開始畫面：
///  - 建立開始畫面：自動從 s1 拍一張基地的照片當背景，產生 Title 場景（標題「殭屍安可」、遊戲開始按鈕），
///    並把它設成 Build Settings 的第一個場景。可以重複執行（會覆蓋 Title 場景）。
///  - 用 Scene 視窗的角度重拍背景：先在 s1 的 Scene 視窗轉到喜歡的角度，再點這個。
/// 只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class TitleScreenBuilder
{
    private const string Title = "建立開始畫面";
    private const string ScenePath = "Assets/_Project/Scenes/Title.unity";
    private const string GameScenePath = "Assets/_Project/Scenes/s1.unity";
    private const string SpriteFolder = "Assets/_Project/Sprites/Title/";
    private const string RoarPath = "Assets/_Project/Audio/Boss/Mapu_Roar.wav";

    private const string BackgroundFile = "TitleBackground.png";
    private const int ShotWidth = 1920;
    private const int ShotHeight = 1080;

    [MenuItem("Tools/開始畫面/建立開始畫面")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "請先停止 Play 再執行。", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // 1. 打開 s1，自動拍基地
        if (!OpenGameScene()) return;
        if (!CaptureBackground(AutoShotPose(), out string error))
        {
            EditorUtility.DisplayDialog(Title, "拍背景失敗：" + error, "OK");
            return;
        }

        // 2. 建立 Title 場景
        BuildTitleScene();
    }

    [MenuItem("Tools/開始畫面/用 Scene 視窗的角度重拍背景")]
    private static void RecaptureFromSceneView()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "請先停止 Play 再執行。", "OK");
            return;
        }
        if (SceneManager.GetActiveScene().path != GameScenePath)
        {
            EditorUtility.DisplayDialog(Title, "請先打開 s1 場景，在 Scene 視窗轉到想要的角度（遊戲畫面的樣子），再點這個選項。", "OK");
            return;
        }
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null)
        {
            EditorUtility.DisplayDialog(Title, "找不到 Scene 視窗，請先點一下 Scene 分頁。", "OK");
            return;
        }

        Transform t = view.camera.transform;
        if (!CaptureBackground(new Pose(t.position, t.rotation), out string error))
        {
            EditorUtility.DisplayDialog(Title, "拍背景失敗：" + error, "OK");
            return;
        }
        EditorUtility.DisplayDialog(Title, "背景已更新！打開 Title 場景就能看到新的背景（不用重建）。", "OK");
    }

    // ===== 拍基地 =====

    private static bool OpenGameScene()
    {
        if (SceneManager.GetActiveScene().path == GameScenePath) return true;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) == null)
        {
            EditorUtility.DisplayDialog(Title, "找不到遊戲場景 " + GameScenePath, "OK");
            return false;
        }
        EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        return true;
    }

    // 從玩家出生點那一側、基地外的高處，斜斜往下看基地；上半部留天空給標題
    private static Pose AutoShotPose()
    {
        BaseHealth baseHealth = Object.FindAnyObjectByType<BaseHealth>();
        PlayerHealth player = Object.FindAnyObjectByType<PlayerHealth>();

        Vector3 target = baseHealth != null ? baseHealth.transform.position : Vector3.zero;
        float size = 60f;
        if (baseHealth != null)
        {
            Renderer[] rs = baseHealth.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                target = b.center;
                size = Mathf.Max(size, b.extents.magnitude);
            }
        }

        float scale = player != null ? Mathf.Max(1f, player.transform.lossyScale.y) : 1f;
        size = Mathf.Max(size, 12f * scale);

        Vector3 dir = player != null ? player.transform.position - target : Vector3.back;
        dir.y = 0f;
        if (dir.sqrMagnitude < 1f) dir = Vector3.back;
        dir.Normalize();
        // 稍微斜一點，畫面比較有立體感
        dir = Quaternion.Euler(0f, 25f, 0f) * dir;

        Vector3 pos = target + dir * size * 2.6f + Vector3.up * size * 0.9f;
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null)
        {
            float ground = terrain.SampleHeight(pos) + terrain.transform.position.y;
            pos.y = Mathf.Max(pos.y, ground + size * 0.4f);
        }

        Vector3 lookAt = target + Vector3.up * size * 0.55f;
        return new Pose(pos, Quaternion.LookRotation(lookAt - pos));
    }

    private static bool CaptureBackground(Pose pose, out string error)
    {
        error = null;
        Camera template = Camera.main;

        GameObject go = new GameObject("TitleShotCamera");
        go.hideFlags = HideFlags.HideAndDontSave;
        RenderTexture rt = null;
        Texture2D tex = null;
        try
        {
            Camera cam = go.AddComponent<Camera>();
            if (template != null) cam.CopyFrom(template);
            cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
            cam.fieldOfView = 55f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.cullingMask = ~LayerMask.GetMask("UI");
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 5000f);
            cam.enabled = false;

            rt = new RenderTexture(ShotWidth, ShotHeight, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 8;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex = new Texture2D(ShotWidth, ShotHeight, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, ShotWidth, ShotHeight), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;

            Grade(tex);

            string path = SpriteFolder + BackgroundFile;
            System.IO.Directory.CreateDirectory(SpriteFolder);
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            LoadSprite(BackgroundFile); // 設成 Sprite
            return true;
        }
        catch (System.Exception e)
        {
            error = e.Message;
            return false;
        }
        finally
        {
            if (rt != null) Object.DestroyImmediate(rt);
            if (tex != null) Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }
    }

    // 調色：偏暗、偏血紅，四周暗角，上方與下方再壓暗讓標題和按鈕清楚
    private static void Grade(Texture2D tex)
    {
        Color32[] px = tex.GetPixels32();
        int w = tex.width, h = tex.height;
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / (h - 1);                 // 0 = 下, 1 = 上
            float top = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, v)) * 0.35f;
            float bottom = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0f, v)) * 0.55f;
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                Color c = px[i];
                float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                // 降低飽和、往紅褐色推
                c = Color.Lerp(c, new Color(lum, lum, lum), 0.35f);
                c = new Color(c.r * 1.08f + 0.03f, c.g * 0.82f, c.b * 0.72f);
                float dx = (x - w * 0.5f) / (w * 0.5f), dy = (y - h * 0.5f) / (h * 0.5f);
                float vignette = Mathf.Clamp01((dx * dx + dy * dy - 0.35f) * 0.55f);
                float dark = Mathf.Clamp01(1f - vignette - top - bottom) * 0.85f;
                px[i] = new Color(c.r * dark, c.g * dark, c.b * dark, 1f);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
    }

    // ===== Title 場景 =====

    private static void BuildTitleScene()
    {
        Sprite bg = LoadSprite("TitleBackground.png");
        Sprite logo = LoadSprite("TitleLogo.png");
        Sprite start = LoadSprite("StartButton.png");
        if (bg == null || logo == null || start == null)
        {
            EditorUtility.DisplayDialog(Title, "找不到開始畫面的圖片，請確認 " + SpriteFolder + " 裡有三張 PNG。", "OK");
            return;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 攝影機（只負責清成黑色，畫面全部由 UI 組成）
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.orthographic = true;
        camGo.AddComponent<AudioListener>();

        // EventSystem（專案用新版 Input System）
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();

        // Canvas
        GameObject canvasGo = new GameObject("TitleCanvas", typeof(RectTransform));
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        Transform root = canvasGo.transform;

        // 背景：鋪滿畫面且維持比例（多出來的裁掉）
        RectTransform bgRect = NewRect("Background", root);
        Image bgImage = bgRect.gameObject.AddComponent<Image>();
        bgImage.sprite = bg;
        bgImage.raycastTarget = false;
        AspectRatioFitter fitter = bgRect.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = (float)bg.texture.width / bg.texture.height;

        // 飄動的火星（程式會讓它們往上飄）
        RectTransform embers = NewRect("Embers", root);
        embers.anchorMin = Vector2.zero;
        embers.anchorMax = Vector2.one;
        embers.sizeDelta = Vector2.zero;

        // 標題
        RectTransform logoRect = NewRect("Logo", root);
        logoRect.anchorMin = logoRect.anchorMax = new Vector2(0.5f, 1f);
        logoRect.pivot = new Vector2(0.5f, 1f);
        float logoW = 1700f;   // 圖片左右對稱留白，「殭屍安可」會在正中間
        logoRect.sizeDelta = new Vector2(logoW, logoW * logo.texture.height / logo.texture.width);
        logoRect.anchoredPosition = new Vector2(0f, -140f);
        Image logoImage = logoRect.gameObject.AddComponent<Image>();
        logoImage.sprite = logo;
        logoImage.preserveAspect = true;
        logoImage.raycastTarget = false;

        // 遊戲開始按鈕
        RectTransform btnRect = NewRect("StartButton", root);
        float btnW = 640f;
        btnRect.sizeDelta = new Vector2(btnW, btnW * start.texture.height / start.texture.width);
        btnRect.anchoredPosition = new Vector2(0f, -250f);
        Image btnImage = btnRect.gameObject.AddComponent<Image>();
        btnImage.sprite = start;
        btnImage.preserveAspect = true;
        Button button = btnRect.gameObject.AddComponent<Button>();
        button.targetGraphic = btnImage;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        colors.disabledColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        button.colors = colors;

        // 版本文字（右上角）
        RectTransform ver = NewRect("Version", root);
        ver.anchorMin = ver.anchorMax = new Vector2(1f, 1f);
        ver.pivot = new Vector2(1f, 1f);
        ver.sizeDelta = new Vector2(400f, 60f);
        ver.anchoredPosition = new Vector2(-30f, -20f);
        TextMeshProUGUI verText = ver.gameObject.AddComponent<TextMeshProUGUI>();
        verText.text = "Version 1.0";
        verText.fontSize = 36f;
        verText.alignment = TextAlignmentOptions.TopRight;
        verText.color = Color.white;
        verText.outlineWidth = 0.25f;
        verText.outlineColor = Color.black;
        verText.raycastTarget = false;

        // 提示文字（下方）
        RectTransform hint = NewRect("Hint", root);
        hint.anchorMin = hint.anchorMax = new Vector2(0.5f, 0f);
        hint.pivot = new Vector2(0.5f, 0f);
        hint.sizeDelta = new Vector2(1200f, 50f);
        hint.anchoredPosition = new Vector2(0f, 30f);
        TextMeshProUGUI hintText = hint.gameObject.AddComponent<TextMeshProUGUI>();
        hintText.text = "Press  ENTER  /  A  to start";
        hintText.fontSize = 30f;
        hintText.alignment = TextAlignmentOptions.Center;
        hintText.color = new Color(1f, 0.85f, 0.7f, 0.85f);
        hintText.raycastTarget = false;

        // 淡出用的黑幕（放最上層）
        RectTransform fadeRect = NewRect("Fade", root);
        fadeRect.anchorMin = Vector2.zero;
        fadeRect.anchorMax = Vector2.one;
        fadeRect.sizeDelta = Vector2.zero;
        Image fade = fadeRect.gameObject.AddComponent<Image>();
        fade.color = new Color(0f, 0f, 0f, 0f);
        fade.raycastTarget = false;

        TitleScreen screen = canvasGo.AddComponent<TitleScreen>();
        screen.startButton = button;
        screen.logo = logoRect;
        screen.background = bgRect;
        screen.embersRoot = embers;
        screen.fade = fade;
        screen.gameSceneName = System.IO.Path.GetFileNameWithoutExtension(GameScenePath);
        screen.startSound = AssetDatabase.LoadAssetAtPath<AudioClip>(RoarPath);
        StoryIntroBuilder.AddTo(screen); // 開場劇情

        EditorSceneManager.SaveScene(scene, ScenePath);
        SetBuildOrder();

        EditorUtility.DisplayDialog(Title,
            "完成！已建立 Title 場景，並設成遊戲第一個畫面。\n\n" +
            "現在開著的就是開始畫面，按 Play 可以直接測試。\n" +
            "背景角度不喜歡：打開 s1，在 Scene 視窗轉到想要的角度，點 Tools > 開始畫面 > 用 Scene 視窗的角度重拍背景。\n" +
            "要回去改遊戲場景，請到 Assets > _Project > Scenes 雙擊 s1。", "OK");
    }

    // Title 放第一個，s1 第二個，其他原本的場景保持在後面
    private static void SetBuildOrder()
    {
        List<EditorBuildSettingsScene> list = EditorBuildSettings.scenes
            .Where(s => s.path != ScenePath && s.path != GameScenePath)
            .ToList();
        list.Insert(0, new EditorBuildSettingsScene(GameScenePath, true));
        list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    private static Sprite LoadSprite(string file)
    {
        string path = SpriteFolder + file;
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
