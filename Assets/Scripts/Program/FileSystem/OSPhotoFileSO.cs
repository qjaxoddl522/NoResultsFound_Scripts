using System;
using UnityEngine;

[CreateAssetMenu(menuName = "OS/File System/Photo File")]
public class OSPhotoFileSO : OSFileNodeSO
{
    [SerializeField] private Sprite photo;

    [Header("Printing")]
    [Tooltip("Allow this authored photo file (for example, a USB photo) to be printed without first saving it to the local gallery.")]
    [SerializeField] private bool allowPrinting = true;
    [Tooltip("Stable ID used by printed-photo and evidence-board logic. Leave empty to use an automatic ID based on this asset name.")]
    [SerializeField] private string printSourceId;
    [Tooltip("Optional display name for the physical print. Leave empty to use this file's display name.")]
    [SerializeField] private string printFileName;

    [NonSerialized] private bool hasRuntimePhoto;
    [NonSerialized] private Sprite runtimePhoto;
    [NonSerialized] private string runtimeSavedPhotoSourceId;
    [NonSerialized] private string runtimeSavedPhotoFileName;

    public override OSFileNodeKind Kind => OSFileNodeKind.Photo;
    public Sprite Photo => hasRuntimePhoto ? runtimePhoto : photo;
    public bool IsRuntimeSavedPhoto => !string.IsNullOrWhiteSpace(runtimeSavedPhotoFileName);
    public string RuntimeSavedPhotoSourceId => runtimeSavedPhotoSourceId ?? string.Empty;
    public string RuntimeSavedPhotoFileName => runtimeSavedPhotoFileName ?? string.Empty;
    public bool CanPrint => Photo != null && (IsRuntimeSavedPhoto || allowPrinting);
    public string PrintSourceId => IsRuntimeSavedPhoto
        ? Normalize(runtimeSavedPhotoSourceId)
        : ResolveAuthoredPrintSourceId();
    public string PrintFileName => IsRuntimeSavedPhoto
        ? Normalize(runtimeSavedPhotoFileName)
        : ResolveAuthoredPrintFileName();

    public void ConfigureRuntimeSavedPhoto(string fileName, Sprite sprite)
    {
        ConfigureRuntimeSavedPhoto(fileName, fileName, sprite);
    }

    public void ConfigureRuntimePhoto(string fileName, Sprite sprite)
    {
        runtimeSavedPhotoFileName = string.Empty;
        runtimeSavedPhotoSourceId = string.Empty;
        hasRuntimePhoto = true;
        runtimePhoto = sprite;
        ConfigureRuntimeDisplayName(fileName ?? string.Empty);
        ConfigureRuntimeSaveId($"runtime-photo:{Normalize(fileName)}");
        ConfigureRuntimeIcon(OSFileIconCatalog.ResolveDefaultPhotoIcon());
    }

    public void ConfigureRuntimeSavedPhoto(string sourceId, string fileName, Sprite sprite)
    {
        runtimeSavedPhotoFileName = fileName ?? string.Empty;
        runtimeSavedPhotoSourceId = sourceId ?? string.Empty;
        hasRuntimePhoto = true;
        runtimePhoto = sprite;
        ConfigureRuntimeDisplayName(runtimeSavedPhotoFileName);
        ConfigureRuntimeSaveId($"saved-photo:{Normalize(runtimeSavedPhotoSourceId)}");
        ConfigureRuntimeIcon(OSFileIconCatalog.ResolveDefaultPhotoIcon());
    }

    /// <summary>
    /// Registers the current sprite with the runtime photo registry so it can
    /// be printed and later resolved by evidence-board slots.
    /// </summary>
    public bool RegisterPrintSource()
    {
        if (!CanPrint || string.IsNullOrEmpty(PrintSourceId) || Photo == null)
            return false;

        SavedPhotoRuntime.RegisterSource(PrintSourceId, Photo);
        return SavedPhotoRuntime.TryGetSource(PrintSourceId, out Sprite registered) && registered != null;
    }

    private string ResolveAuthoredPrintSourceId()
    {
        string configured = Normalize(printSourceId);
        return !string.IsNullOrEmpty(configured)
            ? configured
            : $"os-photo:{name}";
    }

    private string ResolveAuthoredPrintFileName()
    {
        string configured = Normalize(printFileName);
        return !string.IsNullOrEmpty(configured) ? configured : DisplayName;
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
