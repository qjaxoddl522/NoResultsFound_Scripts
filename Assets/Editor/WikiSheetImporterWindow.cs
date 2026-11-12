#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Networking;
using UnityEngine.Video;

[Serializable]
internal sealed class WikiLocaleSheetSource
{
    public Locale locale = null;
    public string sheetUrl = string.Empty;
}

[Serializable]
internal sealed class WikiLocaleSheetPreference
{
    public string localeGuid = string.Empty;
    public string localeCode = string.Empty;
    public string sheetUrl = string.Empty;
}

[Serializable]
internal sealed class WikiLocaleSheetPreferenceList
{
    public List<WikiLocaleSheetPreference> items = new List<WikiLocaleSheetPreference>();
}

public sealed class WikiSheetImporterWindow : EditorWindow
{
    private const string MenuPath = "Tools/Importer/Wiki";
    private const string DefaultDatabasePath = "Assets/Data/Browser/Wiki/WikiDatabase.asset";
    private const string DefaultOutputFolderPath = "Assets/Data/Browser/Wiki";
    private const string DatabasePathPrefsKey = "Wiki.SheetImporter.DatabasePath";
    private const string OutputFolderPathPrefsKey = "Wiki.SheetImporter.OutputFolderPath";
    private const string LocaleSheetsPrefsKey = "Wiki.SheetImporter.LocaleSheets";
    private const string LegacyKoreanUrlPrefsKey = "Wiki.SheetImporter.KoreanUrl";
    private const string CommonUrlPrefsKey = "Wiki.SheetImporter.CommonUrl";

    [SerializeField] private WikiDatabaseSO database = null;
    [SerializeField] private DefaultAsset outputFolder = null;
    [SerializeField] private string commonSheetUrl = string.Empty;
    [SerializeField] private List<WikiLocaleSheetSource> localeSheets = new List<WikiLocaleSheetSource>();

    private Vector2 scrollPosition;
    private string reportText = "No import has run yet.";

    [MenuItem(MenuPath)]
    public static void Open()
    {
        WikiSheetImporterWindow window = GetWindow<WikiSheetImporterWindow>("Wiki Sheet Importer");
        window.minSize = new Vector2(600f, 470f);
        window.Show();
    }

    private void OnEnable()
    {
        string databasePath = EditorPrefs.GetString(DatabasePathPrefsKey, DefaultDatabasePath);
        database = AssetDatabase.LoadAssetAtPath<WikiDatabaseSO>(databasePath);
        if (database == null)
            database = AssetDatabase.LoadAssetAtPath<WikiDatabaseSO>(DefaultDatabasePath);

        string outputFolderPath = EditorPrefs.GetString(
            OutputFolderPathPrefsKey,
            DefaultOutputFolderPath);
        outputFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(outputFolderPath);
        if (outputFolder == null)
            outputFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(DefaultOutputFolderPath);

        commonSheetUrl = EditorPrefs.GetString(CommonUrlPrefsKey, commonSheetUrl ?? string.Empty);
        LoadLocaleSheetPrefs();
    }

