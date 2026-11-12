#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;

public sealed class ExperimentalRecordSheetImporterWindow : EditorWindow
{
    private const string MenuPath = "Tools/Importer/Experimental Records";
    private const string DefaultDatabasePath = "Assets/Data/Browser/ExperimentalRecords/ExperimentalRecordDatabase.asset";
    private const string DatabasePathPrefsKey = "ExperimentalRecords.SheetImporter.DatabasePath";
    private const string Form1UrlPrefsKey = "ExperimentalRecords.SheetImporter.Form1Url";
    private const string Form2UrlPrefsKey = "ExperimentalRecords.SheetImporter.Form2Url";

    [SerializeField] private ExperimentalRecordDatabaseSO database = null;
    [SerializeField] private string[] form1SheetUrls = Array.Empty<string>();
    [SerializeField] private string[] form2SheetUrls = Array.Empty<string>();

    private Vector2 scrollPosition;
    private string reportText = "No import has run yet.";

    [MenuItem(MenuPath)]
    public static void Open()
    {
        ExperimentalRecordSheetImporterWindow window = GetWindow<ExperimentalRecordSheetImporterWindow>("Record Sheet Importer");
        window.minSize = new Vector2(560f, 460f);
        window.Show();
    }

    private void OnEnable()
    {
        string databasePath = EditorPrefs.GetString(DatabasePathPrefsKey, DefaultDatabasePath);
        database = AssetDatabase.LoadAssetAtPath<ExperimentalRecordDatabaseSO>(databasePath);
        if (database == null)
            database = AssetDatabase.LoadAssetAtPath<ExperimentalRecordDatabaseSO>(DefaultDatabasePath);

        form1SheetUrls = ReadUrlPrefs(Form1UrlPrefsKey, form1SheetUrls);
        form2SheetUrls = ReadUrlPrefs(Form2UrlPrefsKey, form2SheetUrls);
    }

    private void OnDisable()
    {
        SavePrefs();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Experimental Record Sheet Importer", EditorStyles.boldLabel);
        EditorGUILayout.Space(6f);

        bool changed = false;
        EditorGUI.BeginChangeCheck();
        database = (ExperimentalRecordDatabaseSO)EditorGUILayout.ObjectField(
            "Database",
            database,
            typeof(ExperimentalRecordDatabaseSO),
            false);

        if (DrawSheetUrlArray("Form1 Sheet URLs", ref form1SheetUrls))
            changed = true;

        if (DrawSheetUrlArray("Form2 Sheet URLs", ref form2SheetUrls))
            changed = true;

        if (EditorGUI.EndChangeCheck() || changed)
            SavePrefs();

        EditorGUILayout.Space(8f);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Import Form1", GUILayout.Height(28f)))
                RunImport(ExperimentalRecordSheetImportMode.Form1, false);

            if (GUILayout.Button("Import Form2", GUILayout.Height(28f)))
                RunImport(ExperimentalRecordSheetImportMode.Form2, false);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Import Both", GUILayout.Height(28f)))
                RunImport(ExperimentalRecordSheetImportMode.Both, false);

            if (GUILayout.Button("Validate Only", GUILayout.Height(28f)))
                RunImport(ExperimentalRecordSheetImportMode.Both, true);
        }

        EditorGUILayout.Space(6f);
        EditorGUILayout.HelpBox(
            "시트에서 삭제된 기록은 Import만으로 자동 제거되지 않습니다. "
            + "아래 버튼으로 기존 Record 에셋을 모두 삭제한 뒤 다시 Import할 수 있습니다. "
            + "Subject, 이미지, 영상 에셋은 삭제되지 않습니다.",
            MessageType.Warning);

