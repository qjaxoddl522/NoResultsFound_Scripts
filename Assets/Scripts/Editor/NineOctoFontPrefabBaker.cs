#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

public static class NineOctoFontPrefabBaker
{
    private const string NineOctoProfilePath =
        "Assets/Data/Fonts/NineOctoFontProfile.asset";
    public const string SiteShellPrefabPath =
        "Assets/Prefabs/Page/NineOctoPage.prefab";
    public const string SitePagesFolder =
        "Assets/Prefabs/Official/Pages";

    public readonly struct Result
    {
        public Result(int prefabCount, int textCount, int changedTextCount)
        {
            PrefabCount = prefabCount;
            TextCount = textCount;
            ChangedTextCount = changedTextCount;
        }

        public int PrefabCount { get; }
        public int TextCount { get; }
        public int ChangedTextCount { get; }
    }

    [MenuItem("Tools/OS Desktop/Apply NineOcto Fonts To Prefabs")]
    private static void ApplySavedNineOctoProfile()
    {
        SiteFontProfileSO profile =
            AssetDatabase.LoadAssetAtPath<SiteFontProfileSO>(
                NineOctoProfilePath);
        if (profile == null)
        {
            EditorUtility.DisplayDialog(
                "NineOcto 폰트 프로필 없음",
                $"프로필을 찾을 수 없습니다:\n{NineOctoProfilePath}",
                "확인");
            return;
        }

        try
        {
            Result result = Apply(profile, profile);
            profile.RecordBakedTargets();
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog(
                "NineOcto 프리팹 폰트 적용 완료",
                $"{result.PrefabCount}개 프리팹의 TMP 텍스트 " +
                $"{result.TextCount}개를 검사하고 " +
                $"{result.ChangedTextCount}개를 변경했습니다.",
                "확인");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(
                "NineOcto 프리팹 폰트 적용 실패",
                exception.Message,
                "확인");
        }
    }

    public static Result Apply(
        SiteFontProfileSO roleSourceProfile,
        SiteFontProfileSO targetProfile)
    {
        if (roleSourceProfile == null)
            throw new ArgumentNullException(nameof(roleSourceProfile));
        if (targetProfile == null)
            throw new ArgumentNullException(nameof(targetProfile));
        if (targetProfile.RegularFont == null)
        {
            throw new InvalidOperationException(
                "NineOcto 폰트를 프리팹에 적용하려면 일반 폰트가 필요합니다.");
        }

        string[] prefabPaths = CollectPrefabPaths();
        Dictionary<string, Dictionary<string, SiteFontRole>> roleMaps =
            CaptureAllRoles(
                prefabPaths,
                roleSourceProfile,
                targetProfile);
        int totalTexts = 0;
        int totalChanged = 0;

        try
        {
            for (int i = 0; i < prefabPaths.Length; i++)
            {
                string path = prefabPaths[i];
                EditorUtility.DisplayProgressBar(
                    "NineOcto 폰트를 프리팹에 적용 중",
                    path,
                    prefabPaths.Length > 0
                        ? (float)i / prefabPaths.Length
                        : 1f);

                ProcessPrefab(
                    path,
                    targetProfile,
                    roleMaps[path],
                    out int textCount,
                    out int changedCount);
                totalTexts += textCount;
                totalChanged += changedCount;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        AssetDatabase.SaveAssets();
        return new Result(prefabPaths.Length, totalTexts, totalChanged);
    }

    public static string[] CollectPrefabPaths()
    {
        string[] guids =
            AssetDatabase.FindAssets("t:Prefab", new[] { SitePagesFolder });
        var paths = new List<string>(guids.Length + 1);

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!string.IsNullOrEmpty(path) && !paths.Contains(path))
                paths.Add(path);
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(SiteShellPrefabPath)
            != null)
        {
            paths.Add(SiteShellPrefabPath);
        }

        // Roles are captured in a first pass, so the template can be written
        // first and its role tags will be inherited by the article variants.
        paths.Sort(ComparePrefabPaths);
        return paths.ToArray();
    }

    private static int ComparePrefabPaths(string left, string right)
    {
        bool leftTemplate = IsTemplate(left);
        bool rightTemplate = IsTemplate(right);
        if (leftTemplate != rightTemplate)
            return leftTemplate ? -1 : 1;

        return string.Compare(left, right, StringComparison.Ordinal);
    }

    private static bool IsTemplate(string path)
    {
        return path.EndsWith(
            "OfficialArticle_Template.prefab",
            StringComparison.Ordinal);
    }

