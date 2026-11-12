using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Serialization;

[Serializable]
public sealed class EndingEpilogueParagraph
{
    [SerializeField] private LocalizedString text = new LocalizedString();
    [FormerlySerializedAs("korean"), SerializeField, HideInInspector, TextArea(3, 10)]
    private string legacyKorean;
    [FormerlySerializedAs("english"), SerializeField, HideInInspector, TextArea(3, 10)]
    private string legacyEnglish;
    [SerializeField, HideInInspector, TextArea(3, 10)]
    private string legacyJapanese;

    public string Korean => legacyKorean ?? string.Empty;
    public string English => legacyEnglish ?? string.Empty;
    public string Japanese => legacyJapanese ?? string.Empty;

    public string ResolveCurrentText()
    {
        string localizedText = EndingLocalizedStringUtility.Resolve(text);
        if (!string.IsNullOrWhiteSpace(localizedText))
            return localizedText;

        string localeCode = LocalizationSettings.SelectedLocale?.Identifier.Code;
        if (localeCode != null
            && localeCode.StartsWith("ja", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(Japanese))
        {
            return Japanese;
        }

        if (localeCode != null
            && localeCode.StartsWith("en", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(English))
        {
            return English;
        }

        if (localeCode != null
            && localeCode.StartsWith("ko", StringComparison.OrdinalIgnoreCase))
        {
            return Korean;
        }

        return Korean;
    }

#if UNITY_EDITOR
    public void Editor_Configure(string koreanText, string englishText)
    {
        Editor_Configure(koreanText, englishText, string.Empty);
    }

    public void Editor_Configure(
        string koreanText,
        string englishText,
        string japaneseText)
    {
        legacyKorean = koreanText ?? string.Empty;
        legacyEnglish = englishText ?? string.Empty;
        legacyJapanese = japaneseText ?? string.Empty;
    }

    public void Editor_ConfigureLocalization(Guid tableGuid, string key)
    {
        text = EndingLocalizedStringUtility.CreateReference(tableGuid, key);
    }
#endif
}

[Serializable]
public sealed class EndingEpilogueSlide
{
    [SerializeField] private Sprite image;
    [SerializeField] private List<EndingEpilogueParagraph> paragraphs = new();

    public Sprite Image => image;
    public IReadOnlyList<EndingEpilogueParagraph> Paragraphs => paragraphs;

#if UNITY_EDITOR
    public void Editor_Configure(
        Sprite sprite,
        IReadOnlyList<EndingEpilogueParagraph> slideParagraphs)
    {
        image = sprite;
        paragraphs = slideParagraphs != null
            ? new List<EndingEpilogueParagraph>(slideParagraphs)
            : new List<EndingEpilogueParagraph>();
    }

#endif
}

[CreateAssetMenu(
    fileName = "EndingEpilogueSequence",
    menuName = "Darkweb/Ending/Epilogue Sequence")]
public sealed class EndingEpilogueSequenceSO : ScriptableObject
{
    [Header("Content")]
    [SerializeField] private int endingNumber = 8;
    [SerializeField] private List<EndingEpilogueSlide> slides = new();
    [SerializeField] private List<EndingEpilogueParagraph> centeredParagraphs = new();

    [Header("Typing")]
    [SerializeField, Min(0f)] private float characterInterval = 0.045f;
    [SerializeField, Min(0f)] private float finalParagraphAutoAdvanceDelay = 4f;

    [Header("CRT Transition")]
    [SerializeField, Min(0f)] private float initialBlackDuration = 0.35f;
    [SerializeField, Min(0f)] private float screenFadeInDuration = 0.35f;
    [SerializeField, Min(0f)] private float staticTransitionDuration = 0.35f;
    [SerializeField, Range(0f, 1f)] private float staticAttackRatio = 0.25f;
    [SerializeField, Range(0f, 1f)] private float staticHoldRatio = 0.5f;
    [SerializeField, Min(0f)] private float finalBlackFadeDuration = 0.75f;
    [SerializeField, Min(0f)] private float finalBlackHoldDuration = 0.75f;

    public int EndingNumber => endingNumber;
    public IReadOnlyList<EndingEpilogueSlide> Slides => slides;
    public IReadOnlyList<EndingEpilogueParagraph> CenteredParagraphs => centeredParagraphs;
    public float CharacterInterval => Mathf.Max(0f, characterInterval);
    public float FinalParagraphAutoAdvanceDelay =>
        Mathf.Max(0f, finalParagraphAutoAdvanceDelay);
    public float InitialBlackDuration => Mathf.Max(0f, initialBlackDuration);
    public float ScreenFadeInDuration => Mathf.Max(0f, screenFadeInDuration);
    public float StaticTransitionDuration => Mathf.Max(0f, staticTransitionDuration);
    public float StaticAttackRatio => Mathf.Clamp01(staticAttackRatio);
    public float StaticHoldRatio => Mathf.Clamp(
        staticHoldRatio,
        0f,
        1f - StaticAttackRatio);
    public float FinalBlackFadeDuration => Mathf.Max(0f, finalBlackFadeDuration);
    public float FinalBlackHoldDuration => Mathf.Max(0f, finalBlackHoldDuration);

#if UNITY_EDITOR
    public void Editor_Configure(
        int number,
        IReadOnlyList<EndingEpilogueSlide> sequenceSlides)
    {
        Editor_Configure(number, sequenceSlides, null);
    }

    public void Editor_Configure(
        int number,
        IReadOnlyList<EndingEpilogueSlide> sequenceSlides,
        IReadOnlyList<EndingEpilogueParagraph> sequenceCenteredParagraphs)
    {
        endingNumber = number;
        slides = sequenceSlides != null
            ? new List<EndingEpilogueSlide>(sequenceSlides)
            : new List<EndingEpilogueSlide>();
        centeredParagraphs = sequenceCenteredParagraphs != null
            ? new List<EndingEpilogueParagraph>(sequenceCenteredParagraphs)
            : new List<EndingEpilogueParagraph>();
    }

    public void Editor_ConfigureLocalization(Guid tableGuid, string prefix)
    {
        for (int slideIndex = 0; slideIndex < slides.Count; slideIndex++)
        {
            EndingEpilogueSlide slide = slides[slideIndex];
            if (slide?.Paragraphs == null)
                continue;

            for (int paragraphIndex = 0;
                 paragraphIndex < slide.Paragraphs.Count;
                 paragraphIndex++)
            {
                slide.Paragraphs[paragraphIndex]?.Editor_ConfigureLocalization(
                    tableGuid,
                    $"{prefix}.slide.{slideIndex + 1}.paragraph.{paragraphIndex + 1}");
            }
        }

        for (int paragraphIndex = 0;
             paragraphIndex < centeredParagraphs.Count;
             paragraphIndex++)
        {
            centeredParagraphs[paragraphIndex]?.Editor_ConfigureLocalization(
                tableGuid,
                $"{prefix}.centered.paragraph.{paragraphIndex + 1}");
        }
    }
#endif
}
