using System;
using System.Collections.Generic;
using UnityEngine;

#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
using Steamworks;
#endif

public interface ISteamAchievementGateway
{
    bool TryGetAchievement(string achievementApiName, out bool achieved);
    bool TrySetAchievement(string achievementApiName);
    bool TryClearAchievement(string achievementApiName);
    bool TryStoreStats();
}

public enum SteamAchievementSyncResult
{
    NoChanges,
    StoreStarted,
    StoreRejected
}

public enum SteamAchievementResetResult
{
    StoreStarted,
    StoreRejected,
    ClearPartiallyRejected
}

public static class SteamAchievementSyncEngine
{
    public static SteamAchievementSyncResult Synchronize(
        ISteamAchievementGateway gateway,
        IReadOnlyList<string> achievementApiNames,
        Func<string, bool> isLocallyUnlocked,
        bool storePending,
        Action<string> achievementQueued = null)
    {
        if (gateway == null || achievementApiNames == null || isLocallyUnlocked == null)
            return SteamAchievementSyncResult.NoChanges;

        bool setAny = false;
        for (int i = 0; i < achievementApiNames.Count; i++)
        {
            string achievementApiName = achievementApiNames[i];
            if (!isLocallyUnlocked(achievementApiName)
                || !gateway.TryGetAchievement(achievementApiName, out bool achieved)
                || achieved
                || !gateway.TrySetAchievement(achievementApiName))
            {
                continue;
            }

            setAny = true;
            achievementQueued?.Invoke(achievementApiName);
        }

        if (!setAny && !storePending)
            return SteamAchievementSyncResult.NoChanges;

        return gateway.TryStoreStats()
            ? SteamAchievementSyncResult.StoreStarted
            : SteamAchievementSyncResult.StoreRejected;
    }
}

public static class SteamAchievementResetEngine
{
    public static SteamAchievementResetResult Reset(
        ISteamAchievementGateway gateway,
        IReadOnlyList<string> achievementApiNames,
        out int clearedCount,
        out int rejectedCount)
    {
        clearedCount = 0;
        rejectedCount = 0;
        if (gateway == null || achievementApiNames == null)
            return SteamAchievementResetResult.StoreRejected;

        for (int i = 0; i < achievementApiNames.Count; i++)
        {
            string achievementApiName = achievementApiNames[i];
            if (gateway.TryClearAchievement(achievementApiName))
                clearedCount++;
            else
                rejectedCount++;
        }

        if (!gateway.TryStoreStats())
            return SteamAchievementResetResult.StoreRejected;

        return rejectedCount == 0
            ? SteamAchievementResetResult.StoreStarted
            : SteamAchievementResetResult.ClearPartiallyRejected;
    }
}

public sealed class SteamworksAchievementGateway : ISteamAchievementGateway
{
    public bool TryGetAchievement(string achievementApiName, out bool achieved)
    {
#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
        return SteamUserStats.GetAchievement(achievementApiName, out achieved);
#else
        achieved = false;
        return false;
#endif
    }

    public bool TrySetAchievement(string achievementApiName)
    {
#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
        return SteamUserStats.SetAchievement(achievementApiName);
#else
        return false;
#endif
    }

    public bool TryClearAchievement(string achievementApiName)
    {
#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
        return SteamUserStats.ClearAchievement(achievementApiName);
#else
        return false;
#endif
    }

    public bool TryStoreStats()
    {
#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
        return SteamUserStats.StoreStats();
#else
        return false;
#endif
    }
}

[DisallowMultipleComponent]
public sealed class SteamAchievementService : MonoBehaviour
{
    private const float RetryIntervalSeconds = 5f;
    private const float StoreCallbackTimeoutSeconds = 15f;

