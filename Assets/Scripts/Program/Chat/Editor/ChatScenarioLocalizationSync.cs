#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Metadata;
using UnityEngine.Localization.Tables;

public sealed class ChatScenarioLocalizationSyncResult
{
    private readonly List<string> errors = new List<string>();

    public int ScenarioCount { get; internal set; }
    public int ExpectedKeyCount { get; internal set; }
    public int ReferencedKeyCount { get; internal set; }
    public int AddedKeyCount { get; internal set; }
    public int UpdatedKoreanCount { get; internal set; }
    public int OrphanCount { get; internal set; }
    public int RemovedOrphanCount { get; internal set; }
    public int ErrorCount => errors.Count;
    public bool Success => ErrorCount == 0;
    public IReadOnlyList<string> Errors => errors;

    internal void AddError(string message)
    {
        if (!string.IsNullOrWhiteSpace(message) && !errors.Contains(message))
            errors.Add(message);
    }

    public override string ToString()
    {
        return $"scenarios={ScenarioCount}, expected={ExpectedKeyCount}, referenced={ReferencedKeyCount}, "
            + $"added={AddedKeyCount}, ko-updated={UpdatedKoreanCount}, orphans={OrphanCount}, "
            + $"removed={RemovedOrphanCount}, errors={ErrorCount}";
    }
}

public readonly struct ChatScenarioLocalizationValueResult
{
    public string Key { get; }
    public string LocaleCode { get; }
    public string ExactValue { get; }
    public string Value { get; }
    public bool CollectionExists { get; }
    public bool LocaleExists { get; }
    public bool SharedEntryExists { get; }
    public bool EntryExists { get; }
    public bool UsedFallback { get; }
    public string Error { get; }
    public bool Success => CollectionExists && LocaleExists && SharedEntryExists;
    public bool HasExactValue => EntryExists && !string.IsNullOrWhiteSpace(ExactValue);

    internal ChatScenarioLocalizationValueResult(
        string key,
        string localeCode,
        string exactValue,
        string value,
        bool collectionExists,
        bool localeExists,
        bool sharedEntryExists,
        bool entryExists,
        bool usedFallback,
        string error)
    {
        Key = key ?? string.Empty;
        LocaleCode = localeCode ?? string.Empty;
        ExactValue = exactValue ?? string.Empty;
        Value = value ?? string.Empty;
        CollectionExists = collectionExists;
        LocaleExists = localeExists;
        SharedEntryExists = sharedEntryExists;
        EntryExists = entryExists;
        UsedFallback = usedFallback;
        Error = error ?? string.Empty;
    }
}

/// <summary>
/// Keeps authored chat graph text and the ChatText String Table Collection in sync.
/// Gameplay ids are never changed; only missing node ids and localization-only identities are generated.
/// </summary>
public static class ChatScenarioLocalizationSync
{
    public const string TableCollectionName = "ChatText";
    public const string GraphKeyPrefix = "graph/";

    private const string KoreanLocaleCode = "ko";
    private const string ContextCommentMarker = "[Chat Graph Sync]";

    private sealed class GraphReference
    {
        public string Key;
        public string Source;
        public string ScenarioName;
        public string AssetPath;
        public string NodeId;
        public string Role;
    }

    /// <summary>
    /// Ensures every registered project Locale has a ChatText String Table, then
    /// returns the locale codes backed by those tables. Korean locales are listed first.
    /// </summary>
    public static IReadOnlyList<string> GetAvailableLocaleCodes()
    {
        var ignoredResult = new ChatScenarioLocalizationSyncResult();
        StringTableCollection collection = GetCollection(ignoredResult, false);
        if (collection == null)
            return Array.Empty<string>();

        EnsureRegisteredLocaleTables(collection);

        var localeCodes = new List<string>();
        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<StringTable> tables = collection.StringTables;

        for (int i = 0; i < tables.Count; i++)
        {
            string code = tables[i]?.LocaleIdentifier.Code;
            if (!string.IsNullOrWhiteSpace(code) && seenCodes.Add(code))
                localeCodes.Add(code);
        }

        localeCodes.Sort(CompareLocaleCodes);
        return localeCodes;
    }

    private static void EnsureRegisteredLocaleTables(StringTableCollection collection)
    {
        if (collection == null)
            return;

        IReadOnlyList<UnityEngine.Localization.Locale> registeredLocales =
            LocalizationEditorSettings.GetLocales();
        for (int i = 0; i < registeredLocales.Count; i++)
        {
            UnityEngine.Localization.Locale locale = registeredLocales[i];
            if (locale == null
                || string.IsNullOrWhiteSpace(locale.Identifier.Code)
                || FindTableByLocaleCode(collection, locale.Identifier.Code) != null)
            {
                continue;
            }

            StringTable table = collection.AddNewTable(locale.Identifier) as StringTable;
            if (table != null)
                EditorUtility.SetDirty(table);
        }

        EditorUtility.SetDirty(collection);
    }

