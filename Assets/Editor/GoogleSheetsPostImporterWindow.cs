#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.Networking;

public sealed class GoogleSheetsPostImporterWindow : EditorWindow
{
    private const string ConfigAssetPath = "Assets/Editor/GoogleSheetsPostImportConfig.asset";
    private const string OutputFolder = "Assets/Data/Browser/CommunityPosts";
    private const string DefaultSearchDatabasePath = "Assets/Data/Browser/CommunitySearchDatabase.asset";
    private const string DefaultProfilePoolPath = "Assets/Data/Browser/PostAuthorProfilePool.asset";
    private const string CommunityContentTableName = "NineoctoCommunityContent";
    private const string KoreanLocaleCode = "ko";
    private const string PostAssetFilePrefix = "Post";
    private const float MinSourceScrollHeight = 150f;
    private const float SourceListFixedVerticalBudget = 160f;
    private const int DefaultProfileCount = 80;
    private static readonly Regex CommentImageTagRegex = new Regex(@"^\[\[image:(.+?)\]\]$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex PostImageFilterOptionRegex = new Regex(
        @"^(?<sprite>.+?)\s*\(\s*Filter\s*=\s*(?<value>.*?)\s*\)\s*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly string[] ProfileAdjectives =
    {
        "Black",
        "White",
        "Red",
        "Blue",
        "Gray",
        "Silver",
        "Golden",
        "Ivory",
        "Velvet",
        "Hollow",
        "Silent",
        "Hidden",
        "Night",
        "Dusk",
        "Dawn",
        "Static",
        "Glass",
        "Iron",
        "Paper",
        "Ink",
        "Salt",
        "Rust",
        "Cold",
        "Lucky",
        "Crooked",
        "Soft",
        "Odd",
        "Deep",
        "Plain",
        "Faint",
        "Amber",
        "Ash",
        "Brass",
        "Carbon",
        "Cobalt",
        "Copper",
        "Crimson",
        "Dust",
        "Emerald",
        "Frost",
        "Jade",
        "Lunar",
        "Moss",
        "Neon",
        "Obsidian",
        "Pale",
        "Pearl",
        "Sable",
        "Scarlet",
        "Shadow",
        "Smoke",
        "Tin",
        "Violet",
        "Wax",
        "Winter",
        "Yellow",
        "Zero",
        "North",
        "South",
        "West"
    };

    private static readonly string[] ProfileNouns =
    {
        "Cachalot",
        "Lantern",
        "Signal",
        "Archive",
        "Courier",
        "Witness",
        "Needle",
        "Mirror",
        "Harbor",
        "Market",
        "Static",
        "Cipher",
        "Octave",
        "Thread",
        "Comet",
        "Riddle",
        "Tangle",
        "Circuit",
        "Velour",
        "Anchor",
        "Fable",
        "Kernel",
        "Packet",
        "Oracle",
        "Murmur",
        "Badge",
        "Crescent",
        "Quartz",
        "Marrow",
        "Vector",
        "Beacon",
        "Bell",
        "Bookmark",
        "Bridge",
        "Cabinet",
        "Canvas",
        "Capsule",
        "Clock",
        "Compass",
        "Curtain",
        "Delta",
        "Doorway",
        "Echo",
        "Ember",
        "Folder",
        "Fountain",
        "Gate",
        "Glyph",
        "Halo",
        "Index",
        "Junction",
        "Ledger",
        "Loop",
        "Magnet",
        "Module",
        "Nexus",
        "Pillar",
        "Ribbon",
        "Shelter",
        "Spiral",
        "Terminal",
        "Transit",
        "Vault",
        "Window"
    };

    private GoogleSheetsPostImportConfig config;
    private Vector2 windowScrollPosition;
    private Vector2 sourceScrollPosition;
    private ImportReport lastReport;

    private GoogleSheetsPostImportProfile ActiveProfile
    {
        get
        {
            EnsureImportProfiles(config);
            if (config == null || config.importProfiles == null || config.importProfiles.Count <= 0)
                return null;

            config.activeProfileIndex = Mathf.Clamp(config.activeProfileIndex, 0, config.importProfiles.Count - 1);
            return config.importProfiles[config.activeProfileIndex];
        }
    }

    [MenuItem("Tools/Importer/Community")]
    public static void Open()
    {
        GoogleSheetsPostImporterWindow window = GetWindow<GoogleSheetsPostImporterWindow>("Community Sheets");
        window.minSize = new Vector2(620f, 460f);
        window.Show();
    }

    private void OnEnable()
    {
        config = LoadOrCreateConfig();
    }

    private void OnGUI()
    {
        if (config == null)
            config = LoadOrCreateConfig();

        windowScrollPosition = EditorGUILayout.BeginScrollView(windowScrollPosition);

        try
        {
            EditorGUILayout.LabelField("Google Sheets Community Importer", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Register one public Google Sheets tab per Locale. Korean (ko) is the source of truth for posts, authors, IPs, images, order, and comment slots. Other Locales only import 글 id, 제목, 내용, 댓글/댓글2/... columns.\n"
                + "Start a Korean comment with @ to make it a reply to the nearest previous root comment. The leading @ is removed from imported display text, and localized sheets reuse the Korean reply structure.",
                MessageType.Info);

            DrawImportProfileSelector();
            EditorGUILayout.Space(6f);
            DrawTargetDatabase();

            EditorGUILayout.Space(6f);
            DrawSourceList(GetSourceScrollHeight());

            EditorGUILayout.Space(8f);
            DrawActions();

            if (lastReport != null)
                DrawReport(lastReport);
        }
        finally
        {
            EditorGUILayout.EndScrollView();
        }
    }

    private void DrawSourceList(float scrollHeight)
    {
        GoogleSheetsPostImportProfile profile = ActiveProfile;
        if (profile == null)
            return;

        EditorGUILayout.LabelField("Sheet Sources by Locale", EditorStyles.boldLabel);
        List<LocaleOption> localeOptions = GetProjectLocaleOptions();
        if (localeOptions.Count <= 0)
        {
            EditorGUILayout.HelpBox(
                "No project Locales are configured. Add Locales in the Localization settings first.",
                MessageType.Warning);
            return;
        }

        sourceScrollPosition = EditorGUILayout.BeginScrollView(sourceScrollPosition, GUILayout.Height(scrollHeight));
        for (int localeIndex = 0; localeIndex < localeOptions.Count; localeIndex++)
            DrawLocaleSourceGroup(profile, localeOptions[localeIndex], localeOptions);

        bool hasUnavailableSources = false;
        for (int i = 0; i < profile.sources.Count; i++)
        {
            GoogleSheetsPostImportSource source = profile.sources[i];
            if (source != null && FindLocaleOptionIndex(localeOptions, source.localeCode) < 0)
            {
                hasUnavailableSources = true;
                break;
            }
        }

        if (hasUnavailableSources)
        {
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Unavailable Locale Sources", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "These Sources reference a Locale that no longer exists. Move them to an available Locale or remove them.",
                MessageType.Warning);
            for (int i = 0; i < profile.sources.Count; i++)
            {
                GoogleSheetsPostImportSource source = profile.sources[i];
                if (source != null && FindLocaleOptionIndex(localeOptions, source.localeCode) < 0)
                    DrawSource(i, localeOptions);
            }
        }

        EditorGUILayout.EndScrollView();
    }

    private float GetSourceScrollHeight()
    {
        return Mathf.Max(MinSourceScrollHeight, position.height - SourceListFixedVerticalBudget);
    }

    private void DrawLocaleSourceGroup(
        GoogleSheetsPostImportProfile profile,
        LocaleOption locale,
        List<LocaleOption> localeOptions)
    {
        EditorGUILayout.Space(3f);
        using (new EditorGUILayout.HorizontalScope())
        {
            string suffix = IsLocaleCode(locale.Code, KoreanLocaleCode) ? " — Base" : string.Empty;
            EditorGUILayout.LabelField(locale.Label + suffix, EditorStyles.boldLabel);
            if (GUILayout.Button("+ Add Source", GUILayout.Width(110f)))
            {
                Undo.RecordObject(config, "Add Google Sheet Source");
                profile.sources.Add(new GoogleSheetsPostImportSource
                {
                    localeCode = locale.Code,
                    label = $"{locale.Code} Sheet {CountSourcesForLocale(profile.sources, locale.Code) + 1}"
                });
                SaveConfig();
                GUIUtility.ExitGUI();
            }
        }

        bool found = false;
        for (int i = 0; i < profile.sources.Count; i++)
        {
            GoogleSheetsPostImportSource source = profile.sources[i];
            if (source == null || !IsSameLocale(source.localeCode, locale.Code))
                continue;

            found = true;
            DrawSource(i, localeOptions);
        }

        if (!found)
            EditorGUILayout.LabelField("No Sources", EditorStyles.centeredGreyMiniLabel);
    }

    private void DrawSource(int index, List<LocaleOption> localeOptions)
    {
        GoogleSheetsPostImportProfile profile = ActiveProfile;
        if (profile == null || profile.sources == null || index < 0 || index >= profile.sources.Count)
            return;

        GoogleSheetsPostImportSource source = profile.sources[index];

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUI.BeginChangeCheck();

        using (new EditorGUILayout.HorizontalScope())
        {
            source.enabled = EditorGUILayout.Toggle(source.enabled, GUILayout.Width(20f));
            source.label = EditorGUILayout.TextField(source.label);

            int previousIndex = FindAdjacentSourceIndex(profile.sources, index, -1);
            using (new EditorGUI.DisabledScope(previousIndex < 0))
            {
                if (GUILayout.Button("Up", GUILayout.Width(36f)))
                {
                    Undo.RecordObject(config, "Move Google Sheet Source");
                    (profile.sources[previousIndex], profile.sources[index]) =
                        (profile.sources[index], profile.sources[previousIndex]);
                    SaveConfig();
                    GUIUtility.ExitGUI();
                }
            }

            int nextIndex = FindAdjacentSourceIndex(profile.sources, index, 1);
            using (new EditorGUI.DisabledScope(nextIndex < 0))
            {
                if (GUILayout.Button("Down", GUILayout.Width(52f)))
                {
                    Undo.RecordObject(config, "Move Google Sheet Source");
                    (profile.sources[nextIndex], profile.sources[index]) =
                        (profile.sources[index], profile.sources[nextIndex]);
                    SaveConfig();
                    GUIUtility.ExitGUI();
                }
            }

            if (GUILayout.Button("Remove", GUILayout.Width(68f)))
            {
                Undo.RecordObject(config, "Remove Google Sheet Source");
                profile.sources.RemoveAt(index);
                SaveConfig();
                GUIUtility.ExitGUI();
            }
        }

        DrawMoveToLocalePopup(source, localeOptions);
        source.shareUrl = EditorGUILayout.TextField("Share URL", source.shareUrl);

        if (EditorGUI.EndChangeCheck())
            SaveConfig();

        EditorGUILayout.EndVertical();
    }

