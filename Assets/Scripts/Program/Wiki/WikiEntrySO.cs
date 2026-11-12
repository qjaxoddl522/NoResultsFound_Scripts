using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine;
using UnityEngine.Video;

[Serializable]
public sealed class WikiEntryLocaleData
{
    [SerializeField, WikiRegisteredLocale] private Locale locale = null;
    [SerializeField] private string entryName = string.Empty;
    [SerializeField, Tooltip("Tag text only. The UI adds # automatically.")]
    private string[] tags = Array.Empty<string>();
    [SerializeField, TextArea(8, 30)] private string content = string.Empty;
    [SerializeField, TextArea(1, 3)] private string imageCaption = string.Empty;
    [SerializeField, Tooltip("One reference per item. Do not include a bullet marker.")]
    private string[] references = Array.Empty<string>();

    public Locale Locale => locale;
    public string EntryName => entryName ?? string.Empty;
    public IReadOnlyList<string> Tags => tags ?? Array.Empty<string>();
    public string Content => content ?? string.Empty;
    public string ImageCaption => imageCaption ?? string.Empty;
    public IReadOnlyList<string> References => references ?? Array.Empty<string>();
}

public sealed class WikiRegisteredLocaleAttribute : PropertyAttribute
{
}

[CreateAssetMenu(fileName = "WikiEntry", menuName = "Darkweb/Wiki/Entry")]
public sealed class WikiEntrySO : ScriptableObject
{
    [SerializeField] private string entryId = string.Empty;
    [SerializeField] private string entryName = string.Empty;
    [SerializeField, Tooltip("Tag text only. The UI adds # automatically.")]
    private string[] tags = Array.Empty<string>();
    [SerializeField] private bool includeInRandomSelection = false;
    [SerializeField, Tooltip("Include this document in the Steam all-wiki-documents achievement.")]
    private bool achievementEligible = true;
    [SerializeField] private Sprite entryImage = null;
    [SerializeField] private VideoClip entryVideo = null;
    [SerializeField, TextArea(8, 30)] private string content = string.Empty;
    [SerializeField, TextArea(1, 3)] private string imageCaption = string.Empty;
    [SerializeField, Tooltip("One reference per item. Do not include a bullet marker.")]
    private string[] references = Array.Empty<string>();
    [SerializeField] private WikiEntryLocaleData[] localizedEntries = Array.Empty<WikiEntryLocaleData>();

    public string EntryId => entryId ?? string.Empty;
    public string EntryName => GetEntryName(GetSelectedLocale());
    public IReadOnlyList<string> Tags => GetTags(GetSelectedLocale());
    public bool IncludeInRandomSelection => includeInRandomSelection;
    public bool AchievementEligible => achievementEligible;
    public Sprite EntryImage => entryImage;
    public VideoClip EntryVideo => entryVideo;
    public string Content => GetContent(GetSelectedLocale());
    public string ImageCaption => GetImageCaption(GetSelectedLocale());
    public IReadOnlyList<string> References => GetReferences(GetSelectedLocale());
    public string DefaultEntryName => entryName ?? string.Empty;

    public string GetEntryName(Locale locale)
    {
        WikiEntryLocaleData localized = FindLocalizedEntry(locale);
        return localized != null && !string.IsNullOrWhiteSpace(localized.EntryName)
            ? localized.EntryName
            : entryName ?? string.Empty;
    }

    public string GetContent(Locale locale)
    {
        WikiEntryLocaleData localized = FindLocalizedEntry(locale);
        return localized != null ? localized.Content : content ?? string.Empty;
    }

    public string GetImageCaption(Locale locale)
    {
        WikiEntryLocaleData localized = FindLocalizedEntry(locale);
        return localized != null ? localized.ImageCaption : imageCaption ?? string.Empty;
    }

    public IReadOnlyList<string> GetReferences(Locale locale)
    {
        WikiEntryLocaleData localized = FindLocalizedEntry(locale);
        return localized != null && HasReferenceEntries(localized.References)
            ? localized.References
            : references ?? Array.Empty<string>();
    }

