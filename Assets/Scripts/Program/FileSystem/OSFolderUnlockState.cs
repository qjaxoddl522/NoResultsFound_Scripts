using System.Collections.Generic;
using UnityEngine;

public class OSFolderUnlockState : MonoBehaviour
{
    private static readonly HashSet<string> UnlockedLockIds = new HashSet<string>();

    public bool IsUnlocked(string lockId)
    {
        return IsFolderUnlocked(lockId);
    }

    public void MarkUnlocked(string lockId)
    {
        MarkFolderUnlocked(lockId);
    }

    public static bool IsFolderUnlocked(string lockId)
    {
        string normalizedLockId = NormalizeLockId(lockId);
        return !string.IsNullOrEmpty(normalizedLockId) && UnlockedLockIds.Contains(normalizedLockId);
    }

    public static void MarkFolderUnlocked(string lockId)
    {
        string normalizedLockId = NormalizeLockId(lockId);
        if (!string.IsNullOrEmpty(normalizedLockId))
            UnlockedLockIds.Add(normalizedLockId);
    }

    public static OSFolderUnlockSnapshot ExportSnapshot()
    {
        OSFolderUnlockSnapshot snapshot = new OSFolderUnlockSnapshot();
        snapshot.unlockedLockIds.AddRange(UnlockedLockIds);
        return snapshot;
    }

    public static void ImportSnapshot(OSFolderUnlockSnapshot snapshot)
    {
        UnlockedLockIds.Clear();
        if (snapshot == null || snapshot.unlockedLockIds == null)
            return;

        for (int i = 0; i < snapshot.unlockedLockIds.Count; i++)
        {
            string id = NormalizeLockId(snapshot.unlockedLockIds[i]);
            if (!string.IsNullOrEmpty(id))
                UnlockedLockIds.Add(id);
        }
    }

    public static void Clear()
    {
        UnlockedLockIds.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetUnlockedFolders()
    {
        UnlockedLockIds.Clear();
    }

    private static string NormalizeLockId(string lockId)
    {
        return string.IsNullOrWhiteSpace(lockId) ? string.Empty : lockId.Trim().ToLowerInvariant();
    }
}
