using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class LocalDataResetMenu
{
    private const string MenuRoot = "Tools/Darkweb/Save Data/";
    private const string OpenFolderMenu = MenuRoot + "Open Save Folder";
    private const string ResetSettingsMenu = MenuRoot + "Reset Global Settings";
    private const string DeleteGameSavesMenu = MenuRoot + "Delete Game Saves";
    private const string DeleteProgressMetadataMenu = MenuRoot + "Delete Progress Metadata";
    private const string DeleteAllMenu = MenuRoot + "Delete All Local Data";

    [MenuItem(OpenFolderMenu, false, 0)]
    private static void OpenSaveFolder()
    {
        Directory.CreateDirectory(Application.persistentDataPath);
        EditorUtility.RevealInFinder(Application.persistentDataPath);
    }

    [MenuItem(ResetSettingsMenu, false, 20)]
    private static void ResetGlobalSettings()
    {
        bool hasSettings = PlayerProgressMetaSaveService.TryGetSettings(out _);
        bool hasLocale = !string.IsNullOrWhiteSpace(
            PlayerProgressMetaSaveService.GetSavedLocaleCode());

        if (!hasSettings && !hasLocale)
        {
            EditorUtility.DisplayDialog(
                "Reset Global Settings",
                "There are no saved global settings or locale to reset.",
                "OK");
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog(
            "Reset Global Settings?",
            "This clears the saved display, audio, and locale settings.\n\n"
            + "Achievement progress, site visit records, organization chart logs, "
            + "and game saves will be preserved.\n\n"
            + PlayerProgressMetaSaveService.SavePath,
            "Reset Settings",
            "Cancel");
        if (!confirmed)
            return;

        bool succeeded = PlayerProgressMetaSaveService.ClearSavedSettings();
        ShowResult(
            "Reset Global Settings",
            succeeded,
            "Global settings and the saved locale were reset.");
    }

    [MenuItem(DeleteGameSavesMenu, false, 21)]
    private static void DeleteGameSaves()
    {
        List<string> paths = GetGameSavePaths();
        if (paths.Count == 0)
        {
            EditorUtility.DisplayDialog(
                "Delete Game Saves",
                "There are no game saves to delete.",
                "OK");
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog(
            "Delete Game Saves?",
            $"This permanently deletes {paths.Count} autosave file(s).\n\n"
            + "Global settings and progress metadata will be preserved.\n\n"
            + Application.persistentDataPath,
            "Delete Game Saves",
            "Cancel");
        if (!confirmed)
            return;

        GameSaveService.DeleteAutosave();
        bool succeeded = GetGameSavePaths().Count == 0;
        ShowResult(
            "Delete Game Saves",
            succeeded,
            $"Deleted {paths.Count} game save file(s).");
    }

    [MenuItem(DeleteProgressMetadataMenu, false, 22)]
    private static void DeleteProgressMetadata()
    {
        List<string> paths = GetProgressMetadataPaths();
        if (paths.Count == 0)
        {
            EditorUtility.DisplayDialog(
                "Delete Progress Metadata",
                "There is no progress metadata to delete.",
                "OK");
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog(
            "Delete Progress Metadata?",
            "This permanently deletes global settings, the saved locale, achievement "
            + "progress, site visit records, and organization chart logs.\n\n"
            + "Game saves will be preserved.\n\n"
            + PlayerProgressMetaSaveService.SavePath,
            "Delete Metadata",
            "Cancel");
        if (!confirmed)
            return;

        PlayerProgressMetaSaveService.DeleteMetaSave();
        bool succeeded = GetProgressMetadataPaths().Count == 0;
        ShowResult(
            "Delete Progress Metadata",
            succeeded,
            "Progress metadata was deleted.");
    }

    [MenuItem(DeleteAllMenu, false, 40)]
    private static void DeleteAllLocalData()
    {
        List<string> gameSavePaths = GetGameSavePaths();
        List<string> metadataPaths = GetProgressMetadataPaths();
        int fileCount = gameSavePaths.Count + metadataPaths.Count;
        if (fileCount == 0)
        {
            EditorUtility.DisplayDialog(
                "Delete All Local Data",
                "There is no known local save data to delete.",
                "OK");
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog(
            "Delete All Local Data?",
            $"This permanently deletes {fileCount} known local save file(s), including:\n\n"
            + "- Game autosaves\n"
            + "- Global settings and the saved locale\n"
            + "- Achievement progress\n"
            + "- Site visit and organization chart records\n\n"
            + "External gallery images are not affected.\n\n"
            + Application.persistentDataPath,
            "Delete All Data",
            "Cancel");
        if (!confirmed)
            return;

        GameSaveService.DeleteAutosave();
        PlayerProgressMetaSaveService.DeleteMetaSave();
        bool succeeded = GetGameSavePaths().Count == 0
            && GetProgressMetadataPaths().Count == 0;
        ShowResult(
            "Delete All Local Data",
            succeeded,
            $"Deleted {fileCount} local save file(s).");
    }

    [MenuItem(ResetSettingsMenu, true)]
    [MenuItem(DeleteGameSavesMenu, true)]
    [MenuItem(DeleteProgressMetadataMenu, true)]
    [MenuItem(DeleteAllMenu, true)]
    private static bool ValidateDestructiveMenus()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static List<string> GetGameSavePaths()
    {
        var paths = new List<string>();
        string root = Application.persistentDataPath;
        AddIfFileExists(paths, Path.Combine(root, "autosave.json"));

        if (!Directory.Exists(root))
            return paths;

        try
        {
            string[] legacyPaths = Directory.GetFiles(
                root,
                "autosave_*.json",
                SearchOption.TopDirectoryOnly);
            for (int i = 0; i < legacyPaths.Length; i++)
                AddIfFileExists(paths, legacyPaths[i]);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Failed to enumerate game saves: {exception.Message}");
        }

        return paths;
    }

    private static List<string> GetProgressMetadataPaths()
    {
        var paths = new List<string>();
        AddIfFileExists(paths, PlayerProgressMetaSaveService.SavePath);
        AddIfFileExists(paths, PlayerProgressMetaSaveService.SavePath + ".tmp");
        AddIfFileExists(paths, PlayerProgressMetaSaveService.SavePath + ".bak");
        return paths;
    }

    private static void AddIfFileExists(List<string> paths, string path)
    {
        if (!File.Exists(path))
            return;

        string fullPath = Path.GetFullPath(path);
        for (int i = 0; i < paths.Count; i++)
        {
            if (string.Equals(paths[i], fullPath, StringComparison.OrdinalIgnoreCase))
                return;
        }

        paths.Add(fullPath);
    }

    private static void ShowResult(string title, bool succeeded, string successMessage)
    {
        if (succeeded)
        {
            Debug.Log($"[{nameof(LocalDataResetMenu)}] {successMessage}");
            EditorUtility.DisplayDialog(title, successMessage, "OK");
            return;
        }

        string message = "The operation did not complete. Check the Console for file access errors.";
        Debug.LogError($"[{nameof(LocalDataResetMenu)}] {message}");
        EditorUtility.DisplayDialog(title, message, "OK");
    }
}
