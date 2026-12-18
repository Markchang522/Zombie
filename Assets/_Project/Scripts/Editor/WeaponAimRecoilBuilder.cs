using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 選單 Tools > 加上後座力與開鏡：替每把槍裝上 WeaponAimRecoil 並設定各自的手感。
/// 可以重複執行（會重設成預設數值）。只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class WeaponAimRecoilBuilder
{
    private const string Title = "加上後座力與開鏡";

    [MenuItem("Tools/加上後座力與開鏡")]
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
            EditorUtility.DisplayDialog(Title, "找不到 WeaponSwitcher，請先打開 s1 場景。", "OK");
            return;
        }

        int count = 0;
        foreach (WeaponSwitcher.WeaponSlot slot in switcher.weapons)
        {
            if (slot.gun == null) continue;

            WeaponAimRecoil w = slot.gun.GetComponent<WeaponAimRecoil>();
            if (w == null) w = Undo.AddComponent<WeaponAimRecoil>(slot.gun.gameObject);
            else Undo.RecordObject(w, Title);

            string n = slot.displayName;
            if (n.Contains("M82"))
            {
                // 狙擊槍：用原本的狙擊鏡開鏡，後座力很大
                Set(w, up: 4f, side: 0.8f, kickBack: 0.12f, kickRot: 12f, fov: 40f);
                w.enableAim = slot.gun.GetComponent<SniperScope>() == null;
                w.recoverAmount = 0.8f;
                w.recoverDelay = 0.25f;
                w.recoverSpeed = 4f;
            }
            else if (n.Contains("M60"))
            {
                // 機槍：上跳中等，左右晃比較多
                Set(w, up: 0.7f, side: 0.45f, kickBack: 0.035f, kickRot: 3f, fov: 45f);
            }
            else if (n.Contains("M4"))
            {
                // 射速快、後座力小
                Set(w, up: 0.45f, side: 0.15f, kickBack: 0.025f, kickRot: 2.5f, fov: 40f);
            }
            else
            {
                // G36
                Set(w, up: 0.6f, side: 0.2f, kickBack: 0.03f, kickRot: 3f, fov: 40f);
            }

            EditorUtility.SetDirty(w);
            count++;
        }

        EditorSceneManager.MarkSceneDirty(switcher.gameObject.scene);
        EditorUtility.DisplayDialog(Title, $"完成！已設定 {count} 把槍。\n請按 Ctrl + S 存檔，再按 Play 測試。", "OK");
    }

    private static void Set(WeaponAimRecoil w, float up, float side, float kickBack, float kickRot, float fov)
    {
        w.enableAim = true;
        w.recoilUp = up;
        w.recoilSide = side;
        w.kickBack = kickBack;
        w.kickRotation = kickRot;
        w.aimFov = fov;
    }
}
