#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;

public sealed class SiteFontLookDevWindow : EditorWindow
{
    private const string DefaultProfilePath =
        "Assets/Data/Fonts/NineOctoFontProfile.asset";

    private ProgramOfficialController controller;
    private SiteFontProfileSO sourceProfile;
    private SiteFontProfileSO workingProfile;
    private SerializedObject serializedWorkingProfile;
    private Vector2 scrollPosition;
    private bool workingCopyDirty;
    private bool originalComparison;
    private bool handledPlayModeExit;
    private double nextControllerSearchTime;
    private string lastPrefabApplySummary;

    [MenuItem("Tools/OS Desktop/Site Font LookDev")]
    private static void Open()
    {
        SiteFontLookDevWindow window =
            GetWindow<SiteFontLookDevWindow>("Site Font LookDev");
        window.minSize = new Vector2(430f, 390f);
        window.Show();
    }

    private void OnEnable()
    {
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
        FindController(true);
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
            nextControllerSearchTime =
                EditorApplication.timeSinceStartup + 0.5d;
            FindController(false);
        }

        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField(
            "NineOcto 사이트 폰트",
            EditorStyles.boldLabel);

        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox(
                "Playground 씬을 Play하고 브라우저에서 nineocto.com을 열면 " +
                "폰트를 실시간으로 확인할 수 있습니다.",
                MessageType.Info);

