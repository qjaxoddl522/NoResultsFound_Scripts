using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// GameSaveService already persists WebRuntime. Read before each mutation so two
// browser windows cannot advance a line twice or overwrite another contact's progress.
public static class FakebookProgress
{
    public const string Site = "fakebook.com";
    public const string StateKey = "fakebook.progress.v1";
    public const string ViewKey = "fakebook.view.v1";
    [Serializable]
    public sealed class Snapshot
    {
        public List<ConversationState> conversations = new List<ConversationState>();
        public List<string> viewedProfiles = new List<string>();
        public List<string> viewedPosts = new List<string>();
        public List<string> activatedConversations = new List<string>();
        public List<string> openedEvents = new List<string>();
        public List<string> publishedPosts = new List<string>();
        public ConversationState Conversation(string id)
        {
            var entry = conversations.Find(c => c.id == id);
            if (entry == null) { entry = new ConversationState { id = id }; conversations.Add(entry); }
            return entry;
        }
    }
    [Serializable]
    public sealed class ConversationState
    {
        public string id;
        public List<string> delivered = new List<string>();
        public List<string> unread = new List<string>();
        public string draftMessageId;
        public int draftElements;
        public float scroll = 1f;
        public bool completed;
    }
    [Serializable]
    public sealed class ViewState
    {
        public string profileId;
        public string conversationId;
        public bool chatClosed = true;
        public float horizontal;
        public float vertical = 1f;
    }
    public static Snapshot Read() => Parse<Snapshot>(WebsiteSessionState.GetString(Site, StateKey)) ?? new Snapshot();
    public static T Parse<T>(string json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonUtility.FromJson<T>(json); }
        catch (ArgumentException) { return null; }
    }
    public static FakebookMessage Next(FakebookConversation conversation, ConversationState state, Snapshot snapshot = null)
    {
        snapshot = snapshot ?? Read();
        if (!IsActive(conversation, snapshot)) return null;
        var next = Pending(conversation, state);
        return next != null && (string.IsNullOrEmpty(next.waitForPostId) || snapshot.viewedPosts.Contains(next.waitForPostId)) ? next : null;
    }
    public static FakebookMessage Pending(FakebookConversation conversation, ConversationState state)
        => conversation?.messages.Find(m => m != null && !state.delivered.Contains(m.id));
    public static bool Matches(FakebookCondition condition, Snapshot snapshot)
    {
        if (condition == null || condition.kind == FakebookConditionKind.Always) return true;
        switch (condition.kind)
        {
            case FakebookConditionKind.ProfileVisited: return snapshot.viewedProfiles.Contains(condition.targetId);
            case FakebookConditionKind.PostRead: return snapshot.viewedPosts.Contains(condition.targetId);
            case FakebookConditionKind.MessageDelivered:
                return snapshot.conversations.Exists(c => c.id == condition.targetId && c.delivered.Contains(condition.messageId));
            case FakebookConditionKind.ConversationCompleted:
                return snapshot.conversations.Exists(c => c.id == condition.targetId && c.completed);
            default: return false;
        }
    }
    public static bool IsActive(FakebookConversation conversation, Snapshot snapshot)
        => conversation != null && (snapshot.activatedConversations.Contains(conversation.id) || Matches(conversation.activateWhen, snapshot));
    public static bool IsPublished(FakebookPost post, Snapshot snapshot)
        => post != null && (snapshot.publishedPosts.Contains(post.id) || Matches(post.revealWhen, snapshot));
    public static void Synchronize(FakebookContent content)
    {
        var snapshot = Read();
        bool changed = false;
        foreach (var c in content.conversations)
        {
            if (IsActive(c, snapshot) && !snapshot.activatedConversations.Contains(c.id))
            { snapshot.activatedConversations.Add(c.id); changed = true; }
            // Authored conversations can be shortened while old saves still
            // contain a draft or delivered IDs from the removed continuation.
            var state = snapshot.conversations.Find(s => s.id == c?.id);
            if (c == null || state == null || !IsActive(c, snapshot) || Pending(c, state) != null) continue;
            if (!state.completed || !string.IsNullOrEmpty(state.draftMessageId) || state.draftElements != 0)
            {
                state.completed = true;
                state.draftMessageId = string.Empty;
                state.draftElements = 0;
                changed = true;
            }
        }
        foreach (var p in content.posts)
            if (IsPublished(p, snapshot) && !snapshot.publishedPosts.Contains(p.id))
            { snapshot.publishedPosts.Add(p.id); changed = true; }
        if (changed) Write(snapshot);
    }
    public static bool ClaimAutoOpen(FakebookConversation conversation)
    {
        var snapshot = Read();
        if (!IsActive(conversation, snapshot) || snapshot.openedEvents.Contains(conversation.id)) return false;
        snapshot.openedEvents.Add(conversation.id);
        Write(snapshot);
        return true;
    }
    public static string Draft(FakebookMessage message, ConversationState state)
    {
        if (message == null || state.draftMessageId != message.id) return string.Empty;
        string value = message.body.Resolve();
        int[] elements = StringInfo.ParseCombiningCharacters(value);
        int count = Mathf.Clamp(state.draftElements, 0, elements.Length);
        return count == elements.Length ? value : value.Substring(0, elements[count]);
    }
    public static bool Ready(FakebookMessage message, ConversationState state)
        => message != null && message.fromPlayer
            && (message.body.Resolve().Length == 0 || Draft(message, state) == message.body.Resolve());
    public static bool Type(FakebookConversation conversation, int elements)
    {
        var snapshot = Read();
        var state = snapshot.Conversation(conversation.id);
        var next = Next(conversation, state, snapshot);
        if (next == null || !next.fromPlayer || elements <= 0) return false;
        if (state.draftMessageId != next.id) state.draftElements = 0;
        state.draftMessageId = next.id;
        state.draftElements = Mathf.Min(state.draftElements + elements,
            StringInfo.ParseCombiningCharacters(next.body.Resolve()).Length);
        Write(snapshot);
        return true;
    }
    public static bool Deliver(FakebookConversation conversation, string expectedId, bool player)
    {
        var snapshot = Read();
        var state = snapshot.Conversation(conversation.id);
        var next = Next(conversation, state, snapshot);
        if (next == null || next.id != expectedId || next.fromPlayer != player) return false;
        if (player && !Ready(next, state)) return false;
        state.delivered.Add(next.id);
        if (!player)
        {
            if (state.unread == null) state.unread = new List<string>();
            state.unread.Add(next.id);
        }
        state.draftMessageId = string.Empty;
        state.draftElements = 0;
        state.scroll = 0f;
        state.completed = Pending(conversation, state) == null;
        Write(snapshot);
        return true;
    }
    public static bool HasUnread(FakebookConversation conversation, ConversationState state)
        => state.unread != null && state.unread.Exists(id => state.delivered.Contains(id)
            && conversation.messages.Exists(m => m != null && !m.fromPlayer && m.id == id));

    public static void MarkRead(string conversationId)
    {
        var snapshot = Read();
        var state = snapshot.Conversation(conversationId);
        if (state.unread == null || state.unread.Count == 0) return;
        state.unread.Clear();
        Write(snapshot);
    }

    public static void MarkViewed(string profileId, IEnumerable<string> posts)
    {
        var snapshot = Read();
        bool changed = false;
        if (!string.IsNullOrEmpty(profileId) && !snapshot.viewedProfiles.Contains(profileId))
        { snapshot.viewedProfiles.Add(profileId); changed = true; }
        if (posts != null)
            foreach (string id in posts)
                if (!snapshot.viewedPosts.Contains(id)) { snapshot.viewedPosts.Add(id); changed = true; }
        if (changed) Write(snapshot);
    }
    public static void SaveConversationScroll(string id, float scroll)
    {
        var snapshot = Read();
        var state = snapshot.Conversation(id);
        if (Mathf.Abs(state.scroll - scroll) < 0.001f) return;
        state.scroll = scroll;
        Write(snapshot);
    }
    private static void Write(Snapshot snapshot)
        => WebsiteSessionState.SetString(Site, StateKey, JsonUtility.ToJson(snapshot));
}