        using (new EditorGUI.DisabledScope(database == null))
        {
            Color previousBackgroundColor = GUI.backgroundColor;
            GUI.backgroundColor = new Color(1f, 0.55f, 0.55f);
            if (GUILayout.Button("Delete All Records", GUILayout.Height(28f)))
                DeleteAllRecords();
            GUI.backgroundColor = previousBackgroundColor;
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Result", EditorStyles.boldLabel);

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        EditorGUILayout.TextArea(reportText, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private void DeleteAllRecords()
    {
        if (database == null)
        {
            reportText = "Delete All Records\n\n[Error] Database is not assigned.";
            return;
        }

        int databaseRecordCount = ExperimentalRecordSheetAssetUpserter.CountDatabaseRecords(database);
        int managedAssetCount = ExperimentalRecordSheetAssetUpserter.CountManagedRecordAssets();
        bool confirmed = EditorUtility.DisplayDialog(
            "Delete All Experimental Records?",
            $"Database references: {databaseRecordCount}\n"
            + $"Record assets to delete: {managedAssetCount}\n\n"
            + "ExperimentalRecordSO 에셋을 모두 삭제합니다.\n"
            + "Subject, 이미지, 영상 에셋은 유지됩니다.\n\n"
            + "이 작업은 Undo로 복구할 수 없습니다.",
            "Delete All Records",
            "Cancel");

        if (!confirmed)
            return;

        try
        {
            int deletedAssetCount = ExperimentalRecordSheetAssetUpserter.DeleteAllRecords(
                database,
                out int removedReferenceCount,
                out List<string> failedPaths);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Delete All Records");
            builder.AppendLine($"Removed database references: {removedReferenceCount}");
            builder.AppendLine($"Deleted record assets: {deletedAssetCount}");
            builder.AppendLine($"Failed deletions: {failedPaths.Count}");

            for (int i = 0; i < failedPaths.Count; i++)
                builder.AppendLine($"[Error] Could not delete '{failedPaths[i]}'.");

            reportText = builder.ToString().TrimEnd();
        }
        catch (Exception exception)
        {
            reportText = $"Delete All Records\n\n[Error] {exception.Message}";
            Debug.LogException(exception);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Repaint();
        }
    }

    private void SavePrefs()
    {
        string databasePath = database != null ? AssetDatabase.GetAssetPath(database) : string.Empty;
        if (!string.IsNullOrEmpty(databasePath))
            EditorPrefs.SetString(DatabasePathPrefsKey, databasePath);

        EditorPrefs.SetString(Form1UrlPrefsKey, WriteUrlPrefs(form1SheetUrls));
        EditorPrefs.SetString(Form2UrlPrefsKey, WriteUrlPrefs(form2SheetUrls));
    }

    private void RunImport(ExperimentalRecordSheetImportMode mode, bool validateOnly)
    {
        SavePrefs();

        ExperimentalRecordSheetImportReport report = new ExperimentalRecordSheetImportReport(validateOnly);
        if (database == null)
        {
            report.AddError("Database is not assigned.");
            reportText = report.BuildText();
            return;
        }

        try
        {
            HashSet<string> importedRecordIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (mode == ExperimentalRecordSheetImportMode.Form1 || mode == ExperimentalRecordSheetImportMode.Both)
            {
                ImportSources(
                    "Form1",
                    ExperimentalRecordFormat.Form1,
                    form1SheetUrls,
                    validateOnly,
                    importedRecordIds,
                    report);
            }

            if (mode == ExperimentalRecordSheetImportMode.Form2 || mode == ExperimentalRecordSheetImportMode.Both)
            {
                ImportSources(
                    "Form2",
                    ExperimentalRecordFormat.Form2,
                    form2SheetUrls,
                    validateOnly,
                    importedRecordIds,
                    report);
            }

            if (!validateOnly)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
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

    private static bool DrawSheetUrlArray(string label, ref string[] urls)
    {
        urls ??= Array.Empty<string>();

        bool changed = false;
        EditorGUILayout.Space(4f);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            if (GUILayout.Button("+", GUILayout.Width(28f)))
            {
                Array.Resize(ref urls, urls.Length + 1);
                urls[urls.Length - 1] = string.Empty;
                changed = true;
            }
        }

        if (urls.Length <= 0)
        {
            EditorGUILayout.HelpBox("등록된 링크가 없습니다. + 버튼으로 추가하세요.", MessageType.Info);
            return changed;
        }

        for (int i = 0; i < urls.Length; i++)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField((i + 1).ToString(), GUILayout.Width(22f));
                urls[i] = EditorGUILayout.TextArea(urls[i] ?? string.Empty, GUILayout.MinHeight(38f));
                if (GUILayout.Button("-", GUILayout.Width(28f), GUILayout.Height(22f)))
                {
                    RemoveAt(ref urls, i);
                    changed = true;
                    i--;
                }
            }
        }

        return changed;
    }

    private static void RemoveAt(ref string[] values, int index)
    {
        if (values == null || index < 0 || index >= values.Length)
            return;

        List<string> list = new List<string>(values);
        list.RemoveAt(index);
        values = list.ToArray();
    }

    private static string[] ReadUrlPrefs(string key, string[] fallback)
    {
        string saved = EditorPrefs.GetString(key, WriteUrlPrefs(fallback));
        if (string.IsNullOrWhiteSpace(saved))
            return Array.Empty<string>();

        string[] parts = saved.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        List<string> urls = new List<string>();
        for (int i = 0; i < parts.Length; i++)
        {
            string url = parts[i] != null ? parts[i].Trim() : string.Empty;
            if (!string.IsNullOrEmpty(url))
                urls.Add(url);
        }

        return urls.ToArray();
    }

    private static string WriteUrlPrefs(string[] urls)
    {
        if (urls == null || urls.Length <= 0)
            return string.Empty;

        List<string> normalized = new List<string>();
        for (int i = 0; i < urls.Length; i++)
        {
            string url = urls[i] != null ? urls[i].Trim() : string.Empty;
            if (!string.IsNullOrEmpty(url))
                normalized.Add(url);
        }

        return string.Join("\n", normalized);
    }

    private void ImportSources(
        string sourceName,
        ExperimentalRecordFormat recordFormat,
        string[] sheetUrls,
        bool validateOnly,
        HashSet<string> importedRecordIds,
        ExperimentalRecordSheetImportReport report)
    {
        List<string> urls = GetNonEmptyUrls(sheetUrls);
        if (urls.Count <= 0)
        {
            report.AddInfo($"{sourceName}: skipped because URL list is empty.");
            return;
        }

        for (int i = 0; i < urls.Count; i++)
        {
            string indexedSourceName = urls.Count == 1
                ? sourceName
                : $"{sourceName}[{i + 1}]";
            ImportSource(
                indexedSourceName,
                recordFormat,
                urls[i],
                validateOnly,
                importedRecordIds,
                report);
        }
    }

    private static List<string> GetNonEmptyUrls(string[] sheetUrls)
    {
        List<string> urls = new List<string>();
        if (sheetUrls == null)
            return urls;

        for (int i = 0; i < sheetUrls.Length; i++)
        {
            string url = sheetUrls[i] != null ? sheetUrls[i].Trim() : string.Empty;
            if (!string.IsNullOrEmpty(url))
                urls.Add(url);
        }

        return urls;
    }

    private void ImportSource(
        string sourceName,
        ExperimentalRecordFormat recordFormat,
        string sheetUrl,
        bool validateOnly,
        HashSet<string> importedRecordIds,
        ExperimentalRecordSheetImportReport report)
    {
        if (string.IsNullOrWhiteSpace(sheetUrl))
        {
            report.AddInfo($"{sourceName}: skipped because URL is empty.");
            return;
        }

        string csvUrl = ExperimentalRecordGoogleSheetCsvUrl.ToCsvExportUrl(sheetUrl);
        string csvText = ExperimentalRecordSheetDownloader.DownloadCsv(csvUrl, sourceName);
        ExperimentalRecordCsvTable table = ExperimentalRecordCsvParser.Parse(csvText);

        if (table.Rows.Count <= 0)
        {
            report.AddInfo($"{sourceName}: no data rows.");
            return;
        }

        List<ExperimentalRecordSheetImportData> mappedRows = new List<ExperimentalRecordSheetImportData>();
        for (int i = 0; i < table.Rows.Count; i++)
        {
            ExperimentalRecordCsvRow row = table.Rows[i];
            if (!ExperimentalRecordSheetRowMapper.TryMap(recordFormat, row, out ExperimentalRecordSheetImportData data, out string error))
            {
                report.Skipped++;
                report.AddError($"{sourceName} row {row.SourceLineNumber}: {error}");
                continue;
            }

            if (!importedRecordIds.Add(data.RecordId))
            {
                report.Skipped++;
                report.AddWarning($"{sourceName} row {row.SourceLineNumber}: duplicate recordId '{data.RecordId}' skipped.");
                continue;
            }

            mappedRows.Add(data);
        }

        ExperimentalRecordSheetAssetUpserter.Upsert(database, mappedRows, validateOnly, report);
        report.AddInfo($"{sourceName}: parsed {table.Rows.Count} rows, accepted {mappedRows.Count} rows.");
    }
}

internal enum ExperimentalRecordSheetImportMode
{
    Form1,
    Form2,
    Both
}

internal sealed class ExperimentalRecordSheetImportReport
{
    private readonly bool validateOnly;
    private readonly List<string> messages = new List<string>();