            SiteFontProfileSO profile =
                AssetDatabase.LoadAssetAtPath<SiteFontProfileSO>(
                    DefaultProfilePath);
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField(
                    "NineOcto 프로필",
                    profile,
                    typeof(SiteFontProfileSO),
                    false);
            }
            return;
        }

        if (controller == null)
        {
            EditorGUILayout.HelpBox(
                "브라우저에서 nineocto.com을 열어주세요.",
                MessageType.Warning);
            if (GUILayout.Button("다시 찾기"))
                FindController(true);
            return;
        }

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.ObjectField(
                "현재 사이트",
                controller,
                typeof(ProgramOfficialController),
                true);
            EditorGUILayout.ObjectField(
                "저장 프로필",
                sourceProfile,
                typeof(SiteFontProfileSO),
                false);
        }

        DrawRoleCounts();

        if (workingProfile == null || serializedWorkingProfile == null)
        {
            EditorGUILayout.HelpBox(
                "NineOcto에 사이트 폰트 프로필이 연결되지 않았습니다.",
                MessageType.Error);
            return;
        }

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            bool nextComparison = GUILayout.Toggle(
                originalComparison,
                originalComparison ? "원본 표시 중" : "원본 비교",
                "Button");
            if (nextComparison != originalComparison)
            {
                originalComparison = nextComparison;
                controller.SetRuntimeFontBypass(originalComparison);
            }

            if (GUILayout.Button("저장값 다시 불러오기"))
                ReloadWorkingCopy();

            if (GUILayout.Button("원본 폰트로 초기화"))
                ResetTargetsToSourceFonts();
        }

        EditorGUILayout.Space();
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        serializedWorkingProfile.Update();
        using (new EditorGUI.DisabledScope(originalComparison))
        {
            EditorGUI.BeginChangeCheck();
            DrawWorkingProfileProperties();
            if (EditorGUI.EndChangeCheck())
            {
                serializedWorkingProfile.ApplyModifiedProperties();
                MarkDirtyAndPreview();
            }
            else
            {
                serializedWorkingProfile.ApplyModifiedProperties();
            }
        }
        EditorGUILayout.EndScrollView();

        DrawProfileWarnings();

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(sourceProfile == null))
        {
            if (GUILayout.Button(
                "프로필 저장 + NineOcto 프리팹 적용",
                GUILayout.Height(28f)))
            {
                SaveWorkingCopy();
            }
        }

        EditorGUILayout.LabelField(
            workingCopyDirty
                ? "저장되지 않은 폰트 변경 있음"
                : "저장됨",
            EditorStyles.miniLabel);

        if (!string.IsNullOrEmpty(lastPrefabApplySummary))
            EditorGUILayout.HelpBox(lastPrefabApplySummary, MessageType.Info);
    }

    private void DrawRoleCounts()
    {
        controller.GetFontRoleCounts(
            out int regular,
            out int bold,
            out int accent);
        EditorGUILayout.LabelField(
            $"활성 텍스트: 일반 {regular} / 굵게 {bold} / 강조 {accent}",
            EditorStyles.miniLabel);
    }

    private void DrawWorkingProfileProperties()
    {
        EditorGUILayout.LabelField(
            "역할 판정 기준 (읽기 전용)",
            EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(true))
        {
            DrawProperty("sourceRegularFont");
            DrawProperty("sourceBoldFont");
            DrawProperty("sourceAccentFont");
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField(
            "실제로 표시할 폰트",
            EditorStyles.boldLabel);
        DrawProperty("regularFont");
        DrawProperty("boldFont");
        DrawProperty("accentFont");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("머티리얼", EditorStyles.boldLabel);
        DrawProperty("resetMaterialToFontDefault");
    }

    private void DrawProperty(string propertyName)
    {
        SerializedProperty property =
            serializedWorkingProfile.FindProperty(propertyName);
        if (property != null)
            EditorGUILayout.PropertyField(property, true);
    }

    private void DrawProfileWarnings()
    {
        if (workingProfile == null)
            return;

        if (workingProfile.RegularFont == null)
        {
            EditorGUILayout.HelpBox(
                "일반 폰트가 필요합니다. 비어 있으면 해당 텍스트는 바뀌지 않습니다.",
                MessageType.Warning);
        }

        if (workingProfile.BoldFont == null)
        {
            EditorGUILayout.HelpBox(
                "굵은 폰트가 비어 있어 일반 폰트를 대신 사용합니다.",
                MessageType.Info);
        }

        if (workingProfile.AccentFont == null)
        {
            EditorGUILayout.HelpBox(
                "강조 폰트가 비어 있어 일반 폰트를 대신 사용합니다.",
                MessageType.Info);
        }
    }

    private void FindController(bool force)
    {
        if (!EditorApplication.isPlaying)
            return;

        ProgramOfficialController found = null;
        ProgramOfficialController[] controllers =
            Object.FindObjectsByType<ProgramOfficialController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
        for (int i = 0; i < controllers.Length; i++)
        {
            ProgramOfficialController candidate = controllers[i];
            if (candidate != null && candidate.gameObject.activeInHierarchy)
            {
                found = candidate;
                break;
            }
        }

        SiteFontProfileSO foundProfile =
            found != null ? found.FontProfile : null;
        if (!force
            && found == controller
            && foundProfile == sourceProfile)
        {
            return;
        }

        if (workingCopyDirty && !ResolveUnsavedChanges())
            return;

        ReleaseWorkingCopy();
        controller = found;
        sourceProfile = foundProfile;
        CreateWorkingCopy();
    }

    private void CreateWorkingCopy()
    {
        if (sourceProfile == null)
            return;

        workingProfile = Instantiate(sourceProfile);
        workingProfile.name = sourceProfile.name + " (Working Copy)";
        workingProfile.hideFlags =
            HideFlags.HideInHierarchy | HideFlags.DontSave;
        serializedWorkingProfile = new SerializedObject(workingProfile);
        workingCopyDirty = false;
        originalComparison = false;
        titleContent = new GUIContent("Site Font LookDev");
        controller?.SetRuntimeFontProfile(workingProfile);
    }

    private void ReloadWorkingCopy()
    {
        if (sourceProfile == null)
            return;

        ReleaseWorkingCopy();
        CreateWorkingCopy();
    }

    private void ResetTargetsToSourceFonts()
    {
        if (workingProfile == null || originalComparison)
            return;

        workingProfile.ResetTargetsToSourceFonts();
        serializedWorkingProfile.Update();
        MarkDirtyAndPreview();
    }

    private void MarkDirtyAndPreview()
    {
        workingCopyDirty = true;
        titleContent = new GUIContent("Site Font LookDev *");
        controller?.SetRuntimeFontProfile(workingProfile);
    }

    private void SaveWorkingCopy()
    {
        if (sourceProfile == null || workingProfile == null)
            return;

        if (workingProfile.RegularFont == null)
        {
            EditorUtility.DisplayDialog(
                "일반 폰트 필요",
                "프로필과 프리팹을 저장하려면 일반 폰트를 지정해주세요.",
                "확인");
            return;
        }

        try
        {
            NineOctoFontPrefabBaker.Result result =
                NineOctoFontPrefabBaker.Apply(
                    sourceProfile,
                    workingProfile);
            workingProfile.RecordBakedTargets();

            Undo.RecordObject(sourceProfile, "Save Site Font Profile");
            EditorUtility.CopySerializedManagedFieldsOnly(
                workingProfile,
                sourceProfile);
            EditorUtility.SetDirty(sourceProfile);
            AssetDatabase.SaveAssets();

            lastPrefabApplySummary =
                $"{result.PrefabCount}개 프리팹의 TMP 텍스트 " +
                $"{result.TextCount}개를 검사하고 " +
                $"{result.ChangedTextCount}개를 변경했습니다.";
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(
                "NineOcto 폰트 저장 실패",
                exception.Message,
                "확인");
            return;
        }

        workingCopyDirty = false;
        titleContent = new GUIContent("Site Font LookDev");
        controller?.SetRuntimeFontProfile(workingProfile);
    }

    private bool ResolveUnsavedChanges()
    {
        if (!workingCopyDirty)
            return true;

        bool save = EditorUtility.DisplayDialog(
            "저장되지 않은 사이트 폰트 변경",
            "Site Font LookDev 프로필에 저장되지 않은 변경이 있습니다.",
            "저장",
            "폐기");

        if (save)
            SaveWorkingCopy();
        else
            workingCopyDirty = false;

        return true;
    }

    private void ReleaseWorkingCopy()
    {
        if (controller != null)
            controller.ClearRuntimeFontProfile();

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
            FindController(true);
        }
    }
}

[CustomEditor(typeof(SiteFontProfileSO))]
public sealed class SiteFontProfileSOEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        SiteFontProfileSO profile = (SiteFontProfileSO)target;
        if (GUILayout.Button("표시 폰트를 원본 폰트로 초기화"))
        {
            Undo.RecordObject(profile, "Reset Site Font Targets");
            profile.ResetTargetsToSourceFonts();
            EditorUtility.SetDirty(profile);
        }

        EditorGUILayout.Space();
        if (!GUILayout.Button("현재 설정을 NineOcto 프리팹에 적용"))
            return;

        try
        {
            NineOctoFontPrefabBaker.Result result =
                NineOctoFontPrefabBaker.Apply(profile, profile);
            profile.RecordBakedTargets();
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            Debug.Log(
                $"NineOcto font prefab apply: " +
                $"{result.ChangedTextCount}/{result.TextCount} TMP texts " +
                $"in {result.PrefabCount} prefabs.");
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(
                "NineOcto 폰트 적용 실패",
                exception.Message,
                "확인");
        }
    }
}
#endif
