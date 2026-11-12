using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

public static class ChatTextResolver
{
    public const string TableName = "ChatText";

    public static string Resolve(string localizationKey, string fallback)
    {
        fallback ??= string.Empty;

        if (string.IsNullOrWhiteSpace(localizationKey))
            return fallback;

        try
        {
            if (!LocalizationSettings.HasSettings
                || LocalizationSettings.StringDatabase == null
                || !LocalizationSettings.InitializationOperation.IsDone
                || LocalizationSettings.SelectedLocale == null)
            {
                return fallback;
            }

            var result = LocalizationSettings.StringDatabase.GetTableEntry(
                TableName,
                localizationKey,
                LocalizationSettings.SelectedLocale,
                FallbackBehavior.DontUseFallback);
            var entry = result.Entry;

            if (entry == null || string.IsNullOrWhiteSpace(entry.LocalizedValue))
                return fallback;

            string localized = entry.GetLocalizedString();
            return string.IsNullOrWhiteSpace(localized) ? fallback : localized;
        }
        catch
        {
            // Chat content must remain usable while Localization initializes or if
            // a table/key is temporarily unavailable in an editor or development build.
            return fallback;
        }
    }
}
