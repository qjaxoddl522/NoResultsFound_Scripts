using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public sealed class PlayerProgressMetaSaveData
{
    public int version = 6;
    public bool officialPageFirstVisitRecorded;
    public float officialPageFirstVisitPlaytimeSeconds;
    public string officialPageFirstVisitRecordedAtUtc = string.Empty;
    public bool communitySiteFirstVisitRecorded;
    public float communitySiteFirstVisitPlaytimeSeconds;
    public string communitySiteFirstVisitRecordedAtUtc = string.Empty;
    public bool hasSettings;
    public SettingsWindowController.SettingsSnapshot settings;
    public string localeCode = string.Empty;
    public bool hasSelectedLocale;
    public List<OrgChartGlobalLogSaveData> orgChartLogs = new List<OrgChartGlobalLogSaveData>();
    public AchievementProgressSaveData achievementProgress = new AchievementProgressSaveData();
}

[Serializable]
public sealed class AchievementProgressSaveData
{
    public int searchCount;
    public List<string> viewedCommunityPostIds = new List<string>();
    // Version 5 compatibility only. Any existing entry migrates to ACH_MUSIC_ALL.
    public List<string> completedMusicTrackIds = new List<string>();
    public List<string> locallyUnlockedAchievementIds = new List<string>();
}

[Serializable]
public sealed class OrgChartGlobalLogSaveData
{
    public string boardSaveId = string.Empty;
    public int submitCount;
    public bool completionLogSent;
}

public static class PlayerProgressMetaSaveService
{
    private const string SaveFileName = "player_progress_meta.json";

    private static readonly HashSet<int> sessionCollectedEndingNumbers = new HashSet<int>();
    private static PlayerProgressMetaSaveData cachedData;
    private static bool loaded;
    private static bool sessionChatRequestDeliveryUsbRecorded;
    private static float sessionChatRequestDeliveryUsbPlaytimeSeconds;

    public static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

    public static PlayerProgressMetaSaveData Data
    {
        get
        {
            EnsureLoaded();
            return cachedData;
        }
    }

    public static bool HasOfficialPageFirstVisitRecorded =>
        Data != null && Data.officialPageFirstVisitRecorded;

    public static bool HasCommunitySiteFirstVisitRecorded =>
        Data != null && Data.communitySiteFirstVisitRecorded;

    public static bool HasChatRequestDeliveryUsbRecorded =>
        sessionChatRequestDeliveryUsbRecorded;

    public static float ChatRequestDeliveryUsbPlaytimeSeconds =>
        sessionChatRequestDeliveryUsbPlaytimeSeconds;

    public static bool TryRecordOfficialPageFirstVisit(float playtimeSeconds)
    {
        EnsureLoaded();

        if (cachedData.officialPageFirstVisitRecorded)
            return false;

        cachedData.officialPageFirstVisitRecorded = true;
        cachedData.officialPageFirstVisitPlaytimeSeconds = Mathf.Max(0f, playtimeSeconds);
        cachedData.officialPageFirstVisitRecordedAtUtc = DateTime.UtcNow.ToString("o");
        Save();
        return true;
    }

    public static bool TryRecordCommunitySiteFirstVisit(float playtimeSeconds)
    {
        EnsureLoaded();

        if (cachedData.communitySiteFirstVisitRecorded)
            return false;

        cachedData.communitySiteFirstVisitRecorded = true;
        cachedData.communitySiteFirstVisitPlaytimeSeconds = Mathf.Max(0f, playtimeSeconds);
        cachedData.communitySiteFirstVisitRecordedAtUtc = DateTime.UtcNow.ToString("o");
        Save();
        return true;
    }

    public static bool TryRecordChatRequestDeliveryUsb(float playtimeSeconds)
    {
        if (sessionChatRequestDeliveryUsbRecorded)
            return false;

        sessionChatRequestDeliveryUsbRecorded = true;
        sessionChatRequestDeliveryUsbPlaytimeSeconds = Mathf.Max(0f, playtimeSeconds);
        return true;
    }

    public static bool IsEndingCollected(int endingNumber)
    {
        return endingNumber > 0 && sessionCollectedEndingNumbers.Contains(endingNumber);
    }

    public static bool MarkEndingCollected(int endingNumber)
    {
        if (endingNumber <= 0)
            return false;

        return sessionCollectedEndingNumbers.Add(endingNumber);
    }

    public static bool ClearEndingCollected(int endingNumber)
    {
        return sessionCollectedEndingNumbers.Remove(endingNumber);
    }

