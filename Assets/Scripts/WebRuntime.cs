using System;
using System.Collections.Generic;
using UnityEngine;

public enum WebRuntimeStore
{
    All,
    Cookie,
    Server
}

[Serializable]
public sealed class WebRuntimeChange
{
    public WebRuntimeStore Store;
    public string SiteKey;
    public string StateKey;

    public WebRuntimeChange(WebRuntimeStore store, string siteKey, string stateKey)
    {
        Store = store;
        SiteKey = siteKey ?? string.Empty;
        StateKey = stateKey ?? string.Empty;
    }
}

public static class WebRuntime
{
    private static readonly WebCookieStore cookies = new WebCookieStore(NotifyCookieChanged);
    private static readonly WebServerState server = new WebServerState(NotifyServerChanged);

    public static event Action<WebRuntimeChange> Changed;

    public static WebCookieStore Cookies => cookies;
    public static WebServerState Server => server;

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

    public static string NormalizeSiteKey(string siteKey)
    {
        if (string.IsNullOrWhiteSpace(siteKey))
            return string.Empty;

        string normalized = siteKey.Trim().ToLowerInvariant();

        if (normalized.StartsWith("https://", StringComparison.Ordinal))
            normalized = normalized.Substring("https://".Length);
        else if (normalized.StartsWith("http://", StringComparison.Ordinal))
            normalized = normalized.Substring("http://".Length);

        return normalized.TrimEnd('/');
    }

    public static void ClearAll()
    {
        cookies.ClearAll(false);
        server.ClearAll(false);
        Changed?.Invoke(new WebRuntimeChange(WebRuntimeStore.All, string.Empty, string.Empty));
    }

    public static void ClearForEnding()
    {
        ClearAll();
    }

    private static void HandleAnyEndingStarted(int endingNumber)
    {
        ClearForEnding();
    }

    public static WebRuntimeSnapshot ExportSnapshot()
    {
        return new WebRuntimeSnapshot
        {
            cookies = cookies.ExportSnapshot(),
            server = server.ExportSnapshot()
        };
    }

    public static void ImportSnapshot(WebRuntimeSnapshot snapshot)
    {
        cookies.ImportSnapshot(snapshot != null ? snapshot.cookies : null, false);
        server.ImportSnapshot(snapshot != null ? snapshot.server : null, false);
        Changed?.Invoke(new WebRuntimeChange(WebRuntimeStore.All, string.Empty, string.Empty));
    }

    private static void NotifyCookieChanged(string siteKey, string stateKey)
    {
        Changed?.Invoke(new WebRuntimeChange(WebRuntimeStore.Cookie, siteKey, stateKey));
    }

    private static void NotifyServerChanged(string siteKey, string stateKey)
    {
        Changed?.Invoke(new WebRuntimeChange(WebRuntimeStore.Server, siteKey, stateKey));
    }
}

public sealed class WebCookieStore
{
    public const string VisitedStateKey = "site.visited";
    public const string BrowserFavoriteStateKey = "browser.favorite";
    public const string LoginStateKey = "cookie.login";

    private readonly Action<string, string> changed;
    private readonly HashSet<string> visitedSites = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<string> browserFavorites = new List<string>();
    private readonly HashSet<string> browserFavoriteSet = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> loggedInSites = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, string> loginAccounts =
        new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, string>> settings =
        new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

    public WebCookieStore(Action<string, string> changed)
    {
        this.changed = changed;
    }

    public bool HasVisited(string siteKey)
    {
        return visitedSites.Contains(WebRuntime.NormalizeSiteKey(siteKey));
    }

    public void MarkVisited(string siteKey)
    {
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        if (!string.IsNullOrEmpty(normalized) && visitedSites.Add(normalized))
            changed?.Invoke(normalized, VisitedStateKey);
    }

    public IReadOnlyList<string> GetBrowserFavorites()
    {
        return browserFavorites;
    }

    public bool IsBrowserFavorite(string address)
    {
        return browserFavoriteSet.Contains(WebRuntime.NormalizeSiteKey(address));
    }

    public bool AddBrowserFavorite(string address)
    {
        string normalized = WebRuntime.NormalizeSiteKey(address);
        if (string.IsNullOrEmpty(normalized) || !browserFavoriteSet.Add(normalized))
            return false;

        browserFavorites.Add(normalized);
        changed?.Invoke(normalized, BrowserFavoriteStateKey);
        return true;
    }

