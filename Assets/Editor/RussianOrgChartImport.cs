using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;

public static class RussianOrgChartImport
{
    private const string AssetRoot = "Assets/Data/Diagram";
    private const string BackupRoot = "UserSettings/RussianOrgChartImport";
    private const string LastPath = BackupRoot + "/last.txt";

    public sealed class Plan
    {
        public string Path, Fingerprint;
        public int Characters, Fields, Aliases;
        public readonly List<Change> Changes = new List<Change>();
        public readonly List<string> Errors = new List<string>(), Details = new List<string>();
        public string Report => $"인물 {Characters}명 / 정답 필드 {Fields}개 / 허용 표기 {Aliases}개\n" +
            $"변경 에셋 {Changes.Count}개 / 오류 {Errors.Count}개\n" +
            string.Join("\n", Errors.Select(e => "오류: " + e)) + "\n\n" + string.Join("\n", Details);
    }

    [Serializable]
    public sealed class Change
    {
        public string path, guid, beforeJson, afterJson, beforeHash, afterHash, metaHash, backupFile;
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
        var rows = RussianReportWorkbook.Read(bytes, "Deduction_OrgChart", "Character_ID", "Field_Type",
            "Russian_Primary_Answer", "Russian_All_Accepted_Aliases");
        plan.Fields = rows.Count;
        var locales = LocalizationEditorSettings.GetLocales().Where(l => l.Identifier.Code == "ru").ToList();
        if (locales.Count != 1) throw new InvalidOperationException("Russian (ru) 로케일이 정확히 하나 있어야 합니다.");
        Locale locale = locales[0];
        var assets = AssetDatabase.FindAssets("t:OrgChartCharacterDefinitionSO", new[] { AssetRoot })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal)
            .Select(AssetDatabase.LoadAssetAtPath<OrgChartCharacterDefinitionSO>).ToList();
        if (assets.Count == 0) throw new InvalidOperationException("조직도 인물 에셋이 없습니다.");
        plan.Characters = assets.Count;
        foreach (var group in assets.GroupBy(a => a.DefinitionId, StringComparer.Ordinal))
            if (string.IsNullOrWhiteSpace(group.Key) || group.Count() != 1) plan.Errors.Add("인물 ID 누락/중복: " + group.Key);
        foreach (var group in rows.GroupBy(r => r["Character_ID"] + "/" + r["Field_Type"], StringComparer.Ordinal))
            if (group.Count() != 1) plan.Errors.Add("엑셀 행 중복: " + group.Key);
        foreach (var row in rows)
        {
            if (!assets.Any(a => a.DefinitionId == row["Character_ID"])) plan.Errors.Add($"{row.Number}행: 없는 인물 ID {row["Character_ID"]}");
            if (row["Field_Type"] != "nickname" && row["Field_Type"] != "role") plan.Errors.Add($"{row.Number}행: 잘못된 필드 {row["Field_Type"]}");
        }
        var state = new StringBuilder(Hash(bytes));
        string localePath = AssetDatabase.GetAssetPath(locale);
        state.Append(EditorJsonUtility.ToJson(locale)).Append(FileHash(localePath)).Append(FileHash(localePath + ".meta"));
        foreach (var asset in assets)
        {
            string assetPath = AssetDatabase.GetAssetPath(asset);
            if (EditorUtility.IsDirty(asset)) plan.Errors.Add("저장하지 않은 변경: " + assetPath);
            string before = EditorJsonUtility.ToJson(asset);
            string hash = FileHash(assetPath), metaHash = FileHash(assetPath + ".meta");
            state.Append(assetPath).Append(before).Append(hash).Append(metaHash);
            var clone = ScriptableObject.CreateInstance<OrgChartCharacterDefinitionSO>();
            try
            {
                EditorJsonUtility.FromJsonOverwrite(before, clone);
                using var so = new SerializedObject(clone);
                var array = so.FindProperty("localeAnswers");
                var indices = Enumerable.Range(0, array.arraySize).Where(i => IsRussian(array.GetArrayElementAtIndex(i))).ToList();
                if (indices.Count > 1) { plan.Errors.Add(asset.DefinitionId + ": 러시아어 항목 중복"); continue; }
                int index;
                if (indices.Count == 1) index = indices[0];
                else
                {
                    index = array.arraySize;
                    array.InsertArrayElementAtIndex(index);
                    var added = array.GetArrayElementAtIndex(index);
                    added.FindPropertyRelative("locale").objectReferenceValue = locale;
                    added.FindPropertyRelative("nicknameAnswers").arraySize = 0;
                    added.FindPropertyRelative("roleAnswers").arraySize = 0;
                }
                foreach (string field in new[] { "nickname", "role" })
                {
                    var matching = rows.Where(r => r["Character_ID"] == asset.DefinitionId && r["Field_Type"] == field).ToList();
                    if (matching.Count != 1) { plan.Errors.Add(asset.DefinitionId + "/" + field + ": 행 누락/중복"); continue; }
                    var row = matching[0];
                    string primary = row["Russian_Primary_Answer"];
                    string[] answers = row["Russian_All_Accepted_Aliases"].Split(';').Select(v => v.Trim()).ToArray();
                    if (string.IsNullOrWhiteSpace(primary) || answers.Any(string.IsNullOrWhiteSpace) || answers[0] != primary)
                    { plan.Errors.Add($"{row.Number}행: 빈 정답 또는 첫 정답과 대표 정답 불일치"); continue; }
                    plan.Aliases += answers.Length;
                    var target = array.GetArrayElementAtIndex(index).FindPropertyRelative(field + "Answers");
                    string[] previous = Enumerable.Range(0, target.arraySize).Select(i => target.GetArrayElementAtIndex(i).stringValue).ToArray();
                    if (!previous.SequenceEqual(answers))
                        plan.Details.Add($"{row.Number}행 → {assetPath} / ru.{field}\n기존: {string.Join("; ", previous)}\n적용: {string.Join("; ", answers)}\n");
                    target.arraySize = answers.Length;
                    for (int i = 0; i < answers.Length; i++) target.GetArrayElementAtIndex(i).stringValue = answers[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                string after = EditorJsonUtility.ToJson(clone);
                if (ProtectedJson(before) != ProtectedJson(after)) throw new InvalidOperationException("러시아어 외 변경: " + assetPath);
                if (before != after) plan.Changes.Add(new Change { path = assetPath, guid = AssetDatabase.AssetPathToGUID(assetPath),
                    beforeJson = before, afterJson = after, beforeHash = hash, metaHash = metaHash });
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
        if (plan.Fingerprint != inspected.Fingerprint) throw new InvalidOperationException("검사 이후 변경됐습니다. 다시 검사하세요.");
        if (plan.Changes.Count == 0) return "변경 0개. 기존 백업을 유지했습니다.";
        if (File.Exists(LastPath) && ReadBackup(File.ReadAllText(LastPath)).status == "pending")
            throw new InvalidOperationException("미완료 적용을 먼저 복원하세요.");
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
                var asset = Load(c);
                EditorJsonUtility.FromJsonOverwrite(c.afterJson, asset);
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
                c.afterHash = FileHash(c.path);
                SaveBackup(folder, backup);
            }
            foreach (var c in backup.changes)
            {
                AssetDatabase.ImportAsset(c.path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                if (EditorJsonUtility.ToJson(Load(c)) != c.afterJson || FileHash(c.path + ".meta") != c.metaHash)
                    throw new InvalidOperationException("저장 후 대조 실패: " + c.path);
            }
            var verified = Inspect(plan.Path);
            if (verified.Errors.Count != 0 || verified.Changes.Count != 0) throw new InvalidOperationException("재검사 실패: " + verified.Report);
            backup.status = "applied";
            SaveBackup(folder, backup);
            string result = $"조직도 적용 완료: {plan.Characters}명 / {plan.Fields}개 필드 / {plan.Aliases}개 허용 표기.\n" +
                "저장 후 값 일치, 러시아어 외 보존, 재검사 변경 0개.\n백업: " + folder + "\n\n" + plan.Report;
            File.WriteAllText(folder + "/verification.txt", result, new UTF8Encoding(false));
            return result;
        }
        catch (Exception error)
        {
            try { Restore(folder, backup, false); }
            catch (Exception rollback) { throw new InvalidOperationException("적용 실패: " + error.Message + "\n복원 실패: " + rollback.Message + "\n백업: " + folder); }
            throw new InvalidOperationException("적용 실패로 원본 복원: " + error.Message);
        }
    }

    public static string RestoreLast()
    {
        EnsureIdle();
        if (!File.Exists(LastPath)) throw new InvalidOperationException("복원할 백업이 없습니다.");
        string folder = File.ReadAllText(LastPath);
        Restore(folder, ReadBackup(folder), true);
        return "조직도 적용 전 원본을 복원하고 파일 해시를 검증했습니다.";
    }

    private static void Restore(string folder, Backup backup, bool conflicts)
    {
        if (backup.project != Application.dataPath || backup.status == "restored") throw new InvalidOperationException("복원할 수 없는 백업입니다.");
        foreach (var c in backup.changes)
        {
            var asset = Load(c);
            if (FileHash(c.path + ".meta") != c.metaHash || FileHash(folder + "/" + c.backupFile) != c.beforeHash)
                throw new InvalidOperationException("백업/메타데이터 불일치: " + c.path);
            if (conflicts && (EditorUtility.IsDirty(asset) ||
                (FileHash(c.path) != c.afterHash && !(backup.status == "pending" && FileHash(c.path) == c.beforeHash))))
                throw new InvalidOperationException("적용 이후 변경되어 복원 중단: " + c.path);
        }
        foreach (var c in backup.changes)
        {
            File.Copy(folder + "/" + c.backupFile, c.path, true);
            AssetDatabase.ImportAsset(c.path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            if (FileHash(c.path) != c.beforeHash) throw new IOException("복원 검증 실패: " + c.path);
        }
        backup.status = "restored";
        SaveBackup(folder, backup);
    }

    private static OrgChartCharacterDefinitionSO Load(Change c)
    {
        if (!c.path.StartsWith(AssetRoot + "/", StringComparison.Ordinal) || c.path.Contains("..") || AssetDatabase.AssetPathToGUID(c.path) != c.guid)
            throw new InvalidOperationException("에셋 경로/GUID 변경: " + c.path);
        return AssetDatabase.LoadAssetAtPath<OrgChartCharacterDefinitionSO>(c.path) ?? throw new InvalidOperationException("에셋 누락: " + c.path);
    }

    private static bool IsRussian(SerializedProperty entry) =>
        entry.FindPropertyRelative("locale").objectReferenceValue is Locale locale &&
        string.Equals(locale.Identifier.Code, "ru", StringComparison.OrdinalIgnoreCase);

    private static string ProtectedJson(string json)
    {
        var clone = ScriptableObject.CreateInstance<OrgChartCharacterDefinitionSO>();
        try
        {
            EditorJsonUtility.FromJsonOverwrite(json, clone);
            using var so = new SerializedObject(clone);
            var array = so.FindProperty("localeAnswers");
            for (int i = array.arraySize - 1; i >= 0; i--) if (IsRussian(array.GetArrayElementAtIndex(i))) array.DeleteArrayElementAtIndex(i);
            so.ApplyModifiedPropertiesWithoutUndo();
            return EditorJsonUtility.ToJson(clone);
        }
        finally { UnityEngine.Object.DestroyImmediate(clone); }
    }

    private static void EnsureIdle()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            throw new InvalidOperationException("재생/컴파일/에셋 갱신이 끝난 뒤 실행하세요.");
    }
    private static Backup ReadBackup(string folder)
    {
        if (!System.IO.Path.GetFullPath(folder).StartsWith(System.IO.Path.GetFullPath(BackupRoot) + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("잘못된 백업 경로");
        return JsonUtility.FromJson<Backup>(File.ReadAllText(folder + "/manifest.json"));
    }
    private static void SaveBackup(string folder, Backup backup) => AtomicText(folder + "/manifest.json", JsonUtility.ToJson(backup, true));
    private static void AtomicText(string path, string value)
    {
        File.WriteAllText(path + ".tmp", value, new UTF8Encoding(false));
        if (File.Exists(path)) File.Replace(path + ".tmp", path, null); else File.Move(path + ".tmp", path);
    }
    private static string FileHash(string path) => Hash(File.ReadAllBytes(path));
    private static string Hash(byte[] bytes)
    {
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(bytes));
    }
}