    public static int ClearEndingCollectedRange(int minEndingNumber, int maxEndingNumber)
    {
        if (minEndingNumber > maxEndingNumber)
        {
            int swap = minEndingNumber;
            minEndingNumber = maxEndingNumber;
            maxEndingNumber = swap;
        }

        int removed = sessionCollectedEndingNumbers.RemoveWhere(
            number => number >= minEndingNumber && number <= maxEndingNumber);
        return removed;
    }

    public static bool TryGetSettings(out SettingsWindowController.SettingsSnapshot settings)
    {
        EnsureLoaded();
        settings = cachedData.settings;
        return cachedData.hasSettings;
    }

    public static string GetSavedLocaleCode()
    {
        EnsureLoaded();
        return cachedData.localeCode ?? string.Empty;
    }

    public static bool HasSelectedLocale()
    {
        EnsureLoaded();
        return cachedData.hasSelectedLocale
            && !string.IsNullOrWhiteSpace(cachedData.localeCode);
    }

    public static void SaveSettings(SettingsWindowController.SettingsSnapshot settings)
    {
        EnsureLoaded();
        cachedData.hasSettings = true;
        cachedData.settings = settings;
        Save();
    }

    public static void SaveLocaleCode(string localeCode)
    {
        EnsureLoaded();
        cachedData.localeCode = localeCode != null ? localeCode.Trim() : string.Empty;
        cachedData.hasSelectedLocale = !string.IsNullOrEmpty(cachedData.localeCode);
        Save();
    }

    public static bool ClearSavedSettings()
    {
        EnsureLoaded();
        if (!cachedData.hasSettings
            && string.IsNullOrEmpty(cachedData.localeCode)
            && !cachedData.hasSelectedLocale)
            return false;

        cachedData.hasSettings = false;
        cachedData.settings = default;
        cachedData.localeCode = string.Empty;
        cachedData.hasSelectedLocale = false;
        return Save();
    }

    public static bool DeleteMetaSave()
    {
        string[] paths =
        {
            SavePath,
            SavePath + ".tmp",
            SavePath + ".bak"
        };

        bool deletedAll = true;
        for (int i = 0; i < paths.Length; i++)
        {
            if (!File.Exists(paths[i]))
                continue;

            try
            {
                File.Delete(paths[i]);
            }
            catch (Exception exception)
            {
                deletedAll = false;
                Debug.LogWarning(
                    $"{nameof(PlayerProgressMetaSaveService)} failed to delete meta save at "
                    + $"'{paths[i]}': {exception.Message}");
            }
        }

        cachedData = null;
        loaded = false;
        sessionCollectedEndingNumbers.Clear();
        sessionChatRequestDeliveryUsbRecorded = false;
        sessionChatRequestDeliveryUsbPlaytimeSeconds = 0f;
        return deletedAll;
    }

    public static int IncrementOrgChartSubmitCount(string boardSaveId)
    {
        OrgChartGlobalLogSaveData state = GetOrCreateOrgChartState(boardSaveId);
        state.submitCount = Mathf.Max(0, state.submitCount) + 1;
        Save();
        return state.submitCount;
    }

    public static bool HasOrgChartCompletionLogged(string boardSaveId)
    {
        OrgChartGlobalLogSaveData state = FindOrgChartState(boardSaveId);
        return state != null && state.completionLogSent;
    }

    public static bool TryMarkOrgChartCompletionLogged(string boardSaveId)
    {
        OrgChartGlobalLogSaveData state = GetOrCreateOrgChartState(boardSaveId);
        if (state.completionLogSent)
            return false;

        state.completionLogSent = true;
        Save();
        return true;
    }

    public static AchievementProgressSaveData GetAchievementProgress()
    {
        EnsureLoaded();
        NormalizeAchievementProgress(cachedData.achievementProgress);
        return cachedData.achievementProgress;
    }

    public static bool SaveAchievementProgress()
    {
        EnsureLoaded();
        return Save();
    }

    private static void EnsureLoaded()
    {
        if (loaded)
            return;

        loaded = true;
        cachedData = Load();
    }

