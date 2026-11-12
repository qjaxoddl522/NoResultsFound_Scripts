#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

public sealed class PageFontReplacerWindow : EditorWindow
{
    private const string DefaultFolder = "Assets/Prefabs/Page";

    [SerializeField] private string targetFolder = DefaultFolder;
    [SerializeField] private TMP_FontAsset replacementFont;
    [SerializeField] private bool includeSubfolders = true;
    [SerializeField] private bool resetMaterialToFontDefault = true;
    [SerializeField] private bool excludeByName;
    [SerializeField] private string excludedNameTokens = "Logo,Brand,Title";

    private readonly List<ResultRow> lastResults = new List<ResultRow>();
    private Vector2 scrollPosition;
    private int lastScannedTextCount;
    private int lastChangedTextCount;
    private int lastScannedPrefabCount;
    private bool lastRunWasApply;

    [MenuItem("Tools/Darkweb/Fonts/Page Font Replacer")]
    private static void Open()
    {
        PageFontReplacerWindow window = GetWindow<PageFontReplacerWindow>("Page Font Replacer");
        window.minSize = new Vector2(460f, 360f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Page Prefab Font Replacer", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Replaces TMP_Text font assets in page prefabs. Default scope is Assets/Prefabs/Page.",
            MessageType.Info);

        DrawFolderControls();

        replacementFont = (TMP_FontAsset)EditorGUILayout.ObjectField(
            "Replacement TMP Font",
            replacementFont,
            typeof(TMP_FontAsset),
            false);

        includeSubfolders = EditorGUILayout.ToggleLeft(
            "Include Subfolders",
            includeSubfolders);

        resetMaterialToFontDefault = EditorGUILayout.ToggleLeft(
            "Reset Material To Font Default",
            resetMaterialToFontDefault);

        excludeByName = EditorGUILayout.ToggleLeft(
            "Exclude By Object Name",
            excludeByName);

        if (excludeByName)
        {
            using (new EditorGUI.IndentLevelScope())
                excludedNameTokens = EditorGUILayout.TextField("Name Tokens", excludedNameTokens);
        }

        EditorGUILayout.Space(8f);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Dry Run", GUILayout.Height(28f)))
                Run(apply: false);

            using (new EditorGUI.DisabledScope(replacementFont == null))
            {
                if (GUILayout.Button("Apply", GUILayout.Height(28f)))
                    Run(apply: true);
            }
        }

