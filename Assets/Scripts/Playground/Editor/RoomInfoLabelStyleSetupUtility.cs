using UnityEditor;
using UnityEngine;

public static class RoomInfoLabelStyleSetupUtility
{
    private const string DefaultStylePath = "Assets/Data/RoomInfo/DefaultRoomInfoLabelStyle.asset";

    [MenuItem("Tools/Darkweb/Room Info/Create Or Select Default Label Style")]
    private static void CreateOrSelectDefaultLabelStyle()
    {
        RoomInfoLabelStyleSO style = GetOrCreateDefaultStyle();
        Selection.activeObject = style;
        EditorGUIUtility.PingObject(style);
    }

    [MenuItem("Tools/Darkweb/Room Info/Add Style Provider To Selected")]
    private static void AddProviderToSelected()
    {
        RoomInfoLabelStyleSO style = GetOrCreateDefaultStyle();
        foreach (GameObject target in Selection.gameObjects)
        {
            RoomInfoLabelStyleProvider provider = target.GetComponent<RoomInfoLabelStyleProvider>();
            if (provider == null)
                provider = Undo.AddComponent<RoomInfoLabelStyleProvider>(target);

            AssignProviderStyle(provider, style);
        }
    }

    [MenuItem("Tools/Darkweb/Room Info/Add Style Provider To Selected", true)]
    private static bool CanAddProviderToSelected()
    {
        return Selection.gameObjects.Length > 0;
    }

    [MenuItem("Tools/Darkweb/Room Info/Add Style Provider To Manager")]
    private static void AddProviderToManager()
    {
        GameObject manager = GameObject.Find("Manager");
        if (manager == null)
        {
            Debug.LogWarning("Could not find a GameObject named 'Manager' in the current scene.");
            return;
        }

        RoomInfoLabelStyleSO style = GetOrCreateDefaultStyle();
        RoomInfoLabelStyleProvider provider = manager.GetComponent<RoomInfoLabelStyleProvider>();
        if (provider == null)
            provider = Undo.AddComponent<RoomInfoLabelStyleProvider>(manager);

        AssignProviderStyle(provider, style);
        Selection.activeGameObject = manager;
        EditorGUIUtility.PingObject(manager);
    }

    private static RoomInfoLabelStyleSO GetOrCreateDefaultStyle()
    {
        RoomInfoLabelStyleSO style = AssetDatabase.LoadAssetAtPath<RoomInfoLabelStyleSO>(DefaultStylePath);
        if (style != null)
            return style;

        EnsureFolder("Assets/Data/RoomInfo");

        style = ScriptableObject.CreateInstance<RoomInfoLabelStyleSO>();
        AssetDatabase.CreateAsset(style, DefaultStylePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return style;
    }

    private static void AssignProviderStyle(RoomInfoLabelStyleProvider provider, RoomInfoLabelStyleSO style)
    {
        SerializedObject serializedProvider = new SerializedObject(provider);
        SerializedProperty defaultStyleProperty = serializedProvider.FindProperty("defaultStyle");
        defaultStyleProperty.objectReferenceValue = style;
        serializedProvider.ApplyModifiedProperties();

        EditorUtility.SetDirty(provider);
    }

    private static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];

        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);

            current = next;
        }
    }
}
