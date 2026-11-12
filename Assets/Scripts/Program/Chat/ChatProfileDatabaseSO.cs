using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Program/Chat Profile Database")]
public sealed class ChatProfileDatabaseSO : ScriptableObject
{
    [SerializeField] private List<ChatProfileSO> profiles = new List<ChatProfileSO>();
    [SerializeField] private List<ChatFriendAddScenarioRule> friendAddScenarioRules = new List<ChatFriendAddScenarioRule>();

    public IReadOnlyList<ChatProfileSO> Profiles => profiles;
    public IReadOnlyList<ChatFriendAddScenarioRule> FriendAddScenarioRules => friendAddScenarioRules;

    public bool TryFindByFriendId(string input, out ChatProfileSO profile)
    {
        profile = null;

        if (string.IsNullOrWhiteSpace(input) || profiles == null)
            return false;

        string normalizedInput = input.Trim();
        for (int i = 0; i < profiles.Count; i++)
        {
            ChatProfileSO candidate = profiles[i];
            if (candidate == null || string.IsNullOrWhiteSpace(candidate.FriendId))
                continue;

            if (string.Equals(candidate.FriendId.Trim(), normalizedInput, StringComparison.OrdinalIgnoreCase))
            {
                profile = candidate;
                return true;
            }
        }

        return false;
    }

    public bool TryGetFriendAddScenarioRule(ChatProfileSO profile, out ChatFriendAddScenarioRule rule)
    {
        rule = null;

        if (profile == null || friendAddScenarioRules == null)
            return false;

        for (int i = 0; i < friendAddScenarioRules.Count; i++)
        {
            ChatFriendAddScenarioRule candidate = friendAddScenarioRules[i];
            if (candidate == null || !candidate.IsValid || !candidate.Matches(profile))
                continue;

            rule = candidate;
            return true;
        }

        return false;
    }
}

[Serializable]
public sealed class ChatFriendAddScenarioRule
{
    [SerializeField] private ChatProfileSO profile;
    [SerializeField] private ChatScenarioSO scenario;

    public ChatProfileSO Profile => profile;
    public ChatScenarioSO Scenario => scenario;
    public bool IsValid => profile != null && scenario != null;

    public bool Matches(ChatProfileSO target)
    {
        if (profile == null || target == null)
            return false;

        if (profile == target)
            return true;

        string profileKey = ChatRuntime.GetProfileKey(profile);
        string targetKey = ChatRuntime.GetProfileKey(target);
        return !string.IsNullOrEmpty(profileKey)
            && string.Equals(profileKey, targetKey, StringComparison.Ordinal);
    }
}
