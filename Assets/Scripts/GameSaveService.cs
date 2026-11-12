using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public sealed class GameSaveEntry
{
    internal GameSaveEntry(string path, GameSaveData saveData, DateTime savedAtUtc)
    {
        Path = path;
        SaveData = saveData;
        SavedAtUtc = savedAtUtc;
    }

    public string Path { get; }
    public GameSaveData SaveData { get; }
    public DateTime SavedAtUtc { get; }
}

public static class LocalPlayerDataResetService
{
    public static bool ResetAllLocalData()
    {
        bool gameSavesDeleted = GameSaveService.DeleteAutosave();
        bool metadataDeleted = PlayerProgressMetaSaveService.DeleteMetaSave();

        if (gameSavesDeleted && metadataDeleted)
        {
            AchievementProgressService.ForgetLocalProgressAfterDataDeletion();
            SettingsRuntimeState.ForgetSavedStateAfterDataDeletion();
        }

        return gameSavesDeleted && metadataDeleted;
    }
}

public static class GameSaveService
{
    public const int MaxAutosaveCount = 1;

    private const string AutosaveFileName = "autosave.json";
    private const string LegacyAutosaveFileSearchPattern = "autosave_*.json";
    private const string LegacyChatWindowStateKey = "program.chat";

    private static string SingleAutosavePath =>
        Path.Combine(Application.persistentDataPath, AutosaveFileName);

    public static string AutosavePath
    {
        get
        {
            IReadOnlyList<GameSaveEntry> autosaves = GetAutosaves();
            return autosaves.Count > 0 ? autosaves[0].Path : SingleAutosavePath;
        }
    }

    public static bool IsApplyingSave { get; private set; }

    public static bool HasAutosave()
    {
        return GetAutosaves().Count > 0;
    }

    public static bool TryReadAutosave(out GameSaveData saveData)
    {
        IReadOnlyList<GameSaveEntry> autosaves = GetAutosaves();
        if (autosaves.Count == 0)
        {
            saveData = null;
            return false;
        }

        saveData = autosaves[0].SaveData;
        return saveData != null;
    }

    public static IReadOnlyList<GameSaveEntry> GetAutosaves()
    {
        List<GameSaveEntry> entries = new List<GameSaveEntry>();
        string persistentDataPath = Application.persistentDataPath;

        if (File.Exists(SingleAutosavePath))
            AddSaveEntry(SingleAutosavePath, entries);

        string[] legacyPaths = GetLegacyAutosavePaths(persistentDataPath);
        for (int i = 0; i < legacyPaths.Length; i++)
        {
            if (!PathsEqual(legacyPaths[i], SingleAutosavePath))
                AddSaveEntry(legacyPaths[i], entries);
        }

        entries.Sort((left, right) => right.SavedAtUtc.CompareTo(left.SavedAtUtc));
        if (entries.Count > MaxAutosaveCount)
            entries.RemoveRange(MaxAutosaveCount, entries.Count - MaxAutosaveCount);
        return entries;
    }

    public static bool TryReadSaveData(string path, out GameSaveData saveData)
    {
        saveData = null;

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return false;

        try
        {
            string json = File.ReadAllText(path);
            saveData = JsonUtility.FromJson<GameSaveData>(json);
            return saveData != null;
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to read save data: {ex.Message}");
            return false;
        }
    }

    public static bool SaveBeforeEnding(int endingNumber)
    {
        return SaveAutosave(endingNumber);
    }

    public static bool SaveAutosave(int beforeEndingNumber = -1)
    {
        GameSaveData saveData = Capture(beforeEndingNumber);
        string json = JsonUtility.ToJson(saveData, true);

        try
        {
            Directory.CreateDirectory(Application.persistentDataPath);
            File.WriteAllText(SingleAutosavePath, json);
            DeleteLegacyAutosaves();
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to write autosave: {ex.Message}");
            return false;
        }
    }

    public static bool LoadAutosave()
    {
        if (!TryReadAutosave(out GameSaveData saveData))
            return false;

        Apply(saveData);
        return true;
    }

    public static bool LoadSaveData(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return LoadAutosave();

        if (!TryReadSaveData(path, out GameSaveData saveData))
            return false;

        Apply(saveData);
        return true;
    }

    public static bool DeleteAutosave()
    {
        bool found = false;
        bool deletedAll = true;

        if (File.Exists(SingleAutosavePath))
        {
            found = true;
            deletedAll &= DeleteSaveData(SingleAutosavePath);
        }

        string[] legacyPaths = GetLegacyAutosavePaths(Application.persistentDataPath);
        for (int i = 0; i < legacyPaths.Length; i++)
        {
            if (PathsEqual(legacyPaths[i], SingleAutosavePath))
                continue;

            if (!File.Exists(legacyPaths[i]))
                continue;

            found = true;
            deletedAll &= DeleteSaveData(legacyPaths[i]);
        }

        bool deleted = deletedAll;
        if (found && deleted)
            DodgeGameRuntime.ResetForNewGame();
        return deleted;
    }