    public ExperimentalRecordSheetImportReport(bool validateOnly)
    {
        this.validateOnly = validateOnly;
    }

    public int Created { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
    public int Errors { get; private set; }

    public void AddInfo(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
            messages.Add("[Info] " + message);
    }

    public void AddWarning(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
            messages.Add("[Warning] " + message);
    }

    public void AddError(string message)
    {
        Errors++;
        if (!string.IsNullOrWhiteSpace(message))
            messages.Add("[Error] " + message);
    }

    public string BuildText()
    {
        StringBuilder builder = new StringBuilder();
        string verb = validateOnly ? "Would create" : "Created";
        string updateVerb = validateOnly ? "would update" : "updated";
        builder.AppendLine(validateOnly ? "Validate Only" : "Import");
        builder.AppendLine($"{verb}: {Created}, {updateVerb}: {Updated}, skipped: {Skipped}, errors: {Errors}");
        builder.AppendLine();

        for (int i = 0; i < messages.Count; i++)
            builder.AppendLine(messages[i]);

        return builder.ToString().TrimEnd();
    }
}

internal static class ExperimentalRecordGoogleSheetCsvUrl
{
    public static string ToCsvExportUrl(string input)
    {
        string url = input != null ? input.Trim() : string.Empty;
        if (string.IsNullOrEmpty(url))
            return string.Empty;

        string lower = url.ToLowerInvariant();
        if (lower.Contains("output=csv") || lower.Contains("format=csv") || lower.Contains("out:csv") || lower.EndsWith(".csv", StringComparison.Ordinal))
            return url;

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

        string text = source.TrimStart('?', '#');
        string[] parts = text.Split('&');
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            int equalsIndex = part.IndexOf('=');
            if (equalsIndex <= 0)
                continue;

            string name = Uri.UnescapeDataString(part.Substring(0, equalsIndex));
            if (!string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
                continue;

            return Uri.UnescapeDataString(part.Substring(equalsIndex + 1));
        }

        return string.Empty;
    }
}

internal static class ExperimentalRecordSheetDownloader
{
    private const double TimeoutSeconds = 30.0;

    public static string DownloadCsv(string csvUrl, string title)
    {
        if (string.IsNullOrWhiteSpace(csvUrl))
            throw new InvalidOperationException($"{title}: CSV URL is empty.");

        using (UnityWebRequest request = UnityWebRequest.Get(csvUrl))
        {
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            double startedAt = EditorApplication.timeSinceStartup;

            while (!operation.isDone)
            {
                double elapsed = EditorApplication.timeSinceStartup - startedAt;
                if (elapsed > TimeoutSeconds)
                {
                    request.Abort();
                    throw new TimeoutException($"{title}: timed out while downloading CSV.");
                }

                if (EditorUtility.DisplayCancelableProgressBar("Import Experimental Records", $"Downloading {title}...", operation.progress))
                {
                    request.Abort();
                    throw new OperationCanceledException($"{title}: download cancelled.");
                }

                Thread.Sleep(10);
            }

            if (request.result != UnityWebRequest.Result.Success)
                throw new InvalidOperationException($"{title}: download failed - {request.error}");

            return request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
        }
    }
}

internal sealed class ExperimentalRecordCsvTable
{
    public ExperimentalRecordCsvTable(string[] headers, List<ExperimentalRecordCsvRow> rows)
    {
        Headers = headers ?? Array.Empty<string>();
        Rows = rows ?? new List<ExperimentalRecordCsvRow>();
    }

    public string[] Headers { get; }
    public List<ExperimentalRecordCsvRow> Rows { get; }
}

internal sealed class ExperimentalRecordCsvRow
{
    private readonly Dictionary<string, List<string>> values = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

    public ExperimentalRecordCsvRow(string[] headers, string[] cells, int sourceLineNumber)
    {
        SourceLineNumber = sourceLineNumber;

        int count = Mathf.Min(headers != null ? headers.Length : 0, cells != null ? cells.Length : 0);
        for (int i = 0; i < count; i++)
        {
            string key = NormalizeHeaderKey(headers[i]);
            if (string.IsNullOrEmpty(key))
                continue;

            if (!values.TryGetValue(key, out List<string> bucket))
            {
                bucket = new List<string>();
                values.Add(key, bucket);
            }

            bucket.Add(cells[i] != null ? cells[i].Trim() : string.Empty);
        }
    }

    public int SourceLineNumber { get; }

    public bool HasAny(params string[] headers)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(Get(headers[i])))
                return true;
        }

        return false;
    }

    public string Get(params string[] headers)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            string key = NormalizeHeaderKey(headers[i]);
            if (string.IsNullOrEmpty(key) || !values.TryGetValue(key, out List<string> bucket))
                continue;

            for (int j = 0; j < bucket.Count; j++)
            {
                string value = bucket[j];
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }

            if (bucket.Count > 0)
                return bucket[0] ?? string.Empty;
        }

        return string.Empty;
    }

    public List<string> GetAll(params string[] headers)
    {
        List<string> result = new List<string>();
        for (int i = 0; i < headers.Length; i++)
        {
            string key = NormalizeHeaderKey(headers[i]);
            if (string.IsNullOrEmpty(key) || !values.TryGetValue(key, out List<string> bucket))
                continue;

            for (int j = 0; j < bucket.Count; j++)
            {
                string value = bucket[j];
                if (!string.IsNullOrWhiteSpace(value))
                    result.Add(value.Trim());
            }
        }

        return result;
    }

    private static string NormalizeHeaderKey(string header)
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

