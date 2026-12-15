using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 選單 Tools > 建立自爆殭屍：用 Zombies/character (3) 模型做出會自爆的殭屍 Prefab（zombie3），
/// 數值以 zombie1 為基礎（移動快、血量低），並自動加進場景裡 ZombieSpawnManager 的 Extra Zombie Types。
/// 只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class ZombieExploderBuilder
{
    private const string Title = "建立自爆殭屍";

    private const string ModelPath = "Assets/ThirdParty/Zombies/character (3).fbx";
    private const string Zombie1PrefabPath = "Assets/_Project/Prefabs/Zombies/zombie1.prefab";
    private const string PrefabPath = "Assets/_Project/Prefabs/Zombies/zombie3.prefab";
    private const string ControllerPath = "Assets/_Project/Animators/zombie3.controller";
    private const string ExplosionSoundPath = "Assets/_Project/Audio/Guns/Gun_M82.wav"; // 暫用：之後換成爆炸音效

    // 暫用動畫：之後做好自爆殭屍專用動畫，直接在 zombie3.controller 裡替換即可
    private const string IdleClipPath = "Assets/ThirdParty/Zombies/Scary Zombie Pack/zombie idle.fbx";
    private const string WalkClipPath = "Assets/ThirdParty/Zombies/Scary Zombie Pack/zombie walk.fbx";
    private const string RunClipPath = "Assets/ThirdParty/Zombies/Scary Zombie Pack/zombie run.fbx";
    private const string FuseClipPath = "Assets/ThirdParty/Zombies/Scary Zombie Pack/zombie scream.fbx"; // 引爆前的嘶吼
    private const string DieClipPath = "Assets/ThirdParty/Zombies/Scary Zombie Pack/zombie death.fbx";

    // 數值
    private const float PatrolSpeed = 25f;  // zombie1 是 15
    private const float ChaseSpeed = 65f;   // zombie1 是 40
    private const int MaxHealth = 30;       // zombie1 是 100

    [MenuItem("Tools/建立自爆殭屍")]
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
            !EditorUtility.DisplayDialog(Title, "zombie3.prefab 已經存在，要重新產生並覆蓋嗎？", "覆蓋", "取消"))
        {
            return;
        }

        ZombieWaypointPatrol zombie1Patrol = zombie1.GetComponent<ZombieWaypointPatrol>();

        // ---------- 根物件與模型 ----------
        GameObject root = new GameObject("zombie3");
        root.tag = "zombie3";
        root.transform.localScale = zombie1.transform.localScale;

        GameObject modelObj = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        modelObj.name = "Model";
        modelObj.transform.localPosition = Vector3.zero;
        modelObj.transform.localRotation = Quaternion.identity;
        modelObj.transform.localScale = Vector3.one;

        Bounds body = GetRendererBounds(modelObj);
        float height = body.size.y; // 角色在世界中的身高
        float scale = root.transform.localScale.y;

        // ---------- 動畫 ----------
        Animator animator = modelObj.GetComponent<Animator>();
        if (animator == null) animator = modelObj.AddComponent<Animator>();
        animator.runtimeAnimatorController = GetOrCreateController(out bool controllerCreated);
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // ---------- 元件（數值先複製 zombie1） ----------
        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        CopyValues(zombie1.GetComponent<NavMeshAgent>(), agent);
        agent.speed = ChaseSpeed;
        agent.acceleration = 40f;   // 跑得快，加速度也要跟上，不然起步很慢
        agent.angularSpeed = 360f;  // 轉向快，比較難甩掉

        CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
        capsule.direction = 1;
        capsule.height = height / scale;
        capsule.center = new Vector3(0f, (body.center.y - root.transform.position.y) / scale, 0f);
        capsule.radius = Mathf.Min(agent.radius, capsule.height * 0.25f);

        ZombieHealth health = root.AddComponent<ZombieHealth>();
        CopyValues(zombie1.GetComponent<ZombieHealth>(), health);
        health.maxHealth = MaxHealth;
        health.moneyReward = 60;    // 在牠爆炸前打掉才拿得到錢

        ZombieExploder exploder = root.AddComponent<ZombieExploder>();
        if (zombie1Patrol != null)
        {
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(zombie1Patrol), exploder);
        }
        exploder.chaseDistance = 70f;       // 看到玩家的距離（zombie1 是 50）
        exploder.attackDistance = 10f;      // 衝到這麼近才點燃引信（zombie1 攻擊距離是 20）
        exploder.patrolSpeed = PatrolSpeed;
        exploder.chaseSpeed = ChaseSpeed;
        exploder.damage = 40;               // 爆炸中心對玩家的傷害
        exploder.baseDamage = 50;           // 爆炸對基地的傷害
        exploder.attackCooldown = 0f;
        exploder.attackDelay = 0f;
        exploder.fuseTime = 0.8f;
        exploder.explosionRadius = 25f;
        exploder.explosionHeight = height * 0.5f; // 身體中間
        exploder.zombieDamage = 60;
        exploder.explodeOnDeath = true;
        exploder.damageOtherZombies = true;
        exploder.glowRange = Mathf.Max(8f, height * 0.8f);
        exploder.explosionSound = AssetDatabase.LoadAssetAtPath<AudioClip>(ExplosionSoundPath);

        AudioSource audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1f;
        audio.minDistance = 10f;
        audio.maxDistance = 300f;
        audio.rolloffMode = AudioRolloffMode.Linear;
        exploder.audioSource = audio;

        MinimapIcon zombie1Icon = zombie1.GetComponent<MinimapIcon>();
        if (zombie1Icon != null)
        {
            MinimapIcon icon = root.AddComponent<MinimapIcon>();
            CopyValues(zombie1Icon, icon);
            icon.color = new Color(0.75f, 0.2f, 1f, 1f); // 紫色，小地圖上跟一般殭屍、遠程殭屍區分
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
            "爆炸音效暫用 Gun_M82，有爆炸音檔再換到 Zombie Exploder 的 Explosion Sound。",
            "OK");
    }

    // ---------------------------------------------------------------

    private static AnimatorController GetOrCreateController(out bool created)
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

        // Locomotion：Speed 混合 待機 → 走路 → 跑步（門檻 = zombie3 的走路／追擊速度）
        AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(LoadClip(IdleClipPath), 0f);
        tree.AddChild(LoadClip(WalkClipPath), PatrolSpeed);
        tree.AddChild(LoadClip(RunClipPath), ChaseSpeed);

        AnimatorState fuse = sm.AddState("Fuse");
        fuse.motion = LoadClip(FuseClipPath);

        AnimatorState die = sm.AddState("Die");
        die.motion = LoadClip(DieClipPath);

        sm.defaultState = locomotion;

        AnimatorStateTransition toDie = sm.AddAnyStateTransition(die);
        toDie.AddCondition(AnimatorConditionMode.If, 0f, "Die");
        toDie.hasExitTime = false;
        toDie.duration = 0.15f;
        toDie.canTransitionToSelf = false;

        AnimatorStateTransition toFuse = locomotion.AddTransition(fuse);
        toFuse.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
        toFuse.hasExitTime = false;
        toFuse.duration = 0.1f;

        AnimatorStateTransition backToLocomotion = fuse.AddTransition(locomotion);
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
            return "ZombieSpawnManager 已經有 zombie3 了。";
        }

        Undo.RecordObject(spawner, Title);
        types.Add(new ZombieSpawnManager.ExtraZombieType { prefab = prefab, spawnChance = 0.2f });
        spawner.extraZombieTypes = types.ToArray();
        EditorUtility.SetDirty(spawner);
        EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
        return "已加進 ZombieSpawnManager（20% 機率生成），請按 Ctrl + S 存場景。";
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
