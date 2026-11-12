using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using UnityEngine;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
#endif

public static class FakebookExternalLinks
{
    public const string StoreUrl = "https://store.steampowered.com/app/3072450/FAKEBOOK/";
    public static bool IsSteamStoreUrl(string value)
        => TryGetStoreUri(value, out _);

    public static bool Open(string url, Action<string> testOpener = null)
    {
        // Existing verification callbacks must never launch an external application.
        if (testOpener != null) return Open(url, _ => false, testOpener);
        return Open(url, TryOpenSteamClient, Application.OpenURL);
    }

    public static bool Open(string url, Func<string, bool> tryOpenSteam, Action<string> openBrowser)
    {
        if (!TryGetStoreUri(url, out string steamUri)) return false;
        try
        {
            if (tryOpenSteam(steamUri)) return true;
        }
        catch (Exception exception) when (exception is Win32Exception
            || exception is InvalidOperationException || exception is IOException
            || exception is UnauthorizedAccessException || exception is System.Security.SecurityException
            || exception is NotSupportedException)
        {
            // A missing, stale or inaccessible Steam installation falls back to HTTPS.
        }
        openBrowser(url);
        return true;
    }

    private static bool TryGetStoreUri(string value, out string steamUri)
    {
        steamUri = null;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != "https"
            || uri.Host != "store.steampowered.com" || !string.IsNullOrEmpty(uri.UserInfo)
            || !uri.AbsolutePath.StartsWith("/app/", StringComparison.Ordinal)) return false;
        string id = uri.AbsolutePath.Substring(5).Split('/')[0];
        if (!uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out uint appId)
            || appId == 0) return false;
        steamUri = "steam://store/" + appId.ToString(CultureInfo.InvariantCulture);
        return true;
    }

    private static bool TryOpenSteamClient(string steamUri)
    {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        if (!HasSteamProtocolHandler()) return false;
        using (Process process = Process.Start(new ProcessStartInfo(steamUri) { UseShellExecute = true }))
        {
            // Shell execution can succeed without returning a new process (Steam is already open).
            return true;
        }
#else
        return false;
#endif
    }

#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
    private static bool HasSteamProtocolHandler()
    {
        const uint isProtocol = 0x1000; // ASSOCF_IS_PROTOCOL
        const uint executable = 2; // ASSOCSTR_EXECUTABLE
        uint length = 0;
        AssocQueryString(isProtocol, executable, "steam", "open", null, ref length);
        if (length == 0 || length > 32768) return false;
        var path = new StringBuilder((int)length);
        return AssocQueryString(isProtocol, executable, "steam", "open", path, ref length) == 0
            && File.Exists(path.ToString());
    }

    [DllImport("Shlwapi.dll", EntryPoint = "AssocQueryStringW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint AssocQueryString(uint flags, uint value, string association,
        string extra, StringBuilder output, ref uint length);
#endif
}