internal static class ExperimentalRecordCsvParser
{
    public static ExperimentalRecordCsvTable Parse(string csvText)
    {
        List<List<string>> rawRows = ParseRows(csvText ?? string.Empty);
        while (rawRows.Count > 0 && IsEmptyRow(rawRows[rawRows.Count - 1]))
            rawRows.RemoveAt(rawRows.Count - 1);

        if (rawRows.Count <= 0)
            return new ExperimentalRecordCsvTable(Array.Empty<string>(), new List<ExperimentalRecordCsvRow>());

        string[] headers = rawRows[0].ToArray();
        List<ExperimentalRecordCsvRow> rows = new List<ExperimentalRecordCsvRow>();
        for (int i = 1; i < rawRows.Count; i++)
        {
            if (IsEmptyRow(rawRows[i]))
                continue;

            rows.Add(new ExperimentalRecordCsvRow(headers, rawRows[i].ToArray(), i + 1));
        }

        return new ExperimentalRecordCsvTable(headers, rows);
    }

    private static List<List<string>> ParseRows(string text)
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

internal sealed class ExperimentalRecordSheetImportData
{
    public ExperimentalRecordFormat RecordFormat;
    public string RecordId = string.Empty;
    public string Title = string.Empty;
    public string RecordImageReference = string.Empty;
    public string RecordVideoReference = string.Empty;
    public string ResearcherName = string.Empty;
    public string RegisteredAtText = string.Empty;
    public int ViewCount;
    public int SortOrder;
    public string EvaluationText = string.Empty;
    public string SubjectNumber = string.Empty;
    public string MetadataBlockOverrideText = string.Empty;
    public string BodyConditionText = string.Empty;
    public string PreStateText = string.Empty;
    public string ProcedureText = string.Empty;
    public string ObservationResultText = string.Empty;
    public string ResearcherNoteText = string.Empty;
    public string OtherText = string.Empty;
    public string DispositionText = string.Empty;
    public bool HasAge;
    public int Age;
    public bool HasGender;
    public ExperimentalSubjectGender Gender = ExperimentalSubjectGender.Unknown;
    public readonly List<ExperimentalRecordSheetAppendixImportData> Appendices = new List<ExperimentalRecordSheetAppendixImportData>();
}

internal sealed class ExperimentalRecordSheetAppendixImportData
{
    public string SupplementText = string.Empty;
    public string InterviewText = string.Empty;
    public string SpecialNoteText = string.Empty;

    public bool HasContent =>
        !string.IsNullOrWhiteSpace(SupplementText)
        || !string.IsNullOrWhiteSpace(InterviewText)
        || !string.IsNullOrWhiteSpace(SpecialNoteText);
}

internal static class ExperimentalRecordSheetRowMapper
{
    private const int MaxAppendixCount = 20;

    public static bool TryMap(
        ExperimentalRecordFormat recordFormat,
        ExperimentalRecordCsvRow row,
        out ExperimentalRecordSheetImportData data,
        out string error)
    {
        data = new ExperimentalRecordSheetImportData();
        error = string.Empty;

        data.RecordFormat = recordFormat;
        data.RecordId = Normalize(row.Get("recordId", "record_id", "실험번호", "기록번호", "id"));
        if (string.IsNullOrEmpty(data.RecordId))
        {
            error = "recordId is empty.";
            return false;
        }

        data.Title = Normalize(row.Get("title", "제목"));
        if (string.IsNullOrEmpty(data.Title))
            data.Title = "실험 기록 " + data.RecordId;

        data.ResearcherName = Normalize(row.Get("researcherName", "researcher", "담당연구원", "연구원"));
        data.RegisteredAtText = Normalize(row.Get("registeredAtText", "registeredAt", "dateText", "일자", "등록일"));
        data.ViewCount = ParseInt(row.Get("viewCount", "views", "조회수"));
        data.SortOrder = ParseInt(row.Get("sortOrder", "order", "정렬", "순서"));
        data.EvaluationText = Normalize(row.Get("evaluationText", "evaluation", "평가"));
        data.SubjectNumber = Normalize(row.Get("subjectNumber", "subjectNo", "subjectId", "대상번호"));
        data.RecordImageReference = Normalize(row.Get("recordImage", "recordImageSprite", "image", "imageSprite", "experimentalImage", "photo", "실험사진", "사진"));
        data.RecordVideoReference = Normalize(row.Get("recordVideo", "recordVideoClip", "video", "videoClip", "experimentalVideo", "movie", "동영상", "영상"));
        data.BodyConditionText = Normalize(row.Get("bodyConditionText", "bodyCondition", "신체조건", "신체조건특이사항"));
        data.ResearcherNoteText = Normalize(row.Get("researcherNoteText", "researcherNote", "연구원주석", "주석"));

        string ageText = row.Get("age", "나이");
        data.HasAge = !string.IsNullOrWhiteSpace(ageText);
        data.Age = ParseInt(ageText);

        string genderText = row.Get("gender", "성별");
        data.HasGender = !string.IsNullOrWhiteSpace(genderText);
        data.Gender = ParseGender(genderText);

        if (recordFormat == ExperimentalRecordFormat.Form1)
        {
            data.ResearcherNoteText = NormalizeResearcherNote(data.ResearcherNoteText);

            if (string.IsNullOrEmpty(data.BodyConditionText))
                data.BodyConditionText = Normalize(row.Get("특이사항"));

            string experimentInfo = Normalize(row.Get("experimentInfo", "experimentalInfo", "실험정보", "authorText", "metadataBlockText", "metadataBlock"));
            if (!string.IsNullOrEmpty(experimentInfo))
                data.MetadataBlockOverrideText = BuildFormOneMetadataBlock(experimentInfo, data);

            data.PreStateText = Normalize(row.Get("preStateText", "preState", "투입전상태"));
            data.ProcedureText = Normalize(row.Get("procedureText", "procedure", "절차"));
            data.ObservationResultText = Normalize(row.Get("observationResultText", "observationResult", "관찰결과"));
            data.DispositionText = Normalize(row.Get("dispositionText", "disposition", "처리"));
        }
        else
        {
            data.MetadataBlockOverrideText = Normalize(row.Get("experimentInfo", "experimentalInfo", "실험정보", "authorText", "metadataBlockText", "metadataBlock"));
            data.OtherText = Normalize(row.Get("otherText", "other", "etc", "기타"));
            string specialNoteText = Normalize(row.Get("specialNoteText", "specialNote", "form2SpecialNote", "부록특이사항", "특이사항"));

            List<string> interviewBlocks = row.GetAll("interviewText", "interview", "면담", "면담기록");
            if (interviewBlocks.Count > 0)
            {
                for (int i = 0; i < interviewBlocks.Count; i++)
                    AddInterviewAppendix(data, interviewBlocks[i], i == 0 ? specialNoteText : string.Empty);
            }
            else
            {
                AddAppendix(data, row.Get("supplementText", "supplement", "부록"), string.Empty, specialNoteText);
            }

            for (int i = 2; i <= MaxAppendixCount; i++)
            {
                string numberedSpecialNote = Normalize(row.Get($"appendix{i}SpecialNoteText", $"appendix{i}SpecialNote", $"부록{i}특이사항"));
                List<string> numberedInterviewBlocks = row.GetAll($"appendix{i}InterviewText", $"appendix{i}Interview", $"면담{i}", $"면담기록{i}");
                if (numberedInterviewBlocks.Count > 0)
                {
                    for (int j = 0; j < numberedInterviewBlocks.Count; j++)
                        AddInterviewAppendix(data, numberedInterviewBlocks[j], j == 0 ? numberedSpecialNote : string.Empty);
                }
                else
                {
                    AddAppendix(data, row.Get($"appendix{i}SupplementText", $"appendix{i}Supplement", $"부록{i}"), string.Empty, numberedSpecialNote);
                }
            }
        }

        return true;
    }

