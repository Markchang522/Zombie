using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 選單 Tools > 建立遠程殭屍：用 Zombies/character (4) 模型做出會開槍的殭屍 Prefab（zombie2），
/// 數值以 zombie1 為基礎，並自動加進場景裡 ZombieSpawnManager 的 Extra Zombie Types。
/// 只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class ZombieGunnerBuilder
{
    private const string Title = "建立遠程殭屍";

    private const string ModelPath = "Assets/ThirdParty/Zombies/character (4).fbx";
    private const string Zombie1PrefabPath = "Assets/_Project/Prefabs/Zombies/zombie1.prefab";
    private const string PrefabPath = "Assets/_Project/Prefabs/Zombies/zombie2.prefab";
    private const string ControllerPath = "Assets/_Project/Animators/zombie2.controller";
    private const string GunMaterialFolder = "Assets/_Project/Materials";
    private const string GunMaterialPath = GunMaterialFolder + "/zombie2_Gun.mat";
    private const string ShootSoundPath = "Assets/_Project/Audio/Guns/Gun_M4A1.wav";

    // 暫用動畫：之後做好遠程殭屍專用動畫，直接在 zombie2.controller 裡替換即可
    private const string IdleClipPath = "Assets/ThirdParty/Zombies/Scary Zombie Pack/zombie idle.fbx";
    private const string WalkClipPath = "Assets/ThirdParty/Zombies/Scary Zombie Pack/zombie walk.fbx";
    private const string RunClipPath = "Assets/ThirdParty/Zombies/Scary Zombie Pack/zombie run.fbx";
    private const string ShootClipPath = "Assets/ThirdParty/Zombies/Scary Zombie Pack/zombie attack.fbx";
    private const string DieClipPath = "Assets/ThirdParty/Zombies/Scary Zombie Pack/zombie death.fbx";

    private const string RightHandBone = "mixamorig:RightHand";

    [MenuItem("Tools/建立遠程殭屍")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "請先停止 Play 再執行。", "OK");
            return;
        }

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        GameObject zombie1 = AssetDatabase.LoadAssetAtPath<GameObject>(Zombie1PrefabPath);
        if (model == null || zombie1 == null)
        {
            EditorUtility.DisplayDialog(Title, $"找不到模型或 zombie1：\n{ModelPath}\n{Zombie1PrefabPath}", "OK");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null &&
            !EditorUtility.DisplayDialog(Title, "zombie2.prefab 已經存在，要重新產生並覆蓋嗎？", "覆蓋", "取消"))
        {
            return;
        }

        ZombieWaypointPatrol zombie1Patrol = zombie1.GetComponent<ZombieWaypointPatrol>();

        // ---------- 根物件與模型 ----------
        GameObject root = new GameObject("zombie2");
        root.tag = "zombie2";
        root.transform.localScale = zombie1.transform.localScale;

        GameObject modelObj = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        modelObj.name = "Model";
        modelObj.transform.localPosition = Vector3.zero;
        modelObj.transform.localRotation = Quaternion.identity;
        modelObj.transform.localScale = Vector3.one;

        Bounds body = GetRendererBounds(modelObj);
        float height = body.size.y; // 角色在世界中的身高

        // ---------- 槍（暫用方塊組成，掛在右手） ----------
        Transform muzzle = BuildGun(root, modelObj, height);

        // ---------- 動畫 ----------
        Animator animator = modelObj.GetComponent<Animator>();
        if (animator == null) animator = modelObj.AddComponent<Animator>();
        animator.runtimeAnimatorController = GetOrCreateController(zombie1Patrol, out bool controllerCreated);
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // ---------- 元件（數值先複製 zombie1） ----------
        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        CopyValues(zombie1.GetComponent<NavMeshAgent>(), agent);

        CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
        float scale = root.transform.localScale.y;
        capsule.direction = 1;
        capsule.height = height / scale;
        capsule.center = new Vector3(0f, (body.center.y - root.transform.position.y) / scale, 0f);
        capsule.radius = Mathf.Min(agent.radius, capsule.height * 0.25f);

        ZombieHealth health = root.AddComponent<ZombieHealth>();
        CopyValues(zombie1.GetComponent<ZombieHealth>(), health);
        health.maxHealth = 80;      // 比近戰殭屍脆一點
        health.moneyReward = 80;    // 比較危險，給比較多錢

        ZombieGunner gunner = root.AddComponent<ZombieGunner>();
        if (zombie1Patrol != null)
        {
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(zombie1Patrol), gunner);
        }
        gunner.chaseDistance = 90f;      // 看到玩家的距離
        gunner.attackDistance = 70f;     // 開槍距離（近戰殭屍是 20）
        gunner.chaseSpeed = 25f;         // 比近戰殭屍慢
        gunner.damage = 5;               // 每發子彈
        gunner.attackCooldown = 2.5f;
        gunner.attackDelay = 0.8f;
        gunner.baseAttackDistance = 40f; // 在基地外圍就開槍
        gunner.baseDamage = 5;
        gunner.muzzlePoint = muzzle;
        gunner.muzzleHeight = height * 0.75f;
        gunner.hitMask = ~LayerMask.GetMask("Minimap", "Projectile", "Ignore Raycast");

        AudioSource audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1f;
        audio.minDistance = 10f;
        audio.maxDistance = 300f;
        audio.rolloffMode = AudioRolloffMode.Linear;
        gunner.audioSource = audio;
        gunner.shootSound = AssetDatabase.LoadAssetAtPath<AudioClip>(ShootSoundPath);

        MinimapIcon zombie1Icon = zombie1.GetComponent<MinimapIcon>();
        if (zombie1Icon != null)
        {
            MinimapIcon icon = root.AddComponent<MinimapIcon>();
            CopyValues(zombie1Icon, icon);
            icon.color = new Color(1f, 0.55f, 0f, 1f); // 橘色，小地圖上跟一般殭屍區分
        }

        SetLayerRecursively(root, zombie1.layer);

        // ---------- 存成 Prefab ----------
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
        Object.DestroyImmediate(root);

        if (!success || prefab == null)
        {
            EditorUtility.DisplayDialog(Title, "Prefab 存檔失敗，請看 Console。", "OK");
            return;
        }

        string spawnMessage = AddToSpawnManager(prefab);

        EditorGUIUtility.PingObject(prefab);
        EditorUtility.DisplayDialog(Title,
            "完成！\n\n" +
            $"Prefab：{PrefabPath}\n" +
            $"動畫：{ControllerPath}{(controllerCreated ? "（新建，先用暫用動畫）" : "（已存在，沿用）")}\n" +
            spawnMessage + "\n\n" +
            "槍是方塊做的暫用模型，掛在右手下的 Gun，位置角度可以打開 Prefab 微調。",
            "OK");
    }

    // ---------------------------------------------------------------

    private static Transform BuildGun(GameObject root, GameObject modelObj, float height)
    {
        Transform hand = modelObj.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == RightHandBone);
        Material material = GetOrCreateGunMaterial();

        float u = height / 1.8f; // 以 1.8 公尺高的人為基準的「1 公尺」

        GameObject gun = new GameObject("Gun");
        gun.transform.SetParent(root.transform, false);
        gun.transform.rotation = root.transform.rotation; // 槍管朝角色正前方
        gun.transform.localScale = Vector3.one;
        gun.transform.position = hand != null ? hand.position : root.transform.position + Vector3.up * height * 0.55f;

        CreatePart("Body", gun.transform, new Vector3(0f, 0f, 0.1f), new Vector3(0.07f, 0.12f, 0.55f), u, material);
        CreatePart("Barrel", gun.transform, new Vector3(0f, 0.02f, 0.55f), new Vector3(0.035f, 0.035f, 0.35f), u, material);
        CreatePart("Magazine", gun.transform, new Vector3(0f, -0.12f, 0.15f), new Vector3(0.05f, 0.16f, 0.07f), u, material);
        CreatePart("Stock", gun.transform, new Vector3(0f, -0.02f, -0.27f), new Vector3(0.06f, 0.1f, 0.2f), u, material);

        GameObject muzzle = new GameObject("Muzzle");
        muzzle.transform.SetParent(gun.transform, false);
        muzzle.transform.position = gun.transform.position + gun.transform.forward * 0.74f * u + gun.transform.up * 0.02f * u;
        muzzle.transform.rotation = gun.transform.rotation;

        if (hand != null)
        {
            gun.transform.SetParent(hand, true); // 掛到右手，跟著動畫移動
        }
        else
        {
            Debug.LogWarning($"[{Title}] 找不到 {RightHandBone}，槍先放在殭屍身上，請手動移到右手。");
        }

        return muzzle.transform;
    }

    private static void CreatePart(string name, Transform parent, Vector3 position, Vector3 size, float u, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>()); // 槍不需要碰撞，免得擋到子彈

        // 先用世界尺寸設定，再掛到 Gun 底下（Gun 的父物件有縮放）
        part.transform.SetParent(parent, false);
        part.transform.position = parent.position + parent.rotation * (position * u);
        part.transform.rotation = parent.rotation;
        Vector3 parentScale = parent.lossyScale;
        part.transform.localScale = new Vector3(size.x * u / parentScale.x, size.y * u / parentScale.y, size.z * u / parentScale.z);

        Renderer r = part.GetComponent<Renderer>();
        if (material != null) r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
    }

    private static Material GetOrCreateGunMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(GunMaterialPath);
        if (material != null) return material;

        if (!AssetDatabase.IsValidFolder(GunMaterialFolder))
        {
            AssetDatabase.CreateFolder("Assets/_Project", "Materials");
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;

        material = new Material(shader);
        Color gunColor = new Color(0.12f, 0.12f, 0.13f, 1f);
        material.color = gunColor;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", gunColor);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.35f);
        AssetDatabase.CreateAsset(material, GunMaterialPath);
        return material;
    }

    private static AnimatorController GetOrCreateController(ZombieWaypointPatrol speeds, out bool created)
    {
        // 已經存在就沿用，避免蓋掉之後換好的動畫
        AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (existing != null)
        {
            created = false;
            return existing;
        }

        created = true;
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        // Locomotion：Speed 混合 待機 → 走路 → 跑步（門檻 = zombie2 的走路／追擊速度）
        float walkSpeed = speeds != null ? speeds.patrolSpeed : 15f;
        AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(LoadClip(IdleClipPath), 0f);
        tree.AddChild(LoadClip(WalkClipPath), walkSpeed);
        tree.AddChild(LoadClip(RunClipPath), 25f);

        AnimatorState shoot = sm.AddState("Shoot");
        shoot.motion = LoadClip(ShootClipPath);

        AnimatorState die = sm.AddState("Die");
        die.motion = LoadClip(DieClipPath);

        sm.defaultState = locomotion;

        AnimatorStateTransition toDie = sm.AddAnyStateTransition(die);
        toDie.AddCondition(AnimatorConditionMode.If, 0f, "Die");
        toDie.hasExitTime = false;
        toDie.duration = 0.15f;
        toDie.canTransitionToSelf = false;

        AnimatorStateTransition toShoot = locomotion.AddTransition(shoot);
        toShoot.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
        toShoot.hasExitTime = false;
        toShoot.duration = 0.1f;

        AnimatorStateTransition backToLocomotion = shoot.AddTransition(locomotion);
        backToLocomotion.hasExitTime = true;
        backToLocomotion.exitTime = 0.9f;
        backToLocomotion.duration = 0.2f;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static AnimationClip LoadClip(string path)
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null) Debug.LogWarning($"[{Title}] 找不到動畫：{path}");
        return clip;
    }

    private static string AddToSpawnManager(GameObject prefab)
    {
        ZombieSpawnManager spawner = Object.FindAnyObjectByType<ZombieSpawnManager>();
        if (spawner == null)
        {
            return "場景裡沒有 ZombieSpawnManager（請打開 s1 再執行一次，或手動加到 Extra Zombie Types）。";
        }

        List<ZombieSpawnManager.ExtraZombieType> types =
            (spawner.extraZombieTypes ?? new ZombieSpawnManager.ExtraZombieType[0]).ToList();
        if (types.Any(t => t != null && t.prefab == prefab))
        {
            return "ZombieSpawnManager 已經有 zombie2 了。";
        }

        Undo.RecordObject(spawner, Title);
        types.Add(new ZombieSpawnManager.ExtraZombieType { prefab = prefab, spawnChance = 0.25f });
        spawner.extraZombieTypes = types.ToArray();
        EditorUtility.SetDirty(spawner);
        EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
        return "已加進 ZombieSpawnManager（25% 機率生成），請按 Ctrl + S 存場景。";
    }

    private static Bounds GetRendererBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position + Vector3.up * 9f, new Vector3(5f, 18f, 5f));

        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    private static void CopyValues(Component from, Component to)
    {
        if (from == null || to == null) return;
        EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(from), to);
    }

    private static void SetLayerRecursively(GameObject go, int layer)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = layer;
        }
    }
}