    private void OnDisable()
    {
        SavePrefs();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Wiki Google Sheets Importer", EditorStyles.boldLabel);
        EditorGUILayout.Space(4f);
        EditorGUILayout.HelpBox(
            "공통 데이터 시트 열: ID, 사진 파일명, 동영상 파일명, 랜덤 등장\n"
            + "각 로케일 시트 열: ID, 이름, 태그, 내용, 사진 설명(선택), 참고자료\n"
            + "태그와 참고자료는 셀 안에서 줄바꿈으로 항목을 구분하세요. 태그의 #과 참고자료의 •는 입력하지 마세요.\n"
            + "내용에서 :::callout 줄과 ::: 줄 사이의 문장은 콜아웃으로 표시됩니다.\n\n"
            + "각 입력란에는 해당 탭의 공유 URL을 넣으세요. 시트는 링크로 CSV를 내려받을 수 있도록 공개되어 있어야 합니다.\n\n"
            + "선택한 출력 폴더는 다음에 Importer를 열 때도 유지됩니다. Import는 선택한 폴더의 기존 WikiEntrySO를 전부 삭제한 뒤 시트 데이터만 새로 생성합니다.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        database = (WikiDatabaseSO)EditorGUILayout.ObjectField(
            "Wiki Database",
            database,
            typeof(WikiDatabaseSO),
            false);

        DefaultAsset selectedOutputFolder = (DefaultAsset)EditorGUILayout.ObjectField(
            "Entry Output Folder",
            outputFolder,
            typeof(DefaultAsset),
            false);
        if (selectedOutputFolder != outputFolder)
        {
            string selectedPath = selectedOutputFolder != null
                ? AssetDatabase.GetAssetPath(selectedOutputFolder)
                : string.Empty;
            if (selectedOutputFolder == null || AssetDatabase.IsValidFolder(selectedPath))
            {
                outputFolder = selectedOutputFolder;
            }
            else
            {
                ShowNotification(new GUIContent("WikiEntrySO 출력 위치는 프로젝트 폴더여야 합니다."));
            }
        }

        string outputFolderPath = outputFolder != null
            ? AssetDatabase.GetAssetPath(outputFolder)
            : string.Empty;
        bool hasOutputFolder = AssetDatabase.IsValidFolder(outputFolderPath);
        if (!hasOutputFolder)
        {
            EditorGUILayout.HelpBox(
                "Entry Output Folder를 직접 선택해야 Validate 또는 Import를 실행할 수 있습니다.",
                MessageType.Warning);
        }

        EditorGUILayout.LabelField("Common Data Sheet URL", EditorStyles.boldLabel);
        commonSheetUrl = EditorGUILayout.TextArea(commonSheetUrl ?? string.Empty, GUILayout.MinHeight(42f));

        bool localeSheetsChanged = DrawLocaleSheets();

        if (EditorGUI.EndChangeCheck() || localeSheetsChanged)
            SavePrefs();

        EditorGUILayout.Space(6f);
        using (new EditorGUI.DisabledScope(!hasOutputFolder))
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Validate Only", GUILayout.Height(30f)))
                RunImport(true);

            if (GUILayout.Button("Import", GUILayout.Height(30f)))
                RunImport(false);
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Result", EditorStyles.boldLabel);
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        EditorGUILayout.TextArea(reportText, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private void SavePrefs()
    {
        string databasePath = database != null ? AssetDatabase.GetAssetPath(database) : string.Empty;
        if (!string.IsNullOrWhiteSpace(databasePath))
            EditorPrefs.SetString(DatabasePathPrefsKey, databasePath);

        string outputFolderPath = outputFolder != null
            ? AssetDatabase.GetAssetPath(outputFolder)
            : string.Empty;
        EditorPrefs.SetString(OutputFolderPathPrefsKey, outputFolderPath);

        EditorPrefs.SetString(CommonUrlPrefsKey, (commonSheetUrl ?? string.Empty).Trim());
        WikiLocaleSheetPreferenceList preferences = new WikiLocaleSheetPreferenceList();
        if (localeSheets != null)
        {
            for (int i = 0; i < localeSheets.Count; i++)
            {
                WikiLocaleSheetSource source = localeSheets[i];
                Locale locale = source != null ? source.locale : null;
                string localePath = locale != null ? AssetDatabase.GetAssetPath(locale) : string.Empty;
                preferences.items.Add(
                    new WikiLocaleSheetPreference
                    {
                        localeGuid = string.IsNullOrEmpty(localePath)
                            ? string.Empty
                            : AssetDatabase.AssetPathToGUID(localePath),
                        localeCode = GetLocaleCode(locale),
                        sheetUrl = source != null ? source.sheetUrl ?? string.Empty : string.Empty
                    });
            }
        }

        EditorPrefs.SetString(LocaleSheetsPrefsKey, JsonUtility.ToJson(preferences));
    }

    private void RunImport(bool validateOnly)
    {
        SavePrefs();
        WikiSheetImportReport report = new WikiSheetImportReport(validateOnly);

        if (database == null)
            report.AddError("Wiki Database가 지정되지 않았습니다.");
        string outputFolderPath = outputFolder != null ? AssetDatabase.GetAssetPath(outputFolder) : string.Empty;
        if (!AssetDatabase.IsValidFolder(outputFolderPath))
            report.AddError("WikiEntrySO를 생성할 출력 폴더가 지정되지 않았습니다.");
        if (string.IsNullOrWhiteSpace(commonSheetUrl))
            report.AddError("공통 데이터 시트 URL이 비어 있습니다.");
        ValidateLocaleSheetSources(report);

        if (report.HasErrors)
        {
            reportText = report.BuildText();
            return;
        }

        try
        {
            WikiCsvTable commonTable = DownloadTable(commonSheetUrl, "Common data sheet");
            List<WikiLocaleSheetTable> localeTables = new List<WikiLocaleSheetTable>();
            for (int i = 0; i < localeSheets.Count; i++)
            {
                WikiLocaleSheetSource source = localeSheets[i];
                string localeLabel = GetLocaleLabel(source.locale);
                localeTables.Add(
                    new WikiLocaleSheetTable
                    {
                        Locale = source.locale,
                        Table = DownloadTable(source.sheetUrl, $"{localeLabel} locale sheet")
                    });
            }

            List<WikiSheetImportRow> rows = WikiSheetRowMapper.Map(commonTable, localeTables, report);
            WikiSheetAssetUpserter.Prepare(database, rows, report);

            if (report.HasErrors)
            {
                report.AddInfo("검증 오류가 있어 에셋을 변경하지 않았습니다.");
            }
            else if (validateOnly)
            {
                report.AddInfo("검증만 완료했습니다. 에셋은 변경하지 않았습니다.");
            }
            else
            {
                WikiSheetAssetUpserter.Apply(database, outputFolderPath, rows, report);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                report.AddInfo("Wiki 시트 임포트를 완료했습니다.");
            }
        }
        catch (Exception exception)
        {
            report.AddError(exception.Message);
            Debug.LogException(exception);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            reportText = report.BuildText();
            Repaint();
        }
    }

    private static WikiCsvTable DownloadTable(string sheetUrl, string label)
    {
        string csvUrl = WikiGoogleSheetCsvUrl.ToCsvExportUrl(sheetUrl);
        string csvText = WikiSheetDownloader.DownloadCsv(csvUrl, label);
        return WikiCsvParser.Parse(csvText, label);
    }

    private bool DrawLocaleSheets()
    {
        localeSheets ??= new List<WikiLocaleSheetSource>();
        bool changed = false;

        EditorGUILayout.Space(6f);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("Locale Sheet URLs", EditorStyles.boldLabel);
            if (GUILayout.Button("+", GUILayout.Width(28f)))
            {
                localeSheets.Add(
                    new WikiLocaleSheetSource
                    {
                        locale = GetSuggestedLocale()
                    });
                changed = true;
            }
        }

        if (localeSheets.Count == 0)
        {
            EditorGUILayout.HelpBox("최소 하나의 로케일 시트가 필요합니다.", MessageType.Warning);
            return changed;
        }

        for (int i = 0; i < localeSheets.Count; i++)
        {
            WikiLocaleSheetSource source = localeSheets[i] ?? new WikiLocaleSheetSource();
            localeSheets[i] = source;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"Locale {i + 1}", GUILayout.Width(58f));
                    source.locale = DrawLocalePopup(source.locale);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("-", GUILayout.Width(28f)))
                    {
                        localeSheets.RemoveAt(i);
                        changed = true;
                        i--;
                        continue;
                    }
                }