    private static PlayerProgressMetaSaveData Load()
    {
        if (!File.Exists(SavePath))
            return new PlayerProgressMetaSaveData();

        try
        {
            string json = File.ReadAllText(SavePath);
            PlayerProgressMetaSaveData data = JsonUtility.FromJson<PlayerProgressMetaSaveData>(json);
            Normalize(data);
            return data ?? new PlayerProgressMetaSaveData();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(PlayerProgressMetaSaveService)} failed to read meta save: {exception.Message}");
            return new PlayerProgressMetaSaveData();
        }
    }

    private static bool Save()
    {
        string temporaryPath = SavePath + ".tmp";
        string backupPath = SavePath + ".bak";
        try
        {
            Normalize(cachedData);
            cachedData.version = 6;
            Directory.CreateDirectory(Application.persistentDataPath);
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(cachedData, true));

            if (File.Exists(SavePath))
            {
                try
                {
                    if (File.Exists(backupPath))
                        File.Delete(backupPath);

                    File.Replace(temporaryPath, SavePath, backupPath, true);
                    if (File.Exists(backupPath))
                        File.Delete(backupPath);
                }
                catch (Exception exception) when (
                    exception is PlatformNotSupportedException
                    || exception is IOException
                    || exception is UnauthorizedAccessException)
                {
                    // File.Replace is not supported consistently on every Unity
                    // runtime/filesystem. The fully-written temp file is still a
                    // safe source for the fallback copy.
                    File.Copy(temporaryPath, SavePath, true);
                    File.Delete(temporaryPath);
                }
            }
            else
            {
                File.Move(temporaryPath, SavePath);
            }

            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(PlayerProgressMetaSaveService)} failed to write meta save: {exception.Message}");
            TryDeleteTemporaryFile(temporaryPath);
            return false;
        }
    }

    private static OrgChartGlobalLogSaveData GetOrCreateOrgChartState(string boardSaveId)
    {
        EnsureLoaded();
        string normalized = NormalizeId(boardSaveId);
        OrgChartGlobalLogSaveData state = FindOrgChartState(normalized);
        if (state != null)
            return state;

        state = new OrgChartGlobalLogSaveData { boardSaveId = normalized };
        cachedData.orgChartLogs.Add(state);
        return state;
    }

    private static OrgChartGlobalLogSaveData FindOrgChartState(string boardSaveId)
    {
        EnsureLoaded();
        string normalized = NormalizeId(boardSaveId);
        for (int i = 0; i < cachedData.orgChartLogs.Count; i++)
        {
            OrgChartGlobalLogSaveData state = cachedData.orgChartLogs[i];
            if (state != null && string.Equals(NormalizeId(state.boardSaveId), normalized, StringComparison.OrdinalIgnoreCase))
                return state;
        }

        return null;
    }

    private static void Normalize(PlayerProgressMetaSaveData data)
    {
        if (data == null)
            return;

        if (data.version < 5 && !string.IsNullOrWhiteSpace(data.localeCode))
            data.hasSelectedLocale = true;

        data.achievementProgress ??= new AchievementProgressSaveData();
        if (data.version < 6 && data.achievementProgress.completedMusicTrackIds != null
            && data.achievementProgress.completedMusicTrackIds.Count > 0)
        {
            data.achievementProgress.locallyUnlockedAchievementIds ??= new List<string>();
            if (!data.achievementProgress.locallyUnlockedAchievementIds.Contains(AchievementApiNames.MusicAll))
                data.achievementProgress.locallyUnlockedAchievementIds.Add(AchievementApiNames.MusicAll);
        }

        data.achievementProgress.completedMusicTrackIds = new List<string>();
        data.orgChartLogs ??= new List<OrgChartGlobalLogSaveData>();
        NormalizeAchievementProgress(data.achievementProgress);
    }

    private static void NormalizeAchievementProgress(AchievementProgressSaveData progress)
    {
        if (progress == null)
            return;

        progress.searchCount = Mathf.Max(0, progress.searchCount);
        progress.viewedCommunityPostIds = NormalizeStringList(progress.viewedCommunityPostIds);
        progress.locallyUnlockedAchievementIds = NormalizeStringList(progress.locallyUnlockedAchievementIds);
    }

    private static List<string> NormalizeStringList(List<string> values)
    {
        var normalized = new List<string>();
        var unique = new HashSet<string>(StringComparer.Ordinal);
        if (values == null)
            return normalized;

        for (int i = 0; i < values.Count; i++)
        {
            string value = values[i] != null ? values[i].Trim() : string.Empty;
            if (!string.IsNullOrEmpty(value) && unique.Add(value))
                normalized.Add(value);
        }

        return normalized;
    }

    private static void TryDeleteTemporaryFile(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Preserve the original write failure; a stale temp file is harmless.
        }
    }

    private static string NormalizeId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "default" : value.Trim();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        cachedData = null;
        loaded = false;
        sessionCollectedEndingNumbers.Clear();
        sessionChatRequestDeliveryUsbRecorded = false;
        sessionChatRequestDeliveryUsbPlaytimeSeconds = 0f;
    }
}
