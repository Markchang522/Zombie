using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 選單 Tools > Mapu Boss：
///  - 建立 Mapu：用現有素材組出最終 Boss（放大的殭屍 + 護肩 + 狼牙棒），設定好動畫並存成 Prefab，
///    再加到 ZombieDirector 的最後一關。可以重複執行（會覆蓋舊的 Prefab）。
///  - 生成 Mapu（Play 中測試）：直接在第一條路線生出一隻。
/// 只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class MapuBossBuilder
{
    private const string Title = "Mapu Boss";
    private const string Folder = "Assets/_Project/Models/Boss";
    private const string PrefabPath = "Assets/_Project/Prefabs/Zombies/Mapu.prefab";
    private const string ControllerPath = "Assets/_Project/Animators/Mapu.controller";
    private const string RoarPath = "Assets/_Project/Audio/Boss/Mapu_Roar.wav";
    private const string SteelPath = "Assets/_Project/Models/Turrets/Materials/DarkSteel.mat";
    private const string SpikePath = "Assets/_Project/Models/Turrets/Materials/GunMetal.mat";

    // 來源素材 → 複製到 Boss 資料夾後改成 Humanoid，才不會影響其他殭屍
    private static readonly string ModelSource = "Assets/ThirdParty/Zombies/character (4).fbx";
    private static readonly Dictionary<string, string> AnimSources = new Dictionary<string, string>
    {
        { "Idle", "Assets/ThirdParty/Creature Pack/mutant breathing idle.fbx" },
        { "Walk", "Assets/ThirdParty/Creature Pack/mutant walking.fbx" },
        { "Run", "Assets/ThirdParty/Creature Pack/mutant run.fbx" },
        { "Attack", "Assets/ThirdParty/Creature Pack/mutant jump attack.fbx" },
        { "Die", "Assets/ThirdParty/Creature Pack/mutant dying.fbx" },
        { "Roar", "Assets/ThirdParty/Creature Pack/mutant roaring.fbx" },
    };

    private const float BossHeight = 4.5f;   // 公尺，一般殭屍約 1.8
    private const int BossHealth = 5000;
    // 跳躍攻擊落地（打中）的時間點，佔攻擊動畫長度的比例；實際秒數建好後可在 Mapu Boss 的 Attack Hit Delay 微調
    private const float AttackHitFraction = 0.55f;

    [MenuItem("Tools/Mapu Boss/建立 Mapu")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "請先停止 Play 再執行。", "OK");
            return;
        }

        try
        {
            EditorUtility.DisplayProgressBar(Title, "複製並設定模型與動畫…", 0.1f);

            string modelPath = CopyAsHumanoid(ModelSource, "Mapu_Model.fbx", null);
            if (modelPath == null) return;

            Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
            foreach (var pair in AnimSources)
            {
                bool loop = pair.Key == "Idle" || pair.Key == "Walk" || pair.Key == "Run";
                string path = CopyAsHumanoid(pair.Value, "Mapu_" + pair.Key + ".fbx", loop);
                if (path == null) return;
                AnimationClip clip = LoadClip(path);
                if (clip == null)
                {
                    Fail("找不到動畫：" + pair.Value);
                    return;
                }
                clips[pair.Key] = clip;
            }

            EditorUtility.DisplayProgressBar(Title, "建立動畫控制器…", 0.5f);
            AnimatorController controller = CreateController(clips);

            EditorUtility.DisplayProgressBar(Title, "組裝 Mapu…", 0.7f);
            GameObject prefab = BuildPrefab(modelPath, controller, clips["Roar"].length, clips["Attack"].length);
            if (prefab == null) return;

            EditorUtility.DisplayProgressBar(Title, "加到最後一關…", 0.9f);
            string levelMessage = AddToDirector(prefab);

            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);

            EditorUtility.DisplayDialog(Title,
                "完成！Mapu 已存成 Prefab：\n" + PrefabPath + "\n\n" + levelMessage +
                "\n\n請按 Ctrl + S 存檔。想馬上測試：按 Play 後點 Tools > Mapu Boss > 生成 Mapu（Play 中測試）。", "OK");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    [MenuItem("Tools/Mapu Boss/生成 Mapu（Play 中測試）")]
    private static void SpawnForTest()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "請先按 Play，再點這個選項。", "OK");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (prefab == null || player == null)
        {
            EditorUtility.DisplayDialog(Title, "找不到 Mapu Prefab 或玩家，請先執行「建立 Mapu」。", "OK");
            return;
        }

        // 生在玩家前方約 12 公尺的 NavMesh 上
        Vector3 forward = player.transform.forward;
        forward.y = 0f;
        Vector3 wanted = player.transform.position + forward.normalized * 12f;
        if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 15f, NavMesh.AllAreas))
        {
            EditorUtility.DisplayDialog(Title, "玩家前方找不到可以走的地面（NavMesh），換個位置再試。", "OK");
            return;
        }

        Vector3 look = player.transform.position - hit.position;
        look.y = 0f;
        GameObject mapu = Object.Instantiate(prefab, hit.position, Quaternion.LookRotation(look));
        mapu.name = "Mapu";

        // 接上離它最近的殭屍路線，追丟玩家後會沿路線去打基地
        ZombieSpawnManager spawner = Object.FindAnyObjectByType<ZombieSpawnManager>();
        ZombieWaypointPatrol patrol = mapu.GetComponent<ZombieWaypointPatrol>();
        Transform[] path = NearestPath(spawner, hit.position);
        if (patrol != null && path != null) patrol.SetPath(path);

        Selection.activeGameObject = mapu;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        Debug.Log($"[Mapu] 已生成在 {hit.position}，距離玩家 {Vector3.Distance(hit.position, player.transform.position):0.0} 公尺");
    }

    private static Transform[] NearestPath(ZombieSpawnManager spawner, Vector3 position)
    {
        if (spawner == null || spawner.spawnRoutes == null) return null;

        Transform[] best = null;
        int bestIndex = 0;
        float bestDist = float.MaxValue;
        foreach (var route in spawner.spawnRoutes)
        {
            if (route == null || route.waypoints == null) continue;
            for (int i = 0; i < route.waypoints.Length; i++)
            {
                if (route.waypoints[i] == null) continue;
                float d = (route.waypoints[i].position - position).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = route.waypoints; bestIndex = i; }
            }
        }
        if (best == null) return null;

        Transform[] rest = new Transform[best.Length - bestIndex];
        System.Array.Copy(best, bestIndex, rest, 0, rest.Length);
        return rest;
    }

    // ===== 素材 =====

    private static string CopyAsHumanoid(string source, string fileName, bool? loop)
    {
        if (AssetDatabase.LoadMainAssetAtPath(source) == null)
        {
            Fail("找不到素材：" + source);
            return null;
        }

        EnsureFolder(Folder);
        string path = Folder + "/" + fileName;

        // 已經有複本、但內容跟來源不一樣（換了動畫）→ 刪掉重新複製，否則會一直用舊動畫
        if (AssetDatabase.LoadMainAssetAtPath(path) != null && !SameFileContent(source, path))
        {
            AssetDatabase.DeleteAsset(path);
        }

        if (AssetDatabase.LoadMainAssetAtPath(path) == null && !AssetDatabase.CopyAsset(source, path))
        {
            Fail("無法複製：" + source);
            return null;
        }

        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(path);
        if (importer.animationType != ModelImporterAnimationType.Human ||
            importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
        }

        if (loop.HasValue)
        {
            // 動畫原地播放：前後左右的位移與轉向「不」烘進姿勢，交給 Root Motion，
            // 而 Animator 關閉了 Root Motion，所以會被丟掉，模型就不會跑離 NavMeshAgent。
            // 高度烘進姿勢，倒地動畫才會真的倒下去。
            ModelImporterClipAnimation[] settings = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation c in settings)
            {
                c.loopTime = loop.Value;
                c.loopPose = loop.Value;
                c.lockRootRotation = false;
                c.lockRootPositionXZ = false;
                c.lockRootHeightY = true;
                c.keepOriginalPositionY = true;
            }
            importer.clipAnimations = settings;
            importer.SaveAndReimport();
        }

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isHuman)
        {
            Fail("無法把 " + fileName + " 設成 Humanoid，請到 Console 看錯誤。");
            return null;
        }
        return path;
    }

    private static bool SameFileContent(string a, string b)
    {
        try
        {
            FileInfo fa = new FileInfo(a), fb = new FileInfo(b);
            if (!fa.Exists || !fb.Exists || fa.Length != fb.Length) return false;
            byte[] da = File.ReadAllBytes(a), db = File.ReadAllBytes(b);
            for (int i = 0; i < da.Length; i++)
                if (da[i] != db[i]) return false;
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static AnimationClip LoadClip(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    // 參數沿用一般殭屍：Speed、Attack、Die，再加上 Roar
    private static AnimatorController CreateController(Dictionary<string, AnimationClip> clips)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Roar", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idle = AddState(sm, "Idle", clips["Idle"], new Vector3(300, 0));
        AnimatorState walk = AddState(sm, "Walk", clips["Walk"], new Vector3(550, 0));
        AnimatorState run = AddState(sm, "Run", clips["Run"], new Vector3(800, 0));
        AnimatorState attack = AddState(sm, "Attack", clips["Attack"], new Vector3(300, 150));
        AnimatorState roar = AddState(sm, "Roar", clips["Roar"], new Vector3(550, 150));
        AnimatorState die = AddState(sm, "Die", clips["Die"], new Vector3(800, 150));
        sm.defaultState = idle;

        // 體型大，步伐放慢一點比較有重量感
        walk.speed = 0.9f;
        run.speed = 0.85f;

        Link(idle, walk, AnimatorConditionMode.Greater, 0.15f, "Speed");
        Link(walk, idle, AnimatorConditionMode.Less, 0.1f, "Speed");
        Link(walk, run, AnimatorConditionMode.Greater, 2.2f, "Speed");
        Link(run, walk, AnimatorConditionMode.Less, 1.8f, "Speed");

        AnyTo(sm, attack, "Attack", 0.1f);
        AnyTo(sm, roar, "Roar", 0.15f);
        AnyTo(sm, die, "Die", 0.1f);

        Back(attack, idle, 0.9f);
        Back(roar, idle, 0.95f);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 pos)
    {
        AnimatorState s = sm.AddState(name, pos);
        s.motion = clip;
        return s;
    }

    private static void Link(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float value, string param)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = 0.2f;
        t.AddCondition(mode, value, param);
    }

    private static void AnyTo(AnimatorStateMachine sm, AnimatorState to, string trigger, float duration)
    {
        AnimatorStateTransition t = sm.AddAnyStateTransition(to);
        t.hasExitTime = false;
        t.duration = duration;
        t.canTransitionToSelf = false;
        t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
    }

    private static void Back(AnimatorState from, AnimatorState to, float exitTime)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = true;
        t.exitTime = exitTime;
        t.duration = 0.2f;
    }

    // ===== 組裝 =====

    private static GameObject BuildPrefab(string modelPath, AnimatorController controller, float roarLength, float attackLength)
    {
        GameObject root = new GameObject("Mapu");

        try
        {
            // 模型
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            model.name = "Model";

            Bounds b = GetBounds(model);
            if (b.size.y <= 0.001f)
            {
                Fail("模型大小算不出來。");
                return null;
            }
            float scale = BossHeight / b.size.y;
            model.transform.localScale = Vector3.one * scale;
            b = GetBounds(model);
            model.transform.localPosition = new Vector3(0f, -b.min.y, 0f); // 腳踩在地上

            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().First();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            TintSkin(model);
            AddArmor(model.transform);

            // 移動與碰撞（ZombieHealth 需要先有這兩個）
            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.9f;
            agent.height = BossHeight;
            agent.speed = 2f;
            agent.angularSpeed = 200f;
            agent.acceleration = 10f;
            agent.stoppingDistance = 0.5f;
            agent.avoidancePriority = 10; // 小殭屍要讓路給 Boss

            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.height = BossHeight;
            col.radius = 0.9f;
            col.center = new Vector3(0f, BossHeight * 0.5f, 0f);

            AudioSource audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0.7f;
            audio.minDistance = 8f;
            audio.maxDistance = 120f;
            audio.volume = 1f;

            ZombieHealth health = root.AddComponent<ZombieHealth>();
            health.maxHealth = BossHealth;
            health.currentHealth = BossHealth;
            health.moneyReward = 3000;
            health.animator = animator;
            health.destroyDelay = 10f;
            health.defaultBloodCount = 30;

            ZombieWaypointPatrol patrol = root.AddComponent<ZombieWaypointPatrol>();
            patrol.animator = animator;
            patrol.chaseDistance = 25f;
            patrol.attackDistance = 4.5f;   // 手長，打得到比較遠
            patrol.baseAttackDistance = 5f;
            patrol.baseStuckAttackDistance = 10f;
            patrol.baseDamage = 60;
            patrol.damage = 35;
            patrol.patrolSpeed = 2f;
            patrol.chaseSpeed = 4.5f;       // 狂暴後 x1.4 ≈ 6.3，比玩家走路（5）快
            patrol.attackCooldown = 2.5f;
            patrol.attackDelay = 1.6f;
            patrol.waypointRandomRadius = 0.5f;
            patrol.randomizeAvoidancePriority = false;

            MapuBoss boss = root.AddComponent<MapuBoss>();
            boss.roarClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RoarPath);
            // 怒吼停頓時間跟著怒吼動畫的長度走，動畫播完才繼續移動（不會邊吼邊滑行）
            if (roarLength > 0.5f) boss.roarDuration = roarLength;
            // 攻擊：動畫播到落地那一刻才扣血；下一次攻擊要等這次動畫播完
            if (attackLength > 0.2f)
            {
                boss.attackHitDelay = attackLength * AttackHitFraction;
                boss.attackDuration = Mathf.Max(attackLength, 1.6f);
            }

            EnsureFolder(Path.GetDirectoryName(PrefabPath).Replace('\\', '/'));
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static Bounds GetBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds();
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    // 皮膚改成灰綠色、比較暗，跟一般殭屍做出區別（另存材質，不影響其他殭屍）
    private static void TintSkin(GameObject model)
    {
        string matFolder = Folder + "/Materials";
        EnsureFolder(matFolder);

        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;

                string path = matFolder + "/Mapu_" + Safe(mats[i].name) + ".mat";
                Material copy = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (copy == null)
                {
                    copy = new Material(mats[i]);
                    AssetDatabase.CreateAsset(copy, path);
                }

                Color tint = new Color(0.55f, 0.66f, 0.5f, 1f);
                if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", tint);
                if (copy.HasProperty("_Color")) copy.SetColor("_Color", tint);
                EditorUtility.SetDirty(copy);
                mats[i] = copy;
            }
            r.sharedMaterials = mats;
        }
    }

    // ===== 護肩與狼牙棒（用簡單幾何組成，跟著骨頭動）=====

    private static void AddArmor(Transform model)
    {
        Material steel = LoadOrMakeMaterial(SteelPath, new Color(0.22f, 0.22f, 0.24f));
        Material spike = LoadOrMakeMaterial(SpikePath, new Color(0.45f, 0.42f, 0.4f));
        float h = BossHeight;
        Vector3 forward = model.root.forward;

        // 護肩
        foreach (string side in new[] { "Left", "Right" })
        {
            Transform arm = FindBone(model, "mixamorig:" + side + "Arm");
            if (arm == null) continue;

            Vector3 outward = (arm.position - model.position);
            outward.y = 0f;
            outward = outward.normalized;

            GameObject pad = Primitive(PrimitiveType.Sphere, "ShoulderPad_" + side, steel);
            pad.transform.position = arm.position + Vector3.up * h * 0.03f + outward * h * 0.01f;
            pad.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            pad.transform.localScale = new Vector3(h * 0.13f, h * 0.075f, h * 0.12f);

            Vector3[] dirs = { Vector3.up, (Vector3.up + outward).normalized, (Vector3.up + outward + forward * 0.6f).normalized, (Vector3.up + outward - forward * 0.6f).normalized };
            foreach (Vector3 d in dirs)
            {
                MakeSpike(pad.transform.position + d * h * 0.045f, d, h * 0.012f, h * 0.06f, spike, pad.transform);
            }
            pad.transform.SetParent(arm, true);
        }

        // 左手狼牙棒
        Transform hand = FindBone(model, "mixamorig:LeftHand");
        if (hand != null)
        {
            GameObject club = new GameObject("SpikedClub");
            club.transform.position = hand.position;
            club.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

            GameObject handle = Primitive(PrimitiveType.Cylinder, "Handle", steel);
            handle.transform.SetParent(club.transform, false);
            handle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            handle.transform.localPosition = new Vector3(0f, 0f, h * 0.12f);
            handle.transform.localScale = new Vector3(h * 0.022f, h * 0.2f, h * 0.022f);

            Vector3 headPos = new Vector3(0f, 0f, h * 0.36f);
            GameObject head = Primitive(PrimitiveType.Cylinder, "Head", steel);
            head.transform.SetParent(club.transform, false);
            head.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            head.transform.localPosition = headPos;
            head.transform.localScale = new Vector3(h * 0.06f, h * 0.07f, h * 0.06f);

            // 棒頭一圈一圈的尖刺
            for (int ring = 0; ring < 3; ring++)
            {
                float z = headPos.z + (ring - 1) * h * 0.045f;
                for (int i = 0; i < 6; i++)
                {
                    float a = (i + ring * 0.5f) * Mathf.PI * 2f / 6f;
                    Vector3 local = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    Vector3 world = club.transform.TransformDirection(local);
                    Vector3 pos = club.transform.TransformPoint(new Vector3(0f, 0f, z) + local * h * 0.03f);
                    MakeSpike(pos + world * h * 0.025f, world, h * 0.01f, h * 0.06f, spike, club.transform);
                }
            }
            MakeSpike(club.transform.TransformPoint(headPos + Vector3.forward * h * 0.09f), club.transform.forward,
                h * 0.012f, h * 0.08f, spike, club.transform);

            club.transform.SetParent(hand, true);
        }
    }

    private static void MakeSpike(Vector3 center, Vector3 dir, float width, float length, Material mat, Transform parent)
    {
        GameObject s = Primitive(PrimitiveType.Cube, "Spike", mat);
        s.transform.position = center;
        s.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, 45f);
        s.transform.localScale = new Vector3(width, width, length);
        s.transform.SetParent(parent, true);
    }

    private static GameObject Primitive(PrimitiveType type, string name, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>()); // 裝飾用，不擋子彈也不擋路
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static Transform FindBone(Transform root, string name)
    {
        return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
    }

    private static Material LoadOrMakeMaterial(string path, Color color)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        m.color = color;
        string fallback = Folder + "/Materials/" + Path.GetFileName(path);
        AssetDatabase.CreateAsset(m, fallback);
        return m;
    }

    // ===== 加到最後一關 =====

    private static string AddToDirector(GameObject prefab)
    {
        ZombieDirector director = Object.FindAnyObjectByType<ZombieDirector>();
        if (director == null) return "場景裡沒有 ZombieDirector，沒有自動加到關卡（可以用測試選項生成）。";

        foreach (ZombieDirector.Level level in director.levels)
        {
            foreach (ZombieDirector.SpawnGroup g in level.groups)
            {
                if (g.zombies.Any(z => z.prefab == prefab)) return "Mapu 已經在關卡「" + level.levelName + "」裡了。";
            }
        }

        Undo.RecordObject(director, Title);
        ZombieDirector.SpawnGroup group = new ZombieDirector.SpawnGroup
        {
            note = "Final Boss: Mapu",
            zombies = new List<ZombieDirector.ZombieEntry> { new ZombieDirector.ZombieEntry { prefab = prefab, count = 1 } },
            delayBefore = 5f,
            waitForClear = true
        };
        ZombieDirector.Level boss = new ZombieDirector.Level
        {
            levelName = "BOSS - MAPU",
            groups = new List<ZombieDirector.SpawnGroup> { group }
        };
        director.levels.Add(boss);
        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(director.gameObject.scene);

        return "已加到 ZombieDirector 的最後一關（第 " + director.levels.Count + " 關）。";
    }

    // ===== 小工具 =====

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static string Safe(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(" (Instance)", "");
    }

    private static void Fail(string message)
    {
        EditorUtility.ClearProgressBar();
        EditorUtility.DisplayDialog(Title, message, "OK");
    }
}