                source.sheetUrl = EditorGUILayout.TextArea(
                    source.sheetUrl ?? string.Empty,
                    GUILayout.MinHeight(38f));
            }
        }

        return changed;
    }

    private void LoadLocaleSheetPrefs()
    {
        localeSheets = new List<WikiLocaleSheetSource>();
        string json = EditorPrefs.GetString(LocaleSheetsPrefsKey, string.Empty);
        if (!string.IsNullOrWhiteSpace(json))
        {
            WikiLocaleSheetPreferenceList saved =
                JsonUtility.FromJson<WikiLocaleSheetPreferenceList>(json);
            if (saved != null && saved.items != null)
            {
                for (int i = 0; i < saved.items.Count; i++)
                {
                    WikiLocaleSheetPreference preference = saved.items[i];
                    if (preference == null)
                        continue;

                    localeSheets.Add(
                        new WikiLocaleSheetSource
                        {
                            locale = ResolveLocale(preference.localeGuid, preference.localeCode),
                            sheetUrl = preference.sheetUrl ?? string.Empty
                        });
                }
            }
        }

        if (localeSheets.Count > 0)
            return;

        localeSheets.Add(
            new WikiLocaleSheetSource
            {
                locale = FindRegisteredLocale("ko"),
                sheetUrl = EditorPrefs.GetString(LegacyKoreanUrlPrefsKey, string.Empty)
            });
    }

    private void ValidateLocaleSheetSources(WikiSheetImportReport report)
    {
        if (localeSheets == null || localeSheets.Count == 0)
        {
            report.AddError("최소 하나의 로케일 시트가 필요합니다.");
            return;
        }

        HashSet<Locale> selectedLocales = new HashSet<Locale>();
        IReadOnlyList<Locale> registeredLocales = LocalizationEditorSettings.GetLocales();
        for (int i = 0; i < localeSheets.Count; i++)
        {
            WikiLocaleSheetSource source = localeSheets[i];
            Locale locale = source != null ? source.locale : null;
            string localeLabel = GetLocaleLabel(locale);
            if (locale == null)
                report.AddError($"Locale {i + 1}: Locale이 선택되지 않았습니다.");
            else if (!ContainsLocale(registeredLocales, locale))
                report.AddError($"Locale {i + 1}: '{localeLabel}'은 프로젝트에 등록된 Locale이 아닙니다.");
            else if (!selectedLocales.Add(locale))
                report.AddError($"Locale {i + 1}: 중복 Locale '{localeLabel}'입니다.");

            if (source == null || string.IsNullOrWhiteSpace(source.sheetUrl))
                report.AddError($"Locale {i + 1} ({localeLabel}): 시트 URL이 비어 있습니다.");
        }
    }

    private Locale GetSuggestedLocale()
    {
        HashSet<Locale> existing = new HashSet<Locale>();
        for (int i = 0; i < localeSheets.Count; i++)
        {
            if (localeSheets[i] != null && localeSheets[i].locale != null)
                existing.Add(localeSheets[i].locale);
        }

        IReadOnlyList<Locale> registeredLocales = LocalizationEditorSettings.GetLocales();
        for (int i = 0; i < registeredLocales.Count; i++)
        {
            Locale locale = registeredLocales[i];
            if (locale != null && !existing.Contains(locale))
                return locale;
        }

        return null;
    }

    private static Locale DrawLocalePopup(Locale selectedLocale)
    {
        IReadOnlyList<Locale> registeredLocales = LocalizationEditorSettings.GetLocales();
        string[] labels = new string[registeredLocales.Count + 1];
        labels[0] = "None";
        int selectedIndex = 0;
        for (int i = 0; i < registeredLocales.Count; i++)
        {
            Locale locale = registeredLocales[i];
            labels[i + 1] = GetLocaleLabel(locale);
            if (locale == selectedLocale)
                selectedIndex = i + 1;
        }

        int nextIndex = EditorGUILayout.Popup(
            selectedIndex,
            labels,
            GUILayout.MinWidth(180f));
        return nextIndex > 0 ? registeredLocales[nextIndex - 1] : null;
    }

    private static Locale ResolveLocale(string localeGuid, string legacyLocaleCode)
    {
        if (!string.IsNullOrWhiteSpace(localeGuid))
        {
            string path = AssetDatabase.GUIDToAssetPath(localeGuid);
            Locale locale = AssetDatabase.LoadAssetAtPath<Locale>(path);
            if (locale != null)
                return locale;
        }

        return FindRegisteredLocale(legacyLocaleCode);
    }

    private static Locale FindRegisteredLocale(string localeCode)
    {
        string wanted = NormalizeLocaleCode(localeCode);
        IReadOnlyList<Locale> locales = LocalizationEditorSettings.GetLocales();
        for (int i = 0; i < locales.Count; i++)
        {
            Locale locale = locales[i];
            if (locale != null
                && string.Equals(GetLocaleCode(locale), wanted, StringComparison.OrdinalIgnoreCase))
            {
                return locale;
            }
        }

        return null;
    }

    private static bool ContainsLocale(IReadOnlyList<Locale> locales, Locale wanted)
    {
        if (locales == null || wanted == null)
            return false;

        for (int i = 0; i < locales.Count; i++)
        {
            if (locales[i] == wanted)
                return true;
        }

        return false;
    }

    private static string GetLocaleLabel(Locale locale)
    {
        return locale != null
            ? $"{locale.LocaleName} [{GetLocaleCode(locale)}]"
            : "None";
    }

    private static string GetLocaleCode(Locale locale)
    {
        return NormalizeLocaleCode(locale != null ? locale.Identifier.Code : string.Empty);
    }

    private static string NormalizeLocaleCode(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().Replace('_', '-');
    }
}

internal sealed class WikiSheetImportReport
{
    private readonly bool validateOnly;
    private readonly List<string> messages = new List<string>();

    public WikiSheetImportReport(bool validateOnly)
    {
        this.validateOnly = validateOnly;
    }

    public bool HasErrors { get; private set; }
    public int Created { get; set; }
    public int Updated { get; set; }

    public void AddInfo(string message)
    {
        messages.Add($"[Info] {message}");
    }

    public void AddWarning(string message)
    {
        messages.Add($"[Warning] {message}");
    }

    public void AddError(string message)
    {
        HasErrors = true;
        messages.Add($"[Error] {message}");
    }

    public string BuildText()
    {
        StringBuilder builder = new StringBuilder();
        builder.AppendLine(validateOnly ? "Wiki Sheet Validation" : "Wiki Sheet Import");
        builder.AppendLine($"Create: {Created}");
        builder.AppendLine($"Update: {Updated}");
        builder.AppendLine($"Errors: {(HasErrors ? "Yes" : "No")}");

        if (messages.Count > 0)
            builder.AppendLine();

        for (int i = 0; i < messages.Count; i++)
            builder.AppendLine(messages[i]);

        return builder.ToString().TrimEnd();
    }
}

internal sealed class WikiLocaleSheetTable
{
    public Locale Locale;
    public WikiCsvTable Table;
}

internal sealed class WikiSheetLocaleImportData
{
    public Locale Locale;
    public string EntryName = string.Empty;
    public string[] Tags = Array.Empty<string>();
    public string Content = string.Empty;
    public string ImageCaption = string.Empty;
    public string[] References = Array.Empty<string>();
}

internal sealed class WikiSheetImportRow
{
    public string EntryId = string.Empty;
    public int CommonSourceLineNumber;
    public string EntryName = string.Empty;
    public string Content = string.Empty;
    public string ImageCaption = string.Empty;
    public string[] References = Array.Empty<string>();
    public string[] Tags = Array.Empty<string>();
    public string ImageReference = string.Empty;
    public string VideoReference = string.Empty;
    public bool IncludeInRandomSelection;
    public Sprite Image;
    public VideoClip Video;
    public WikiEntrySO Target;
    public readonly List<WikiSheetLocaleImportData> Localizations =
        new List<WikiSheetLocaleImportData>();
}