    public bool RemoveBrowserFavorite(string address)
    {
        string normalized = WebRuntime.NormalizeSiteKey(address);
        if (string.IsNullOrEmpty(normalized) || !browserFavoriteSet.Remove(normalized))
            return false;

        browserFavorites.Remove(normalized);
        changed?.Invoke(normalized, BrowserFavoriteStateKey);
        return true;
    }

    public bool IsLoggedIn(string siteKey)
    {
        return loggedInSites.Contains(WebRuntime.NormalizeSiteKey(siteKey));
    }

    public void SetLoginSession(string siteKey, bool isLoggedIn)
    {
        SetLoginSession(siteKey, string.Empty, isLoggedIn);
    }

    public void SetLoginSession(string siteKey, string accountId, bool isLoggedIn)
    {
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        if (string.IsNullOrEmpty(normalized))
            return;

        string normalizedAccount = NormalizeAccountId(accountId);
        bool changedValue;
        if (isLoggedIn)
        {
            changedValue = loggedInSites.Add(normalized);
            if (!string.IsNullOrEmpty(normalizedAccount))
            {
                changedValue |= !loginAccounts.TryGetValue(normalized, out string currentAccount)
                    || !string.Equals(currentAccount, normalizedAccount, StringComparison.Ordinal);
                loginAccounts[normalized] = normalizedAccount;
            }
        }
        else
        {
            changedValue = loggedInSites.Remove(normalized);
            changedValue |= loginAccounts.Remove(normalized);
        }

        if (changedValue)
            changed?.Invoke(normalized, LoginStateKey);
    }

    public string GetLoginAccount(string siteKey)
    {
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        return !string.IsNullOrEmpty(normalized) && loginAccounts.TryGetValue(normalized, out string accountId)
            ? accountId
            : string.Empty;
    }

    public string GetSetting(string siteKey, string key, string defaultValue = "")
    {
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        return IsValidKey(normalized, key)
            && settings.TryGetValue(normalized, out Dictionary<string, string> siteSettings)
            && siteSettings.TryGetValue(key, out string value)
                ? value
                : defaultValue;
    }

    public void SetSetting(string siteKey, string key, string value)
    {
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        if (!IsValidKey(normalized, key))
            return;

        if (!settings.TryGetValue(normalized, out Dictionary<string, string> siteSettings))
        {
            siteSettings = new Dictionary<string, string>(StringComparer.Ordinal);
            settings[normalized] = siteSettings;
        }

        value ??= string.Empty;
        if (siteSettings.TryGetValue(key, out string current) && string.Equals(current, value, StringComparison.Ordinal))
            return;

        siteSettings[key] = value;
        changed?.Invoke(normalized, key);
    }

    public void ClearSite(string siteKey)
    {
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        if (string.IsNullOrEmpty(normalized))
            return;

        bool changedAny = visitedSites.Remove(normalized);
        changedAny |= browserFavoriteSet.Remove(normalized);
        changedAny |= browserFavorites.Remove(normalized);
        changedAny |= loggedInSites.Remove(normalized);
        changedAny |= loginAccounts.Remove(normalized);
        changedAny |= settings.Remove(normalized);

        if (changedAny)
            changed?.Invoke(normalized, string.Empty);
    }

    public void ClearAll(bool notify = true)
    {
        visitedSites.Clear();
        browserFavorites.Clear();
        browserFavoriteSet.Clear();
        loggedInSites.Clear();
        loginAccounts.Clear();
        settings.Clear();

        if (notify)
            changed?.Invoke(string.Empty, string.Empty);
    }

    public WebCookieSnapshot ExportSnapshot()
    {
        return new WebCookieSnapshot
        {
            visitedSites = new List<string>(visitedSites),
            browserFavorites = new List<string>(browserFavorites),
            loggedInSites = new List<string>(loggedInSites),
            loginAccounts = SnapshotUtility.ExportKeyValues(loginAccounts),
            settings = SnapshotUtility.ExportSiteValues(settings)
        };
    }

    public void ImportSnapshot(WebCookieSnapshot snapshot, bool notify = true)
    {
        ClearAll(false);

        if (snapshot != null)
        {
            AddRangeToSet(snapshot.visitedSites, visitedSites);
            AddOrderedUnique(snapshot.browserFavorites, browserFavorites, browserFavoriteSet);
            AddRangeToSet(snapshot.loggedInSites, loggedInSites);
            SnapshotUtility.ImportKeyValues(snapshot.loginAccounts, loginAccounts);
            SnapshotUtility.ImportSiteValues(snapshot.settings, settings);
        }

        if (notify)
            changed?.Invoke(string.Empty, string.Empty);
    }

