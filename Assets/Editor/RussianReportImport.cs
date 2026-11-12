using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;

public static class RussianReportImport
{
    private const string DatabasePath = "Assets/Data/Report/ReportDatabase.asset";
    private const string BackupRoot = "UserSettings/RussianReportImport";
    private const string LastPath = BackupRoot + "/last.txt";
    private const string TextSheet = "Deduction_Reports_Text";
    private const string BlankSheet = "Deduction_Reports_Blanks";

    public sealed class Plan
    {
        public string Path, Fingerprint;
        public int Reports, Texts, Blanks;
        public readonly List<Change> Changes = new List<Change>();
        public readonly List<string> Errors = new List<string>(), Warnings = new List<string>(), Details = new List<string>();
        public string Report => $"보고서 {Reports}개 / 제목·본문 {Texts}개 / 빈칸 정답 {Blanks}개\n" +
            $"변경 에셋 {Changes.Count}개 / 오류 {Errors.Count}개 / 경고 {Warnings.Count}개\n" +
            string.Join("\n", Errors.Select(s => "오류: " + s)) + "\n" +
            string.Join("\n", Warnings.Select(s => "경고: " + s)) + "\n\n" + string.Join("\n", Details);
    }

    [Serializable]
    public sealed class Change
    {
        public string path, guid, beforeJson, afterJson, beforeHash, afterHash, beforeMetaHash, backupFile;
    }

    [Serializable]
    private sealed class Backup
    {
        public string project, source, fingerprint, status;
        public List<Change> changes;
    }