internal static class WikiSheetRowMapper
{
    public static List<WikiSheetImportRow> Map(
        WikiCsvTable commonTable,
        List<WikiLocaleSheetTable> localeTables,
        WikiSheetImportReport report)
    {
        ValidateHeaders(commonTable, localeTables, report);
        List<WikiSheetImportRow> result = new List<WikiSheetImportRow>();
        if (report.HasErrors)
            return result;

        Dictionary<string, WikiSheetImportRow> entriesById =
            new Dictionary<string, WikiSheetImportRow>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < commonTable.Rows.Count; i++)
        {
            WikiCsvRow row = commonTable.Rows[i];
            string id = row.Get("ID").Trim();
            if (string.IsNullOrEmpty(id))
            {
                report.AddError($"Common data sheet row {row.SourceLineNumber}: ID가 비어 있습니다.");
                continue;
            }

            if (!IsValidId(id))
            {
                report.AddError(
                    $"Common data sheet row {row.SourceLineNumber}: ID '{id}'가 올바르지 않습니다. "
                    + "영문자, 숫자, '_', '-', '.'만 사용할 수 있습니다.");
                continue;
            }

            if (entriesById.ContainsKey(id))
            {
                report.AddError($"Common data sheet row {row.SourceLineNumber}: 중복 ID '{id}'입니다.");
                continue;
            }

            string randomText = row.Get("랜덤 등장", "Random", "Random Enabled").Trim();
            if (!TryParseBoolean(randomText, out bool includeInRandomSelection))
            {
                report.AddError(
                    $"Common data sheet row {row.SourceLineNumber}: 랜덤 등장 값 '{randomText}'을 해석할 수 없습니다. "
                    + "Y/N, TRUE/FALSE, 1/0을 사용하세요.");
                continue;
            }

            string imageReference = row.Get("사진 파일명", "Image", "Image File").Trim();
            string videoReference = row.Get(
                "동영상 파일명",
                "영상 파일명",
                "Video",
                "Video File",
                "Video Clip").Trim();
            if (!string.IsNullOrEmpty(imageReference) && !string.IsNullOrEmpty(videoReference))
            {
                report.AddError(
                    $"Common data sheet row {row.SourceLineNumber}: "
                    + "사진 파일명과 동영상 파일명은 동시에 입력할 수 없습니다.");
                continue;
            }

            WikiSheetImportRow mapped = new WikiSheetImportRow
            {
                EntryId = id,
                CommonSourceLineNumber = row.SourceLineNumber,
                ImageReference = imageReference,
                VideoReference = videoReference,
                IncludeInRandomSelection = includeInRandomSelection
            };
            result.Add(mapped);
            entriesById.Add(id, mapped);
        }

        for (int tableIndex = 0; tableIndex < localeTables.Count; tableIndex++)
        {
            WikiLocaleSheetTable localeTable = localeTables[tableIndex];
            Locale locale = localeTable.Locale;
            string localeCode = GetLocaleCode(locale);
            HashSet<string> localizedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < localeTable.Table.Rows.Count; i++)
            {
                WikiCsvRow row = localeTable.Table.Rows[i];
                string id = row.Get("ID").Trim();
                if (string.IsNullOrEmpty(id))
                {
                    report.AddError($"{localeCode} locale sheet row {row.SourceLineNumber}: ID가 비어 있습니다.");
                    continue;
                }

                if (!IsValidId(id))
                {
                    report.AddError(
                        $"{localeCode} locale sheet row {row.SourceLineNumber}: ID '{id}'가 올바르지 않습니다. "
                        + "영문자, 숫자, '_', '-', '.'만 사용할 수 있습니다.");
                    continue;
                }

                if (!localizedIds.Add(id))
                {
                    report.AddError(
                        $"{localeCode} locale sheet row {row.SourceLineNumber}: 중복 ID '{id}'입니다.");
                    continue;
                }

                if (!entriesById.TryGetValue(id, out WikiSheetImportRow entry))
                {
                    report.AddError(
                        $"{localeCode} locale sheet row {row.SourceLineNumber}: "
                        + $"공통 데이터 시트에서 ID '{id}'를 찾을 수 없습니다.");
                    continue;
                }

                string entryName = row.Get("이름", "Name").Trim();
                if (string.IsNullOrEmpty(entryName))
                {
                    report.AddError(
                        $"{localeCode} locale sheet row {row.SourceLineNumber}: '{id}'의 이름이 비어 있습니다.");
                    continue;
                }

                entry.Localizations.Add(
                    new WikiSheetLocaleImportData
                    {
                        Locale = locale,
                        EntryName = entryName,
                        Tags = ParseTags(row.Get("태그", "Tags")),
                        Content = NormalizeContent(row.Get("내용", "Content")),
                        ImageCaption = NormalizeContent(
                            row.Get("사진 설명", "Image Caption", "Caption")),
                        References = ParseReferences(row.Get("참고자료", "References", "Reference"))
                    });
            }

            for (int i = 0; i < result.Count; i++)
            {
                if (!localizedIds.Contains(result[i].EntryId))
                {
                    report.AddWarning(
                        $"{localeCode} locale sheet: ID '{result[i].EntryId}'의 번역 행이 없습니다. "
                        + "런타임에서는 기본 언어로 대체됩니다.");
                }
            }

