using System;
using UnityEngine;

public sealed class DefaultPrintedPhotoSeeder : MonoBehaviour
{
    [Header("Seed Rules")]
    [SerializeField] private bool seedOnStart = true;
    [SerializeField] private bool editorOnly = true;
    [SerializeField] private bool onlyWhenPrintedListEmpty = true;
    [SerializeField] private bool alsoAddToSavedPhotos = true;

    [Header("Photos")]
    [SerializeField] private DefaultPrintedPhotoEntry[] photos = new DefaultPrintedPhotoEntry[3];

    private void Start()
    {
        if (seedOnStart)
            SeedNow();
    }

    [ContextMenu("Seed Now")]
    public void SeedNow()
    {
        if (ShouldSkipForEditorOnly())
            return;

        if (onlyWhenPrintedListEmpty && PrintedPhotoRuntime.GetPrintedPhotos().Count > 0)
            return;

        if (photos == null)
            return;

        for (int i = 0; i < photos.Length; i++)
            SeedPhoto(photos[i], i);
    }

    private bool ShouldSkipForEditorOnly()
    {
#if UNITY_EDITOR
        _ = editorOnly;
        return false;
#else
        return editorOnly;
#endif
    }

    private void SeedPhoto(DefaultPrintedPhotoEntry entry, int index)
    {
        if (entry == null || !entry.Enabled || entry.Sprite == null)
            return;

        string sourceId = Normalize(entry.SourceId);
        if (string.IsNullOrEmpty(sourceId))
            sourceId = CreateFallbackSourceId(entry.Sprite, index);

        string requestedFileName = Normalize(entry.FileName);
        if (string.IsNullOrEmpty(requestedFileName))
            requestedFileName = CreateFallbackFileName(entry.Sprite, index);

        SavedPhotoRuntime.RegisterSource(sourceId, entry.Sprite);

        string printedFileName = requestedFileName;
        if (alsoAddToSavedPhotos)
        {
            if (SavedPhotoRuntime.TryGetSavedPhoto(sourceId, out string existingFileName, out _))
            {
                printedFileName = existingFileName;
            }
            else if (SavedPhotoRuntime.Save(sourceId, requestedFileName, out string finalFileName))
            {
                printedFileName = finalFileName;
            }
        }

        PrintedPhotoRuntime.AddPrinted(sourceId, printedFileName);
    }

    private static string CreateFallbackSourceId(Sprite sprite, int index)
    {
        string spriteName = sprite != null ? Normalize(sprite.name) : string.Empty;
        if (string.IsNullOrEmpty(spriteName))
            spriteName = $"photo-{index + 1:00}";

        return $"default-printed-photo:{index + 1:00}:{spriteName}";
    }

    private static string CreateFallbackFileName(Sprite sprite, int index)
    {
        string spriteName = sprite != null ? Normalize(sprite.name) : string.Empty;
        if (string.IsNullOrEmpty(spriteName))
            spriteName = $"photo-{index + 1:00}";

        return $"{spriteName}.jpg";
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    [Serializable]
    private sealed class DefaultPrintedPhotoEntry
    {
        [SerializeField] private bool enabled = true;
        [SerializeField] private Sprite sprite;
        [SerializeField] private string sourceId;
        [SerializeField] private string fileName;

        public bool Enabled => enabled;
        public Sprite Sprite => sprite;
        public string SourceId => sourceId;
        public string FileName => fileName;
    }
}
