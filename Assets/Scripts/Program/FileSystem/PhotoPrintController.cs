using System;
using System.Collections.Generic;
using UnityEngine;

public static class PhotoPrintController
{
    private const string PrintedMessage = "\uC0AC\uC9C4\uC744 \uCD9C\uB825\uD588\uC2B5\uB2C8\uB2E4.";

    private static readonly HashSet<string> pendingSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        pendingSources.Clear();
        Changed = null;
    }

    public static bool IsPrintPending(string sourceId)
    {
        string normalized = Normalize(sourceId);
        return !string.IsNullOrEmpty(normalized) && pendingSources.Contains(normalized);
    }

    public static bool IsPrintedOrPending(string sourceId)
    {
        string normalized = Normalize(sourceId);
        return !string.IsNullOrEmpty(normalized)
            && (PrintedPhotoRuntime.ContainsSource(normalized) || pendingSources.Contains(normalized));
    }

    /// <summary>
    /// Prints any registered photo source. The source may be a locally saved
    /// photo or an authored file such as a photo stored on a USB drive.
    /// </summary>
    public static bool TryPrintPhoto(string sourceId, string fileName, UnityEngine.Object context = null)
    {
        string normalizedSourceId = Normalize(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId)
            || PrintedPhotoRuntime.ContainsSource(normalizedSourceId)
            || pendingSources.Contains(normalizedSourceId))
        {
            Changed?.Invoke();
            return false;
        }

        if (!SavedPhotoRuntime.TryGetSource(normalizedSourceId, out Sprite sprite) || sprite == null)
        {
            Debug.LogWarning($"Cannot print photo '{normalizedSourceId}' because its sprite source is missing.", context);
            return false;
        }

        string resolvedFileName = ResolveFileName(normalizedSourceId, fileName);
        pendingSources.Add(normalizedSourceId);
        Changed?.Invoke();

        PrinterController printer = PrinterController.Resolve();
        if (printer != null && printer.PrintPhoto(normalizedSourceId, resolvedFileName, CompletePrint))
            return true;

        Debug.LogWarning("No active PrinterController was found. Completing photo print immediately.", context);
        CompletePrint(normalizedSourceId, resolvedFileName);
        return true;
    }

    // Kept for existing callers and serialized UnityEvent compatibility.
    public static bool TryPrintSavedPhoto(string sourceId, string fileName, UnityEngine.Object context = null)
    {
        return TryPrintPhoto(sourceId, fileName, context);
    }

#if UNITY_EDITOR
    public static bool TryPrintSavedPhotoImmediateForDiagnostics(
        string sourceId,
        string fileName,
        UnityEngine.Object context = null)
    {
        string normalizedSourceId = Normalize(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId)
            || PrintedPhotoRuntime.ContainsSource(normalizedSourceId)
            || pendingSources.Contains(normalizedSourceId))
        {
            Changed?.Invoke();
            return false;
        }

        if (!SavedPhotoRuntime.TryGetSource(normalizedSourceId, out Sprite sprite) || sprite == null)
        {
            Debug.LogWarning($"Cannot print photo '{normalizedSourceId}' because its sprite source is missing.", context);
            return false;
        }

        CompletePrint(normalizedSourceId, ResolveFileName(normalizedSourceId, fileName));
        return true;
    }
#endif

    private static void CompletePrint(string sourceId, string fileName)
    {
        string normalizedSourceId = Normalize(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId))
            return;

        pendingSources.Remove(normalizedSourceId);
        bool added = PrintedPhotoRuntime.AddPrinted(normalizedSourceId, fileName);
        Changed?.Invoke();

        if (added && AlertManager.Instance != null)
        {
            Sprite icon = SavedPhotoRuntime.TryGetSource(normalizedSourceId, out Sprite sprite) ? sprite : null;
            AlertManager.Instance.ShowAlert(icon, PrintedMessage);
        }
    }

    private static string ResolveFileName(string sourceId, string fileName)
    {
        string normalizedFileName = Normalize(fileName);
        if (!string.IsNullOrEmpty(normalizedFileName))
            return normalizedFileName;

        return SavedPhotoRuntime.TryGetSavedPhoto(sourceId, out string savedName, out _)
            ? savedName
            : "photo.jpg";
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
