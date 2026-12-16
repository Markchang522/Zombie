using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 讓 ZombieDirector 的路線欄位變成下拉選單，選項來自 ZombieSpawnManager 的 Spawn Routes
[CustomPropertyDrawer(typeof(ZombieRouteNameAttribute))]
public class ZombieRouteNameDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.propertyType != SerializedPropertyType.String)
        {
            EditorGUI.PropertyField(position, property, label);
            return;
        }

        ZombieSpawnManager manager = null;
        ZombieDirector director = property.serializedObject.targetObject as ZombieDirector;
        if (director != null) manager = director.spawnManager;
        if (manager == null) manager = Object.FindFirstObjectByType<ZombieSpawnManager>();

        if (manager == null || manager.spawnRoutes == null || manager.spawnRoutes.Length == 0)
        {
            EditorGUI.PropertyField(position, property, label);
            return;
        }

        List<string> names = new List<string>();
        foreach (var r in manager.spawnRoutes)
        {
            names.Add(r != null ? r.routeName : "(null)");
        }

        int current = names.IndexOf(property.stringValue);
        List<string> display = new List<string>(names);
        if (current < 0)
        {
            // 目前的值不在清單中（打錯字或路線被改名），顯示出來提醒
            display.Insert(0, string.IsNullOrEmpty(property.stringValue)
                ? "（請選擇路線）"
                : $"⚠ 找不到：{property.stringValue}");
            current = 0;
        }

        EditorGUI.BeginProperty(position, label, property);
        int picked = EditorGUI.Popup(position, label.text, current, display.ToArray());
        if (picked != current)
        {
            int offset = display.Count - names.Count;
            int nameIndex = picked - offset;
            if (nameIndex >= 0 && nameIndex < names.Count)
                property.stringValue = names[nameIndex];
        }
        EditorGUI.EndProperty();
    }
}
