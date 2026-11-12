#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public sealed class ProgramReportDataEditorWindow : EditorWindow
{
    private const int ContentPage = -2;
    private const int SubmissionPage = -1;
    private const float NavigationWidth = 230f;
    private const float WindowLayoutPadding = 18f;
    private const float EditorPanelInnerPadding = 30f;
    private static readonly Vector2 PracticalWindowMaxSize =
        new Vector2(100000f, 100000f);

    [SerializeField] private ProgramReportData report;
    [SerializeField] private int selectedPage = ContentPage;
    [SerializeField] private bool showPasteImporter;
    [SerializeField] private Locale pasteTargetLocale;
    [SerializeField, TextArea(8, 24)] private string pastedReportSource = string.Empty;

    private SerializedObject serializedReport;
    private Vector2 navigationScroll;
    private Vector2 editorScroll;
    private Vector2 bodyTextScroll;
    private float editorContentWidth = 600f;
    private GUIStyle wrappedTextAreaStyle;
    private List<ProgramReportEditorIssue> issues = new List<ProgramReportEditorIssue>();

    public static void Open(ProgramReportData target)
    {
        ProgramReportDataEditorWindow window = GetWindow<ProgramReportDataEditorWindow>();
        window.titleContent = new GUIContent("Report Editor");
        window.minSize = new Vector2(900f, 580f);
        window.maxSize = PracticalWindowMaxSize;
        window.Assign(target);
        window.Show();
        window.Focus();
    }

    [MenuItem("Window/Darkweb/Report Editor")]
    private static void OpenFromMenu()
    {
        Open(Selection.activeObject as ProgramReportData);
    }

    [OnOpenAsset]
    private static bool OnOpenAsset(int instanceId, int line)
    {
        if (EditorUtility.EntityIdToObject(instanceId) is not ProgramReportData target)
            return false;

        Open(target);
        return true;
    }

    private void OnEnable()
    {
        maxSize = PracticalWindowMaxSize;

        if (report != null)
            Assign(report);
    }

    private void OnSelectionChange()
    {
        if (Selection.activeObject is ProgramReportData selected && selected != report)
            Assign(selected);
    }

    private void Assign(ProgramReportData target)
    {
        report = target;
        serializedReport = report != null ? new SerializedObject(report) : null;
        selectedPage = ContentPage;
        RefreshValidation();
        Repaint();
    }

    private void OnGUI()
    {
        DrawToolbar();
        if (report == null || serializedReport == null)
        {
            EditorGUILayout.HelpBox(
                "Project 창에서 ProgramReportData 에셋을 더블클릭하거나 위 Object 필드에 지정하세요.",
                MessageType.Info);
            return;
        }

        serializedReport.UpdateIfRequiredOrScript();
        DrawValidationSummary();

        EditorGUI.BeginChangeCheck();
        using (new EditorGUILayout.HorizontalScope())
        {
            DrawNavigation();
            DrawSelectedPage();
        }

        if (EditorGUI.EndChangeCheck())
        {
            serializedReport.ApplyModifiedProperties();
            EditorUtility.SetDirty(report);
            RefreshValidation();
        }
    }

    private void DrawToolbar()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            EditorGUI.BeginChangeCheck();
            ProgramReportData selected = (ProgramReportData)EditorGUILayout.ObjectField(
                report,
                typeof(ProgramReportData),
                false,
                GUILayout.MinWidth(280f));
            if (EditorGUI.EndChangeCheck())
                Assign(selected);

            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(report == null))
            {
                if (GUILayout.Button("Validate", EditorStyles.toolbarButton))
                    RefreshValidation();
                if (GUILayout.Button("Save", EditorStyles.toolbarButton))
                {
                    serializedReport?.ApplyModifiedProperties();
                    AssetDatabase.SaveAssetIfDirty(report);
                    RefreshValidation();
                }
                if (GUILayout.Button("Ping", EditorStyles.toolbarButton))
                    EditorGUIUtility.PingObject(report);
            }
        }
    }

    private void DrawValidationSummary()
    {
        if (issues.Count == 0)
        {
            EditorGUILayout.HelpBox("현재 에셋에서 구조 또는 로컬라이징 문제를 찾지 못했습니다.", MessageType.Info);
            return;
        }

        int errorCount = 0;
        for (int i = 0; i < issues.Count; i++)
        {
            if (issues[i].IsError)
                errorCount++;
        }

        int warningCount = issues.Count - errorCount;
        string summary = $"검증 결과: 오류 {errorCount}, 경고 {warningCount}";
        int shown = Mathf.Min(4, issues.Count);
        for (int i = 0; i < shown; i++)
            summary += $"\n• {issues[i].Message}";
        if (issues.Count > shown)
            summary += $"\n• 그 외 {issues.Count - shown}개 — Validation 페이지에서 확인";

        EditorGUILayout.HelpBox(
            summary,
            errorCount > 0 ? MessageType.Error : MessageType.Warning);
    }

    private void DrawNavigation()
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(NavigationWidth)))
        {
            GUILayout.Label("REPORT", EditorStyles.boldLabel);
            DrawNavigationButton("문서 및 로컬라이징", ContentPage);
            DrawNavigationButton("전송 후 동작", SubmissionPage);

            EditorGUILayout.Space(8f);
            GUILayout.Label("BLANKS", EditorStyles.boldLabel);
            navigationScroll = EditorGUILayout.BeginScrollView(navigationScroll);
            SerializedProperty blanks = serializedReport.FindProperty("blanks");
            for (int i = 0; i < blanks.arraySize; i++)
            {
                SerializedProperty blank = blanks.GetArrayElementAtIndex(i);
                string id = blank.FindPropertyRelative("blankId").stringValue;
                DrawNavigationButton(
                    string.IsNullOrWhiteSpace(id) ? $"Blank {i + 1}" : id,
                    i);
            }
            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("+ Blank 추가", GUILayout.Height(26f)))
            {
                int index = blanks.arraySize;
                blanks.InsertArrayElementAtIndex(index);
                ClearBlank(blanks.GetArrayElementAtIndex(index));
                selectedPage = index;
            }

            EditorGUILayout.Space(8f);
            if (GUILayout.Button($"Validation ({issues.Count})", GUILayout.Height(26f)))
                ShowValidationDialog();
        }
    }

    private void DrawNavigationButton(string label, int page)
    {
        GUIStyle style = selectedPage == page
            ? new GUIStyle(EditorStyles.miniButton) { fontStyle = FontStyle.Bold }
            : EditorStyles.miniButton;
        if (GUILayout.Button(label, style, GUILayout.Height(24f)))
        {
            selectedPage = page;
            GUI.FocusControl(null);
        }
    }

    private void DrawSelectedPage()
    {
        float panelWidth = Mathf.Max(
            320f,
            position.width - NavigationWidth - WindowLayoutPadding);
        float scrollWidth = Mathf.Max(300f, panelWidth - 8f);
        float contentWidth = Mathf.Max(
            280f,
            panelWidth - EditorPanelInnerPadding);
        editorContentWidth = contentWidth;

        using (new EditorGUILayout.VerticalScope(
                   EditorStyles.helpBox,
                   GUILayout.Width(panelWidth),
                   GUILayout.ExpandWidth(false)))
        {
            editorScroll.x = 0f;
            editorScroll = EditorGUILayout.BeginScrollView(
                editorScroll,
                false,
                false,
                GUIStyle.none,
                GUI.skin.verticalScrollbar,
                GUI.skin.scrollView,
                GUILayout.Width(scrollWidth),
                GUILayout.ExpandWidth(false));
            using (new EditorGUILayout.VerticalScope(
                       GUILayout.Width(contentWidth),
                       GUILayout.ExpandWidth(false)))
            {
                if (selectedPage == ContentPage)
                    DrawContentPage();
                else if (selectedPage == SubmissionPage)
                    DrawSubmissionPage();
                else
                    DrawBlankPage(selectedPage);
            }
            EditorGUILayout.EndScrollView();
            editorScroll.x = 0f;
        }
    }

    private void DrawContentPage()
    {
        GUILayout.Label("문서 기본 데이터", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(
            serializedReport.FindProperty("reportId"),
            new GUIContent("Report ID"),
            GUILayout.Width(editorContentWidth));
        EditorGUILayout.Space(4f);

        DrawPasteImporter();

        SerializedProperty title = serializedReport.FindProperty("title");
        SerializedProperty body = serializedReport.FindProperty("body");
        EditorGUILayout.LabelField("기본 언어 제목");
        title.stringValue = EditorGUILayout.TextField(
            title.stringValue,
            GUILayout.Width(editorContentWidth));
        EditorGUILayout.LabelField("기본 언어 본문");
        body.stringValue = DrawScrollableTextArea(
            body.stringValue,
            ref bodyTextScroll,
            editorContentWidth,
            260f);
        DrawMarkerHint(body.stringValue);

        EditorGUILayout.Space(12f);
        GUILayout.Label("언어별 문서", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Locale이 없거나 제목/본문이 비어 있으면 기본 언어 문자열로 대체됩니다. "
            + "번역 본문의 [[blank_id]]는 기본 본문과 동일하게 유지하세요.",
            MessageType.Info);

        SerializedProperty localizedReports = serializedReport.FindProperty("localizedReports");
        for (int i = 0; i < localizedReports.arraySize; i++)
        {
            SerializedProperty entry = localizedReports.GetArrayElementAtIndex(i);
            if (DrawLocalizedReport(entry, i))
            {
                localizedReports.DeleteArrayElementAtIndex(i);
                break;
            }
        }

        if (GUILayout.Button(
                "+ 언어 추가",
                GUILayout.Width(editorContentWidth),
                GUILayout.Height(28f)))
            ShowAddLocaleMenu(localizedReports, "locale", "title", "body");
    }

    private void DrawPasteImporter()
    {
        showPasteImporter = EditorGUILayout.Foldout(
            showPasteImporter,
            "본문 + 정답 붙여넣기 가져오기",
            true);
        if (!showPasteImporter)
            return;

        float fieldWidth = GetNestedContentWidth();
        using (new EditorGUILayout.VerticalScope(
                   EditorStyles.helpBox,
                   GUILayout.Width(editorContentWidth),
                   GUILayout.ExpandWidth(false)))
        {
            EditorGUILayout.HelpBox(
                "[ _______ ]를 빈칸으로 인식하고 마지막 '정답/Answer/正解 — 답1 / 답2' 줄을 순서대로 연결합니다. "
                + "**굵게**는 <b>굵게</b>로 변환됩니다. 하나의 빈칸에 복수 정답을 넣으려면 | 로 구분하세요.",
                MessageType.Info);

            pasteTargetLocale = DrawPasteTargetLocalePopup(pasteTargetLocale, fieldWidth);
            pastedReportSource = EditorGUILayout.TextArea(
                pastedReportSource ?? string.Empty,
                GetWrappedTextAreaStyle(),
                GUILayout.Width(fieldWidth),
                GUILayout.Height(220f));

            bool parsed = ProgramReportPasteImporter.TryParse(
                pastedReportSource,
                out ProgramReportPasteImportResult result,
                out string error);
            string targetError = string.Empty;
            bool targetReady = parsed && CanApplyPasteImportToTarget(
                result,
                pasteTargetLocale,
                out targetError);
            if (!string.IsNullOrWhiteSpace(pastedReportSource))
            {
                EditorGUILayout.HelpBox(
                    targetReady
                        ? $"빈칸 {result.Answers.Count}개와 정답 {result.Answers.Count}개를 찾았습니다."
                        : parsed ? targetError : error,
                    targetReady ? MessageType.Info : MessageType.Error);
            }

            using (new EditorGUI.DisabledScope(!targetReady))
            {
                if (GUILayout.Button(
                        GetPasteApplyButtonLabel(pasteTargetLocale),
                        GUILayout.Width(fieldWidth),
                        GUILayout.Height(30f)))
                    ApplyPasteImport(result, pasteTargetLocale);
            }
        }

        EditorGUILayout.Space(8f);
    }

    private void ApplyPasteImport(ProgramReportPasteImportResult import, Locale targetLocale)
    {
        if (import == null || serializedReport == null)
            return;

        serializedReport.Update();
        SerializedProperty blanks = serializedReport.FindProperty("blanks");
        if (targetLocale != null)
        {
            ApplyLocalizedPasteImport(import, targetLocale, blanks);
            return;
        }

        bool preserveExisting = CanPreserveExistingBlanks(blanks, import.Answers.Count);
        if (blanks.arraySize > 0 && !preserveExisting)
        {
            bool confirmed = EditorUtility.DisplayDialog(
                "보고서 Blank 재생성",
                $"붙여넣기 빈칸은 {import.Answers.Count}개지만 현재 Blank는 {blanks.arraySize}개입니다.\n\n"
                + "현재 Blank와 언어별 정답, 교환 그룹을 삭제하고 blank_01부터 다시 만들까요?",
                "재생성",
                "취소");
            if (!confirmed)
                return;
        }

        Undo.RecordObject(report, "Import pasted report body and answers");
        string[] blankIds = new string[import.Answers.Count];
        if (preserveExisting)
        {
            for (int i = 0; i < blanks.arraySize; i++)
            {
                SerializedProperty blank = blanks.GetArrayElementAtIndex(i);
                blankIds[i] = blank.FindPropertyRelative("blankId").stringValue.Trim();
                SetStringArray(blank.FindPropertyRelative("answers"), import.Answers[i]);
            }
        }
        else
        {
            blanks.arraySize = 0;
            for (int i = 0; i < import.Answers.Count; i++)
            {
                blanks.InsertArrayElementAtIndex(i);
                SerializedProperty blank = blanks.GetArrayElementAtIndex(i);
                ClearBlank(blank);
                blankIds[i] = $"blank_{i + 1:00}";
                blank.FindPropertyRelative("blankId").stringValue = blankIds[i];
                SetStringArray(blank.FindPropertyRelative("answers"), import.Answers[i]);
            }
        }

        serializedReport.FindProperty("body").stringValue = import.BuildBody(blankIds);
        serializedReport.ApplyModifiedProperties();
        EditorUtility.SetDirty(report);
        RefreshValidation();
        GUI.FocusControl(null);
        Repaint();
    }

    private void ApplyLocalizedPasteImport(
        ProgramReportPasteImportResult import,
        Locale targetLocale,
        SerializedProperty blanks)
    {
        if (!CanApplyPasteImportToTarget(import, targetLocale, out string error))
        {
            EditorUtility.DisplayDialog("Locale 보고서 가져오기", error, "확인");
            return;
        }

        Undo.RecordObject(report, "Import localized report body and answers");
        string[] blankIds = new string[import.Answers.Count];
        for (int i = 0; i < blanks.arraySize; i++)
        {
            SerializedProperty blank = blanks.GetArrayElementAtIndex(i);
            blankIds[i] = blank.FindPropertyRelative("blankId").stringValue.Trim();
            SerializedProperty localizedAnswer = FindOrCreateLocaleEntry(
                blank.FindPropertyRelative("localizedAnswers"),
                targetLocale);
            SetStringArray(
                localizedAnswer.FindPropertyRelative("answers"),
                import.Answers[i]);
        }

        SerializedProperty localizedReport = FindOrCreateLocaleEntry(
            serializedReport.FindProperty("localizedReports"),
            targetLocale);
        localizedReport.FindPropertyRelative("body").stringValue = import.BuildBody(blankIds);

        serializedReport.ApplyModifiedProperties();
        EditorUtility.SetDirty(report);
        RefreshValidation();
        GUI.FocusControl(null);
        Repaint();
    }

    private bool CanApplyPasteImportToTarget(
        ProgramReportPasteImportResult import,
        Locale targetLocale,
        out string error)
    {
        error = string.Empty;
        if (import == null)
        {
            error = "가져올 보고서 데이터가 없습니다.";
            return false;
        }

        if (targetLocale == null)
            return true;

        SerializedProperty blanks = serializedReport?.FindProperty("blanks");
        if (blanks == null || !CanPreserveExistingBlanks(blanks, import.Answers.Count))
        {
            int existingCount = blanks?.arraySize ?? 0;
            error = $"Locale 번역은 기존 Blank 구조를 유지해야 합니다. "
                + $"기본 Blank {existingCount}개와 붙여넣기 빈칸 {import.Answers.Count}개의 개수 및 ID를 확인하세요.";
            return false;
        }

        return true;
    }

    private Locale DrawPasteTargetLocalePopup(Locale current, float width)
    {
        List<Locale> targets = new List<Locale> { null };
        string baseCode = GetLanguageCode(LocalizationSettings.ProjectLocale);
        if (baseCode.Length == 0)
            baseCode = "ko";

        List<string> labels = new List<string> { $"기본 언어 [{baseCode}]" };
        IReadOnlyList<Locale> projectLocales = LocalizationEditorSettings.GetLocales();
        for (int i = 0; i < projectLocales.Count; i++)
        {
            Locale locale = projectLocales[i];
            if (locale == null
                || string.Equals(
                    GetLanguageCode(locale),
                    baseCode,
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            targets.Add(locale);
            labels.Add($"{locale.LocaleName} [{locale.Identifier.Code}]");
        }

        int selectedIndex = 0;
        string currentCode = GetLanguageCode(current);
        for (int i = 1; i < targets.Count; i++)
        {
            if (string.Equals(
                GetLanguageCode(targets[i]),
                currentCode,
                StringComparison.OrdinalIgnoreCase))
            {
                selectedIndex = i;
                break;
            }
        }

        int nextIndex = EditorGUILayout.Popup(
            "적용 Locale",
            selectedIndex,
            labels.ToArray(),
            GUILayout.Width(width));
        return nextIndex >= 0 && nextIndex < targets.Count ? targets[nextIndex] : null;
    }

    private static string GetPasteApplyButtonLabel(Locale targetLocale)
    {
        return targetLocale == null
            ? "기본 본문과 정답에 적용"
            : $"{targetLocale.LocaleName} [{targetLocale.Identifier.Code}] 본문과 정답에 적용";
    }

    private static SerializedProperty FindOrCreateLocaleEntry(
        SerializedProperty array,
        Locale locale)
    {
        string targetCode = GetLanguageCode(locale);
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty candidate = array.GetArrayElementAtIndex(i);
            Locale candidateLocale = candidate.FindPropertyRelative("locale")
                .objectReferenceValue as Locale;
            if (string.Equals(
                GetLanguageCode(candidateLocale),
                targetCode,
                StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        int index = array.arraySize;
        array.InsertArrayElementAtIndex(index);
        SerializedProperty entry = array.GetArrayElementAtIndex(index);
        entry.FindPropertyRelative("locale").objectReferenceValue = locale;

        SerializedProperty title = entry.FindPropertyRelative("title");
        if (title != null)
            title.stringValue = string.Empty;
        SerializedProperty body = entry.FindPropertyRelative("body");
        if (body != null)
            body.stringValue = string.Empty;
        SerializedProperty answers = entry.FindPropertyRelative("answers");
        if (answers != null)
            answers.arraySize = 0;
        return entry;
    }

    private static bool CanPreserveExistingBlanks(SerializedProperty blanks, int importedCount)
    {
        if (blanks.arraySize != importedCount || importedCount == 0)
            return false;

        HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < blanks.arraySize; i++)
        {
            string id = blanks.GetArrayElementAtIndex(i)
                .FindPropertyRelative("blankId")
                .stringValue
                .Trim();
            if (id.Length == 0 || !ids.Add(id))
                return false;
        }

        return true;
    }

    private static void SetStringArray(
        SerializedProperty array,
        IReadOnlyList<string> values)
    {
        array.arraySize = values?.Count ?? 0;
        for (int i = 0; i < array.arraySize; i++)
            array.GetArrayElementAtIndex(i).stringValue = values[i] ?? string.Empty;
    }

    private float GetNestedContentWidth()
    {
        return Mathf.Max(240f, editorContentWidth - 12f);
    }

    private GUIStyle GetWrappedTextAreaStyle()
    {
        if (wrappedTextAreaStyle == null)
        {
            wrappedTextAreaStyle = new GUIStyle(EditorStyles.textArea)
            {
                wordWrap = true,
                stretchWidth = false
            };
        }

        return wrappedTextAreaStyle;
    }

    private string DrawScrollableTextArea(
        string value,
        ref Vector2 scrollPosition,
        float width,
        float height)
    {
        GUIStyle style = GetWrappedTextAreaStyle();
        string text = value ?? string.Empty;
        float textWidth = Mathf.Max(100f, width - 20f);
        float textHeight = Mathf.Max(
            height - 4f,
            style.CalcHeight(new GUIContent(text + "\n"), textWidth));

        scrollPosition.x = 0f;
        scrollPosition = EditorGUILayout.BeginScrollView(
            scrollPosition,
            false,
            true,
            GUIStyle.none,
            GUI.skin.verticalScrollbar,
            GUI.skin.scrollView,
            GUILayout.Width(width),
            GUILayout.Height(height));
        text = EditorGUILayout.TextArea(
            text,
            style,
            GUILayout.Width(textWidth),
            GUILayout.Height(textHeight));
        EditorGUILayout.EndScrollView();
        scrollPosition.x = 0f;
        return text;
    }

    private bool DrawLocalizedReport(SerializedProperty entry, int index)
    {
        SerializedProperty locale = entry.FindPropertyRelative("locale");
        SerializedProperty title = entry.FindPropertyRelative("title");
        SerializedProperty body = entry.FindPropertyRelative("body");
        string localeLabel = GetLocaleLabel(locale.objectReferenceValue as Locale, index);
        float fieldWidth = GetNestedContentWidth();

        using (new EditorGUILayout.VerticalScope(
                   EditorStyles.helpBox,
                   GUILayout.Width(editorContentWidth),
                   GUILayout.ExpandWidth(false)))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(
                    localeLabel,
                    EditorStyles.boldLabel,
                    GUILayout.MaxWidth(Mathf.Max(120f, fieldWidth - 64f)));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("삭제", GUILayout.Width(54f)))
                    return true;
            }

            EditorGUILayout.PropertyField(
                locale,
                new GUIContent("Locale"),
                GUILayout.Width(fieldWidth));
            EditorGUILayout.LabelField("제목");
            title.stringValue = EditorGUILayout.TextField(
                title.stringValue,
                GUILayout.Width(fieldWidth));
            EditorGUILayout.LabelField("본문");
        body.stringValue = EditorGUILayout.TextArea(
            body.stringValue,
            GetWrappedTextAreaStyle(),
            GUILayout.Width(fieldWidth),
            GUILayout.Height(190f));
            DrawMarkerHint(body.stringValue, fieldWidth);
        }

        return false;
    }

    private void DrawSubmissionPage()
    {
        GUILayout.Label("보고서 전송 후 동작", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "이 영역은 로컬라이징 문장이 아니라 보고서 제출 완료 후 실행할 게임 로직입니다.",
            MessageType.Info);
        EditorGUILayout.PropertyField(
            serializedReport.FindProperty("postTypingChatScenario"),
            GUILayout.Width(editorContentWidth));
        EditorGUILayout.PropertyField(
            serializedReport.FindProperty("postTypingChatDelay"),
            GUILayout.Width(editorContentWidth));
        EditorGUILayout.PropertyField(
            serializedReport.FindProperty("postTypingChatCompletion"),
            GUILayout.Width(editorContentWidth));
    }

    private void DrawBlankPage(int index)
    {
        SerializedProperty blanks = serializedReport.FindProperty("blanks");
        if (index < 0 || index >= blanks.arraySize)
        {
            selectedPage = ContentPage;
            return;
        }

        SerializedProperty blank = blanks.GetArrayElementAtIndex(index);
        SerializedProperty blankId = blank.FindPropertyRelative("blankId");
        GUILayout.Label(
            string.IsNullOrWhiteSpace(blankId.stringValue) ? $"Blank {index + 1}" : blankId.stringValue,
            EditorStyles.boldLabel);

        EditorGUILayout.PropertyField(
            blankId,
            new GUIContent("Blank ID"),
            GUILayout.Width(editorContentWidth));
        EditorGUILayout.HelpBox(
            "Blank ID는 모든 언어의 본문에서 동일해야 합니다. [[blank_id]] 안쪽은 번역하지 마세요.",
            MessageType.Info);

        FontStyle previousFoldoutHeaderStyle = EditorStyles.foldoutHeader.fontStyle;
        EditorStyles.foldoutHeader.fontStyle = FontStyle.Normal;
        EditorGUILayout.PropertyField(
            blank.FindPropertyRelative("answers"),
            new GUIContent("기본 언어 정답"),
            true,
            GUILayout.Width(editorContentWidth));

        EditorGUILayout.Space(10f);
        GUILayout.Label("언어별 정답");
        SerializedProperty localizedAnswers = blank.FindPropertyRelative("localizedAnswers");
        for (int i = 0; i < localizedAnswers.arraySize; i++)
        {
            SerializedProperty entry = localizedAnswers.GetArrayElementAtIndex(i);
            if (DrawLocalizedAnswer(entry, i))
            {
                localizedAnswers.DeleteArrayElementAtIndex(i);
                break;
            }
        }
        EditorStyles.foldoutHeader.fontStyle = previousFoldoutHeaderStyle;

        if (GUILayout.Button(
                "+ 언어별 정답 추가",
                GUILayout.Width(editorContentWidth),
                GUILayout.Height(26f)))
            ShowAddLocaleMenu(localizedAnswers, "locale", "answers");

        EditorGUILayout.Space(10f);
        EditorGUILayout.PropertyField(
            blank.FindPropertyRelative("interchangeableAnswerGroupId"),
            new GUIContent("교환 가능한 정답 그룹"),
            GUILayout.Width(editorContentWidth));

        EditorGUILayout.Space(16f);
        GUI.backgroundColor = new Color(1f, 0.65f, 0.65f);
        if (GUILayout.Button(
                "이 Blank 삭제",
                GUILayout.Width(editorContentWidth),
                GUILayout.Height(28f)))
        {
            if (EditorUtility.DisplayDialog(
                    "Blank 삭제",
                    $"'{blankId.stringValue}' Blank를 삭제할까요?",
                    "삭제",
                    "취소"))
            {
                blanks.DeleteArrayElementAtIndex(index);
                selectedPage = Mathf.Min(index, blanks.arraySize - 1);
                if (selectedPage < 0)
                    selectedPage = ContentPage;
            }
        }
        GUI.backgroundColor = Color.white;
    }

    private bool DrawLocalizedAnswer(SerializedProperty entry, int index)
    {
        SerializedProperty locale = entry.FindPropertyRelative("locale");
        float fieldWidth = GetNestedContentWidth();
        using (new EditorGUILayout.VerticalScope(
                   EditorStyles.helpBox,
                   GUILayout.Width(editorContentWidth),
                   GUILayout.ExpandWidth(false)))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(
                    GetLocaleLabel(locale.objectReferenceValue as Locale, index),
                    EditorStyles.label,
                    GUILayout.MaxWidth(Mathf.Max(120f, fieldWidth - 64f)));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("삭제", GUILayout.Width(54f)))
                    return true;
            }

            EditorGUILayout.PropertyField(
                locale,
                new GUIContent("Locale"),
                GUILayout.Width(fieldWidth));
            EditorGUILayout.PropertyField(
                entry.FindPropertyRelative("answers"),
                new GUIContent("정답"),
                true,
                GUILayout.Width(fieldWidth));
        }
        return false;
    }

    private void ShowAddLocaleMenu(
        SerializedProperty array,
        string localeField,
        params string[] clearedFields)
    {
        GenericMenu menu = new GenericMenu();
        string arrayPath = array.propertyPath;
        IReadOnlyList<Locale> locales = LocalizationEditorSettings.GetLocales();
        bool hasAvailableLocale = false;
        for (int i = 0; i < locales.Count; i++)
        {
            Locale locale = locales[i];
            if (locale == null || ContainsLocale(array, localeField, locale))
                continue;

            hasAvailableLocale = true;
            Locale captured = locale;
            menu.AddItem(
                new GUIContent(GetLocaleLabel(captured, i)),
                false,
                () => AddLocaleEntry(arrayPath, localeField, clearedFields, captured));
        }

        if (!hasAvailableLocale)
            menu.AddDisabledItem(new GUIContent("추가할 프로젝트 Locale이 없습니다"));
        menu.ShowAsContext();
    }

    private void AddLocaleEntry(
        string arrayPath,
        string localeField,
        string[] clearedFields,
        Locale locale)
    {
        if (serializedReport == null)
            return;

        serializedReport.Update();
        SerializedProperty array = serializedReport.FindProperty(arrayPath);
        int index = array.arraySize;
        array.InsertArrayElementAtIndex(index);
        SerializedProperty entry = array.GetArrayElementAtIndex(index);
        entry.FindPropertyRelative(localeField).objectReferenceValue = locale;

        for (int i = 0; i < clearedFields.Length; i++)
        {
            SerializedProperty property = entry.FindPropertyRelative(clearedFields[i]);
            if (property == null)
                continue;

            if (property.propertyType == SerializedPropertyType.String)
                property.stringValue = string.Empty;
            else if (property.isArray)
                property.arraySize = 0;
        }

        serializedReport.ApplyModifiedProperties();
        EditorUtility.SetDirty(report);
        RefreshValidation();
        Repaint();
    }

    private static bool ContainsLocale(SerializedProperty array, string localeField, Locale locale)
    {
        string code = GetLanguageCode(locale);
        for (int i = 0; i < array.arraySize; i++)
        {
            Locale existing = array.GetArrayElementAtIndex(i)
                .FindPropertyRelative(localeField)
                .objectReferenceValue as Locale;
            if (string.Equals(GetLanguageCode(existing), code, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void DrawMarkerHint(string body, float width = -1f)
    {
        HashSet<string> markers = ProgramReportEditorAudit.ExtractMarkers(body);
        EditorGUILayout.LabelField(
            markers.Count == 0 ? "Blank markers: 없음" : $"Blank markers: {string.Join(", ", markers)}",
            EditorStyles.wordWrappedMiniLabel,
            GUILayout.Width(width > 0f ? width : editorContentWidth));
    }

    private void RefreshValidation()
    {
        issues = report != null
            ? ProgramReportEditorAudit.Validate(report)
            : new List<ProgramReportEditorIssue>();
    }

    private void ShowValidationDialog()
    {
        RefreshValidation();
        string message = issues.Count == 0
            ? "현재 에셋에서 문제를 찾지 못했습니다."
            : string.Join("\n", issues.ConvertAll(issue => $"{(issue.IsError ? "[Error]" : "[Warning]")} {issue.Message}"));
        EditorUtility.DisplayDialog("Report Validation", message, "확인");
    }

    private static void ClearBlank(SerializedProperty blank)
    {
        blank.FindPropertyRelative("blankId").stringValue = string.Empty;
        blank.FindPropertyRelative("answers").arraySize = 0;
        blank.FindPropertyRelative("localizedAnswers").arraySize = 0;
        blank.FindPropertyRelative("interchangeableAnswerGroupId").stringValue = string.Empty;
    }

    private static string GetLocaleLabel(Locale locale, int index)
    {
        return locale != null
            ? $"{locale.LocaleName} [{locale.Identifier.Code}]"
            : $"Locale {index + 1} (미지정)";
    }

    private static string GetLanguageCode(Locale locale)
    {
        string code = locale != null ? locale.Identifier.Code : string.Empty;
        if (string.IsNullOrWhiteSpace(code))
            return string.Empty;
        string normalized = code.Trim().Replace('_', '-');
        int separator = normalized.IndexOf('-');
        string languageCode = separator > 0
            ? normalized.Substring(0, separator)
            : normalized;
        return string.Equals(languageCode, "zh", StringComparison.OrdinalIgnoreCase)
            ? normalized
            : languageCode;
    }
}

internal sealed class ProgramReportPasteImportResult
{
    private static readonly Regex GeneratedMarkerPattern =
        new Regex(@"\[\[blank_(\d+)\]\]", RegexOptions.Compiled);

    public ProgramReportPasteImportResult(
        string body,
        IReadOnlyList<IReadOnlyList<string>> answers)
    {
        Body = body ?? string.Empty;
        Answers = answers ?? Array.Empty<IReadOnlyList<string>>();
    }

    public string Body { get; }
    public IReadOnlyList<IReadOnlyList<string>> Answers { get; }

    public string BuildBody(IReadOnlyList<string> blankIds)
    {
        if (blankIds == null || blankIds.Count != Answers.Count)
            throw new ArgumentException("Blank ID count must match imported answer count.");

        return GeneratedMarkerPattern.Replace(Body, match =>
        {
            if (!int.TryParse(match.Groups[1].Value, out int oneBasedIndex))
                return match.Value;

            int index = oneBasedIndex - 1;
            return index >= 0 && index < blankIds.Count
                ? $"[[{blankIds[index]}]]"
                : match.Value;
        });
    }
}

internal static class ProgramReportPasteImporter
{
    private static readonly Regex AnswerLinePattern = new Regex(
        @"^\s*(?:\*\*)?(?:정답|Answer|正解)(?:\*\*)?\s*(?:—|–|-|:)\s*(.+?)\s*$",
        RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.IgnoreCase);
    private static readonly Regex BlankPattern = new Regex(
        @"\[\s*(?:\\?_\s*)+\]",
        RegexOptions.Compiled);
    private static readonly Regex MarkdownHeadingPattern = new Regex(
        @"^[ \t]{0,3}#{1,6}[ \t]+(.+?)[ \t]*#*[ \t]*$",
        RegexOptions.Compiled | RegexOptions.Multiline);
    private static readonly Regex MarkdownBoldPattern = new Regex(
        @"\*\*([^\r\n]+?)\*\*",
        RegexOptions.Compiled);

    public static bool TryParse(
        string source,
        out ProgramReportPasteImportResult result,
        out string error)
    {
        result = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(source))
        {
            error = "붙여넣은 내용이 없습니다.";
            return false;
        }

        string normalized = source.Replace("\r\n", "\n").Replace('\r', '\n');
        MatchCollection answerMatches = AnswerLinePattern.Matches(normalized);
        if (answerMatches.Count == 0)
        {
            error = "마지막에 '정답/Answer/正解 — 답1 / 답2' 형식의 줄이 필요합니다.";
            return false;
        }

        Match answerLine = answerMatches[answerMatches.Count - 1];
        string body = normalized.Remove(answerLine.Index, answerLine.Length).Trim();
        MatchCollection blanks = BlankPattern.Matches(body);
        if (blanks.Count == 0)
        {
            error = "[ _______ ] 형식의 빈칸을 찾지 못했습니다.";
            return false;
        }

        string[] answerGroups = answerLine.Groups[1].Value.Split('/');
        if (answerGroups.Length != blanks.Count)
        {
            error = $"빈칸은 {blanks.Count}개지만 '/'로 구분된 정답은 {answerGroups.Length}개입니다.";
            return false;
        }

        List<IReadOnlyList<string>> answers = new List<IReadOnlyList<string>>(answerGroups.Length);
        for (int i = 0; i < answerGroups.Length; i++)
        {
            string[] candidates = answerGroups[i].Split('|');
            List<string> validCandidates = new List<string>(candidates.Length);
            for (int candidateIndex = 0; candidateIndex < candidates.Length; candidateIndex++)
            {
                string candidate = candidates[candidateIndex].Trim();
                if (candidate.Length > 0)
                    validCandidates.Add(candidate);
            }

            if (validCandidates.Count == 0)
            {
                error = $"{i + 1}번째 빈칸의 정답이 비어 있습니다.";
                return false;
            }

            answers.Add(validCandidates);
        }

        int blankIndex = 0;
        body = BlankPattern.Replace(body, _ => $"[[blank_{++blankIndex:00}]]");
        body = MarkdownHeadingPattern.Replace(body, ConvertMarkdownHeading);
        body = MarkdownBoldPattern.Replace(body, "<b>$1</b>");
        result = new ProgramReportPasteImportResult(body, answers);
        return true;
    }

    private static string ConvertMarkdownHeading(Match match)
    {
        string heading = match.Groups[1].Value.Trim();
        if (heading.Length >= 4
            && heading.StartsWith("**", StringComparison.Ordinal)
            && heading.EndsWith("**", StringComparison.Ordinal))
        {
            heading = heading.Substring(2, heading.Length - 4).Trim();
        }

        return $"<b>{heading}</b>";
    }
}

[CustomEditor(typeof(ProgramReportData))]
public sealed class ProgramReportDataInspector : Editor
{
    public override void OnInspectorGUI()
    {
        if (GUILayout.Button("Report Editor에서 열기", GUILayout.Height(30f)))
            ProgramReportDataEditorWindow.Open((ProgramReportData)target);
        EditorGUILayout.Space(4f);
        DrawDefaultInspector();
    }
}

internal readonly struct ProgramReportEditorIssue
{
    public ProgramReportEditorIssue(bool isError, string message)
    {
        IsError = isError;
        Message = message;
    }

    public bool IsError { get; }
    public string Message { get; }
}

internal static class ProgramReportEditorAudit
{
    private static readonly Regex MarkerPattern =
        new Regex(@"\[\[([^\[\]]+)\]\]", RegexOptions.Compiled);

    public static List<ProgramReportEditorIssue> Validate(ProgramReportData report)
    {
        List<ProgramReportEditorIssue> result = new List<ProgramReportEditorIssue>();
        if (report == null)
            return result;

        SerializedObject serialized = new SerializedObject(report);
        serialized.Update();
        SerializedProperty reportId = serialized.FindProperty("reportId");
        SerializedProperty title = serialized.FindProperty("title");
        SerializedProperty body = serialized.FindProperty("body");
        SerializedProperty localizedReports = serialized.FindProperty("localizedReports");
        SerializedProperty blanks = serialized.FindProperty("blanks");

        if (string.IsNullOrWhiteSpace(reportId.stringValue))
            result.Add(Error("Report ID가 비어 있습니다."));
        if (string.IsNullOrWhiteSpace(title.stringValue))
            result.Add(Error("기본 언어 제목이 비어 있습니다."));
        if (string.IsNullOrWhiteSpace(body.stringValue))
            result.Add(Error("기본 언어 본문이 비어 있습니다."));

        HashSet<string> blankIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < blanks.arraySize; i++)
        {
            SerializedProperty blank = blanks.GetArrayElementAtIndex(i);
            string blankId = blank.FindPropertyRelative("blankId").stringValue.Trim();
            if (blankId.Length == 0)
                result.Add(Error($"Blank {i + 1}의 ID가 비어 있습니다."));
            else if (!blankIds.Add(blankId))
                result.Add(Error($"Blank ID '{blankId}'가 중복됩니다."));

            SerializedProperty answers = blank.FindPropertyRelative("answers");
            if (!HasAnswer(answers))
                result.Add(Error($"Blank '{blankId}'에 정답이 없습니다."));

            ValidateLocalizedAnswers(blank, blankId, result);
        }

        HashSet<string> defaultMarkers = ExtractMarkers(body.stringValue);
        ValidateMarkerDefinitions("기본 언어 본문", defaultMarkers, blankIds, result);

        HashSet<string> documentLocales = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < localizedReports.arraySize; i++)
        {
            SerializedProperty localized = localizedReports.GetArrayElementAtIndex(i);
            Locale locale = localized.FindPropertyRelative("locale").objectReferenceValue as Locale;
            string code = GetLanguageCode(locale);
            string label = code.Length > 0 ? code : $"항목 {i + 1}";
            if (locale == null)
                result.Add(Error($"언어별 문서 {i + 1}의 Locale이 지정되지 않았습니다."));
            else if (!documentLocales.Add(code))
                result.Add(Error($"언어별 문서 Locale '{code}'가 중복됩니다."));

            string localizedTitle = localized.FindPropertyRelative("title").stringValue;
            string localizedBody = localized.FindPropertyRelative("body").stringValue;
            if (string.IsNullOrWhiteSpace(localizedTitle))
                result.Add(Warning($"[{label}] 제목이 비어 있어 기본 언어로 표시됩니다."));
            if (string.IsNullOrWhiteSpace(localizedBody))
            {
                result.Add(Warning($"[{label}] 본문이 비어 있어 기본 언어로 표시됩니다."));
                continue;
            }

            HashSet<string> localizedMarkers = ExtractMarkers(localizedBody);
            ValidateMarkerDefinitions($"[{label}] 본문", localizedMarkers, blankIds, result);
            if (!defaultMarkers.SetEquals(localizedMarkers))
            {
                result.Add(Error(
                    $"[{label}] 본문의 [[blank_id]] 구성이 기본 언어와 다릅니다. "
                    + $"기본: {JoinMarkers(defaultMarkers)} / 번역: {JoinMarkers(localizedMarkers)}"));
            }
        }

        ValidateAnswerCoverage(blanks, documentLocales, result);

        string baseCode = GetLanguageCode(LocalizationSettings.ProjectLocale);
        if (baseCode.Length == 0)
            baseCode = "ko";

        IReadOnlyList<Locale> projectLocales = LocalizationEditorSettings.GetLocales();
        for (int i = 0; i < projectLocales.Count; i++)
        {
            string code = GetLanguageCode(projectLocales[i]);
            if (code.Length == 0 || string.Equals(code, baseCode, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!documentLocales.Contains(code))
                result.Add(Warning($"프로젝트 Locale '{code}'의 제목/본문이 없어 기본 언어로 표시됩니다."));
        }

        return result;
    }

    private static void ValidateAnswerCoverage(
        SerializedProperty blanks,
        HashSet<string> documentLocales,
        List<ProgramReportEditorIssue> result)
    {
        for (int blankIndex = 0; blankIndex < blanks.arraySize; blankIndex++)
        {
            SerializedProperty blank = blanks.GetArrayElementAtIndex(blankIndex);
            string blankId = blank.FindPropertyRelative("blankId").stringValue.Trim();
            SerializedProperty localizedAnswers = blank.FindPropertyRelative("localizedAnswers");
            HashSet<string> answerLocales = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < localizedAnswers.arraySize; i++)
            {
                Locale locale = localizedAnswers.GetArrayElementAtIndex(i)
                    .FindPropertyRelative("locale")
                    .objectReferenceValue as Locale;
                string code = GetLanguageCode(locale);
                if (code.Length > 0)
                    answerLocales.Add(code);
            }

            foreach (string localeCode in documentLocales)
            {
                if (!answerLocales.Contains(localeCode))
                {
                    result.Add(Warning(
                        $"Blank '{blankId}' [{localeCode}] 정답이 없어 기본 언어 정답으로 판정합니다. "
                        + "숫자·고유 코드처럼 언어와 무관한 정답이면 무시해도 됩니다."));
                }
            }

        }
    }

    public static HashSet<string> ExtractMarkers(string body)
    {
        HashSet<string> markers = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(body))
            return markers;
        MatchCollection matches = MarkerPattern.Matches(body);
        for (int i = 0; i < matches.Count; i++)
        {
            string id = matches[i].Groups[1].Value.Trim();
            if (id.Length > 0)
                markers.Add(id);
        }
        return markers;
    }

    private static void ValidateLocalizedAnswers(
        SerializedProperty blank,
        string blankId,
        List<ProgramReportEditorIssue> result)
    {
        SerializedProperty localizedAnswers = blank.FindPropertyRelative("localizedAnswers");
        HashSet<string> locales = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < localizedAnswers.arraySize; i++)
        {
            SerializedProperty localized = localizedAnswers.GetArrayElementAtIndex(i);
            Locale locale = localized.FindPropertyRelative("locale").objectReferenceValue as Locale;
            string code = GetLanguageCode(locale);
            if (locale == null)
                result.Add(Error($"Blank '{blankId}' 언어별 정답 {i + 1}의 Locale이 없습니다."));
            else if (!locales.Add(code))
                result.Add(Error($"Blank '{blankId}'의 Locale '{code}' 정답이 중복됩니다."));

            if (!HasAnswer(localized.FindPropertyRelative("answers")))
                result.Add(Warning($"Blank '{blankId}' [{code}] 정답이 비어 있어 기본 정답을 사용합니다."));
        }
    }

    private static bool HasAnswer(SerializedProperty answers)
    {
        if (answers == null || !answers.isArray)
            return false;

        for (int i = 0; i < answers.arraySize; i++)
        {
            if (!string.IsNullOrWhiteSpace(answers.GetArrayElementAtIndex(i).stringValue))
                return true;
        }

        return false;
    }

    private static void ValidateMarkerDefinitions(
        string context,
        HashSet<string> markers,
        HashSet<string> definitions,
        List<ProgramReportEditorIssue> result)
    {
        foreach (string marker in markers)
        {
            if (!definitions.Contains(marker))
                result.Add(Error($"{context}가 정의되지 않은 Blank '[[{marker}]]'를 사용합니다."));
        }
        foreach (string definition in definitions)
        {
            if (!markers.Contains(definition))
                result.Add(Error($"{context}에 Blank '[[{definition}]]'가 없습니다."));
        }
    }

    private static string JoinMarkers(HashSet<string> markers)
    {
        return markers.Count == 0 ? "없음" : string.Join(", ", markers);
    }

    private static string GetLanguageCode(Locale locale)
    {
        string code = locale != null ? locale.Identifier.Code : string.Empty;
        if (string.IsNullOrWhiteSpace(code))
            return string.Empty;
        string normalized = code.Trim().Replace('_', '-');
        int separator = normalized.IndexOf('-');
        string languageCode = separator > 0
            ? normalized.Substring(0, separator)
            : normalized;
        return string.Equals(languageCode, "zh", StringComparison.OrdinalIgnoreCase)
            ? normalized
            : languageCode;
    }

    private static ProgramReportEditorIssue Error(string message) =>
        new ProgramReportEditorIssue(true, message);

    private static ProgramReportEditorIssue Warning(string message) =>
        new ProgramReportEditorIssue(false, message);
}
#endif
