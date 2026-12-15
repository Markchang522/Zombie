#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;
using Mythmatic.TurretSystem;

/// <summary>
/// 一鍵自動建立噴火塔、榴彈砲塔與砲彈 Prefab 的編輯器工具。
/// 匯入後只要在 Unity 上方選單點選：Tools -> Turret -> Build Flamethrower & Mortar Prefabs
/// </summary>
public static class TurretPrefabBuilder
{
    [MenuItem("Tools/Turret/Build Flamethrower & Mortar Prefabs")]
    public static void BuildAllTurretPrefabs()
    {
        string prefabFolder = "Assets/_Project/Prefabs/Turrets";
        string projectileFolder = "Assets/_Project/Prefabs/Projectiles";
        string materialFolder = "Assets/_Project/Materials";
        EnsureFolder(prefabFolder);
        EnsureFolder(projectileFolder);
        EnsureFolder(materialFolder);

        GameObject flameModel = FindModelAsset("turret_flamethrower");
        GameObject mortarModel = FindModelAsset("turret_mortar");
        GameObject shellModel = FindModelAsset("mortar_shell");

        if (flameModel == null || mortarModel == null || shellModel == null)
        {
            EditorUtility.DisplayDialog(
                "找不到模型檔案",
                "請確認已將 Models 資料夾內的 turret_flamethrower.obj、turret_mortar.obj、mortar_shell.obj 拖進 Unity 的 Assets 裡！",
                "確定"
            );
            return;
        }

        ExtractMaterialsIfNeeded(flameModel);
        ExtractMaterialsIfNeeded(mortarModel);
        ExtractMaterialsIfNeeded(shellModel);

        // 1. 建立砲彈 Prefab (MortarShell_Prefab)
        GameObject shellRoot = new GameObject("MortarShell_Prefab");
        shellRoot.transform.localScale = new Vector3(10f, 10f, 10f);
        GameObject shellVisual = (GameObject)PrefabUtility.InstantiatePrefab(shellModel);
        shellVisual.transform.SetParent(shellRoot.transform, false);
        shellRoot.AddComponent<MortarShell>();

        string shellPrefabPath = $"{projectileFolder}/MortarShell_Prefab.prefab";
        GameObject savedShellPrefab = PrefabUtility.SaveAsPrefabAsset(shellRoot, shellPrefabPath);
        Object.DestroyImmediate(shellRoot);

        // 2. 建立噴火塔 Prefab (Turret_Flamethrower01_Prefab)
        GameObject flameRoot = new GameObject("Turret_Flamethrower01_Prefab");
        flameRoot.transform.localScale = new Vector3(10f, 10f, 10f);
        GameObject flameVisual = (GameObject)PrefabUtility.InstantiatePrefab(flameModel);
        flameVisual.transform.SetParent(flameRoot.transform, false);

        GameObject flameMuzzle = new GameObject("muzzle_node");
        flameMuzzle.transform.SetParent(flameRoot.transform, false);
        flameMuzzle.transform.localPosition = new Vector3(0f, 0.172f, 0.28f);

        // 建立內建火焰粒子特效
        GameObject flameFxObj = new GameObject("FlameParticleEffect");
        flameFxObj.transform.SetParent(flameMuzzle.transform, false);
        ParticleSystem ps = flameFxObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = 0.55f;
        main.startSpeed = 4.2f;
        main.startSize = 0.25f;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.15f, 0.9f), new Color(1f, 0.22f, 0.05f, 0.75f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 45f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 16f;
        shape.radius = 0.02f;

        var psRenderer = flameFxObj.GetComponent<ParticleSystemRenderer>();
        Shader particleShader = Shader.Find("Particles/Standard Unlit");
        if (particleShader == null) particleShader = Shader.Find("Sprites/Default");
        if (particleShader != null)
        {
            Material flameMat = new Material(particleShader);
            flameMat.color = new Color(1f, 0.5f, 0.1f, 0.85f);
            AssetDatabase.CreateAsset(flameMat, $"{materialFolder}/Flamethrower_FlameMat.mat");
            psRenderer.sharedMaterial = flameMat;
        }

        AudioSource flameAudio = flameRoot.AddComponent<AudioSource>();
        flameAudio.playOnAwake = false;
        flameAudio.loop = true;

        FlamethrowerTurret flameScript = flameRoot.AddComponent<FlamethrowerTurret>();
        SerializedObject soFlame = new SerializedObject(flameScript);
        soFlame.FindProperty("muzzlePoint").objectReferenceValue = flameMuzzle.transform;
        soFlame.FindProperty("flameParticleSystem").objectReferenceValue = ps;
        soFlame.FindProperty("audioSource").objectReferenceValue = flameAudio;
        soFlame.ApplyModifiedPropertiesWithoutUndo();

        string flamePrefabPath = $"{prefabFolder}/Turret_Flamethrower01_Prefab.prefab";
        PrefabUtility.SaveAsPrefabAsset(flameRoot, flamePrefabPath);
        Object.DestroyImmediate(flameRoot);

        // 3. 建立榴彈砲塔 Prefab (Turret_Mortar01_Prefab)
        GameObject mortarRoot = new GameObject("Turret_Mortar01_Prefab");
        mortarRoot.transform.localScale = new Vector3(10f, 10f, 10f);
        GameObject mortarVisual = (GameObject)PrefabUtility.InstantiatePrefab(mortarModel);
        mortarVisual.transform.SetParent(mortarRoot.transform, false);

        GameObject mortarMuzzle = new GameObject("muzzle_node");
        mortarMuzzle.transform.SetParent(mortarRoot.transform, false);
        mortarMuzzle.transform.localPosition = new Vector3(0f, 0.295f, 0.115f);

        AudioSource mortarAudio = mortarRoot.AddComponent<AudioSource>();
        mortarAudio.playOnAwake = false;

        MortarTurret mortarScript = mortarRoot.AddComponent<MortarTurret>();
        SerializedObject soMortar = new SerializedObject(mortarScript);
        soMortar.FindProperty("muzzlePoint").objectReferenceValue = mortarMuzzle.transform;
        soMortar.FindProperty("shellPrefab").objectReferenceValue = savedShellPrefab;
        soMortar.FindProperty("audioSource").objectReferenceValue = mortarAudio;
        soMortar.ApplyModifiedPropertiesWithoutUndo();

        string mortarPrefabPath = $"{prefabFolder}/Turret_Mortar01_Prefab.prefab";
        PrefabUtility.SaveAsPrefabAsset(mortarRoot, mortarPrefabPath);
        Object.DestroyImmediate(mortarRoot);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "建立完成！",
            "已自動在 Assets/Prefab/ 生成以下三個 Prefab（已套用材質、砲口節點、火焰特效與腳本）：\n\n" +
            "1. Turret_Flamethrower01_Prefab（噴火塔）\n" +
            "2. Turret_Mortar01_Prefab（榴彈砲塔）\n" +
            "3. MortarShell_Prefab（榴彈砲彈）\n\n" +
            "直接拖入場景或放進建造系統即可使用！",
            "太棒了"
        );
    }

    private static GameObject FindModelAsset(string assetName)
    {
        string[] guids = AssetDatabase.FindAssets($"{assetName} t:Model");
        if (guids.Length == 0) return null;
        string path = AssetDatabase.GUIDToAssetPath(guids[0]);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    private static void ExtractMaterialsIfNeeded(GameObject modelAsset)
    {
        string assetPath = AssetDatabase.GetAssetPath(modelAsset);
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null) return;

        string dir = Path.GetDirectoryName(assetPath).Replace("\\", "/");
        string matFolder = $"{dir}/Materials";
        if (!AssetDatabase.IsValidFolder(matFolder))
        {
            AssetDatabase.CreateFolder(dir, "Materials");
        }

        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        importer.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.RecursiveUp);
        importer.ExtractTextures(matFolder);

        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        foreach (Object obj in subAssets)
        {
            if (obj is Material mat)
            {
                string destPath = $"{matFolder}/{mat.name}.mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(destPath) == null)
                {
                    AssetDatabase.ExtractAsset(mat, destPath);
                }
            }
        }
        AssetDatabase.WriteImportSettingsIfDirty(assetPath);
    }
}
#endif
