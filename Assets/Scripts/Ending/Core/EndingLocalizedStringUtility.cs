using System;
using UnityEngine;
using UnityEngine.Localization;

public static class EndingLocalizedStringUtility
{
    public static string Resolve(LocalizedString localized, string fallback = "")
    {
        if (localized == null || localized.IsEmpty)
            return fallback ?? string.Empty;

        try
        {
            string value = localized.GetLocalizedString();
            return !string.IsNullOrWhiteSpace(value)
                ? value
                : fallback ?? string.Empty;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Failed to resolve ending localization: {exception.Message}");
            return fallback ?? string.Empty;
        }
    }

#if UNITY_EDITOR
    public static LocalizedString CreateReference(Guid tableGuid, string key)
    {
        return new LocalizedString(tableGuid, key);
    }
#endif
}
