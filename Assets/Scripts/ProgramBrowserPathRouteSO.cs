using System;
using System.Globalization;
using UnityEngine;

[CreateAssetMenu(menuName = "Program/Browser/Path Route", fileName = "BrowserPathRoute")]
public sealed class ProgramBrowserPathRouteSO : ScriptableObject
{
    [SerializeField] private string baseAddress = string.Empty;
    [SerializeField] private string expectedIpv4 = string.Empty;
    [SerializeField] private ProgramBrowserSiteData matchingPathSite = null;
    [SerializeField] private ProgramBrowserSiteData missingPathSite = null;
    [SerializeField] private ProgramBrowserSiteData mismatchingPathSite = null;

    public string BaseAddress => baseAddress;
    public string ExpectedIpv4 => expectedIpv4;
    public ProgramBrowserSiteData MatchingPathSite => matchingPathSite;
    public ProgramBrowserSiteData MissingPathSite => missingPathSite;
    public ProgramBrowserSiteData MismatchingPathSite => mismatchingPathSite;

    public bool TryResolve(string normalizedAddress, out ProgramBrowserSiteData targetSite)
    {
        targetSite = null;

        string normalizedBaseAddress = ProgramBrowserController.NormalizeAddress(baseAddress);
        if (string.IsNullOrEmpty(normalizedBaseAddress) || string.IsNullOrEmpty(normalizedAddress))
            return false;

        if (string.Equals(normalizedAddress, normalizedBaseAddress, StringComparison.Ordinal))
        {
            targetSite = missingPathSite;
            return true;
        }

        string pathPrefix = normalizedBaseAddress + "/";
        if (!normalizedAddress.StartsWith(pathPrefix, StringComparison.Ordinal))
            return false;

        string path = normalizedAddress.Substring(pathPrefix.Length);
        if (string.IsNullOrEmpty(path))
        {
            targetSite = missingPathSite;
            return true;
        }

        bool matchesExpectedIpv4 = TryNormalizeIpv4(path, out string normalizedPathIpv4)
            && TryNormalizeIpv4(expectedIpv4, out string normalizedExpectedIpv4)
            && string.Equals(normalizedPathIpv4, normalizedExpectedIpv4, StringComparison.Ordinal);

        targetSite = matchesExpectedIpv4 ? matchingPathSite : mismatchingPathSite;
        return true;
    }

    public static bool TryNormalizeIpv4(string value, out string normalizedIpv4)
    {
        normalizedIpv4 = string.Empty;
        if (string.IsNullOrEmpty(value))
            return false;

        string[] parts = value.Split('.');
        if (parts.Length != 4)
            return false;

        int[] octets = new int[4];
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            if (part.Length == 0 || part.Length > 3)
                return false;

            for (int characterIndex = 0; characterIndex < part.Length; characterIndex++)
            {
                char character = part[characterIndex];
                if (character < '0' || character > '9')
                    return false;
            }

            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int octet)
                || octet < 0
                || octet > 255)
            {
                return false;
            }

            octets[i] = octet;
        }

        normalizedIpv4 = $"{octets[0]}.{octets[1]}.{octets[2]}.{octets[3]}";
        return true;
    }
}