    public IReadOnlyList<string> GetTags(Locale locale)
    {
        WikiEntryLocaleData localized = FindLocalizedEntry(locale);
        return localized != null && localized.Tags.Count > 0
            ? localized.Tags
            : tags ?? Array.Empty<string>();
    }

    public bool MatchesExact(string query)
    {
        string normalizedQuery = NormalizeSearchTerm(query);
        if (normalizedQuery.Length == 0)
            return false;

        string normalizedTitleQuery = NormalizeTitleSearchKey(normalizedQuery);
        if (string.Equals(
                NormalizeTitleSearchKey(EntryName),
                normalizedTitleQuery,
                StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                NormalizeTitleSearchKey(entryName),
                normalizedTitleQuery,
                StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        IReadOnlyList<string> searchTags = Tags;
        if (searchTags == null)
            return false;

        for (int i = 0; i < searchTags.Count; i++)
        {
            if (string.Equals(
                    NormalizeSearchTerm(searchTags[i]),
                    normalizedQuery,
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static string NormalizeSearchTerm(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    internal static string NormalizeTitleSearchKey(string value)
    {
        string normalized = NormalizeSearchTerm(value);
        if (normalized.Length == 0)
            return string.Empty;

        StringBuilder builder = new StringBuilder(normalized.Length);
        for (int i = 0; i < normalized.Length; i++)
        {
            if (!char.IsWhiteSpace(normalized[i]))
                builder.Append(normalized[i]);
        }

        return builder.ToString();
    }

    private WikiEntryLocaleData FindLocalizedEntry(Locale selectedLocale)
    {
        if (localizedEntries == null || localizedEntries.Length == 0)
            return null;

        string normalizedCode = GetLocaleCode(selectedLocale);
        if (!string.IsNullOrEmpty(normalizedCode))
        {
            for (int i = 0; i < localizedEntries.Length; i++)
            {
                WikiEntryLocaleData candidate = localizedEntries[i];
                if (candidate != null
                    && string.Equals(
                        GetLocaleCode(candidate.Locale),
                        normalizedCode,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }

            string languageCode = GetLanguageCode(normalizedCode);
            for (int i = 0; i < localizedEntries.Length; i++)
            {
                WikiEntryLocaleData candidate = localizedEntries[i];
                if (candidate != null
                    && string.Equals(
                        GetLanguageCode(GetLocaleCode(candidate.Locale)),
                        languageCode,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }
        }

        for (int i = 0; i < localizedEntries.Length; i++)
        {
            WikiEntryLocaleData candidate = localizedEntries[i];
            if (candidate != null && GetLanguageCode(GetLocaleCode(candidate.Locale)) == "ko")
                return candidate;
        }

        for (int i = 0; i < localizedEntries.Length; i++)
        {
            if (localizedEntries[i] != null)
                return localizedEntries[i];
        }

        return null;
    }

    private static Locale GetSelectedLocale()
    {
        if (!LocalizationSettings.HasSettings || LocalizationSettings.SelectedLocale == null)
            return null;

        return LocalizationSettings.SelectedLocale;
    }

    private static string GetLocaleCode(Locale locale)
    {
        string code = locale != null ? locale.Identifier.Code : string.Empty;
        return string.IsNullOrWhiteSpace(code)
            ? string.Empty
            : code.Trim().Replace('_', '-').ToLowerInvariant();
    }

    private static string GetLanguageCode(string localeCode)
    {
        if (string.IsNullOrEmpty(localeCode))
            return string.Empty;

        int separatorIndex = localeCode.IndexOf('-');
        return separatorIndex > 0 ? localeCode.Substring(0, separatorIndex) : localeCode;
    }

    private static bool HasReferenceEntries(IReadOnlyList<string> entries)
    {
        if (entries == null)
            return false;

        for (int i = 0; i < entries.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(entries[i]))
                return true;
        }

        return false;
    }
}
