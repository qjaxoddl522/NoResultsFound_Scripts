using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.UIElements;

public sealed class RussianUiImportWindow : EditorWindow
{
    [SerializeField] private string workbookPath = "";
    private RussianUiImport.Plan plan;
    private TextField fileField, reportField;
    private Button applyButton;

    [MenuItem("Tools/Importer/Russian UI (Excel)")]
    public static void Open() => GetWindow<RussianUiImportWindow>("러시아어 UI 가져오기");

    public void CreateGUI()
    {
        minSize = new Vector2(650, 450);
        rootVisualElement.Clear();
        rootVisualElement.Add(new HelpBox(
            "Dialogues_and_UI의 UI·채팅·엔딩·메일 번역을 ru 테이블에 반영합니다. " +
            "커뮤니티 게시글·위키 본문·조직도 정답·보고서·실험 기록은 제외합니다.\n" +
            "키와 한국어 원문을 대조하며, 빈 번역은 기존 값을 지우지 않습니다.", HelpBoxMessageType.Info));
        fileField = new TextField("원본 엑셀") { value = workbookPath };
        fileField.RegisterValueChangedCallback(e => { workbookPath = e.newValue; plan = null; applyButton?.SetEnabled(false); });
        rootVisualElement.Add(fileField);
        var actions = new VisualElement();
        actions.style.flexDirection = FlexDirection.Row;
        actions.Add(new Button(() =>
        {
            var path = EditorUtility.OpenFilePanel("러시아어 마스터 엑셀 선택", "", "xlsx");
            if (!string.IsNullOrEmpty(path)) fileField.value = path;
        }) { text = "엑셀 선택" });
        actions.Add(new Button(Inspect) { text = "검사 / 변경 내역" });
        applyButton = new Button(() => Run(() =>
        {
            var result = RussianUiImport.Apply(plan);
            plan = null;
            applyButton.SetEnabled(false);
            return result;
        })) { text = "러시아어 적용" };
        applyButton.SetEnabled(false);
        actions.Add(applyButton);
        actions.Add(new Button(() =>
        {
            if (EditorUtility.DisplayDialog("마지막 UI 가져오기 되돌리기",
                "마지막 가져오기로 변경한 러시아어 값을 복원합니다. 이후 수정된 값이 있으면 중단합니다.", "되돌리기", "취소"))
                Run(() => { var result = RussianUiImport.RestoreLast(); plan = null; applyButton.SetEnabled(false); return result; });
        }) { text = "마지막 적용 되돌리기" });
        rootVisualElement.Add(actions);
        reportField = new TextField { multiline = true, isReadOnly = true };
        reportField.style.flexGrow = 1;
        reportField.verticalScrollerVisibility = ScrollerVisibility.Auto;
        rootVisualElement.Add(reportField);
    }

    private void Inspect() => Run(() =>
    {
        plan = RussianUiImport.Inspect(workbookPath);
        applyButton.SetEnabled(plan.Errors.Count == 0 && plan.Changes.Count > 0);
        return plan.Report;
    });

    private void Run(Func<string> action)
    {
        try { reportField.value = action(); }
        catch (Exception e) { plan = null; applyButton.SetEnabled(false); reportField.value = "중단: " + e.Message; }
    }
}

internal static class RussianUiImport
{
    private const string ExcludedTable = "NineoctoCommunityContent";
    private const string BackupPath = "UserSettings/RussianUIImport/last-import.json";
    private static readonly LocaleIdentifier Russian = new LocaleIdentifier("ru");

    internal sealed class Plan
    {
        public string Path, Fingerprint;
        public int Scanned, Excluded, Blank, Same;
        public readonly List<Change> Changes = new List<Change>();
        public readonly List<string> Errors = new List<string>(), Warnings = new List<string>();
        public string Report
        {
            get
            {
                var text = new StringBuilder($"대상 {Scanned}개 / 적용 {Changes.Count}개 / 동일 {Same}개 / 빈 번역 {Blank}개\n" +
                    $"커뮤니티 게시글 제외 {Excluded}개 / 오류 {Errors.Count}개 / 확인 사항 {Warnings.Count}개\n");
                foreach (var group in Changes.GroupBy(c => c.table))
                    text.AppendLine($"  {group.Key}: {group.Count()}개" + (group.First().tableExisted ? "" : " (ru 테이블 생성)"));
                foreach (var error in Errors) text.AppendLine("오류: " + error);
                foreach (var warning in Warnings) text.AppendLine("확인: " + warning);
                text.AppendLine("\n변경 내역 (기존 → 러시아어):");
                foreach (var c in Changes)
                    text.AppendLine($"{c.table} / {c.key}\n  {(c.existed ? Preview(c.before) : "(미등록)")} → {Preview(c.after)}");
                return text.ToString();
            }
        }
    }

