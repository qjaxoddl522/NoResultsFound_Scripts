#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class StoryExampleTriggerBoardAssetCreator
{
    private const string Root = "Assets/Data/Story";
    private const string EventsPath = Root + "/Events";
    private const string GraphsPath = Root + "/Graphs";
    private const string ProfilesPath = Root + "/Profiles";

    private const string ComputerEventPath = EventsPath + "/ComputerEntered.asset";
    private const string PasswordEventPath = EventsPath + "/NineOctoPasswordSuccess.asset";
    private const string CommunitySearchEventPath = EventsPath + "/CommunitySearchPerformed.asset";

    private const string GraphPath = GraphsPath + "/Example_TriggerBoard_Reactions.asset";
    private const string ProfilePath = ProfilesPath + "/Example_TriggerBoard_Profile.asset";

    private const string CommunitySiteAddress = "selcatnetenin.com";

    [MenuItem("Tools/Story/Create Example Trigger Board Assets")]
    public static void CreateExampleAssets()
    {
        CreateOrUpdateExampleAssets(true);
        Debug.Log($"Story Trigger Board example assets created or updated at {Root}.");
    }

    [MenuItem("Tools/Story/Apply Example Trigger Board Setup To Selection")]
    public static void ApplyExampleSetupToSelection()
    {
        ExampleAssets assets = CreateOrUpdateExampleAssets(false);
        int managersChanged = 0;
        int bridgesChanged = 0;

        foreach (Object selected in Selection.objects)
        {
            if (TryGetComponent(selected, out StoryReactionManager manager)
                && ConfigureReactionManager(manager, assets.Profile))
            {
                managersChanged++;
            }

            if (TryGetComponent(selected, out StoryInvestigationBridge bridge)
                && ConfigureBridge(
                    bridge,
                    assets.ComputerEvent,
                    assets.PasswordEvent,
                    assets.CommunitySearchEvent))
            {
                bridgesChanged++;
            }
        }

        AssetDatabase.SaveAssets();

        if (managersChanged == 0 && bridgesChanged == 0)
        {
            EditorUtility.DisplayDialog(
                "Story Trigger Board",
                "Select a GameObject that has StoryReactionManager or StoryInvestigationBridge.",
                "OK");
            return;
        }

        Debug.Log(
            $"Story Trigger Board example setup applied. Managers changed: {managersChanged}, bridges changed: {bridgesChanged}.");
    }

    private static ExampleAssets CreateOrUpdateExampleAssets(bool selectProfile)
    {
        EnsureFolders();

        StoryEventSO computerEvent = CreateOrLoadAsset<StoryEventSO>(ComputerEventPath);
        StoryEventSO passwordEvent = CreateOrLoadAsset<StoryEventSO>(PasswordEventPath);
        StoryEventSO communitySearchEvent = CreateOrLoadAsset<StoryEventSO>(CommunitySearchEventPath);

        ConfigureStoryEvent(
            computerEvent,
            "computer.entered",
            "Computer Entered",
            "Raised when the player enters the computer.");
        ConfigureStoryEvent(
            passwordEvent,
            "nineocto.password_success",
            "NineOcto Password Success",
            "Raised when the current Community/NineOcto login succeeds.");
        ConfigureStoryEvent(
            communitySearchEvent,
            "community.search_performed",
            "Community Search Performed",
            "Raised when search.performed comes from selcatnetenin.com.");

        StoryReactionGraphSO graph = CreateOrLoadAsset<StoryReactionGraphSO>(GraphPath);
        ConfigureGraph(
            graph,
            computerEvent,
            passwordEvent,
            communitySearchEvent);

        StoryTriggerBoardProfileSO profile = CreateOrLoadAsset<StoryTriggerBoardProfileSO>(ProfilePath);
        ConfigureProfile(profile, graph, computerEvent, passwordEvent, communitySearchEvent);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (selectProfile)
        {
            Selection.activeObject = profile;
            EditorGUIUtility.PingObject(profile);
        }

        return new ExampleAssets
        {
            ComputerEvent = computerEvent,
            PasswordEvent = passwordEvent,
            CommunitySearchEvent = communitySearchEvent,
            Graph = graph,
            Profile = profile
        };
    }

    private static void ConfigureStoryEvent(StoryEventSO asset, string id, string displayName, string description)
    {
        SerializedObject serializedObject = new SerializedObject(asset);
        serializedObject.FindProperty("id").stringValue = id;
        serializedObject.FindProperty("displayName").stringValue = displayName;
        serializedObject.FindProperty("description").stringValue = description;
        serializedObject.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
    }

    private static void ConfigureGraph(
        StoryReactionGraphSO graph,
        StoryEventSO computerEvent,
        StoryEventSO passwordEvent,
        StoryEventSO communitySearchEvent)
    {
        SerializedObject serializedObject = new SerializedObject(graph);
        SerializedProperty rules = serializedObject.FindProperty("rules");
        rules.ClearArray();

        AddMonologueRule(
            rules,
            "Example: First Computer Entered",
            computerEvent,
            "\ucef4\ud4e8\ud130\ub97c \ucf30\ub2e4. \uc624\ub298\uc740 \uc5ec\uae30\uc11c\ubd80\ud130 \uc2dc\uc791\ud574\uc57c \ud560 \uac83 \uac19\ub2e4.");
        AddMonologueRule(
            rules,
            "Example: First NineOcto Password Success",
            passwordEvent,
            "\ube44\ubc00\ubc88\ud638\uac00 \ub9de\uc558\ub2e4. \uc774 \uc548\ucabd\uc5d0 \ubb54\uac00 \ub354 \uc228\uaca8\uc838 \uc788\ub2e4.");
        AddMonologueRule(
            rules,
            "Example: First Community Search",
            communitySearchEvent,
            "\uac80\uc0c9 \uacb0\uacfc\uac00 \ud3c9\ubc94\ud558\uc9c0 \uc54a\ub2e4. \ub2e8\uc5b4\ub97c \uc870\uae08\ub9cc \ubc14\uafd4\ub3c4 \ub2e4\ub978 \ubb38\uc774 \uc5f4\ub9b4 \uac83 \uac19\ub2e4.");

        serializedObject.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(graph);
    }

    private static void AddMonologueRule(SerializedProperty rules, string displayName, StoryEventSO trigger, string monologueText)
    {
        int index = rules.arraySize;
        rules.InsertArrayElementAtIndex(index);
        SerializedProperty rule = rules.GetArrayElementAtIndex(index);
        rule.FindPropertyRelative("ruleId").stringValue = System.Guid.NewGuid().ToString("N");
        rule.FindPropertyRelative("editorPosition").vector2Value = new Vector2(index * 320f, 0f);
        rule.FindPropertyRelative("displayName").stringValue = displayName;
        rule.FindPropertyRelative("triggerEvent").objectReferenceValue = trigger;
        rule.FindPropertyRelative("subjectFilter").stringValue = string.Empty;
        rule.FindPropertyRelative("priority").intValue = 0;
        rule.FindPropertyRelative("repeatPolicy").enumValueIndex = (int)StoryReactionRepeatPolicy.Once;
        rule.FindPropertyRelative("maxCount").intValue = 1;
        rule.FindPropertyRelative("cooldownSeconds").floatValue = 1f;
        rule.FindPropertyRelative("conditions").ClearArray();

        SerializedProperty actions = rule.FindPropertyRelative("actions");
        actions.ClearArray();
        actions.InsertArrayElementAtIndex(0);
        SerializedProperty action = actions.GetArrayElementAtIndex(0);
        action.FindPropertyRelative("kind").enumValueIndex = (int)StoryActionKind.ShowMonologue;
        action.FindPropertyRelative("delayBefore").floatValue = 0f;
        action.FindPropertyRelative("monologueText").stringValue = monologueText;
        action.FindPropertyRelative("monologueVisibleSeconds").floatValue = 3f;
    }

    private static void ConfigureProfile(
        StoryTriggerBoardProfileSO profile,
        StoryReactionGraphSO graph,
        StoryEventSO computerEvent,
        StoryEventSO passwordEvent,
        StoryEventSO communitySearchEvent)
    {
        SerializedObject serializedObject = new SerializedObject(profile);
        SerializedProperty triggers = serializedObject.FindProperty("triggers");
        SerializedProperty graphs = serializedObject.FindProperty("graphs");
        triggers.ClearArray();
        graphs.ClearArray();

        AddObjectReference(triggers, computerEvent);
        AddObjectReference(triggers, passwordEvent);
        AddObjectReference(triggers, communitySearchEvent);
        AddObjectReference(graphs, graph);

        serializedObject.FindProperty("defaultGraph").objectReferenceValue = graph;
        serializedObject.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(profile);
    }

    private static bool ConfigureReactionManager(StoryReactionManager manager, StoryTriggerBoardProfileSO profile)
    {
        SerializedObject serializedObject = new SerializedObject(manager);
        SerializedProperty profiles = serializedObject.FindProperty("profiles");
        if (ContainsObjectReference(profiles, profile))
            return false;

        AddObjectReference(profiles, profile);
        serializedObject.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(manager);
        MarkSceneDirty(manager);
        return true;
    }

    private static bool ConfigureBridge(
        StoryInvestigationBridge bridge,
        StoryEventSO computerEvent,
        StoryEventSO passwordEvent,
        StoryEventSO communitySearchEvent)
    {
        SerializedObject serializedObject = new SerializedObject(bridge);
        SerializedProperty mappings = serializedObject.FindProperty("mappings");

        bool changed = false;
        changed |= UpsertInvestigationMapping(
            mappings,
            computerEvent,
            "computer.entered",
            string.Empty,
            string.Empty,
            string.Empty);
        changed |= UpsertInvestigationMapping(
            mappings,
            passwordEvent,
            "site.login_success",
            CommunitySiteAddress,
            string.Empty,
            string.Empty);
        changed |= UpsertInvestigationMapping(
            mappings,
            communitySearchEvent,
            "search.performed",
            string.Empty,
            "siteAddress",
            CommunitySiteAddress);

        if (!changed)
            return false;

        serializedObject.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(bridge);
        MarkSceneDirty(bridge);
        return true;
    }

    private static bool UpsertInvestigationMapping(
        SerializedProperty mappings,
        StoryEventSO storyEvent,
        string investigationEventId,
        string subjectFilter,
        string metadataKey,
        string metadataValue)
    {
        SerializedProperty mapping = FindMappingByStoryEvent(mappings, storyEvent);
        if (mapping == null)
        {
            int index = mappings.arraySize;
            mappings.InsertArrayElementAtIndex(index);
            mapping = mappings.GetArrayElementAtIndex(index);
        }

        mapping.FindPropertyRelative("investigationEventId").stringValue = investigationEventId;
        mapping.FindPropertyRelative("subjectFilter").stringValue = subjectFilter;
        mapping.FindPropertyRelative("storyEvent").objectReferenceValue = storyEvent;
        mapping.FindPropertyRelative("useInvestigationSubject").boolValue = true;
        mapping.FindPropertyRelative("subjectOverride").stringValue = string.Empty;

        SerializedProperty metadataFilters = mapping.FindPropertyRelative("metadataFilters");
        metadataFilters.ClearArray();
        if (!string.IsNullOrWhiteSpace(metadataKey))
        {
            metadataFilters.InsertArrayElementAtIndex(0);
            SerializedProperty filter = metadataFilters.GetArrayElementAtIndex(0);
            filter.FindPropertyRelative("key").stringValue = metadataKey;
            filter.FindPropertyRelative("expectedValue").stringValue = metadataValue;
        }

        return true;
    }

    private static SerializedProperty FindMappingByStoryEvent(SerializedProperty mappings, StoryEventSO storyEvent)
    {
        for (int i = 0; i < mappings.arraySize; i++)
        {
            SerializedProperty mapping = mappings.GetArrayElementAtIndex(i);
            if (mapping.FindPropertyRelative("storyEvent").objectReferenceValue == storyEvent)
                return mapping;
        }

        return null;
    }

    private static void AddObjectReference(SerializedProperty array, Object value)
    {
        int index = array.arraySize;
        array.InsertArrayElementAtIndex(index);
        array.GetArrayElementAtIndex(index).objectReferenceValue = value;
    }

    private static bool ContainsObjectReference(SerializedProperty array, Object value)
    {
        for (int i = 0; i < array.arraySize; i++)
        {
            if (array.GetArrayElementAtIndex(i).objectReferenceValue == value)
                return true;
        }

        return false;
    }

    private static bool TryGetComponent<T>(Object selected, out T component) where T : Component
    {
        if (selected is T selectedComponent)
        {
            component = selectedComponent;
            return true;
        }

        if (selected is GameObject gameObject)
            return gameObject.TryGetComponent(out component);

        component = null;
        return false;
    }

    private static void MarkSceneDirty(Component component)
    {
        if (!Application.isPlaying && component.gameObject.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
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

    private static void EnsureFolders()
    {
        EnsureFolder("Assets", "Data");
        EnsureFolder("Assets/Data", "Story");
        EnsureFolder(Root, "Events");
        EnsureFolder(Root, "Graphs");
        EnsureFolder(Root, "Profiles");
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string path = parent + "/" + folderName;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, folderName);
    }

    private sealed class ExampleAssets
    {
        public StoryEventSO ComputerEvent;
        public StoryEventSO PasswordEvent;
        public StoryEventSO CommunitySearchEvent;
        public StoryReactionGraphSO Graph;
        public StoryTriggerBoardProfileSO Profile;
    }
}
#endif
