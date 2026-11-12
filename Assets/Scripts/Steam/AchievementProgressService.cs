using System;
using System.Collections.Generic;
using UnityEngine;

public static class AchievementApiNames
{
    public const string Search10 = "ACH_SEARCH_10";
    public const string Search100 = "ACH_SEARCH_100";
    public const string Community80 = "ACH_COMMUNITY_80";
    public const string OrgChartComplete = "ACH_ORG_CHART_COMPLETE";
    public const string EndingSeal = "ACH_ENDING_SEAL";
    public const string EndingDisclosure = "ACH_ENDING_DISCLOSURE";
    public const string Dodge1000 = "ACH_DODGE_1000";
    public const string MusicAll = "ACH_MUSIC_ALL";
    public const string Memo100 = "ACH_MEMO_100";

    public static readonly IReadOnlyList<string> All = new[]
    {
        Search10,
        Search100,
        Community80,
        OrgChartComplete,
        EndingSeal,
        EndingDisclosure,
        Dodge1000,
        MusicAll,
        Memo100
    };

    public static bool IsKnown(string achievementApiName)
    {
        if (string.IsNullOrWhiteSpace(achievementApiName))
            return false;

        for (int i = 0; i < All.Count; i++)
        {
            if (string.Equals(All[i], achievementApiName.Trim(), StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}

public static class AchievementRules
{
    public const int CommunityPercentRequired = 80;
    public const int DodgeScoreRequired = 500;
    public const int MemoCharacterCountRequired = 100;

    public static int GetCommunityRequiredCount(int eligibleCount)
    {
        if (eligibleCount <= 0)
            return 0;

        return Mathf.CeilToInt(eligibleCount * CommunityPercentRequired / 100f);
    }

    public static bool HasCommunityThreshold(int viewedCount, int eligibleCount)
    {
        return eligibleCount > 0
            && Mathf.Max(0, viewedCount) >= GetCommunityRequiredCount(eligibleCount);
    }

    public static bool HasMemoThreshold(string description)
    {
        return (description ?? string.Empty).Trim().Length >= MemoCharacterCountRequired;
    }
}

/// <summary>
/// Account-wide, Steam-independent achievement progress. Steam is only a mirror of
/// the durable state maintained here, so an offline unlock can be synchronized later.
/// </summary>
public static class AchievementProgressService
{
    private static readonly HashSet<string> viewedCommunityPostIds =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> unlockedAchievementIds =
        new HashSet<string>(StringComparer.Ordinal);
    private static readonly HashSet<string> eligibleCommunityPostIds =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static AchievementProgressSaveData progress;
    private static bool loaded;

    public static event Action<string> AchievementUnlocked;

    public static int SearchCount
    {
        get
        {
            EnsureLoaded();
            return progress.searchCount;
        }
    }

    public static int ViewedCommunityPostCount
    {
        get
        {
            EnsureLoaded();
            return CountEligible(viewedCommunityPostIds, eligibleCommunityPostIds);
        }
    }

    public static int EligibleCommunityPostCount => eligibleCommunityPostIds.Count;

    public static IReadOnlyCollection<string> LocallyUnlockedAchievementIds
    {
        get
        {
            EnsureLoaded();
            return unlockedAchievementIds;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeCache()
    {
        progress = null;
        loaded = false;
        viewedCommunityPostIds.Clear();
        unlockedAchievementIds.Clear();
        eligibleCommunityPostIds.Clear();
        AchievementUnlocked = null;
    }

    public static void ForgetLocalProgressAfterDataDeletion()
    {
        progress = null;
        loaded = false;
        viewedCommunityPostIds.Clear();
        unlockedAchievementIds.Clear();
    }

    public static void RegisterCommunityPosts(IReadOnlyList<PostDataSO> posts)
    {
        eligibleCommunityPostIds.Clear();
        if (posts != null)
        {
            for (int i = 0; i < posts.Count; i++)
            {
                PostDataSO post = posts[i];
                if (post == null || !post.AchievementEligible || post.PostNumber <= 0)
                    continue;

                string id = ResolvePostId(post);
                if (!string.IsNullOrEmpty(id))
                    eligibleCommunityPostIds.Add(id);
            }
        }

        EvaluateCommunityCatalogAchievement();
    }

    public static void ReportSearchPerformed(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return;

        EnsureLoaded();
        progress.searchCount = Mathf.Max(0, progress.searchCount) + 1;
        var unlocked = new List<string>(2);
        EvaluateSearchAchievements(unlocked);
        Commit(true, unlocked);
    }

    public static void ReportCommunityPostViewed(string postId)
    {
        postId = NormalizeId(postId);
        if (string.IsNullOrEmpty(postId))
            return;

        EnsureLoaded();
        bool changed = viewedCommunityPostIds.Add(postId);
        var unlocked = new List<string>(1);
        EvaluateCommunityAchievement(unlocked);
        Commit(changed, unlocked);
    }

    public static void ReportOrgChartCompleted(bool debugAutofillUsed)
    {
        UnlockAndCommit(AchievementApiNames.OrgChartComplete);
    }

    public static void ReportEndingCompleted(int endingNumber)
    {
        if (endingNumber == 8)
            UnlockAndCommit(AchievementApiNames.EndingSeal);
        else if (endingNumber == 9)
            UnlockAndCommit(AchievementApiNames.EndingDisclosure);
    }

    public static void ReportDodgeScore(int score)
    {
        var unlocked = new List<string>(1);
        EnsureLoaded();
        if (score >= AchievementRules.DodgeScoreRequired)
            UnlockInternal(AchievementApiNames.Dodge1000, unlocked);
        Commit(false, unlocked);
    }

    public static void ReportMusicTrackCompleted()
    {
        UnlockAndCommit(AchievementApiNames.MusicAll);
    }

    public static void ReportMemoText(string description)
    {
        if (AchievementRules.HasMemoThreshold(description))
            UnlockAndCommit(AchievementApiNames.Memo100);
    }

    public static bool IsLocallyUnlocked(string achievementApiName)
    {
        EnsureLoaded();
        return !string.IsNullOrWhiteSpace(achievementApiName)
            && unlockedAchievementIds.Contains(achievementApiName.Trim());
    }

    public static void ReconcileCommunityReadState(
        IReadOnlyList<PostDataSO> posts,
        string siteAddress,
        string accountId)
    {
        if (posts == null
            || string.IsNullOrWhiteSpace(siteAddress)
            || string.IsNullOrWhiteSpace(accountId))
        {
            return;
        }

        EnsureLoaded();
        bool changed = false;
        for (int i = 0; i < posts.Count; i++)
        {
            PostDataSO post = posts[i];
            if (post == null || !post.AchievementEligible || post.PostNumber <= 0)
                continue;

            string legacyItemId = $"post:{post.PostNumber:000}";
            if (WebRuntime.Server.IsAccountItemRead(siteAddress, accountId, legacyItemId))
                changed |= viewedCommunityPostIds.Add(ResolvePostId(post));
        }

        var unlocked = new List<string>(1);
        EvaluateCommunityAchievement(unlocked);
        Commit(changed, unlocked);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static void UnlockForDevelopment(string achievementApiName)
    {
        if (!AchievementApiNames.IsKnown(achievementApiName))
            return;

        UnlockAndCommit(achievementApiName);
    }

    public static string GetDevelopmentSummary()
    {
        EnsureLoaded();
        return $"Search: {progress.searchCount}\n"
            + $"Community: {ViewedCommunityPostCount}/{EligibleCommunityPostCount}\n"
            + $"Music: {(unlockedAchievementIds.Contains(AchievementApiNames.MusicAll) ? "Complete" : "Incomplete")}\n"
            + $"Unlocked: {unlockedAchievementIds.Count}/{AchievementApiNames.All.Count}";
    }

    public static bool ResetLocalProgressForDevelopment()
    {
        EnsureLoaded();
        progress.searchCount = 0;
        viewedCommunityPostIds.Clear();
        unlockedAchievementIds.Clear();
        return Persist();
    }
#endif

    private static void EvaluateCommunityCatalogAchievement()
    {
        EnsureLoaded();
        var unlocked = new List<string>(1);
        EvaluateCommunityAchievement(unlocked);
        Commit(false, unlocked);
    }

    private static void EvaluateSearchAchievements(List<string> unlocked)
    {
        if (progress.searchCount >= 10)
            UnlockInternal(AchievementApiNames.Search10, unlocked);
        if (progress.searchCount >= 100)
            UnlockInternal(AchievementApiNames.Search100, unlocked);
    }

    private static void EvaluateCommunityAchievement(List<string> unlocked)
    {
        int total = eligibleCommunityPostIds.Count;
        int viewed = CountEligible(viewedCommunityPostIds, eligibleCommunityPostIds);
        if (AchievementRules.HasCommunityThreshold(viewed, total))
        {
            UnlockInternal(AchievementApiNames.Community80, unlocked);
        }
    }

    private static void UnlockAndCommit(string achievementApiName)
    {
        EnsureLoaded();
        var unlocked = new List<string>(1);
        UnlockInternal(achievementApiName, unlocked);
        Commit(false, unlocked);
    }

    private static void UnlockInternal(string achievementApiName, List<string> unlocked)
    {
        if (string.IsNullOrWhiteSpace(achievementApiName))
            return;

        string normalized = achievementApiName.Trim();
        if (unlockedAchievementIds.Add(normalized))
            unlocked.Add(normalized);
    }

    private static void Commit(bool progressChanged, List<string> unlocked)
    {
        bool unlockedAny = unlocked != null && unlocked.Count > 0;
        if (!progressChanged && !unlockedAny)
            return;

        Persist();
        if (!unlockedAny)
            return;

        for (int i = 0; i < unlocked.Count; i++)
            AchievementUnlocked?.Invoke(unlocked[i]);
    }

    private static void EnsureLoaded()
    {
        if (loaded)
            return;

        loaded = true;
        progress = PlayerProgressMetaSaveService.GetAchievementProgress();
        LoadSet(progress.viewedCommunityPostIds, viewedCommunityPostIds);
        LoadSet(progress.locallyUnlockedAchievementIds, unlockedAchievementIds);
        unlockedAchievementIds.RemoveWhere(id => !AchievementApiNames.IsKnown(id));
    }

    private static bool Persist()
    {
        progress.viewedCommunityPostIds = ExportSet(viewedCommunityPostIds);
        progress.locallyUnlockedAchievementIds = ExportSet(unlockedAchievementIds);
        return PlayerProgressMetaSaveService.SaveAchievementProgress();
    }

    private static void LoadSet(IEnumerable<string> source, HashSet<string> target)
    {
        target.Clear();
        if (source == null)
            return;

        foreach (string value in source)
        {
            string normalized = NormalizeId(value);
            if (!string.IsNullOrEmpty(normalized))
                target.Add(normalized);
        }
    }

    private static List<string> ExportSet(HashSet<string> source)
    {
        var values = new List<string>(source);
        values.Sort(StringComparer.Ordinal);
        return values;
    }

    private static int CountEligible(HashSet<string> completed, HashSet<string> eligible)
    {
        if (completed.Count == 0 || eligible.Count == 0)
            return 0;

        int count = 0;
        foreach (string id in completed)
        {
            if (eligible.Contains(id))
                count++;
        }
        return count;
    }

    private static string ResolvePostId(PostDataSO post)
    {
        if (post == null)
            return string.Empty;

        return !string.IsNullOrWhiteSpace(post.PostId)
            ? post.PostId.Trim()
            : post.PostNumber > 0 ? $"post-{post.PostNumber:000}" : string.Empty;
    }

    private static string NormalizeId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
