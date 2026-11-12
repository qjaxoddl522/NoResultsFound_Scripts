using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

/// <summary>
/// On macOS, prefer Unity's OS language over the managed runtime's UI culture.
/// Keeps the standard selector's locale/parent matching and other platform behavior.
/// </summary>
[Serializable]
public sealed class PreferredSystemLocaleSelector : SystemLocaleSelector
{
    protected override CultureInfo GetSystemCulture()
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        return ResolveMacCulture(GetApplicationSystemLanguage(), base.GetSystemCulture());
#else
        return base.GetSystemCulture();
#endif
    }

    public static CultureInfo ResolveMacCulture(SystemLanguage language, CultureInfo managedCulture)
    {
        if (language == SystemLanguage.Unknown)
            return managedCulture;

        return new LocaleIdentifier(language).CultureInfo ?? managedCulture;
    }
}
