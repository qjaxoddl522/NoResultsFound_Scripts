using System.Collections.Generic;
using UnityEngine;

public static class EmailSessionState
{
    private static readonly HashSet<string> readMailKeys = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionState()
    {
        Clear();
    }

    public static bool IsRead(string siteAddress, EmailMessageSO message)
    {
        if (message == null)
            return false;

        return !message.UnreadByDefault || readMailKeys.Contains(BuildKey(siteAddress, message.MailId));
    }

    public static void MarkRead(string siteAddress, EmailMessageSO message)
    {
        if (message == null)
            return;

        readMailKeys.Add(BuildKey(siteAddress, message.MailId));
    }

    public static void Clear()
    {
        readMailKeys.Clear();
    }

    public static EmailSessionSnapshot ExportSnapshot()
    {
        EmailSessionSnapshot snapshot = new EmailSessionSnapshot();
        snapshot.readMailKeys.AddRange(readMailKeys);
        return snapshot;
    }

    public static void ImportSnapshot(EmailSessionSnapshot snapshot)
    {
        readMailKeys.Clear();

        if (snapshot == null || snapshot.readMailKeys == null)
            return;

        for (int i = 0; i < snapshot.readMailKeys.Count; i++)
        {
            string key = snapshot.readMailKeys[i];
            if (!string.IsNullOrWhiteSpace(key))
                readMailKeys.Add(key);
        }
    }

    private static string BuildKey(string siteAddress, string mailId)
    {
        string normalizedSite = ProgramBrowserController.NormalizeAddress(siteAddress);
        string normalizedMailId = string.IsNullOrWhiteSpace(mailId) ? string.Empty : mailId.Trim().ToLowerInvariant();
        return $"{normalizedSite}:{normalizedMailId}";
    }
}
