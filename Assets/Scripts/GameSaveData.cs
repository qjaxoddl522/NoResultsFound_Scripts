using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class GameSaveData
{
    public const int CurrentVersion = 8;

    public int version = CurrentVersion;
    public int beforeEndingNumber;
    public string savedAtUtc = string.Empty;
    public PlayerIdentitySnapshot playerIdentity = new PlayerIdentitySnapshot();
    public GamePlaytimeSnapshot playtime = new GamePlaytimeSnapshot();
    public WebRuntimeSnapshot web = new WebRuntimeSnapshot();
    public ChatRuntimeSnapshot chat = new ChatRuntimeSnapshot();
    public StoryFlagStoreSnapshot storyFlags = new StoryFlagStoreSnapshot();
    public StoryReactionManagerSnapshot storyReactions = new StoryReactionManagerSnapshot();
    public ChatScenarioStartQueueSnapshot pendingChatScenarios = new ChatScenarioStartQueueSnapshot();
    public RoomDayTimeSnapshot roomTime = new RoomDayTimeSnapshot();
    public OSComputerStateSnapshot computer = new OSComputerStateSnapshot();
    public DodgeGameSnapshot dodge = new DodgeGameSnapshot();
}

[Serializable]
public sealed class GamePlaytimeSnapshot
{
    public float elapsedSeconds;
}

public static class GamePlaytimeRuntime
{
    private static float accumulatedSeconds;
    private static float startedAtRealtime;
    private static bool running;