            report.AddInfo(
                $"{localeCode} 로케일 시트 {localeTable.Table.Rows.Count}행을 읽었습니다.");
        }

        int skippedWithoutLocalization = 0;
        for (int i = result.Count - 1; i >= 0; i--)
        {
            WikiSheetImportRow entry = result[i];
            if (entry.Localizations.Count == 0)
            {
                report.AddWarning(
                    $"공통 데이터 ID '{entry.EntryId}'에 연결된 로케일 데이터가 없어 생성 대상에서 제외합니다.");
                result.RemoveAt(i);
                skippedWithoutLocalization++;
                continue;
            }

            WikiSheetLocaleImportData fallback = FindFallbackLocalization(entry.Localizations);
            entry.EntryName = fallback.EntryName;
            entry.Tags = fallback.Tags;
            entry.Content = fallback.Content;
            entry.ImageCaption = fallback.ImageCaption;
            entry.References = fallback.References;
        }

        if (skippedWithoutLocalization > 0)
        {
            report.AddInfo(
                $"로케일 데이터가 없는 공통 항목 {skippedWithoutLocalization}개를 건너뛰었습니다.");
        }

        if (result.Count == 0)
            report.AddError("공통 데이터와 로케일 데이터가 모두 갖춰진 Wiki 항목이 없습니다.");

        report.AddInfo($"공통 {commonTable.Rows.Count}행을 기준으로 {result.Count}개 항목을 결합했습니다.");
        return result;
    }

    private static void ValidateHeaders(
        WikiCsvTable commonTable,
        List<WikiLocaleSheetTable> localeTables,
        WikiSheetImportReport report)
    {
        if (!commonTable.HasHeader("ID"))
            report.AddError("Common data sheet에 'ID' 열이 없습니다.");
        if (!commonTable.HasAnyHeader("사진 파일명", "Image", "Image File"))
            report.AddError("Common data sheet에 '사진 파일명' 열이 없습니다.");
        if (!commonTable.HasAnyHeader(
                "동영상 파일명",
                "영상 파일명",
                "Video",
                "Video File",
                "Video Clip"))
        {
            report.AddError("Common data sheet에 '동영상 파일명' 열이 없습니다.");
        }
        if (!commonTable.HasAnyHeader("랜덤 등장", "Random", "Random Enabled"))
            report.AddError("Common data sheet에 '랜덤 등장' 열이 없습니다.");

        if (localeTables == null || localeTables.Count == 0)
        {
            report.AddError("로케일 시트가 없습니다.");
            return;
        }

        for (int i = 0; i < localeTables.Count; i++)
        {
            WikiLocaleSheetTable source = localeTables[i];
            if (source == null || source.Table == null)
            {
                report.AddError($"Locale {i + 1}: CSV 데이터가 없습니다.");
                continue;
            }

            string localeCode = GetLocaleCode(source.Locale);
            if (!source.Table.HasHeader("ID"))
                report.AddError($"{localeCode} locale sheet에 'ID' 열이 없습니다.");
            if (!source.Table.HasAnyHeader("이름", "Name"))
                report.AddError($"{localeCode} locale sheet에 '이름' 열이 없습니다.");
            if (!source.Table.HasAnyHeader("태그", "Tags"))
                report.AddError($"{localeCode} locale sheet에 '태그' 열이 없습니다.");
            if (!source.Table.HasAnyHeader("내용", "Content"))
                report.AddError($"{localeCode} locale sheet에 '내용' 열이 없습니다.");
            if (!source.Table.HasAnyHeader("참고자료", "References", "Reference"))
                report.AddError($"{localeCode} locale sheet에 '참고자료' 열이 없습니다.");
        }
    }

    private static bool IsValidId(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return false;

        for (int i = 0; i < id.Length; i++)
        {
            char c = id[i];
            if (c <= 127 && (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.'))
                continue;

            return false;
        }

        return true;
    }

    private static bool TryParseBoolean(string value, out bool result)
    {
        string normalized = (value ?? string.Empty).Trim().ToLowerInvariant();
        switch (normalized)
        {
            case "y":
            case "yes":
            case "true":
            case "1":
            case "예":
            case "ㅇ":
                result = true;
                return true;

            case "n":
            case "no":
            case "false":
            case "0":
            case "아니오":
            case "아니요":
            case "ㄴ":
            case "":
                result = false;
                return true;

            default:
                result = false;
                return false;
        }
    }

    private static string NormalizeContent(string value)
    {
        return (value ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
    }

    private static string[] ParseReferences(string value)
    {
        return WikiReferenceParser.Split(NormalizeContent(value)).ToArray();
    }

    private static string[] ParseTags(string value)
    {
        // New sheets use one markerless tag per line. Commas, semicolons, and '#'
        // remain supported so existing sheets continue to import unchanged.
        string[] candidates = (value ?? string.Empty).Split(
            new[] { ',', ';', '\n', '\r', '#' },
            StringSplitOptions.RemoveEmptyEntries);
        var tags = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < candidates.Length; i++)
        {
            string tag = candidates[i].Trim();
            if (tag.Length > 0 && seen.Add(tag))
                tags.Add(tag);
        }

        return tags.ToArray();
    }

    private static WikiSheetLocaleImportData FindFallbackLocalization(
        List<WikiSheetLocaleImportData> localizations)
    {
        for (int i = 0; i < localizations.Count; i++)
        {
            if (GetLanguageCode(GetLocaleCode(localizations[i].Locale)) == "ko")
                return localizations[i];
        }

        return localizations[0];
    }

    private static string GetLanguageCode(string localeCode)
    {
        string normalized = (localeCode ?? string.Empty).Trim().Replace('_', '-').ToLowerInvariant();
        int separatorIndex = normalized.IndexOf('-');
        return separatorIndex > 0 ? normalized.Substring(0, separatorIndex) : normalized;
    }

    private static string GetLocaleCode(Locale locale)
    {
        return locale != null ? locale.Identifier.Code : string.Empty;
    }
}

internal static class WikiSheetAssetUpserter
{
    private static readonly string[] SearchFolders = { "Assets" };

    public static void Prepare(
        WikiDatabaseSO database,
        List<WikiSheetImportRow> rows,
        WikiSheetImportReport report)
    {
        if (database == null || rows == null)
            return;

        Dictionary<string, List<Sprite>> spritesByKey = BuildSpriteLookup();
        Dictionary<string, List<VideoClip>> videosByKey = BuildVideoLookup();
        int requestedImageCount = 0;
        int resolvedImageCount = 0;
        int requestedVideoCount = 0;
        int resolvedVideoCount = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            WikiSheetImportRow row = rows[i];
            row.Target = null;

            bool hasImageReference = !string.IsNullOrWhiteSpace(row.ImageReference);
            if (hasImageReference)
                requestedImageCount++;

            if (!TryResolveSprite(row.ImageReference, spritesByKey, out Sprite image, out string imageError))
            {
                row.Image = null;
                report.AddError(
                    $"Common data sheet row {row.CommonSourceLineNumber}, ID '{row.EntryId}': {imageError}");
            }
            else
            {
                row.Image = image;
                if (hasImageReference && image != null)
                    resolvedImageCount++;
            }

            bool hasVideoReference = !string.IsNullOrWhiteSpace(row.VideoReference);
            if (hasVideoReference)
                requestedVideoCount++;

            if (!TryResolveVideoClip(
                    row.VideoReference,
                    videosByKey,
                    out VideoClip video,
                    out string videoError))
            {
                row.Video = null;
                report.AddError(
                    $"Common data sheet row {row.CommonSourceLineNumber}, ID '{row.EntryId}': {videoError}");
            }
            else
            {
                row.Video = video;
                if (hasVideoReference && video != null)
                    resolvedVideoCount++;
            }

            report.Created++;
        }

        report.AddInfo(
            $"이미지 파일명 지정 {requestedImageCount}건 중 {resolvedImageCount}건을 연결했습니다. "
            + "찾지 못했거나 여러 Sprite와 일치한 이미지 참조는 오류로 처리합니다.");
        report.AddInfo(
            $"동영상 파일명 지정 {requestedVideoCount}건 중 {resolvedVideoCount}건을 연결했습니다. "
            + "찾지 못했거나 여러 VideoClip과 일치한 동영상 참조는 오류로 처리합니다.");
    }

    public static void Apply(
        WikiDatabaseSO database,
        string outputFolder,
        List<WikiSheetImportRow> rows,
        WikiSheetImportReport report)
    {
        if (!AssetDatabase.IsValidFolder(outputFolder))
            throw new InvalidOperationException($"WikiEntrySO 출력 폴더가 올바르지 않습니다: '{outputFolder}'.");

        int deletedCount = 0;
        List<WikiEntrySO> importedEntries = new List<WikiEntrySO>(rows.Count);

        AssetDatabase.StartAssetEditing();
        try
        {
            deletedCount = DeleteExistingEntryAssets(outputFolder);
            for (int i = 0; i < rows.Count; i++)
            {
                WikiSheetImportRow row = rows[i];
                WikiEntrySO entry = ScriptableObject.CreateInstance<WikiEntrySO>();
                PopulateEntry(entry, row);

                string fileName = $"WikiEntry_{SanitizeFileName(row.EntryId)}.asset";
                string path = AssetDatabase.GenerateUniqueAssetPath($"{outputFolder}/{fileName}");
                AssetDatabase.CreateAsset(entry, path);
                EditorUtility.SetDirty(entry);

                row.Target = entry;
                importedEntries.Add(entry);
            }

            RebuildDatabase(database, importedEntries);
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        report.AddInfo(
            $"기존 WikiEntrySO {deletedCount}개를 삭제하고 "
            + $"시트 항목 {importedEntries.Count}개를 새로 생성했습니다.");
        report.AddInfo($"WikiEntrySO 출력 폴더: {outputFolder}");
    }

    private static void PopulateEntry(WikiEntrySO entry, WikiSheetImportRow row)
    {
        if (entry == null || row == null)
            throw new ArgumentNullException(entry == null ? nameof(entry) : nameof(row));

        SerializedObject serialized = new SerializedObject(entry);
        SetString(serialized, "entryId", row.EntryId);
        SetString(serialized, "entryName", row.EntryName);
        SetString(serialized, "content", row.Content);
        SetString(serialized, "imageCaption", row.ImageCaption);
        SetStringArray(serialized, "references", row.References);
        SetStringArray(serialized, "tags", row.Tags);
        SetLocalizedEntries(serialized, row.Localizations);
        SetBool(serialized, "includeInRandomSelection", row.IncludeInRandomSelection);
        SetObject(serialized, "entryImage", row.Image);
        SetObject(serialized, "entryVideo", row.Video);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static int DeleteExistingEntryAssets(string outputFolder)
    {
        int deletedCount = 0;
        string[] guids = AssetDatabase.FindAssets(
            "t:WikiEntrySO",
            new[] { outputFolder });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            WikiEntrySO entry = AssetDatabase.LoadAssetAtPath<WikiEntrySO>(path);
            if (entry == null)
                continue;

            if (!AssetDatabase.DeleteAsset(path))
                throw new InvalidOperationException($"기존 WikiEntrySO를 삭제하지 못했습니다: '{path}'.");

            deletedCount++;
        }

        return deletedCount;
    }

    private static bool TryResolveSprite(
        string reference,
        Dictionary<string, List<Sprite>> spritesByKey,
        out Sprite sprite,
        out string error)
    {
        sprite = null;
        error = string.Empty;
        string wanted = (reference ?? string.Empty).Trim().Replace('\\', '/');
        if (string.IsNullOrEmpty(wanted))
            return true;

        if (wanted.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
        {
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(wanted);
            if (sprite == null)
                sprite = FindSpriteInAssetPath(wanted, NormalizeAssetKey(wanted));

            if (sprite != null)
                return true;
        }

        string wantedKey = NormalizeAssetKey(wanted);
        if (!spritesByKey.TryGetValue(wantedKey, out List<Sprite> matches))
            matches = new List<Sprite>();

        if (matches.Count == 1)
        {
            sprite = matches[0];
            return true;
        }

        if (matches.Count <= 0)
        {
            error = $"사진 파일명 '{reference}'에 해당하는 Sprite를 찾을 수 없습니다.";
            return false;
        }

        StringBuilder builder = new StringBuilder();
        builder.Append($"사진 파일명 '{reference}'에 해당하는 Sprite가 여러 개입니다:");
        for (int i = 0; i < matches.Count; i++)
            builder.Append($" '{AssetDatabase.GetAssetPath(matches[i])}'");
        error = builder.ToString();
        return false;
    }

    private static bool TryResolveVideoClip(
        string reference,
        Dictionary<string, List<VideoClip>> videosByKey,
        out VideoClip video,
        out string error)
    {
        video = null;
        error = string.Empty;
        string wanted = (reference ?? string.Empty).Trim().Replace('\\', '/');
        if (string.IsNullOrEmpty(wanted))
            return true;

        if (wanted.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
        {
            video = AssetDatabase.LoadAssetAtPath<VideoClip>(wanted);
            if (video != null)
                return true;
        }

        string wantedKey = NormalizeAssetKey(wanted);
        if (!videosByKey.TryGetValue(wantedKey, out List<VideoClip> matches))
            matches = new List<VideoClip>();

        if (matches.Count == 1)
        {
            video = matches[0];
            return true;
        }

        if (matches.Count <= 0)
        {
            error = $"동영상 파일명 '{reference}'에 해당하는 VideoClip을 찾을 수 없습니다.";
            return false;
        }

        StringBuilder builder = new StringBuilder();
        builder.Append($"동영상 파일명 '{reference}'에 해당하는 VideoClip이 여러 개입니다:");
        for (int i = 0; i < matches.Count; i++)
            builder.Append($" '{AssetDatabase.GetAssetPath(matches[i])}'");
        error = builder.ToString();
        return false;
    }

    private static Dictionary<string, List<Sprite>> BuildSpriteLookup()
    {
        Dictionary<string, List<Sprite>> lookup =
            new Dictionary<string, List<Sprite>>(StringComparer.OrdinalIgnoreCase);
        string[] guids = AssetDatabase.FindAssets("t:Sprite", SearchFolders);
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int j = 0; j < assets.Length; j++)
            {
                if (!(assets[j] is Sprite candidate))
                    continue;

                string spriteKey = NormalizeAssetKey(candidate.name);
                string fileKey = NormalizeAssetKey(System.IO.Path.GetFileNameWithoutExtension(path));
                AddSpriteLookup(lookup, spriteKey, candidate);
                AddSpriteLookup(lookup, fileKey, candidate);
            }
        }

        return lookup;
    }

    private static Dictionary<string, List<VideoClip>> BuildVideoLookup()
    {
        Dictionary<string, List<VideoClip>> lookup =
            new Dictionary<string, List<VideoClip>>(StringComparer.OrdinalIgnoreCase);
        string[] guids = AssetDatabase.FindAssets("t:VideoClip", SearchFolders);
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            VideoClip candidate = AssetDatabase.LoadAssetAtPath<VideoClip>(path);
            if (candidate == null)
                continue;

            AddVideoLookup(lookup, NormalizeAssetKey(candidate.name), candidate);
            AddVideoLookup(
                lookup,
                NormalizeAssetKey(System.IO.Path.GetFileNameWithoutExtension(path)),
                candidate);
        }

        return lookup;
    }

    private static void AddSpriteLookup(
        Dictionary<string, List<Sprite>> lookup,
        string key,
        Sprite sprite)
    {
        if (string.IsNullOrEmpty(key) || sprite == null)
            return;

        if (!lookup.TryGetValue(key, out List<Sprite> matches))
        {
            matches = new List<Sprite>();
            lookup.Add(key, matches);
        }

        if (!matches.Contains(sprite))
            matches.Add(sprite);
    }

    private static void AddVideoLookup(
        Dictionary<string, List<VideoClip>> lookup,
        string key,
        VideoClip video)
    {
        if (string.IsNullOrEmpty(key) || video == null)
            return;

        if (!lookup.TryGetValue(key, out List<VideoClip> matches))
        {
            matches = new List<VideoClip>();
            lookup.Add(key, matches);
        }

        if (!matches.Contains(video))
            matches.Add(video);
    }

    private static Sprite FindSpriteInAssetPath(string path, string wantedKey)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite candidate && NormalizeAssetKey(candidate.name) == wantedKey)
                return candidate;
        }

        return null;
    }

    private static string NormalizeAssetKey(string value)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension((value ?? string.Empty).Trim());
        StringBuilder builder = new StringBuilder(name.Length);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsLetterOrDigit(c))
                builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    private static void RebuildDatabase(WikiDatabaseSO database, List<WikiEntrySO> importedEntries)
    {
        List<WikiEntrySO> ordered = new List<WikiEntrySO>();
        HashSet<WikiEntrySO> seen = new HashSet<WikiEntrySO>();

        for (int i = 0; i < importedEntries.Count; i++)
        {
            WikiEntrySO entry = importedEntries[i];
            if (entry != null && seen.Add(entry))
                ordered.Add(entry);
        }

        SerializedObject serialized = new SerializedObject(database);
        SerializedProperty entries = serialized.FindProperty("entries");
        entries.arraySize = ordered.Count;
        for (int i = 0; i < ordered.Count; i++)
            entries.GetArrayElementAtIndex(i).objectReferenceValue = ordered[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(database);
    }

    private static string SanitizeFileName(string value)
    {
        StringBuilder builder = new StringBuilder();
        string source = value ?? string.Empty;
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                builder.Append(c);
            else
                builder.Append('_');
        }

        return builder.Length > 0 ? builder.ToString() : "Entry";
    }

    private static void SetString(SerializedObject serialized, string propertyName, string value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.stringValue = value ?? string.Empty;
    }

    private static void SetStringArray(
        SerializedObject serialized,
        string propertyName,
        IReadOnlyList<string> values)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
            return;

        int count = values != null ? values.Count : 0;
        property.arraySize = count;
        for (int i = 0; i < count; i++)
            property.GetArrayElementAtIndex(i).stringValue = values[i] ?? string.Empty;
    }

    private static void SetLocalizedEntries(
        SerializedObject serialized,
        List<WikiSheetLocaleImportData> localizations)
    {
        SerializedProperty property = serialized.FindProperty("localizedEntries");
        if (property == null)
            return;

        int count = localizations != null ? localizations.Count : 0;
        property.arraySize = count;
        for (int i = 0; i < count; i++)
        {
            WikiSheetLocaleImportData source = localizations[i];
            SerializedProperty element = property.GetArrayElementAtIndex(i);
            SetRelativeObject(element, "locale", source.Locale);
            SetRelativeString(element, "entryName", source.EntryName);
            SetRelativeStringArray(element, "tags", source.Tags);
            SetRelativeString(element, "content", source.Content);
            SetRelativeString(element, "imageCaption", source.ImageCaption);
            SetRelativeStringArray(element, "references", source.References);
        }
    }

    private static void SetRelativeString(
        SerializedProperty parent,
        string propertyName,
        string value)
    {
        SerializedProperty property = parent.FindPropertyRelative(propertyName);
        if (property != null)
            property.stringValue = value ?? string.Empty;
    }

    private static void SetRelativeObject(
        SerializedProperty parent,
        string propertyName,
        UnityEngine.Object value)
    {
        SerializedProperty property = parent.FindPropertyRelative(propertyName);
        if (property != null)
            property.objectReferenceValue = value;
    }

    private static void SetRelativeStringArray(
        SerializedProperty parent,
        string propertyName,
        IReadOnlyList<string> values)
    {
        SerializedProperty property = parent.FindPropertyRelative(propertyName);
        if (property == null)
            return;

        int count = values != null ? values.Count : 0;
        property.arraySize = count;
        for (int i = 0; i < count; i++)
            property.GetArrayElementAtIndex(i).stringValue = values[i] ?? string.Empty;
    }

    private static void SetBool(SerializedObject serialized, string propertyName, bool value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.boolValue = value;
    }

    private static void SetObject(SerializedObject serialized, string propertyName, UnityEngine.Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.objectReferenceValue = value;
    }
}