    private static string BuildFormOneMetadataBlock(string experimentInfo, ExperimentalRecordSheetImportData data)
    {
        StringBuilder builder = new StringBuilder();
        builder.Append(Normalize(experimentInfo));
        builder.AppendLine();
        builder.AppendLine();
        builder.Append("■ 담당 연구원: ").Append(Fallback(data != null ? data.ResearcherName : string.Empty)).AppendLine();
        builder.Append("■ 대상 번호: ").Append(Fallback(data != null ? data.SubjectNumber : string.Empty)).AppendLine();
        builder.Append("■ 성별 : ").Append(Fallback(data != null && data.HasGender ? ExperimentalSubjectSO.GetGenderLabel(data.Gender) : string.Empty)).AppendLine();
        builder.Append("■ 신체 조건 / 특이사항: ").Append(Fallback(data != null ? data.BodyConditionText : string.Empty));
        return builder.ToString();
    }

    private static string NormalizeResearcherNote(string value)
    {
        string normalized = Normalize(value).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        if (string.IsNullOrEmpty(normalized))
            return string.Empty;

        int firstLineBreak = normalized.IndexOf('\n');
        string firstLine = firstLineBreak >= 0 ? normalized.Substring(0, firstLineBreak) : normalized;
        string remaining = firstLineBreak >= 0 ? normalized.Substring(firstLineBreak + 1) : string.Empty;
        string firstLineKey = BuildCompactKey(firstLine);
        if (firstLineKey.IndexOf("연구원주석", StringComparison.Ordinal) < 0)
            return normalized;

        int colonIndex = firstLine.IndexOf(':');
        int fullWidthColonIndex = firstLine.IndexOf('：');
        if (fullWidthColonIndex >= 0 && (colonIndex < 0 || fullWidthColonIndex < colonIndex))
            colonIndex = fullWidthColonIndex;

        if (colonIndex >= 0)
        {
            string stripped = firstLine.Substring(colonIndex + 1);
            if (!string.IsNullOrWhiteSpace(remaining))
                stripped = stripped + "\n" + remaining;

            return Normalize(stripped);
        }

        return firstLineKey.EndsWith("연구원주석", StringComparison.Ordinal)
            ? Normalize(remaining)
            : normalized;
    }

    private static string Fallback(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();
    }

    private static string BuildCompactKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        StringBuilder builder = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (char.IsLetterOrDigit(c))
                builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    private static void AddAppendix(
        ExperimentalRecordSheetImportData data,
        string supplementText,
        string interviewText,
        string specialNoteText)
    {
        ExperimentalRecordSheetAppendixImportData appendix = new ExperimentalRecordSheetAppendixImportData
        {
            SupplementText = Normalize(supplementText),
            InterviewText = Normalize(interviewText),
            SpecialNoteText = Normalize(specialNoteText)
        };

        if (appendix.HasContent)
            data.Appendices.Add(appendix);
    }

    private static void AddInterviewAppendix(
        ExperimentalRecordSheetImportData data,
        string interviewBlock,
        string specialNoteText)
    {
        SplitInterviewBlock(interviewBlock, out string supplementText, out string interviewText);
        AddAppendix(data, supplementText, interviewText, specialNoteText);
    }

    private static void SplitInterviewBlock(string source, out string supplementText, out string interviewText)
    {
        supplementText = string.Empty;
        interviewText = Normalize(source).Replace("\r\n", "\n").Replace('\r', '\n');
        if (string.IsNullOrWhiteSpace(interviewText))
            return;

        int recordStartIndex = interviewText.IndexOf("<기록 시작>", StringComparison.Ordinal);
        if (recordStartIndex <= 0)
            return;

        supplementText = interviewText.Substring(0, recordStartIndex).Trim();
        interviewText = interviewText.Substring(recordStartIndex).Trim();
    }

    private static int ParseInt(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return 0;

        string normalized = value.Trim().Replace(",", string.Empty);
        return int.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result)
            ? Mathf.Max(0, result)
            : 0;
    }

