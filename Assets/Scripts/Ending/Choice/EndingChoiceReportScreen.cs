using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class EndingChoiceReportScreen : MonoBehaviour
{
    private readonly struct TypingTiming
    {
        public TypingTiming(float characterDelay, float pauseScale)
        {
            CharacterDelay = characterDelay;
            PauseScale = pauseScale;
        }

        public float CharacterDelay { get; }
        public float PauseScale { get; }
    }

    private sealed class TypingClock
    {
        private readonly float startedAt = Time.unscaledTime;

        public float ScheduledElapsed { get; private set; }
        public float ActualElapsed => Time.unscaledTime - startedAt;

        public void Schedule(float duration)
        {
            ScheduledElapsed += Mathf.Max(0f, duration);
        }

        public void Resynchronize()
        {
            ScheduledElapsed = ActualElapsed;
        }
    }

    private static bool DebugFastForwardEnabled =>
        ChatScenarioSession.DebugAutoAdvanceEnabled;

    [Header("Scene UI")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private RectTransform bodyViewport;
    [SerializeField] private TMP_Text bodyText;

    [Header("Chinese Bold Typeface")]
    [SerializeField] private TMP_FontAsset simplifiedChineseRegularFont;
    [SerializeField] private TMP_FontAsset simplifiedChineseBoldFont;
    [SerializeField] private TMP_FontAsset traditionalChineseRegularFont;
    [SerializeField] private TMP_FontAsset traditionalChineseBoldFont;

    [Header("Document Layout")]
    [SerializeField, Min(0f)] private float titleBodySpacing = 42f;
    [SerializeField, Min(0f)] private float documentBottomPadding = 48f;

    [Header("Paragraph Continue")]
    [SerializeField] private TMP_FontAsset continueIndicatorFont;
    [SerializeField, Min(0f)] private float continueIndicatorTopSpacing = 14f;
    [SerializeField, Min(1f)] private float continueIndicatorWidth = 60f;
    [SerializeField, Min(1f)] private float continueIndicatorHeight = 40f;
    [SerializeField, Min(1f)] private float continueIndicatorFontSize = 26f;
    [SerializeField] private Color continueIndicatorColor = Color.white;

    [Header("Typing Sound")]
    [SerializeField, Min(1)]
    [Tooltip(
        "Play one keyboard sound for every N visible characters. " +
        "Spaces and line breaks are not counted.")]
    private int typingSoundCharacterInterval = 1;
    [SerializeField, Min(0f)]
    [Tooltip(
        "Minimum time between typing sounds. Characters may appear faster than this, " +
        "but sounds will not play more frequently.")]
    private float minimumTypingSoundInterval = 0.06f;

    private Coroutine typingRoutine;
    private Action completed;
    private bool programmaticTypingStarted;
    private int typingSoundCharacterCount;
    private float lastTypingSoundTime = float.NegativeInfinity;
    private RectTransform documentContent;
    private TMP_Text continueIndicator;
    private Button continueButton;
    private float bodyTopOffset;
    private bool documentHierarchyPrepared;
    private bool reportInputEnabled;
    private bool waitingForParagraphAdvance;
    private bool paragraphAdvanceRequested;
    private TMP_FontAsset activeChineseRegularFont;
    private TMP_FontWeightPair previousChineseBoldWeight;
    private bool chineseBoldTypefaceApplied;

    public TMP_Text TitleText => titleText;
    public RectTransform BodyViewport => bodyViewport;
    public TMP_Text BodyText => bodyText;

    private void Update()
    {
        if (!reportInputEnabled
            || !waitingForParagraphAdvance
            || DebugFastForwardEnabled)
            return;

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
            RequestParagraphAdvance();
    }

    public bool Begin(
        string title,
        string body,
        float typingStartDelay,
        float typingDuration,
        float sentenceEndDelay,
        float paragraphDelay,
        float headingEndDelay,
        Action completedCallback)
    {
        if (!isActiveAndEnabled
            || titleText == null
            || bodyViewport == null
            || bodyText == null
            || typingRoutine != null)
        {
            return false;
        }

        ApplyChineseBoldTypeface();
        titleText.text = title ?? string.Empty;
        bodyText.text = body ?? string.Empty;
        EnsureDocumentHierarchy();
        RebuildDocumentLayout();
        titleText.maxVisibleCharacters = 0;
        bodyText.maxVisibleCharacters = 0;
        SetContinueIndicatorVisible(false);
        ResetDocumentScroll();
        titleText.ForceMeshUpdate();
        bodyText.ForceMeshUpdate();
        LayoutRebuilder.ForceRebuildLayoutImmediate(bodyText.rectTransform);

        completed = completedCallback;
        typingRoutine = StartCoroutine(TypeReport(
            typingStartDelay,
            typingDuration,
            sentenceEndDelay,
            paragraphDelay,
            headingEndDelay));
        return true;
    }

    private void OnDisable()
    {
        EndTypingSound();

        if (typingRoutine != null)
            StopCoroutine(typingRoutine);

        typingRoutine = null;
        completed = null;
        reportInputEnabled = false;
        waitingForParagraphAdvance = false;
        paragraphAdvanceRequested = false;
        RestoreChineseBoldTypeface();
        if (titleText != null)
            titleText.maxVisibleCharacters = 0;
        if (bodyText != null)
            bodyText.maxVisibleCharacters = 0;
        SetContinueIndicatorVisible(false);
        ResetDocumentScroll();
    }

    private void ApplyChineseBoldTypeface()
    {
        RestoreChineseBoldTypeface();

        string localeCode = LocalizationSettings.SelectedLocale?.Identifier.Code;
        TMP_FontAsset regularFont;
        TMP_FontAsset boldFont;
        if (string.Equals(
                localeCode,
                "zh-Hans",
                StringComparison.OrdinalIgnoreCase))
        {
            regularFont = simplifiedChineseRegularFont;
            boldFont = simplifiedChineseBoldFont;
        }
        else if (string.Equals(
                     localeCode,
                     "zh-Hant",
                     StringComparison.OrdinalIgnoreCase))
        {
            regularFont = traditionalChineseRegularFont;
            boldFont = traditionalChineseBoldFont;
        }
        else
        {
            return;
        }

        TMP_FontWeightPair[] weights = regularFont != null
            ? regularFont.fontWeightTable
            : null;
        const int boldWeightIndex = 7;
        if (boldFont == null || weights == null || weights.Length <= boldWeightIndex)
        {
            Debug.LogWarning(
                $"[{nameof(EndingChoiceReportScreen)}] Chinese Bold font is not configured "
                + $"for Locale '{localeCode}'. Falling back to TMP synthetic Bold.",
                this);
            return;
        }

        activeChineseRegularFont = regularFont;
        previousChineseBoldWeight = weights[boldWeightIndex];
        TMP_FontWeightPair endingBoldWeight = previousChineseBoldWeight;
        endingBoldWeight.regularTypeface = boldFont;
        weights[boldWeightIndex] = endingBoldWeight;
        regularFont.ReadFontAssetDefinition();
        chineseBoldTypefaceApplied = true;
    }

    private void RestoreChineseBoldTypeface()
    {
        if (!chineseBoldTypefaceApplied || activeChineseRegularFont == null)
            return;

        TMP_FontWeightPair[] weights = activeChineseRegularFont.fontWeightTable;
        const int boldWeightIndex = 7;
        if (weights != null && weights.Length > boldWeightIndex)
        {
            weights[boldWeightIndex] = previousChineseBoldWeight;
            activeChineseRegularFont.ReadFontAssetDefinition();
        }

        activeChineseRegularFont = null;
        previousChineseBoldWeight = default;
        chineseBoldTypefaceApplied = false;
    }

    private IEnumerator TypeReport(
        float typingStartDelay,
        float typingDuration,
        float sentenceEndDelay,
        float paragraphDelay,
        float headingEndDelay)
    {
        yield return WaitForPlaybackDelay(typingStartDelay);

        TypingTiming timing = CalculateTypingTiming(
            typingDuration,
            sentenceEndDelay,
            paragraphDelay,
            headingEndDelay);

        typingSoundCharacterCount = 0;
        lastTypingSoundTime = float.NegativeInfinity;
        if (!DebugFastForwardEnabled)
            BeginTypingSound();

        TypingClock clock = new TypingClock();

        reportInputEnabled = true;
        yield return TypeText(
            titleText,
            false,
            false,
            clock,
            timing,
            sentenceEndDelay,
            0f,
            0f);
        clock.Schedule(Mathf.Max(0f, headingEndDelay) * timing.PauseScale);
        yield return WaitForTypingClock(clock);
        yield return TypeText(
            bodyText,
            true,
            true,
            clock,
            timing,
            sentenceEndDelay,
            paragraphDelay,
            headingEndDelay);

        EndTypingSound();
        reportInputEnabled = false;
        waitingForParagraphAdvance = false;
        SetContinueIndicatorVisible(false);

        typingRoutine = null;
        Action callback = completed;
        completed = null;
        callback?.Invoke();
    }

    private IEnumerator TypeText(
        TMP_Text target,
        bool scrollDocument,
        bool pauseAfterParagraphs,
        TypingClock clock,
        TypingTiming timing,
        float sentenceEndDelay,
        float paragraphDelay,
        float headingEndDelay)
    {
        int previousMaxVisibleCharacters = target.maxVisibleCharacters;
        target.maxVisibleCharacters = int.MaxValue;
        target.ForceMeshUpdate();
        int characterCount = target.textInfo.characterCount;
        bool[] typingSoundVisibility = new bool[characterCount];
        for (int index = 0; index < characterCount; index++)
            typingSoundVisibility[index] = target.textInfo.characterInfo[index].isVisible;

        target.maxVisibleCharacters = previousMaxVisibleCharacters;
        target.ForceMeshUpdate();

        List<int> sectionEnds = BuildTypingSectionEnds(
            target,
            pauseAfterParagraphs);
        int sectionStart = 0;
        for (int sectionIndex = 0; sectionIndex < sectionEnds.Count; sectionIndex++)
        {
            int sectionEnd = sectionEnds[sectionIndex];
            int lastSectionCharacter = FindLastNonWhitespaceCharacterIndex(
                target,
                sectionStart,
                sectionEnd);

            for (int index = sectionStart; index < sectionEnd; index++)
            {
                if (DebugFastForwardEnabled)
                {
                    target.maxVisibleCharacters = sectionEnd;
                    if (scrollDocument)
                    {
                        ScrollDocumentToBodyCharacter(
                            FindLastNonWhitespaceCharacterIndex(
                                target,
                                sectionStart,
                                sectionEnd));
                    }
                    break;
                }

                target.maxVisibleCharacters = index + 1;
                if (scrollDocument)
                    ScrollDocumentToBodyCharacter(index);

                TMP_CharacterInfo characterInfo = target.textInfo.characterInfo[index];
                if (typingSoundVisibility[index])
                {
                    typingSoundCharacterCount++;
                    int soundInterval = Mathf.Max(1, typingSoundCharacterInterval);
                    float minimumSoundInterval = Mathf.Max(0f, minimumTypingSoundInterval);
                    bool intervalElapsed = Time.unscaledTime - lastTypingSoundTime
                        >= minimumSoundInterval;
                    if ((typingSoundCharacterCount - 1) % soundInterval == 0
                        && intervalElapsed)
                    {
                        SoundEventRouter.PlayProgrammaticTypingKey();
                        lastTypingSoundTime = Time.unscaledTime;
                    }
                }

                if (pauseAfterParagraphs && index >= lastSectionCharacter)
                {
                    // The paragraph is readable as soon as its final visible
                    // character appears. Reveal trailing line breaks and show
                    // the continue indicator in the same frame instead of
                    // waiting through sentence/paragraph punctuation delays.
                    target.maxVisibleCharacters = sectionEnd;
                    if (scrollDocument)
                        ScrollDocumentToBodyCharacter(lastSectionCharacter);
                    break;
                }

                float delay = timing.CharacterDelay;
                if (IsSentenceEnding(characterInfo.character))
                    delay += Mathf.Max(0f, sentenceEndDelay) * timing.PauseScale;
                if (IsParagraphBreak(target, index))
                    delay += Mathf.Max(0f, paragraphDelay) * timing.PauseScale;
                if (IsHeadingEnding(target, index))
                    delay += Mathf.Max(0f, headingEndDelay) * timing.PauseScale;

                clock.Schedule(delay);
                yield return WaitForTypingClock(clock);
            }

            target.maxVisibleCharacters = sectionEnd;

            if (pauseAfterParagraphs && !DebugFastForwardEnabled)
            {
                EndTypingSound();
                int lastCharacter = FindLastNonWhitespaceCharacterIndex(
                    target,
                    sectionStart,
                    sectionEnd);
                ShowContinueIndicatorAfterCharacter(lastCharacter);
                yield return WaitForParagraphAdvance();
                SetContinueIndicatorVisible(false);
                clock.Resynchronize();

                if (sectionIndex < sectionEnds.Count - 1)
                    BeginTypingSound();
            }

            sectionStart = sectionEnd;
        }

        target.maxVisibleCharacters = characterCount;
        if (scrollDocument)
        {
            ScrollDocumentToBodyCharacter(
                FindLastNonWhitespaceCharacterIndex(target, 0, characterCount));
        }
    }

    private TypingTiming CalculateTypingTiming(
        float typingDuration,
        float sentenceEndDelay,
        float paragraphDelay,
        float headingEndDelay)
    {
        float duration = Mathf.Max(0f, typingDuration);
        int characterCount = GetCharacterCount(titleText) + GetCharacterCount(bodyText);

        float pauseDuration = Mathf.Max(0f, headingEndDelay);
        pauseDuration += CalculateTextPauseDuration(
            titleText,
            sentenceEndDelay,
            0f,
            0f);
        pauseDuration += CalculateTextPauseDuration(
            bodyText,
            sentenceEndDelay,
            paragraphDelay,
            headingEndDelay);

        if (pauseDuration > duration && pauseDuration > 0f)
            return new TypingTiming(0f, duration / pauseDuration);

        float characterDelay = characterCount > 0
            ? (duration - pauseDuration) / characterCount
            : 0f;
        return new TypingTiming(Mathf.Max(0f, characterDelay), 1f);
    }

    private static int GetCharacterCount(TMP_Text target)
    {
        if (target == null)
            return 0;

        int previousMaxVisibleCharacters = target.maxVisibleCharacters;
        target.maxVisibleCharacters = int.MaxValue;
        target.ForceMeshUpdate();
        int characterCount = target.textInfo.characterCount;
        target.maxVisibleCharacters = previousMaxVisibleCharacters;
        target.ForceMeshUpdate();
        return characterCount;
    }

    private static float CalculateTextPauseDuration(
        TMP_Text target,
        float sentenceEndDelay,
        float paragraphDelay,
        float headingEndDelay)
    {
        if (target == null)
            return 0f;

        int previousMaxVisibleCharacters = target.maxVisibleCharacters;
        target.maxVisibleCharacters = int.MaxValue;
        target.ForceMeshUpdate();

        float pauseDuration = 0f;
        for (int index = 0; index < target.textInfo.characterCount; index++)
        {
            if (IsSentenceEnding(target.textInfo.characterInfo[index].character))
                pauseDuration += Mathf.Max(0f, sentenceEndDelay);
            if (IsParagraphBreak(target, index))
                pauseDuration += Mathf.Max(0f, paragraphDelay);
            if (IsHeadingEnding(target, index))
                pauseDuration += Mathf.Max(0f, headingEndDelay);
        }

        target.maxVisibleCharacters = previousMaxVisibleCharacters;
        target.ForceMeshUpdate();
        return pauseDuration;
    }

    private static List<int> BuildTypingSectionEnds(
        TMP_Text target,
        bool splitParagraphs)
    {
        var sectionEnds = new List<int>();
        if (target == null)
            return sectionEnds;

        int characterCount = target.textInfo.characterCount;
        if (!splitParagraphs)
        {
            sectionEnds.Add(characterCount);
            return sectionEnds;
        }

        int sectionStart = 0;
        for (int index = 0; index < characterCount; index++)
        {
            if (target.textInfo.characterInfo[index].character != '\n')
                continue;

            int newlineRunEnd = index + 1;
            while (newlineRunEnd < characterCount
                   && target.textInfo.characterInfo[newlineRunEnd].character == '\n')
            {
                newlineRunEnd++;
            }

            if (newlineRunEnd - index < 2)
                continue;

            // A bold-only block is a section heading. Keep it attached to the
            // prose paragraph that follows so the player advances after actual
            // reading content rather than after a heading by itself.
            if (!IsBoldOnlyBlock(target, sectionStart, index))
            {
                sectionEnds.Add(newlineRunEnd);
                sectionStart = newlineRunEnd;
            }

            index = newlineRunEnd - 1;
        }

        if (sectionEnds.Count == 0
            || sectionEnds[sectionEnds.Count - 1] < characterCount)
        {
            sectionEnds.Add(characterCount);
        }

        return sectionEnds;
    }

    private static bool IsBoldOnlyBlock(TMP_Text target, int start, int end)
    {
        bool foundVisibleCharacter = false;
        int safeStart = Mathf.Clamp(start, 0, target.textInfo.characterCount);
        int safeEnd = Mathf.Clamp(end, safeStart, target.textInfo.characterCount);
        for (int index = safeStart; index < safeEnd; index++)
        {
            TMP_CharacterInfo characterInfo = target.textInfo.characterInfo[index];
            if (char.IsWhiteSpace(characterInfo.character))
                continue;

            foundVisibleCharacter = true;
            if ((characterInfo.style & FontStyles.Bold) == 0)
                return false;
        }

        return foundVisibleCharacter;
    }

    private static int FindLastNonWhitespaceCharacterIndex(
        TMP_Text target,
        int start,
        int end)
    {
        if (target == null || target.textInfo.characterCount == 0)
            return -1;

        int safeStart = Mathf.Clamp(start, 0, target.textInfo.characterCount - 1);
        int safeEnd = Mathf.Clamp(end, safeStart + 1, target.textInfo.characterCount);
        for (int index = safeEnd - 1; index >= safeStart; index--)
        {
            if (!char.IsWhiteSpace(target.textInfo.characterInfo[index].character))
                return index;
        }

        return safeEnd - 1;
    }

    private void BeginTypingSound()
    {
        if (programmaticTypingStarted)
            return;

        programmaticTypingStarted = true;
        SoundEventRouter.BeginProgrammaticTyping();
    }

    private void EndTypingSound()
    {
        if (!programmaticTypingStarted)
            return;

        programmaticTypingStarted = false;
        SoundEventRouter.EndProgrammaticTyping();
    }

    private static bool IsParagraphBreak(TMP_Text target, int index)
    {
        if (target == null
            || index < 0
            || index >= target.textInfo.characterCount
            || target.textInfo.characterInfo[index].character != '\n')
        {
            return false;
        }

        int next = index + 1;
        return next < target.textInfo.characterCount
            && target.textInfo.characterInfo[next].character == '\n';
    }

    private static bool IsHeadingEnding(TMP_Text target, int index)
    {
        if (target == null || index < 0 || index >= target.textInfo.characterCount)
            return false;

        TMP_CharacterInfo current = target.textInfo.characterInfo[index];
        if ((current.style & FontStyles.Bold) == 0 || char.IsWhiteSpace(current.character))
            return false;

        for (int next = index + 1; next < target.textInfo.characterCount; next++)
        {
            TMP_CharacterInfo candidate = target.textInfo.characterInfo[next];
            if (char.IsWhiteSpace(candidate.character))
                continue;

            return (candidate.style & FontStyles.Bold) == 0;
        }

        return true;
    }

    private void RequestParagraphAdvance()
    {
        if (!waitingForParagraphAdvance)
            return;

        paragraphAdvanceRequested = true;
        SoundEventRouter.PlayTypingKeyOnce();
    }

    private IEnumerator WaitForParagraphAdvance()
    {
        paragraphAdvanceRequested = false;
        waitingForParagraphAdvance = true;
        while (!paragraphAdvanceRequested && !DebugFastForwardEnabled)
            yield return null;

        waitingForParagraphAdvance = false;
        paragraphAdvanceRequested = false;
    }

    private void EnsureDocumentHierarchy()
    {
        if (documentHierarchyPrepared
            || titleText == null
            || bodyViewport == null
            || bodyText == null)
        {
            return;
        }

        RectTransform titleRect = titleText.rectTransform;
        RectTransform bodyRect = bodyText.rectTransform;
        RectTransform commonParent = bodyViewport.parent as RectTransform;
        if (commonParent != null && titleRect.parent == commonParent)
            ExpandViewportToIncludeTitle(commonParent, titleRect);

        GameObject contentObject = new GameObject(
            "DocumentContent",
            typeof(RectTransform));
        contentObject.layer = bodyViewport.gameObject.layer;
        documentContent = contentObject.GetComponent<RectTransform>();
        documentContent.SetParent(bodyViewport, false);
        documentContent.anchorMin = new Vector2(0f, 1f);
        documentContent.anchorMax = new Vector2(1f, 1f);
        documentContent.pivot = new Vector2(0.5f, 1f);
        documentContent.anchoredPosition = Vector2.zero;
        documentContent.sizeDelta = Vector2.zero;

        titleRect.SetParent(documentContent, false);
        ConfigureTopStretchedRect(titleRect);
        bodyRect.SetParent(documentContent, false);
        ConfigureTopStretchedRect(bodyRect);

        ContentSizeFitter bodyFitter = bodyText.GetComponent<ContentSizeFitter>();
        if (bodyFitter != null)
            bodyFitter.enabled = false;

        CreateContinueIndicator();
        documentHierarchyPrepared = true;
    }

    private void ExpandViewportToIncludeTitle(
        RectTransform commonParent,
        RectTransform titleRect)
    {
        Rect viewportBounds = GetRectInParentSpace(bodyViewport, commonParent);
        Rect titleBounds = GetRectInParentSpace(titleRect, commonParent);
        float xMin = Mathf.Min(viewportBounds.xMin, titleBounds.xMin);
        float xMax = Mathf.Max(viewportBounds.xMax, titleBounds.xMax);
        float yMin = Mathf.Min(viewportBounds.yMin, titleBounds.yMin);
        float yMax = Mathf.Max(viewportBounds.yMax, titleBounds.yMax);
        var combined = Rect.MinMaxRect(xMin, yMin, xMax, yMax);

        bodyViewport.anchorMin = new Vector2(0.5f, 0.5f);
        bodyViewport.anchorMax = new Vector2(0.5f, 0.5f);
        bodyViewport.pivot = new Vector2(0.5f, 0.5f);
        bodyViewport.sizeDelta = combined.size;

        Vector2 parentAnchorCenter = new Vector2(
            Mathf.Lerp(commonParent.rect.xMin, commonParent.rect.xMax, 0.5f),
            Mathf.Lerp(commonParent.rect.yMin, commonParent.rect.yMax, 0.5f));
        bodyViewport.anchoredPosition = combined.center - parentAnchorCenter;
    }

    private static Rect GetRectInParentSpace(
        RectTransform rect,
        RectTransform parent)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        Vector3 first = parent.InverseTransformPoint(corners[0]);
        float xMin = first.x;
        float xMax = first.x;
        float yMin = first.y;
        float yMax = first.y;
        for (int index = 1; index < corners.Length; index++)
        {
            Vector3 local = parent.InverseTransformPoint(corners[index]);
            xMin = Mathf.Min(xMin, local.x);
            xMax = Mathf.Max(xMax, local.x);
            yMin = Mathf.Min(yMin, local.y);
            yMax = Mathf.Max(yMax, local.y);
        }

        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }

    private static void ConfigureTopStretchedRect(RectTransform rect)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private void RebuildDocumentLayout()
    {
        if (documentContent == null || titleText == null || bodyText == null)
            return;

        Canvas.ForceUpdateCanvases();
        float width = Mathf.Max(1f, bodyViewport.rect.width);
        float titleHeight = Mathf.Ceil(titleText.GetPreferredValues(
            titleText.text,
            width,
            Mathf.Infinity).y);
        titleHeight = Mathf.Max(titleHeight, titleText.fontSize * 1.25f);

        RectTransform titleRect = titleText.rectTransform;
        titleRect.sizeDelta = new Vector2(0f, titleHeight);
        titleRect.anchoredPosition = Vector2.zero;

        bodyTopOffset = titleHeight + Mathf.Max(0f, titleBodySpacing);
        float bodyHeight = Mathf.Ceil(bodyText.GetPreferredValues(
            bodyText.text,
            width,
            Mathf.Infinity).y);
        bodyHeight = Mathf.Max(bodyHeight, bodyText.fontSize * 1.5f);

        RectTransform bodyRect = bodyText.rectTransform;
        bodyRect.sizeDelta = new Vector2(0f, bodyHeight);
        bodyRect.anchoredPosition = new Vector2(0f, -bodyTopOffset);

        float indicatorReserve = Mathf.Max(0f, continueIndicatorTopSpacing)
            + Mathf.Max(1f, continueIndicatorHeight);
        float contentHeight = bodyTopOffset
            + bodyHeight
            + indicatorReserve
            + Mathf.Max(0f, documentBottomPadding);
        contentHeight = Mathf.Max(contentHeight, bodyViewport.rect.height);
        documentContent.sizeDelta = new Vector2(0f, contentHeight);

        LayoutRebuilder.ForceRebuildLayoutImmediate(titleRect);
        LayoutRebuilder.ForceRebuildLayoutImmediate(bodyRect);
        LayoutRebuilder.ForceRebuildLayoutImmediate(documentContent);
        titleText.ForceMeshUpdate();
        bodyText.ForceMeshUpdate();
    }

    private void CreateContinueIndicator()
    {
        GameObject indicatorObject = new GameObject(
            "ContinueIndicator",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI),
            typeof(Button));
        indicatorObject.layer = documentContent.gameObject.layer;
        indicatorObject.transform.SetParent(documentContent, false);

        continueIndicator = indicatorObject.GetComponent<TextMeshProUGUI>();
        continueIndicator.text = "\u25bc";
        continueIndicator.font = continueIndicatorFont != null
            ? continueIndicatorFont
            : (titleText.font != null ? titleText.font : bodyText.font);
        continueIndicator.fontSize = Mathf.Max(1f, continueIndicatorFontSize);
        continueIndicator.color = continueIndicatorColor;
        continueIndicator.alignment = TextAlignmentOptions.Center;
        continueIndicator.textWrappingMode = TextWrappingModes.NoWrap;
        continueIndicator.overflowMode = TextOverflowModes.Overflow;
        continueIndicator.raycastTarget = true;

        RectTransform indicatorRect = continueIndicator.rectTransform;
        indicatorRect.anchorMin = new Vector2(0.5f, 1f);
        indicatorRect.anchorMax = new Vector2(0.5f, 1f);
        indicatorRect.pivot = new Vector2(0.5f, 1f);
        indicatorRect.sizeDelta = new Vector2(
            Mathf.Max(1f, continueIndicatorWidth),
            Mathf.Max(1f, continueIndicatorHeight));

        continueButton = indicatorObject.GetComponent<Button>();
        continueButton.targetGraphic = continueIndicator;
        continueButton.transition = Selectable.Transition.None;
        continueButton.navigation = new Navigation { mode = Navigation.Mode.None };
        continueButton.onClick.AddListener(RequestParagraphAdvance);
        indicatorObject.SetActive(false);
    }

    private void ShowContinueIndicatorAfterCharacter(int index)
    {
        if (continueIndicator == null
            || !TryGetBodyCharacterDistanceFromTop(index, out float distance))
        {
            return;
        }

        float indicatorTop = distance + Mathf.Max(0f, continueIndicatorTopSpacing);
        RectTransform indicatorRect = continueIndicator.rectTransform;
        indicatorRect.anchoredPosition = new Vector2(0f, -indicatorTop);
        SetContinueIndicatorVisible(true);
        ScrollDocumentToDistance(
            indicatorTop + Mathf.Max(1f, continueIndicatorHeight));
    }

    private void SetContinueIndicatorVisible(bool visible)
    {
        if (continueIndicator != null)
            continueIndicator.gameObject.SetActive(visible);
    }

    private void ScrollDocumentToBodyCharacter(int index)
    {
        if (bodyViewport == null
            || documentContent == null
            || bodyText == null
            || index < 0
            || index >= bodyText.textInfo.characterCount)
        {
            return;
        }

        if (!TryGetBodyCharacterDistanceFromTop(index, out float distanceFromTop))
            return;

        ScrollDocumentToDistance(distanceFromTop);
    }

    private bool TryGetBodyCharacterDistanceFromTop(
        int index,
        out float distanceFromTop)
    {
        distanceFromTop = 0f;
        if (bodyText == null
            || index < 0
            || index >= bodyText.textInfo.characterCount)
        {
            return false;
        }

        TMP_CharacterInfo characterInfo = bodyText.textInfo.characterInfo[index];
        int lineNumber = characterInfo.lineNumber;
        if (lineNumber < 0 || lineNumber >= bodyText.textInfo.lineCount)
            return false;

        float lineBottom = bodyText.textInfo.lineInfo[lineNumber].descender;
        distanceFromTop = bodyTopOffset
            + bodyText.rectTransform.rect.yMax
            - lineBottom;
        return true;
    }

    private void ScrollDocumentToDistance(float distanceFromTop)
    {
        if (bodyViewport == null || documentContent == null)
            return;

        float target = Mathf.Max(
            0f,
            distanceFromTop - bodyViewport.rect.height + 48f);
        float maximum = Mathf.Max(
            0f,
            documentContent.rect.height - bodyViewport.rect.height);
        Vector2 position = documentContent.anchoredPosition;
        float clampedTarget = Mathf.Clamp(target, 0f, maximum);

        position.y = Mathf.Max(position.y, clampedTarget);
        documentContent.anchoredPosition = position;
    }

    private void ResetDocumentScroll()
    {
        if (documentContent == null)
            return;

        Vector2 position = documentContent.anchoredPosition;
        position.y = 0f;
        documentContent.anchoredPosition = position;
    }

    private static bool IsSentenceEnding(char character)
    {
        return character == '.'
            || character == '!'
            || character == '?'
            || character == '\u3002'
            || character == '\uff01'
            || character == '\uff1f';
    }

    private static IEnumerator WaitForPlaybackDelay(float duration)
    {
        float elapsed = 0f;
        duration = Mathf.Max(0f, duration);
        while (elapsed < duration && !DebugFastForwardEnabled)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private static IEnumerator WaitForTypingClock(TypingClock clock)
    {
        if (clock == null)
            yield break;

        while (clock.ActualElapsed < clock.ScheduledElapsed
               && !DebugFastForwardEnabled)
        {
            yield return null;
        }
    }
}
