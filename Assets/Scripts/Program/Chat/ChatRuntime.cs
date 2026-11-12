using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class ChatRuntimeChange
{
    public string ProfileId { get; }
    public bool FriendListChanged { get; }
    public bool ConversationListChanged { get; }

    public ChatRuntimeChange(
        string profileId,
        bool friendListChanged = false,
        bool conversationListChanged = false)
    {
        ProfileId = profileId ?? string.Empty;
        FriendListChanged = friendListChanged;
        ConversationListChanged = conversationListChanged;
    }
}

public static class ChatRuntime
{
    private static readonly Dictionary<string, ChatConversationRuntimeState> conversations =
        new Dictionary<string, ChatConversationRuntimeState>(StringComparer.Ordinal);
    private static readonly HashSet<string> friendIds =
        new HashSet<string>(StringComparer.Ordinal);
    private static readonly HashSet<string> visibleConversationIds =
        new HashSet<string>(StringComparer.Ordinal);
    private static bool hasSingleConversationSession;
    private static ChatScenarioSessionSnapshot singleConversationSession;

    public static event Action<ChatRuntimeChange> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        Changed = null;
        EndingController.AnyEndingStarted -= HandleAnyEndingStarted;
        ClearAll();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterEndingResetHook()
    {
        EndingController.AnyEndingStarted -= HandleAnyEndingStarted;
        EndingController.AnyEndingStarted += HandleAnyEndingStarted;
    }

    public static string GetProfileKey(ChatProfileSO profile)
    {
        if (profile == null)
            return string.Empty;

        if (!string.IsNullOrWhiteSpace(profile.ProfileId))
            return profile.ProfileId.Trim().ToLowerInvariant();

        return profile.name.Trim().ToLowerInvariant();
    }

    public static string GetFriendKey(ChatProfileSO profile)
    {
        if (profile == null)
            return string.Empty;

        if (!string.IsNullOrWhiteSpace(profile.FriendId))
            return profile.FriendId.Trim().ToLowerInvariant();

        return GetProfileKey(profile);
    }

    public static bool IsFriend(ChatProfileSO profile)
    {
        string friendId = GetFriendKey(profile);
        if (string.IsNullOrEmpty(friendId))
            return false;

        return profile != null
            && (profile.StartsAsFriend
                || friendIds.Contains(friendId)
                || friendIds.Contains(GetProfileKey(profile)));
    }

    public static bool AddFriend(ChatProfileSO profile)
    {
        string friendId = GetFriendKey(profile);
        if (string.IsNullOrEmpty(friendId))
            return false;

        if (!friendIds.Add(friendId))
            return false;

        CompleteFriendAddedProgress(profile);
        NotifyChanged(GetProfileKey(profile), true);
        return true;
    }

    private static void CompleteFriendAddedProgress(ChatProfileSO profile)
    {
        string progressId = profile != null ? profile.FriendAddedProgressId : string.Empty;
        if (string.IsNullOrWhiteSpace(progressId))
            return;

        TruthProgressRuntime.Complete(progressId.Trim());
    }

    public static bool RemoveFriend(ChatProfileSO profile)
    {
        string friendId = GetFriendKey(profile);
        if (string.IsNullOrEmpty(friendId))
            return false;

        bool removedFriendId = friendIds.Remove(friendId);
        bool removedProfileId = friendIds.Remove(GetProfileKey(profile));

        if (!removedFriendId && !removedProfileId)
            return false;

        NotifyChanged(GetProfileKey(profile), true);
        return true;
    }

    public static void SetFriend(ChatProfileSO profile, bool isFriend)
    {
        if (isFriend)
            AddFriend(profile);
        else
            RemoveFriend(profile);
    }

    public static bool IsConversationVisible(ChatProfileSO profile)
    {
        string profileId = GetProfileKey(profile);
        return !string.IsNullOrEmpty(profileId) && visibleConversationIds.Contains(profileId);
    }

    public static bool MarkConversationVisible(ChatProfileSO profile)
    {
        string profileId = GetProfileKey(profile);
        if (string.IsNullOrEmpty(profileId))
            return false;

        if (!visibleConversationIds.Add(profileId))
            return false;

        NotifyChanged(profileId, false, true);
        return true;
    }

    public static string GetLatestContent(ChatProfileSO profile)
    {
        string profileId = GetProfileKey(profile);
        return !string.IsNullOrEmpty(profileId) && conversations.TryGetValue(profileId, out ChatConversationRuntimeState state)
            ? state.LatestContent
            : string.Empty;
    }