    [Serializable]
    internal sealed class Change
    {
        public string table, collectionGuid, key, before, after;
        public long id;
        public bool tableExisted, existed, beforeSmart, afterSmart;
    }

    [Serializable]
    private sealed class Backup
    {
        public string project, source, status;
        public List<Change> changes;
    }

    internal static Plan Inspect(string path)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("재생을 종료한 뒤 가져오세요.");
        if (!LocalizationEditorSettings.GetLocales().Any(l => l.Identifier.Code == "ru"))
            throw new InvalidOperationException("Russian (ru) 로케일을 먼저 등록하세요.");
        var plan = new Plan { Path = System.IO.Path.GetFullPath(path) };
        var rows = RussianUiWorkbook.Read(plan.Path);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row.Table == ExcludedTable) { plan.Excluded++; continue; }
            plan.Scanned++;
            string location = $"{row.Number}행 {row.Table}/{row.Key}";
            if (string.IsNullOrWhiteSpace(row.Table) || string.IsNullOrWhiteSpace(row.Key) || !seen.Add(row.Table + "\n" + row.Key))
            { plan.Errors.Add(location + ": 테이블/키 누락 또는 중복"); continue; }
            var collection = LocalizationEditorSettings.GetStringTableCollection(row.Table);
            var shared = collection != null ? collection.SharedData.GetEntry(row.Key) : null;
            if (shared == null) { plan.Errors.Add(location + ": 프로젝트에 없는 테이블 또는 키"); continue; }
            var korean = collection.GetTable(new LocaleIdentifier("ko")) as StringTable;
            var sourceEntry = korean != null ? korean.GetEntry(shared.Id) : null;
            if (sourceEntry == null || NormalizeLines(sourceEntry.Value) != NormalizeLines(row.Korean))
            { plan.Errors.Add(location + ": 한국어 원문이 현재 프로젝트와 다릅니다"); continue; }
            if (!decimal.TryParse(row.Id, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal numericId) ||
                numericId <= 0 || numericId != decimal.Truncate(numericId))
            { plan.Errors.Add(location + ": 잘못된 Entry_ID"); continue; }
            if (numericId != shared.Id)
                plan.Warnings.Add(location + ": 숫자 ID 차이. 문자열 키와 한국어 원문 일치로 연결 (프로젝트 ID 유지)");
            if (string.IsNullOrWhiteSpace(row.Russian))
            {
                plan.Blank++;
                plan.Warnings.Add(location + ": 빈 번역, 기존 값 유지");
                continue;
            }
            if (!Tokens(row.Korean).SequenceEqual(Tokens(row.Russian)))
            { plan.Errors.Add(location + ": 변수 또는 정답 빈칸 표시가 다릅니다"); continue; }
            if (!Markup(row.Korean).SequenceEqual(Markup(row.Russian)))
                plan.Warnings.Add(location + ": 태그 구성이 다릅니다 (번역 원문 그대로 유지)");
            var table = collection.GetTable(Russian) as StringTable;
            var previous = table != null ? table.GetEntry(shared.Id) : null;
            if (previous != null && previous.Value == row.Russian) { plan.Same++; continue; }
            plan.Changes.Add(new Change
            {
                table = row.Table, collectionGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(collection)),
                key = row.Key, id = shared.Id, tableExisted = table != null,
                existed = previous != null, before = previous?.Value ?? "", after = row.Russian,
                beforeSmart = previous != null && previous.IsSmart,
                afterSmart = previous != null ? previous.IsSmart : sourceEntry.IsSmart
            });
        }
        if (plan.Scanned == 0) plan.Errors.Add("가져올 UI 행이 없습니다.");
        foreach (var collection in LocalizationEditorSettings.GetStringTableCollections().Where(c => c.TableCollectionName != ExcludedTable))
            foreach (var key in collection.SharedData.Entries)
                if (!seen.Contains(collection.TableCollectionName + "\n" + key.Key))
                    plan.Warnings.Add($"엑셀에 없는 프로젝트 키: {collection.TableCollectionName}/{key.Key}");
        plan.Fingerprint = Fingerprint(plan);
        return plan;
    }

    internal static string Apply(Plan inspected)
    {
        if (inspected == null) throw new InvalidOperationException("먼저 검사하세요.");
        var plan = Inspect(inspected.Path);
        if (plan.Errors.Count > 0) throw new InvalidOperationException(plan.Report);
        if (plan.Fingerprint != inspected.Fingerprint) throw new InvalidOperationException("엑셀 또는 프로젝트가 변경됐습니다. 다시 검사하세요.");
        if (plan.Changes.Count == 0) return "변경할 번역이 없습니다. 기존 백업은 유지했습니다.";
        var backup = new Backup { project = Application.dataPath, source = plan.Path, status = "pending", changes = plan.Changes };
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(BackupPath));
        if (File.Exists(BackupPath))
        {
            var last = JsonUtility.FromJson<Backup>(File.ReadAllText(BackupPath));
            if (last.status == "pending") throw new InvalidOperationException("이전 적용이 완료되지 않았습니다. 먼저 마지막 적용을 되돌리세요.");
        }
        SaveBackup(backup);
        try
        {
            foreach (var group in plan.Changes.GroupBy(c => c.table))
            {
                var collection = Collection(group.First());
                var table = collection.GetTable(Russian) as StringTable;
                if (table == null) table = (StringTable)collection.AddNewTable(Russian);
                foreach (var change in group)
                {
                    var entry = table.GetEntry(change.id) ?? table.AddEntry(change.id, change.after);
                    entry.Value = change.after;
                    entry.IsSmart = change.afterSmart;
                }
                Notify(collection, table);
                collection.RefreshAddressables();
            }
            AssetDatabase.SaveAssets();
            foreach (var change in plan.Changes)
            {
                var table = Collection(change).GetTable(Russian) as StringTable;
                var entry = table != null ? table.GetEntry(change.id) : null;
                if (entry == null || entry.Value != change.after || entry.IsSmart != change.afterSmart)
                    throw new InvalidOperationException("저장 후 불일치: " + change.table + "/" + change.key);
            }
            backup.status = "applied";
            SaveBackup(backup);
            return $"적용 완료: {plan.Changes.Count}개, {plan.Changes.Select(c => c.table).Distinct().Count()}개 테이블. 저장 값 검증 완료.\n" +
                "되돌리기 백업: " + BackupPath + "\n\n" + plan.Report;
        }
        catch (Exception error)
        {
            try { Restore(backup, false); backup.status = "restored"; SaveBackup(backup); }
            catch (Exception rollback) { throw new InvalidOperationException("적용 실패: " + error.Message + "\n복구도 실패했습니다. 백업 보존: " + BackupPath + "\n" + rollback.Message); }
            throw new InvalidOperationException("적용 실패로 이전 값을 복원했습니다: " + error.Message);
        }
    }

    internal static string RestoreLast()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("재생을 종료한 뒤 복원하세요.");
        if (!File.Exists(BackupPath)) throw new InvalidOperationException("되돌릴 백업이 없습니다.");
        var backup = JsonUtility.FromJson<Backup>(File.ReadAllText(BackupPath));
        if (backup.project != Application.dataPath) throw new InvalidOperationException("다른 프로젝트의 백업입니다.");
        if (backup.status == "restored") throw new InvalidOperationException("이미 되돌린 작업입니다.");
        Restore(backup, true);
        backup.status = "restored";
        SaveBackup(backup);
        return "마지막 UI 가져오기를 되돌렸습니다. 기존 번역을 복원하고 이 작업에서 만든 ru 테이블은 제거했습니다.";
    }

    private static void Restore(Backup backup, bool checkConflicts)
    {
        foreach (var group in backup.changes.GroupBy(c => c.table))
        {
            var collection = Collection(group.First());
            var table = collection.GetTable(Russian) as StringTable;
            if (!checkConflicts) continue;
            foreach (var change in group)
            {
                var entry = table != null ? table.GetEntry(change.id) : null;
                bool after = entry != null && entry.Value == change.after && entry.IsSmart == change.afterSmart;
                bool before = change.existed ? entry != null && entry.Value == change.before && entry.IsSmart == change.beforeSmart : entry == null;
                if (!after && !(backup.status == "pending" && before))
                    throw new InvalidOperationException("가져온 뒤 변경된 값이 있어 복원을 중단했습니다: " + change.table + "/" + change.key);
            }
            if (!group.First().tableExisted && table != null && table.Values.Any(e => !group.Any(c => c.id == e.KeyId)))
                throw new InvalidOperationException("새 항목이 추가된 테이블은 제거하지 않습니다: " + group.Key);
        }
        foreach (var group in backup.changes.GroupBy(c => c.table))
        {
            var collection = Collection(group.First());
            var table = collection.GetTable(Russian) as StringTable;
            if (table == null) continue;
            if (!group.First().tableExisted)
            {
                string path = AssetDatabase.GetAssetPath(table);
                collection.RemoveTable(table);
                if (!AssetDatabase.DeleteAsset(path)) throw new IOException("생성 테이블 삭제 실패: " + path);
                EditorUtility.SetDirty(collection);
            }
            else
            {
                foreach (var change in group)
                {
                    if (!change.existed) table.RemoveEntry(change.id);
                    else
                    {
                        var entry = table.GetEntry(change.id) ?? table.AddEntry(change.id, change.before);
                        entry.Value = change.before;
                        entry.IsSmart = change.beforeSmart;
                    }
                }
                Notify(collection, table);
            }
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
    }

    private static StringTableCollection Collection(Change c)
    {
        var collection = AssetDatabase.LoadAssetAtPath<StringTableCollection>(AssetDatabase.GUIDToAssetPath(c.collectionGuid));
        if (collection == null || collection.SharedData.GetEntry(c.key)?.Id != c.id)
            throw new InvalidOperationException("테이블 또는 키가 변경됐습니다: " + c.table + "/" + c.key);
        return collection;
    }

    private static void Notify(StringTableCollection collection, StringTable table)
    {
        EditorUtility.SetDirty(table);
        EditorUtility.SetDirty(collection);
        LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(typeof(RussianUiImport), collection);
    }

    private static void SaveBackup(Backup backup)
    {
        string temporary = BackupPath + ".tmp";
        File.WriteAllText(temporary, JsonUtility.ToJson(backup, true), new UTF8Encoding(false));
        if (File.Exists(BackupPath)) File.Replace(temporary, BackupPath, null);
        else File.Move(temporary, BackupPath);
    }

    private static string Fingerprint(Plan p)
    {
        var text = new StringBuilder();
        foreach (var change in p.Changes) text.AppendLine(JsonUtility.ToJson(change));
        foreach (var warning in p.Warnings) text.AppendLine(warning);
        foreach (var error in p.Errors) text.AppendLine(error);
        using var hash = System.Security.Cryptography.SHA256.Create();
        return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static IEnumerable<string> Tokens(string value) => Regex.Matches(value ?? "", @"(?<!\{)\{[a-zA-Z_0-9][^{}]*\}(?!\})|\[\[[^\[\]]+\]\]")
        .Cast<Match>().Select(m => m.Value).OrderBy(s => s, StringComparer.Ordinal);
    private static IEnumerable<string> Markup(string value) => Regex.Matches(value ?? "", @"</?[a-zA-Z][a-zA-Z0-9-]*(?:\s+[^<>]*|=[^<>]*)?\s*/?>")
        .Cast<Match>().Select(m => m.Value).OrderBy(s => s, StringComparer.Ordinal);
    private static string NormalizeLines(string value) => (value ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
    private static string Preview(string value) => (value ?? "").Length > 180 ? value.Substring(0, 180) + "…" : value;
}
