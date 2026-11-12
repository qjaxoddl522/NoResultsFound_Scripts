using System;
using System.Collections.Generic;
using UnityEngine;

public readonly struct PrintedPhotoViewData
{
    public PrintedPhotoViewData(string sourceId, string fileName, int order, Sprite sprite)
    {
        SourceId = sourceId ?? string.Empty;
        FileName = fileName ?? string.Empty;
        Order = order;
        Sprite = sprite;
    }

    public string SourceId { get; }
    public string FileName { get; }
    public int Order { get; }
    public Sprite Sprite { get; }
}

public static class PrintedPhotoRuntime
{
    private sealed class PrintedPhoto
    {
        public string SourceId;
        public string FileName;
        public int Order;
    }

    private static readonly List<PrintedPhoto> printedPhotos = new List<PrintedPhoto>();
    private static int nextOrder = 1;

    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        printedPhotos.Clear();
        nextOrder = 1;
        Changed = null;
    }

    public static bool AddPrinted(string sourceId, string fileName)
    {
        string normalizedSourceId = NormalizeId(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId) || ContainsSource(normalizedSourceId))
            return false;

        string normalizedFileName = NormalizeName(fileName);
        if (string.IsNullOrEmpty(normalizedFileName)
            && SavedPhotoRuntime.TryGetSavedPhoto(normalizedSourceId, out string savedName, out _))
        {
            normalizedFileName = savedName;
        }

        if (string.IsNullOrEmpty(normalizedFileName))
            normalizedFileName = "photo.jpg";

        printedPhotos.Add(new PrintedPhoto
        {
            SourceId = normalizedSourceId,
            FileName = normalizedFileName,
            Order = nextOrder++
        });

        Changed?.Invoke();
        return true;
    }

    public static bool ContainsSource(string sourceId)
    {
        string normalizedSourceId = NormalizeId(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId))
            return false;

        for (int i = 0; i < printedPhotos.Count; i++)
        {
            PrintedPhoto printed = printedPhotos[i];
            if (printed != null && string.Equals(printed.SourceId, normalizedSourceId, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static bool RemovePrinted(string sourceId)
    {
        string normalizedSourceId = NormalizeId(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId))
            return false;

        for (int i = 0; i < printedPhotos.Count; i++)
        {
            PrintedPhoto printed = printedPhotos[i];
            if (printed == null
                || !string.Equals(printed.SourceId, normalizedSourceId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            printedPhotos.RemoveAt(i);
            Changed?.Invoke();
            return true;
        }

        return false;
    }

    public static bool UpdateFileName(string sourceId, string fileName)
    {
        string normalizedSourceId = NormalizeId(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId))
            return false;

        string normalizedFileName = NormalizeName(fileName);
        if (string.IsNullOrEmpty(normalizedFileName))
            return false;

        for (int i = 0; i < printedPhotos.Count; i++)
        {
            PrintedPhoto printed = printedPhotos[i];
            if (printed == null
                || !string.Equals(printed.SourceId, normalizedSourceId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(printed.FileName, normalizedFileName, StringComparison.Ordinal))
                return true;

            printed.FileName = normalizedFileName;
            Changed?.Invoke();
            return true;
        }

        return false;
    }

    public static bool TryGetPrintedPhoto(string sourceId, out PrintedPhotoViewData photo)
    {
        photo = default;
        string normalizedSourceId = NormalizeId(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId))
            return false;

        for (int i = 0; i < printedPhotos.Count; i++)
        {
            PrintedPhoto printed = printedPhotos[i];
            if (printed == null || !string.Equals(printed.SourceId, normalizedSourceId, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!SavedPhotoRuntime.TryGetSource(printed.SourceId, out Sprite sprite))
                return false;

            photo = new PrintedPhotoViewData(
                printed.SourceId,
                ResolveDisplayFileName(printed),
                printed.Order,
                sprite);
            return true;
        }

        return false;
    }

    public static List<PrintedPhotoViewData> GetPrintedPhotos()
    {
        var photos = new List<PrintedPhotoViewData>();
        for (int i = 0; i < printedPhotos.Count; i++)
        {
            PrintedPhoto printed = printedPhotos[i];
            if (printed == null || !SavedPhotoRuntime.TryGetSource(printed.SourceId, out Sprite sprite))
                continue;

            photos.Add(new PrintedPhotoViewData(
                printed.SourceId,
                ResolveDisplayFileName(printed),
                printed.Order,
                sprite));
        }

        photos.Sort((left, right) => left.Order.CompareTo(right.Order));
        return photos;
    }

    public static PrintedPhotoRuntimeSnapshot ExportSnapshot()
    {
        var snapshot = new PrintedPhotoRuntimeSnapshot
        {
            entries = new List<PrintedPhotoRuntimeEntrySnapshot>()
        };

        for (int i = 0; i < printedPhotos.Count; i++)
        {
            PrintedPhoto printed = printedPhotos[i];
            if (printed == null)
                continue;

            snapshot.entries.Add(new PrintedPhotoRuntimeEntrySnapshot
            {
                sourceId = printed.SourceId,
                fileName = ResolveDisplayFileName(printed),
                order = printed.Order
            });
        }

        return snapshot;
    }

    public static void ImportSnapshot(PrintedPhotoRuntimeSnapshot snapshot)
    {
        printedPhotos.Clear();
        nextOrder = 1;

        if (snapshot != null && snapshot.entries != null)
        {
            for (int i = 0; i < snapshot.entries.Count; i++)
            {
                PrintedPhotoRuntimeEntrySnapshot entry = snapshot.entries[i];
                if (entry == null)
                    continue;

                string sourceId = NormalizeId(entry.sourceId);
                if (string.IsNullOrEmpty(sourceId) || ContainsSource(sourceId))
                    continue;

                int order = Mathf.Max(1, entry.order);
                printedPhotos.Add(new PrintedPhoto
                {
                    SourceId = sourceId,
                    FileName = NormalizeName(entry.fileName),
                    Order = order
                });
                nextOrder = Mathf.Max(nextOrder, order + 1);
            }
        }

        Changed?.Invoke();
    }

    private static string NormalizeId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static string NormalizeName(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static string ResolveDisplayFileName(PrintedPhoto printed)
    {
        if (printed == null)
            return string.Empty;

        if (SavedPhotoRuntime.TryGetSavedPhoto(printed.SourceId, out string savedName, out _)
            && !string.IsNullOrWhiteSpace(savedName))
        {
            return savedName;
        }

        return NormalizeName(printed.FileName);
    }
}