    public static int GetUnreadCount(ChatProfileSO profile)
    {
        string profileId = GetProfileKey(profile);
        return !string.IsNullOrEmpty(profileId) && conversations.TryGetValue(profileId, out ChatConversationRuntimeState state)
            ? state.UnreadCount
            : 0;
    }

    public static void SetLatestContent(ChatProfileSO profile, string latestContent)
    {
        string profileId = GetProfileKey(profile);
        if (string.IsNullOrEmpty(profileId))
            return;

        ChatConversationRuntimeState state = GetOrCreateState(profileId);
        latestContent ??= string.Empty;
        if (string.Equals(state.LatestContent, latestContent, StringComparison.Ordinal))
            return;

        state.LatestContent = latestContent;
        NotifyChanged(profileId);
    }

    public static int MarkContactMessageReceived(ChatProfileSO profile, string latestContent, bool markReadImmediately)
    {
        string profileId = GetProfileKey(profile);
        if (string.IsNullOrEmpty(profileId))
            return 0;

        ChatConversationRuntimeState state = GetOrCreateState(profileId);
        state.ContactMessageCount++;
        state.LatestContent = latestContent ?? string.Empty;

        if (markReadImmediately)
            state.ReadContactMessageCount = state.ContactMessageCount;

        NotifyChanged(profileId);
        return state.UnreadCount;
    }

    public static void MarkConversationRead(ChatProfileSO profile)
    {
        string profileId = GetProfileKey(profile);
        if (string.IsNullOrEmpty(profileId))
            return;

        ChatConversationRuntimeState state = GetOrCreateState(profileId);
        if (state.ReadContactMessageCount == state.ContactMessageCount)
            return;

        state.ReadContactMessageCount = state.ContactMessageCount;
        NotifyChanged(profileId);
    }

    public static ChatRuntimeSnapshot ExportSnapshot()
    {
        CaptureSingleConversationSessionFromLoadedController();

        ChatRuntimeSnapshot snapshot = new ChatRuntimeSnapshot();
        snapshot.friendIds.AddRange(friendIds);
        snapshot.visibleConversationIds.AddRange(visibleConversationIds);
        snapshot.hasSingleConversationSession = hasSingleConversationSession;
        snapshot.singleConversationSession = hasSingleConversationSession
            ? singleConversationSession
            : null;

        foreach (KeyValuePair<string, ChatConversationRuntimeState> pair in conversations)
        {
            snapshot.conversations.Add(new ChatConversationRuntimeSnapshot
            {
                profileId = pair.Key,
                latestContent = pair.Value.LatestContent,
                contactMessageCount = pair.Value.ContactMessageCount,
                readContactMessageCount = pair.Value.ReadContactMessageCount
            });
        }

        return snapshot;
    }

    public static void ImportSnapshot(ChatRuntimeSnapshot snapshot)
    {
        conversations.Clear();
        friendIds.Clear();
        visibleConversationIds.Clear();
        hasSingleConversationSession = snapshot != null
            && snapshot.hasSingleConversationSession
            && snapshot.singleConversationSession != null;
        singleConversationSession = hasSingleConversationSession
            ? snapshot.singleConversationSession
            : null;

        if (snapshot != null)
        {
            if (snapshot.friendIds != null)
            {
                for (int i = 0; i < snapshot.friendIds.Count; i++)
                {
                    string friendId = NormalizeProfileId(snapshot.friendIds[i]);
                    if (!string.IsNullOrEmpty(friendId))
                        friendIds.Add(friendId);
                }
            }

            if (snapshot.visibleConversationIds != null)
            {
                for (int i = 0; i < snapshot.visibleConversationIds.Count; i++)
                {
                    string profileId = NormalizeProfileId(snapshot.visibleConversationIds[i]);
                    if (!string.IsNullOrEmpty(profileId))
                        visibleConversationIds.Add(profileId);
                }
            }

            if (snapshot.conversations != null)
            {
                for (int i = 0; i < snapshot.conversations.Count; i++)
                {
                    ChatConversationRuntimeSnapshot conversation = snapshot.conversations[i];
                    string profileId = NormalizeProfileId(conversation != null ? conversation.profileId : null);
                    if (string.IsNullOrEmpty(profileId))
                        continue;

                    friendIds.Add(profileId);
                    visibleConversationIds.Add(profileId);
                    conversations[profileId] = new ChatConversationRuntimeState
                    {
                        LatestContent = conversation.latestContent ?? string.Empty,
                        ContactMessageCount = Mathf.Max(0, conversation.contactMessageCount),
                        ReadContactMessageCount = Mathf.Clamp(
                            conversation.readContactMessageCount,
                            0,
                            Mathf.Max(0, conversation.contactMessageCount))
                    };
                }
            }
        }

        ApplySingleConversationSessionToLoadedControllers();
        NotifyChanged(string.Empty, true, true);
    }