    private static ExperimentalSubjectGender ParseGender(string value)
    {
        string normalized = Normalize(value).ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized))
            return ExperimentalSubjectGender.Unknown;

        if (normalized == "m" || normalized == "male" || normalized == "man" || normalized == "남" || normalized == "남자")
            return ExperimentalSubjectGender.Male;

        if (normalized == "f" || normalized == "female" || normalized == "woman" || normalized == "여" || normalized == "여자")
            return ExperimentalSubjectGender.Female;

        return ExperimentalSubjectGender.Unknown;
    }

    private static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        return System.Net.WebUtility.HtmlDecode(value.Trim()) ?? string.Empty;
    }
}

internal static class ExperimentalRecordSheetAssetUpserter
{
    private const string RecordsFolder = "Assets/Data/Browser/ExperimentalRecords";

    public static int CountDatabaseRecords(ExperimentalRecordDatabaseSO database)
    {
        if (database == null)
            return 0;

        ExperimentalRecordSO[] records = database.Records;
        int count = 0;
        for (int i = 0; i < records.Length; i++)
        {
            if (records[i] != null)
                count++;
        }

        return count;
    }

    public static int CountManagedRecordAssets()
    {
        return FindManagedRecordAssetPaths().Count;
    }

    public static int DeleteAllRecords(
        ExperimentalRecordDatabaseSO database,
        out int removedReferenceCount,
        out List<string> failedPaths)
    {
        removedReferenceCount = CountDatabaseRecords(database);
        failedPaths = new List<string>();

        if (database == null)
            return 0;

        List<string> recordAssetPaths = FindManagedRecordAssetPaths();
        SerializedObject serialized = new SerializedObject(database);
        SerializedProperty records = serialized.FindProperty("records");
        if (records != null)
        {
            records.arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(database);
        }

        int deletedAssetCount = 0;
        for (int i = 0; i < recordAssetPaths.Count; i++)
        {
            string path = recordAssetPaths[i];
            EditorUtility.DisplayProgressBar(
                "Delete Experimental Records",
                path,
                recordAssetPaths.Count > 0 ? (float)i / recordAssetPaths.Count : 1f);

            if (AssetDatabase.DeleteAsset(path))
                deletedAssetCount++;
            else
                failedPaths.Add(path);
        }

        return deletedAssetCount;
    }