    private float nextRetryAt;
    private float storeStartedAt;
    private bool storeInFlight;
    private bool storePending;
    private readonly ISteamAchievementGateway gateway = new SteamworksAchievementGateway();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static bool TryResetAllForDevelopment(out string result)
    {
        if (!AchievementProgressService.ResetLocalProgressForDevelopment())
        {
            result = "Local achievement progress changed in memory, but the meta save could not be written. Steam was not reset.";
            return false;
        }

        if (!SteamRuntimeService.IsInitialized || !SteamRuntimeService.AreUserStatsReady)
        {
            result = "Local achievement progress and meta save reset. Steam is unavailable, so Steam achievements were not reset.";
            return false;
        }

#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
        try
        {
            SteamAchievementResetResult resetResult = SteamAchievementResetEngine.Reset(
                new SteamworksAchievementGateway(),
                AchievementApiNames.All,
                out int clearedCount,
                out int rejectedCount);

            if (resetResult == SteamAchievementResetResult.StoreRejected)
            {
                result = $"Local achievement progress and meta save reset. Steam rejected StoreStats after clearing {clearedCount}/{AchievementApiNames.All.Count} achievements.";
                return false;
            }

            if (resetResult == SteamAchievementResetResult.ClearPartiallyRejected)
            {
                result = $"Local achievement progress and meta save reset. Steam reset submitted for {clearedCount}/{AchievementApiNames.All.Count}; {rejectedCount} API names were rejected.";
                return false;
            }

            result = $"Local achievement progress and meta save reset. Steam reset submitted for all {clearedCount} achievements.";
            return true;
        }
        catch (Exception exception)
        {
            result = $"Local achievement progress and meta save reset, but the Steam reset failed: {exception.Message}";
            return false;
        }
#else
        result = "Local achievement progress and meta save reset. Steamworks is unavailable for this build target.";
        return false;
#endif
    }
#endif

    private void OnEnable()
    {
        AchievementProgressService.AchievementUnlocked += HandleLocalAchievementUnlocked;
        SteamRuntimeService.RuntimeReady += RequestImmediateSynchronization;
        SteamRuntimeService.UserStatsAvailabilityChanged += HandleStatsAvailabilityChanged;
        SteamRuntimeService.UserStatsStored += HandleStatsStored;
        SteamRuntimeService.SynchronizationRequested += RequestImmediateSynchronization;
        RequestImmediateSynchronization();
    }

    private void OnDisable()
    {
        AchievementProgressService.AchievementUnlocked -= HandleLocalAchievementUnlocked;
        SteamRuntimeService.RuntimeReady -= RequestImmediateSynchronization;
        SteamRuntimeService.UserStatsAvailabilityChanged -= HandleStatsAvailabilityChanged;
        SteamRuntimeService.UserStatsStored -= HandleStatsStored;
        SteamRuntimeService.SynchronizationRequested -= RequestImmediateSynchronization;
    }

    private void Update()
    {
        if (storeInFlight
            && Time.unscaledTime - storeStartedAt >= StoreCallbackTimeoutSeconds)
        {
            storeInFlight = false;
            nextRetryAt = Time.unscaledTime;
        }

        if (storeInFlight || Time.unscaledTime < nextRetryAt)
            return;

        nextRetryAt = Time.unscaledTime + RetryIntervalSeconds;
        TrySynchronize();
    }

    private void HandleLocalAchievementUnlocked(string achievementApiName)
    {
        Debug.Log($"[Achievement] Unlocked locally: {achievementApiName}", this);
        RequestImmediateSynchronization();
    }

    private void HandleStatsAvailabilityChanged(bool available)
    {
        if (available)
            RequestImmediateSynchronization();
    }

    private void HandleStatsStored(bool success)
    {
        storeInFlight = false;
        if (success)
            storePending = false;

        nextRetryAt = success
            ? Time.unscaledTime + RetryIntervalSeconds
            : Time.unscaledTime;

        if (success)
            Debug.Log("[SteamAchievement] Pending achievements were stored successfully.", this);
    }

    private void RequestImmediateSynchronization()
    {
        nextRetryAt = 0f;
    }

    private void TrySynchronize()
    {
        if (!SteamRuntimeService.IsInitialized || !SteamRuntimeService.AreUserStatsReady)
            return;

#if STEAMWORKS_NET && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_EDITOR)
        try
        {
            SteamAchievementSyncResult result = SteamAchievementSyncEngine.Synchronize(
                gateway,
                AchievementApiNames.All,
                AchievementProgressService.IsLocallyUnlocked,
                storePending,
                achievementApiName =>
            {
                storePending = true;
                Debug.Log($"[SteamAchievement] Queued for Steam: {achievementApiName}", this);
            });

            if (result == SteamAchievementSyncResult.StoreRejected)
            {
                Debug.LogWarning("[SteamAchievement] StoreStats was rejected. It will be retried.", this);
                return;
            }

            if (result != SteamAchievementSyncResult.StoreStarted)
                return;

            storeInFlight = true;
            storeStartedAt = Time.unscaledTime;
        }
        catch (Exception exception)
        {
            storeInFlight = false;
            Debug.LogWarning(
                $"[SteamAchievement] Synchronization failed: {exception.Message}. It will be retried.",
                this);
        }
#endif
    }
}