    public static bool TryGetSingleConversationSession(
        out ChatScenarioSessionSnapshot snapshot)
    {
        snapshot = hasSingleConversationSession ? singleConversationSession : null;
        return snapshot != null;
    }

    public static void StoreSingleConversationSession(
        ChatScenarioSessionSnapshot snapshot)
    {
        hasSingleConversationSession = snapshot != null;
        singleConversationSession = snapshot;
    }

    public static void ClearAll()
    {
        conversations.Clear();
        friendIds.Clear();
        visibleConversationIds.Clear();
        hasSingleConversationSession = false;
        singleConversationSession = null;
        NotifyChanged(string.Empty, true, true);
    }

    private static void CaptureSingleConversationSessionFromLoadedController()
    {
#if UNITY_2023_1_OR_NEWER
        ChatConversationController[] controllers =
            UnityEngine.Object.FindObjectsByType<ChatConversationController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
#else
        ChatConversationController[] controllers =
            UnityEngine.Object.FindObjectsOfType<ChatConversationController>(true);
#endif
        ChatScenarioSessionSnapshot fallbackSnapshot = null;
        for (int i = 0; i < controllers.Length; i++)
        {
            ChatConversationController controller = controllers[i];
            if (controller != null
                && controller.TryCaptureSingleConversationSession(
                    out ChatScenarioSessionSnapshot snapshot))
            {
                if (controller.IsProgramWindowOpenForSave)
                {
                    StoreSingleConversationSession(snapshot);
                    return;
                }

                fallbackSnapshot ??= snapshot;
            }
        }

        if (fallbackSnapshot != null)
            StoreSingleConversationSession(fallbackSnapshot);
    }

    private static void ApplySingleConversationSessionToLoadedControllers()
    {
        if (!hasSingleConversationSession || singleConversationSession == null)
            return;

#if UNITY_2023_1_OR_NEWER
        ChatConversationController[] controllers =
            UnityEngine.Object.FindObjectsByType<ChatConversationController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
#else
        ChatConversationController[] controllers =
            UnityEngine.Object.FindObjectsOfType<ChatConversationController>(true);
#endif
        for (int i = 0; i < controllers.Length; i++)
        {
            if (controllers[i] != null)
                controllers[i].RestoreSingleConversationSession(singleConversationSession);
        }
    }

    private static void HandleAnyEndingStarted(int endingNumber)
    {
        ClearAll();
    }

    private static ChatConversationRuntimeState GetOrCreateState(string profileId)
    {
        if (!conversations.TryGetValue(profileId, out ChatConversationRuntimeState state))
        {
            state = new ChatConversationRuntimeState();
            conversations[profileId] = state;
        }

        return state;
    }

    private static void NotifyChanged(
        string profileId,
        bool friendListChanged = false,
        bool conversationListChanged = false)
    {
        Changed?.Invoke(new ChatRuntimeChange(profileId, friendListChanged, conversationListChanged));
    }

    private static string NormalizeProfileId(string profileId)
    {
        return string.IsNullOrWhiteSpace(profileId)
            ? string.Empty
            : profileId.Trim().ToLowerInvariant();
    }
}

[Serializable]
public sealed class ChatRuntimeSnapshot
{
    public List<string> friendIds = new List<string>();
    public List<string> visibleConversationIds = new List<string>();
    public List<ChatConversationRuntimeSnapshot> conversations = new List<ChatConversationRuntimeSnapshot>();
    public bool hasSingleConversationSession;
    public ChatScenarioSessionSnapshot singleConversationSession;
}

[Serializable]
public sealed class ChatConversationRuntimeSnapshot
{
    public string profileId = string.Empty;
    public string latestContent = string.Empty;
    public int contactMessageCount;
    public int readContactMessageCount;
}

internal sealed class ChatConversationRuntimeState
{
    public string LatestContent = string.Empty;
    public int ContactMessageCount;
    public int ReadContactMessageCount;

    public int UnreadCount => Mathf.Max(0, ContactMessageCount - ReadContactMessageCount);
}