    public static Plan Inspect(string path)
    {
        EnsureIdle();
        var plan = new Plan { Path = System.IO.Path.GetFullPath(path) };
        byte[] bytes = File.ReadAllBytes(plan.Path);
        var text = RussianReportWorkbook.Read(bytes, TextSheet, "Report_ID", "Field", "Russian_Text_Template");
        var answers = RussianReportWorkbook.Read(bytes, BlankSheet, "Report_ID", "Blank_ID",
            "Russian_Primary_Answer", "Russian_All_Accepted_Aliases", "Group_ID");
        plan.Texts = text.Count;
        plan.Blanks = answers.Count;
        var locales = LocalizationEditorSettings.GetLocales().Where(l => l.Identifier.Code == "ru").ToList();
        if (locales.Count != 1) throw new InvalidOperationException("Russian (ru) 로케일이 정확히 하나 있어야 합니다.");
        Locale locale = locales[0];
        var database = AssetDatabase.LoadAssetAtPath<ProgramReportDatabaseSO>(DatabasePath);
        if (database == null) throw new InvalidOperationException("보고서 데이터베이스 누락");
        if (EditorUtility.IsDirty(database)) plan.Errors.Add("보고서 데이터베이스에 저장하지 않은 변경이 있습니다.");
        var reports = database.Reports.Select(e => e?.Report).ToList();
        if (reports.Any(r => r == null)) plan.Errors.Add("데이터베이스에 빈 보고서 참조가 있습니다.");
        reports = reports.Where(r => r != null).ToList();
        plan.Reports = reports.Count;
        Unique(reports.Select(r => r.ReportId), "프로젝트 보고서 ID", plan);
        Unique(text.Select(r => r["Report_ID"] + "/" + r["Field"]), "제목/본문 행", plan);
        Unique(answers.Select(r => r["Report_ID"] + "/" + r["Blank_ID"]), "정답 행", plan);
        var ids = new HashSet<string>(reports.Select(r => r.ReportId), StringComparer.Ordinal);
        foreach (var row in text.Concat(answers))
            if (!ids.Contains(row["Report_ID"])) plan.Errors.Add($"{row.Number}행: 등록되지 않은 보고서 {row["Report_ID"]}");
        var state = new StringBuilder(Hash(bytes));
        state.Append(EditorJsonUtility.ToJson(database)).Append(FileHash(DatabasePath));
        string localePath = AssetDatabase.GetAssetPath(locale);
        state.Append(EditorJsonUtility.ToJson(locale)).Append(FileHash(localePath)).Append(FileHash(localePath + ".meta"));
        foreach (var report in reports)
        {
            string assetPath = AssetDatabase.GetAssetPath(report);
            if (string.IsNullOrEmpty(assetPath)) { plan.Errors.Add("저장되지 않은 보고서: " + report.ReportId); continue; }
            if (EditorUtility.IsDirty(report)) plan.Errors.Add("저장하지 않은 보고서 변경: " + assetPath);
            string before = EditorJsonUtility.ToJson(report);
            string fileHash = FileHash(assetPath), metaHash = FileHash(assetPath + ".meta");
            state.Append(assetPath).Append(before).Append(fileHash).Append(metaHash);
            var clone = ScriptableObject.CreateInstance<ProgramReportData>();
            try
            {
                EditorJsonUtility.FromJsonOverwrite(before, clone);
                using var so = new SerializedObject(clone);
                string id = report.ReportId;
                var localized = so.FindProperty("localizedReports");
                CheckLocales(localized, id, plan);
                var reportRows = text.Where(r => r["Report_ID"] == id).ToList();
                foreach (string field in new[] { "title", "body" })
                {
                    var matching = reportRows.Where(r => r["Field"] == field).ToList();
                    if (matching.Count != 1) { plan.Errors.Add(id + "/" + field + ": 행 누락 또는 중복"); continue; }
                    var row = matching[0];
                    string value = row["Russian_Text_Template"];
                    if (string.IsNullOrWhiteSpace(value)) { plan.Errors.Add($"{TextSheet} {row.Number}행: 빈 번역"); continue; }
                    if (field == "body") ValidateBody(so.FindProperty("body").stringValue, value, id, plan);
                    var entry = LocaleEntry(localized, locale);
                    string previous = entry.FindPropertyRelative(field).stringValue;
                    if (previous != value)
                        plan.Details.Add($"{TextSheet} {row.Number}행 → {assetPath} / ru.{field}\n기존: {previous}\n적용: {value}\n");
                    entry.FindPropertyRelative(field).stringValue = value;
                }
                foreach (var row in reportRows.Where(r => r["Field"] != "title" && r["Field"] != "body"))
                    plan.Errors.Add($"{TextSheet} {row.Number}행: 지원하지 않는 필드 {row["Field"]}");
                var blanks = so.FindProperty("blanks");
                var blankIds = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < blanks.arraySize; i++)
                {
                    var blank = blanks.GetArrayElementAtIndex(i);
                    string blankId = blank.FindPropertyRelative("blankId").stringValue;
                    if (string.IsNullOrWhiteSpace(blankId) || !blankIds.Add(blankId)) plan.Errors.Add(id + ": 빈칸 ID 누락/중복 " + blankId);
                    var localizedAnswers = blank.FindPropertyRelative("localizedAnswers");
                    CheckLocales(localizedAnswers, id + "/" + blankId, plan);
                    var matching = answers.Where(r => r["Report_ID"] == id && r["Blank_ID"] == blankId).ToList();
                    if (matching.Count != 1) { plan.Errors.Add(id + "/" + blankId + ": 정답 행 누락/중복"); continue; }
                    var row = matching[0];
                    if (row["Group_ID"] != blank.FindPropertyRelative("interchangeableAnswerGroupId").stringValue)
                        plan.Errors.Add(id + "/" + blankId + ": 정답 교환 그룹 불일치");
                    string primary = row["Russian_Primary_Answer"];
                    string[] aliases = row["Russian_All_Accepted_Aliases"].Split(';').Select(a => a.Trim()).ToArray();
                    if (string.IsNullOrWhiteSpace(primary) || aliases.Any(string.IsNullOrWhiteSpace) || !aliases.Contains(primary))
                    { plan.Errors.Add($"{BlankSheet} {row.Number}행: 빈 정답 또는 대표 정답 누락"); continue; }
                    if (aliases[0] != primary)
                        plan.Errors.Add($"{BlankSheet} {row.Number}행: 대표 정답은 허용 목록의 첫 항목이어야 합니다.");
                    foreach (var alias in aliases.Where(a => a.Length > 32))
                        plan.Warnings.Add($"{id}/{blankId}: 정답 {alias.Length}자 (게임 입력 제한 32자), 원문 보존: {alias}");
                    if (!aliases.Any(a => a.Length <= 32)) plan.Errors.Add(id + "/" + blankId + ": 입력 가능한 정답이 없습니다.");
                    var entry = LocaleEntry(localizedAnswers, locale).FindPropertyRelative("answers");
                    var previous = Enumerable.Range(0, entry.arraySize).Select(j => entry.GetArrayElementAtIndex(j).stringValue).ToArray();
                    if (!previous.SequenceEqual(aliases))
                        plan.Details.Add($"{BlankSheet} {row.Number}행 → {assetPath} / {blankId} / ru.answers\n기존: {string.Join("; ", previous)}\n적용: {string.Join("; ", aliases)}\n");
                    entry.arraySize = aliases.Length;
                    for (int j = 0; j < aliases.Length; j++) entry.GetArrayElementAtIndex(j).stringValue = aliases[j];
                }
                foreach (var row in answers.Where(r => r["Report_ID"] == id && !blankIds.Contains(r["Blank_ID"])))
                    plan.Errors.Add($"{BlankSheet} {row.Number}행: 없는 빈칸 {row["Blank_ID"]}");
                so.ApplyModifiedPropertiesWithoutUndo();
                string after = EditorJsonUtility.ToJson(clone);
                if (ProtectedJson(before) != ProtectedJson(after)) throw new InvalidOperationException("러시아어 외 변경 감지: " + id);
                if (before != after) plan.Changes.Add(new Change
                {
                    path = assetPath, guid = AssetDatabase.AssetPathToGUID(assetPath), beforeJson = before,
                    afterJson = after, beforeHash = fileHash, beforeMetaHash = metaHash
                });
            }
            finally { UnityEngine.Object.DestroyImmediate(clone); }
        }
        plan.Fingerprint = Hash(Encoding.UTF8.GetBytes(state.ToString()));
        return plan;
    }

    public static string Apply(Plan inspected)
    {
        if (inspected == null) throw new InvalidOperationException("먼저 검사하세요.");
        var plan = Inspect(inspected.Path);
        if (plan.Errors.Count != 0) throw new InvalidOperationException(plan.Report);
        if (plan.Fingerprint != inspected.Fingerprint) throw new InvalidOperationException("검사 이후 엑셀/프로젝트가 변경됐습니다. 다시 검사하세요.");
        if (plan.Changes.Count == 0) return "변경 0개. 기존 백업은 유지했습니다.";
        if (File.Exists(LastPath))
        {
            var last = ReadBackup(File.ReadAllText(LastPath));
            if (last.status == "pending") throw new InvalidOperationException("미완료 적용이 있습니다. 먼저 마지막 적용을 복원하세요.");
        }
        string folder = BackupRoot + "/" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(folder);
        for (int i = 0; i < plan.Changes.Count; i++)
        {
            var c = plan.Changes[i];
            c.backupFile = i + ".asset.backup";
            File.Copy(c.path, folder + "/" + c.backupFile, false);
            if (FileHash(folder + "/" + c.backupFile) != c.beforeHash) throw new IOException("백업 검증 실패: " + c.path);
        }
        var backup = new Backup { project = Application.dataPath, source = plan.Path, fingerprint = plan.Fingerprint,
            status = "pending", changes = plan.Changes };
        SaveBackup(folder, backup);
        AtomicText(LastPath, folder);
        try
        {
            foreach (var c in backup.changes)
            {
                var report = Load(c);
                EditorJsonUtility.FromJsonOverwrite(c.afterJson, report);
                EditorUtility.SetDirty(report);
                if (EditorJsonUtility.ToJson(report) != c.afterJson) throw new InvalidOperationException("메모리 대조 실패: " + c.path);
                AssetDatabase.SaveAssetIfDirty(report);
                c.afterHash = FileHash(c.path);
                SaveBackup(folder, backup);
            }
            foreach (var c in backup.changes)
            {
                AssetDatabase.ImportAsset(c.path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                if (EditorJsonUtility.ToJson(Load(c)) != c.afterJson || FileHash(c.path + ".meta") != c.beforeMetaHash)
                    throw new InvalidOperationException("저장 후 대조 실패: " + c.path);
            }
            var verification = Inspect(plan.Path);
            if (verification.Errors.Count != 0 || verification.Changes.Count != 0)
                throw new InvalidOperationException("재검사 실패: " + verification.Report);
            backup.status = "applied";
            SaveBackup(folder, backup);
            string result = $"적용 완료: 보고서 {plan.Reports}개 / 제목·본문 {plan.Texts}개 / 정답 목록 {plan.Blanks}개.\n" +
                "저장 후 값 일치, 러시아어 외 데이터 보존, 재검사 변경 0개 확인.\n백업: " + folder + "\n\n" + plan.Report;
            File.WriteAllText(folder + "/verification.txt", result, new UTF8Encoding(false));
            return result;
        }
        catch (Exception error)
        {
            try { Restore(folder, backup, false); }
            catch (Exception rollback)
            { throw new InvalidOperationException("적용 실패: " + error.Message + "\n복원 실패: " + rollback.Message + "\n백업: " + folder); }
            throw new InvalidOperationException("적용 실패하여 원본을 복원했습니다: " + error.Message);
        }
    }

    public static string RestoreLast()
    {
        EnsureIdle();
        if (!File.Exists(LastPath)) throw new InvalidOperationException("복원할 백업이 없습니다.");
        string folder = File.ReadAllText(LastPath);
        Restore(folder, ReadBackup(folder), true);
        return "마지막 가져오기 이전의 보고서 에셋을 복원하고 파일 해시를 검증했습니다.";
    }

    private static void Restore(string folder, Backup backup, bool checkConflicts)
    {
        if (backup.project != Application.dataPath) throw new InvalidOperationException("다른 프로젝트의 백업입니다.");
        if (backup.status == "restored") throw new InvalidOperationException("이미 복원한 작업입니다.");
        foreach (var c in backup.changes)
        {
            var asset = Load(c);
            if (FileHash(c.path + ".meta") != c.beforeMetaHash || FileHash(folder + "/" + c.backupFile) != c.beforeHash)
                throw new InvalidOperationException("백업/메타데이터 불일치: " + c.path);
            if (checkConflicts && (EditorUtility.IsDirty(asset) ||
                (FileHash(c.path) != c.afterHash && !(backup.status == "pending" && FileHash(c.path) == c.beforeHash))))
                throw new InvalidOperationException("적용 이후 변경되어 복원 중단: " + c.path);
        }
        foreach (var c in backup.changes)
        {
            File.Copy(folder + "/" + c.backupFile, c.path, true);
            AssetDatabase.ImportAsset(c.path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            if (FileHash(c.path) != c.beforeHash) throw new IOException("복원 파일 검증 실패: " + c.path);
        }
        backup.status = "restored";
        SaveBackup(folder, backup);
    }

    private static ProgramReportData Load(Change c)
    {
        if (!c.path.StartsWith("Assets/Data/Report/", StringComparison.Ordinal) || c.path.Contains("..") ||
            AssetDatabase.AssetPathToGUID(c.path) != c.guid)
            throw new InvalidOperationException("보고서 경로/GUID가 변경됐습니다: " + c.path);
        return AssetDatabase.LoadAssetAtPath<ProgramReportData>(c.path)
            ?? throw new InvalidOperationException("보고서 누락: " + c.path);
    }

    private static void EnsureIdle()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            throw new InvalidOperationException("재생/컴파일/에셋 갱신이 끝난 뒤 실행하세요.");
    }

    private static bool Russian(SerializedProperty entry)
    {
        var locale = entry.FindPropertyRelative("locale").objectReferenceValue as Locale;
        return locale != null && locale.Identifier.Code.Replace('_', '-').Split('-')[0].Equals("ru", StringComparison.OrdinalIgnoreCase);
    }

    private static void CheckLocales(SerializedProperty array, string label, Plan plan)
    {
        if (Enumerable.Range(0, array.arraySize).Count(i => Russian(array.GetArrayElementAtIndex(i))) > 1)
            plan.Errors.Add(label + ": 러시아어 항목 중복");
    }

    private static SerializedProperty LocaleEntry(SerializedProperty array, Locale locale)
    {
        for (int i = 0; i < array.arraySize; i++)
            if (Russian(array.GetArrayElementAtIndex(i))) return array.GetArrayElementAtIndex(i);
        int index = array.arraySize;
        array.InsertArrayElementAtIndex(index);
        var entry = array.GetArrayElementAtIndex(index);
        entry.FindPropertyRelative("locale").objectReferenceValue = locale;
        var title = entry.FindPropertyRelative("title");
        if (title != null)
        {
            title.stringValue = "";
            entry.FindPropertyRelative("body").stringValue = "";
        }
        else entry.FindPropertyRelative("answers").arraySize = 0;
        return entry;
    }

    private static string ProtectedJson(string json)
    {
        var clone = ScriptableObject.CreateInstance<ProgramReportData>();
        try
        {
            EditorJsonUtility.FromJsonOverwrite(json, clone);
            using var so = new SerializedObject(clone);
            RemoveRussian(so.FindProperty("localizedReports"));
            var blanks = so.FindProperty("blanks");
            for (int i = 0; i < blanks.arraySize; i++) RemoveRussian(blanks.GetArrayElementAtIndex(i).FindPropertyRelative("localizedAnswers"));
            so.ApplyModifiedPropertiesWithoutUndo();
            return EditorJsonUtility.ToJson(clone);
        }
        finally { UnityEngine.Object.DestroyImmediate(clone); }
    }

    private static void RemoveRussian(SerializedProperty array)
    {
        for (int i = array.arraySize - 1; i >= 0; i--)
            if (Russian(array.GetArrayElementAtIndex(i))) array.DeleteArrayElementAtIndex(i);
    }

    private static void Unique(IEnumerable<string> values, string label, Plan plan)
    {
        foreach (var group in values.GroupBy(v => v, StringComparer.Ordinal))
            if (string.IsNullOrWhiteSpace(group.Key) || group.Count() != 1) plan.Errors.Add(label + " 누락/중복: " + group.Key);
    }

    private static void ValidateBody(string original, string translated, string id, Plan plan)
    {
        const string pattern = @"\[\[([a-zA-Z0-9_]+)\]\]";
        string[] Tokens(string value) => Regex.Matches(value, pattern).Cast<Match>().Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal).ToArray();
        if (!Tokens(original).SequenceEqual(Tokens(translated))) plan.Errors.Add(id + ": 본문 빈칸 ID 또는 출현 횟수 불일치");
        string residue = Regex.Replace(translated, pattern, "");
        if (residue.Contains("[[") || residue.Contains("]]")) plan.Errors.Add(id + ": 잘못된 빈칸 표시");
        var stack = new Stack<string>();
        foreach (Match match in Regex.Matches(translated, @"<(/?)([a-zA-Z]+)([^>]*)>"))
        {
            string tag = match.Groups[2].Value;
            if (match.Groups[3].Value.EndsWith("/") || tag == "br") continue;
            if (match.Groups[1].Value == "") stack.Push(tag);
            else if (stack.Count == 0 || stack.Pop() != tag) plan.Errors.Add(id + ": 서식 태그 닫힘 불일치 " + match.Value);
        }
        if (stack.Count != 0) plan.Errors.Add(id + ": 닫히지 않은 서식 태그");
        string[] Tags(string value) => Regex.Matches(value, @"<[^>]+>").Cast<Match>().Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal).ToArray();
        if (!Tags(original).SequenceEqual(Tags(translated))) plan.Errors.Add(id + ": 기본 본문과 서식 태그 불일치");
    }

    private static Backup ReadBackup(string folder)
    {
        string root = System.IO.Path.GetFullPath(BackupRoot) + System.IO.Path.DirectorySeparatorChar;
        if (!System.IO.Path.GetFullPath(folder).StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("잘못된 백업 경로");
        return JsonUtility.FromJson<Backup>(File.ReadAllText(folder + "/manifest.json"));
    }

    private static void SaveBackup(string folder, Backup backup) => AtomicText(folder + "/manifest.json", JsonUtility.ToJson(backup, true));
    private static void AtomicText(string path, string text)
    {
        File.WriteAllText(path + ".tmp", text, new UTF8Encoding(false));
        if (File.Exists(path)) File.Replace(path + ".tmp", path, null);
        else File.Move(path + ".tmp", path);
    }
    private static string FileHash(string path) => Hash(File.ReadAllBytes(path));
    private static string Hash(byte[] bytes)
    {
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(bytes));
    }
}
