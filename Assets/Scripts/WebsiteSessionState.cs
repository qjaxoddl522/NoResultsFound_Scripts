using System;
using System.Collections.Generic;
using UnityEngine;

public static class WebsiteSessionState
{
    public const string VisitedKey = WebCookieStore.VisitedStateKey;

    private static Action<string, string> changed;

    public static event Action<string, string> Changed
    {
        add
        {
            if (changed == null)
                WebRuntime.Changed += HandleWebRuntimeChanged;

            changed += value;
        }
        remove
        {
            changed -= value;

            if (changed == null)
                WebRuntime.Changed -= HandleWebRuntimeChanged;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        changed = null;
    }

    public static string NormalizeSiteKey(string siteKey)
    {
        return WebRuntime.NormalizeSiteKey(siteKey);
    }

    public static bool HasKey(string siteKey, string stateKey)
    {
        return IsVisitedKey(stateKey)
            ? WebRuntime.Cookies.HasVisited(siteKey)
            : WebRuntime.Server.HasKey(siteKey, stateKey);
    }

    public static bool GetBool(string siteKey, string stateKey, bool defaultValue = false)
    {
        if (IsVisitedKey(stateKey))
            return WebRuntime.Cookies.HasVisited(siteKey);

        return WebRuntime.Server.GetBool(siteKey, stateKey, defaultValue);
    }

    public static int GetInt(string siteKey, string stateKey, int defaultValue = 0)
    {
        return WebRuntime.Server.GetInt(siteKey, stateKey, defaultValue);
    }

    public static string GetString(string siteKey, string stateKey, string defaultValue = "")
    {
        return WebRuntime.Server.GetValue(siteKey, stateKey, defaultValue);
    }

    public static void SetBool(string siteKey, string stateKey, bool value)
    {
        if (IsVisitedKey(stateKey))
        {
            if (value)
                WebRuntime.Cookies.MarkVisited(siteKey);

            return;
        }

        WebRuntime.Server.SetValue(siteKey, stateKey, value.ToString());
    }

    public static void SetInt(string siteKey, string stateKey, int value)
    {
        WebRuntime.Server.SetValue(siteKey, stateKey, value.ToString());
    }

    public static void SetString(string siteKey, string stateKey, string value)
    {
        WebRuntime.Server.SetValue(siteKey, stateKey, value ?? string.Empty);
    }

    public static void MarkVisited(string siteKey)
    {
        WebRuntime.Cookies.MarkVisited(siteKey);
    }

    public static bool HasVisited(string siteKey)
    {
        return WebRuntime.Cookies.HasVisited(siteKey);
    }

    public static bool TryClaim(string siteKey, string claimKey)
    {
        return WebRuntime.Server.TryClaim(siteKey, claimKey);
    }

    public static void ReleaseClaim(string siteKey, string claimKey)
    {
        WebRuntime.Server.ReleaseClaim(siteKey, claimKey);
    }

    public static void ClearSite(string siteKey)
    {
        WebRuntime.Cookies.ClearSite(siteKey);
        WebRuntime.Server.ClearSite(siteKey);
    }

    public static void ClearAll()
    {
        WebRuntime.ClearAll();
    }

    private static bool IsVisitedKey(string stateKey)
    {
        return string.Equals(stateKey, VisitedKey, StringComparison.Ordinal);
    }

    private static void HandleWebRuntimeChanged(WebRuntimeChange change)
    {
        changed?.Invoke(change != null ? change.SiteKey : string.Empty, change != null ? change.StateKey : string.Empty);
    }
}

public static class WebsiteNoteState
{
    public static string ReceivedKey(string noteId) => WebRuntime.Server.ReceivedNoteKey(noteId);
    public static string ReadKey(string noteId) => WebRuntime.Server.ReadNoteKey(noteId);

    public static void MarkReceived(string siteKey, string noteId)
    {
        WebRuntime.Server.MarkNoteReceived(siteKey, noteId);
    }

    public static void MarkRead(string siteKey, string noteId)
    {
        WebRuntime.Server.MarkNoteRead(siteKey, noteId);
    }

    public static bool IsReceived(string siteKey, string noteId)
    {
        return WebRuntime.Server.IsNoteReceived(siteKey, noteId);
    }

    public static bool IsRead(string siteKey, string noteId)
    {
        return WebRuntime.Server.IsNoteRead(siteKey, noteId);
    }

    public static bool HasUnread(string siteKey, IReadOnlyList<string> noteIds)
    {
        if (noteIds == null)
            return false;

        for (int i = 0; i < noteIds.Count; i++)
        {
            string noteId = noteIds[i];
            if (IsReceived(siteKey, noteId) && !IsRead(siteKey, noteId))
                return true;
        }

        return false;
    }
}