        DrawLastResults();
    }

    private void DrawFolderControls()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            targetFolder = EditorGUILayout.TextField("Target Folder", targetFolder);

            if (GUILayout.Button("Default", GUILayout.Width(70f)))
                targetFolder = DefaultFolder;

            if (GUILayout.Button("Selected", GUILayout.Width(78f)))
                UseSelectedFolder();
        }
    }

    private void DrawLastResults()
    {
        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("Last Result", EditorStyles.boldLabel);

        if (lastScannedPrefabCount == 0)
        {
            EditorGUILayout.LabelField("No run yet.");
            return;
        }

        string mode = lastRunWasApply ? "Applied" : "Dry Run";
        EditorGUILayout.LabelField($"{mode}: {lastChangedTextCount}/{lastScannedTextCount} TMP_Text objects in {lastScannedPrefabCount} prefabs.");

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

        if (lastResults.Count == 0)
        {
            EditorGUILayout.LabelField("No font changes needed.");
        }
        else
        {
            for (int i = 0; i < lastResults.Count; i++)
            {
                ResultRow result = lastResults[i];
                EditorGUILayout.LabelField($"{result.PrefabPath}  ({result.ChangedCount}/{result.ScannedCount})");
            }
        }

        EditorGUILayout.EndScrollView();
    }

    private void UseSelectedFolder()
    {
        string selectedPath = null;

        foreach (UnityEngine.Object selectedObject in Selection.objects)
        {
            string path = AssetDatabase.GetAssetPath(selectedObject);
            if (AssetDatabase.IsValidFolder(path))
            {
                selectedPath = path;
                break;
            }

            if (!string.IsNullOrEmpty(path))
            {
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    selectedPath = NormalizePath(directory);
                    break;
                }
            }
        }

        if (!string.IsNullOrEmpty(selectedPath))
            targetFolder = selectedPath;
    }

    private void Run(bool apply)
    {
        lastResults.Clear();
        lastScannedTextCount = 0;
        lastChangedTextCount = 0;
        lastScannedPrefabCount = 0;
        lastRunWasApply = apply;

        if (!ValidateInputs())
            return;

        string[] prefabPaths = FindPrefabPaths();
        string[] excludedTokens = ParseExcludedTokens();

        try
        {
            for (int i = 0; i < prefabPaths.Length; i++)
            {
                string prefabPath = prefabPaths[i];
                EditorUtility.DisplayProgressBar(
                    apply ? "Applying page font" : "Scanning page font",
                    prefabPath,
                    prefabPaths.Length > 0 ? (float)i / prefabPaths.Length : 1f);

                ProcessPrefab(prefabPath, apply, excludedTokens);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        if (apply)
            AssetDatabase.SaveAssets();

        LogResult(apply);
        Repaint();
    }

    private bool ValidateInputs()
    {
        targetFolder = NormalizePath(targetFolder);

        if (string.IsNullOrWhiteSpace(targetFolder) || !AssetDatabase.IsValidFolder(targetFolder))
        {
            EditorUtility.DisplayDialog(
                "Invalid Folder",
                $"Target folder does not exist:\n{targetFolder}",
                "OK");
            return false;
        }

        if (replacementFont == null)
        {
            EditorUtility.DisplayDialog(
                "Missing Font",
                "Select a TMP_FontAsset before running.",
                "OK");
            return false;
        }

        return true;
    }

    private string[] FindPrefabPaths()
    {
        string normalizedTargetFolder = NormalizePath(targetFolder);
        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { normalizedTargetFolder });
        List<string> paths = new List<string>(prefabGuids.Length);

        for (int i = 0; i < prefabGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
            if (string.IsNullOrEmpty(path))
                continue;

            path = NormalizePath(path);

            if (!includeSubfolders && !IsDirectChildOfFolder(path, normalizedTargetFolder))
                continue;

            paths.Add(path);
        }

        paths.Sort(StringComparer.Ordinal);
        return paths.ToArray();
    }

    private void ProcessPrefab(string prefabPath, bool apply, string[] excludedTokens)
    {
        lastScannedPrefabCount++;

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);

        try
        {
            TMP_Text[] texts = prefabRoot.GetComponentsInChildren<TMP_Text>(true);
            int scannedCount = 0;
            int changedCount = 0;

            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text text = texts[i];
                if (text == null)
                    continue;

                scannedCount++;
                lastScannedTextCount++;

                if (ShouldExclude(text, excludedTokens))
                    continue;

                if (text.font == replacementFont)
                    continue;

                changedCount++;
                lastChangedTextCount++;

                if (!apply)
                    continue;

                text.font = replacementFont;

                if (resetMaterialToFontDefault && replacementFont.material != null)
                    text.fontSharedMaterial = replacementFont.material;

                EditorUtility.SetDirty(text);
            }

            if (changedCount > 0)
            {
                lastResults.Add(new ResultRow(prefabPath, scannedCount, changedCount));

                if (apply)
                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private bool ShouldExclude(TMP_Text text, string[] excludedTokens)
    {
        if (!excludeByName || excludedTokens.Length == 0)
            return false;

        string objectName = text.gameObject.name;

        for (int i = 0; i < excludedTokens.Length; i++)
        {
            if (objectName.IndexOf(excludedTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }

    private string[] ParseExcludedTokens()
    {
        if (!excludeByName || string.IsNullOrWhiteSpace(excludedNameTokens))
            return Array.Empty<string>();

        string[] parts = excludedNameTokens.Split(',');
        List<string> tokens = new List<string>(parts.Length);

        for (int i = 0; i < parts.Length; i++)
        {
            string token = parts[i].Trim();
            if (!string.IsNullOrEmpty(token))
                tokens.Add(token);
        }

        return tokens.ToArray();
    }

    private void LogResult(bool apply)
    {
        string mode = apply ? "Applied" : "Dry run";
        Debug.Log($"{mode} page font replacement: {lastChangedTextCount}/{lastScannedTextCount} TMP_Text objects in {lastScannedPrefabCount} prefabs.");

        for (int i = 0; i < lastResults.Count; i++)
        {
            ResultRow result = lastResults[i];
            Debug.Log($"{result.PrefabPath}: {result.ChangedCount}/{result.ScannedCount} TMP_Text objects");
        }
    }

    private static bool IsDirectChildOfFolder(string assetPath, string folderPath)
    {
        string directory = NormalizePath(Path.GetDirectoryName(assetPath));
        return string.Equals(directory, folderPath, StringComparison.Ordinal);
    }

    private static string NormalizePath(string path)
    {
        return string.IsNullOrEmpty(path) ? string.Empty : path.Replace('\\', '/').TrimEnd('/');
    }

    private readonly struct ResultRow
    {
        public ResultRow(string prefabPath, int scannedCount, int changedCount)
        {
            PrefabPath = prefabPath;
            ScannedCount = scannedCount;
            ChangedCount = changedCount;
        }

        public string PrefabPath { get; }
        public int ScannedCount { get; }
        public int ChangedCount { get; }
    }
}
#endif
