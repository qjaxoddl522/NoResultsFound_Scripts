using System;
using UnityEngine;

[DisallowMultipleComponent]
public class ProgramBrowserDarkController : ProgramBrowserController
{
    [SerializeField] private string darkDomainSuffix = ".mos";

    public override bool IsDarkWebBrowser => true;
    protected override bool DisableFavoriteFeatures => true;

    public bool NavigateToWithServerIp(string rawAddress, string serverIp)
    {
        return NavigateToWithRouteKey(rawAddress, serverIp);
    }

    public bool PreviewServerIpRoute(string rawAddress, string serverIp, out string status)
    {
        string normalizedAddress = NormalizeAddress(rawAddress);
        ProgramBrowserSiteData site = FindSite(normalizedAddress);
        if (site == null)
        {
            status = GetHostNotFoundStatus(normalizedAddress);
            return false;
        }

        if (!CanNavigateToSite(site, normalizedAddress, serverIp, out string failureStatus))
        {
            status = failureStatus;
            return false;
        }

        if (site.PagePrefab == null)
        {
            status = "HOST HAS NO PAGE";
            return false;
        }

        status = GetRoutingStatusForSite(site, serverIp);
        return true;
    }

    protected override bool CanNavigateToSite(
        ProgramBrowserSiteData site,
        string normalizedAddress,
        string routeKey,
        out string failureStatus)
    {
        failureStatus = string.Empty;
        return true;
    }

    protected override string GetHostNotFoundStatus(string normalizedAddress)
    {
        return IsDarkDomainAddress(normalizedAddress) ? "NO HOST RESPONSE" : "HOST NOT FOUND";
    }

    protected override string GetRoutingStatusForSite(ProgramBrowserSiteData site, string routeKey)
    {
        if (site == null)
            return string.Empty;

        return string.IsNullOrWhiteSpace(routeKey)
            ? "ESTABLISHED"
            : $"ESTABLISHED {routeKey.Trim()}";
    }

    private bool IsDarkDomainAddress(string normalizedAddress)
    {
        if (string.IsNullOrWhiteSpace(normalizedAddress) || string.IsNullOrWhiteSpace(darkDomainSuffix))
            return false;

        return normalizedAddress.EndsWith(darkDomainSuffix, StringComparison.OrdinalIgnoreCase);
    }
}
