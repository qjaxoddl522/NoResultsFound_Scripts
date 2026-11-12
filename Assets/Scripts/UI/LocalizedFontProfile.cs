using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[CreateAssetMenu(
    fileName = "LocalizedFontProfile",
    menuName = "Darkweb/Localization/Localized Font Profile")]
public sealed class LocalizedFontProfile : ScriptableObject
{
    [Serializable]
    public sealed class FontMapping
    {
        [SerializeField] private TMP_FontAsset baseFont;
        [SerializeField] private TMP_FontAsset localizedFont;

        public TMP_FontAsset BaseFont => baseFont;
        public TMP_FontAsset LocalizedFont => localizedFont;

        public void SetBaseFont(TMP_FontAsset value)
        {
            baseFont = value;
        }

        public void SetLocalizedFont(TMP_FontAsset value)
        {
            localizedFont = value;
        }
    }

    [SerializeField] private string localeCode = "ja";
    [SerializeField] private Font defaultSourceFont;
    [SerializeField, Min(16)] private int samplingPointSize = 48;
    [SerializeField, Min(1)] private int atlasPadding = 5;
    [SerializeField, Min(256)] private int atlasSize = 4096;
    [SerializeField] private List<FontMapping> fontMappings = new List<FontMapping>();

    public string LocaleCode => localeCode;
    public Font DefaultSourceFont => defaultSourceFont;
    public int SamplingPointSize => samplingPointSize;
    public int AtlasPadding => atlasPadding;
    public int AtlasSize => atlasSize;
    public IReadOnlyList<FontMapping> FontMappings => fontMappings;

    public bool IsTargetLocale(string selectedLocaleCode)
    {
        if (string.IsNullOrEmpty(localeCode) || string.IsNullOrEmpty(selectedLocaleCode))
            return false;

        return string.Equals(localeCode, selectedLocaleCode, StringComparison.OrdinalIgnoreCase)
            || selectedLocaleCode.StartsWith(localeCode + "-", StringComparison.OrdinalIgnoreCase);
    }

    public bool TryGetMapping(TMP_FontAsset baseFont, out FontMapping mapping)
    {
        for (int i = 0; i < fontMappings.Count; i++)
        {
            FontMapping candidate = fontMappings[i];
            if (candidate != null && candidate.BaseFont == baseFont)
            {
                mapping = candidate;
                return true;
            }
        }

        mapping = null;
        return false;
    }

    public bool TryGetBaseMapping(TMP_FontAsset localizedFont, out FontMapping mapping)
    {
        for (int i = 0; i < fontMappings.Count; i++)
        {
            FontMapping candidate = fontMappings[i];
            if (candidate != null
                && candidate.LocalizedFont != null
                && candidate.LocalizedFont == localizedFont)
            {
                mapping = candidate;
                return true;
            }
        }

        mapping = null;
        return false;
    }

    public FontMapping EnsureBaseFont(TMP_FontAsset baseFont)
    {
        if (baseFont == null)
            return null;

        if (TryGetMapping(baseFont, out FontMapping existing))
            return existing;

        FontMapping mapping = new FontMapping();
        mapping.SetBaseFont(baseFont);
        fontMappings.Add(mapping);
        return mapping;
    }
}
