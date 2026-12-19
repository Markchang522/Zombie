using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// 選單 Tools > 加上結局：天亮與直升機撤離
/// 在目前開著的遊戲場景（s1）加入結局：打完所有關卡 → 天亮 → 直升機降落在基地停機坪 → 玩家上機 → 通關畫面。
/// 會自動找基地模型上的停機坪（HelipadMat），找不到就放在基地中間。
/// 可以重複執行（會換掉舊的）。只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class EvacuationEndingBuilder
{
    private const string Title = "加上結局：天亮與直升機撤離";
    private const string SpriteFolder = "Assets/_Project/Sprites/Ending/";
    private const string MatFolder = "Assets/_Project/Materials/Ending/";
    private const string RotorPath = "Assets/_Project/Audio/Story/Heli_Rotor.wav";

    [MenuItem("Tools/加上結局：天亮與直升機撤離")]
    private static void Build()
    {
        ZombieDirector director = Object.FindAnyObjectByType<ZombieDirector>();
        if (director == null)
        {
            EditorUtility.DisplayDialog(Title, "目前的場景找不到 ZombieDirector。\n請先打開遊戲場景 s1 再執行。", "OK");
            return;
        }
        VictoryScreen victory = Object.FindAnyObjectByType<VictoryScreen>(FindObjectsInactive.Include);
        if (victory == null)
        {
            EditorUtility.DisplayDialog(Title, "場景裡還沒有通關畫面。\n請先執行 Tools > 加上通關畫面，再執行這個。", "OK");
            return;
        }
        Texture2D smokeTex = LoadTexture("SmokePuff.png");
        if (smokeTex == null)
        {
            EditorUtility.DisplayDialog(Title, "找不到 " + SpriteFolder + "SmokePuff.png", "OK");
            return;
        }

        // 刪掉舊的（包含被關掉、看不到的）
        var names = new System.Collections.Generic.HashSet<string> { "EvacuationCanvas", "EvacuationEnding", "EpilogueCanvas", "EvacHelicopter", "EvacLandingPoint", "EvacEffects" };
        foreach (GameObject root in director.gameObject.scene.GetRootGameObjects())
            if (names.Contains(root.name)) Object.DestroyImmediate(root);

        // ---------- 大小與位置 ----------
        float playerH = 20f;
        PlayerController pc = Object.FindAnyObjectByType<PlayerController>();
        if (pc != null)
        {
            CharacterController cc = pc.GetComponent<CharacterController>();
            playerH = cc != null ? cc.height * pc.transform.lossyScale.y : 2f * pc.transform.lossyScale.y;
        }

        bool foundPad = FindHelipad(out Vector3 padCenter, out float padSize);
        if (!foundPad)
        {
            BaseHealth b = Object.FindAnyObjectByType<BaseHealth>();
            if (b != null)
            {
                Bounds bb = new Bounds(b.transform.position, Vector3.zero);
                foreach (Renderer r in b.GetComponentsInChildren<Renderer>()) bb.Encapsulate(r.bounds);
                padCenter = new Vector3(bb.center.x, bb.min.y, bb.center.z);
            }
            else padCenter = pc != null ? pc.transform.position : Vector3.zero;
            padSize = playerH * 6f;
        }
        float length = Mathf.Max(playerH * 4.5f, Mathf.Min(padSize * 1.05f, playerH * 7f));

        // ---------- 材質 ----------
        EnsureFolder(MatFolder);
        Material olive = Lit("Heli_Olive", new Color(0.24f, 0.28f, 0.17f), 0.35f, 0.2f);
        Material dark = Lit("Heli_Dark", new Color(0.06f, 0.06f, 0.06f), 0.3f, 0.4f);
        Material glass = Lit("Heli_Glass", new Color(0.08f, 0.12f, 0.16f), 0.9f, 0.1f);
        Material white = Lit("Heli_White", new Color(0.85f, 0.85f, 0.82f), 0.3f, 0f);
        Material red = Lit("Heli_Red", new Color(0.75f, 0.05f, 0.05f), 0.3f, 0f);
        Material lRed = Emissive("Heli_LightRed", new Color(1f, 0.1f, 0.05f));
        Material lGreen = Emissive("Heli_LightGreen", new Color(0.1f, 1f, 0.2f));
        Material lWhite = Emissive("Heli_LightWhite", Color.white);
        Material smokeMat = Particle("Ending_Smoke", smokeTex);
        Material dustMat = Particle("Ending_Dust", smokeTex);
        Material sky = DawnSky();

        // ---------- 直升機 ----------
        GameObject heliGo = new GameObject("EvacHelicopter");
        Transform h = heliGo.transform;
        h.position = padCenter;
        h.localScale = Vector3.one * length;

        Part("Cabin", PrimitiveType.Cube, h, new Vector3(0f, 0.12f, 0.03f), new Vector3(0.2f, 0.2f, 0.4f), Vector3.zero, olive);
        Part("Nose", PrimitiveType.Sphere, h, new Vector3(0f, 0.11f, 0.23f), new Vector3(0.2f, 0.18f, 0.2f), Vector3.zero, olive);
        Part("Belly", PrimitiveType.Cube, h, new Vector3(0f, 0.035f, 0.04f), new Vector3(0.17f, 0.05f, 0.36f), Vector3.zero, olive);
        Part("Engine", PrimitiveType.Cube, h, new Vector3(0f, 0.25f, -0.02f), new Vector3(0.14f, 0.08f, 0.24f), Vector3.zero, olive);
        Part("Exhaust", PrimitiveType.Cylinder, h, new Vector3(0f, 0.25f, -0.15f), new Vector3(0.07f, 0.03f, 0.07f), new Vector3(90f, 0f, 0f), dark);
        Part("Windshield", PrimitiveType.Cube, h, new Vector3(0f, 0.16f, 0.26f), new Vector3(0.17f, 0.08f, 0.07f), new Vector3(-30f, 0f, 0f), glass);
        foreach (float s in new[] { -1f, 1f })
        {
            Part("Window", PrimitiveType.Cube, h, new Vector3(0.101f * s, 0.16f, 0.15f), new Vector3(0.006f, 0.06f, 0.08f), Vector3.zero, glass);
            Part("Door", PrimitiveType.Cube, h, new Vector3(0.101f * s, 0.11f, 0.0f), new Vector3(0.006f, 0.12f, 0.13f), Vector3.zero, dark);
            Part("MedPlate", PrimitiveType.Cube, h, new Vector3(0.102f * s, 0.13f, -0.12f), new Vector3(0.004f, 0.085f, 0.085f), Vector3.zero, white);
            Part("CrossV", PrimitiveType.Cube, h, new Vector3(0.105f * s, 0.13f, -0.12f), new Vector3(0.004f, 0.065f, 0.02f), Vector3.zero, red);
            Part("CrossH", PrimitiveType.Cube, h, new Vector3(0.105f * s, 0.13f, -0.12f), new Vector3(0.004f, 0.02f, 0.065f), Vector3.zero, red);
            Part("Skid", PrimitiveType.Cylinder, h, new Vector3(0.115f * s, 0.012f, 0.03f), new Vector3(0.024f, 0.22f, 0.024f), new Vector3(90f, 0f, 0f), dark);
            Part("StrutF", PrimitiveType.Cube, h, new Vector3(0.105f * s, 0.035f, 0.13f), new Vector3(0.012f, 0.05f, 0.012f), new Vector3(0f, 0f, 20f * s), dark);
            Part("StrutB", PrimitiveType.Cube, h, new Vector3(0.105f * s, 0.035f, -0.08f), new Vector3(0.012f, 0.05f, 0.012f), new Vector3(0f, 0f, 20f * s), dark);
        }
        Part("TailBoom", PrimitiveType.Cube, h, new Vector3(0f, 0.18f, -0.38f), new Vector3(0.06f, 0.06f, 0.42f), new Vector3(-3f, 0f, 0f), olive);
        Part("TailFin", PrimitiveType.Cube, h, new Vector3(0f, 0.26f, -0.57f), new Vector3(0.02f, 0.17f, 0.07f), new Vector3(-15f, 0f, 0f), olive);
        Part("Stabilizer", PrimitiveType.Cube, h, new Vector3(0f, 0.2f, -0.52f), new Vector3(0.2f, 0.01f, 0.05f), Vector3.zero, olive);
        Part("Mast", PrimitiveType.Cylinder, h, new Vector3(0f, 0.31f, 0f), new Vector3(0.03f, 0.03f, 0.03f), Vector3.zero, dark);
        Part("Hub", PrimitiveType.Cylinder, h, new Vector3(0f, 0.345f, 0f), new Vector3(0.06f, 0.012f, 0.06f), Vector3.zero, dark);

        Transform main = new GameObject("MainRotor").transform;
        main.SetParent(h, false);
        main.localPosition = new Vector3(0f, 0.35f, 0f);
        for (int i = 0; i < 4; i++)
        {
            Transform arm = new GameObject("BladeArm").transform;
            arm.SetParent(main, false);
            arm.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
            Part("Blade", PrimitiveType.Cube, arm, new Vector3(0.28f, 0f, 0f), new Vector3(0.56f, 0.005f, 0.035f), new Vector3(4f, 0f, 0f), dark);
        }
        Transform tail = new GameObject("TailRotor").transform;
        tail.SetParent(h, false);
        tail.localPosition = new Vector3(0.025f, 0.28f, -0.58f);
        Part("TailBladeA", PrimitiveType.Cube, tail, Vector3.zero, new Vector3(0.006f, 0.14f, 0.016f), Vector3.zero, dark);
        Part("TailBladeB", PrimitiveType.Cube, tail, Vector3.zero, new Vector3(0.006f, 0.016f, 0.14f), Vector3.zero, dark);

        // 導航燈（紅左、綠右）、尾巴白色閃光燈、機頭探照燈
        Part("NavRed", PrimitiveType.Sphere, h, new Vector3(-0.1f, 0.21f, 0.18f), Vector3.one * 0.018f, Vector3.zero, lRed);
        Part("NavGreen", PrimitiveType.Sphere, h, new Vector3(0.1f, 0.21f, 0.18f), Vector3.one * 0.018f, Vector3.zero, lGreen);
        GameObject strobe = Part("Strobe", PrimitiveType.Sphere, h, new Vector3(0f, 0.35f, -0.6f), Vector3.one * 0.02f, Vector3.zero, lWhite);
        Light strobeLight = new GameObject("StrobeLight").AddComponent<Light>();
        strobeLight.transform.SetParent(strobe.transform, false);
        strobeLight.type = LightType.Point;
        strobeLight.range = length * 0.6f;
        strobeLight.intensity = 3f;
        Light search = new GameObject("SearchLight").AddComponent<Light>();
        search.transform.SetParent(h, false);
        search.transform.localPosition = new Vector3(0f, 0.03f, 0.25f);
        search.transform.localRotation = Quaternion.Euler(55f, 0f, 0f);
        search.type = LightType.Spot;
        search.range = length * 3f;
        search.spotAngle = 40f;
        search.intensity = 4f;
        search.color = new Color(1f, 0.95f, 0.85f);

        // 隱形牆：玩家不能穿過直升機，要走到側邊機艙門登機
        Blocker(h, "Blocker_Cabin", new Vector3(0f, 0.16f, 0.07f), new Vector3(0.22f, 0.32f, 0.5f));
        Blocker(h, "Blocker_Tail", new Vector3(0f, 0.2f, -0.42f), new Vector3(0.08f, 0.14f, 0.45f));

        AudioSource engine = heliGo.AddComponent<AudioSource>();
        engine.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(RotorPath);
        engine.loop = true;
        engine.playOnAwake = true;
        engine.spatialBlend = 1f;
        engine.rolloffMode = AudioRolloffMode.Linear;
        engine.minDistance = length * 1.5f;
        engine.maxDistance = length * 60f;
        engine.dopplerLevel = 0f;

        // ---------- 特效（不跟著直升機縮放） ----------
        GameObject fx = new GameObject("EvacEffects");
        ParticleSystem dust = Dust(fx.transform, length, dustMat);
        ParticleSystem smoke = SignalSmoke(fx.transform, length, smokeMat);
        smoke.transform.position = padCenter + Vector3.right * length * 0.75f;

        EvacHelicopter heli = heliGo.AddComponent<EvacHelicopter>();
        heli.mainRotor = main;
        heli.tailRotor = tail;
        heli.blinkLights = new[] { strobeLight };
        heli.blinkRenderers = new[] { strobe.GetComponent<Renderer>() };
        heli.engine = engine;
        heli.dust = dust;

        GameObject landing = new GameObject("EvacLandingPoint");
        landing.transform.position = padCenter;

        // ---------- 結局控制（提示面板在遊戲中自動產生，樣式跟教學一樣）----------
        GameObject endingGo = new GameObject("EvacuationEnding");
        EvacuationEnding ending = endingGo.AddComponent<EvacuationEnding>();
        ending.director = director;
        ending.victory = victory;
        ending.helicopter = heli;
        ending.landingPoint = landing.transform;
        ending.signalSmoke = smoke;
        ending.dawnSkybox = sky;
        ending.epilogue = BuildEpilogue();

        // 通關畫面改成等直升機起飛後才跳出
        Undo.RecordObject(victory, Title);
        victory.autoShowWhenCleared = false;
        EditorUtility.SetDirty(victory);

        heliGo.SetActive(false);
        smoke.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(endingGo.scene);
        Selection.activeGameObject = landing;

        EditorUtility.DisplayDialog(Title,
            "完成！\n\n" +
            (foundPad ? "直升機會降落在基地的停機坪上。" : "沒找到停機坪，先放在基地中間。") +
            "\n降落位置是場景裡的 EvacLandingPoint（已幫你選取），可以在 Scene 視窗拖到想要的地方。\n\n" +
            "記得按 Ctrl + S 存檔。\n\n" +
            "想直接測試：按 Play 後選 EvacuationEnding，\n在 Evacuation Ending 元件右上角「⋮」選「測試：直接開始結局」。", "OK");
    }

    // 在場景所有模型裡找名稱有 Helipad 的材質，回傳那一塊的中心和大小
    private static bool FindHelipad(out Vector3 center, out float size)
    {
        center = Vector3.zero;
        size = 0f;
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>())
        {
            Material[] mats = r.sharedMaterials;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            for (int i = 0; i < mats.Length && i < mf.sharedMesh.subMeshCount; i++)
            {
                if (mats[i] == null || mats[i].name.ToLower().IndexOf("helipad") < 0) continue;
                Bounds local = mf.sharedMesh.GetSubMesh(i).bounds;
                Bounds world = new Bounds(r.transform.TransformPoint(local.center), Vector3.zero);
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    world.Encapsulate(r.transform.TransformPoint(corner));
                }
                center = new Vector3(world.center.x, world.max.y, world.center.z);
                size = Mathf.Max(world.size.x, world.size.z);
                return true;
            }
        }
        return false;
    }

    private static ParticleSystem Dust(Transform parent, float length, Material mat)
    {
        GameObject go = new GameObject("RotorDust");
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(length * 0.8f, length * 1.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(length * 0.2f, length * 0.45f);
        main.startColor = new Color(0.72f, 0.62f, 0.5f, 0.35f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = length * 0.3f;
        shape.radiusThickness = 0f;
        shape.rotation = new Vector3(90f, 0f, 0f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeGradient();
        var vel = ps.limitVelocityOverLifetime;
        vel.enabled = true;
        vel.dampen = 0.15f;
        vel.limit = length * 0.3f;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        return ps;
    }

    private static ParticleSystem SignalSmoke(Transform parent, float length, Material mat)
    {
        GameObject go = new GameObject("GreenSignalSmoke");
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(length * 0.08f, length * 0.16f);
        main.startSize = new ParticleSystem.MinMaxCurve(length * 0.1f, length * 0.18f);
        main.startColor = new Color(0.35f, 1f, 0.4f, 0.6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        main.playOnAwake = true;
        var em = ps.emission;
        em.rateOverTime = 20f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 10f;
        shape.radius = length * 0.02f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 4f));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeGradient();
        var vol = ps.velocityOverLifetime;
        vol.enabled = true;
        vol.space = ParticleSystemSimulationSpace.World;
        vol.x = new ParticleSystem.MinMaxCurve(length * 0.03f, length * 0.06f);
        vol.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vol.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        return ps;
    }

    private static ParticleSystem.MinMaxGradient FadeGradient()
    {
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        return new ParticleSystem.MinMaxGradient(g);
    }

    // 結局劇情：跟開場劇情一樣的捲動文字，右下角 SKIP
    private static StoryIntro BuildEpilogue()
    {
        Sprite bg = LoadSprite("EpilogueBackground.png");
        Sprite text = LoadSprite("EpilogueText.png", 4096);
        Sprite skip = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Sprites/Title/SkipButton.png");
        if (bg == null || text == null || skip == null)
        {
            Debug.LogWarning("[Evac] 找不到結局劇情的圖片（EpilogueBackground、EpilogueText 或 Title/SkipButton），起飛後會直接跳通關畫面。");
            return null;
        }

        GameObject canvasGo = new GameObject("EpilogueCanvas", typeof(RectTransform));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 460; // 蓋在變暗的黑幕上面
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
        story.music = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Story/Epilogue_Music.wav");
        panel.gameObject.SetActive(false);
        return story;
    }

    private static void Blocker(Transform heli, string name, Vector3 center, Vector3 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(heli, false);
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }

    private static CanvasGroup PromptImage(string name, Transform parent, Sprite sp)
    {
        RectTransform r = NewRect(name, parent);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.sizeDelta = new Vector2(1300f, 1300f * sp.texture.height / sp.texture.width);
        r.anchoredPosition = new Vector2(0f, -140f);
        Image img = r.gameObject.AddComponent<Image>();
        img.sprite = sp;
        img.raycastTarget = false;
        CanvasGroup g = r.gameObject.AddComponent<CanvasGroup>();
        g.alpha = 0f;
        g.blocksRaycasts = false;
        return g;
    }

    private static GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(euler);
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.On;
        return go;
    }

    // ---------- 材質 ----------
    private static Shader LitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        return s != null ? s : Shader.Find("Standard");
    }

    private static Material GetOrCreate(string name, Shader shader)
    {
        string path = MatFolder + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else m.shader = shader;
        return m;
    }

    private static Material Lit(string name, Color c, float smooth, float metal)
    {
        Material m = GetOrCreate(name, LitShader());
        m.SetColor("_BaseColor", c);
        m.color = c;
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Emissive(string name, Color c)
    {
        Material m = Lit(name, c, 0.5f, 0f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * 4f);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Particle(string name, Texture2D tex)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (s == null) s = Shader.Find("Particles/Standard Unlit");
        Material m = GetOrCreate(name, s);
        m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material DawnSky()
    {
        Material m = GetOrCreate("DawnSky", Shader.Find("Skybox/Procedural"));
        m.SetFloat("_SunDisk", 2f);
        m.SetFloat("_SunSize", 0.06f);
        m.SetFloat("_SunSizeConvergence", 4f);
        m.SetFloat("_AtmosphereThickness", 1.35f);
        m.SetColor("_SkyTint", new Color(0.62f, 0.56f, 0.62f));
        m.SetColor("_GroundColor", new Color(0.42f, 0.35f, 0.3f));
        m.SetFloat("_Exposure", 1.25f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void EnsureFolder(string folder)
    {
        string path = folder.TrimEnd('/');
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent + "/");
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    private static Texture2D LoadTexture(string file)
    {
        string path = SpriteFolder + file;
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        if (importer.textureType != TextureImporterType.Default || !importer.alphaIsTransparency)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Sprite LoadSprite(string file, int maxSize = 2048)
    {
        string path = SpriteFolder + file;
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

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }
}
