#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class VisitorSampleSetupUtility
{
    private const string MenuRoot = "Tools/Darkweb/Playground/Visitors";
    private const string DataFolder = "Assets/Data/Story/Visitors";
    private const string PrefabFolder = "Assets/Prefabs/Visitor";
    private const string SampleVisitorPath = DataFolder + "/SampleVisitor.asset";
    private const string SampleVisitPath = DataFolder + "/SampleVisitorVisit.asset";
    private const string SampleDialoguePath = "Assets/Data/Story/VisitorDialogueSequenceTest.asset";
    private const string SampleActorPrefabPath = PrefabFolder + "/SampleVisitorActor.prefab";
    private const string SampleVisitorId = "sample-visitor";

    [MenuItem(MenuRoot + "/Create Or Update Editable Sample Setup")]
    public static void CreateOrUpdateEditableSampleSetup()
    {
        EnsureFolder(DataFolder);
        EnsureFolder(PrefabFolder);

        VisitorDialogueSequenceSO dialogue = EnsureSampleDialogue();
        GameObject actorPrefab = EnsureSampleActorPrefab();

        VisitorDefinitionSO visitor = CreateOrLoadAsset<VisitorDefinitionSO>(SampleVisitorPath);
        SerializedObject visitorObject = new SerializedObject(visitor);
        SetString(visitorObject, "visitorId", SampleVisitorId);
        SetString(visitorObject, "displayName", "Sample Visitor");
        SetObject(visitorObject, "actorPrefab", actorPrefab);
        SetString(visitorObject, "knockSoundEventId", "visitor_knock");
        visitorObject.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(visitor);

        VisitorVisitDefinitionSO visit = CreateOrLoadAsset<VisitorVisitDefinitionSO>(SampleVisitPath);
        SerializedObject visitObject = new SerializedObject(visit);
        SetString(visitObject, "visitId", "sample-visitor.visit");
        SetString(visitObject, "displayName", "Sample Visitor Visit");
        SetObject(visitObject, "visitor", visitor);
        SetObject(visitObject, "dialogueSequence", dialogue);
        visitObject.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(visit);

        ConfigureSampleActorPrefab(visitor);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = visit;

        Debug.Log("Visitor sample setup created or updated.");
    }

    private static VisitorDialogueSequenceSO EnsureSampleDialogue()
    {
        VisitorDialogueSequenceSO dialogue = AssetDatabase.LoadAssetAtPath<VisitorDialogueSequenceSO>(SampleDialoguePath);
        if (dialogue == null)
        {
            EnsureFolder("Assets/Data/Story");
            dialogue = ScriptableObject.CreateInstance<VisitorDialogueSequenceSO>();
            AssetDatabase.CreateAsset(dialogue, SampleDialoguePath);
        }

        SerializedObject dialogueObject = new SerializedObject(dialogue);
        SerializedProperty lines = dialogueObject.FindProperty("lines");
        if (lines != null && lines.arraySize == 0)
        {
            lines.arraySize = 1;
            SerializedProperty line = lines.GetArrayElementAtIndex(0);
            SetString(line, "fallbackText", "Is anybody there?");
            SerializedProperty visibleSeconds = line.FindPropertyRelative("visibleSeconds");
            if (visibleSeconds != null)
                visibleSeconds.floatValue = 3f;
        }

        dialogueObject.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(dialogue);
        return dialogue;
    }

    private static GameObject EnsureSampleActorPrefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SampleActorPrefabPath);
        if (prefab != null)
            return prefab;

        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        root.name = "SampleVisitorActor";
        root.AddComponent<VisitorActor>();

        GameObject anchor = new GameObject("DialogueAnchor");
        anchor.transform.SetParent(root.transform, false);
        anchor.transform.localPosition = new Vector3(0f, 1.1f, 0f);

        prefab = PrefabUtility.SaveAsPrefabAsset(root, SampleActorPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void ConfigureSampleActorPrefab(VisitorDefinitionSO visitor)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SampleActorPrefabPath);
        if (prefab == null || visitor == null)
            return;

        GameObject contents = PrefabUtility.LoadPrefabContents(SampleActorPrefabPath);
        try
        {
            VisitorActor actor = contents.GetComponentInChildren<VisitorActor>(true);
            if (actor == null)
                actor = contents.AddComponent<VisitorActor>();

            Transform anchor = contents.transform.Find("DialogueAnchor");
            if (anchor == null)
            {
                GameObject anchorObject = new GameObject("DialogueAnchor");
                anchor = anchorObject.transform;
                anchor.SetParent(contents.transform, false);
                anchor.localPosition = new Vector3(0f, 1.1f, 0f);
            }

            SerializedObject actorObject = new SerializedObject(actor);
            SetObject(actorObject, "visitorDefinition", visitor);
            SetString(actorObject, "codename", SampleVisitorId);
            SetObject(actorObject, "visualRoot", contents);
            SetObject(actorObject, "dialogueAnchor", anchor);
            actorObject.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, SampleActorPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static T CreateOrLoadAsset<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null)
            return asset;

        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
            return;

        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);

            current = next;
        }
    }

    private static void SetString(SerializedObject serializedObject, string propertyName, string value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
            property.stringValue = value;
    }

    private static void SetString(SerializedProperty owner, string propertyName, string value)
    {
        SerializedProperty property = owner.FindPropertyRelative(propertyName);
        if (property != null)
            property.stringValue = value;
    }

    private static void SetObject(SerializedObject serializedObject, string propertyName, Object value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
            property.objectReferenceValue = value;
    }
}
#endif
