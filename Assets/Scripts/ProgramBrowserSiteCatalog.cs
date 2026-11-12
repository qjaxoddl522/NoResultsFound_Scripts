using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Program/Browser/Site Catalog", fileName = "BrowserSiteCatalog")]
public sealed class ProgramBrowserSiteCatalog : ScriptableObject
{
    [SerializeField] private ProgramBrowserSiteData[] sites = Array.Empty<ProgramBrowserSiteData>();

    public IReadOnlyList<ProgramBrowserSiteData> Sites => sites ?? Array.Empty<ProgramBrowserSiteData>();
}