    /// <summary>
    /// Reads the exact value stored in one ChatText locale table. Optional Korean fallback is reported
    /// separately and never changes ExactValue or EntryExists.
    /// </summary>
    public static ChatScenarioLocalizationValueResult GetLocaleValue(
        string key,
        string localeCode,
        bool useKoreanFallback = false)
    {
        string normalizedLocaleCode = localeCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(key))
        {
            return CreateLocaleValueError(
                key,
                normalizedLocaleCode,
                false,
                false,
                false,
                "ChatText key가 비어 있습니다.");
        }

        if (string.IsNullOrWhiteSpace(normalizedLocaleCode))
        {
            return CreateLocaleValueError(
                key,
                normalizedLocaleCode,
                false,
                false,
                false,
                "Locale code가 비어 있습니다.");
        }

        var collectionResult = new ChatScenarioLocalizationSyncResult();
        StringTableCollection collection = GetCollection(collectionResult, false);
        if (collection == null)
        {
            return CreateLocaleValueError(
                key,
                normalizedLocaleCode,
                false,
                false,
                false,
                JoinErrors(collectionResult, $"String Table Collection '{TableCollectionName}'을 찾을 수 없습니다."));
        }

        StringTable localeTable = FindTableByLocaleCode(collection, normalizedLocaleCode);
        if (localeTable == null)
        {
            return CreateLocaleValueError(
                key,
                normalizedLocaleCode,
                true,
                false,
                false,
                $"ChatText에 '{normalizedLocaleCode}' locale 테이블이 없습니다.");
        }

        SharedTableData.SharedTableEntry sharedEntry = collection.SharedData.GetEntry(key);
        if (sharedEntry == null)
        {
            return CreateLocaleValueError(
                key,
                normalizedLocaleCode,
                true,
                true,
                false,
                $"ChatText Shared Data에 key가 없습니다: {key}");
        }

        StringTableEntry localeEntry = localeTable.GetEntry(sharedEntry.Id);
        string exactValue = localeEntry?.Value ?? string.Empty;
        string value = exactValue;
        bool usedFallback = false;

        if (useKoreanFallback
            && !IsKoreanLocale(normalizedLocaleCode)
            && string.IsNullOrWhiteSpace(exactValue))
        {
            StringTable koreanTable = FindKoreanTable(collection);
            StringTableEntry fallbackEntry = koreanTable?.GetEntry(sharedEntry.Id);
            if (fallbackEntry != null && !string.IsNullOrWhiteSpace(fallbackEntry.Value))
            {
                value = fallbackEntry.Value;
                usedFallback = true;
            }
        }