    public static bool DeleteSaveData(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return false;

        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to delete save data: {ex.Message}");
            return false;
        }
    }

    public static GameSaveData Capture(int endingNumber)
    {
        return new GameSaveData
        {
            version = GameSaveData.CurrentVersion,
            beforeEndingNumber = endingNumber,
            savedAtUtc = DateTime.UtcNow.ToString("o"),
            playerIdentity = PlayerIdentityRuntime.ExportSnapshot(),
            playtime = GamePlaytimeRuntime.ExportSnapshot(),
            web = WebRuntime.ExportSnapshot(),
            chat = ChatRuntime.ExportSnapshot(),
            storyFlags = CaptureStoryFlags(),
            storyReactions = CaptureStoryReactions(),
            pendingChatScenarios = ChatScenarioStartBus.ExportSnapshot(),
            roomTime = CaptureRoomTime(),
            computer = CaptureComputerState(),
            dodge = DodgeGameRuntime.ExportSnapshot()
        };
    }

    private static void AddSaveEntry(string path, List<GameSaveEntry> entries)
    {
        if (!TryReadSaveData(path, out GameSaveData saveData))
            return;

        DateTime savedAtUtc = ResolveSavedAtUtc(path, saveData);
        entries.Add(new GameSaveEntry(path, saveData, savedAtUtc));
    }

    private static DateTime ResolveSavedAtUtc(string path, GameSaveData saveData)
    {
        if (saveData != null &&
            DateTime.TryParse(
                saveData.savedAtUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out DateTime parsed))
        {
            return parsed.ToUniversalTime();
        }

        try
        {
            return File.GetLastWriteTimeUtc(path);
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    private static string[] GetLegacyAutosavePaths(string persistentDataPath)
    {
        if (!Directory.Exists(persistentDataPath))
            return Array.Empty<string>();

        try
        {
            return Directory.GetFiles(
                persistentDataPath,
                LegacyAutosaveFileSearchPattern,
                SearchOption.TopDirectoryOnly);
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to enumerate legacy autosaves: {ex.Message}");
            return Array.Empty<string>();
        }
    }

    private static void DeleteLegacyAutosaves()
    {
        string[] legacyPaths = GetLegacyAutosavePaths(Application.persistentDataPath);
        for (int i = 0; i < legacyPaths.Length; i++)
        {
            if (!PathsEqual(legacyPaths[i], SingleAutosavePath)
                && !DeleteSaveData(legacyPaths[i]))
            {
                Debug.LogWarning($"Could not remove legacy autosave at {legacyPaths[i]}");
            }
        }
    }

    private static bool PathsEqual(string left, string right)
    {
        return string.Equals(
            Path.GetFullPath(left),
            Path.GetFullPath(right),
            StringComparison.OrdinalIgnoreCase);
    }

    public static void Apply(GameSaveData saveData)
    {
        if (saveData == null)
            return;

        IsApplyingSave = true;
        try
        {
            PlayerIdentityRuntime.ImportSnapshot(saveData.playerIdentity);
            GamePlaytimeRuntime.ImportSnapshot(saveData.playtime);
            WebRuntime.ImportSnapshot(saveData.web);
            ChatRuntime.ImportSnapshot(PrepareChatSnapshotForImport(saveData));
            ApplyStoryFlags(saveData.storyFlags);
            ApplyStoryReactions(saveData.storyReactions);
            ChatScenarioStartBus.ImportSnapshot(saveData.pendingChatScenarios);
            ApplyRoomTime(saveData.roomTime);
            DodgeGameRuntime.ImportSnapshot(saveData.dodge);
            ApplyComputerState(saveData.computer);
        }
        finally
        {
            IsApplyingSave = false;
        }
    }

    private static ChatRuntimeSnapshot PrepareChatSnapshotForImport(
        GameSaveData saveData)
    {
        ChatRuntimeSnapshot snapshot = saveData != null && saveData.chat != null
            ? saveData.chat
            : new ChatRuntimeSnapshot();
        if (snapshot.hasSingleConversationSession
            && snapshot.singleConversationSession != null)
        {
            return snapshot;
        }

        if (TryExtractLegacyChatSession(
            saveData != null ? saveData.computer : null,
            out ChatScenarioSessionSnapshot legacySession))
        {
            snapshot.hasSingleConversationSession = true;
            snapshot.singleConversationSession = legacySession;
        }

        return snapshot;
    }

    private static bool TryExtractLegacyChatSession(
        OSComputerStateSnapshot computer,
        out ChatScenarioSessionSnapshot session)
    {
        session = null;
        if (computer == null || computer.windows == null)
            return false;

        for (int i = 0; i < computer.windows.Count; i++)
        {
            OSProgramWindowSnapshot window = computer.windows[i];
            if (window == null)
                continue;

            if (window.programStates != null)
            {
                for (int j = 0; j < window.programStates.Count; j++)
                {
                    OSProgramWindowStateSnapshot state = window.programStates[j];
                    if (state != null
                        && string.Equals(
                            state.key,
                            LegacyChatWindowStateKey,
                            StringComparison.Ordinal)
                        && TryParseLegacyChatSession(state.json, out session))
                    {
                        return true;
                    }
                }
            }

            if (string.Equals(
                    window.programStateKey,
                    LegacyChatWindowStateKey,
                    StringComparison.Ordinal)
                && TryParseLegacyChatSession(window.programStateJson, out session))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryParseLegacyChatSession(
        string json,
        out ChatScenarioSessionSnapshot session)
    {
        session = null;
        if (string.IsNullOrWhiteSpace(json))
            return false;

        try
        {
            ChatConversationWindowSnapshot legacy =
                JsonUtility.FromJson<ChatConversationWindowSnapshot>(json);
            if (legacy == null
                || legacy.conversations == null
                || legacy.conversations.Count == 0
                || legacy.conversations[0] == null
                || legacy.conversations[0].session == null)
            {
                return false;
            }

            session = legacy.conversations[0].session;
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Could not migrate legacy chat session: {ex.Message}");
            return false;
        }
    }

    private static StoryFlagStoreSnapshot CaptureStoryFlags()
    {
        StoryFlagStore store = FindStoryFlagStore();
        return store != null ? store.ExportSnapshot() : new StoryFlagStoreSnapshot();
    }

    private static void ApplyStoryFlags(StoryFlagStoreSnapshot snapshot)
    {
        StoryFlagStore store = FindStoryFlagStore();
        if (store != null)
            store.ImportSnapshot(snapshot);
    }

    private static StoryFlagStore FindStoryFlagStore()
    {
        return StoryFlagStore.Instance != null
            ? StoryFlagStore.Instance
            : UnityEngine.Object.FindFirstObjectByType<StoryFlagStore>(FindObjectsInactive.Include);
    }

    private static StoryReactionManagerSnapshot CaptureStoryReactions()
    {
        StoryReactionManager manager = FindStoryReactionManager();
        return manager != null ? manager.ExportSnapshot() : new StoryReactionManagerSnapshot();
    }

    private static void ApplyStoryReactions(StoryReactionManagerSnapshot snapshot)
    {
        StoryReactionManager manager = FindStoryReactionManager();
        if (manager != null)
            manager.ImportSnapshot(snapshot);
    }

    private static StoryReactionManager FindStoryReactionManager()
    {
        return StoryReactionManager.Instance != null
            ? StoryReactionManager.Instance
            : UnityEngine.Object.FindFirstObjectByType<StoryReactionManager>(FindObjectsInactive.Include);
    }

    private static RoomDayTimeSnapshot CaptureRoomTime()
    {
        RoomDayTimeController timeController =
            UnityEngine.Object.FindFirstObjectByType<RoomDayTimeController>(FindObjectsInactive.Include);

        return timeController != null ? timeController.ExportSnapshot() : new RoomDayTimeSnapshot();
    }

    private static void ApplyRoomTime(RoomDayTimeSnapshot snapshot)
    {
        RoomDayTimeController timeController =
            UnityEngine.Object.FindFirstObjectByType<RoomDayTimeController>(FindObjectsInactive.Include);

        if (timeController != null)
            timeController.ImportSnapshot(snapshot);
    }

    private static OSComputerStateSnapshot CaptureComputerState()
    {
        OSProgramManager manager =
            UnityEngine.Object.FindFirstObjectByType<OSProgramManager>(FindObjectsInactive.Include);

        OSComputerStateSnapshot snapshot = manager != null
            ? manager.ExportComputerState()
            : new OSComputerStateSnapshot();
        if (manager == null)
            snapshot.programs.music = MusicPlayerRuntime.ExportSnapshot();
        OSPowerController powerController = OSPowerController.Instance;
        if (powerController != null)
            snapshot.poweredOff = powerController.IsPoweredOff;

        return snapshot;
    }

    private static void ApplyComputerState(OSComputerStateSnapshot snapshot)
    {
        OSProgramManager manager =
            UnityEngine.Object.FindFirstObjectByType<OSProgramManager>(FindObjectsInactive.Include);

        if (manager != null)
            manager.ImportComputerState(snapshot);
        else
            MusicPlayerRuntime.ImportSnapshot(snapshot?.programs?.music);

        OSPowerController powerController = OSPowerController.Instance;
        if (powerController != null)
            powerController.ImportPowerState(snapshot != null && snapshot.poweredOff);
    }
}
