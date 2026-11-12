using System;
using UnityEngine;
using UnityEngine.Localization;

[CreateAssetMenu(menuName = "Program/Browser/Site Data")]
public class ProgramBrowserSiteData : ScriptableObject
{
    [SerializeField] private Sprite icon = null;
    [Tooltip("Optional effect copied only to this site's favorite icon.")]
    [SerializeField] private VolFxUIDitherEffect favoriteIconEffectTemplate = null;
    [Tooltip("ProgramBrowser String Table에서 선택하는 사이트 표시 이름입니다.")]
    [SerializeField] private LocalizedString siteName = new LocalizedString();
    [Tooltip("즐겨찾기에서만 사용할 이름입니다. 비어 있으면 Site Name을 사용합니다.")]
    [SerializeField] private LocalizedString favoriteName = new LocalizedString();
    [SerializeField] private string address = "nineocto.com";
    [SerializeField] private GameObject pagePrefab = null;
    [SerializeField] private bool addToFavoritesOnFirstVisit = true;

    public Sprite Icon => icon;
    public VolFxUIDitherEffect FavoriteIconEffectTemplate => favoriteIconEffectTemplate;
    public string SiteName => ResolveSiteName();
    public string FavoriteName => ResolveLocalizedName(favoriteName, SiteName);
    public LocalizedString LocalizedSiteName => siteName;
    public LocalizedString LocalizedFavoriteName => favoriteName;
    public string Address => address;
    public GameObject PagePrefab => pagePrefab;
    public bool AddToFavoritesOnFirstVisit => addToFavoritesOnFirstVisit;

    public bool Matches(string normalizedAddress)
    {
        return string.Equals(ProgramBrowserController.NormalizeAddress(address), normalizedAddress, StringComparison.Ordinal);
    }

    private string ResolveSiteName()
    {
        return ResolveLocalizedName(siteName, name);
    }

    private static string ResolveLocalizedName(LocalizedString localizedName, string fallback)
    {
        if (localizedName != null && !localizedName.IsEmpty)
        {
            try
            {
                string localized = localizedName.GetLocalizedString();
                if (!string.IsNullOrWhiteSpace(localized))
                    return localized;
            }
            catch
            {
                // Localization may still be initializing in editor previews.
            }
        }

        return fallback ?? string.Empty;
    }

#if UNITY_EDITOR
    public void Editor_SetLocalizedSiteName(Guid tableGuid, long entryId)
    {
        siteName = new LocalizedString(tableGuid, entryId);
    }
#endif

}
