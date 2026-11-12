#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public sealed class TitleCRTLookDevWindow : EditorWindow
{
    private const string TitleSceneName = "TitleScene";
    private const string TitleProfilePath =
        "Assets/Data/Monitor/MonitorCRT_Title.asset";

    private MonitorVisualTransitionController presenter;
    private MonitorCRTProfileSO sourceProfile;
    private MonitorCRTProfileSO workingProfile;
    private SerializedObject serializedWorkingProfile;
    private Vector2 scrollPosition;
    private bool profileDirty;
    private bool originalComparison;
    private bool sourceRandomEventsEnabled = true;
    private bool handledPlayModeExit;
    private double nextPresenterSearchTime;

    [MenuItem("Tools/Title/Title CRT LookDev")]
    private static void Open()
    {
        GetWindow<TitleCRTLookDevWindow>("Title CRT LookDev");
    }

    private void OnEnable()
    {
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
        FindTitlePresenter(true);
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
        if (EditorApplication.timeSinceStartup >= nextPresenterSearchTime)
        {
            nextPresenterSearchTime = EditorApplication.timeSinceStartup + 0.5d;
            FindTitlePresenter(false);
        }

        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Title Monitor CRT", EditorStyles.boldLabel);

        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox(
                "TitleScene을 Play Mode로 실행하면 이 창에서 CRT 효과를 실시간으로 조절할 수 있습니다.",
                MessageType.Info);
            DrawSourceProfileInspector();
            return;
        }

        if (presenter == null)
        {
            EditorGUILayout.HelpBox(
                "TitleScene에서 활성화된 CRT 프레젠터를 찾지 못했습니다. TitleScene이 실행 중인지 확인하세요.",
                MessageType.Warning);
            if (GUILayout.Button("다시 찾기"))
                FindTitlePresenter(true);
            return;
        }

        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.ObjectField(
            "현재 프레젠터",
            presenter,
            typeof(MonitorVisualTransitionController),
            true);
        EditorGUILayout.ObjectField(
            "저장 프로필",
            sourceProfile,
            typeof(MonitorCRTProfileSO),
            false);
        EditorGUI.EndDisabledGroup();

        if (workingProfile == null || serializedWorkingProfile == null)
        {
            EditorGUILayout.HelpBox(
                "타이틀 CRT 프로필을 불러오지 못했습니다.",
                MessageType.Warning);
            return;
        }

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            bool nextComparison = GUILayout.Toggle(
                originalComparison,
                originalComparison ? "원본 화면 표시 중" : "원본 화면 비교",
                "Button");
            if (nextComparison != originalComparison)
            {
                originalComparison = nextComparison;
                presenter.SetRuntimeCrtBypass(originalComparison);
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
                presenter.TriggerCrtWave();

            if (GUILayout.Button("글리치 즉시 실행"))
                presenter.TriggerCrtGlitch();
        }
        EditorGUI.EndDisabledGroup();

        string randomButtonLabel = presenter.CrtRandomEventsEnabled
            ? "랜덤 효과 일시정지"
            : "랜덤 효과 재개";
        if (GUILayout.Button(randomButtonLabel))
        {
            presenter.SetCrtRandomEventsEnabled(
                !presenter.CrtRandomEventsEnabled);
        }

        EditorGUILayout.Space();
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        serializedWorkingProfile.Update();
        EditorGUI.BeginChangeCheck();
        DrawWorkingProfileProperties();
        if (EditorGUI.EndChangeCheck())
        {
            serializedWorkingProfile.ApplyModifiedProperties();
            workingProfile.ClampValues();
            SetDirtyState(true);
            presenter.SetRuntimeCrtProfile(workingProfile);
        }
        else
        {
            serializedWorkingProfile.ApplyModifiedProperties();
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();
        EditorGUI.BeginDisabledGroup(!profileDirty || sourceProfile == null);
        if (GUILayout.Button("Save Profile"))
            SaveWorkingCopy();
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.LabelField(
            profileDirty ? "저장되지 않은 변경사항이 있습니다." : "저장됨",
            EditorStyles.miniLabel);
    }

    private void DrawSourceProfileInspector()
    {
        MonitorCRTProfileSO profile =
            AssetDatabase.LoadAssetAtPath<MonitorCRTProfileSO>(TitleProfilePath);

        EditorGUILayout.Space();
        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.ObjectField(
            "Title Profile",
            profile,
            typeof(MonitorCRTProfileSO),
            false);
        EditorGUI.EndDisabledGroup();

        if (profile == null)
        {
            EditorGUILayout.HelpBox(
                $"타이틀 CRT 프로필이 없습니다: {TitleProfilePath}",
                MessageType.Error);
        }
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

    private void FindTitlePresenter(bool force)
    {
        if (!EditorApplication.isPlaying)
            return;

        MonitorVisualTransitionController found = null;
        MonitorVisualTransitionController[] presenters =
            Object.FindObjectsByType<MonitorVisualTransitionController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

        for (int i = 0; i < presenters.Length; i++)
        {
            MonitorVisualTransitionController candidate = presenters[i];
            if (candidate == null
                || !candidate.MonitorCrtEnabled
                || candidate.gameObject.scene.name != TitleSceneName)
            {
                continue;
            }

            found = candidate;
            break;
        }

        if (!force
            && found == presenter
            && (found == null || found.MonitorCrtProfile == sourceProfile))
        {
            return;
        }

        if (profileDirty && !ResolveUnsavedChanges())
            return;

        ReleaseWorkingCopy();
        presenter = found;
        sourceProfile = presenter != null
            ? presenter.MonitorCrtProfile
            : null;
        CreateWorkingCopy();
    }

    private void CreateWorkingCopy()
    {
        if (sourceProfile == null)
            return;

        workingProfile = Instantiate(sourceProfile);
        workingProfile.name = $"{sourceProfile.name} (Working Copy)";
        workingProfile.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
        serializedWorkingProfile = new SerializedObject(workingProfile);
        originalComparison = false;
        sourceRandomEventsEnabled = presenter != null
            ? presenter.CrtRandomEventsEnabled
            : true;
        SetDirtyState(false);

        if (presenter != null)
        {
            presenter.SetRuntimeCrtBypass(false);
            presenter.SetRuntimeCrtProfile(workingProfile);
        }
    }

    private void ReloadWorkingCopyFromSource()
    {
        if (sourceProfile == null)
            return;

        bool randomEventsEnabled = presenter != null
            ? presenter.CrtRandomEventsEnabled
            : sourceRandomEventsEnabled;
        ReleaseWorkingCopy(false);
        sourceRandomEventsEnabled = randomEventsEnabled;
        CreateWorkingCopy();
        if (presenter != null)
            presenter.SetCrtRandomEventsEnabled(randomEventsEnabled);
    }

    private void ResetWorkingCopyToDefaults()
    {
        if (workingProfile == null)
            return;

        workingProfile.ResetToDefaults();
        workingProfile.ClampValues();
        serializedWorkingProfile.Update();
        SetDirtyState(true);
        presenter?.SetRuntimeCrtProfile(workingProfile);
    }

    private void SaveWorkingCopy()
    {
        if (sourceProfile == null || workingProfile == null)
            return;

        Undo.RecordObject(sourceProfile, "Save Title CRT Profile");
        EditorUtility.CopySerializedManagedFieldsOnly(
            workingProfile,
            sourceProfile);
        sourceProfile.ClampValues();
        EditorUtility.SetDirty(sourceProfile);
        AssetDatabase.SaveAssets();
        SetDirtyState(false);
        presenter?.SetRuntimeCrtProfile(workingProfile);
    }

    private bool ResolveUnsavedChanges()
    {
        if (!profileDirty)
            return true;

        bool save = EditorUtility.DisplayDialog(
            "Title CRT 변경사항",
            "저장되지 않은 타이틀 CRT 변경사항이 있습니다.",
            "Save",
            "Discard");

        if (save)
            SaveWorkingCopy();
        else
            SetDirtyState(false);

        return true;
    }

    private void ReleaseWorkingCopy(bool restoreRandomEvents = true)
    {
        if (presenter != null)
        {
            presenter.SetRuntimeCrtBypass(false);
            presenter.ClearRuntimeCrtProfile();
            if (restoreRandomEvents)
            {
                presenter.SetCrtRandomEventsEnabled(
                    sourceRandomEventsEnabled);
            }
        }

        if (workingProfile != null)
            DestroyImmediate(workingProfile);

        workingProfile = null;
        serializedWorkingProfile = null;
        originalComparison = false;
        SetDirtyState(false);
    }

    private void SetDirtyState(bool dirty)
    {
        profileDirty = dirty;
        titleContent = new GUIContent(dirty
            ? "Title CRT LookDev *"
            : "Title CRT LookDev");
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
            FindTitlePresenter(true);
        }
    }
}
#endif
