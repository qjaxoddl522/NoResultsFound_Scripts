using System;
using System.Collections.Generic;
using UnityEngine;

public enum TruthProgressRuleKind
{
    Add = 0,
    Floor = 1
}

public static class TruthProgressRuntime
{
    public const string OfficialSiteEnteredProgressId = "site.official_entered";
    public const string CommunityLoginSuccessProgressId = "site.community_login_success";
    public const string ChatBRequestSentSuccessProgressId = "chat.b_request_sent_success";
    public const string OrgChartPersonPrefix = "orgchart.person.";

    private const int MinPercent = 0;
    private const int MaxPercent = 100;
    private const int DefaultOfficialSiteEnteredProgressValue = 3;
    private const int DefaultCommunityLoginSuccessProgressValue = 9;
    private const int DefaultOrgChartPersonProgressValue = 8;
    private const int DefaultChatBRequestSentSuccessFloorValue = 61;
    private const string ConfigResourcePath = "TruthProgressConfig";

    private static readonly HashSet<string> completedProgressIds =
        new HashSet<string>(StringComparer.Ordinal);
    private static TruthProgressConfigSO cachedConfig;

    public static int CurrentPercent => CalculatePercent(completedProgressIds);

    public static bool Complete(string progressId)
    {
        string normalizedId = NormalizeProgressId(progressId);
        if (string.IsNullOrEmpty(normalizedId))
            return false;

        if (!TryGetRule(normalizedId, out TruthProgressRule _))
            return false;

        if (completedProgressIds.Contains(normalizedId))
            return false;

        CompletePrerequisites(normalizedId, new HashSet<string>(StringComparer.Ordinal));
        completedProgressIds.Add(normalizedId);

        return true;
    }

    private static void CompletePrerequisites(string progressId, HashSet<string> visitedIds)
    {
        string normalizedId = NormalizeProgressId(progressId);
        if (string.IsNullOrEmpty(normalizedId) || !visitedIds.Add(normalizedId))
            return;

        if (!TryGetRule(normalizedId, out TruthProgressRule rule) || rule.PrerequisiteIds == null)
            return;

        for (int i = 0; i < rule.PrerequisiteIds.Length; i++)
        {
            string prerequisiteId = NormalizeProgressId(rule.PrerequisiteIds[i]);
            if (string.IsNullOrEmpty(prerequisiteId) || completedProgressIds.Contains(prerequisiteId))
                continue;

            CompletePrerequisites(prerequisiteId, visitedIds);

            if (TryGetRule(prerequisiteId, out TruthProgressRule _))
                completedProgressIds.Add(prerequisiteId);
        }
    }

    public static bool HasCompleted(string progressId)
    {
        string normalizedId = NormalizeProgressId(progressId);
        return !string.IsNullOrEmpty(normalizedId) && completedProgressIds.Contains(normalizedId);
    }

    public static bool HasRule(string progressId)
    {
        string normalizedId = NormalizeProgressId(progressId);
        return !string.IsNullOrEmpty(normalizedId) && TryGetRule(normalizedId, out TruthProgressRule _);
    }

    public static TruthProgressSnapshot ExportSnapshot()
    {
        TruthProgressSnapshot snapshot = new TruthProgressSnapshot();
        foreach (string progressId in completedProgressIds)
            snapshot.completedProgressIds.Add(progressId);

        return snapshot;
    }

    public static void ImportSnapshot(TruthProgressSnapshot snapshot)
    {
        completedProgressIds.Clear();

        if (snapshot == null || snapshot.completedProgressIds == null)
            return;

        for (int i = 0; i < snapshot.completedProgressIds.Count; i++)
        {
            string normalizedId = NormalizeProgressId(snapshot.completedProgressIds[i]);
            if (!string.IsNullOrEmpty(normalizedId) && TryGetRule(normalizedId, out TruthProgressRule _))
                completedProgressIds.Add(normalizedId);
        }
    }

    public static void ResetForNewGame()
    {
        completedProgressIds.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        completedProgressIds.Clear();
        cachedConfig = null;
    }

    private static int CalculatePercent(IEnumerable<string> progressIds)
    {
        int addPercent = 0;
        int floorPercent = 0;

        foreach (string progressId in progressIds)
        {
            if (!TryGetRule(progressId, out TruthProgressRule rule))
                continue;

            if (rule.Kind == TruthProgressRuleKind.Add)
                addPercent += rule.Value;
            else if (rule.Kind == TruthProgressRuleKind.Floor)
                floorPercent = Mathf.Max(floorPercent, rule.Value);
        }

        return Mathf.Clamp(Mathf.Max(addPercent, floorPercent), MinPercent, MaxPercent);
    }

    private static bool TryGetRule(string progressId, out TruthProgressRule rule)
    {
        if (string.Equals(progressId, OfficialSiteEnteredProgressId, StringComparison.Ordinal))
        {
            rule = new TruthProgressRule(TruthProgressRuleKind.Add, OfficialSiteEnteredProgressValue);
            return true;
        }

        if (string.Equals(progressId, CommunityLoginSuccessProgressId, StringComparison.Ordinal))
        {
            rule = new TruthProgressRule(
                TruthProgressRuleKind.Add,
                CommunityLoginSuccessProgressValue,
                OfficialSiteEnteredProgressId);
            return true;
        }

        if (string.Equals(progressId, ChatBRequestSentSuccessProgressId, StringComparison.Ordinal))
        {
            rule = new TruthProgressRule(TruthProgressRuleKind.Floor, ChatBRequestSentSuccessFloorValue);
            return true;
        }

        if (progressId.StartsWith(OrgChartPersonPrefix, StringComparison.Ordinal)
            && progressId.Length > OrgChartPersonPrefix.Length)
        {
            rule = new TruthProgressRule(
                TruthProgressRuleKind.Add,
                OrgChartPersonProgressValue,
                CommunityLoginSuccessProgressId);
            return true;
        }

        rule = default;
        return false;
    }

    private static TruthProgressConfigSO Config
    {
        get
        {
            if (cachedConfig == null)
                cachedConfig = Resources.Load<TruthProgressConfigSO>(ConfigResourcePath);

            return cachedConfig;
        }
    }

    private static int OfficialSiteEnteredProgressValue =>
        Config != null ? Config.OfficialSiteEnteredPercent : DefaultOfficialSiteEnteredProgressValue;

    private static int CommunityLoginSuccessProgressValue =>
        Config != null ? Config.CommunityLoginSuccessPercent : DefaultCommunityLoginSuccessProgressValue;

    private static int OrgChartPersonProgressValue =>
        Config != null ? Config.OrgChartPersonPercent : DefaultOrgChartPersonProgressValue;

    private static int ChatBRequestSentSuccessFloorValue =>
        Config != null ? Config.ChatBRequestSentSuccessFloorPercent : DefaultChatBRequestSentSuccessFloorValue;

    private static string NormalizeProgressId(string progressId)
    {
        return string.IsNullOrWhiteSpace(progressId) ? string.Empty : progressId.Trim().ToLowerInvariant();
    }

    private readonly struct TruthProgressRule
    {
        public TruthProgressRule(TruthProgressRuleKind kind, int value, params string[] prerequisiteIds)
        {
            Kind = kind;
            Value = value;
            PrerequisiteIds = prerequisiteIds;
        }

        public TruthProgressRuleKind Kind { get; }
        public int Value { get; }
        public string[] PrerequisiteIds { get; }
    }
}
