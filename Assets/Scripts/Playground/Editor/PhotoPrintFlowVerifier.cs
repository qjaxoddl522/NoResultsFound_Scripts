using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class PhotoPrintFlowVerifier
{
    private const string SourceId = "diagnostic:photo-print-flow";
    private const string SlotId = "diagnostic-board-slot";
    private const string SecondSlotId = "diagnostic-board-slot-2";
    private const string ResultFileName = "PhotoPrintVerifier.result.log";
    private const string PassedMessage = "Photo print flow verification passed.";

    [MenuItem("Darkweb/Diagnostics/Verify Photo Print Flow")]
    public static void RunMenuCheck()
    {
        RunPhotoPrintFlowCheckAndWriteResult();
    }

    public static void RunPhotoPrintFlowCheckAndWriteResult()
    {
        try
        {
            RunPhotoPrintFlowCheck();
            WriteResult($"PASS {DateTime.UtcNow:o}{Environment.NewLine}{PassedMessage}{Environment.NewLine}");
        }
        catch (Exception ex)
        {
            WriteResult($"FAIL {DateTime.UtcNow:o}{Environment.NewLine}{ex}{Environment.NewLine}");
            Debug.LogError($"Photo print flow verification failed. Result: {GetResultPath()}\n{ex}");
            throw;
        }
    }

    public static void RunPhotoPrintFlowCheck()
    {
        SavedPhotoRuntimeSnapshot originalSavedPhotos = SavedPhotoRuntime.ExportSnapshot();
        List<SavedPhotoRuntime.SourceDiagnosticSnapshotEntry> originalSources =
            SavedPhotoRuntime.ExportSourceDiagnosticSnapshot();
        PrintedPhotoRuntimeSnapshot originalPrintedPhotos = PrintedPhotoRuntime.ExportSnapshot();
        EvidenceBoardRuntimeSnapshot originalBoard = EvidenceBoardRuntime.ExportSnapshot();
        Sprite sprite = CreateDiagnosticSprite();
        Texture2D texture = sprite != null ? sprite.texture : null;
        bool passed = false;

        try
        {
            ResetRuntimeState();

            Require(SavedPhotoRuntime.RegisterSource(SourceId, sprite), "source should register");
            Require(SavedPhotoRuntime.Save(SourceId, "diagnostic-photo", out string finalFileName), "photo should save");
            Require(string.Equals(finalFileName, "diagnostic-photo.jpg", StringComparison.Ordinal), "extension should be appended");
            string currentFileName = finalFileName;
            Require(!SavedPhotoRuntime.Save(SourceId, "duplicate", out _), "same source should not save twice");

            Require(PhotoPrintController.TryPrintSavedPhotoImmediateForDiagnostics(SourceId, finalFileName), "saved photo should print");
            Require(PrintedPhotoRuntime.ContainsSource(SourceId), "printed photo should be tracked");
            Require(!PhotoPrintController.TryPrintSavedPhotoImmediateForDiagnostics(SourceId, finalFileName), "same source should not print twice");

            List<PrintedPhotoViewData> printedPhotos = PrintedPhotoRuntime.GetPrintedPhotos();
            Require(printedPhotos.Count == 1, "printed photo list should have one entry");
            Require(printedPhotos[0].Sprite == sprite, "printed photo should resolve source sprite");
            Require(string.Equals(printedPhotos[0].FileName, currentFileName, StringComparison.Ordinal), "printed photo filename should match saved photo");

            Require(SavedPhotoRuntime.Rename(SourceId, "renamed-diagnostic-photo", out string renamedFileName), "saved photo should rename");
            currentFileName = renamedFileName;
            printedPhotos = PrintedPhotoRuntime.GetPrintedPhotos();
            Require(printedPhotos.Count == 1, "printed photo list should keep one entry after rename");
            Require(string.Equals(printedPhotos[0].FileName, currentFileName, StringComparison.Ordinal), "printed photo filename should sync after saved photo rename");

            Require(EvidenceBoardRuntime.SetPhoto(SlotId, SourceId), "printed photo should attach to board");
            Require(EvidenceBoardRuntime.TryGetPhoto(SlotId, out string attachedSourceId, out Sprite attachedSprite), "board should resolve photo");
            Require(string.Equals(attachedSourceId, SourceId, StringComparison.OrdinalIgnoreCase), "board should preserve source id");
            Require(attachedSprite == sprite, "board should resolve source sprite");
            Require(EvidenceBoardRuntime.IsSourceAttached(SourceId), "board should report source as attached");

            Require(EvidenceBoardRuntime.SetPhoto(SecondSlotId, SourceId), "attached photo should move to second slot");
            Require(!EvidenceBoardRuntime.TryGetPhoto(SlotId, out _, out _), "moved photo should clear previous slot");
            Require(EvidenceBoardRuntime.TryGetPhoto(SecondSlotId, out string movedSourceId, out Sprite movedSprite), "second slot should resolve moved photo");
            Require(string.Equals(movedSourceId, SourceId, StringComparison.OrdinalIgnoreCase), "moved source id should match");
            Require(movedSprite == sprite, "moved board photo should resolve sprite");

            Require(EvidenceBoardRuntime.ClearPhotoBySource(SourceId), "source clear should remove board attachment");
            Require(!EvidenceBoardRuntime.IsSourceAttached(SourceId), "source should no longer be attached");
            Require(!EvidenceBoardRuntime.TryGetPhoto(SecondSlotId, out _, out _), "source clear should clear second slot");

            Require(EvidenceBoardRuntime.SetPhoto(SlotId, SourceId), "photo should reattach after source clear");
            Require(EvidenceBoardRuntime.ClearPhoto(SlotId), "slot clear should detach board photo");
            Require(PrintedPhotoRuntime.ContainsSource(SourceId), "slot clear should keep printed photo");
            Require(!EvidenceBoardRuntime.IsSourceAttached(SourceId), "slot clear should leave source detached");
            Require(EvidenceBoardRuntime.SetPhoto(SlotId, SourceId), "photo should reattach after slot clear");
            EvidenceBoardRuntime.ClearPhotoBySource(SourceId);
            Require(PrintedPhotoRuntime.RemovePrinted(SourceId), "printed photo should be removable");
            Require(!PrintedPhotoRuntime.ContainsSource(SourceId), "removed printed photo should not be tracked");
            Require(!EvidenceBoardRuntime.IsSourceAttached(SourceId), "discarded photo should not remain attached");
            Require(PhotoPrintController.TryPrintSavedPhotoImmediateForDiagnostics(SourceId, currentFileName), "removed print should be printable again");
            Require(EvidenceBoardRuntime.SetPhoto(SlotId, SourceId), "reprinted photo should attach before snapshot");

            SavedPhotoRuntimeSnapshot savedSnapshot = SavedPhotoRuntime.ExportSnapshot();
            PrintedPhotoRuntimeSnapshot printedSnapshot = PrintedPhotoRuntime.ExportSnapshot();
            EvidenceBoardRuntimeSnapshot boardSnapshot = EvidenceBoardRuntime.ExportSnapshot();

            ResetRuntimeState();
            SavedPhotoRuntime.RegisterSource(SourceId, sprite);
            SavedPhotoRuntime.ImportSnapshot(savedSnapshot);
            PrintedPhotoRuntime.ImportSnapshot(printedSnapshot);
            EvidenceBoardRuntime.ImportSnapshot(boardSnapshot);

            Require(SavedPhotoRuntime.TryGetSavedPhoto(SourceId, out string restoredFileName, out Sprite restoredSavedSprite), "saved photo should restore");
            Require(string.Equals(restoredFileName, currentFileName, StringComparison.Ordinal), "restored filename should match");
            Require(restoredSavedSprite == sprite, "restored saved photo should resolve sprite");
            Require(PrintedPhotoRuntime.ContainsSource(SourceId), "printed photo should restore");
            Require(PrintedPhotoRuntime.TryGetPrintedPhoto(SourceId, out PrintedPhotoViewData restoredPrintedPhoto), "restored printed photo should resolve");
            Require(string.Equals(restoredPrintedPhoto.FileName, currentFileName, StringComparison.Ordinal), "restored printed photo filename should match renamed saved photo");
            Require(EvidenceBoardRuntime.TryGetPhoto(SlotId, out _, out Sprite restoredBoardSprite), "board photo should restore");
            Require(restoredBoardSprite == sprite, "restored board photo should resolve sprite");

            passed = true;
            Debug.Log(PassedMessage);
        }
        finally
        {
            RestoreRuntimeState(originalSavedPhotos, originalSources, originalPrintedPhotos, originalBoard);
            if (sprite != null)
                UnityEngine.Object.DestroyImmediate(sprite);
            if (texture != null)
                UnityEngine.Object.DestroyImmediate(texture);

            if (!passed)
                Debug.LogError("Photo print flow verification failed.");
        }
    }

    private static void ResetRuntimeState()
    {
        SavedPhotoRuntime.ImportSourceDiagnosticSnapshot(null);
        SavedPhotoRuntime.ImportSnapshot(new SavedPhotoRuntimeSnapshot
        {
            fileNames = new List<string>(),
            entries = new List<SavedPhotoRuntimeEntrySnapshot>()
        });
        PrintedPhotoRuntime.ImportSnapshot(new PrintedPhotoRuntimeSnapshot
        {
            entries = new List<PrintedPhotoRuntimeEntrySnapshot>()
        });
        EvidenceBoardRuntime.ImportSnapshot(new EvidenceBoardRuntimeSnapshot
        {
            slots = new List<EvidenceBoardSlotSnapshot>()
        });
    }

    private static void RestoreRuntimeState(
        SavedPhotoRuntimeSnapshot savedPhotos,
        IEnumerable<SavedPhotoRuntime.SourceDiagnosticSnapshotEntry> sources,
        PrintedPhotoRuntimeSnapshot printedPhotos,
        EvidenceBoardRuntimeSnapshot board)
    {
        SavedPhotoRuntime.ImportSourceDiagnosticSnapshot(sources);
        SavedPhotoRuntime.ImportSnapshot(savedPhotos);
        PrintedPhotoRuntime.ImportSnapshot(printedPhotos);
        EvidenceBoardRuntime.ImportSnapshot(board);
    }

    private static Sprite CreateDiagnosticSprite()
    {
        Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.name = "DiagnosticPhotoPrintTexture";
        texture.SetPixels(new[]
        {
            Color.red,
            Color.green,
            Color.blue,
            Color.white
        });
        texture.Apply();

        return Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            100f);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void WriteResult(string text)
    {
        string resultPath = GetResultPath();
        Directory.CreateDirectory(Path.GetDirectoryName(resultPath));
        File.WriteAllText(resultPath, text ?? string.Empty);
        Debug.Log($"Photo print flow verification result: {resultPath}");
    }

    private static string GetResultPath()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        return Path.Combine(projectRoot, "Logs", ResultFileName);
    }
}
