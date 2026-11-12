#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public sealed class MonitorCRTLookDevWindow : EditorWindow
{
    private MonitorVisualTransitionController controller;
    private MonitorCRTProfileSO sourceProfile;
    private MonitorCRTProfileSO workingProfile;
    private SerializedObject serializedWorkingProfile;
    private Vector2 scrollPosition;
    private bool hasUnsavedProfileChanges;
    private bool originalComparison;
    private bool handledPlayModeExit;
    private double nextControllerSearchTime;

    [MenuItem("Tools/OS Desktop/Monitor CRT LookDev")]
    private static void Open()
    {
        GetWindow<MonitorCRTLookDevWindow>("Monitor CRT LookDev");
    }

    private void OnEnable()
    {
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
        FindPlaygroundController(true);
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
        if (!handledPlayModeExit)
            ResolveUnsavedChanges();
        ReleaseWorkingCopy();
    }

    private void OnInspectorUpdate()
    {
        if (EditorApplication.timeSinceStartup >= nextControllerSearchTime)
        {
            nextControllerSearchTime = EditorApplication.timeSinceStartup + 0.5d;
            FindPlaygroundController(false);
        }

        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Playground Monitor CRT", EditorStyles.boldLabel);

        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox(
                "Playground 씬을 Play Mode로 실행한 뒤 이 창에서 효과를 실시간 조절할 수 있습니다. " +
                "저장된 Profile은 일반 Inspector에서도 수정할 수 있습니다.",
                MessageType.Info);
            DrawSourceProfileInspector();
            return;
        }

        if (controller == null)
        {
            EditorGUILayout.HelpBox(
                "Playground에서 활성화된 MonitorVisualTransitionController를 찾지 못했습니다.",
                MessageType.Warning);
            if (GUILayout.Button("다시 찾기"))
                FindPlaygroundController(true);
            return;
        }

        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.ObjectField("현재 모니터", controller, typeof(MonitorVisualTransitionController), true);
        EditorGUILayout.ObjectField("저장 Profile", sourceProfile, typeof(MonitorCRTProfileSO), false);
        EditorGUI.EndDisabledGroup();

        if (workingProfile == null || serializedWorkingProfile == null)
        {
            EditorGUILayout.HelpBox("CRT Profile이 할당되지 않았습니다.", MessageType.Warning);
            return;
        }

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            bool nextComparison = GUILayout.Toggle(
                originalComparison,
                originalComparison ? "원본 비교 중" : "원본 비교",
                "Button");
            if (nextComparison != originalComparison)
            {
                originalComparison = nextComparison;
                controller.SetRuntimeCrtBypass(originalComparison);
            }

            if (GUILayout.Button("저장값 다시 불러오기"))
                ReloadWorkingCopyFromSource();

            if (GUILayout.Button("기본 CRT 값"))
                ResetWorkingCopyToDefaults();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("동적 신호 미리보기", EditorStyles.boldLabel);
        EditorGUI.BeginDisabledGroup(originalComparison);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("물결 즉시 실행"))
                controller.TriggerCrtWave();

            if (GUILayout.Button("글리치 즉시 실행"))
                controller.TriggerCrtGlitch();
        }
        EditorGUI.EndDisabledGroup();

        string randomButtonLabel = controller.CrtRandomEventsEnabled
            ? "랜덤 효과 일시정지"
            : "랜덤 효과 재개";
        if (GUILayout.Button(randomButtonLabel))
            controller.SetCrtRandomEventsEnabled(!controller.CrtRandomEventsEnabled);

        EditorGUILayout.Space();
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        serializedWorkingProfile.Update();
        EditorGUI.BeginChangeCheck();
        DrawWorkingProfileProperties();
        if (EditorGUI.EndChangeCheck())
        {
            serializedWorkingProfile.ApplyModifiedProperties();
            workingProfile.ClampValues();
            hasUnsavedProfileChanges = true;
            titleContent = new GUIContent("Monitor CRT LookDev *");
            controller.SetRuntimeCrtProfile(workingProfile);
        }
        else
        {
            serializedWorkingProfile.ApplyModifiedProperties();
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();
        EditorGUI.BeginDisabledGroup(!hasUnsavedProfileChanges || sourceProfile == null);
        if (GUILayout.Button("Save Profile"))
            SaveWorkingCopy();
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.LabelField(
            hasUnsavedProfileChanges ? "저장되지 않은 변경사항이 있습니다." : "저장됨",
            EditorStyles.miniLabel);
    }

    private void DrawSourceProfileInspector()
    {
        MonitorCRTProfileSO selected = Selection.activeObject as MonitorCRTProfileSO;
        if (selected == null)
            return;

        EditorGUILayout.Space();
        EditorGUILayout.ObjectField("선택 Profile", selected, typeof(MonitorCRTProfileSO), false);
        EditorGUILayout.HelpBox(
            "Edit Mode에서는 Project 창에서 Profile을 선택해 Inspector로 수정합니다.",
            MessageType.None);
    }

    private void DrawWorkingProfileProperties()
    {
        SerializedProperty iterator = serializedWorkingProfile.GetIterator();
        bool enterChildren = true;
        while (iterator.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (iterator.propertyPath == "m_Script")
                continue;

            EditorGUILayout.PropertyField(iterator, true);
        }
    }

    private void FindPlaygroundController(bool force)
    {
        if (!EditorApplication.isPlaying)
            return;

        MonitorVisualTransitionController found = null;
        MonitorVisualTransitionController[] controllers =
            Object.FindObjectsByType<MonitorVisualTransitionController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

        for (int i = 0; i < controllers.Length; i++)
        {
            MonitorVisualTransitionController candidate = controllers[i];
            if (candidate == null
                || !candidate.MonitorCrtEnabled
                || candidate.gameObject.scene.name != "Playground")
            {
                continue;
            }

            found = candidate;
            break;
        }

        if (!force && found == controller && found != null && found.MonitorCrtProfile == sourceProfile)
            return;

        if (hasUnsavedProfileChanges && !ResolveUnsavedChanges())
            return;

        ReleaseWorkingCopy();
        controller = found;
        sourceProfile = controller != null ? controller.MonitorCrtProfile : null;
        CreateWorkingCopy();
    }

    private void CreateWorkingCopy()
    {
        if (sourceProfile == null)
            return;

        workingProfile = Instantiate(sourceProfile);
        workingProfile.name = $"{sourceProfile.name} (Working Copy)";
        // HideAndDontSave also contains NotEditable, which locks every field in
        // the SerializedObject. Keep the preview object transient without making
        // it read-only.
        workingProfile.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
        serializedWorkingProfile = new SerializedObject(workingProfile);
        hasUnsavedProfileChanges = false;
        originalComparison = false;
        titleContent = new GUIContent("Monitor CRT LookDev");

        if (controller != null)
        {
            controller.SetCrtRandomEventsEnabled(true);
            controller.SetRuntimeCrtBypass(false);
            controller.SetRuntimeCrtProfile(workingProfile);
        }
    }

    private void ReloadWorkingCopyFromSource()
    {
        if (sourceProfile == null)
            return;

        ReleaseWorkingCopy();
        CreateWorkingCopy();
    }

    private void ResetWorkingCopyToDefaults()
    {
        if (workingProfile == null)
            return;

        workingProfile.ResetToDefaults();
        workingProfile.ClampValues();
        serializedWorkingProfile.Update();
        hasUnsavedProfileChanges = true;
        titleContent = new GUIContent("Monitor CRT LookDev *");
        controller.SetRuntimeCrtProfile(workingProfile);
    }

    private void SaveWorkingCopy()
    {
        if (sourceProfile == null || workingProfile == null)
            return;

        Undo.RecordObject(sourceProfile, "Save Monitor CRT Profile");
        EditorUtility.CopySerializedManagedFieldsOnly(workingProfile, sourceProfile);
        sourceProfile.ClampValues();
        EditorUtility.SetDirty(sourceProfile);
        AssetDatabase.SaveAssets();

        hasUnsavedProfileChanges = false;
        titleContent = new GUIContent("Monitor CRT LookDev");
        controller?.SetRuntimeCrtProfile(workingProfile);
    }

    private bool ResolveUnsavedChanges()
    {
        if (!hasUnsavedProfileChanges)
            return true;

        bool save = EditorUtility.DisplayDialog(
            "Monitor CRT 변경사항",
            "저장되지 않은 CRT 변경사항이 있습니다.",
            "Save",
            "Discard");

        if (save)
            SaveWorkingCopy();
        else
            hasUnsavedProfileChanges = false;

        return true;
    }

    private void ReleaseWorkingCopy()
    {
        if (controller != null)
        {
            controller.SetCrtRandomEventsEnabled(true);
            controller.SetRuntimeCrtBypass(false);
            controller.ClearRuntimeCrtProfile();
        }

        if (workingProfile != null)
            DestroyImmediate(workingProfile);

        workingProfile = null;
        serializedWorkingProfile = null;
        originalComparison = false;
    }

    private void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            handledPlayModeExit = true;
            ResolveUnsavedChanges();
            ReleaseWorkingCopy();
        }
        else if (state == PlayModeStateChange.EnteredPlayMode)
        {
            handledPlayModeExit = false;
            FindPlaygroundController(true);
        }
    }
}

[CustomEditor(typeof(MonitorCRTProfileSO))]
public sealed class MonitorCRTProfileSOEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        if (!GUILayout.Button("Reset to CRT Defaults"))
            return;

        MonitorCRTProfileSO profile = (MonitorCRTProfileSO)target;
        Undo.RecordObject(profile, "Reset Monitor CRT Profile");
        profile.ResetToDefaults();
        profile.ClampValues();
        EditorUtility.SetDirty(profile);
    }
}
#endif