    private static List<string> FindManagedRecordAssetPaths()
    {
        List<string> paths = new List<string>();
        if (!AssetDatabase.IsValidFolder(RecordsFolder))
            return paths;

        string[] guids = AssetDatabase.FindAssets("t:ExperimentalRecordSO", new[] { RecordsFolder });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!string.IsNullOrEmpty(path))
                paths.Add(path);
        }

        return paths;
    }

    public static void Upsert(
        ExperimentalRecordDatabaseSO database,
        List<ExperimentalRecordSheetImportData> rows,
        bool validateOnly,
        ExperimentalRecordSheetImportReport report)
    {
        if (database == null || rows == null || rows.Count <= 0)
            return;

        EnsureFolder();

        Dictionary<string, ExperimentalRecordSO> recordsById = BuildRecordLookup(database);
        List<ExperimentalRecordSO> recordsToAppend = new List<ExperimentalRecordSO>();

        for (int i = 0; i < rows.Count; i++)
        {
            ExperimentalRecordSheetImportData row = rows[i];
            bool exists = recordsById.TryGetValue(row.RecordId, out ExperimentalRecordSO record);
            if (exists)
            {
                report.Updated++;
            }
            else
            {
                report.Created++;
                if (!validateOnly)
                {
                    record = ScriptableObject.CreateInstance<ExperimentalRecordSO>();
                    string path = AssetDatabase.GenerateUniqueAssetPath($"{RecordsFolder}/ExperimentalRecord_{SanitizeFileName(row.RecordId)}.asset");
                    AssetDatabase.CreateAsset(record, path);
                    recordsById[row.RecordId] = record;
                    recordsToAppend.Add(record);
                }
            }

            if (!validateOnly && record != null)
                ApplyRecordData(
                    record,
                    row,
                    ResolveSubject(database, row),
                    ResolveRecordImage(row.RecordImageReference, report),
                    ResolveRecordVideo(row.RecordVideoReference, report));
        }

        if (!validateOnly && recordsToAppend.Count > 0)
            AppendRecordsToDatabase(database, recordsToAppend);
    }

    private static Dictionary<string, ExperimentalRecordSO> BuildRecordLookup(ExperimentalRecordDatabaseSO database)
    {
        Dictionary<string, ExperimentalRecordSO> recordsById = new Dictionary<string, ExperimentalRecordSO>(StringComparer.OrdinalIgnoreCase);
        ExperimentalRecordSO[] records = database.Records;
        for (int i = 0; i < records.Length; i++)
        {
            ExperimentalRecordSO record = records[i];
            if (record == null)
                continue;

            string recordId = record.RecordId;
            if (!string.IsNullOrEmpty(recordId) && !recordsById.ContainsKey(recordId))
                recordsById.Add(recordId, record);
        }

        return recordsById;
    }

    private static ExperimentalSubjectSO ResolveSubject(ExperimentalRecordDatabaseSO database, ExperimentalRecordSheetImportData data)
    {
        if (string.IsNullOrWhiteSpace(data.SubjectNumber))
            return null;

        ExperimentalSubjectSO subject = FindSubjectInDatabase(database, data.SubjectNumber);
        if (subject == null)
            subject = FindSubjectAsset(data.SubjectNumber);

        if (subject == null)
        {
            subject = ScriptableObject.CreateInstance<ExperimentalSubjectSO>();
            string path = AssetDatabase.GenerateUniqueAssetPath($"{RecordsFolder}/ExperimentalSubject_{SanitizeFileName(data.SubjectNumber)}.asset");
            AssetDatabase.CreateAsset(subject, path);
        }

        ApplySubjectData(subject, data);
        return subject;
    }

    private static ExperimentalSubjectSO FindSubjectInDatabase(ExperimentalRecordDatabaseSO database, string subjectNumber)
    {
        ExperimentalRecordSO[] records = database != null ? database.Records : Array.Empty<ExperimentalRecordSO>();
        for (int i = 0; i < records.Length; i++)
        {
            ExperimentalSubjectSO subject = records[i] != null ? records[i].Subject : null;
            if (subject != null && string.Equals(subject.SubjectId, subjectNumber, StringComparison.OrdinalIgnoreCase))
                return subject;
        }

        return null;
    }

    private static ExperimentalSubjectSO FindSubjectAsset(string subjectNumber)
    {
        string[] guids = AssetDatabase.FindAssets("t:ExperimentalSubjectSO", new[] { RecordsFolder });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            ExperimentalSubjectSO subject = AssetDatabase.LoadAssetAtPath<ExperimentalSubjectSO>(path);
            if (subject != null && string.Equals(subject.SubjectId, subjectNumber, StringComparison.OrdinalIgnoreCase))
                return subject;
        }

        return null;
    }

    private static Sprite ResolveRecordImage(string reference, ExperimentalRecordSheetImportReport report)
    {
        if (string.IsNullOrWhiteSpace(reference))
            return null;

        string normalized = reference.Trim().Replace('\\', '/');
        Sprite sprite = LoadSpriteAtPath(normalized);
        if (sprite != null)
            return sprite;

        string wantedFileName = System.IO.Path.GetFileName(normalized);
        string wantedName = System.IO.Path.GetFileNameWithoutExtension(normalized);
        string wantedKey = NormalizeSpriteLookupKey(normalized);
        string wantedFileKey = NormalizeSpriteLookupKey(wantedFileName);
        string wantedNameKey = NormalizeSpriteLookupKey(wantedName);
        List<string> folders = new List<string>();
        if (AssetDatabase.IsValidFolder("Assets/Sprites/ExperimentalRecords"))
            folders.Add("Assets/Sprites/ExperimentalRecords");
        if (AssetDatabase.IsValidFolder("Assets/Sprites"))
            folders.Add("Assets/Sprites");
        if (folders.Count <= 0)
            folders.Add("Assets");

        string[] guids = AssetDatabase.FindAssets("t:Sprite", folders.ToArray());

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            Sprite match = LoadMatchingSpriteAtPath(path, wantedKey, wantedFileKey, wantedNameKey);
            if (match != null)
                return match;
        }

        report?.AddWarning($"Record image '{reference}' was not found. The record image will be empty.");
        return null;
    }

    private static VideoClip ResolveRecordVideo(string reference, ExperimentalRecordSheetImportReport report)
    {
        if (string.IsNullOrWhiteSpace(reference))
            return null;

        string normalized = reference.Trim().Replace('\\', '/');
        VideoClip clip = LoadVideoClipAtPath(normalized);
        if (clip != null)
            return clip;

        string wantedFileName = System.IO.Path.GetFileName(normalized);
        string wantedName = System.IO.Path.GetFileNameWithoutExtension(normalized);
        string wantedKey = NormalizeSpriteLookupKey(normalized);
        string wantedFileKey = NormalizeSpriteLookupKey(wantedFileName);
        string wantedNameKey = NormalizeSpriteLookupKey(wantedName);
        List<string> folders = new List<string>();
        if (AssetDatabase.IsValidFolder("Assets/Sprites/ExperimentalRecords/Videos"))
            folders.Add("Assets/Sprites/ExperimentalRecords/Videos");
        if (AssetDatabase.IsValidFolder("Assets/Sprites/ExperimentalRecords"))
            folders.Add("Assets/Sprites/ExperimentalRecords");
        if (AssetDatabase.IsValidFolder("Assets/Sprites"))
            folders.Add("Assets/Sprites");
        if (folders.Count <= 0)
            folders.Add("Assets");

        string[] guids = AssetDatabase.FindAssets("t:VideoClip", folders.ToArray());
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            VideoClip match = LoadMatchingVideoClipAtPath(path, wantedKey, wantedFileKey, wantedNameKey);
            if (match != null)
                return match;
        }

        report?.AddWarning($"Record video '{reference}' was not found. The record video will be empty.");
        return null;
    }

    private static Sprite LoadSpriteAtPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            return null;

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite != null)
            return sprite;

        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite nestedSprite)
                return nestedSprite;
        }

        return null;
    }

    private static VideoClip LoadVideoClipAtPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            return null;

        return AssetDatabase.LoadAssetAtPath<VideoClip>(path);
    }

    private static Sprite LoadMatchingSpriteAtPath(string path, string wantedKey, string wantedFileKey, string wantedNameKey)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        string pathKey = NormalizeSpriteLookupKey(path);
        string pathFileKey = NormalizeSpriteLookupKey(System.IO.Path.GetFileName(path));
        string pathNameKey = NormalizeSpriteLookupKey(System.IO.Path.GetFileNameWithoutExtension(path));
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < assets.Length; i++)
        {
            if (!(assets[i] is Sprite sprite))
                continue;

            string spriteKey = NormalizeSpriteLookupKey(sprite.name);
            if (spriteKey == wantedKey
                || spriteKey == wantedFileKey
                || spriteKey == wantedNameKey
                || pathKey == wantedKey
                || pathFileKey == wantedFileKey
                || pathNameKey == wantedNameKey)
            {
                return sprite;
            }
        }

        return null;
    }

    private static VideoClip LoadMatchingVideoClipAtPath(string path, string wantedKey, string wantedFileKey, string wantedNameKey)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        VideoClip clip = AssetDatabase.LoadAssetAtPath<VideoClip>(path);
        if (clip == null)
            return null;

        string pathKey = NormalizeSpriteLookupKey(path);
        string pathFileKey = NormalizeSpriteLookupKey(System.IO.Path.GetFileName(path));
        string pathNameKey = NormalizeSpriteLookupKey(System.IO.Path.GetFileNameWithoutExtension(path));
        string clipKey = NormalizeSpriteLookupKey(clip.name);
        if (clipKey == wantedKey
            || clipKey == wantedFileKey
            || clipKey == wantedNameKey
            || pathKey == wantedKey
            || pathFileKey == wantedFileKey
            || pathNameKey == wantedNameKey)
        {
            return clip;
        }

        return null;
    }

    private static string NormalizeSpriteLookupKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        string normalized = value.Trim().Replace('\\', '/').ToLowerInvariant();
        if (System.IO.Path.HasExtension(normalized))
            normalized = normalized.Substring(0, normalized.Length - System.IO.Path.GetExtension(normalized).Length);

        StringBuilder builder = new StringBuilder(normalized.Length);
        for (int i = 0; i < normalized.Length; i++)
        {
            char c = normalized[i];
            if (char.IsLetterOrDigit(c))
                builder.Append(c);
        }

        return builder.ToString();
    }

    private static void ApplyRecordData(
        ExperimentalRecordSO record,
        ExperimentalRecordSheetImportData data,
        ExperimentalSubjectSO subject,
        Sprite recordImage,
        VideoClip recordVideo)
    {
        SerializedObject serialized = new SerializedObject(record);
        SetEnum(serialized, "recordFormat", (int)data.RecordFormat);
        SetString(serialized, "recordId", data.RecordId);
        SetString(serialized, "title", data.Title);
        SetString(serialized, "researcherName", data.ResearcherName);
        SetString(serialized, "registeredAtText", data.RegisteredAtText);
        SetInt(serialized, "viewCount", data.ViewCount);
        SetObject(serialized, "subject", subject);
        SetInt(serialized, "sortOrder", data.SortOrder);
        SetString(serialized, "evaluationText", data.EvaluationText);
        SetString(serialized, "subjectNumber", data.SubjectNumber);
        SetObject(serialized, "recordImage", recordImage);
        SetObject(serialized, "recordVideo", recordVideo);
        SetString(serialized, "metadataBlockOverrideText", data.MetadataBlockOverrideText);
        SetString(serialized, "bodyConditionText", data.BodyConditionText);
        SetString(serialized, "researcherNoteText", data.ResearcherNoteText);
        SetString(serialized, "otherText", data.OtherText);

        if (data.RecordFormat == ExperimentalRecordFormat.Form1)
        {
            SetString(serialized, "preStateText", data.PreStateText);
            SetString(serialized, "procedureText", data.ProcedureText);
            SetString(serialized, "observationResultText", data.ObservationResultText);
            SetString(serialized, "dispositionText", data.DispositionText);
            SetAppendices(serialized, Array.Empty<ExperimentalRecordSheetAppendixImportData>());
        }
        else
        {
            SetString(serialized, "preStateText", string.Empty);
            SetString(serialized, "procedureText", string.Empty);
            SetString(serialized, "observationResultText", string.Empty);
            SetString(serialized, "dispositionText", string.Empty);
            SetAppendices(serialized, data.Appendices);
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(record);
    }

    private static void ApplySubjectData(ExperimentalSubjectSO subject, ExperimentalRecordSheetImportData data)
    {
        SerializedObject serialized = new SerializedObject(subject);
        SetString(serialized, "subjectId", data.SubjectNumber);

        SerializedProperty displayName = serialized.FindProperty("displayName");
        if (displayName != null && string.IsNullOrWhiteSpace(displayName.stringValue))
            displayName.stringValue = data.SubjectNumber;

        if (data.HasAge)
            SetInt(serialized, "age", data.Age);

        if (data.HasGender)
            SetEnum(serialized, "gender", (int)data.Gender);

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(subject);
    }

    private static void AppendRecordsToDatabase(ExperimentalRecordDatabaseSO database, List<ExperimentalRecordSO> recordsToAppend)
    {
        SerializedObject serialized = new SerializedObject(database);
        SerializedProperty records = serialized.FindProperty("records");
        if (records == null)
            return;

        HashSet<ExperimentalRecordSO> existing = new HashSet<ExperimentalRecordSO>();
        for (int i = 0; i < records.arraySize; i++)
        {
            ExperimentalRecordSO record = records.GetArrayElementAtIndex(i).objectReferenceValue as ExperimentalRecordSO;
            if (record != null)
                existing.Add(record);
        }

        for (int i = 0; i < recordsToAppend.Count; i++)
        {
            ExperimentalRecordSO record = recordsToAppend[i];
            if (record == null || existing.Contains(record))
                continue;

            int index = records.arraySize;
            records.InsertArrayElementAtIndex(index);
            records.GetArrayElementAtIndex(index).objectReferenceValue = record;
            existing.Add(record);
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(database);
    }

    private static void SetAppendices(SerializedObject serialized, IList<ExperimentalRecordSheetAppendixImportData> appendices)
    {
        SerializedProperty property = serialized.FindProperty("appendices");
        if (property == null)
            return;

        int count = appendices != null ? appendices.Count : 0;
        property.arraySize = count;
        for (int i = 0; i < count; i++)
        {
            SerializedProperty element = property.GetArrayElementAtIndex(i);
            SetRelativeString(element, "supplementText", appendices[i].SupplementText);
            SetRelativeString(element, "interviewText", appendices[i].InterviewText);
            SetRelativeString(element, "specialNoteText", appendices[i].SpecialNoteText);
        }
    }

    private static void SetString(SerializedObject serialized, string propertyName, string value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.stringValue = value ?? string.Empty;
    }

    private static void SetInt(SerializedObject serialized, string propertyName, int value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.intValue = Mathf.Max(0, value);
    }

    private static void SetEnum(SerializedObject serialized, string propertyName, int value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.enumValueIndex = Mathf.Max(0, value);
    }

    private static void SetObject(SerializedObject serialized, string propertyName, UnityEngine.Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.objectReferenceValue = value;
    }

    private static void SetRelativeString(SerializedProperty owner, string propertyName, string value)
    {
        SerializedProperty property = owner.FindPropertyRelative(propertyName);
        if (property != null)
            property.stringValue = value ?? string.Empty;
    }

    private static void EnsureFolder()
    {
        if (AssetDatabase.IsValidFolder(RecordsFolder))
            return;

        string[] parts = RecordsFolder.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private static string SanitizeFileName(string value)
    {
        string source = string.IsNullOrWhiteSpace(value) ? "Untitled" : value.Trim();
        char[] invalidChars = System.IO.Path.GetInvalidFileNameChars();
        StringBuilder builder = new StringBuilder(source.Length);
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            builder.Append(Array.IndexOf(invalidChars, c) >= 0 ? '_' : c);
        }

        return builder.ToString();
    }
}
#endif
