#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public sealed class IntroNewsCRTLookDevWindow : EditorWindow
{
    private const string NewsProfilePath =
        "Assets/Data/Monitor/MonitorCRT_News.asset";

    private IntroNewsCrtPresenter presenter;
    private MonitorCRTProfileSO sourceProfile;
    private Material sourceTubeMaterial;
    private MonitorCRTProfileSO workingProfile;
    private SerializedObject serializedWorkingProfile;
    private Vector2 scrollPosition;
    private bool profileDirty;
    private bool originalComparison;
    private bool sourceRandomEventsEnabled = true;
    private double nextPresenterSearchTime;
    private float tubeHorizontalBow;
    private float tubeVerticalBow;
    private float tubeCornerRadius;
    private float tubeEdgeSoftness;
    private float tubeEdgeDarkness;

    [MenuItem("Tools/Intro/News CRT LookDev")]
    private static void Open()
    {
        GetWindow<IntroNewsCRTLookDevWindow>("News CRT LookDev");
    }

    private void OnEnable()
    {
        saveChangesMessage = "저장되지 않은 IntroNews CRT 변경 사항이 있습니다.";
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
        FindNewsPresenter(true);
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
        ReleaseWorkingCopy();
    }

    private void OnInspectorUpdate()
    {
        if (EditorApplication.timeSinceStartup >= nextPresenterSearchTime)
        {
            nextPresenterSearchTime = EditorApplication.timeSinceStartup + 0.5d;
            FindNewsPresenter(false);
        }

        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("IntroNews Monitor CRT", EditorStyles.boldLabel);

        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox(
                "IntroNewsScene을 Play Mode로 실행하면 이 창에서 뉴스 화면의 CRT 효과를 실시간으로 조절할 수 있습니다.",
                MessageType.Info);
            DrawSourceProfileInspector();
            return;
        }

        if (presenter == null)
        {
            EditorGUILayout.HelpBox(
                "IntroNewsScene에서 활성화된 IntroNewsCrtPresenter를 찾지 못했습니다.",
                MessageType.Warning);
            if (GUILayout.Button("다시 찾기"))
                FindNewsPresenter(true);
            return;
        }

        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.ObjectField(
            "현재 뉴스 화면",
            presenter,
            typeof(IntroNewsCrtPresenter),
            true);
        EditorGUILayout.ObjectField(
            "저장 Profile",
            sourceProfile,
            typeof(MonitorCRTProfileSO),
            false);
        EditorGUI.EndDisabledGroup();

        if (workingProfile == null || serializedWorkingProfile == null)
        {
            EditorGUILayout.HelpBox(
                "IntroNews CRT Profile이 할당되지 않았습니다.",
                MessageType.Warning);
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
        DrawTubeShapeProperties();
        if (EditorGUI.EndChangeCheck())
        {
            serializedWorkingProfile.ApplyModifiedProperties();
            workingProfile.ClampValues();
            SetDirtyState(true);
            presenter.SetRuntimeCrtProfile(workingProfile);
            ApplyWorkingTubeShape();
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
            profileDirty ? "저장되지 않은 변경 사항이 있습니다." : "저장됨",
            EditorStyles.miniLabel);
    }

    public override void SaveChanges()
    {
        SaveWorkingCopy();
        base.SaveChanges();
    }

    public override void DiscardChanges()
    {
        SetDirtyState(false);
        base.DiscardChanges();
    }

    private void DrawSourceProfileInspector()
    {
        MonitorCRTProfileSO profile = AssetDatabase.LoadAssetAtPath<MonitorCRTProfileSO>(
            NewsProfilePath);

        EditorGUILayout.Space();
        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.ObjectField(
            "News Profile",
            profile,
            typeof(MonitorCRTProfileSO),
            false);
        EditorGUI.EndDisabledGroup();
        EditorGUILayout.HelpBox(
            "Edit Mode에서는 Project 창의 MonitorCRT_News Profile을 선택해 Inspector에서 직접 확인할 수 있습니다.",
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

    private void DrawTubeShapeProperties()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("News Tube Shape", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "These controls bend the four screen edges and are saved only to the IntroNews CRT material.",
            MessageType.None);
        tubeHorizontalBow = EditorGUILayout.Slider(
            new GUIContent(
                "Horizontal Edge Bow",
                "Bends the top and bottom edges outward at their center."),
            tubeHorizontalBow,
            0f,
            0.2f);
        tubeVerticalBow = EditorGUILayout.Slider(
            new GUIContent(
                "Vertical Edge Bow",
                "Bends the left and right edges outward at their center."),
            tubeVerticalBow,
            0f,
            0.2f);
        tubeCornerRadius = EditorGUILayout.Slider(
            "Corner Radius",
            tubeCornerRadius,
            0f,
            0.35f);
        tubeEdgeSoftness = EditorGUILayout.Slider(
            "Edge Softness",
            tubeEdgeSoftness,
            0.0001f,
            0.05f);
        tubeEdgeDarkness = EditorGUILayout.Slider(
            "Edge Darkness",
            tubeEdgeDarkness,
            0f,
            1f);
    }

    private void FindNewsPresenter(bool force)
    {
        if (!EditorApplication.isPlaying)
            return;

        IntroNewsCrtPresenter found = null;
        IntroNewsCrtPresenter[] presenters =
            Object.FindObjectsByType<IntroNewsCrtPresenter>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

        for (int i = 0; i < presenters.Length; i++)
        {
            IntroNewsCrtPresenter candidate = presenters[i];
            if (candidate == null
                || candidate.gameObject.scene.name != "IntroNewsScene")
            {
                continue;
            }

            found = candidate;
            break;
        }

        if (!force
            && found == presenter
            && found != null
            && found.Profile == sourceProfile
            && found.MaterialTemplate == sourceTubeMaterial)
        {
            return;
        }

        if (profileDirty && !ResolveUnsavedChanges())
            return;

        ReleaseWorkingCopy();
        presenter = found;
        sourceProfile = presenter != null ? presenter.Profile : null;
        sourceTubeMaterial = presenter != null
            ? presenter.MaterialTemplate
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
        LoadWorkingTubeShapeFromSource();
        originalComparison = false;
        sourceRandomEventsEnabled = presenter != null
            ? presenter.CrtRandomEventsEnabled
            : true;
        SetDirtyState(false);

        if (presenter != null)
        {
            presenter.SetRuntimeCrtBypass(false);
            presenter.SetRuntimeCrtProfile(workingProfile);
            ApplyWorkingTubeShape();
        }
    }

    private void ReloadWorkingCopyFromSource()
    {
        if (sourceProfile == null)
            return;

        bool randomEvents = presenter != null
            ? presenter.CrtRandomEventsEnabled
            : sourceRandomEventsEnabled;
        ReleaseWorkingCopy(false);
        sourceRandomEventsEnabled = randomEvents;
        CreateWorkingCopy();
        if (presenter != null)
            presenter.SetCrtRandomEventsEnabled(randomEvents);
    }

    private void ResetWorkingCopyToDefaults()
    {
        if (workingProfile == null)
            return;

        workingProfile.ResetToDefaults();
        workingProfile.ClampValues();
        tubeHorizontalBow = IntroNewsCrtPresenter.DefaultTubeHorizontalBow;
        tubeVerticalBow = IntroNewsCrtPresenter.DefaultTubeVerticalBow;
        tubeCornerRadius = IntroNewsCrtPresenter.DefaultTubeCornerRadius;
        tubeEdgeSoftness = IntroNewsCrtPresenter.DefaultTubeEdgeSoftness;
        tubeEdgeDarkness = IntroNewsCrtPresenter.DefaultTubeEdgeDarkness;
        serializedWorkingProfile.Update();
        SetDirtyState(true);
        presenter?.SetRuntimeCrtProfile(workingProfile);
        ApplyWorkingTubeShape();
    }

    private void SaveWorkingCopy()
    {
        if (sourceProfile == null || workingProfile == null)
            return;

        Undo.RecordObject(sourceProfile, "Save IntroNews CRT Profile");
        EditorUtility.CopySerializedManagedFieldsOnly(workingProfile, sourceProfile);
        sourceProfile.ClampValues();
        EditorUtility.SetDirty(sourceProfile);
        SaveTubeShapeToMaterial();
        AssetDatabase.SaveAssets();
        SetDirtyState(false);
        presenter?.SetRuntimeCrtProfile(workingProfile);
    }

    private bool ResolveUnsavedChanges()
    {
        if (!profileDirty)
            return true;

        int result = EditorUtility.DisplayDialogComplex(
            "IntroNews CRT 변경 사항",
            "저장되지 않은 IntroNews CRT 변경 사항이 있습니다.",
            "Save",
            "Discard",
            "Cancel");

        if (result == 0)
        {
            SaveWorkingCopy();
            return true;
        }

        if (result == 1)
        {
            SetDirtyState(false);
            return true;
        }

        return false;
    }

    private void ReleaseWorkingCopy(bool restoreRandomEvents = true)
    {
        if (presenter != null)
        {
            presenter.SetRuntimeCrtBypass(false);
            presenter.ClearRuntimeCrtProfile();
            presenter.RestoreRuntimeTubeShape();
            if (restoreRandomEvents)
                presenter.SetCrtRandomEventsEnabled(sourceRandomEventsEnabled);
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
        hasUnsavedChanges = dirty;
        titleContent = new GUIContent(dirty
            ? "News CRT LookDev *"
            : "News CRT LookDev");
    }

    private void LoadWorkingTubeShapeFromSource()
    {
        tubeHorizontalBow = ReadMaterialFloat(
            "_TubeHorizontalBow",
            IntroNewsCrtPresenter.DefaultTubeHorizontalBow);
        tubeVerticalBow = ReadMaterialFloat(
            "_TubeVerticalBow",
            IntroNewsCrtPresenter.DefaultTubeVerticalBow);
        tubeCornerRadius = ReadMaterialFloat(
            "_TubeCornerRadius",
            IntroNewsCrtPresenter.DefaultTubeCornerRadius);
        tubeEdgeSoftness = ReadMaterialFloat(
            "_TubeEdgeSoftness",
            IntroNewsCrtPresenter.DefaultTubeEdgeSoftness);
        tubeEdgeDarkness = ReadMaterialFloat(
            "_TubeEdgeDarkness",
            IntroNewsCrtPresenter.DefaultTubeEdgeDarkness);
    }

    private float ReadMaterialFloat(string propertyName, float fallback)
    {
        return sourceTubeMaterial != null
            && sourceTubeMaterial.HasProperty(propertyName)
            ? sourceTubeMaterial.GetFloat(propertyName)
            : fallback;
    }

    private void ApplyWorkingTubeShape()
    {
        presenter?.SetRuntimeTubeShape(
            tubeHorizontalBow,
            tubeVerticalBow,
            tubeCornerRadius,
            tubeEdgeSoftness,
            tubeEdgeDarkness);
    }

    private void SaveTubeShapeToMaterial()
    {
        if (sourceTubeMaterial == null)
            return;

        Undo.RecordObject(sourceTubeMaterial, "Save IntroNews Tube Shape");
        sourceTubeMaterial.SetFloat("_TubeHorizontalBow", tubeHorizontalBow);
        sourceTubeMaterial.SetFloat("_TubeVerticalBow", tubeVerticalBow);
        sourceTubeMaterial.SetFloat("_TubeCornerRadius", tubeCornerRadius);
        sourceTubeMaterial.SetFloat("_TubeEdgeSoftness", tubeEdgeSoftness);
        sourceTubeMaterial.SetFloat("_TubeEdgeDarkness", tubeEdgeDarkness);
        EditorUtility.SetDirty(sourceTubeMaterial);
    }

    private void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            if (!ResolveUnsavedChanges())
            {
                EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
                return;
            }
            ReleaseWorkingCopy();
        }
        else if (state == PlayModeStateChange.EnteredPlayMode)
        {
            FindNewsPresenter(true);
        }
    }
}
#endif