    private static void ProcessPrefab(
        string prefabPath,
        SiteFontProfileSO targetProfile,
        Dictionary<string, SiteFontRole> roleMap,
        out int textCount,
        out int changedCount)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            textCount = texts.Length;
            changedCount = 0;

            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text text = texts[i];
                if (text == null)
                    continue;

                string textKey = BuildTextKey(root.transform, text);
                if (!roleMap.TryGetValue(textKey, out SiteFontRole role))
                    role = targetProfile.ResolveRole(text);

                bool changed = EnsureRoleTag(text, role);
                changed |= targetProfile.Apply(text, role);
                if (changed)
                {
                    changedCount++;
                    EditorUtility.SetDirty(text);
                    if (PrefabUtility.IsPartOfPrefabInstance(text))
                    {
                        PrefabUtility.RecordPrefabInstancePropertyModifications(
                            text);
                    }
                }
            }

            if (changedCount <= 0)
                return;

            PrefabUtility.SaveAsPrefabAsset(
                root,
                prefabPath,
                out bool success);
            if (!success)
            {
                throw new InvalidOperationException(
                    $"NineOcto 폰트 프리팹 저장에 실패했습니다: {prefabPath}");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Dictionary<
        string,
        Dictionary<string, SiteFontRole>> CaptureAllRoles(
        string[] prefabPaths,
        SiteFontProfileSO roleSourceProfile,
        SiteFontProfileSO targetProfile)
    {
        var result =
            new Dictionary<string, Dictionary<string, SiteFontRole>>(
                StringComparer.Ordinal);

        for (int i = 0; i < prefabPaths.Length; i++)
        {
            string path = prefabPaths[i];
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                TMP_Text[] texts =
                    root.GetComponentsInChildren<TMP_Text>(true);
                var roles = new Dictionary<string, SiteFontRole>(
                    StringComparer.Ordinal);
                for (int j = 0; j < texts.Length; j++)
                {
                    TMP_Text text = texts[j];
                    if (text == null)
                        continue;

                    SiteFontRoleTag roleTag =
                        text.GetComponent<SiteFontRoleTag>();
                    SiteFontRole role = roleTag != null
                        ? roleTag.Role
                        : ResolveRoleAcrossProfiles(
                            text,
                            roleSourceProfile,
                            targetProfile);
                    roles[BuildTextKey(root.transform, text)] = role;
                }

                result[path] = roles;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        return result;
    }

    private static SiteFontRole ResolveRoleAcrossProfiles(
        TMP_Text text,
        SiteFontProfileSO roleSourceProfile,
        SiteFontProfileSO targetProfile)
    {
        SiteFontRole sourceRole = roleSourceProfile.ResolveRole(text);
        if (sourceRole != SiteFontRole.Regular)
            return sourceRole;

        SiteFontRole targetRole = targetProfile.ResolveRole(text);
        return targetRole != SiteFontRole.Regular
            ? targetRole
            : SiteFontRole.Regular;
    }

    private static bool EnsureRoleTag(
        TMP_Text text,
        SiteFontRole role)
    {
        SiteFontRoleTag roleTag = text.GetComponent<SiteFontRoleTag>();
        bool added = roleTag == null;
        if (added)
            roleTag = text.gameObject.AddComponent<SiteFontRoleTag>();

        bool roleChanged = roleTag.SetRole(role);
        if (added || roleChanged)
        {
            EditorUtility.SetDirty(roleTag);
            if (PrefabUtility.IsPartOfPrefabInstance(roleTag))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(
                    roleTag);
            }
        }

        return added || roleChanged;
    }

    private static string BuildTextKey(
        Transform prefabRoot,
        TMP_Text text)
    {
        var siblingIndices = new List<int>();
        Transform current = text.transform;
        while (current != null)
        {
            siblingIndices.Add(current.GetSiblingIndex());
            if (current == prefabRoot)
                break;
            current = current.parent;
        }

        siblingIndices.Reverse();
        var builder = new StringBuilder(siblingIndices.Count * 4 + 4);
        for (int i = 0; i < siblingIndices.Count; i++)
        {
            if (i > 0)
                builder.Append('/');
            builder.Append(siblingIndices[i]);
        }

        TMP_Text[] components = text.GetComponents<TMP_Text>();
        int componentIndex = Array.IndexOf(components, text);
        builder.Append('#');
        builder.Append(componentIndex);
        return builder.ToString();
    }
}
#endif
