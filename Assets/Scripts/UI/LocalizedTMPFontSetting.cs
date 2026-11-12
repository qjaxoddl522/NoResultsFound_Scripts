using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using UnityEngine.Scripting.APIUpdating;

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
[MovedFrom(true, sourceNamespace: "", sourceAssembly: "Assembly-CSharp", sourceClassName: "LocalizedTMPFontSize")]
public sealed class LocalizedTMPFontSetting : MonoBehaviour
{
    private const string KoreanLanguageCode = "ko";

    [Serializable]
    private sealed class LocaleFontSize
    {
        [SerializeField] private string localeCode;
        [SerializeField, Min(1f)] private float fontSize = 18f;
        [SerializeField] private bool overrideCharacterSpacing;
        [SerializeField] private float characterSpacing;
        [SerializeField] private bool overrideWrapMix;
        [SerializeField, Range(0f, 1f)] private float wrapMix = 0.4f;

        public string LocaleCode => localeCode;
        public float FontSize => fontSize;
        public bool OverrideCharacterSpacing => overrideCharacterSpacing;
        public float CharacterSpacing => characterSpacing;
        public bool OverrideWrapMix => overrideWrapMix;
        public float WrapMix => wrapMix;
    }

    [SerializeField] private List<LocaleFontSize> localeFontSizes = new List<LocaleFontSize>();

    private TMP_Text targetText;
    private float koreanFontSize;
    private float koreanCharacterSpacing;
    private float koreanWrapMix;
    private bool hasCachedKoreanFontSize;

    private void Awake()
    {
        CacheTargetAndKoreanFontSize();
    }

    private void OnEnable()
    {
        CacheTargetAndKoreanFontSize();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        Refresh();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
    }

    public void Refresh()
    {
        Apply(LocalizationSettings.SelectedLocale);
    }

    private void HandleSelectedLocaleChanged(Locale locale)
    {
        Apply(locale);
    }

    private void Apply(Locale locale)
    {
        CacheTargetAndKoreanFontSize();
        if (targetText == null)
            return;

        float fontSize = ResolveFontSize(locale);
        targetText.fontSize = fontSize;
        targetText.characterSpacing = ResolveCharacterSpacing(locale);
        targetText.wordWrappingRatios = ResolveWrapMix(locale);

        if (targetText.enableAutoSizing)
            targetText.fontSizeMax = Mathf.Max(targetText.fontSizeMin, fontSize);

        // Do not build the mesh here. OnEnable can run before
        // LocalizedFontManager replaces the font and atlas material, and an
        // early mesh build makes TMP cache its overflow ellipsis from the
        // previous font. Mark it dirty so the final localized font is used.
        targetText.SetVerticesDirty();
        LayoutRebuilder.MarkLayoutForRebuild(targetText.rectTransform);
    }

    private float ResolveFontSize(Locale locale)
    {
        string localeCode = locale != null ? locale.Identifier.Code : string.Empty;
        if (IsKorean(localeCode))
            return Mathf.Max(1f, koreanFontSize);

        if (localeFontSizes != null)
        {
            for (int i = 0; i < localeFontSizes.Count; i++)
            {
                LocaleFontSize entry = localeFontSizes[i];
                if (entry != null && string.Equals(entry.LocaleCode, localeCode, StringComparison.OrdinalIgnoreCase))
                    return Mathf.Max(1f, entry.FontSize);
            }

            for (int i = 0; i < localeFontSizes.Count; i++)
            {
                LocaleFontSize entry = localeFontSizes[i];
                if (entry != null && IsParentLocale(entry.LocaleCode, localeCode))
                    return Mathf.Max(1f, entry.FontSize);
            }
        }

        return Mathf.Max(1f, koreanFontSize);
    }

    private float ResolveCharacterSpacing(Locale locale)
    {
        string localeCode = locale != null ? locale.Identifier.Code : string.Empty;
        if (IsKorean(localeCode))
            return koreanCharacterSpacing;

        LocaleFontSize entry = FindLocaleEntry(localeCode);
        return entry != null && entry.OverrideCharacterSpacing
            ? entry.CharacterSpacing
            : koreanCharacterSpacing;
    }

    private float ResolveWrapMix(Locale locale)
    {
        string localeCode = locale != null ? locale.Identifier.Code : string.Empty;
        if (IsKorean(localeCode))
            return koreanWrapMix;

        LocaleFontSize entry = FindLocaleEntry(localeCode);
        return entry != null && entry.OverrideWrapMix
            ? Mathf.Clamp01(entry.WrapMix)
            : koreanWrapMix;
    }

    private LocaleFontSize FindLocaleEntry(string localeCode)
    {
        if (localeFontSizes == null)
            return null;

        for (int i = 0; i < localeFontSizes.Count; i++)
        {
            LocaleFontSize entry = localeFontSizes[i];
            if (entry != null && string.Equals(entry.LocaleCode, localeCode, StringComparison.OrdinalIgnoreCase))
                return entry;
        }

        for (int i = 0; i < localeFontSizes.Count; i++)
        {
            LocaleFontSize entry = localeFontSizes[i];
            if (entry != null && IsParentLocale(entry.LocaleCode, localeCode))
                return entry;
        }

        return null;
    }

    private void CacheTargetAndKoreanFontSize()
    {
        if (targetText == null)
            targetText = GetComponent<TMP_Text>();

        if (targetText == null || hasCachedKoreanFontSize)
            return;

        float configuredFontSize = targetText.enableAutoSizing && targetText.fontSizeMax > 0f
            ? targetText.fontSizeMax
            : targetText.fontSize;
        koreanFontSize = Mathf.Max(1f, configuredFontSize);
        koreanCharacterSpacing = targetText.characterSpacing;
        koreanWrapMix = targetText.wordWrappingRatios;
        hasCachedKoreanFontSize = true;
    }

    private static bool IsKorean(string localeCode)
    {
        return string.Equals(localeCode, KoreanLanguageCode, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(localeCode)
                && localeCode.StartsWith(KoreanLanguageCode + "-", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsParentLocale(string configuredCode, string selectedCode)
    {
        return !string.IsNullOrEmpty(configuredCode)
            && !string.IsNullOrEmpty(selectedCode)
            && selectedCode.StartsWith(configuredCode + "-", StringComparison.OrdinalIgnoreCase);
    }
}