    private void DrawActions()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Validate Selected", GUILayout.Height(32f)))
            {
                lastReport = BuildRecordsFromSelected(out _, true);
                LogReport(lastReport, false);
            }

            if (GUILayout.Button("Import Selected (Regenerate)", GUILayout.Height(32f)))
                ImportSelected();
        }
    }

    private void DrawReport(ImportReport report)
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Last Result", EditorStyles.boldLabel);

        MessageType type = report.Success ? (report.WarningCount > 0 ? MessageType.Warning : MessageType.Info) : MessageType.Error;
        EditorGUILayout.HelpBox(report.GetSummary(), type);

        if (report.Messages.Count <= 0)
            return;

        int count = Mathf.Min(report.Messages.Count, 12);
        for (int i = 0; i < count; i++)
            EditorGUILayout.LabelField(report.Messages[i], EditorStyles.wordWrappedMiniLabel);

        if (report.Messages.Count > count)
            EditorGUILayout.LabelField($"... {report.Messages.Count - count} more messages in Console.", EditorStyles.miniLabel);
    }

    private void ImportSelected()
    {
        GoogleSheetsPostImportProfile profile = ActiveProfile;
        ImportReport report = BuildRecordsFromSelected(profile, out List<ImportedPostRecord> records, true);
        lastReport = report;

        if (!report.Success)
        {
            LogReport(report, false);
            return;
        }

        if (!ValidateCommunityContentLocalizationTables(records, report))
        {
            lastReport = report;
            LogReport(report, false);
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog(
            "Regenerate Posts",
            $"This will delete all PostData assets in:\n{GetOutputFolder(profile)}\n\nNew posts: {records.Count}\n\nContinue?",
            "Import",
            "Cancel");

        if (!confirmed)
            return;

        try
        {
            HashSet<string> removedPostIds = FindRemovedPostIds(profile, records);
            SyncCommunityContentLocalization(records, report, removedPostIds);
            if (!report.Success)
            {
                lastReport = report;
                LogReport(report, false);
                return;
            }

            List<PostDataSO> posts = WritePostAssets(records, profile, report);
            AssignCommunityPostsToSearchDatabase(posts, profile.targetDatabase, report);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            report.ImportedCount = posts.Count;
            lastReport = report;
            LogReport(report, true);
        }
        catch (Exception exception)
        {
            report.Success = false;
            report.AddError($"Import failed: {exception.Message}");
            lastReport = report;
            Debug.LogException(exception);
            LogReport(report, false);
        }
    }

    private ImportReport BuildRecordsFromSelected(out List<ImportedPostRecord> records, bool showProgress)
    {
        return BuildRecordsFromSelected(ActiveProfile, out records, showProgress);
    }

    private ImportReport BuildRecordsFromSelected(
        GoogleSheetsPostImportProfile profile,
        out List<ImportedPostRecord> records,
        bool showProgress)
    {
        records = new List<ImportedPostRecord>();
        ImportReport report = new ImportReport();
        if (profile == null)
        {
            report.AddError("No import profile selected.");
            report.Success = false;
            return report;
        }

        List<GoogleSheetsPostImportSource> selectedSources = GetSelectedSources(profile);

        if (selectedSources.Count <= 0)
        {
            report.AddError("No enabled Google Sheet sources selected.");
            report.Success = false;
            return report;
        }

        SpriteLookup spriteLookup = SpriteLookup.Build(report);
        System.Random random = new System.Random();
        List<ParsedSheetRows> parsedSheets = new List<ParsedSheetRows>();
        HashSet<string> reservedAuthorIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool hasKoreanSource = false;

        for (int i = 0; i < selectedSources.Count; i++)
        {
            GoogleSheetsPostImportSource source = selectedSources[i];
            string label = GetSourceLabel(source, i);
            string localeCode = NormalizeLocaleCode(source.localeCode);
            if (string.IsNullOrEmpty(localeCode))
            {
                report.AddError($"{label}: Locale is required.");
                continue;
            }

            hasKoreanSource |= IsLocaleCode(localeCode, KoreanLocaleCode);

            if (!TryCreateCsvExportUrl(source.shareUrl, out string exportUrl, out string urlError, report))
            {
                report.AddError($"{label}: {urlError}");
                continue;
            }

            if (!TryDownloadText(exportUrl, label, showProgress, out string csvText, out string downloadError))
            {
                report.AddError($"{label}: {downloadError}");
                continue;
            }

            if (!TryParseCsv(csvText, out List<string[]> rows, out string parseError))
            {
                report.AddError($"{label}: {parseError}");
                continue;
            }

            parsedSheets.Add(new ParsedSheetRows(label, localeCode, rows));
            if (IsLocaleCode(localeCode, KoreanLocaleCode))
                CollectExplicitAuthorIds(rows, reservedAuthorIds);
        }

        if (!hasKoreanSource)
            report.AddError($"At least one enabled '{KoreanLocaleCode}' source is required.");

        ProfileRegistry profileRegistry = new ProfileRegistry(profile, random, report, reservedAuthorIds);
        int postNumber = 1;
        Dictionary<string, ImportedPostRecord> recordsByPostId =
            new Dictionary<string, ImportedPostRecord>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < parsedSheets.Count; i++)
        {
            ParsedSheetRows sheet = parsedSheets[i];
            if (!IsLocaleCode(sheet.LocaleCode, KoreanLocaleCode))
                continue;

            TryAppendKoreanRows(
                sheet.Label,
                sheet.Rows,
                spriteLookup,
                profileRegistry,
                records,
                recordsByPostId,
                ref postNumber,
                report);
        }

        for (int i = 0; i < parsedSheets.Count; i++)
        {
            ParsedSheetRows sheet = parsedSheets[i];
            if (IsLocaleCode(sheet.LocaleCode, KoreanLocaleCode))
                continue;

            ApplyLocalizedRows(
                sheet.Label,
                sheet.LocaleCode,
                sheet.Rows,
                recordsByPostId,
                report);
        }

        EnsureLocaleCoverage(records, parsedSheets, report);

        if (profileRegistry.Changed)
        {
            if (profile.profilePool != null)
                EditorUtility.SetDirty(profile.profilePool);

            SaveConfig();
        }

        report.Success = report.ErrorCount <= 0;
        report.ValidRecordCount = records.Count;
        return report;
    }

    private static void CollectExplicitAuthorIds(List<string[]> rows, HashSet<string> reservedAuthorIds)
    {
        if (rows == null || rows.Count <= 0 || reservedAuthorIds == null)
            return;

        SheetColumns columns = SheetColumns.FromHeader(rows[0]);
        if (!columns.IsValid || columns.AuthorId < 0)
            return;

        for (int i = 1; i < rows.Count; i++)
        {
            string[] row = rows[i];
            if (IsRowEmpty(row) || IsRepeatedHeaderRow(row, columns))
                continue;

            string content = GetCell(row, columns.Content);
            if (string.IsNullOrWhiteSpace(content))
                continue;

            string authorId = NormalizeAuthorId(GetCell(row, columns.AuthorId));
            if (!string.IsNullOrEmpty(authorId))
                reservedAuthorIds.Add(authorId);
        }
    }

    private void DrawImportProfileSelector()
    {
        EnsureImportProfiles(config);
        if (config == null)
            return;

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("Import Profile", EditorStyles.boldLabel, GUILayout.Width(110f));

            string[] profileNames = GetImportProfileNames();
            EditorGUI.BeginChangeCheck();
            int nextIndex = EditorGUILayout.Popup(config.activeProfileIndex, profileNames);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(config, "Select Post Import Profile");
                config.activeProfileIndex = Mathf.Clamp(nextIndex, 0, config.importProfiles.Count - 1);
                SaveConfig();
                GUIUtility.ExitGUI();
            }

            if (GUILayout.Button("Add", GUILayout.Width(48f)))
            {
                Undo.RecordObject(config, "Add Post Import Profile");
                config.importProfiles.Add(CreateDefaultImportProfile($"Profile {config.importProfiles.Count + 1}"));
                config.activeProfileIndex = config.importProfiles.Count - 1;
                SaveConfig();
                GUIUtility.ExitGUI();
            }

            if (GUILayout.Button("Duplicate", GUILayout.Width(78f)))
            {
                Undo.RecordObject(config, "Duplicate Post Import Profile");
                GoogleSheetsPostImportProfile copy = CloneImportProfile(ActiveProfile, GetUniqueProfileName(ActiveProfile?.name ?? "Profile"));
                config.importProfiles.Insert(config.activeProfileIndex + 1, copy);
                config.activeProfileIndex++;
                SaveConfig();
                GUIUtility.ExitGUI();
            }

            using (new EditorGUI.DisabledScope(config.importProfiles.Count <= 1))
            {
                if (GUILayout.Button("Remove", GUILayout.Width(68f)))
                {
                    Undo.RecordObject(config, "Remove Post Import Profile");
                    config.importProfiles.RemoveAt(config.activeProfileIndex);
                    config.activeProfileIndex = Mathf.Clamp(config.activeProfileIndex, 0, config.importProfiles.Count - 1);
                    SaveConfig();
                    GUIUtility.ExitGUI();
                }
            }
        }

        GoogleSheetsPostImportProfile profile = ActiveProfile;
        if (profile == null)
            return;

        EditorGUI.BeginChangeCheck();
        profile.name = EditorGUILayout.TextField("Profile Name", profile.name);
        if (EditorGUI.EndChangeCheck())
            SaveConfig();
    }


    private static string NormalizeAuthorId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static string NormalizeLocaleCode(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().Replace('_', '-').ToLowerInvariant();
    }

    private static List<LocaleOption> GetProjectLocaleOptions()
    {
        List<LocaleOption> result = new List<LocaleOption>();
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<Locale> locales = LocalizationEditorSettings.GetLocales();
        for (int i = 0; i < locales.Count; i++)
        {
            Locale locale = locales[i];
            if (locale == null)
                continue;

            string code = NormalizeLocaleCode(locale.Identifier.Code);
            if (string.IsNullOrEmpty(code) || !seen.Add(code))
                continue;

            string label = string.IsNullOrWhiteSpace(locale.LocaleName)
                ? code
                : $"{locale.LocaleName} [{code}]";
            result.Add(new LocaleOption(code, label));
        }

        result.Sort((left, right) =>
        {
            if (IsLocaleCode(left.Code, KoreanLocaleCode))
                return IsLocaleCode(right.Code, KoreanLocaleCode) ? 0 : -1;
            if (IsLocaleCode(right.Code, KoreanLocaleCode))
                return 1;
            return string.Compare(left.Label, right.Label, StringComparison.OrdinalIgnoreCase);
        });
        return result;
    }

    private static string[] GetLocaleOptionLabels(IReadOnlyList<LocaleOption> localeOptions)
    {
        string[] labels = new string[localeOptions != null ? localeOptions.Count : 0];
        for (int i = 0; i < labels.Length; i++)
            labels[i] = localeOptions[i].Label;
        return labels;
    }

    private static int FindLocaleOptionIndex(IReadOnlyList<LocaleOption> localeOptions, string localeCode)
    {
        if (localeOptions == null)
            return -1;

        for (int i = 0; i < localeOptions.Count; i++)
        {
            if (IsSameLocale(localeOptions[i].Code, localeCode))
                return i;
        }

        return -1;
    }

    private static bool IsSameLocale(string left, string right)
    {
        return string.Equals(
            NormalizeLocaleCode(left),
            NormalizeLocaleCode(right),
            StringComparison.OrdinalIgnoreCase);
    }

    private static int CountSourcesForLocale(
        IReadOnlyList<GoogleSheetsPostImportSource> sources,
        string localeCode)
    {
        int count = 0;
        if (sources == null)
            return count;

        for (int i = 0; i < sources.Count; i++)
        {
            GoogleSheetsPostImportSource source = sources[i];
            if (source != null && IsSameLocale(source.localeCode, localeCode))
                count++;
        }

        return count;
    }

    private static int FindAdjacentSourceIndex(
        IReadOnlyList<GoogleSheetsPostImportSource> sources,
        int sourceIndex,
        int direction)
    {
        if (sources == null || sourceIndex < 0 || sourceIndex >= sources.Count || direction == 0)
            return -1;

        GoogleSheetsPostImportSource source = sources[sourceIndex];
        if (source == null)
            return -1;

        int step = direction < 0 ? -1 : 1;
        for (int i = sourceIndex + step; i >= 0 && i < sources.Count; i += step)
        {
            GoogleSheetsPostImportSource candidate = sources[i];
            if (candidate != null && IsSameLocale(candidate.localeCode, source.localeCode))
                return i;
        }

        return -1;
    }

    private void DrawMoveToLocalePopup(
        GoogleSheetsPostImportSource source,
        IReadOnlyList<LocaleOption> localeOptions)
    {
        if (source == null || localeOptions == null || localeOptions.Count <= 0)
            return;

        int currentIndex = FindLocaleOptionIndex(localeOptions, source.localeCode);
        if (currentIndex >= 0)
        {
            int selectedIndex = EditorGUILayout.Popup(
                "Move to Locale",
                currentIndex,
                GetLocaleOptionLabels(localeOptions));
            if (selectedIndex == currentIndex)
                return;

            MoveSourceToLocale(source, localeOptions[selectedIndex].Code);
            return;
        }

        string unavailableCode = NormalizeLocaleCode(source.localeCode);
        string[] labels = new string[localeOptions.Count + 1];
        labels[0] = $"Unavailable [{unavailableCode}]";
        for (int i = 0; i < localeOptions.Count; i++)
            labels[i + 1] = localeOptions[i].Label;

        int selection = EditorGUILayout.Popup("Move to Locale", 0, labels);
        if (selection > 0)
            MoveSourceToLocale(source, localeOptions[selection - 1].Code);
    }

    private void MoveSourceToLocale(GoogleSheetsPostImportSource source, string localeCode)
    {
        Undo.RecordObject(config, "Move Google Sheet Source to Locale");
        source.localeCode = NormalizeLocaleCode(localeCode);
        SaveConfig();
        GUIUtility.ExitGUI();
    }

    private static bool TryAppendKoreanRows(
        string label,
        List<string[]> rows,
        SpriteLookup spriteLookup,
        ProfileRegistry profileRegistry,
        List<ImportedPostRecord> records,
        Dictionary<string, ImportedPostRecord> recordsByPostId,
        ref int postNumber,
        ImportReport report)
    {
        if (rows.Count <= 0)
        {
            report.AddError($"{label}: CSV is empty.");
            return false;
        }

        SheetColumns columns = SheetColumns.FromHeader(rows[0]);
        if (!columns.IsValid)
        {
            report.AddError($"{label}: CSV must include 글 id, 제목, 내용 columns.");
            return false;
        }

        int imported = 0;
        int skipped = 0;
        for (int i = 1; i < rows.Count; i++)
        {
            string[] row = rows[i];
            if (IsRowEmpty(row))
            {
                skipped++;
                continue;
            }

            if (IsRepeatedHeaderRow(row, columns))
            {
                skipped++;
                continue;
            }

            string content = GetCell(row, columns.Content);
            if (string.IsNullOrWhiteSpace(content))
            {
                skipped++;
                continue;
            }

            string postId = GetCell(row, columns.PostId);
            if (string.IsNullOrWhiteSpace(postId))
            {
                report.AddError($"{label} row {i + 1}: 글 id is required for community post localization.");
                continue;
            }

            postId = postId.Trim();
            if (recordsByPostId.ContainsKey(postId))
            {
                report.AddError($"{label} row {i + 1}: duplicate Korean 글 id '{postId}'.");
                continue;
            }

            string title = GetCell(row, columns.Title);
            if (string.IsNullOrWhiteSpace(title))
                title = CreateFallbackTitle(content, postNumber);

            PostAuthorProfile profile = profileRegistry.Resolve(
                GetCell(row, columns.AuthorId));

            Sprite imageSprite = null;
            ParsePostImageReference(
                GetCell(row, columns.ImageSprite),
                label,
                i + 1,
                report,
                out string spriteReference,
                out float imageFilterStrength);
            if (!string.IsNullOrWhiteSpace(spriteReference))
                imageSprite = spriteLookup.Resolve(spriteReference, label, i + 1, report);

            ImportedComments comments = GetKoreanComments(
                row,
                columns.CommentGroupColumns,
                spriteLookup,
                label,
                i + 1,
                postId,
                title,
                report);
            ImportedPostRecord record = new ImportedPostRecord
            {
                PostId = postId,
                PostNumber = postNumber,
                AuthorId = profile.authorId,
                DateText = string.Empty,
                Title = title,
                Content = content,
                Comments = comments.Texts,
                CommentParentIndices = comments.ParentIndices,
                ImageSprite = imageSprite,
                ImageFilterStrength = imageFilterStrength,
                CommentImageSprites = comments.ImageSprites
            };
            record.Localizations.Add(
                KoreanLocaleCode,
                new ImportedPostLocalization(title, content, comments.Texts));
            records.Add(record);
            recordsByPostId.Add(postId, record);

            imported++;
            postNumber++;
        }

        report.SkippedRowCount += skipped;
        report.AddInfo($"{label}: {imported} rows imported, {skipped} rows skipped.");
        return true;
    }

    private static bool ApplyLocalizedRows(
        string label,
        string localeCode,
        List<string[]> rows,
        IReadOnlyDictionary<string, ImportedPostRecord> recordsByPostId,
        ImportReport report)
    {
        if (rows == null || rows.Count <= 0)
        {
            report.AddError($"{label} [{localeCode}]: CSV is empty.");
            return false;
        }

        SheetColumns columns = SheetColumns.FromHeader(rows[0]);
        if (!columns.IsValid)
        {
            report.AddError($"{label} [{localeCode}]: CSV must include 글 id, 제목, 내용 columns.");
            return false;
        }

        int imported = 0;
        int skipped = 0;
        for (int i = 1; i < rows.Count; i++)
        {
            string[] row = rows[i];
            if (IsRowEmpty(row) || IsRepeatedHeaderRow(row, columns))
            {
                skipped++;
                continue;
            }

            string postId = GetCell(row, columns.PostId);
            if (string.IsNullOrWhiteSpace(postId))
            {
                skipped++;
                continue;
            }

            postId = postId.Trim();
            if (!recordsByPostId.TryGetValue(postId, out ImportedPostRecord record))
            {
                report.AddWarning($"{label} [{localeCode}] row {i + 1}: 글 id '{postId}' does not exist in Korean sources and was ignored.");
                continue;
            }

            if (record.Localizations.ContainsKey(localeCode))
            {
                report.AddError($"{label} [{localeCode}] row {i + 1}: duplicate 글 id '{postId}' for Locale '{localeCode}'.");
                continue;
            }

            string[] comments = GetLocalizedComments(
                row,
                columns.CommentGroupColumns);
            record.Localizations.Add(
                localeCode,
                new ImportedPostLocalization(
                    GetCell(row, columns.Title),
                    GetCell(row, columns.Content),
                    comments));
            imported++;
        }

        report.SkippedRowCount += skipped;
        report.AddInfo($"{label} [{localeCode}]: {imported} localized rows matched, {skipped} rows skipped.");
        return true;
    }

    private static void EnsureLocaleCoverage(
        IReadOnlyList<ImportedPostRecord> records,
        IReadOnlyList<ParsedSheetRows> parsedSheets,
        ImportReport report)
    {
        HashSet<string> localeCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (parsedSheets != null)
        {
            for (int i = 0; i < parsedSheets.Count; i++)
            {
                string localeCode = NormalizeLocaleCode(parsedSheets[i].LocaleCode);
                if (!string.IsNullOrEmpty(localeCode) && !IsLocaleCode(localeCode, KoreanLocaleCode))
                    localeCodes.Add(localeCode);
            }
        }

        StringTableCollection collection =
            LocalizationEditorSettings.GetStringTableCollection(CommunityContentTableName);
        if (collection != null)
        {
            IReadOnlyList<StringTable> tables = collection.StringTables;
            for (int i = 0; i < tables.Count; i++)
            {
                StringTable table = tables[i];
                string localeCode = table != null
                    ? NormalizeLocaleCode(table.LocaleIdentifier.Code)
                    : string.Empty;
                if (!string.IsNullOrEmpty(localeCode) && !IsLocaleCode(localeCode, KoreanLocaleCode))
                    localeCodes.Add(localeCode);
            }
        }

        foreach (string localeCode in localeCodes)
        {
            int missingCount = 0;
            for (int i = 0; i < records.Count; i++)
            {
                ImportedPostRecord record = records[i];
                if (record == null || record.Localizations.ContainsKey(localeCode))
                    continue;

                record.Localizations.Add(
                    localeCode,
                    new ImportedPostLocalization(
                        string.Empty,
                        string.Empty,
                        Array.Empty<string>()));
                missingCount++;
            }

            if (missingCount > 0)
            {
                report.AddWarning(
                    $"Locale '{localeCode}' is missing {missingCount} Korean posts. Those posts will be hidden in that locale.");
            }
        }
    }

    private static List<PostDataSO> WritePostAssets(
        IReadOnlyList<ImportedPostRecord> records,
        GoogleSheetsPostImportProfile profile,
        ImportReport report)
    {
        string outputFolder = GetOutputFolder(profile);
        EnsureOutputFolder(outputFolder);
        DeletePostAssetsInFolder(outputFolder, report);

        List<PostDataSO> posts = new List<PostDataSO>();

        AssetDatabase.StartAssetEditing();
        try
        {
            for (int i = 0; i < records.Count; i++)
            {
                ImportedPostRecord record = records[i];
                string assetPath = GetPostAssetPath(outputFolder, record.PostNumber);
                PostDataSO post = ScriptableObject.CreateInstance<PostDataSO>();
                post.SetData(
                    record.PostNumber,
                    record.AuthorId,
                    record.DateText,
                    record.Title,
                    record.Content,
                    record.Comments,
                    record.ImageSprite,
                    record.CommentImageSprites,
                    postId: record.PostId,
                    commentParentIndices: record.CommentParentIndices,
                    imageFilterStrength: record.ImageFilterStrength);
                AssetDatabase.CreateAsset(post, assetPath);
                EditorUtility.SetDirty(post);
                posts.Add(post);
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        return posts;
    }

    private static bool ValidateCommunityContentLocalizationTables(
        IReadOnlyList<ImportedPostRecord> records,
        ImportReport report)
    {
        return TryGetCommunityContentLocalizationTables(
            GetImportedLocaleCodes(records),
            report,
            out _,
            out _);
    }

    private static void SyncCommunityContentLocalization(
        IReadOnlyList<ImportedPostRecord> records,
        ImportReport report,
        ISet<string> removedPostIds)
    {
        List<string> localeCodes = GetImportedLocaleCodes(records);
        if (!TryGetCommunityContentLocalizationTables(
                localeCodes,
                report,
                out StringTableCollection collection,
                out Dictionary<string, StringTable> tablesByLocale))
        {
            return;
        }

        var commentCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (ImportedPostRecord record in records)
            commentCounts[record.PostId] = record.Comments?.Length ?? 0;
        int removedKeyCount = CommunityLocalizationCleanup.Reconcile(
            collection.SharedData, collection.StringTables, commentCounts, removedPostIds);

        int addedKeyCount = 0;
        Dictionary<string, int> updatedCounts =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < localeCodes.Count; i++)
            updatedCounts[localeCodes[i]] = 0;

        for (int i = 0; i < records.Count; i++)
        {
            ImportedPostRecord record = records[i];
            if (record == null || string.IsNullOrWhiteSpace(record.PostId))
                continue;

            foreach (KeyValuePair<string, ImportedPostLocalization> pair in record.Localizations)
            {
                string localeCode = pair.Key;
                ImportedPostLocalization localization = pair.Value;
                if (localization == null || !tablesByLocale.TryGetValue(localeCode, out StringTable table))
                    continue;

                WriteCommunityContentLocalizationEntry(
                    collection,
                    table,
                    localeCode,
                    BuildCommunityPostLocalizationKey(record.PostId, "title"),
                    localization.Title,
                    report,
                    ref addedKeyCount,
                    updatedCounts);

                WriteCommunityContentLocalizationEntry(
                    collection,
                    table,
                    localeCode,
                    BuildCommunityPostLocalizationKey(record.PostId, "content"),
                    localization.Content,
                    report,
                    ref addedKeyCount,
                    updatedCounts);

                string[] comments = localization.Comments ?? Array.Empty<string>();
                int commentCount = Math.Min(comments.Length, commentCounts[record.PostId]);
                if (comments.Length > commentCount)
                    report.AddWarning($"{record.PostId} [{localeCode}]: ignored {comments.Length - commentCount} comments beyond the Korean source's {commentCount} comments.");
                CommunityLocalizationCleanup.PruneLocaleComments(
                    collection.SharedData, table, record.PostId, commentCount);
                WriteCommunityContentLocalizationEntry(
                    collection,
                    table,
                    localeCode,
                    BuildCommunityPostLocalizationKey(record.PostId, "commentCount"),
                    commentCount.ToString(),
                    report,
                    ref addedKeyCount,
                    updatedCounts);

                for (int commentIndex = 0; commentIndex < commentCount; commentIndex++)
                {
                    string comment = comments[commentIndex] ?? string.Empty;
                    if (IsLocaleCode(localeCode, KoreanLocaleCode)
                        && record.CommentParentIndices != null
                        && commentIndex < record.CommentParentIndices.Length
                        && record.CommentParentIndices[commentIndex] >= 0)
                    {
                        comment = "@" + comment;
                    }

                    WriteCommunityContentLocalizationEntry(
                        collection,
                        table,
                        localeCode,
                        BuildCommunityCommentLocalizationKey(record.PostId, commentIndex),
                        comment,
                        report,
                        ref addedKeyCount,
                        updatedCounts);
                }
            }
        }

        MarkCommunityContentCollectionDirty(collection);
        LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(collection, collection);
        collection.RefreshAddressables();

        List<string> updateSummaries = new List<string>();
        for (int i = 0; i < localeCodes.Count; i++)
        {
            string localeCode = localeCodes[i];
            updateSummaries.Add($"{localeCode} updated: {updatedCounts[localeCode]}");
        }

        report.AddInfo(
            $"{CommunityContentTableName}: localization synchronized. Removed obsolete keys: {removedKeyCount}, added keys: {addedKeyCount}, {string.Join(", ", updateSummaries)}.");
    }

    private static HashSet<string> FindRemovedPostIds(
        GoogleSheetsPostImportProfile profile, IReadOnlyList<ImportedPostRecord> records)
    {
        var currentIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (ImportedPostRecord record in records)
            currentIds.Add(record.PostId);

        var removed = new HashSet<string>(StringComparer.Ordinal);
        var retainedElsewhere = new HashSet<string>(StringComparer.Ordinal);
        string outputPrefix = GetOutputFolder(profile).TrimEnd('/') + "/";
        foreach (string guid in AssetDatabase.FindAssets("t:PostDataSO", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var post = AssetDatabase.LoadAssetAtPath<PostDataSO>(path);
            if (post == null || string.IsNullOrWhiteSpace(post.PostId))
                continue;
            if (!path.StartsWith(outputPrefix, StringComparison.OrdinalIgnoreCase))
                retainedElsewhere.Add(post.PostId);
            else if (!currentIds.Contains(post.PostId))
                removed.Add(post.PostId);
        }
        removed.ExceptWith(retainedElsewhere);
        return removed;
    }

    private static bool TryGetCommunityContentLocalizationTables(
        IReadOnlyList<string> localeCodes,
        ImportReport report,
        out StringTableCollection collection,
        out Dictionary<string, StringTable> tablesByLocale)
    {
        collection = LocalizationEditorSettings.GetStringTableCollection(CommunityContentTableName);
        tablesByLocale = new Dictionary<string, StringTable>(StringComparer.OrdinalIgnoreCase);

        if (collection == null)
        {
            report.AddError($"String Table Collection '{CommunityContentTableName}' does not exist.");
            return false;
        }

        if (collection.SharedData == null)
        {
            report.AddError($"String Table Collection '{CommunityContentTableName}' has no Shared Table Data.");
            return false;
        }

        if (localeCodes == null || localeCodes.Count <= 0)
        {
            report.AddError("No Locale codes were found in imported community records.");
            return false;
        }

        bool success = true;
        for (int i = 0; i < localeCodes.Count; i++)
        {
            string localeCode = NormalizeLocaleCode(localeCodes[i]);
            if (string.IsNullOrEmpty(localeCode) || tablesByLocale.ContainsKey(localeCode))
                continue;

            StringTable table = FindStringTableByLocaleCode(collection, localeCode);
            if (table == null)
            {
                report.AddError($"String Table Collection '{CommunityContentTableName}' has no '{localeCode}' table.");
                success = false;
                continue;
            }

            tablesByLocale.Add(localeCode, table);
        }

        return success;
    }

    private static List<string> GetImportedLocaleCodes(IReadOnlyList<ImportedPostRecord> records)
    {
        HashSet<string> localeCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            KoreanLocaleCode
        };

        if (records != null)
        {
            for (int i = 0; i < records.Count; i++)
            {
                ImportedPostRecord record = records[i];
                if (record == null)
                    continue;

                foreach (string localeCode in record.Localizations.Keys)
                {
                    string normalized = NormalizeLocaleCode(localeCode);
                    if (!string.IsNullOrEmpty(normalized))
                        localeCodes.Add(normalized);
                }
            }
        }

        List<string> result = new List<string>(localeCodes);
        result.Sort((left, right) =>
        {
            if (IsLocaleCode(left, KoreanLocaleCode))
                return IsLocaleCode(right, KoreanLocaleCode) ? 0 : -1;
            if (IsLocaleCode(right, KoreanLocaleCode))
                return 1;
            return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
        });
        return result;
    }

    private static StringTable FindStringTableByLocaleCode(StringTableCollection collection, string localeCode)
    {
        if (collection == null || string.IsNullOrWhiteSpace(localeCode))
            return null;

        IReadOnlyList<StringTable> tables = collection.StringTables;
        for (int i = 0; i < tables.Count; i++)
        {
            StringTable table = tables[i];
            if (table != null && IsLocaleCode(table.LocaleIdentifier.Code, localeCode))
                return table;
        }

        return null;
    }

    private static bool IsLocaleCode(string code, string localeCode)
    {
        return string.Equals(code, localeCode, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(code)
                && code.StartsWith(localeCode + "-", StringComparison.OrdinalIgnoreCase));
    }

    private static void WriteCommunityContentLocalizationEntry(
        StringTableCollection collection,
        StringTable table,
        string localeCode,
        string key,
        string value,
        ImportReport report,
        ref int addedKeyCount,
        Dictionary<string, int> updatedCounts)
    {
        if (collection == null || collection.SharedData == null || string.IsNullOrWhiteSpace(key))
            return;

        SharedTableData.SharedTableEntry sharedEntry = collection.SharedData.GetEntry(key);
        if (sharedEntry == null)
        {
            sharedEntry = collection.SharedData.AddKey(key);
            addedKeyCount++;
            EditorUtility.SetDirty(collection.SharedData);
        }

        if (sharedEntry == null)
        {
            report.AddError($"{CommunityContentTableName}: failed to create localization key '{key}'.");
            return;
        }

        if (SetStringTableValue(table, sharedEntry.Id, value ?? string.Empty))
            updatedCounts[localeCode] = updatedCounts.TryGetValue(localeCode, out int count) ? count + 1 : 1;
    }

    private static bool SetStringTableValue(StringTable table, long sharedEntryId, string value)
    {
        if (table == null)
            return false;

        value ??= string.Empty;

        StringTableEntry entry = table.GetEntry(sharedEntryId);
        if (entry == null)
        {
            table.AddEntry(sharedEntryId, value);
            EditorUtility.SetDirty(table);
            return true;
        }

        if (string.Equals(entry.Value, value, StringComparison.Ordinal))
            return false;

        entry.Value = value;
        EditorUtility.SetDirty(table);
        return true;
    }

    private static void MarkCommunityContentCollectionDirty(StringTableCollection collection)
    {
        if (collection == null)
            return;

        EditorUtility.SetDirty(collection);
        if (collection.SharedData != null)
            EditorUtility.SetDirty(collection.SharedData);

        IReadOnlyList<StringTable> tables = collection.StringTables;
        for (int i = 0; i < tables.Count; i++)
        {
            if (tables[i] != null)
                EditorUtility.SetDirty(tables[i]);
        }
    }

    private static string BuildCommunityPostLocalizationKey(string postId, string role)
    {
        return string.IsNullOrWhiteSpace(postId) || string.IsNullOrWhiteSpace(role)
            ? string.Empty
            : $"community.post.{postId.Trim()}.{role.Trim()}";
    }

    private static string BuildCommunityCommentLocalizationKey(string postId, int index)
    {
        return string.IsNullOrWhiteSpace(postId) || index < 0
            ? string.Empty
            : $"community.post.{postId.Trim()}.comment.{index}";
    }

    private static void AssignCommunityPostsToSearchDatabase(IReadOnlyList<PostDataSO> posts, WebSearchDatabase database, ImportReport report)
    {
        if (database == null)
        {
            report.AddWarning("Target WebSearchDatabase is not selected. Post assets were created, but no database was updated.");
            return;
        }

        SerializedObject serializedDatabase = new SerializedObject(database);
        SerializedProperty postsProperty = serializedDatabase.FindProperty("posts");
        if (postsProperty == null)
        {
            report.AddWarning("WebSearchDatabase.posts property not found.");
            return;
        }

        postsProperty.arraySize = posts.Count;
        for (int i = 0; i < posts.Count; i++)
            postsProperty.GetArrayElementAtIndex(i).objectReferenceValue = posts[i];

        serializedDatabase.ApplyModifiedProperties();
        EditorUtility.SetDirty(database);

        string databasePath = AssetDatabase.GetAssetPath(database);
        report.AddInfo($"Assigned {posts.Count} posts to {databasePath}.");
    }

    private static bool TryDownloadText(string url, string label, bool showProgress, out string text, out string error)
    {
        text = string.Empty;
        error = string.Empty;

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            while (!operation.isDone)
            {
                if (showProgress && EditorUtility.DisplayCancelableProgressBar("Downloading Google Sheet", label, operation.progress))
                {
                    request.Abort();
                    EditorUtility.ClearProgressBar();
                    error = "Download canceled.";
                    return false;
                }

                Thread.Sleep(15);
            }

            if (showProgress)
                EditorUtility.ClearProgressBar();

            if (request.result != UnityWebRequest.Result.Success)
            {
                error = $"Download failed: {request.error}";
                return false;
            }

            text = request.downloadHandler.text;
            return true;
        }
    }

    private static bool TryCreateCsvExportUrl(string shareUrl, out string exportUrl, out string error, ImportReport report)
    {
        exportUrl = string.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(shareUrl))
        {
            error = "Share URL is empty.";
            return false;
        }

        string url = shareUrl.Trim();
        Match idMatch = Regex.Match(url, @"/spreadsheets/d/([A-Za-z0-9-_]+)");
        if (!idMatch.Success)
        {
            error = "Could not find spreadsheet id in URL.";
            return false;
        }

        Match gidMatch = Regex.Match(url, @"(?:[?#&]|^)gid=(\d+)");
        string gid = gidMatch.Success ? gidMatch.Groups[1].Value : "0";
        if (!gidMatch.Success)
            report.AddWarning("A sheet URL did not include gid; using gid=0.");

        exportUrl = $"https://docs.google.com/spreadsheets/d/{idMatch.Groups[1].Value}/export?format=csv&gid={gid}";
        return true;
    }

    private static bool TryParseCsv(string text, out List<string[]> rows, out string error)
    {
        rows = new List<string[]>();
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(text))
        {
            error = "CSV is empty.";
            return false;
        }

        List<string> row = new List<string>();
        StringBuilder cell = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char current = text[i];
            if (current == '"')
            {
                if (inQuotes && i + 1 < text.Length && text[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                    continue;
                }

                inQuotes = !inQuotes;
                continue;
            }

            if (current == ',' && !inQuotes)
            {
                row.Add(cell.ToString());
                cell.Clear();
                continue;
            }

            if ((current == '\n' || current == '\r') && !inQuotes)
            {
                if (current == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i++;

                row.Add(cell.ToString());
                rows.Add(row.ToArray());
                row.Clear();
                cell.Clear();
                continue;
            }

            cell.Append(current);
        }

        if (inQuotes)
        {
            error = "CSV has an unclosed quoted cell.";
            return false;
        }

        row.Add(cell.ToString());
        rows.Add(row.ToArray());
        return true;
    }

    private static string NormalizeCommentCell(string rawComment)
    {
        if (string.IsNullOrWhiteSpace(rawComment))
            return string.Empty;

        string normalized = rawComment.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        if (normalized.StartsWith("-", StringComparison.Ordinal))
            normalized = normalized.Substring(1).TrimStart();

        return normalized;
    }

    private static ImportedComments GetKoreanComments(
        string[] row,
        int[] commentGroupColumns,
        SpriteLookup spriteLookup,
        string label,
        int rowNumber,
        string postId,
        string title,
        ImportReport report)
    {
        if (row == null || commentGroupColumns == null || commentGroupColumns.Length <= 0)
            return ImportedComments.Empty;

        List<string> comments = new List<string>();
        List<int> commentParentIndices = new List<int>();
        List<Sprite> commentImages = new List<Sprite>();
        bool foundEmptySlot = false;
        int firstEmptySlot = -1;
        int latestRootCommentIndex = -1;
        int commentSlotCount = GetCommentSlotCount(row, commentGroupColumns);

        for (int i = 0; i < commentSlotCount; i++)
        {
            string comment = NormalizeCommentCell(
                GetCell(row, GetCommentColumnIndex(commentGroupColumns, i)));

            if (string.IsNullOrWhiteSpace(comment))
            {
                foundEmptySlot = true;
                if (firstEmptySlot < 0)
                    firstEmptySlot = i;
                continue;
            }

            if (foundEmptySlot)
            {
                string missingColumn = GetCommentSlotLabel(firstEmptySlot);
                string filledColumn = GetCommentSlotLabel(i);
                string postContext = string.IsNullOrWhiteSpace(title)
                    ? $"글 id '{postId}'"
                    : $"글 id '{postId}', 제목 '{title.Trim()}'";
                report.AddError(
                    $"{label} row {rowNumber} ({postContext}): '{missingColumn}' 칸이 비어 있는데 "
                    + $"뒤의 '{filledColumn}' 칸에 값이 있습니다. 댓글을 빈칸 없이 왼쪽부터 채우세요.");
                return ImportedComments.Empty;
            }

            if (!CommunityCommentImportUtility.TryParseCanonicalComment(
                    comment,
                    comments.Count,
                    ref latestRootCommentIndex,
                    out string displayText,
                    out int parentIndex,
                    out string parseError))
            {
                string commentLabel = GetCommentSlotLabel(i);
                string postContext = string.IsNullOrWhiteSpace(title)
                    ? $"글 id '{postId}'"
                    : $"글 id '{postId}', 제목 '{title.Trim()}'";
                report.AddError(
                    $"{label} row {rowNumber} ({postContext}), '{commentLabel}': {parseError}");
                return ImportedComments.Empty;
            }

            comments.Add(displayText);
            commentParentIndices.Add(parentIndex);
            commentImages.Add(ResolveCommentImageSprite(displayText, spriteLookup, label, rowNumber, report));
        }

        return new ImportedComments(
            comments.ToArray(),
            commentParentIndices.ToArray(),
            commentImages.ToArray());
    }

    private static string GetCommentSlotLabel(int slotIndex)
    {
        return slotIndex <= 0 ? "댓글" : $"댓글{slotIndex + 1}";
    }

    private static string[] GetLocalizedComments(
        string[] row,
        int[] commentGroupColumns)
    {
        if (row == null || commentGroupColumns == null || commentGroupColumns.Length <= 0)
            return Array.Empty<string>();

        List<string> comments = new List<string>();
        int availableCount = GetCommentSlotCount(row, commentGroupColumns);
        for (int i = 0; i < availableCount; i++)
        {
            string comment = NormalizeCommentCell(
                GetCell(row, GetCommentColumnIndex(commentGroupColumns, i)));
            if (string.IsNullOrWhiteSpace(comment))
                continue;

            comments.Add(comment);
        }

        return comments.ToArray();
    }

    private static int GetCommentSlotCount(string[] row, int[] commentGroupColumns)
    {
        if (row == null || commentGroupColumns == null || commentGroupColumns.Length <= 0)
            return 0;

        if (commentGroupColumns.Length == 1)
            return Mathf.Max(0, row.Length - commentGroupColumns[0]);

        return commentGroupColumns.Length;
    }

    private static int GetCommentColumnIndex(int[] commentGroupColumns, int slotIndex)
    {
        if (commentGroupColumns == null || commentGroupColumns.Length <= 0 || slotIndex < 0)
            return -1;

        return commentGroupColumns.Length == 1
            ? commentGroupColumns[0] + slotIndex
            : slotIndex < commentGroupColumns.Length ? commentGroupColumns[slotIndex] : -1;
    }

    private static Sprite ResolveCommentImageSprite(
        string comment,
        SpriteLookup spriteLookup,
        string label,
        int rowNumber,
        ImportReport report)
    {
        if (string.IsNullOrWhiteSpace(comment))
            return null;

        Match match = CommentImageTagRegex.Match(comment.Trim());
        if (!match.Success)
            return null;

        string spriteReference = match.Groups[1].Value.Trim();
        if (string.IsNullOrWhiteSpace(spriteReference))
            return null;

        return spriteLookup.Resolve(spriteReference, label, rowNumber, report);
    }

    private static GoogleSheetsPostImportConfig LoadOrCreateConfig()
    {
        GoogleSheetsPostImportConfig loaded = AssetDatabase.LoadAssetAtPath<GoogleSheetsPostImportConfig>(ConfigAssetPath);
        if (loaded != null)
        {
            EnsureImportProfiles(loaded);
            return loaded;
        }

        GoogleSheetsPostImportConfig created = CreateInstance<GoogleSheetsPostImportConfig>();
        EnsureImportProfiles(created);
        AssetDatabase.CreateAsset(created, ConfigAssetPath);
        AssetDatabase.SaveAssets();
        return created;
    }

    private static void EnsureImportProfiles(GoogleSheetsPostImportConfig config)
    {
        if (config == null)
            return;

        bool changed = false;
        if (config.importProfiles == null)
        {
            config.importProfiles = new List<GoogleSheetsPostImportProfile>();
            changed = true;
        }

        if (config.importProfiles.Count <= 0)
        {
            config.importProfiles.Add(CreateMigratedImportProfile(config));
            config.activeProfileIndex = 0;
            changed = true;
        }

        config.activeProfileIndex = Mathf.Clamp(config.activeProfileIndex, 0, config.importProfiles.Count - 1);
        for (int i = 0; i < config.importProfiles.Count; i++)
        {
            changed |= EnsureImportProfileDefaults(config.importProfiles[i], i);
        }

        if (changed && AssetDatabase.Contains(config))
        {
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }
    }

    private static GoogleSheetsPostImportProfile CreateMigratedImportProfile(GoogleSheetsPostImportConfig config)
    {
        GoogleSheetsPostImportProfile profile = CreateDefaultImportProfile("Default");
        if (config == null)
            return profile;

        profile.targetDatabase = config.targetDatabase != null ? config.targetDatabase : profile.targetDatabase;
        profile.profilePool = config.profilePool;
        profile.profiles = config.profiles ?? new List<PostAuthorProfile>();
        profile.sources = config.sources ?? new List<GoogleSheetsPostImportSource>();
        return profile;
    }

    private static GoogleSheetsPostImportProfile CreateDefaultImportProfile(string profileName)
    {
        return new GoogleSheetsPostImportProfile
        {
            name = string.IsNullOrWhiteSpace(profileName) ? "Profile" : profileName.Trim(),
            targetDatabase = AssetDatabase.LoadAssetAtPath<WebSearchDatabase>(DefaultSearchDatabasePath),
            profilePool = AssetDatabase.LoadAssetAtPath<PostAuthorProfilePool>(DefaultProfilePoolPath),
            outputFolderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(OutputFolder),
            outputFolder = OutputFolder,
            profiles = new List<PostAuthorProfile>(),
            sources = new List<GoogleSheetsPostImportSource>()
        };
    }

    private static GoogleSheetsPostImportProfile CloneImportProfile(
        GoogleSheetsPostImportProfile source,
        string profileName)
    {
        GoogleSheetsPostImportProfile profile = CreateDefaultImportProfile(profileName);
        if (source == null)
            return profile;

        profile.targetDatabase = source.targetDatabase;
        profile.profilePool = source.profilePool;
        profile.outputFolderAsset = ResolveOutputFolderAsset(source);
        profile.outputFolder = GetOutputFolder(source);
        profile.profiles = CloneProfiles(source.profiles);
        profile.sources = CloneSources(source.sources);
        return profile;
    }

    private static List<PostAuthorProfile> CloneProfiles(List<PostAuthorProfile> source)
    {
        List<PostAuthorProfile> copy = new List<PostAuthorProfile>();
        if (source == null)
            return copy;

        for (int i = 0; i < source.Count; i++)
        {
            PostAuthorProfile profile = source[i];
            if (profile == null)
                continue;

            copy.Add(new PostAuthorProfile
            {
                authorId = profile.authorId
            });
        }

        return copy;
    }

    private static List<GoogleSheetsPostImportSource> CloneSources(List<GoogleSheetsPostImportSource> source)
    {
        List<GoogleSheetsPostImportSource> copy = new List<GoogleSheetsPostImportSource>();
        if (source == null)
            return copy;

        for (int i = 0; i < source.Count; i++)
        {
            GoogleSheetsPostImportSource sheet = source[i];
            if (sheet == null)
                continue;

            copy.Add(new GoogleSheetsPostImportSource
            {
                enabled = sheet.enabled,
                localeCode = NormalizeLocaleCode(sheet.localeCode),
                label = sheet.label,
                shareUrl = sheet.shareUrl
            });
        }

        return copy;
    }

    private static bool EnsureImportProfileDefaults(GoogleSheetsPostImportProfile profile, int index)
    {
        if (profile == null)
            return false;

        bool changed = false;
        if (string.IsNullOrWhiteSpace(profile.name))
        {
            profile.name = $"Profile {index + 1}";
            changed = true;
        }

        if (profile.targetDatabase == null)
        {
            WebSearchDatabase defaultDatabase = AssetDatabase.LoadAssetAtPath<WebSearchDatabase>(DefaultSearchDatabasePath);
            if (defaultDatabase != null)
            {
                profile.targetDatabase = defaultDatabase;
                changed = true;
            }
        }

        if (string.IsNullOrWhiteSpace(profile.outputFolder))
        {
            profile.outputFolder = OutputFolder;
            changed = true;
        }

        if (profile.outputFolderAsset == null)
        {
            DefaultAsset folderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(GetOutputFolder(profile));
            if (folderAsset != null && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(folderAsset)))
            {
                profile.outputFolderAsset = folderAsset;
                changed = true;
            }
        }

        if (profile.profiles == null)
        {
            profile.profiles = new List<PostAuthorProfile>();
            changed = true;
        }

        if (profile.sources == null)
        {
            profile.sources = new List<GoogleSheetsPostImportSource>();
            changed = true;
        }
        else
        {
            for (int i = 0; i < profile.sources.Count; i++)
            {
                GoogleSheetsPostImportSource source = profile.sources[i];
                if (source == null)
                    continue;

                string localeCode = NormalizeLocaleCode(source.localeCode);
                if (string.IsNullOrEmpty(localeCode))
                    localeCode = KoreanLocaleCode;

                if (!string.Equals(source.localeCode, localeCode, StringComparison.Ordinal))
                {
                    source.localeCode = localeCode;
                    changed = true;
                }
            }
        }

        return changed;
    }

    private string[] GetImportProfileNames()
    {
        EnsureImportProfiles(config);
        if (config == null || config.importProfiles == null || config.importProfiles.Count <= 0)
            return new[] { "Default" };

        string[] names = new string[config.importProfiles.Count];
        for (int i = 0; i < names.Length; i++)
        {
            string profileName = config.importProfiles[i] != null ? config.importProfiles[i].name : string.Empty;
            names[i] = string.IsNullOrWhiteSpace(profileName) ? $"Profile {i + 1}" : profileName;
        }

        return names;
    }

    private string GetUniqueProfileName(string baseName)
    {
        string normalizedBase = string.IsNullOrWhiteSpace(baseName) ? "Profile" : baseName.Trim();
        string candidate = normalizedBase + " Copy";
        int suffix = 2;
        while (HasImportProfileName(candidate))
        {
            candidate = normalizedBase + " Copy " + suffix;
            suffix++;
        }

        return candidate;
    }

    private bool HasImportProfileName(string profileName)
    {
        if (config == null || config.importProfiles == null)
            return false;

        for (int i = 0; i < config.importProfiles.Count; i++)
        {
            string existingName = config.importProfiles[i] != null ? config.importProfiles[i].name : string.Empty;
            if (string.Equals(existingName, profileName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private void SaveConfig()
    {
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
    }

    private List<GoogleSheetsPostImportSource> GetSelectedSources(GoogleSheetsPostImportProfile profile)
    {
        List<GoogleSheetsPostImportSource> selected = new List<GoogleSheetsPostImportSource>();
        if (profile == null || profile.sources == null)
            return selected;

        for (int i = 0; i < profile.sources.Count; i++)
        {
            GoogleSheetsPostImportSource source = profile.sources[i];
            if (source != null && source.enabled && !string.IsNullOrWhiteSpace(source.shareUrl))
                selected.Add(source);
        }

        return selected;
    }

    private static void DeletePostAssetsInFolder(string outputFolder, ImportReport report)
    {
        if (!AssetDatabase.IsValidFolder(outputFolder))
            return;

        string[] guids = AssetDatabase.FindAssets("t:PostDataSO", new[] { outputFolder });
        for (int i = 0; i < guids.Length; i++)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrWhiteSpace(assetPath) || !assetPath.StartsWith(outputFolder + "/", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!AssetDatabase.DeleteAsset(assetPath))
                report.AddWarning($"Failed to delete existing post asset: {assetPath}");
        }
    }

    private static void EnsureOutputFolder(string outputFolder)
    {
        string normalized = NormalizeAssetFolder(outputFolder);
        if (string.Equals(normalized, "Assets", StringComparison.Ordinal))
            return;

        string[] parts = normalized.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            EnsureFolder(current, parts[i]);
            current += "/" + parts[i];
        }
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string path = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, folderName);
    }

    private static string GetPostAssetPath(string outputFolder, int postNumber)
    {
        return $"{NormalizeAssetFolder(outputFolder)}/{PostAssetFilePrefix}{postNumber:000}.asset";
    }

    private static string GetOutputFolder(GoogleSheetsPostImportProfile profile)
    {
        if (profile != null && TryGetFolderPath(profile.outputFolderAsset, out string assetFolder))
            return assetFolder;

        return NormalizeAssetFolder(profile != null ? profile.outputFolder : OutputFolder);
    }

    private static DefaultAsset ResolveOutputFolderAsset(GoogleSheetsPostImportProfile profile)
    {
        if (profile == null)
            return AssetDatabase.LoadAssetAtPath<DefaultAsset>(OutputFolder);

        if (TryGetFolderPath(profile.outputFolderAsset, out _))
            return profile.outputFolderAsset;

        return AssetDatabase.LoadAssetAtPath<DefaultAsset>(GetOutputFolder(profile));
    }

    private static bool TryGetFolderPath(DefaultAsset folderAsset, out string folderPath)
    {
        folderPath = string.Empty;
        if (folderAsset == null)
            return false;

        string path = AssetDatabase.GetAssetPath(folderAsset);
        if (string.IsNullOrWhiteSpace(path) || !AssetDatabase.IsValidFolder(path))
            return false;

        folderPath = NormalizeAssetFolder(path);
        return true;
    }

    private static string NormalizeAssetFolder(string folder)
    {
        string normalized = string.IsNullOrWhiteSpace(folder) ? OutputFolder : folder.Trim().Replace('\\', '/');
        normalized = normalized.TrimEnd('/');
        if (string.IsNullOrEmpty(normalized))
            return OutputFolder;

        if (!normalized.StartsWith("Assets", StringComparison.OrdinalIgnoreCase))
            normalized = "Assets/" + normalized.TrimStart('/');

        if (string.Equals(normalized, "Assets", StringComparison.OrdinalIgnoreCase))
            return "Assets";

        if (!normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            normalized = "Assets/" + normalized.Substring("Assets".Length).TrimStart('/');

        return normalized;
    }

    private static string GetCell(string[] row, int index)
    {
        if (row == null || index < 0 || index >= row.Length)
            return string.Empty;

        return row[index].Trim();
    }

    private static void ParsePostImageReference(
        string cellValue,
        string label,
        int rowNumber,
        ImportReport report,
        out string spriteReference,
        out float filterStrength)
    {
        spriteReference = string.IsNullOrWhiteSpace(cellValue)
            ? string.Empty
            : cellValue.Trim();
        filterStrength = 1f;

        if (string.IsNullOrEmpty(spriteReference))
            return;

        Match optionMatch = PostImageFilterOptionRegex.Match(spriteReference);
        if (!optionMatch.Success)
            return;

        spriteReference = optionMatch.Groups["sprite"].Value.Trim();
        string rawValue = optionMatch.Groups["value"].Value.Trim();

        if (string.IsNullOrEmpty(spriteReference))
        {
            report?.AddWarning($"{label} row {rowNumber}: Filter option has no photo filename.");
            return;
        }

        if (!rawValue.EndsWith("%", StringComparison.Ordinal))
        {
            report?.AddWarning(
                $"{label} row {rowNumber}: invalid photo Filter value '{rawValue}'. Use Filter=50%. The photo will use 100%.");
            return;
        }

        string numberText = rawValue.Substring(0, rawValue.Length - 1).Trim();
        if (!float.TryParse(
                numberText,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out float percent)
            || float.IsNaN(percent)
            || float.IsInfinity(percent))
        {
            report?.AddWarning(
                $"{label} row {rowNumber}: invalid photo Filter value '{rawValue}'. The photo will use 100%.");
            return;
        }

        if (percent < 0f || percent > 100f)
        {
            float clamped = Mathf.Clamp(percent, 0f, 100f);
            report?.AddWarning(
                $"{label} row {rowNumber}: photo Filter {percent}% is outside 0-100% and was clamped to {clamped}%.");
            percent = clamped;
        }

        filterStrength = percent * 0.01f;
    }

    private static string NormalizeHeaderName(string name)
    {
        return string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim().Replace(" ", string.Empty);
    }

    private static bool IsRowEmpty(string[] row)
    {
        if (row == null || row.Length <= 0)
            return true;

        for (int i = 0; i < row.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(row[i]))
                return false;
        }

        return true;
    }

    private static string CreateFallbackTitle(string content, int postNumber)
    {
        string normalized = (content ?? string.Empty).Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (normalized.Length > 32)
            return normalized.Substring(0, 32).TrimEnd() + "...";

        return !string.IsNullOrEmpty(normalized) ? normalized : $"Post {postNumber:000}";
    }

    private static string GetRandomProfileAuthorId(System.Random random)
    {
        string adjective = ProfileAdjectives[GetRandomIndex(random, ProfileAdjectives.Length)];
        string noun = ProfileNouns[GetRandomIndex(random, ProfileNouns.Length)];
        return adjective + noun;
    }

    private static int GetRandomIndex(System.Random random, int length)
    {
        if (length <= 0)
            return 0;

        return random != null ? random.Next(length) : UnityEngine.Random.Range(0, length);
    }

    private static bool IsLegacyGeneratedAuthorId(string authorId)
    {
        if (string.IsNullOrWhiteSpace(authorId) || !authorId.StartsWith("user_", StringComparison.OrdinalIgnoreCase))
            return false;

        string suffix = authorId.Substring("user_".Length);
        if (suffix.Length != 6)
            return false;

        for (int i = 0; i < suffix.Length; i++)
        {
            char c = suffix[i];
            bool valid = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
            if (!valid)
                return false;
        }

        return true;
    }

    private static bool IsRepeatedHeaderRow(string[] row, SheetColumns columns)
    {
        if (row == null || columns == null)
            return false;

        return IsHeaderCell(row, columns.Title, "제목")
            && IsHeaderCell(row, columns.Content, "내용")
            && (columns.AuthorId < 0 || IsHeaderCell(row, columns.AuthorId, "글쓴이", "아이디"));
    }

    private static bool IsHeaderCell(string[] row, int index, params string[] headerNames)
    {
        if (index < 0)
            return true;

        string value = NormalizeHeaderName(GetCell(row, index));
        for (int i = 0; i < headerNames.Length; i++)
        {
            if (string.Equals(value, NormalizeHeaderName(headerNames[i]), StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string GetSourceLabel(GoogleSheetsPostImportSource source, int index)
    {
        if (source != null && !string.IsNullOrWhiteSpace(source.label))
            return source.label.Trim();

        return $"Sheet {index + 1}";
    }

    private static void LogReport(ImportReport report, bool imported)
    {
        if (report == null)
            return;

        for (int i = 0; i < report.Messages.Count; i++)
        {
            string message = report.Messages[i];
            if (message.StartsWith("Error:", StringComparison.Ordinal))
                Debug.LogError(message);
            else if (message.StartsWith("Warning:", StringComparison.Ordinal))
                Debug.LogWarning(message);
            else
                Debug.Log(message);
        }

        if (!report.Success)
        {
            Debug.LogError(report.GetSummary());
            return;
        }

        if (report.WarningCount > 0)
            Debug.LogWarning(report.GetSummary());
        else if (imported)
            Debug.Log(report.GetSummary());
        else
            Debug.Log(report.GetSummary());
    }

    private readonly struct LocaleOption
    {
        public LocaleOption(string code, string label)
        {
            Code = code;
            Label = label;
        }

        public string Code { get; }
        public string Label { get; }
    }

    private sealed class ParsedSheetRows
    {
        public ParsedSheetRows(string label, string localeCode, List<string[]> rows)
        {
            Label = label;
            LocaleCode = localeCode;
            Rows = rows;
        }

        public string Label { get; }
        public string LocaleCode { get; }
        public List<string[]> Rows { get; }
    }

    private sealed class ProfileRegistry
    {
        private readonly GoogleSheetsPostImportProfile importProfile;
        private List<PostAuthorProfile> profiles;
        private readonly System.Random random;
        private readonly ImportReport report;
        private readonly HashSet<string> reservedAuthorIds;

        public bool Changed { get; private set; }

        public ProfileRegistry(
            GoogleSheetsPostImportProfile importProfile,
            System.Random random,
            ImportReport report,
            IEnumerable<string> reservedAuthorIds)
        {
            this.importProfile = importProfile;
            this.random = random;
            this.report = report;
            this.reservedAuthorIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (reservedAuthorIds != null)
            {
                foreach (string authorId in reservedAuthorIds)
                {
                    string normalized = NormalizeValue(authorId);
                    if (!string.IsNullOrEmpty(normalized))
                        this.reservedAuthorIds.Add(normalized);
                }
            }

            profiles = importProfile != null && importProfile.profilePool != null
                ? importProfile.profilePool.MutableProfiles
                : importProfile != null ? importProfile.profiles : null;

            if (this.importProfile.profilePool == null && this.importProfile.profiles == null)
            {
                this.importProfile.profiles = new List<PostAuthorProfile>();
                profiles = this.importProfile.profiles;
                Changed = true;
            }

            if (this.importProfile.profilePool != null && profiles == null)
                report.AddError("Post author profile pool has no profile list.");

            NormalizeProfiles();
            RemoveUnreferencedAuthoredProfiles();
            EnsureDefaultProfiles();
        }

        public PostAuthorProfile Resolve(string requestedAuthorId)
        {
            string authorId = NormalizeValue(requestedAuthorId);
            bool hasAuthor = !string.IsNullOrEmpty(authorId);

            if (hasAuthor && IsOfficialAuthorId(authorId))
                return CreateTransientProfile(authorId);

            if (hasAuthor)
            {
                PostAuthorProfile authorMatch = FindByAuthor(authorId);
                if (authorMatch != null)
                    return authorMatch;

                return AddProfile(authorId);
            }

            return GetRandomProfile();
        }

        private void NormalizeProfiles()
        {
            if (profiles == null)
                return;

            for (int i = profiles.Count - 1; i >= 0; i--)
            {
                PostAuthorProfile profile = profiles[i];
                if (profile == null)
                {
                    profiles.RemoveAt(i);
                    Changed = true;
                    continue;
                }

                string authorId = NormalizeValue(profile.authorId);
                if (string.IsNullOrEmpty(authorId) || IsLegacyGeneratedAuthorId(authorId))
                    authorId = CreateUniqueAuthorId();

                if (profile.authorId != authorId)
                {
                    profile.authorId = authorId;
                    Changed = true;
                }
            }
        }

        private void RemoveUnreferencedAuthoredProfiles()
        {
            if (profiles == null)
                return;

            int removedCount = 0;
            for (int i = profiles.Count - 1; i >= 0; i--)
            {
                PostAuthorProfile profile = profiles[i];
                if (profile == null
                    || IsReservedAuthorId(profile.authorId)
                    || IsGeneratedProfileAuthorId(profile.authorId))
                {
                    continue;
                }

                profiles.RemoveAt(i);
                removedCount++;
                Changed = true;
            }

            if (removedCount > 0)
                report.AddInfo($"Removed {removedCount} author profiles that are no longer referenced by the selected sheets.");
        }

        private void EnsureDefaultProfiles()
        {
            int created = 0;
            if (profiles == null)
                return;

            while (profiles.Count < DefaultProfileCount)
            {
                AddProfile(CreateUniqueAuthorId());
                created++;
            }

            if (created > 0)
                report.AddInfo($"Created {created} import profiles. Total profiles: {profiles.Count}.");
        }

        private PostAuthorProfile GetRandomProfile()
        {
            if (profiles == null || profiles.Count <= 0)
                return AddProfile(CreateUniqueAuthorId());

            List<PostAuthorProfile> candidates = new List<PostAuthorProfile>();
            for (int i = 0; i < profiles.Count; i++)
            {
                PostAuthorProfile profile = profiles[i];
                if (profile != null && !IsReservedAuthorId(profile.authorId))
                    candidates.Add(profile);
            }

            if (candidates.Count <= 0)
                return AddProfile(CreateUniqueAuthorId());

            int index = random != null ? random.Next(candidates.Count) : UnityEngine.Random.Range(0, candidates.Count);
            return candidates[index];
        }

        private PostAuthorProfile AddProfile(string authorId)
        {
            PostAuthorProfile profile = new PostAuthorProfile
            {
                authorId = NormalizeValue(authorId)
            };

            if (string.IsNullOrEmpty(profile.authorId))
                profile.authorId = CreateUniqueAuthorId();

            profiles?.Add(profile);
            Changed = true;
            return profile;
        }

        private static PostAuthorProfile CreateTransientProfile(string authorId)
        {
            return new PostAuthorProfile
            {
                authorId = NormalizeValue(authorId)
            };
        }

        private PostAuthorProfile FindByAuthor(string authorId)
        {
            if (profiles == null)
                return null;

            for (int i = 0; i < profiles.Count; i++)
            {
                PostAuthorProfile profile = profiles[i];
                if (profile != null && string.Equals(profile.authorId, authorId, StringComparison.OrdinalIgnoreCase))
                    return profile;
            }

            return null;
        }

        private string CreateUniqueAuthorId()
        {
            string authorId;
            int attempts = 0;
            do
            {
                authorId = GetRandomProfileAuthorId(random);
                attempts++;
                if (attempts > 100)
                    authorId += (random != null
                        ? random.Next(10, 100)
                        : UnityEngine.Random.Range(10, 100)).ToString();
            }
            while (FindByAuthor(authorId) != null || IsReservedAuthorId(authorId));

            return authorId;
        }

        private static string NormalizeValue(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static bool IsGeneratedProfileAuthorId(string authorId)
        {
            string normalized = NormalizeValue(authorId);
            if (string.IsNullOrEmpty(normalized))
                return false;

            for (int adjectiveIndex = 0; adjectiveIndex < ProfileAdjectives.Length; adjectiveIndex++)
            {
                string adjective = ProfileAdjectives[adjectiveIndex];
                if (!normalized.StartsWith(adjective, StringComparison.Ordinal))
                    continue;

                for (int nounIndex = 0; nounIndex < ProfileNouns.Length; nounIndex++)
                {
                    string generatedPrefix = adjective + ProfileNouns[nounIndex];
                    if (!normalized.StartsWith(generatedPrefix, StringComparison.Ordinal))
                        continue;

                    string suffix = normalized.Substring(generatedPrefix.Length);
                    if (suffix.Length == 0)
                        return true;

                    bool numericSuffix = true;
                    for (int i = 0; i < suffix.Length; i++)
                    {
                        if (!char.IsDigit(suffix[i]))
                        {
                            numericSuffix = false;
                            break;
                        }
                    }

                    if (numericSuffix)
                        return true;
                }
            }

            return false;
        }

        private bool IsReservedAuthorId(string authorId)
        {
            string normalized = NormalizeValue(authorId);
            return !string.IsNullOrEmpty(normalized) && reservedAuthorIds.Contains(normalized);
        }

        private static bool IsOfficialAuthorId(string authorId)
        {
            return !string.IsNullOrWhiteSpace(authorId)
                && authorId.IndexOf("Official", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    private sealed class SheetColumns
    {
        public int Title = -1;
        public int Content = -1;
        public int PostId = -1;
        public int ImageSprite = -1;
        public int AuthorId = -1;
        public int[] CommentGroupColumns = Array.Empty<int>();

        public bool IsValid => PostId >= 0 && Title >= 0 && Content >= 0;

        public static SheetColumns FromHeader(string[] header)
        {
            return new SheetColumns
            {
                Title = FindColumn(header, "제목", "title"),
                Content = FindColumn(header, "내용", "content"),
                PostId = FindColumn(header, "글 id", "글id", "글 ID", "글ID", "post id", "postid", "post_id"),
                ImageSprite = FindColumn(header, "사진 파일명", "사진파일명", "사진파일명(비우면 없음)"),
                AuthorId = FindColumn(header, "글쓴이", "아이디", "글쓴이(비우면 랜덤)"),
                CommentGroupColumns = FindCommentGroupColumns(header)
            };
        }

        private static int FindColumn(string[] header, params string[] columnNames)
        {
            if (header == null)
                return -1;

            for (int i = 0; i < header.Length; i++)
            {
                string name = NormalizeHeaderName(header[i]);
                for (int j = 0; j < columnNames.Length; j++)
                {
                    if (string.Equals(name, NormalizeHeaderName(columnNames[j]), StringComparison.OrdinalIgnoreCase))
                        return i;
                }
            }

            return -1;
        }

        private static int[] FindCommentGroupColumns(string[] header)
        {
            if (header == null)
                return Array.Empty<int>();

            List<int> columns = new List<int>();
            for (int i = 0; i < header.Length; i++)
            {
                string name = NormalizeHeaderName(header[i]);
                if (string.IsNullOrEmpty(name))
                    continue;

                if (Regex.IsMatch(name, @"^댓글\d*$", RegexOptions.IgnoreCase)
                    || Regex.IsMatch(name, @"^comment\d*$", RegexOptions.IgnoreCase))
                    columns.Add(i);
            }

            return columns.ToArray();
        }

        private static string NormalizeHeaderName(string name)
        {
            return string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim().Replace(" ", string.Empty);
        }
    }

    private void DrawTargetDatabase()
    {
        GoogleSheetsPostImportProfile profile = ActiveProfile;
        if (profile == null)
            return;

        EditorGUI.BeginChangeCheck();
        WebSearchDatabase targetDatabase = (WebSearchDatabase)EditorGUILayout.ObjectField(
            "Target Database",
            profile.targetDatabase,
            typeof(WebSearchDatabase),
            false);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(config, "Set Target Database");
            profile.targetDatabase = targetDatabase;
            SaveConfig();
        }

        if (profile.targetDatabase == null)
            EditorGUILayout.HelpBox("Target Database is empty. Imported posts will not be assigned until a WebSearchDatabase is selected.", MessageType.Warning);

        EditorGUI.BeginChangeCheck();
        PostAuthorProfilePool profilePool = (PostAuthorProfilePool)EditorGUILayout.ObjectField(
            "Post Author Profile Pool",
            profile.profilePool,
            typeof(PostAuthorProfilePool),
            false);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(config, "Set Post Author Profile Pool");
            profile.profilePool = profilePool;
            SaveConfig();
        }

        EditorGUI.BeginChangeCheck();
        DefaultAsset outputFolderAsset = (DefaultAsset)EditorGUILayout.ObjectField(
            "Output Folder",
            ResolveOutputFolderAsset(profile),
            typeof(DefaultAsset),
            false);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(config, "Set Post Output Settings");
            if (outputFolderAsset != null && !TryGetFolderPath(outputFolderAsset, out _))
            {
                EditorUtility.DisplayDialog(
                    "Invalid Output Folder",
                    "Output Folder must be a folder asset from the Project window.",
                    "OK");
            }
            else
            {
                profile.outputFolderAsset = outputFolderAsset;
                profile.outputFolder = GetOutputFolder(profile);
            }

            SaveConfig();
        }

        int profileCount = profile.profilePool != null && profile.profilePool.Profiles != null
            ? profile.profilePool.Profiles.Count
            : profile.profiles != null ? profile.profiles.Count : 0;
        EditorGUILayout.LabelField($"Import Profiles: {profileCount} / {DefaultProfileCount}", EditorStyles.miniLabel);
    }

    private sealed class SpriteLookup
    {
        private readonly Dictionary<string, Sprite> spritesByName = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> duplicateKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> reportedDuplicateKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static SpriteLookup Build(ImportReport report)
        {
            SpriteLookup lookup = new SpriteLookup();
            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Sprites" });
            Array.Sort(guids, StringComparer.Ordinal);

            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrWhiteSpace(assetPath))
                    continue;

                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
                Array.Sort(assets, CompareUnityObjectsByName);

                for (int j = 0; j < assets.Length; j++)
                {
                    if (assets[j] is Sprite sprite)
                    {
                        lookup.AddKey(sprite.name, sprite);
                        lookup.AddKey(Path.GetFileNameWithoutExtension(assetPath), sprite);
                    }
                }
            }

            report.AddInfo($"Sprite lookup built from {lookup.spritesByName.Count} names under Assets/Sprites.");
            return lookup;
        }

        public Sprite Resolve(string reference, string label, int rowNumber, ImportReport report)
        {
            if (string.IsNullOrWhiteSpace(reference))
                return null;

            string trimmed = reference.Trim();
            Sprite directSprite = TryLoadDirectPath(trimmed);
            if (directSprite != null)
                return directSprite;

            string key = Path.GetFileNameWithoutExtension(trimmed);
            if (spritesByName.TryGetValue(key, out Sprite sprite))
            {
                if (duplicateKeys.Contains(key) && reportedDuplicateKeys.Add(key))
                    report.AddWarning($"Duplicate sprite name '{key}' found. First sorted match will be used.");

                return sprite;
            }

            report.AddError($"{label} row {rowNumber}: sprite not found for '{reference}'.");
            return null;
        }

        private static Sprite TryLoadDirectPath(string reference)
        {
            string normalized = reference.Replace('\\', '/');
            if (!normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                return null;

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(normalized);
            if (sprite != null)
                return sprite;

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(normalized);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Sprite found)
                    return found;
            }

            return null;
        }

        private void AddKey(string key, Sprite sprite)
        {
            if (string.IsNullOrWhiteSpace(key) || sprite == null)
                return;

            if (spritesByName.TryGetValue(key, out Sprite existingSprite))
            {
                if (existingSprite != sprite)
                    duplicateKeys.Add(key);

                return;
            }

            spritesByName.Add(key, sprite);
        }

        private static int CompareUnityObjectsByName(UnityEngine.Object a, UnityEngine.Object b)
        {
            string left = a != null ? a.name : string.Empty;
            string right = b != null ? b.name : string.Empty;
            return string.Compare(left, right, StringComparison.Ordinal);
        }
    }

    private sealed class ImportedPostRecord
    {
        public string PostId;
        public int PostNumber;
        public string AuthorId;
        public string DateText;
        public string Title;
        public string Content;
        public string[] Comments;
        public int[] CommentParentIndices;
        public Sprite ImageSprite;
        public float ImageFilterStrength = 1f;
        public Sprite[] CommentImageSprites;
        public readonly Dictionary<string, ImportedPostLocalization> Localizations =
            new Dictionary<string, ImportedPostLocalization>(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class ImportedPostLocalization
    {
        public ImportedPostLocalization(string title, string content, string[] comments)
        {
            Title = title ?? string.Empty;
            Content = content ?? string.Empty;
            Comments = comments ?? Array.Empty<string>();
        }

        public string Title { get; }
        public string Content { get; }
        public string[] Comments { get; }
    }

    private readonly struct ImportedComments
    {
        public static readonly ImportedComments Empty =
            new ImportedComments(
                Array.Empty<string>(),
                Array.Empty<int>(),
                Array.Empty<Sprite>());

        public readonly string[] Texts;
        public readonly int[] ParentIndices;
        public readonly Sprite[] ImageSprites;

        public ImportedComments(
            string[] texts,
            int[] parentIndices,
            Sprite[] imageSprites)
        {
            Texts = texts ?? Array.Empty<string>();
            ParentIndices = parentIndices ?? Array.Empty<int>();
            ImageSprites = imageSprites ?? Array.Empty<Sprite>();
        }
    }

    private sealed class ImportReport
    {
        public bool Success = true;
        public int ValidRecordCount;
        public int ImportedCount;
        public int SkippedRowCount;
        public int WarningCount;
        public int ErrorCount;
        public readonly List<string> Messages = new List<string>();

        public void AddInfo(string message)
        {
            Messages.Add($"Info: {message}");
        }

        public void AddWarning(string message)
        {
            WarningCount++;
            Messages.Add($"Warning: {message}");
        }

        public void AddError(string message)
        {
            ErrorCount++;
            Success = false;
            Messages.Add($"Error: {message}");
        }

        public string GetSummary()
        {
            string status = Success ? "Success" : "Failed";
            string summary = $"{status}. Valid records: {ValidRecordCount}, imported: {ImportedCount}, skipped rows: {SkippedRowCount}, warnings: {WarningCount}, errors: {ErrorCount}.";
            if (Success)
                return summary;

            for (int i = 0; i < Messages.Count; i++)
            {
                if (Messages[i].StartsWith("Error:", StringComparison.Ordinal))
                    return summary + "\n" + Messages[i];
            }

            return summary;
        }
    }
}

internal static class CommunityCommentImportUtility
{
    public static bool TryParseCanonicalComment(
        string normalizedComment,
        int commentIndex,
        ref int latestRootCommentIndex,
        out string displayText,
        out int parentIndex,
        out string error)
    {
        displayText = normalizedComment ?? string.Empty;
        parentIndex = -1;
        error = string.Empty;

        if (!displayText.StartsWith("@", StringComparison.Ordinal))
        {
            latestRootCommentIndex = commentIndex;
            return true;
        }

        displayText = StripLeadingReplyMarker(displayText);
        if (latestRootCommentIndex < 0)
        {
            error = "대댓글보다 앞에 일반 댓글이 있어야 합니다.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(displayText))
        {
            error = "대댓글 표시 문장이 비어 있습니다.";
            return false;
        }

        parentIndex = latestRootCommentIndex;
        return true;
    }

    public static string StripLeadingReplyMarker(string normalizedComment)
    {
        if (string.IsNullOrEmpty(normalizedComment)
            || !normalizedComment.StartsWith("@", StringComparison.Ordinal))
        {
            return normalizedComment ?? string.Empty;
        }

        return normalizedComment.Substring(1).TrimStart();
    }
}
#endif
