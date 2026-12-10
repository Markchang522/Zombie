using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 選單 Tools > 加上槍械特效與音效：替每把槍找出槍口位置、裝上特效，並設定各自的槍聲。
/// 可以重複執行。只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class WeaponEffectsBuilder
{
    private const string Title = "加上槍械特效與音效";
    private const string MuzzleName = "MuzzlePoint";
    private const string AudioFolder = "Assets/GameAssets/Audio/";

    [MenuItem("Tools/加上槍械特效與音效")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "請先停止 Play 再執行。", "OK");
            return;
        }

        WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
        if (switcher == null)
        {
            EditorUtility.DisplayDialog(Title, "請先執行 Tools > 建立換槍系統。", "OK");
            return;
        }

        List<string> problems = new List<string>();

        foreach (WeaponSwitcher.WeaponSlot slot in switcher.weapons)
        {
            if (slot.gun == null) continue;

            if (slot.displayName.Contains("M82"))
                Setup(slot.gun, "Guns/Gun_M82.wav", "NV9GCEX-gun-reloading.mp3", 1.6f, problems);
            else if (slot.displayName.Contains("M60"))
                Setup(slot.gun, "Guns/Gun_M60.wav", "WM6UKZE-gun-reloading-designed-20.mp3", 1.25f, problems);
            else if (slot.displayName.Contains("M4"))
                Setup(slot.gun, "Guns/Gun_M4A1.wav", "Reloading.mp3", 0.9f, problems);
            else
                Setup(slot.gun, "Player Gun.mp3", "WM6UKZE-gun-reloading-designed-20.mp3", 1f, problems);
        }

        EditorSceneManager.MarkSceneDirty(switcher.gameObject.scene);

        string message = problems.Count == 0
            ? "完成！請按 Ctrl + S 存檔，再按 Play 測試。"
            : "已完成，但有些地方沒找到：\n" + string.Join("\n", problems);
        EditorUtility.DisplayDialog(Title, message, "OK");
    }

    private static void Setup(ShootingController gun, string shootFile, string reloadFile, float flashScale, List<string> problems)
    {
        // 音效
        Undo.RecordObject(gun, Title);
        AudioClip shoot = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + shootFile);
        AudioClip reload = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + reloadFile);
        if (shoot != null) gun.shootingSoundClip = shoot; else problems.Add("音效 " + shootFile);
        if (reload != null) gun.reloadSoundClip = reload; else problems.Add("音效 " + reloadFile);
        EditorUtility.SetDirty(gun);

        // 重新執行時，先移除上次的槍口
        foreach (Transform old in gun.GetComponentsInChildren<Transform>(true).Where(t => t.name == MuzzleName).ToArray())
        {
            Undo.DestroyObjectImmediate(old.gameObject);
        }

        // 槍口
        float barrelLength;
        Transform muzzle = CreateMuzzle(gun, out barrelLength);
        if (muzzle == null) problems.Add(gun.name + " 的槍口位置");

        // 特效
        WeaponEffects effects = gun.GetComponent<WeaponEffects>();
        if (effects == null) effects = Undo.AddComponent<WeaponEffects>(gun.gameObject);
        effects.muzzle = muzzle;
        if (muzzle != null) effects.flashSize = barrelLength * 0.35f * flashScale;
        EditorUtility.SetDirty(effects);
    }

    // 在 j_gun 骨頭（槍身）上找出離握把最遠的一端，就是槍口
    private static Transform CreateMuzzle(ShootingController gun, out float barrelLength)
    {
        barrelLength = 0f;

        foreach (SkinnedMeshRenderer skin in gun.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = skin.sharedMesh;
            if (mesh == null) continue;

            int boneIndex = System.Array.FindIndex(skin.bones, b => b != null && b.name == "j_gun");
            if (boneIndex < 0) continue;

            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4 toBone = mesh.bindposes[boneIndex];

            List<Vector3> points = new List<Vector3>();
            for (int i = 0; i < vertices.Length && i < weights.Length; i++)
            {
                if (weights[i].boneIndex0 == boneIndex && weights[i].weight0 > 0.5f)
                {
                    points.Add(toBone.MultiplyPoint3x4(vertices[i]));
                }
            }
            if (points.Count < 100) continue; // 手的模型也會有少數點，略過

            // 槍管方向：離握把最遠的那個點所在的軸
            Vector3 farthest = points[0];
            foreach (Vector3 p in points)
            {
                if (p.sqrMagnitude > farthest.sqrMagnitude) farthest = p;
            }

            int axis = 0;
            for (int a = 1; a < 3; a++)
            {
                if (Mathf.Abs(farthest[a]) > Mathf.Abs(farthest[axis])) axis = a;
            }
            float sign = Mathf.Sign(farthest[axis]);

            float max = points.Max(p => p[axis] * sign);
            float min = points.Min(p => p[axis] * sign);

            // 取最前端 3% 的點平均，得到槍口中心
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (Vector3 p in points)
            {
                if (p[axis] * sign < max - (max - min) * 0.03f) continue;
                sum += p;
                count++;
            }
            Vector3 local = sum / count;

            Transform bone = skin.bones[boneIndex];

            // M82 的槍管前端是另一根骨頭 tag_tip
            Transform tip = gun.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "tag_tip");

            GameObject go = new GameObject(MuzzleName);
            go.layer = gun.gameObject.layer;
            go.transform.SetParent(tip != null ? tip : bone, false);
            go.transform.localPosition = tip != null ? Vector3.zero : local;
            Undo.RegisterCreatedObjectUndo(go, Title);

            barrelLength = Vector3.Distance(bone.position, bone.TransformPoint(local));
            return go.transform;
        }

        return null;
    }
}
