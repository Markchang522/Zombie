using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 選單 Tools > 建立狙擊鏡：產生狙擊鏡畫面，並把開鏡功能裝到 M82 上。
/// 只在編輯器使用，不會被打包進遊戲。
/// </summary>
public static class SniperScopeBuilder
{
    private const string Title = "建立狙擊鏡";
    private const string ScopeTexturePath = "Assets/GameAssets/Sprites/pngfind.com-sniper-scope-png-225300.png";

    [MenuItem("Tools/建立狙擊鏡")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "請先停止 Play 再執行。", "OK");
            return;
        }

        WeaponSwitcher switcher = Object.FindAnyObjectByType<WeaponSwitcher>();
        WeaponSwitcher.WeaponSlot slot = switcher == null
            ? null
            : switcher.weapons.FirstOrDefault(w => w.gun != null && w.displayName.Contains("M82"));

        if (slot == null)
        {
            EditorUtility.DisplayDialog(Title, "找不到 M82，請先執行 Tools > 建立換槍系統。", "OK");
            return;
        }

        if (slot.gun.GetComponent<SniperScope>() != null)
        {
            EditorUtility.DisplayDialog(Title, "M82 已經有狙擊鏡了。", "OK");
            return;
        }

        GameObject canvas = GameObject.Find("CrosshairDot");
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(ScopeTexturePath);
        if (canvas == null || texture == null)
        {
            EditorUtility.DisplayDialog(Title, "找不到 CrosshairDot 或狙擊鏡圖片，請先打開 s1 場景。", "OK");
            return;
        }

        // 放在 Canvas 最底層，血條、子彈數等 UI 才會蓋在狙擊鏡上面
        RectTransform overlay = CreateRect("ScopeOverlay", canvas.transform);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.sizeDelta = Vector2.zero;
        overlay.SetAsFirstSibling();

        // 圓形鏡片：高度跟螢幕一樣，永遠維持正方形
        RectTransform lens = CreateRect("ScopeImage", overlay);
        lens.anchorMin = new Vector2(0.5f, 0f);
        lens.anchorMax = new Vector2(0.5f, 1f);
        lens.sizeDelta = Vector2.zero;
        RawImage image = lens.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        AspectRatioFitter fitter = lens.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
        fitter.aspectRatio = 1f;

        // 左右兩邊補滿黑色
        CreateBlackBar("LeftBlack", lens, 0f, 1f);
        CreateBlackBar("RightBlack", lens, 1f, 0f);

        overlay.gameObject.SetActive(false);
        Undo.RegisterCreatedObjectUndo(overlay.gameObject, Title);

        SniperScope scope = Undo.AddComponent<SniperScope>(slot.gun.gameObject);
        scope.scopeOverlay = overlay.gameObject;
        Transform crosshair = canvas.transform.Find("Image");
        if (crosshair != null) scope.crosshair = crosshair.gameObject;

        EditorUtility.SetDirty(scope);
        EditorSceneManager.MarkSceneDirty(slot.gun.gameObject.scene);

        EditorUtility.DisplayDialog(Title, "完成！請按 Ctrl + S 存檔，再按 Play，拿 M82 按住滑鼠右鍵開鏡。", "OK");
    }

    private static void CreateBlackBar(string name, Transform parent, float anchorX, float pivotX)
    {
        RectTransform bar = CreateRect(name, parent);
        bar.anchorMin = new Vector2(anchorX, 0f);
        bar.anchorMax = new Vector2(anchorX, 1f);
        bar.pivot = new Vector2(pivotX, 0.5f);
        bar.sizeDelta = new Vector2(2000f, 0f);
        // 往內重疊 2 像素，避免接縫漏光
        bar.anchoredPosition = new Vector2(anchorX < 0.5f ? 2f : -2f, 0f);

        Image image = bar.gameObject.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }
}
