using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class SavedPhotoRuntime
{
    private const string DownloadedFilePrefix = "Downloaded";

#if UNITY_EDITOR
    public readonly struct SourceDiagnosticSnapshotEntry
    {
        public SourceDiagnosticSnapshotEntry(string sourceId, Sprite sprite)
        {
            SourceId = sourceId ?? string.Empty;
            Sprite = sprite;
        }

        public string SourceId { get; }
        public Sprite Sprite { get; }
    }
#endif

    private sealed class PhotoSource
    {
        public string SourceId;
        public Sprite Sprite;
    }

    private sealed class SavedPhoto
    {
        public string SourceId;
        public string FileName;
    }

    private static readonly List<SavedPhoto> savedPhotos = new List<SavedPhoto>();
    private static readonly Dictionary<string, PhotoSource> sourcesByKey =
        new Dictionary<string, PhotoSource>(StringComparer.OrdinalIgnoreCase);

    public static event Action Changed;
    public static event Action SourcesChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        savedPhotos.Clear();
        sourcesByKey.Clear();
        Changed = null;
        SourcesChanged = null;
    }

    public static bool RegisterSource(string sourceId, Sprite sprite)
    {
        string normalized = NormalizeSourceId(sourceId);
        if (string.IsNullOrEmpty(normalized) || sprite == null)
            return false;

        string key = NormalizeKey(normalized);
        if (!sourcesByKey.TryGetValue(key, out PhotoSource source))
        {
            sourcesByKey[key] = new PhotoSource
            {
                SourceId = normalized,
                Sprite = sprite
            };
            SourcesChanged?.Invoke();
            RaiseChangedIfSaved(normalized);
            return true;
        }

        bool changed = !string.Equals(source.SourceId, normalized, StringComparison.Ordinal)
            || source.Sprite != sprite;
        source.SourceId = normalized;
        source.Sprite = sprite;

        if (changed)
        {
            SourcesChanged?.Invoke();
            RaiseChangedIfSaved(normalized);
        }

        return changed;
    }

    public static void RegisterSourcesInHierarchy(GameObject root)
    {
        if (root == null)
            return;

        SaveableBrowserImage[] targets = root.GetComponentsInChildren<SaveableBrowserImage>(true);
        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] != null)
                targets[i].RegisterCurrentSource();
        }
    }

    public static void RegisterSourcesFromPosts(IEnumerable<PostDataSO> posts)
    {
        RegisterSourcesFromPosts(posts, string.Empty);
    }

    public static void RegisterSourcesFromPosts(IEnumerable<PostDataSO> posts, string siteAddress)
    {
        if (posts == null)
            return;

        foreach (PostDataSO post in posts)
        {
            if (post == null)
                continue;

            RegisterSource(post.ResolveImageSourceId(siteAddress), post.ImageSprite);

            string[] comments = post.Comments;
            int commentCount = comments != null ? comments.Length : 0;
            for (int i = 0; i < commentCount; i++)
            {
                if (post.TryGetCommentImageSprite(i, out Sprite sprite)
                    && post.TryGetCommentImageSourceId(i, siteAddress, out string sourceId))
                {
                    RegisterSource(sourceId, sprite);
                }
            }
        }
    }

    public static bool Save(string sourceId, string requestedFileName, out string finalFileName)
    {
        finalFileName = string.Empty;

        string normalizedSourceId = NormalizeSourceId(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId)
            || ContainsSource(normalizedSourceId)
            || !sourcesByKey.ContainsKey(NormalizeKey(normalizedSourceId)))
        {
            return false;
        }

        string baseFileName = NormalizeRequestedFileName(requestedFileName);
        if (string.IsNullOrEmpty(baseFileName))
            return false;

        finalFileName = CreateUniqueFileName(baseFileName, null);
        savedPhotos.Add(new SavedPhoto
        {
            SourceId = normalizedSourceId,
            FileName = finalFileName
        });

        Changed?.Invoke();
        return true;
    }

    public static bool SaveAsDownload(string sourceId, out string finalFileName)
    {
        int sequence = 1;
        string candidate;
        do
        {
            candidate = $"{DownloadedFilePrefix}{sequence}.jpg";
            sequence++;
        }
        while (Contains(candidate));

        return Save(sourceId, candidate, out finalFileName);
    }

    public static bool Rename(string sourceId, string requestedFileName, out string finalFileName)
    {
        finalFileName = string.Empty;

        SavedPhoto saved = FindSavedPhoto(sourceId);
        if (saved == null)
            return false;

        string baseFileName = NormalizeRequestedFileName(requestedFileName);
        if (string.IsNullOrEmpty(baseFileName))
            return false;

        finalFileName = CreateUniqueFileName(baseFileName, saved.SourceId);
        if (string.Equals(saved.FileName, finalFileName, StringComparison.Ordinal))
            return true;

        saved.FileName = finalFileName;
        PrintedPhotoRuntime.UpdateFileName(saved.SourceId, finalFileName);
        Changed?.Invoke();
        return true;
    }

    public static bool Remove(string sourceId)
    {
        string normalizedSourceId = NormalizeSourceId(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId))
            return false;

        for (int i = 0; i < savedPhotos.Count; i++)
        {
            if (!string.Equals(savedPhotos[i].SourceId, normalizedSourceId, StringComparison.OrdinalIgnoreCase))
                continue;

            savedPhotos.RemoveAt(i);
            Changed?.Invoke();
            return true;
        }

        return false;
    }

    public static bool ContainsSource(string sourceId)
    {
        return FindSavedPhoto(sourceId) != null;
    }

    public static bool Contains(string fileName)
    {
        string normalized = NormalizeFileName(fileName);
        if (string.IsNullOrEmpty(normalized))
            return false;

        for (int i = 0; i < savedPhotos.Count; i++)
        {
            if (string.Equals(savedPhotos[i].FileName, normalized, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static bool TryGetSource(string sourceId, out Sprite sprite)
    {
        sprite = null;
        string normalized = NormalizeSourceId(sourceId);
        if (string.IsNullOrEmpty(normalized))
            return false;

        if (!sourcesByKey.TryGetValue(NormalizeKey(normalized), out PhotoSource source)
            || source == null
            || source.Sprite == null)
        {
            return false;
        }

        sprite = source.Sprite;
        return true;
    }

    public static bool TryGetSavedPhoto(string sourceId, out string fileName, out Sprite sprite)
    {
        fileName = string.Empty;
        sprite = null;

        SavedPhoto saved = FindSavedPhoto(sourceId);
        if (saved == null || !TryGetSource(saved.SourceId, out sprite))
            return false;

        fileName = saved.FileName;
        return true;
    }

    public static List<OSFileNodeSO> CreateSavedPhotoNodes()
    {
        var nodes = new List<OSFileNodeSO>();
        for (int i = 0; i < savedPhotos.Count; i++)
        {
            SavedPhoto saved = savedPhotos[i];
            if (saved == null || !TryGetSource(saved.SourceId, out Sprite sprite))
                continue;

            OSPhotoFileSO file = ScriptableObject.CreateInstance<OSPhotoFileSO>();
            file.hideFlags = HideFlags.HideAndDontSave;
            file.name = saved.FileName;
            file.ConfigureRuntimeSavedPhoto(saved.SourceId, saved.FileName, sprite);
            nodes.Add(file);
        }

        return nodes;
    }

    public static SavedPhotoRuntimeSnapshot ExportSnapshot()
    {
        var snapshot = new SavedPhotoRuntimeSnapshot
        {
            fileNames = new List<string>(),
            entries = new List<SavedPhotoRuntimeEntrySnapshot>()
        };

        for (int i = 0; i < savedPhotos.Count; i++)
        {
            SavedPhoto saved = savedPhotos[i];
            if (saved == null)
                continue;

            snapshot.fileNames.Add(saved.FileName);
            snapshot.entries.Add(new SavedPhotoRuntimeEntrySnapshot
            {
                sourceId = saved.SourceId,
                fileName = saved.FileName
            });
        }

        return snapshot;
    }

    public static void ImportSnapshot(SavedPhotoRuntimeSnapshot snapshot)
    {
        savedPhotos.Clear();

        if (snapshot != null && snapshot.entries != null && snapshot.entries.Count > 0)
        {
            for (int i = 0; i < snapshot.entries.Count; i++)
            {
                SavedPhotoRuntimeEntrySnapshot entry = snapshot.entries[i];
                if (entry != null)
                    AddImportedEntry(entry.sourceId, entry.fileName);
            }
        }
        else if (snapshot != null && snapshot.fileNames != null)
        {
            for (int i = 0; i < snapshot.fileNames.Count; i++)
            {
                string legacyName = NormalizeFileName(snapshot.fileNames[i]);
                AddImportedEntry(legacyName, legacyName);
            }
        }

        Changed?.Invoke();
    }

#if UNITY_EDITOR
    public static List<SourceDiagnosticSnapshotEntry> ExportSourceDiagnosticSnapshot()
    {
        var snapshot = new List<SourceDiagnosticSnapshotEntry>();
        foreach (KeyValuePair<string, PhotoSource> pair in sourcesByKey)
        {
            PhotoSource source = pair.Value;
            if (source != null && !string.IsNullOrEmpty(source.SourceId) && source.Sprite != null)
                snapshot.Add(new SourceDiagnosticSnapshotEntry(source.SourceId, source.Sprite));
        }

        return snapshot;
    }

    public static void ImportSourceDiagnosticSnapshot(IEnumerable<SourceDiagnosticSnapshotEntry> snapshot)
    {
        sourcesByKey.Clear();

        if (snapshot != null)
        {
            foreach (SourceDiagnosticSnapshotEntry entry in snapshot)
            {
                string sourceId = NormalizeSourceId(entry.SourceId);
                if (string.IsNullOrEmpty(sourceId) || entry.Sprite == null)
                    continue;

                sourcesByKey[NormalizeKey(sourceId)] = new PhotoSource
                {
                    SourceId = sourceId,
                    Sprite = entry.Sprite
                };
            }
        }

        SourcesChanged?.Invoke();
        Changed?.Invoke();
    }
#endif

    private static void AddImportedEntry(string sourceId, string fileName)
    {
        string normalizedSourceId = NormalizeSourceId(sourceId);
        string normalizedFileName = NormalizeFileName(fileName);
        if (string.IsNullOrEmpty(normalizedSourceId)
            || string.IsNullOrEmpty(normalizedFileName)
            || ContainsSource(normalizedSourceId))
        {
            return;
        }

        savedPhotos.Add(new SavedPhoto
        {
            SourceId = normalizedSourceId,
            FileName = CreateUniqueFileName(normalizedFileName, null)
        });
    }

    private static SavedPhoto FindSavedPhoto(string sourceId)
    {
        string normalized = NormalizeSourceId(sourceId);
        if (string.IsNullOrEmpty(normalized))
            return null;

        for (int i = 0; i < savedPhotos.Count; i++)
        {
            SavedPhoto saved = savedPhotos[i];
            if (saved != null && string.Equals(saved.SourceId, normalized, StringComparison.OrdinalIgnoreCase))
                return saved;
        }

        return null;
    }

    private static string CreateUniqueFileName(string requestedFileName, string ignoredSourceId)
    {
        string normalized = NormalizeRequestedFileName(requestedFileName);
        if (string.IsNullOrEmpty(normalized))
            return string.Empty;

        string nameWithoutExtension = Path.GetFileNameWithoutExtension(normalized);
        string extension = Path.GetExtension(normalized);
        if (string.IsNullOrEmpty(nameWithoutExtension))
            nameWithoutExtension = "photo";

        string candidate = nameWithoutExtension + extension;
        int suffix = 1;
        while (IsFileNameTaken(candidate, ignoredSourceId))
        {
            candidate = $"{nameWithoutExtension} ({suffix}){extension}";
            suffix++;
        }

        return candidate;
    }

    private static bool IsFileNameTaken(string fileName, string ignoredSourceId)
    {
        string normalizedFileName = NormalizeFileName(fileName);
        string ignored = NormalizeSourceId(ignoredSourceId);

        for (int i = 0; i < savedPhotos.Count; i++)
        {
            SavedPhoto saved = savedPhotos[i];
            if (saved == null)
                continue;

            if (!string.IsNullOrEmpty(ignored)
                && string.Equals(saved.SourceId, ignored, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(saved.FileName, normalizedFileName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static void RaiseChangedIfSaved(string sourceId)
    {
        if (ContainsSource(sourceId))
            Changed?.Invoke();
    }

    private static string NormalizeRequestedFileName(string fileName)
    {
        string normalized = NormalizeFileName(fileName);
        if (string.IsNullOrEmpty(normalized))
            return string.Empty;

        normalized = normalized.Replace('\\', '_').Replace('/', '_');
        if (string.IsNullOrEmpty(Path.GetExtension(normalized)))
            normalized += ".jpg";

        return normalized;
    }

    private static string NormalizeSourceId(string sourceId)
    {
        return string.IsNullOrWhiteSpace(sourceId) ? string.Empty : sourceId.Trim();
    }

    private static string NormalizeFileName(string fileName)
    {
        return string.IsNullOrWhiteSpace(fileName) ? string.Empty : fileName.Trim();
    }

    private static string NormalizeKey(string value)
    {
        return NormalizeSourceId(value).ToLowerInvariant();
    }
}