internal static class WikiGoogleSheetCsvUrl
{
    public static string ToCsvExportUrl(string input)
    {
        string url = (input ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(url))
            return string.Empty;

        string lower = url.ToLowerInvariant();
        if (lower.Contains("output=csv")
            || lower.Contains("format=csv")
            || lower.Contains("out:csv")
            || lower.EndsWith(".csv", StringComparison.Ordinal))
        {
            return url;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
            return url;

        if (uri.Host.IndexOf("docs.google.com", StringComparison.OrdinalIgnoreCase) < 0
            || uri.AbsolutePath.IndexOf("/spreadsheets/d/", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return url;
        }

        string[] pathParts = uri.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        string spreadsheetId = string.Empty;
        for (int i = 0; i < pathParts.Length - 1; i++)
        {
            if (string.Equals(pathParts[i], "d", StringComparison.Ordinal))
            {
                spreadsheetId = pathParts[i + 1];
                break;
            }
        }

        if (string.IsNullOrEmpty(spreadsheetId))
            return url;

        string gid = ReadParameter(uri.Query, "gid");
        if (string.IsNullOrEmpty(gid))
            gid = ReadParameter(uri.Fragment, "gid");
        if (string.IsNullOrEmpty(gid))
            gid = "0";

        return $"https://docs.google.com/spreadsheets/d/{spreadsheetId}/export?format=csv&gid={gid}";
    }

    private static string ReadParameter(string source, string key)
    {
        if (string.IsNullOrEmpty(source))
            return string.Empty;

        string[] parts = source.TrimStart('?', '#').Split('&');
        for (int i = 0; i < parts.Length; i++)
        {
            int equalsIndex = parts[i].IndexOf('=');
            if (equalsIndex <= 0)
                continue;

            string name = Uri.UnescapeDataString(parts[i].Substring(0, equalsIndex));
            if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
                return Uri.UnescapeDataString(parts[i].Substring(equalsIndex + 1));
        }

        return string.Empty;
    }
}

internal static class WikiSheetDownloader
{
    private const double TimeoutSeconds = 30.0;

    public static string DownloadCsv(string csvUrl, string label)
    {
        if (string.IsNullOrWhiteSpace(csvUrl))
            throw new InvalidOperationException($"{label}: CSV URL이 비어 있습니다.");

        using (UnityWebRequest request = UnityWebRequest.Get(csvUrl))
        {
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            double startedAt = EditorApplication.timeSinceStartup;

            while (!operation.isDone)
            {
                if (EditorApplication.timeSinceStartup - startedAt > TimeoutSeconds)
                {
                    request.Abort();
                    throw new TimeoutException($"{label}: 다운로드 시간이 {TimeoutSeconds:0}초를 초과했습니다.");
                }

                if (EditorUtility.DisplayCancelableProgressBar(
                    "Downloading Wiki Google Sheets",
                    label,
                    operation.progress))
                {
                    request.Abort();
                    throw new OperationCanceledException($"{label}: 사용자가 다운로드를 취소했습니다.");
                }

                Thread.Sleep(10);
            }

            if (request.result != UnityWebRequest.Result.Success)
            {
                if (request.responseCode == 401 || request.responseCode == 403)
                {
                    throw new InvalidOperationException(
                        $"{label}: Google Sheet 접근이 거부되었습니다 ({request.responseCode}). "
                        + "시트의 일반 액세스를 '링크가 있는 모든 사용자 - 뷰어'로 설정하거나 "
                        + "웹에 게시한 CSV URL을 사용하세요.");
                }

                throw new InvalidOperationException($"{label}: 다운로드 실패 - {request.error}");
            }

            return request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
        }
    }
}

internal sealed class WikiCsvTable
{
    public WikiCsvTable(string[] headers, List<WikiCsvRow> rows)
    {
        Headers = headers ?? Array.Empty<string>();
        Rows = rows ?? new List<WikiCsvRow>();
    }

    public string[] Headers { get; }
    public List<WikiCsvRow> Rows { get; }

    public bool HasHeader(string header)
    {
        string wanted = WikiCsvRow.NormalizeHeaderKey(header);
        for (int i = 0; i < Headers.Length; i++)
        {
            if (WikiCsvRow.NormalizeHeaderKey(Headers[i]) == wanted)
                return true;
        }

        return false;
    }

    public bool HasAnyHeader(params string[] headers)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            if (HasHeader(headers[i]))
                return true;
        }

        return false;
    }
}