    private static void AddRangeToSet(IEnumerable<string> source, HashSet<string> target)
    {
        if (source == null)
            return;

        foreach (string value in source)
        {
            string normalized = WebRuntime.NormalizeSiteKey(value);
            if (!string.IsNullOrEmpty(normalized))
                target.Add(normalized);
        }
    }

    private static void AddOrderedUnique(IEnumerable<string> source, List<string> ordered, HashSet<string> set)
    {
        if (source == null)
            return;

        foreach (string value in source)
        {
            string normalized = WebRuntime.NormalizeSiteKey(value);
            if (!string.IsNullOrEmpty(normalized) && set.Add(normalized))
                ordered.Add(normalized);
        }
    }

    private static bool IsValidKey(string siteKey, string key)
    {
        return !string.IsNullOrEmpty(siteKey) && !string.IsNullOrWhiteSpace(key);
    }

    private static string NormalizeAccountId(string accountId)
    {
        return string.IsNullOrWhiteSpace(accountId)
            ? string.Empty
            : accountId.Trim().ToLowerInvariant();
    }
}

public sealed class WebServerState
{
    private readonly Action<string, string> changed;
    private readonly Dictionary<string, Dictionary<string, string>> siteValues =
        new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> bookmarksBySite =
        new Dictionary<string, List<string>>(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, List<string>>> accountBookmarksBySite =
        new Dictionary<string, Dictionary<string, List<string>>>(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, HashSet<string>>> accountReadItemsBySite =
        new Dictionary<string, Dictionary<string, HashSet<string>>>(StringComparer.Ordinal);
    private readonly HashSet<string> claims = new HashSet<string>(StringComparer.Ordinal);

    public WebServerState(Action<string, string> changed)
    {
        this.changed = changed;
    }

    public bool HasKey(string siteKey, string stateKey)
    {
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        return IsValidKey(normalized, stateKey)
            && siteValues.TryGetValue(normalized, out Dictionary<string, string> values)
            && values.ContainsKey(stateKey);
    }

    public bool TryGetValue(string siteKey, string stateKey, out string value)
    {
        value = null;
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        return IsValidKey(normalized, stateKey)
            && siteValues.TryGetValue(normalized, out Dictionary<string, string> values)
            && values.TryGetValue(stateKey, out value);
    }

    public string GetValue(string siteKey, string stateKey, string defaultValue = "")
    {
        return TryGetValue(siteKey, stateKey, out string value) ? value : defaultValue;
    }

    public void SetValue(string siteKey, string stateKey, string value)
    {
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        if (!IsValidKey(normalized, stateKey))
            return;

        if (!siteValues.TryGetValue(normalized, out Dictionary<string, string> values))
        {
            values = new Dictionary<string, string>(StringComparer.Ordinal);
            siteValues[normalized] = values;
        }

        value ??= string.Empty;
        if (values.TryGetValue(stateKey, out string currentValue)
            && string.Equals(currentValue, value, StringComparison.Ordinal))
            return;

        values[stateKey] = value;
        changed?.Invoke(normalized, stateKey);
    }

    public bool TryClaim(string siteKey, string claimKey)
    {
        string claimId = BuildClaimId(siteKey, claimKey);
        return !string.IsNullOrEmpty(claimId) && claims.Add(claimId);
    }

    public void ReleaseClaim(string siteKey, string claimKey)
    {
        string claimId = BuildClaimId(siteKey, claimKey);
        if (!string.IsNullOrEmpty(claimId))
            claims.Remove(claimId);
    }

    public string ReceivedNoteKey(string noteId) => $"note.{NormalizeNoteId(noteId)}.received";
    public string ReadNoteKey(string noteId) => $"note.{NormalizeNoteId(noteId)}.read";

    public void MarkNoteReceived(string siteKey, string noteId)
    {
        if (!IsValidNoteId(noteId))
            return;

        SetValue(siteKey, ReceivedNoteKey(noteId), bool.TrueString);
    }

    public void MarkNoteRead(string siteKey, string noteId)
    {
        if (!IsValidNoteId(noteId))
            return;

        MarkNoteReceived(siteKey, noteId);
        SetValue(siteKey, ReadNoteKey(noteId), bool.TrueString);
    }

    public bool IsNoteReceived(string siteKey, string noteId)
    {
        return IsValidNoteId(noteId) && GetBool(siteKey, ReceivedNoteKey(noteId));
    }

    public bool IsNoteRead(string siteKey, string noteId)
    {
        return IsValidNoteId(noteId) && GetBool(siteKey, ReadNoteKey(noteId));
    }

    public bool GetBool(string siteKey, string stateKey, bool defaultValue = false)
    {
        if (!TryGetValue(siteKey, stateKey, out string value))
            return defaultValue;

        return bool.TryParse(value, out bool parsed) ? parsed : defaultValue;
    }

    public int GetInt(string siteKey, string stateKey, int defaultValue = 0)
    {
        if (!TryGetValue(siteKey, stateKey, out string value))
            return defaultValue;

        return int.TryParse(value, out int parsed) ? parsed : defaultValue;
    }

    public IReadOnlyList<string> GetBookmarks(string siteKey)
    {
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        return bookmarksBySite.TryGetValue(normalized, out List<string> bookmarks)
            ? bookmarks
            : Array.Empty<string>();
    }

    public bool IsBookmarked(string siteKey, string bookmarkId)
    {
        bookmarkId = NormalizeBookmarkId(bookmarkId);
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        return !string.IsNullOrEmpty(bookmarkId)
            && bookmarksBySite.TryGetValue(normalized, out List<string> bookmarks)
            && bookmarks.Contains(bookmarkId);
    }

    public bool AddBookmark(string siteKey, string bookmarkId, int maxCount = int.MaxValue)
    {
        bookmarkId = NormalizeBookmarkId(bookmarkId);
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        if (string.IsNullOrEmpty(normalized) || string.IsNullOrEmpty(bookmarkId))
            return false;

        if (!bookmarksBySite.TryGetValue(normalized, out List<string> bookmarks))
        {
            bookmarks = new List<string>();
            bookmarksBySite[normalized] = bookmarks;
        }

        if (bookmarks.Contains(bookmarkId) || bookmarks.Count >= maxCount)
            return false;

        bookmarks.Add(bookmarkId);
        changed?.Invoke(normalized, "bookmarks");
        return true;
    }

    public bool RemoveBookmark(string siteKey, string bookmarkId)
    {
        bookmarkId = NormalizeBookmarkId(bookmarkId);
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        if (string.IsNullOrEmpty(normalized)
            || string.IsNullOrEmpty(bookmarkId)
            || !bookmarksBySite.TryGetValue(normalized, out List<string> bookmarks))
            return false;

        bool removed = bookmarks.Remove(bookmarkId);
        if (removed)
            changed?.Invoke(normalized, "bookmarks");

        return removed;
    }

    public bool ToggleBookmark(string siteKey, string bookmarkId, int maxCount = int.MaxValue)
    {
        if (IsBookmarked(siteKey, bookmarkId))
        {
            RemoveBookmark(siteKey, bookmarkId);
            return false;
        }

        AddBookmark(siteKey, bookmarkId, maxCount);
        return IsBookmarked(siteKey, bookmarkId);
    }

    public IReadOnlyList<string> GetAccountBookmarks(string siteKey, string accountId)
    {
        string normalizedSite = WebRuntime.NormalizeSiteKey(siteKey);
        string normalizedAccount = NormalizeAccountId(accountId);
        return !string.IsNullOrEmpty(normalizedSite)
            && !string.IsNullOrEmpty(normalizedAccount)
            && accountBookmarksBySite.TryGetValue(normalizedSite, out Dictionary<string, List<string>> accounts)
            && accounts.TryGetValue(normalizedAccount, out List<string> bookmarks)
                ? bookmarks
                : Array.Empty<string>();
    }

    public bool IsAccountBookmarked(string siteKey, string accountId, string bookmarkId)
    {
        bookmarkId = NormalizeBookmarkId(bookmarkId);
        string normalizedSite = WebRuntime.NormalizeSiteKey(siteKey);
        string normalizedAccount = NormalizeAccountId(accountId);
        return !string.IsNullOrEmpty(normalizedSite)
            && !string.IsNullOrEmpty(normalizedAccount)
            && !string.IsNullOrEmpty(bookmarkId)
            && accountBookmarksBySite.TryGetValue(normalizedSite, out Dictionary<string, List<string>> accounts)
            && accounts.TryGetValue(normalizedAccount, out List<string> bookmarks)
            && bookmarks.Contains(bookmarkId);
    }

    public bool AddAccountBookmark(string siteKey, string accountId, string bookmarkId, int maxCount = int.MaxValue)
    {
        bookmarkId = NormalizeBookmarkId(bookmarkId);
        string normalizedSite = WebRuntime.NormalizeSiteKey(siteKey);
        string normalizedAccount = NormalizeAccountId(accountId);
        if (string.IsNullOrEmpty(normalizedSite)
            || string.IsNullOrEmpty(normalizedAccount)
            || string.IsNullOrEmpty(bookmarkId))
            return false;

        if (!accountBookmarksBySite.TryGetValue(normalizedSite, out Dictionary<string, List<string>> accounts))
        {
            accounts = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            accountBookmarksBySite[normalizedSite] = accounts;
        }

        if (!accounts.TryGetValue(normalizedAccount, out List<string> bookmarks))
        {
            bookmarks = new List<string>();
            accounts[normalizedAccount] = bookmarks;
        }

        if (bookmarks.Contains(bookmarkId) || bookmarks.Count >= maxCount)
            return false;

        bookmarks.Add(bookmarkId);
        changed?.Invoke(normalizedSite, "bookmarks");
        return true;
    }

    public bool RemoveAccountBookmark(string siteKey, string accountId, string bookmarkId)
    {
        bookmarkId = NormalizeBookmarkId(bookmarkId);
        string normalizedSite = WebRuntime.NormalizeSiteKey(siteKey);
        string normalizedAccount = NormalizeAccountId(accountId);
        if (string.IsNullOrEmpty(normalizedSite)
            || string.IsNullOrEmpty(normalizedAccount)
            || string.IsNullOrEmpty(bookmarkId)
            || !accountBookmarksBySite.TryGetValue(normalizedSite, out Dictionary<string, List<string>> accounts)
            || !accounts.TryGetValue(normalizedAccount, out List<string> bookmarks))
            return false;

        bool removed = bookmarks.Remove(bookmarkId);
        if (removed)
            changed?.Invoke(normalizedSite, "bookmarks");

        return removed;
    }

    public bool ToggleAccountBookmark(string siteKey, string accountId, string bookmarkId, int maxCount = int.MaxValue)
    {
        if (IsAccountBookmarked(siteKey, accountId, bookmarkId))
        {
            RemoveAccountBookmark(siteKey, accountId, bookmarkId);
            return false;
        }

        AddAccountBookmark(siteKey, accountId, bookmarkId, maxCount);
        return IsAccountBookmarked(siteKey, accountId, bookmarkId);
    }

    public bool IsAccountItemRead(string siteKey, string accountId, string itemId)
    {
        itemId = NormalizeContentItemId(itemId);
        string normalizedSite = WebRuntime.NormalizeSiteKey(siteKey);
        string normalizedAccount = NormalizeAccountId(accountId);
        return !string.IsNullOrEmpty(normalizedSite)
            && !string.IsNullOrEmpty(normalizedAccount)
            && !string.IsNullOrEmpty(itemId)
            && accountReadItemsBySite.TryGetValue(normalizedSite, out Dictionary<string, HashSet<string>> accounts)
            && accounts.TryGetValue(normalizedAccount, out HashSet<string> readItems)
            && readItems.Contains(itemId);
    }

    public bool MarkAccountItemRead(string siteKey, string accountId, string itemId)
    {
        itemId = NormalizeContentItemId(itemId);
        string normalizedSite = WebRuntime.NormalizeSiteKey(siteKey);
        string normalizedAccount = NormalizeAccountId(accountId);
        if (string.IsNullOrEmpty(normalizedSite)
            || string.IsNullOrEmpty(normalizedAccount)
            || string.IsNullOrEmpty(itemId))
            return false;

        if (!accountReadItemsBySite.TryGetValue(normalizedSite, out Dictionary<string, HashSet<string>> accounts))
        {
            accounts = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            accountReadItemsBySite[normalizedSite] = accounts;
        }

        if (!accounts.TryGetValue(normalizedAccount, out HashSet<string> readItems))
        {
            readItems = new HashSet<string>(StringComparer.Ordinal);
            accounts[normalizedAccount] = readItems;
        }

        if (!readItems.Add(itemId))
            return false;

        changed?.Invoke(normalizedSite, "readItems");
        return true;
    }

    public void ClearSite(string siteKey)
    {
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        if (string.IsNullOrEmpty(normalized))
            return;

        bool changedAny = siteValues.Remove(normalized);
        changedAny |= bookmarksBySite.Remove(normalized);
        changedAny |= accountBookmarksBySite.Remove(normalized);
        changedAny |= accountReadItemsBySite.Remove(normalized);
        claims.RemoveWhere(claim => claim.StartsWith(normalized + "\n", StringComparison.Ordinal));

        if (changedAny)
            changed?.Invoke(normalized, string.Empty);
    }

    public void ClearAll(bool notify = true)
    {
        siteValues.Clear();
        bookmarksBySite.Clear();
        accountBookmarksBySite.Clear();
        accountReadItemsBySite.Clear();
        claims.Clear();

        if (notify)
            changed?.Invoke(string.Empty, string.Empty);
    }

    public WebServerSnapshot ExportSnapshot()
    {
        return new WebServerSnapshot
        {
            siteValues = SnapshotUtility.ExportSiteValues(siteValues),
            bookmarks = ExportBookmarks(),
            accountBookmarks = ExportAccountBookmarks(),
            accountReadItems = ExportAccountReadItems()
        };
    }

    public void ImportSnapshot(WebServerSnapshot snapshot, bool notify = true)
    {
        ClearAll(false);

        if (snapshot != null)
        {
            SnapshotUtility.ImportSiteValues(snapshot.siteValues, siteValues);
            ImportBookmarks(snapshot.bookmarks);
            ImportAccountBookmarks(snapshot.accountBookmarks);
            ImportAccountReadItems(snapshot.accountReadItems);
        }

        if (notify)
            changed?.Invoke(string.Empty, string.Empty);
    }

    private List<WebSiteBookmarkSnapshot> ExportBookmarks()
    {
        List<WebSiteBookmarkSnapshot> snapshot = new List<WebSiteBookmarkSnapshot>();
        foreach (KeyValuePair<string, List<string>> pair in bookmarksBySite)
        {
            snapshot.Add(new WebSiteBookmarkSnapshot
            {
                siteKey = pair.Key,
                bookmarkIds = new List<string>(pair.Value)
            });
        }

        return snapshot;
    }

    private void ImportBookmarks(List<WebSiteBookmarkSnapshot> snapshot)
    {
        if (snapshot == null)
            return;

        for (int i = 0; i < snapshot.Count; i++)
        {
            WebSiteBookmarkSnapshot siteSnapshot = snapshot[i];
            string normalized = WebRuntime.NormalizeSiteKey(siteSnapshot != null ? siteSnapshot.siteKey : null);
            if (string.IsNullOrEmpty(normalized))
                continue;

            List<string> bookmarks = new List<string>();
            if (siteSnapshot.bookmarkIds != null)
            {
                for (int j = 0; j < siteSnapshot.bookmarkIds.Count; j++)
                {
                    string bookmarkId = NormalizeBookmarkId(siteSnapshot.bookmarkIds[j]);
                    if (!string.IsNullOrEmpty(bookmarkId) && !bookmarks.Contains(bookmarkId))
                        bookmarks.Add(bookmarkId);
                }
            }

            bookmarksBySite[normalized] = bookmarks;
        }
    }

    private List<WebAccountBookmarkSnapshot> ExportAccountBookmarks()
    {
        List<WebAccountBookmarkSnapshot> snapshot = new List<WebAccountBookmarkSnapshot>();
        foreach (KeyValuePair<string, Dictionary<string, List<string>>> sitePair in accountBookmarksBySite)
        {
            foreach (KeyValuePair<string, List<string>> accountPair in sitePair.Value)
            {
                snapshot.Add(new WebAccountBookmarkSnapshot
                {
                    siteKey = sitePair.Key,
                    accountId = accountPair.Key,
                    bookmarkIds = new List<string>(accountPair.Value)
                });
            }
        }

        return snapshot;
    }

    private void ImportAccountBookmarks(List<WebAccountBookmarkSnapshot> snapshot)
    {
        if (snapshot == null)
            return;

        for (int i = 0; i < snapshot.Count; i++)
        {
            WebAccountBookmarkSnapshot accountSnapshot = snapshot[i];
            string normalizedSite = WebRuntime.NormalizeSiteKey(accountSnapshot != null ? accountSnapshot.siteKey : null);
            string normalizedAccount = NormalizeAccountId(accountSnapshot != null ? accountSnapshot.accountId : null);
            if (string.IsNullOrEmpty(normalizedSite) || string.IsNullOrEmpty(normalizedAccount))
                continue;

            if (!accountBookmarksBySite.TryGetValue(normalizedSite, out Dictionary<string, List<string>> accounts))
            {
                accounts = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                accountBookmarksBySite[normalizedSite] = accounts;
            }

            List<string> bookmarks = new List<string>();
            if (accountSnapshot.bookmarkIds != null)
            {
                for (int j = 0; j < accountSnapshot.bookmarkIds.Count; j++)
                {
                    string bookmarkId = NormalizeBookmarkId(accountSnapshot.bookmarkIds[j]);
                    if (!string.IsNullOrEmpty(bookmarkId) && !bookmarks.Contains(bookmarkId))
                        bookmarks.Add(bookmarkId);
                }
            }

            accounts[normalizedAccount] = bookmarks;
        }
    }

    private List<WebAccountReadItemsSnapshot> ExportAccountReadItems()
    {
        List<WebAccountReadItemsSnapshot> snapshot = new List<WebAccountReadItemsSnapshot>();
        foreach (KeyValuePair<string, Dictionary<string, HashSet<string>>> sitePair in accountReadItemsBySite)
        {
            foreach (KeyValuePair<string, HashSet<string>> accountPair in sitePair.Value)
            {
                snapshot.Add(new WebAccountReadItemsSnapshot
                {
                    siteKey = sitePair.Key,
                    accountId = accountPair.Key,
                    itemIds = new List<string>(accountPair.Value)
                });
            }
        }

        return snapshot;
    }

    private void ImportAccountReadItems(List<WebAccountReadItemsSnapshot> snapshot)
    {
        if (snapshot == null)
            return;

        for (int i = 0; i < snapshot.Count; i++)
        {
            WebAccountReadItemsSnapshot accountSnapshot = snapshot[i];
            string normalizedSite = WebRuntime.NormalizeSiteKey(accountSnapshot != null ? accountSnapshot.siteKey : null);
            string normalizedAccount = NormalizeAccountId(accountSnapshot != null ? accountSnapshot.accountId : null);
            if (string.IsNullOrEmpty(normalizedSite) || string.IsNullOrEmpty(normalizedAccount))
                continue;

            if (!accountReadItemsBySite.TryGetValue(normalizedSite, out Dictionary<string, HashSet<string>> accounts))
            {
                accounts = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
                accountReadItemsBySite[normalizedSite] = accounts;
            }

            HashSet<string> readItems = new HashSet<string>(StringComparer.Ordinal);
            if (accountSnapshot.itemIds != null)
            {
                for (int j = 0; j < accountSnapshot.itemIds.Count; j++)
                {
                    string itemId = NormalizeContentItemId(accountSnapshot.itemIds[j]);
                    if (!string.IsNullOrEmpty(itemId))
                        readItems.Add(itemId);
                }
            }

            accounts[normalizedAccount] = readItems;
        }
    }

    private static string NormalizeBookmarkId(string bookmarkId)
    {
        return string.IsNullOrWhiteSpace(bookmarkId) ? string.Empty : bookmarkId.Trim();
    }

    private static string NormalizeContentItemId(string itemId)
    {
        return string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim();
    }

    private static string NormalizeAccountId(string accountId)
    {
        return string.IsNullOrWhiteSpace(accountId)
            ? string.Empty
            : accountId.Trim().ToLowerInvariant();
    }

    private static bool IsValidKey(string siteKey, string stateKey)
    {
        return !string.IsNullOrEmpty(siteKey) && !string.IsNullOrWhiteSpace(stateKey);
    }

    private static string BuildClaimId(string siteKey, string claimKey)
    {
        string normalized = WebRuntime.NormalizeSiteKey(siteKey);
        return IsValidKey(normalized, claimKey) ? normalized + "\n" + claimKey : string.Empty;
    }

    private static bool IsValidNoteId(string noteId)
    {
        return !string.IsNullOrWhiteSpace(noteId);
    }

    private static string NormalizeNoteId(string noteId)
    {
        return string.IsNullOrWhiteSpace(noteId)
            ? string.Empty
            : noteId.Trim().ToLowerInvariant();
    }
}

[Serializable]
public sealed class WebRuntimeSnapshot
{
    public WebCookieSnapshot cookies = new WebCookieSnapshot();
    public WebServerSnapshot server = new WebServerSnapshot();
}

[Serializable]
public sealed class WebCookieSnapshot
{
    public List<string> visitedSites = new List<string>();
    public List<string> browserFavorites = new List<string>();
    public List<string> loggedInSites = new List<string>();
    public List<WebKeyValueSnapshot> loginAccounts = new List<WebKeyValueSnapshot>();
    public List<WebSiteValuesSnapshot> settings = new List<WebSiteValuesSnapshot>();
}

[Serializable]
public sealed class WebServerSnapshot
{
    public List<WebSiteValuesSnapshot> siteValues = new List<WebSiteValuesSnapshot>();
    public List<WebSiteBookmarkSnapshot> bookmarks = new List<WebSiteBookmarkSnapshot>();
    public List<WebAccountBookmarkSnapshot> accountBookmarks = new List<WebAccountBookmarkSnapshot>();
    public List<WebAccountReadItemsSnapshot> accountReadItems = new List<WebAccountReadItemsSnapshot>();
}

[Serializable]
public sealed class WebSiteValuesSnapshot
{
    public string siteKey = string.Empty;
    public List<WebKeyValueSnapshot> values = new List<WebKeyValueSnapshot>();
}

[Serializable]
public sealed class WebKeyValueSnapshot
{
    public string key = string.Empty;
    public string value = string.Empty;
}

[Serializable]
public sealed class WebSiteBookmarkSnapshot
{
    public string siteKey = string.Empty;
    public List<string> bookmarkIds = new List<string>();
}

[Serializable]
public sealed class WebAccountBookmarkSnapshot
{
    public string siteKey = string.Empty;
    public string accountId = string.Empty;
    public List<string> bookmarkIds = new List<string>();
}

[Serializable]
public sealed class WebAccountReadItemsSnapshot
{
    public string siteKey = string.Empty;
    public string accountId = string.Empty;
    public List<string> itemIds = new List<string>();
}

internal static class SnapshotUtility
{
    public static List<WebKeyValueSnapshot> ExportKeyValues(Dictionary<string, string> values)
    {
        List<WebKeyValueSnapshot> snapshot = new List<WebKeyValueSnapshot>();
        foreach (KeyValuePair<string, string> pair in values)
        {
            snapshot.Add(new WebKeyValueSnapshot
            {
                key = pair.Key,
                value = pair.Value
            });
        }

        return snapshot;
    }

    public static void ImportKeyValues(List<WebKeyValueSnapshot> snapshot, Dictionary<string, string> target)
    {
        if (snapshot == null)
            return;

        for (int i = 0; i < snapshot.Count; i++)
        {
            WebKeyValueSnapshot valueSnapshot = snapshot[i];
            if (valueSnapshot == null || string.IsNullOrWhiteSpace(valueSnapshot.key))
                continue;

            string normalizedKey = WebRuntime.NormalizeSiteKey(valueSnapshot.key);
            if (!string.IsNullOrEmpty(normalizedKey))
                target[normalizedKey] = valueSnapshot.value ?? string.Empty;
        }
    }

    public static List<WebSiteValuesSnapshot> ExportSiteValues(Dictionary<string, Dictionary<string, string>> values)
    {
        List<WebSiteValuesSnapshot> snapshot = new List<WebSiteValuesSnapshot>();
        foreach (KeyValuePair<string, Dictionary<string, string>> sitePair in values)
        {
            WebSiteValuesSnapshot siteSnapshot = new WebSiteValuesSnapshot
            {
                siteKey = sitePair.Key
            };

            foreach (KeyValuePair<string, string> valuePair in sitePair.Value)
            {
                siteSnapshot.values.Add(new WebKeyValueSnapshot
                {
                    key = valuePair.Key,
                    value = valuePair.Value
                });
            }

            snapshot.Add(siteSnapshot);
        }

        return snapshot;
    }

    public static void ImportSiteValues(
        List<WebSiteValuesSnapshot> snapshot,
        Dictionary<string, Dictionary<string, string>> target)
    {
        if (snapshot == null)
            return;

        for (int i = 0; i < snapshot.Count; i++)
        {
            WebSiteValuesSnapshot siteSnapshot = snapshot[i];
            string normalizedSiteKey = WebRuntime.NormalizeSiteKey(siteSnapshot != null ? siteSnapshot.siteKey : null);
            if (string.IsNullOrEmpty(normalizedSiteKey))
                continue;

            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            if (siteSnapshot.values != null)
            {
                for (int j = 0; j < siteSnapshot.values.Count; j++)
                {
                    WebKeyValueSnapshot valueSnapshot = siteSnapshot.values[j];
                    if (valueSnapshot == null || string.IsNullOrWhiteSpace(valueSnapshot.key))
                        continue;

                    values[valueSnapshot.key] = valueSnapshot.value ?? string.Empty;
                }
            }

            target[normalizedSiteKey] = values;
        }
    }
}