        return new ChatScenarioLocalizationValueResult(
            key,
            normalizedLocaleCode,
            exactValue,
            value,
            true,
            true,
            true,
            localeEntry != null,
            usedFallback,
            string.Empty);
    }

    /// <summary>
    /// Writes a graph translation to a non-Korean ChatText table. The shared key must already exist;
    /// a missing locale entry is created with the existing Shared Entry id.
    /// </summary>
    public static bool TrySetLocaleValue(
        string key,
        string localeCode,
        string value,
        out string error)
    {
        error = string.Empty;
        string normalizedLocaleCode = localeCode?.Trim() ?? string.Empty;

        if (!IsGraphKey(key))
        {
            error = $"그래프 번역 API는 '{GraphKeyPrefix}' key만 수정할 수 있습니다.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(normalizedLocaleCode))
        {
            error = "Locale code가 비어 있습니다.";
            return false;
        }

        if (IsKoreanLocale(normalizedLocaleCode))
        {
            error = "한국어(ko)는 그래프 원문이 기준이므로 번역 API로 수정할 수 없습니다.";
            return false;
        }

        var collectionResult = new ChatScenarioLocalizationSyncResult();
        StringTableCollection collection = GetCollection(collectionResult, false);
        if (collection == null)
        {
            error = JoinErrors(collectionResult, $"String Table Collection '{TableCollectionName}'을 찾을 수 없습니다.");
            return false;
        }

        StringTable localeTable = FindTableByLocaleCode(collection, normalizedLocaleCode);
        if (localeTable == null)
        {
            error = $"ChatText에 '{normalizedLocaleCode}' locale 테이블이 없습니다.";
            return false;
        }

        SharedTableData.SharedTableEntry sharedEntry = collection.SharedData.GetEntry(key);
        if (sharedEntry == null)
        {
            error = $"ChatText Shared Data에 key가 없습니다: {key}";
            return false;
        }

        string storedValue = value ?? string.Empty;
        StringTableEntry localeEntry = localeTable.GetEntry(sharedEntry.Id);
        if (localeEntry != null && string.Equals(localeEntry.Value, storedValue, StringComparison.Ordinal))
            return true;

        Undo.RecordObject(localeTable, $"Edit ChatText {normalizedLocaleCode} Translation");
        if (localeEntry == null)
            localeTable.AddEntry(sharedEntry.Id, storedValue);
        else
            localeEntry.Value = storedValue;

        EditorUtility.SetDirty(localeTable);
        LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(collection, collection);
        return true;
    }

    public static ChatScenarioLocalizationSyncResult SyncScenario(
        ChatScenarioSO scenario,
        bool refreshAddressables = true)
    {
        var result = new ChatScenarioLocalizationSyncResult();
        StringTableCollection collection = GetCollection(result, true);

        if (collection == null || scenario == null)
        {
            if (scenario == null)
                result.AddError("동기화할 ChatScenarioSO가 없습니다.");

            return result;
        }

        StringTable koreanTable = FindKoreanTable(collection);
        if (koreanTable == null)
        {
            result.AddError("ChatText 컬렉션에 한국어(ko) String Table이 없습니다.");
            return result;
        }

        SynchronizeScenario(scenario, collection, koreanTable, result);
        FinishCollectionWrite(collection, refreshAddressables);
        AnalyzeProject(collection, result);
        return result;
    }

    public static ChatScenarioLocalizationSyncResult SyncAll(bool refreshAddressables = true)
    {
        var result = new ChatScenarioLocalizationSyncResult();
        StringTableCollection collection = GetCollection(result, true);

        if (collection == null)
            return result;

        StringTable koreanTable = FindKoreanTable(collection);
        if (koreanTable == null)
        {
            result.AddError("ChatText 컬렉션에 한국어(ko) String Table이 없습니다.");
            return result;
        }

        IReadOnlyList<ChatScenarioSO> scenarios = FindAllScenarios();
        for (int i = 0; i < scenarios.Count; i++)
            SynchronizeScenario(scenarios[i], collection, koreanTable, result);

        FinishCollectionWrite(collection, refreshAddressables);
        AnalyzeProject(collection, result);
        return result;
    }

    public static ChatScenarioLocalizationSyncResult GetProjectStatus()
    {
        var result = new ChatScenarioLocalizationSyncResult();
        StringTableCollection collection = GetCollection(result, false);

        if (collection != null)
            AnalyzeProject(collection, result);

        return result;
    }

    public static bool HasAnyGraphKeys()
    {
        var ignoredResult = new ChatScenarioLocalizationSyncResult();
        StringTableCollection collection = GetCollection(ignoredResult, false);
        return collection != null
            && collection.SharedData != null
            && collection.SharedData.Entries.Any(entry => IsGraphKey(entry?.Key));
    }

    public static bool IsInitialSyncRequired()
    {
        var result = new ChatScenarioLocalizationSyncResult();
        StringTableCollection collection = GetCollection(result, false);
        if (collection == null)
            return false;

        bool hasGraphKeys = collection.SharedData.Entries.Any(entry => IsGraphKey(entry?.Key));
        if (FindKoreanTable(collection) == null)
            result.AddError("ChatText 컬렉션에 한국어(ko) String Table이 없습니다.");

        AnalyzeProject(collection, result);
        return !hasGraphKeys
            || !result.Success
            || result.ExpectedKeyCount != result.ReferencedKeyCount;
    }

    public static ChatScenarioLocalizationSyncResult CleanupOrphans(bool confirmed)
    {
        var result = new ChatScenarioLocalizationSyncResult();

        if (!confirmed)
        {
            result.AddError("고아 엔트리 삭제가 확인되지 않았습니다.");
            return result;
        }

        StringTableCollection collection = GetCollection(result, false);
        if (collection == null)
            return result;

        HashSet<string> referencedKeys = CollectProjectReferences(result);
        if (!result.Success)
        {
            result.AddError("그래프 참조 오류를 먼저 해결해야 고아 엔트리를 정리할 수 있습니다.");
            return result;
        }

        List<string> orphanKeys = collection.SharedData.Entries
            .Where(entry => entry != null && IsGraphKey(entry.Key) && !referencedKeys.Contains(entry.Key))
            .Select(entry => entry.Key)
            .ToList();

        for (int i = 0; i < orphanKeys.Count; i++)
            collection.RemoveEntry(orphanKeys[i]);

        if (orphanKeys.Count > 0)
        {
            result.RemovedOrphanCount = orphanKeys.Count;
            MarkCollectionDirty(collection);
            LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(collection, collection);
            AssetDatabase.SaveAssets();
        }

        AnalyzeProject(collection, result);
        return result;
    }

    /// <summary>Batch-mode entry point for -executeMethod.</summary>
    public static void SyncAllFromCommandLine()
    {
        ChatScenarioLocalizationSyncResult result = SyncAll(true);
        AssetDatabase.SaveAssets();

        string message = $"ChatText sync complete: {result}";
        if (!result.Success)
        {
            string details = string.Join(Environment.NewLine, result.Errors);
            throw new InvalidOperationException(message + Environment.NewLine + details);
        }

        Debug.Log(message);
    }

    private static void SynchronizeScenario(
        ChatScenarioSO scenario,
        StringTableCollection collection,
        StringTable koreanTable,
        ChatScenarioLocalizationSyncResult result)
    {
        if (scenario == null)
            return;

        string assetPath = AssetDatabase.GetAssetPath(scenario);
        string assetGuid = AssetDatabase.AssetPathToGUID(assetPath);

        if (string.IsNullOrWhiteSpace(assetPath) || string.IsNullOrWhiteSpace(assetGuid))
        {
            result.AddError($"{scenario.name}: 저장된 에셋 GUID를 찾을 수 없습니다.");
            return;
        }

        bool scenarioChanged = false;
        List<ChatBeat> beats = scenario.Editor_Beats;
        var nodeIds = new HashSet<string>(StringComparer.Ordinal);
        bool hasDuplicateNodeId = false;

        // Build the complete id set before writing any table entries. Missing ids are
        // safe to generate, but duplicate gameplay ids must be repaired by the author.
        for (int i = 0; i < beats.Count; i++)
        {
            ChatBeat beat = beats[i];
            if (beat == null || string.IsNullOrWhiteSpace(beat.NodeId))
                continue;

            if (!nodeIds.Add(beat.NodeId))
            {
                hasDuplicateNodeId = true;
                result.AddError($"{scenario.name}: 중복 nodeId가 있어 ChatText 동기화를 중단합니다: {beat.NodeId}");
            }
        }

        for (int i = 0; i < beats.Count; i++)
        {
            ChatBeat beat = beats[i];
            if (beat == null || !string.IsNullOrWhiteSpace(beat.NodeId))
                continue;

            string generatedNodeId;
            do
            {
                generatedNodeId = Guid.NewGuid().ToString("N");
            }
            while (!nodeIds.Add(generatedNodeId));

            beat.Editor_SetNodeId(generatedNodeId);
            scenarioChanged = true;
        }

        if (scenarioChanged)
            EditorUtility.SetDirty(scenario);

        if (hasDuplicateNodeId)
            return;

        for (int i = 0; i < beats.Count; i++)
        {
            ChatBeat beat = beats[i];
            if (beat == null)
                continue;

            bool hadLine = beat.Line != null;
            scenarioChanged |= beat.Editor_EnsureLocalizationData();
            scenarioChanged |= !hadLine && beat.Line != null;
            scenarioChanged |= SynchronizeBeat(
                scenario,
                assetPath,
                assetGuid,
                beat,
                collection,
                koreanTable,
                result);
        }

        if (scenarioChanged)
            EditorUtility.SetDirty(scenario);
    }

    private static bool SynchronizeBeat(
        ChatScenarioSO scenario,
        string assetPath,
        string assetGuid,
        ChatBeat beat,
        StringTableCollection collection,
        StringTable koreanTable,
        ChatScenarioLocalizationSyncResult result)
    {
        bool changed = false;
        string nodePrefix = $"{GraphKeyPrefix}{assetGuid}/{beat.NodeId}";

        ChatLine line = beat.Line;
        if (!beat.IsEndNode && line != null && !string.IsNullOrWhiteSpace(line.SourceText))
        {
            string key = nodePrefix + "/line";
            if (!string.Equals(line.LocalizationKey, key, StringComparison.Ordinal))
            {
                line.Editor_SetLocalizationKey(key);
                changed = true;
            }

            WriteReference(collection, koreanTable, new GraphReference
            {
                Key = key,
                Source = line.SourceText,
                ScenarioName = scenario.name,
                AssetPath = assetPath,
                NodeId = beat.NodeId,
                Role = "line"
            }, result);
        }
        else if (line != null && !string.IsNullOrEmpty(line.LocalizationKey))
        {
            line.Editor_SetLocalizationKey(string.Empty);
            changed = true;
        }

        ChatBranch branch = beat.Branch;
        if (beat.IsEndNode || branch == null)
            return changed | ClearBranchKeys(branch);

        if (branch.IsChoice)
            changed |= SynchronizeChoices(scenario, assetPath, nodePrefix, beat, branch, collection, koreanTable, result);
        else
            changed |= ClearChoiceKeys(branch);

        if (branch.IsTextAnswer)
            changed |= SynchronizeTextAnswer(scenario, assetPath, nodePrefix, beat, branch.TextAnswer, collection, koreanTable, result);
        else
            changed |= ClearTextAnswerKeys(branch.TextAnswer);

        return changed;
    }

    private static bool SynchronizeChoices(
        ChatScenarioSO scenario,
        string assetPath,
        string nodePrefix,
        ChatBeat beat,
        ChatBranch branch,
        StringTableCollection collection,
        StringTable koreanTable,
        ChatScenarioLocalizationSyncResult result)
    {
        bool changed = false;
        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<ChatChoice> choices = branch.Choices;

        for (int i = 0; i < choices.Count; i++)
        {
            ChatChoice choice = choices[i];
            if (choice == null)
                continue;

            if (string.IsNullOrWhiteSpace(choice.SourceText))
            {
                if (!string.IsNullOrEmpty(choice.LocalizationKey))
                {
                    choice.Editor_SetLocalizationKey(string.Empty);
                    changed = true;
                }
                continue;
            }

            string oldId = choice.LocalizationId;
            choice.Editor_EnsureLocalizationId();

            if (!string.Equals(oldId, choice.LocalizationId, StringComparison.Ordinal))
                changed = true;

            if (!usedIds.Add(choice.LocalizationId))
            {
                choice.Editor_ClearLocalizationIdentity();
                choice.Editor_EnsureLocalizationId();
                usedIds.Add(choice.LocalizationId);
                changed = true;
            }

            string key = $"{nodePrefix}/choice/{choice.LocalizationId}";
            if (!string.Equals(choice.LocalizationKey, key, StringComparison.Ordinal))
            {
                choice.Editor_SetLocalizationKey(key);
                changed = true;
            }

            WriteReference(collection, koreanTable, new GraphReference
            {
                Key = key,
                Source = choice.SourceText,
                ScenarioName = scenario.name,
                AssetPath = assetPath,
                NodeId = beat.NodeId,
                Role = $"choice[{i}]"
            }, result);
        }

        return changed;
    }

    private static bool SynchronizeTextAnswer(
        ChatScenarioSO scenario,
        string assetPath,
        string nodePrefix,
        ChatBeat beat,
        ChatTextAnswer textAnswer,
        StringTableCollection collection,
        StringTable koreanTable,
        ChatScenarioLocalizationSyncResult result)
    {
        if (textAnswer == null)
            return false;

        bool changed = textAnswer.Editor_MigrateLegacyAcceptedAnswers();

        if (!string.IsNullOrWhiteSpace(textAnswer.SourceSuffixText))
        {
            string suffixKey = nodePrefix + "/text-answer/suffix";
            if (!string.Equals(textAnswer.SuffixLocalizationKey, suffixKey, StringComparison.Ordinal))
            {
                textAnswer.Editor_SetSuffixLocalizationKey(suffixKey);
                changed = true;
            }

            WriteReference(collection, koreanTable, new GraphReference
            {
                Key = suffixKey,
                Source = textAnswer.SourceSuffixText,
                ScenarioName = scenario.name,
                AssetPath = assetPath,
                NodeId = beat.NodeId,
                Role = "text-answer/suffix"
            }, result);
        }
        else if (!string.IsNullOrEmpty(textAnswer.SuffixLocalizationKey))
        {
            textAnswer.Editor_SetSuffixLocalizationKey(string.Empty);
            changed = true;
        }

        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<ChatAcceptedAnswer> answers = textAnswer.AcceptedAnswers;

        for (int i = 0; i < answers.Count; i++)
        {
            ChatAcceptedAnswer answer = answers[i];
            if (answer == null)
                continue;

            if (string.IsNullOrWhiteSpace(answer.SourceText))
            {
                if (!string.IsNullOrEmpty(answer.LocalizationKey))
                {
                    answer.Editor_SetLocalizationKey(string.Empty);
                    changed = true;
                }
                continue;
            }

            string oldId = answer.AnswerId;
            answer.Editor_EnsureAnswerId();

            if (!string.Equals(oldId, answer.AnswerId, StringComparison.Ordinal))
                changed = true;

            if (!usedIds.Add(answer.AnswerId))
            {
                answer.Editor_ClearLocalizationIdentity();
                answer.Editor_EnsureAnswerId();
                usedIds.Add(answer.AnswerId);
                changed = true;
            }

            string key = $"{nodePrefix}/text-answer/accepted/{answer.AnswerId}";
            if (!string.Equals(answer.LocalizationKey, key, StringComparison.Ordinal))
            {
                answer.Editor_SetLocalizationKey(key);
                changed = true;
            }

            WriteReference(collection, koreanTable, new GraphReference
            {
                Key = key,
                Source = answer.SourceText,
                ScenarioName = scenario.name,
                AssetPath = assetPath,
                NodeId = beat.NodeId,
                Role = $"text-answer/accepted[{i}]"
            }, result);
        }

        return changed;
    }

    private static void WriteReference(
        StringTableCollection collection,
        StringTable koreanTable,
        GraphReference reference,
        ChatScenarioLocalizationSyncResult result)
    {
        SharedTableData.SharedTableEntry sharedEntry = collection.SharedData.GetEntry(reference.Key);
        if (sharedEntry == null)
        {
            sharedEntry = collection.SharedData.AddKey(reference.Key);
            result.AddedKeyCount++;
            EditorUtility.SetDirty(collection.SharedData);
        }

        if (sharedEntry == null)
        {
            result.AddError($"ChatText 키를 만들 수 없습니다: {reference.Key}");
            return;
        }

        UpdateContextComment(sharedEntry, reference);

        IReadOnlyList<StringTable> tables = collection.StringTables;
        for (int i = 0; i < tables.Count; i++)
        {
            StringTable table = tables[i];
            if (table == null)
                continue;

            StringTableEntry entry = table.GetEntry(sharedEntry.Id);
            bool isKorean = ReferenceEquals(table, koreanTable) || IsKoreanLocale(table.LocaleIdentifier.Code);

            if (entry == null)
            {
                table.AddEntry(sharedEntry.Id, isKorean ? reference.Source : string.Empty);
                EditorUtility.SetDirty(table);

                if (isKorean)
                    result.UpdatedKoreanCount++;
            }
            else if (isKorean && !string.Equals(entry.Value, reference.Source, StringComparison.Ordinal))
            {
                entry.Value = reference.Source;
                result.UpdatedKoreanCount++;
                EditorUtility.SetDirty(table);
            }
        }
    }

    private static void UpdateContextComment(
        SharedTableData.SharedTableEntry entry,
        GraphReference reference)
    {
        string value = $"{ContextCommentMarker}\nScenario: {reference.ScenarioName}\nAsset: {reference.AssetPath}"
            + $"\nNode: {reference.NodeId}\nRole: {reference.Role}";
        Comment ownedComment = null;

        IList<Comment> comments = entry.Metadata.GetMetadatas<Comment>();
        for (int i = 0; i < comments.Count; i++)
        {
            if (comments[i] != null
                && comments[i].CommentText != null
                && comments[i].CommentText.StartsWith(ContextCommentMarker, StringComparison.Ordinal))
            {
                ownedComment = comments[i];
                break;
            }
        }

        if (ownedComment == null)
        {
            entry.Metadata.AddMetadata(new Comment { CommentText = value });
            return;
        }

        ownedComment.CommentText = value;
    }

    private static bool ClearBranchKeys(ChatBranch branch)
    {
        if (branch == null)
            return false;

        return ClearChoiceKeys(branch) | ClearTextAnswerKeys(branch.TextAnswer);
    }

    private static bool ClearChoiceKeys(ChatBranch branch)
    {
        if (branch == null)
            return false;

        bool changed = false;
        IReadOnlyList<ChatChoice> choices = branch.Choices;
        for (int i = 0; i < choices.Count; i++)
        {
            ChatChoice choice = choices[i];
            if (choice == null || string.IsNullOrEmpty(choice.LocalizationKey))
                continue;

            choice.Editor_SetLocalizationKey(string.Empty);
            changed = true;
        }

        return changed;
    }

    private static bool ClearTextAnswerKeys(ChatTextAnswer textAnswer)
    {
        if (textAnswer == null)
            return false;

        bool changed = false;
        if (!string.IsNullOrEmpty(textAnswer.SuffixLocalizationKey))
        {
            textAnswer.Editor_SetSuffixLocalizationKey(string.Empty);
            changed = true;
        }

        IReadOnlyList<ChatAcceptedAnswer> answers = textAnswer.AcceptedAnswers;
        for (int i = 0; i < answers.Count; i++)
        {
            ChatAcceptedAnswer answer = answers[i];
            if (answer == null || string.IsNullOrEmpty(answer.LocalizationKey))
                continue;

            answer.Editor_SetLocalizationKey(string.Empty);
            changed = true;
        }

        return changed;
    }

    private static void AnalyzeProject(
        StringTableCollection collection,
        ChatScenarioLocalizationSyncResult result)
    {
        result.ExpectedKeyCount = 0;
        result.ReferencedKeyCount = 0;
        result.OrphanCount = 0;

        HashSet<string> referencedKeys = CollectProjectReferences(result);
        result.ReferencedKeyCount = referencedKeys.Count;

        if (collection?.SharedData == null)
            return;

        foreach (string key in referencedKeys)
        {
            SharedTableData.SharedTableEntry sharedEntry = collection.SharedData.GetEntry(key);
            if (sharedEntry == null)
            {
                result.AddError($"ChatText Shared Data에 참조 키가 없습니다: {key}");
                continue;
            }

            IReadOnlyList<StringTable> tables = collection.StringTables;
            for (int t = 0; t < tables.Count; t++)
            {
                if (tables[t] != null && tables[t].GetEntry(sharedEntry.Id) == null)
                    result.AddError($"{tables[t].LocaleIdentifier.Code} 테이블에 참조 키가 없습니다: {key}");
            }
        }

        for (int i = 0; i < collection.SharedData.Entries.Count; i++)
        {
            SharedTableData.SharedTableEntry entry = collection.SharedData.Entries[i];
            if (entry != null && IsGraphKey(entry.Key) && !referencedKeys.Contains(entry.Key))
                result.OrphanCount++;
        }
    }

    private static HashSet<string> CollectProjectReferences(ChatScenarioLocalizationSyncResult result)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<ChatScenarioSO> scenarios = FindAllScenarios();
        result.ScenarioCount = scenarios.Count;

        for (int i = 0; i < scenarios.Count; i++)
        {
            ChatScenarioSO scenario = scenarios[i];
            string assetPath = AssetDatabase.GetAssetPath(scenario);
            string assetGuid = AssetDatabase.AssetPathToGUID(assetPath);

            if (string.IsNullOrWhiteSpace(assetGuid))
            {
                result.AddError($"{scenario.name}: 저장된 에셋 GUID를 찾을 수 없습니다.");
                continue;
            }

            List<ChatBeat> beats = scenario.Editor_Beats;
            var nodeIds = new HashSet<string>(StringComparer.Ordinal);
            for (int b = 0; b < beats.Count; b++)
            {
                ChatBeat beat = beats[b];
                if (beat == null)
                    continue;

                if (string.IsNullOrWhiteSpace(beat.NodeId))
                {
                    result.AddError($"{scenario.name}: 비어 있는 nodeId가 있습니다.");
                    continue;
                }

                if (!nodeIds.Add(beat.NodeId))
                    result.AddError($"{scenario.name}: 중복 nodeId가 있습니다: {beat.NodeId}");

                string nodePrefix = $"{GraphKeyPrefix}{assetGuid}/{beat.NodeId}";
                if (!beat.IsEndNode && beat.Line != null && !string.IsNullOrWhiteSpace(beat.Line.SourceText))
                {
                    string key = nodePrefix + "/line";
                    AddExpectedKey(keys, key, result, scenario.name);
                    ValidateStoredKey(beat.Line.LocalizationKey, key, result, scenario.name, beat.NodeId, "line");
                }

                ChatBranch branch = beat.Branch;
                if (beat.IsEndNode || branch == null)
                    continue;

                if (branch.IsChoice)
                {
                    IReadOnlyList<ChatChoice> choices = branch.Choices;
                    for (int c = 0; c < choices.Count; c++)
                    {
                        ChatChoice choice = choices[c];
                        if (choice == null || string.IsNullOrWhiteSpace(choice.SourceText))
                            continue;

                        if (string.IsNullOrWhiteSpace(choice.LocalizationId))
                        {
                            result.ExpectedKeyCount++;
                            result.AddError($"{scenario.name}/{beat.NodeId}: 선택지 localizationId가 없습니다.");
                            continue;
                        }

                        string key = $"{nodePrefix}/choice/{choice.LocalizationId}";
                        AddExpectedKey(keys, key, result, scenario.name);
                        ValidateStoredKey(choice.LocalizationKey, key, result, scenario.name, beat.NodeId, $"choice[{c}]");
                    }
                }

                if (!branch.IsTextAnswer || branch.TextAnswer == null)
                    continue;

                ChatTextAnswer textAnswer = branch.TextAnswer;
                if (!string.IsNullOrWhiteSpace(textAnswer.SourceSuffixText))
                {
                    string key = nodePrefix + "/text-answer/suffix";
                    AddExpectedKey(keys, key, result, scenario.name);
                    ValidateStoredKey(
                        textAnswer.SuffixLocalizationKey,
                        key,
                        result,
                        scenario.name,
                        beat.NodeId,
                        "text-answer/suffix");
                }

                IReadOnlyList<ChatAcceptedAnswer> answers = textAnswer.AcceptedAnswers;
                for (int a = 0; a < answers.Count; a++)
                {
                    ChatAcceptedAnswer answer = answers[a];
                    if (answer == null || string.IsNullOrWhiteSpace(answer.SourceText))
                        continue;

                    if (string.IsNullOrWhiteSpace(answer.AnswerId))
                    {
                        result.ExpectedKeyCount++;
                        result.AddError($"{scenario.name}/{beat.NodeId}: TextAnswer answerId가 없습니다.");
                        continue;
                    }

                    string key = $"{nodePrefix}/text-answer/accepted/{answer.AnswerId}";
                    AddExpectedKey(keys, key, result, scenario.name);
                    ValidateStoredKey(
                        answer.LocalizationKey,
                        key,
                        result,
                        scenario.name,
                        beat.NodeId,
                        $"text-answer/accepted[{a}]");
                }
            }
        }

        return keys;
    }

    private static void ValidateStoredKey(
        string storedKey,
        string expectedKey,
        ChatScenarioLocalizationSyncResult result,
        string scenarioName,
        string nodeId,
        string role)
    {
        if (!string.Equals(storedKey, expectedKey, StringComparison.Ordinal))
            result.AddError($"{scenarioName}/{nodeId}/{role}: localizationKey가 예상 키와 다릅니다.");
    }

    private static void AddExpectedKey(
        HashSet<string> keys,
        string key,
        ChatScenarioLocalizationSyncResult result,
        string scenarioName)
    {
        result.ExpectedKeyCount++;
        if (!keys.Add(key))
            result.AddError($"{scenarioName}: 중복 ChatText 키가 생성됩니다: {key}");
    }

    private static IReadOnlyList<ChatScenarioSO> FindAllScenarios()
    {
        string[] guids = AssetDatabase.FindAssets("t:ChatScenarioSO");
        var scenarios = new List<ChatScenarioSO>(guids.Length);

        Array.Sort(guids, StringComparer.Ordinal);
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            ChatScenarioSO scenario = AssetDatabase.LoadAssetAtPath<ChatScenarioSO>(path);
            if (scenario != null)
                scenarios.Add(scenario);
        }

        return scenarios;
    }

    private static StringTableCollection GetCollection(
        ChatScenarioLocalizationSyncResult result,
        bool repairGuid)
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(TableCollectionName);
        if (collection == null)
        {
            result.AddError($"String Table Collection '{TableCollectionName}'을 찾을 수 없습니다.");
            return null;
        }

        if (collection.SharedData == null)
        {
            result.AddError($"'{TableCollectionName}' Shared Table Data가 없습니다.");
            return null;
        }

        if (repairGuid && collection.SharedData.TableCollectionNameGuid == Guid.Empty)
        {
            string sharedDataPath = AssetDatabase.GetAssetPath(collection.SharedData);
            if (!string.IsNullOrEmpty(sharedDataPath))
            {
                AssetDatabase.ImportAsset(sharedDataPath, ImportAssetOptions.ForceUpdate);
                collection = LocalizationEditorSettings.GetStringTableCollection(TableCollectionName) ?? collection;
            }
        }

        if (collection.SharedData.TableCollectionNameGuid == Guid.Empty)
        {
            result.AddError($"'{TableCollectionName}' Collection GUID가 비어 있습니다. Shared Data 재임포트가 필요합니다.");

            if (repairGuid)
                return null;
        }

        return collection;
    }

    private static StringTable FindKoreanTable(StringTableCollection collection)
    {
        IReadOnlyList<StringTable> tables = collection.StringTables;
        for (int i = 0; i < tables.Count; i++)
        {
            if (tables[i] != null && IsKoreanLocale(tables[i].LocaleIdentifier.Code))
                return tables[i];
        }

        return null;
    }

    private static StringTable FindTableByLocaleCode(
        StringTableCollection collection,
        string localeCode)
    {
        if (collection == null || string.IsNullOrWhiteSpace(localeCode))
            return null;

        IReadOnlyList<StringTable> tables = collection.StringTables;
        for (int i = 0; i < tables.Count; i++)
        {
            if (tables[i] != null
                && string.Equals(
                    tables[i].LocaleIdentifier.Code,
                    localeCode,
                    StringComparison.OrdinalIgnoreCase))
            {
                return tables[i];
            }
        }

        return null;
    }

    private static int CompareLocaleCodes(string left, string right)
    {
        int leftRank = GetLocaleSortRank(left);
        int rightRank = GetLocaleSortRank(right);
        int rankComparison = leftRank.CompareTo(rightRank);
        return rankComparison != 0
            ? rankComparison
            : string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static int GetLocaleSortRank(string code)
    {
        if (string.Equals(code, KoreanLocaleCode, StringComparison.OrdinalIgnoreCase))
            return 0;

        return IsKoreanLocale(code) ? 1 : 2;
    }

    private static ChatScenarioLocalizationValueResult CreateLocaleValueError(
        string key,
        string localeCode,
        bool collectionExists,
        bool localeExists,
        bool sharedEntryExists,
        string error)
    {
        return new ChatScenarioLocalizationValueResult(
            key,
            localeCode,
            string.Empty,
            string.Empty,
            collectionExists,
            localeExists,
            sharedEntryExists,
            false,
            false,
            error);
    }

    private static string JoinErrors(
        ChatScenarioLocalizationSyncResult result,
        string fallback)
    {
        return result != null && result.ErrorCount > 0
            ? string.Join(Environment.NewLine, result.Errors)
            : fallback;
    }

    private static bool IsKoreanLocale(string code)
    {
        return string.Equals(code, KoreanLocaleCode, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(code)
                && code.StartsWith(KoreanLocaleCode + "-", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsGraphKey(string key)
    {
        return !string.IsNullOrEmpty(key) && key.StartsWith(GraphKeyPrefix, StringComparison.Ordinal);
    }

    private static void FinishCollectionWrite(
        StringTableCollection collection,
        bool refreshAddressables)
    {
        MarkCollectionDirty(collection);
        LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(collection, collection);

        if (refreshAddressables)
            collection.RefreshAddressables();
    }

    private static void MarkCollectionDirty(StringTableCollection collection)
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
}

[InitializeOnLoad]
internal static class ChatScenarioLocalizationAutoMigration
{
    private static bool attempted;

    static ChatScenarioLocalizationAutoMigration()
    {
        EditorApplication.update += TryRunOnce;
    }

    private static void TryRunOnce()
    {
        if (attempted)
        {
            EditorApplication.update -= TryRunOnce;
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        EditorApplication.update -= TryRunOnce;
        attempted = true;

        if (EditorApplication.isPlayingOrWillChangePlaymode
            || !ChatScenarioLocalizationSync.IsInitialSyncRequired())
            return;

        ChatScenarioLocalizationSyncResult result = ChatScenarioLocalizationSync.SyncAll(true);
        if (!result.Success)
        {
            Debug.LogError("ChatText initial graph sync failed: " + result + Environment.NewLine
                + string.Join(Environment.NewLine, result.Errors));
            return;
        }

        AssetDatabase.SaveAssets();
        Debug.Log("ChatText initial graph sync complete: " + result);
    }
}
#endif