    public static float ElapsedSeconds
    {
        get
        {
            if (!running)
                return Mathf.Max(0f, accumulatedSeconds);

            return Mathf.Max(0f, accumulatedSeconds + Time.realtimeSinceStartup - startedAtRealtime);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        accumulatedSeconds = 0f;
        startedAtRealtime = 0f;
        running = false;
    }

    public static void StartNewGame()
    {
        accumulatedSeconds = 0f;
        startedAtRealtime = Time.realtimeSinceStartup;
        running = true;
    }

    public static void EnsureStarted()
    {
        if (running)
            return;

        startedAtRealtime = Time.realtimeSinceStartup;
        running = true;
    }

    public static GamePlaytimeSnapshot ExportSnapshot()
    {
        EnsureStarted();

        return new GamePlaytimeSnapshot
        {
            elapsedSeconds = ElapsedSeconds
        };
    }

    public static void ImportSnapshot(GamePlaytimeSnapshot snapshot)
    {
        accumulatedSeconds = Mathf.Max(0f, snapshot != null ? snapshot.elapsedSeconds : 0f);
        startedAtRealtime = Time.realtimeSinceStartup;
        running = true;
    }
}

[Serializable]
public sealed class TodoRuntimeSnapshot
{
    public string freeMemoTitle = string.Empty;
    public string freeMemoDescription = string.Empty;
    public List<TodoTaskRuntimeSnapshot> tasks = new List<TodoTaskRuntimeSnapshot>();
}

[Serializable]
public sealed class TodoTaskRuntimeSnapshot
{
    public string taskId = string.Empty;
    public bool completed;
    public string title = string.Empty;
    public string description = string.Empty;
    public long createdAtTicks;
}

[Serializable]
public sealed class StoryFlagStoreSnapshot
{
    public List<StoryFlagValueSnapshot> flags = new List<StoryFlagValueSnapshot>();
}

[Serializable]
public sealed class StoryFlagValueSnapshot
{
    public string flagId = string.Empty;
    public bool value;
}

[Serializable]
public sealed class StoryReactionManagerSnapshot
{
    public List<StoryReactionRunCountSnapshot> runCounts = new List<StoryReactionRunCountSnapshot>();
    public List<StoryReactionCooldownSnapshot> cooldowns = new List<StoryReactionCooldownSnapshot>();
    public List<StoryReactionLogSnapshot> recentLogs = new List<StoryReactionLogSnapshot>();
}

[Serializable]
public sealed class StoryReactionRunCountSnapshot
{
    public string key = string.Empty;
    public int count;
}

[Serializable]
public sealed class StoryReactionCooldownSnapshot
{
    public string key = string.Empty;
    public float elapsedSinceLastRun;
}

[Serializable]
public sealed class StoryReactionLogSnapshot
{
    public float time;
    public string eventName = string.Empty;
    public string subjectKey = string.Empty;
    public string graphName = string.Empty;
    public string ruleName = string.Empty;
    public string message = string.Empty;
}

[Serializable]
public sealed class EmailSessionSnapshot
{
    public List<string> readMailKeys = new List<string>();
}

[Serializable]
public sealed class DeliveryInventorySnapshot
{
    public string currentItemId = string.Empty;
    public List<string> pickedLooseItemIds = new List<string>();
}

[Serializable]
public sealed class DeliveryCheckpointSnapshot
{
    public bool restartAtDoor;
    public string requestId = string.Empty;
    public string itemId = string.Empty;
}

[Serializable]
public sealed class UsbMountRuntimeSnapshot
{
    public List<string> mountedMountIds = new List<string>();
}

[Serializable]
public sealed class ChatScenarioStartQueueSnapshot
{
    public List<string> pendingScenarioIds = new List<string>();
    public List<string> pendingInputGateScenarioIds = new List<string>();
}

[Serializable]
public sealed class OSDownloadRuntimeSnapshot
{
    public List<string> downloadedNodeIds = new List<string>();
}

[Serializable]
public sealed class OSFolderUnlockSnapshot
{
    public List<string> unlockedLockIds = new List<string>();
}

[Serializable]
public sealed class SavedPhotoRuntimeSnapshot
{
    public List<string> fileNames = new List<string>();
    public List<SavedPhotoRuntimeEntrySnapshot> entries = new List<SavedPhotoRuntimeEntrySnapshot>();
}

[Serializable]
public sealed class SavedPhotoRuntimeEntrySnapshot
{
    public string sourceId = string.Empty;
    public string fileName = string.Empty;
}

[Serializable]
public sealed class PrintedPhotoRuntimeSnapshot
{
    public List<PrintedPhotoRuntimeEntrySnapshot> entries = new List<PrintedPhotoRuntimeEntrySnapshot>();
}

[Serializable]
public sealed class PrintedPhotoRuntimeEntrySnapshot
{
    public string sourceId = string.Empty;
    public string fileName = string.Empty;
    public int order;
}

[Serializable]
public sealed class EvidenceBoardRuntimeSnapshot
{
    public int presentationStage;
    public List<EvidenceBoardSlotSnapshot> slots = new List<EvidenceBoardSlotSnapshot>();
    public List<EvidenceBoardNameNoteSnapshot> nameNotes = new List<EvidenceBoardNameNoteSnapshot>();
    public List<EvidenceBoardRelationshipNoteSnapshot> relationshipNotes = new List<EvidenceBoardRelationshipNoteSnapshot>();
}

[Serializable]
public sealed class EvidenceBoardSlotSnapshot
{
    public string slotId = string.Empty;
    public string sourceId = string.Empty;
}

[Serializable]
public sealed class EvidenceBoardNameNoteSnapshot
{
    public string noteId = string.Empty;
    public string name = string.Empty;
}

[Serializable]
public sealed class EvidenceBoardRelationshipNoteSnapshot
{
    public string noteId = string.Empty;
    public string relationship = string.Empty;
}

[Serializable]
public sealed class TruthProgressSnapshot
{
    public List<string> completedProgressIds = new List<string>();
}

[Serializable]
public sealed class RoomDayTimeSnapshot
{
    public int currentDay = 1;
    public int currentMinutes;
    public bool isClockRunning;
}

[Serializable]
public sealed class OSComputerStateSnapshot
{
    public bool poweredOff;
    public int focusedWindowIndex = -1;
    public List<OSProgramWindowSnapshot> windows = new List<OSProgramWindowSnapshot>();
    public OSProgramRuntimeSnapshot programs = new OSProgramRuntimeSnapshot();
}

[Serializable]
public sealed class OSProgramRuntimeSnapshot
{
    public List<OSProgramIconSnapshot> icons = new List<OSProgramIconSnapshot>();
    public List<OrgChartBoardSnapshot> orgCharts = new List<OrgChartBoardSnapshot>();
    public MusicPlayerSnapshot music = new MusicPlayerSnapshot();
}

public enum MusicPlaybackSaveState
{
    Stopped,
    Playing,
    Paused
}

[Serializable]
public sealed class MusicPlayerSnapshot
{
    public bool initialized;
    public bool windowOpen;
    public List<MusicPlaylistTrackSnapshot> playlist = new List<MusicPlaylistTrackSnapshot>();
    public int selectedPlaylistIndex = -1;
    public int currentIndex = -1;
    public int selectedLibraryIndex = -1;
    public int selectedArea;
    public float playbackTime;
    public MusicPlaybackSaveState playbackState;
    public float volume = 0.7f;
    public bool achievementAttemptValid;
    public float achievementFurthestPlaybackTime;
}

[Serializable]
public sealed class MusicPlaylistTrackSnapshot
{
    public string trackId = string.Empty;
    public int libraryIndex = -1;
}

[Serializable]
public sealed class OSProgramIconSnapshot
{
    public string iconSaveId = string.Empty;
    public string hierarchyPath = string.Empty;
    public bool active;
    public bool manualNotification;
}

[Serializable]
public sealed class OrgChartBoardSnapshot
{
    public string boardSaveId = string.Empty;
    public List<OrgChartCardSnapshot> cards = new List<OrgChartCardSnapshot>();
}

[Serializable]
public sealed class OrgChartCardSnapshot
{
    public string definitionId = string.Empty;
    public string nicknameValue = string.Empty;
    public string roleValue = string.Empty;
    public bool nicknameLocked;
    public bool roleLocked;
}

[Serializable]
public sealed class OSProgramWindowSnapshot
{
    public string programSaveId = string.Empty;
    public Vector2 anchoredPosition;
    public Vector2 sizeDelta;
    public bool maximized;
    public bool minimized;
    public bool hasNormalGeometry;
    public Vector2 normalAnchoredPosition;
    public Vector2 normalSizeDelta;
    public string programStateKey = string.Empty;
    public string programStateJson = string.Empty;
    public List<OSProgramWindowStateSnapshot> programStates = new List<OSProgramWindowStateSnapshot>();
}

[Serializable]
public sealed class OSProgramWindowStateSnapshot
{
    public string key = string.Empty;
    public string json = string.Empty;
}

public interface IOSProgramWindowSaveState
{
    string SaveStateKey { get; }
    string CaptureWindowStateJson();
    void RestoreWindowStateJson(string json);
}

[Serializable]
public sealed class ProgramBrowserWindowSnapshot
{
    public string address = string.Empty;
    public string routeKey = string.Empty;
    public ProgramBrowserHistoryEntrySnapshot current = new ProgramBrowserHistoryEntrySnapshot();
    public List<ProgramBrowserHistoryEntrySnapshot> backHistory = new List<ProgramBrowserHistoryEntrySnapshot>();
    public List<ProgramBrowserHistoryEntrySnapshot> forwardHistory = new List<ProgramBrowserHistoryEntrySnapshot>();
}

[Serializable]
public sealed class ProgramBrowserHistoryEntrySnapshot
{
    public string address = string.Empty;
    public string routeKey = string.Empty;
    public string pageStateKey = string.Empty;
    public string pageStateJson = string.Empty;
}

[Serializable]
public sealed class OSFileExplorerWindowSnapshot
{
    public OSFolderPathSnapshot current = new OSFolderPathSnapshot();
    public List<OSFolderPathSnapshot> backHistory = new List<OSFolderPathSnapshot>();
    public List<OSFolderPathSnapshot> forwardHistory = new List<OSFolderPathSnapshot>();
}

[Serializable]
public sealed class OSFolderPathSnapshot
{
    public List<string> folderIds = new List<string>();
}

[Serializable]
public sealed class OSFileViewerWindowSnapshot
{
    public string fileId = string.Empty;
}

[Serializable]
public sealed class OSGalleryWindowSnapshot
{
    public bool showingExternalImages;
}

[Serializable]
public sealed class ChatConversationWindowSnapshot
{
    public bool useConversationList;
    public ChatConversationPage currentPage;
    public string selectedProfileId = string.Empty;
    public bool showingAddFriendPanel;
    public List<ChatConversationSessionWindowSnapshot> conversations = new List<ChatConversationSessionWindowSnapshot>();
}

public enum ChatConversationPage
{
    ConversationList = 0,
    Conversation = 1,
    AddFriend = 2,
    SingleConversation = 3
}

[Serializable]
public sealed class ChatConversationSessionWindowSnapshot
{
    public string profileId = string.Empty;
    public ChatScenarioSessionSnapshot session = new ChatScenarioSessionSnapshot();
}

[Serializable]
public sealed class ChatScenarioSessionSnapshot
{
    public string scenarioId = string.Empty;
    public string currentNodeId = string.Empty;
    public string lastEndNodeId = string.Empty;
    public bool waitingForChoice;
    public bool completed;
    public ChatScenarioPlaybackState playbackState;
    public string playbackNodeId = string.Empty;
    public string playbackTargetNodeId = string.Empty;
    public float playbackRemainingSeconds;
    public List<string> selectedChoiceIds = new List<string>();
    public List<string> executedTodoActionKeys = new List<string>();
    public List<ChatLineSaveSnapshot> transcript = new List<ChatLineSaveSnapshot>();
}

public enum ChatScenarioPlaybackState
{
    None = 0,
    LineDelay = 1,
    BranchDelay = 2,
    TodoActionDelay = 3,
    EndActionDelay = 4,
    BranchResponse = 5,
    NodeActionDelay = 6
}

[Serializable]
public sealed class ChatLineSaveSnapshot
{
    public ChatSpeaker speaker;
    public ChatMessageKind messageKind;
    public string sourceNodeId = string.Empty;
    public string text = string.Empty;
    public string localizationKey = string.Empty;
    public float delay;
    public string attachmentProgramSaveId = string.Empty;
    public bool isOrgChartSubmission;
}