internal sealed class WikiCsvRow
{
    private readonly Dictionary<string, string> values =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public WikiCsvRow(string[] headers, string[] cells, int sourceLineNumber)
    {
        SourceLineNumber = sourceLineNumber;
        int count = Mathf.Min(headers != null ? headers.Length : 0, cells != null ? cells.Length : 0);
        for (int i = 0; i < count; i++)
        {
            string key = NormalizeHeaderKey(headers[i]);
            if (!string.IsNullOrEmpty(key) && !values.ContainsKey(key))
                values.Add(key, cells[i] ?? string.Empty);
        }
    }

    public int SourceLineNumber { get; }

    public string Get(params string[] headers)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            string key = NormalizeHeaderKey(headers[i]);
            if (!string.IsNullOrEmpty(key) && values.TryGetValue(key, out string value))
                return value ?? string.Empty;
        }

        return string.Empty;
    }

    internal static string NormalizeHeaderKey(string header)
    {
        if (string.IsNullOrWhiteSpace(header))
            return string.Empty;

        StringBuilder builder = new StringBuilder(header.Length);
        for (int i = 0; i < header.Length; i++)
        {
            char c = header[i];
            if (char.IsLetterOrDigit(c))
                builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }
}

internal static class WikiCsvParser
{
    public static WikiCsvTable Parse(string csvText, string label)
    {
        List<List<string>> rawRows = ParseRows(csvText ?? string.Empty, label);
        while (rawRows.Count > 0 && IsEmptyRow(rawRows[rawRows.Count - 1]))
            rawRows.RemoveAt(rawRows.Count - 1);

        if (rawRows.Count <= 0)
            throw new InvalidOperationException($"{label}: CSV가 비어 있습니다.");

        string[] headers = rawRows[0].ToArray();
        List<WikiCsvRow> rows = new List<WikiCsvRow>();
        for (int i = 1; i < rawRows.Count; i++)
        {
            if (!IsEmptyRow(rawRows[i]))
                rows.Add(new WikiCsvRow(headers, rawRows[i].ToArray(), i + 1));
        }

        return new WikiCsvTable(headers, rows);
    }

    private static List<List<string>> ParseRows(string text, string label)
    {
        List<List<string>> rows = new List<List<string>>();
        List<string> row = new List<string>();
        StringBuilder field = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }

                continue;
            }

            if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                row.Add(field.ToString());
                field.Length = 0;
            }
            else if (c == '\r' || c == '\n')
            {
                row.Add(field.ToString());
                field.Length = 0;
                rows.Add(row);
                row = new List<string>();

                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i++;
            }
            else
            {
                field.Append(c);
            }
        }

        if (inQuotes)
            throw new InvalidOperationException($"{label}: 닫히지 않은 따옴표가 있는 CSV 셀이 있습니다.");

        row.Add(field.ToString());
        rows.Add(row);
        return rows;
    }

    private static bool IsEmptyRow(List<string> row)
    {
        if (row == null)
            return true;

        for (int i = 0; i < row.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(row[i]))
                return false;
        }

        return true;
    }
}
#endif
