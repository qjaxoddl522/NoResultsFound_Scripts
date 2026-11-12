using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class EndingEpilogueSceneController : MonoBehaviour
{
    private const string PlayerNameToken = "{playerName}";
    private const string CrtStaticLoopKey = "ending-epilogue-crt-static";
    private const string CrtStaticHistoryKey = "ending-epilogue-crt-static-history";

    private static readonly int StaticStrengthId =
        Shader.PropertyToID("_StaticStrength");
    private static readonly int NoiseTimeId =
        Shader.PropertyToID("_NoiseTime");

    [Header("Flow")]
    [SerializeField] private string titleSceneName = "TitleScene";
    [SerializeField] private EndingEpilogueSequenceSO sealSequence;
    [SerializeField] private EndingEpilogueSequenceSO disclosureSequence;
    [SerializeField] private int editorPreviewEndingNumber = 8;

    [Header("Source Render")]
    [SerializeField] private Camera sourceCamera;
    [SerializeField] private Image photoImage;
    [SerializeField] private RawImage staticOverlay;
    [SerializeField] private Material staticMaterialTemplate;
    [SerializeField, Min(64)] private int renderTextureWidth = 1200;
    [SerializeField, Min(64)] private int renderTextureHeight = 900;

    [Header("CRT Audio")]
    [SerializeField] private GameObject soundEssentialsPrefab;
    [SerializeField, Min(0f)] private float crtStaticFadeDuration = 0.03f;

    [Header("BGM")]
    [SerializeField, Min(0f)] private float epilogueBgmFadeInDuration = 2f;
    [SerializeField, Min(0f)] private float epilogueBgmFadeOutDuration = 2f;

    [Header("CRT Presentation")]
    [SerializeField] private IntroNewsCrtPresenter crtPresenter;
    [SerializeField] private CanvasGroup crtScreenCanvasGroup;

    [Header("Narrative")]
    [SerializeField] private TMP_Text narrativeText;
    [SerializeField] private GameObject continueIndicator;
    [SerializeField] private CanvasGroup presentationCanvasGroup;
    [SerializeField] private Image fullscreenBlackout;
    [SerializeField, Min(0f)]
    [Tooltip("Seconds between visible characters. Set to 0 for instant text.")]
    private float characterInterval = 0.045f;
    [SerializeField, Min(0f)]
    [Tooltip(
        "Delay after clearing a completed paragraph before the next paragraph starts. " +
        "Set to 0 for an immediate transition.")]
    private float paragraphTransitionDelay = 0.15f;
    [SerializeField, Min(0f)]
    [Tooltip(
        "Delay after static clears before the first paragraph of a slide starts. " +
        "Set to 0 for an immediate start.")]
    private float postStaticTextDelay = 0.15f;

    [Header("Centered Ending Narrative")]
    [SerializeField] private TMP_FontAsset centeredNarrativeFont;
    [SerializeField, Min(1f)] private float centeredNarrativeFontSize = 28f;
    [SerializeField, Min(0f)] private float photoPresentationFadeOutDuration = 2f;
    [SerializeField, Min(0f)] private float centeredNarrativeStartDelay = 1f;
    [SerializeField, Min(0f)] private float centeredNarrativeFadeOutDuration = 1f;
    [SerializeField, Min(0f)] private float centeredNarrativeBlackHoldDuration = 0.5f;

    [Header("Outro Screens")]
    [SerializeField] private EndingEpilogueOutroScreen endCardScreen;
    [SerializeField] private EndingEpilogueOutroScreen thankYouScreen;
    [SerializeField] private EndingEpilogueOutroScreen specialThanksScreen;
    [SerializeField] private EndingEpilogueOutroScreen finalImageScreen;
    [SerializeField, Min(0f)] private float finalStaticDuration = 0.5f;
    [SerializeField, Min(0f)] private float outroBlankHoldDuration = 1f;
    [SerializeField, Min(0f)] private float outroFadeInDuration = 1f;
    [SerializeField, Min(0f)] private float outroFadeOutDuration = 0.5f;
    [SerializeField, Min(0f)]
    [InspectorName("Default Screen Auto Advance Delay")]
    [Tooltip(
        "Default seconds before an outro screen advances automatically. " +
        "A screen can override this value on its Ending Epilogue Outro Screen component. " +
        "Set to 0 to wait indefinitely.")]
    private float outroAutoAdvanceDelay = 5f;
    [SerializeField]
    [Tooltip(
        "Use a separate auto-advance delay for the initial No Results Found presentation. " +
        "This presentation shares the End Card screen with The End, so its timing is configured here.")]
    private bool overrideNoResultsAutoAdvanceDelay;
    [SerializeField, Min(0f)]
    [Tooltip("Seconds before No Results Found advances automatically. Set to 0 to wait indefinitely.")]
    private float noResultsAutoAdvanceDelay = 5f;

    private readonly List<EndingEpilogueSlide> validSlides = new();
    private readonly List<EndingEpilogueOutroScreen> outroScreensInHierarchy = new();
    private EndingEpilogueSequenceSO activeSequence;
    private RenderTexture sourceRenderTexture;
    private Material staticMaterialInstance;
    private AspectRatioFitter photoAspectFitter;
    private Coroutine typingRoutine;
    private Coroutine transitionRoutine;
    private Coroutine finalAdvanceRoutine;
    private int slideIndex;
    private int paragraphIndex;
    private int visibleCharacterCount;
    private bool paragraphIsTyping;
    private bool inputLocked = true;
    private bool isFinishing;
    private bool outroAdvanceRequested;
    private bool bgmFadeOutStarted;
    private bool centeredNarrativeActive;
    private bool centeredNarrativeIsTyping;
    private bool centeredCompleteRequested;
    private bool centeredAdvanceRequested;

    private void Awake()
    {
        HideCursor();
        EnsureAudioRuntime();
        SoundManager.Instance?.ResetSfxRandomHistory(CrtStaticHistoryKey);
        ResolveActiveSequence();
        PreparePhotoLayout();
        PrepareRenderTexture();
        PrepareStaticMaterial();
        CollectValidSlides();
        ResolveOptionalOutroScreens();
        ResetPresentation();
    }

    private void Start()
    {
        StartEpilogueBgm();
        transitionRoutine = StartCoroutine(BeginPresentation());
    }

    private void Update()
    {
        if (staticMaterialInstance != null)
            staticMaterialInstance.SetFloat(NoiseTimeId, Time.unscaledTime);

        bool advancePressed = Input.GetKeyDown(KeyCode.Space)
            || Input.GetMouseButtonDown(0);
        if (isFinishing)
        {
            if (centeredNarrativeActive && advancePressed)
            {
                SoundEventRouter.PlayTypingKeyOnce();
                if (centeredNarrativeIsTyping)
                    centeredCompleteRequested = true;
                else
                    centeredAdvanceRequested = true;
            }
            else if (!inputLocked && advancePressed)
            {
                SoundEventRouter.PlayTypingKeyOnce();
                outroAdvanceRequested = true;
            }
            return;
        }

        if (inputLocked)
            return;

        if (advancePressed)
        {
            SoundEventRouter.PlayTypingKeyOnce();
            AdvanceNarrative();
        }
    }

    private void LateUpdate()
    {
        if (!OSCursorController.IsSystemCursorOverrideActive)
            HideCursor();
    }

    private static void HideCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
    }

    private void OnDestroy()
    {
        StopCrtStaticSound(immediate: true);
        SoundManager.Instance?.ResetSfxRandomHistory(CrtStaticHistoryKey);
        if (!bgmFadeOutStarted)
            BeginEpilogueBgmFadeOut();
        EndingEpilogueSelectionContext.Clear();

        if (sourceCamera != null
            && sourceCamera.targetTexture == sourceRenderTexture)
        {
            sourceCamera.targetTexture = null;
        }

        if (crtPresenter != null)
            crtPresenter.SetOutputTexture(null);

        if (sourceRenderTexture != null)
        {
            if (sourceRenderTexture.IsCreated())
                sourceRenderTexture.Release();
            Destroy(sourceRenderTexture);
        }

        if (staticOverlay != null
            && staticOverlay.material == staticMaterialInstance)
        {
            staticOverlay.material = null;
        }

        if (staticMaterialInstance != null)
            Destroy(staticMaterialInstance);
    }

    private void ResolveActiveSequence()
    {
        int endingNumber = editorPreviewEndingNumber;
        if (EndingEpilogueSelectionContext.TryGetEnding(out int requestedEnding))
            endingNumber = requestedEnding;

        activeSequence = endingNumber == 9
            ? disclosureSequence
            : sealSequence;
    }

    private void CollectValidSlides()
    {
        validSlides.Clear();
        if (activeSequence == null || activeSequence.Slides == null)
            return;

        for (int index = 0; index < activeSequence.Slides.Count; index++)
        {
            EndingEpilogueSlide slide = activeSequence.Slides[index];
            if (slide == null || slide.Image == null || !HasVisibleParagraph(slide))
            {
                Debug.LogWarning(
                    $"Skipping incomplete ending epilogue slide at index {index}.",
                    activeSequence);
                continue;
            }

            validSlides.Add(slide);
        }
    }

    private static bool HasVisibleParagraph(EndingEpilogueSlide slide)
    {
        if (slide?.Paragraphs == null)
            return false;

        for (int index = 0; index < slide.Paragraphs.Count; index++)
        {
            EndingEpilogueParagraph paragraph = slide.Paragraphs[index];
            if (paragraph != null
                && !string.IsNullOrWhiteSpace(paragraph.ResolveCurrentText()))
            {
                return true;
            }
        }

        return false;
    }

    private IEnumerator BeginPresentation()
    {
        float initialBlack = activeSequence != null
            ? activeSequence.InitialBlackDuration
            : 0.35f;
        yield return WaitUnscaled(initialBlack);

        if (validSlides.Count == 0)
        {
            Debug.LogWarning(
                "Ending epilogue contains no valid slides. Returning to TitleScene.",
                this);
            BeginEpilogueBgmFadeOut();
            yield return FinishPresentation();
            yield break;
        }

        if (crtScreenCanvasGroup != null)
            crtScreenCanvasGroup.alpha = 1f;
        if (presentationCanvasGroup != null)
            presentationCanvasGroup.alpha = 1f;

        float fadeIn = activeSequence != null
            ? activeSequence.ScreenFadeInDuration
            : 0.35f;
        yield return FadeBlackout(1f, 0f, fadeIn);
        yield return RevealSlideThroughStatic(0);
        yield return WaitUnscaled(Mathf.Max(0f, postStaticTextDelay));

        inputLocked = false;
        StartFirstParagraphForCurrentSlide();
        transitionRoutine = null;
    }

    private void AdvanceNarrative()
    {
        if (paragraphIsTyping)
        {
            CompleteCurrentParagraphImmediately();
            return;
        }

        CancelFinalAutoAdvance();
        EndingEpilogueSlide slide = validSlides[slideIndex];
        int nextParagraph = FindNextParagraphIndex(slide, paragraphIndex + 1);
        if (nextParagraph >= 0)
        {
            inputLocked = true;
            paragraphIndex = nextParagraph;
            ClearNarrativeText();
            SetContinueIndicator(false);
            transitionRoutine = StartCoroutine(TransitionToParagraph());
            return;
        }

        int nextSlide = slideIndex + 1;
        if (nextSlide < validSlides.Count)
        {
            inputLocked = true;
            transitionRoutine = StartCoroutine(TransitionToSlide(nextSlide));
            return;
        }

        BeginFinish();
    }

    private void StartFirstParagraphForCurrentSlide()
    {
        paragraphIndex = FindNextParagraphIndex(validSlides[slideIndex], 0);
        if (paragraphIndex < 0)
        {
            AdvanceNarrative();
            return;
        }

        StartCurrentParagraph();
    }

    private IEnumerator TransitionToParagraph()
    {
        yield return WaitUnscaled(Mathf.Max(0f, paragraphTransitionDelay));

        transitionRoutine = null;
        inputLocked = false;
        StartCurrentParagraph();
    }

    private static int FindNextParagraphIndex(
        EndingEpilogueSlide slide,
        int startIndex)
    {
        if (slide?.Paragraphs == null)
            return -1;

        for (int index = Mathf.Max(0, startIndex);
             index < slide.Paragraphs.Count;
             index++)
        {
            EndingEpilogueParagraph paragraph = slide.Paragraphs[index];
            if (paragraph != null
                && !string.IsNullOrWhiteSpace(paragraph.ResolveCurrentText()))
            {
                return index;
            }
        }

        return -1;
    }

    private void StartCurrentParagraph()
    {
        CancelTyping();
        CancelFinalAutoAdvance();
        SetContinueIndicator(false);

        EndingEpilogueParagraph paragraph =
            validSlides[slideIndex].Paragraphs[paragraphIndex];
        string text = paragraph != null
            ? paragraph.ResolveCurrentText()
            : string.Empty;
        text = ResolvePlayerNameTokens(text);

        if (narrativeText == null)
            return;

        narrativeText.text = text;
        narrativeText.maxVisibleCharacters = 0;
        narrativeText.ForceMeshUpdate();
        visibleCharacterCount = narrativeText.textInfo.characterCount;
        paragraphIsTyping = true;
        typingRoutine = StartCoroutine(TypeCurrentParagraph());
    }

    private IEnumerator TypeCurrentParagraph()
    {
        float interval = Mathf.Max(0f, characterInterval);
        if (interval <= 0f)
        {
            if (narrativeText != null)
                narrativeText.maxVisibleCharacters = visibleCharacterCount;
        }

        for (int visible = 1;
             interval > 0f && visible <= visibleCharacterCount;
             visible++)
        {
            if (narrativeText != null)
                narrativeText.maxVisibleCharacters = visible;
            yield return WaitUnscaled(interval);
        }

        typingRoutine = null;
        paragraphIsTyping = false;
        OnParagraphCompleted();
    }

    private void CompleteCurrentParagraphImmediately()
    {
        CancelTyping();
        if (narrativeText != null)
            narrativeText.maxVisibleCharacters = visibleCharacterCount;
        paragraphIsTyping = false;
        OnParagraphCompleted();
    }

    private void OnParagraphCompleted()
    {
        SetContinueIndicator(true);

        if (!IsLastParagraphOfSequence())
            return;

        float delay = activeSequence != null
            ? activeSequence.FinalParagraphAutoAdvanceDelay
            : 4f;
        finalAdvanceRoutine = StartCoroutine(AutoFinishAfterDelay(delay));
    }

    private bool IsLastParagraphOfSequence()
    {
        if (slideIndex != validSlides.Count - 1)
            return false;

        return FindNextParagraphIndex(
            validSlides[slideIndex],
            paragraphIndex + 1) < 0;
    }

    private IEnumerator AutoFinishAfterDelay(float delay)
    {
        yield return WaitUnscaled(delay);
        finalAdvanceRoutine = null;
        BeginFinish();
    }

    private IEnumerator TransitionToSlide(int nextSlideIndex)
    {
        SetContinueIndicator(false);
        ClearNarrativeText();

        yield return RevealSlideThroughStatic(nextSlideIndex);
        yield return WaitUnscaled(Mathf.Max(0f, postStaticTextDelay));

        inputLocked = false;
        transitionRoutine = null;
        StartFirstParagraphForCurrentSlide();
    }

    private IEnumerator RevealSlideThroughStatic(int targetSlideIndex)
    {
        if (targetSlideIndex < 0 || targetSlideIndex >= validSlides.Count)
            yield break;

        float duration = activeSequence != null
            ? activeSequence.StaticTransitionDuration
            : 0.35f;
        StartCrtStaticSound(duration);
        ResolveStaticDurations(
            duration,
            out float attack,
            out float hold,
            out float release);

        yield return AnimateStatic(0f, 1f, attack);
        slideIndex = targetSlideIndex;
        ApplySlide(validSlides[slideIndex]);
        yield return WaitUnscaled(hold);
        yield return AnimateStatic(1f, 0f, release);
        StopCrtStaticSound();
    }

    private void BeginFinish()
    {
        if (isFinishing)
            return;

        isFinishing = true;
        inputLocked = true;
        CancelTyping();
        CancelFinalAutoAdvance();
        SetContinueIndicator(false);
        transitionRoutine = StartCoroutine(FinishPresentation());
    }

    private IEnumerator FinishPresentation()
    {
        yield return FadeOutPhotoPresentation();
        yield return WaitUnscaled(centeredNarrativeStartDelay);
        yield return PlayCenteredNarrative();
        yield return WaitUnscaled(outroBlankHoldDuration);

        BeginEpilogueBgmFadeOut();
        for (int i = 0; i < outroScreensInHierarchy.Count; i++)
        {
            EndingEpilogueOutroScreen screen = outroScreensInHierarchy[i];
            if (screen == null)
                continue;

            if (screen == endCardScreen)
            {
                yield return ShowOutroScreenAndWait(
                    screen,
                    "No Results Found",
                    autoAdvanceDelay: ResolveNoResultsAutoAdvanceDelay());
            }

            yield return ShowOutroScreenAndWait(
                screen,
                refreshLocalizedText: ShouldRefreshLocalizedOutroText(screen));
        }

        HideCursor();
        if (!string.IsNullOrWhiteSpace(titleSceneName)
            && Application.CanStreamedLevelBeLoaded(titleSceneName))
        {
            AchievementProgressService.ReportEndingCompleted(
                activeSequence != null ? activeSequence.EndingNumber : editorPreviewEndingNumber);
            SceneManager.LoadScene(titleSceneName);
        }
        else
        {
            Debug.LogError(
                $"Ending epilogue cannot load scene '{titleSceneName}'.",
                this);
        }
    }

    private IEnumerator FadeOutPhotoPresentation()
    {
        SetContinueIndicator(false);
        yield return FadeCanvasGroup(
            presentationCanvasGroup,
            presentationCanvasGroup != null ? presentationCanvasGroup.alpha : 1f,
            0f,
            photoPresentationFadeOutDuration);

        ClearNarrativeText();
        if (photoImage != null)
        {
            photoImage.sprite = null;
            photoImage.enabled = false;
        }
        if (crtScreenCanvasGroup != null)
            crtScreenCanvasGroup.alpha = 0f;
    }

    private IEnumerator PlayCenteredNarrative()
    {
        IReadOnlyList<EndingEpilogueParagraph> paragraphs =
            activeSequence != null ? activeSequence.CenteredParagraphs : null;
        if (paragraphs == null || paragraphs.Count == 0 || narrativeText == null)
            yield break;

        if (centeredNarrativeFont != null)
            narrativeText.font = centeredNarrativeFont;
        narrativeText.fontSize = Mathf.Max(1f, centeredNarrativeFontSize);

        RectTransform textRect = narrativeText.rectTransform;
        textRect.anchorMin = new Vector2(0.5f, 0.5f);
        textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.anchoredPosition = Vector2.zero;
        textRect.sizeDelta = new Vector2(1200f, 420f);
        narrativeText.alignment = TextAlignmentOptions.Center;

        RectTransform indicatorRect = continueIndicator != null
            ? continueIndicator.transform as RectTransform
            : null;
        if (indicatorRect != null)
            indicatorRect.anchoredPosition = new Vector2(0f, -160f);

        if (presentationCanvasGroup != null)
            presentationCanvasGroup.alpha = 1f;
        centeredNarrativeActive = true;

        for (int index = 0; index < paragraphs.Count; index++)
        {
            EndingEpilogueParagraph paragraph = paragraphs[index];
            string text = paragraph != null
                ? ResolvePlayerNameTokens(paragraph.ResolveCurrentText())
                : string.Empty;
            if (string.IsNullOrWhiteSpace(text))
                continue;

            yield return TypeCenteredParagraph(text);
            bool isLast = index == paragraphs.Count - 1;
            float autoAdvanceDelay = isLast && activeSequence != null
                ? activeSequence.FinalParagraphAutoAdvanceDelay
                : 0f;
            yield return WaitForCenteredAdvance(autoAdvanceDelay);
            ClearNarrativeText();
            SetContinueIndicator(false);
            if (!isLast)
                yield return WaitUnscaled(paragraphTransitionDelay);
        }

        centeredNarrativeActive = false;
        inputLocked = true;
        yield return FadeCanvasGroup(
            presentationCanvasGroup,
            presentationCanvasGroup != null ? presentationCanvasGroup.alpha : 1f,
            0f,
            centeredNarrativeFadeOutDuration);
        yield return WaitUnscaled(centeredNarrativeBlackHoldDuration);
    }

    private IEnumerator TypeCenteredParagraph(string text)
    {
        centeredCompleteRequested = false;
        centeredAdvanceRequested = false;
        centeredNarrativeIsTyping = true;
        SetContinueIndicator(false);

        narrativeText.text = text;
        narrativeText.maxVisibleCharacters = 0;
        narrativeText.ForceMeshUpdate();
        int characterCount = narrativeText.textInfo.characterCount;
        float interval = Mathf.Max(0f, characterInterval);
        int visible = 0;

        while (visible < characterCount && !centeredCompleteRequested)
        {
            if (interval <= 0f)
                break;

            visible++;
            narrativeText.maxVisibleCharacters = visible;
            float elapsed = 0f;
            while (elapsed < interval && !centeredCompleteRequested)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        narrativeText.maxVisibleCharacters = characterCount;
        centeredCompleteRequested = false;
        centeredNarrativeIsTyping = false;
        SetContinueIndicator(true);
    }

    private IEnumerator WaitForCenteredAdvance(float autoAdvanceDelay)
    {
        centeredAdvanceRequested = false;
        float elapsed = 0f;
        float delay = Mathf.Max(0f, autoAdvanceDelay);
        while (!centeredAdvanceRequested
            && (delay <= 0f || elapsed < delay))
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        centeredAdvanceRequested = false;
    }

    private static string ResolvePlayerNameTokens(string text)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains(PlayerNameToken))
            return text ?? string.Empty;

        string playerName = string.IsNullOrWhiteSpace(PlayerIdentityRuntime.PlayerName)
            ? "조사관"
            : PlayerIdentityRuntime.PlayerName.Trim();
        return text.Replace(PlayerNameToken, playerName);
    }

    private IEnumerator HideEpilogueThroughStatic()
    {
        ResolveStaticDurations(
            finalStaticDuration,
            out float attack,
            out float hold,
            out float release);

        StartCrtStaticSound(finalStaticDuration);

        yield return AnimateStatic(0f, 1f, attack);
        yield return WaitUnscaled(hold);

        ClearNarrativeText();
        if (photoImage != null)
        {
            photoImage.sprite = null;
            photoImage.enabled = false;
        }
        yield return AnimateStatic(1f, 0f, release);
        StopCrtStaticSound();

        if (presentationCanvasGroup != null)
            presentationCanvasGroup.alpha = 0f;
        if (crtScreenCanvasGroup != null)
            crtScreenCanvasGroup.alpha = 0f;
    }

    private void EnsureAudioRuntime()
    {
        if (SoundManager.Instance == null && soundEssentialsPrefab != null)
            Instantiate(soundEssentialsPrefab);

        if (FindFirstObjectByType<AudioListener>() != null)
            return;

        Camera listenerCamera = Camera.main;
        if (listenerCamera != null)
            listenerCamera.gameObject.AddComponent<AudioListener>();
    }

    private void StartCrtStaticSound(float expectedDuration)
    {
        SoundManager.Instance?.StartSfxLoop(
            CrtStaticLoopKey,
            SoundIds.CrtTransition,
            crtStaticFadeDuration,
            randomizeStartTime: true,
            requiredPlaybackDuration: expectedDuration + crtStaticFadeDuration,
            randomHistoryKey: CrtStaticHistoryKey);
    }

    private void StopCrtStaticSound(bool immediate = false)
    {
        SoundManager.Instance?.StopSfxLoop(
            CrtStaticLoopKey,
            immediate ? 0f : crtStaticFadeDuration);
    }

    private void StartEpilogueBgm()
    {
        bgmFadeOutStarted = false;
        SoundManager.Instance?.PlayBgmWithFade(
            SoundIds.BgmIntroEpilogue,
            epilogueBgmFadeInDuration,
            loop: true);
    }

    private void BeginEpilogueBgmFadeOut()
    {
        if (bgmFadeOutStarted)
            return;

        bgmFadeOutStarted = true;
        SoundManager.Instance?.FadeOutBgm(epilogueBgmFadeOutDuration);
    }

    private IEnumerator ShowOutroScreenAndWait(
        EndingEpilogueOutroScreen screen,
        string displayTextOverride = null,
        bool refreshLocalizedText = true,
        float? autoAdvanceDelay = null)
    {
        if (screen == null)
        {
            Debug.LogWarning(
                "Ending epilogue outro screen reference is missing. Skipping it.",
                this);
            yield break;
        }

        if (refreshLocalizedText)
            screen.RefreshLocalizedText();
        if (!string.IsNullOrEmpty(displayTextOverride)
            && screen.LocalizedText != null)
        {
            screen.LocalizedText.text = displayTextOverride;
        }
        yield return FadeOutroScreen(screen, 0f, 1f, outroFadeInDuration);
        float resolvedDelay = autoAdvanceDelay
            ?? screen.ResolveAutoAdvanceDelay(outroAutoAdvanceDelay);
        yield return WaitForOutroAdvance(resolvedDelay);
        yield return FadeOutroScreen(screen, 1f, 0f, outroFadeOutDuration);
    }

    private IEnumerator WaitForOutroAdvance(float delay)
    {
        outroAdvanceRequested = false;
        inputLocked = false;
        float elapsed = 0f;
        float autoAdvanceDelay = Mathf.Max(0f, delay);
        while (!outroAdvanceRequested
            && (autoAdvanceDelay <= 0f || elapsed < autoAdvanceDelay))
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        inputLocked = true;
        outroAdvanceRequested = false;
    }

    private float ResolveNoResultsAutoAdvanceDelay()
    {
        return overrideNoResultsAutoAdvanceDelay
            ? Mathf.Max(0f, noResultsAutoAdvanceDelay)
            : Mathf.Max(0f, outroAutoAdvanceDelay);
    }

    private static IEnumerator FadeOutroScreen(
        EndingEpilogueOutroScreen screen,
        float from,
        float to,
        float duration)
    {
        if (screen == null)
            yield break;

        screen.SetAlpha(from);
        if (duration <= 0f)
        {
            screen.SetAlpha(to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            screen.SetAlpha(Mathf.Lerp(
                from,
                to,
                Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }
        screen.SetAlpha(to);
    }

    private void PreparePhotoLayout()
    {
        if (photoImage == null)
            return;

        photoAspectFitter = photoImage.GetComponent<AspectRatioFitter>();
        if (photoAspectFitter == null)
            photoAspectFitter = photoImage.gameObject.AddComponent<AspectRatioFitter>();
        photoAspectFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        photoAspectFitter.aspectRatio = 4f / 3f;
        photoImage.preserveAspect = false;
    }

    private void PrepareRenderTexture()
    {
        int width = Mathf.Max(64, renderTextureWidth);
        int height = Mathf.Max(64, renderTextureHeight);
        sourceRenderTexture = new RenderTexture(
            width,
            height,
            24,
            RenderTextureFormat.ARGB32)
        {
            name = "EndingEpilogueSource (Runtime)",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            useMipMap = false,
            autoGenerateMips = false
        };
        sourceRenderTexture.Create();

        if (sourceCamera != null)
            sourceCamera.targetTexture = sourceRenderTexture;
        if (crtPresenter != null)
            crtPresenter.SetOutputTexture(sourceRenderTexture);
    }

    private void PrepareStaticMaterial()
    {
        if (staticOverlay == null)
            return;

        staticOverlay.texture = Texture2D.whiteTexture;
        if (staticMaterialTemplate != null)
            staticMaterialInstance = Instantiate(staticMaterialTemplate);
        else
        {
            Shader shader = Shader.Find("Darkweb/Intro/NewsStatic");
            if (shader != null && shader.isSupported)
                staticMaterialInstance = new Material(shader);
        }

        if (staticMaterialInstance == null)
            return;

        staticMaterialInstance.name = "EndingEpilogueStatic (Runtime)";
        staticOverlay.material = staticMaterialInstance;
    }

    private void ResetPresentation()
    {
        if (photoImage != null)
        {
            photoImage.sprite = null;
            photoImage.enabled = false;
        }
        if (narrativeText != null)
        {
            narrativeText.text = string.Empty;
            narrativeText.maxVisibleCharacters = 0;
        }
        if (crtScreenCanvasGroup != null)
            crtScreenCanvasGroup.alpha = 0f;
        if (presentationCanvasGroup != null)
            presentationCanvasGroup.alpha = 0f;
        if (fullscreenBlackout != null)
        {
            Color color = fullscreenBlackout.color;
            color.a = 1f;
            fullscreenBlackout.color = color;
            fullscreenBlackout.raycastTarget = true;
        }
        SetStaticStrength(0f);
        SetContinueIndicator(false);
        for (int i = 0; i < outroScreensInHierarchy.Count; i++)
        {
            EndingEpilogueOutroScreen screen = outroScreensInHierarchy[i];
            PrepareOutroScreen(screen, ShouldRefreshLocalizedOutroText(screen));
        }
    }

    private void ResolveOptionalOutroScreens()
    {
        outroScreensInHierarchy.Clear();

        Transform outroParent = endCardScreen != null
            ? endCardScreen.transform.parent
            : null;
        if (outroParent != null)
        {
            for (int i = 0; i < outroParent.childCount; i++)
            {
                EndingEpilogueOutroScreen screen =
                    outroParent.GetChild(i).GetComponent<EndingEpilogueOutroScreen>();
                if (screen != null)
                    outroScreensInHierarchy.Add(screen);
            }
        }

        if (outroScreensInHierarchy.Count == 0)
        {
            EndingEpilogueOutroScreen[] screens =
                GetComponentsInChildren<EndingEpilogueOutroScreen>(true);
            for (int i = 0; i < screens.Length; i++)
            {
                if (screens[i] != null)
                    outroScreensInHierarchy.Add(screens[i]);
            }
        }

        for (int i = 0; i < outroScreensInHierarchy.Count; i++)
        {
            EndingEpilogueOutroScreen screen = outroScreensInHierarchy[i];
            if (screen == null)
                continue;

            if (specialThanksScreen == null &&
                (screen.name == "SpecialThanks" || screen.name == "SpecialThanksScreen"))
            {
                specialThanksScreen = screen;
            }
        }
    }

    private bool ShouldRefreshLocalizedOutroText(EndingEpilogueOutroScreen screen)
    {
        return screen == endCardScreen
            || screen == thankYouScreen
            || screen == finalImageScreen;
    }

    private static void PrepareOutroScreen(
        EndingEpilogueOutroScreen screen,
        bool refreshLocalizedText = true)
    {
        if (screen != null)
            screen.PrepareHidden(refreshLocalizedText);
    }

    private void ApplySlide(EndingEpilogueSlide slide)
    {
        if (photoImage == null || slide == null || slide.Image == null)
            return;

        photoImage.sprite = slide.Image;
        Rect spriteRect = slide.Image.rect;
        if (photoAspectFitter != null)
        {
            photoAspectFitter.aspectRatio = spriteRect.height > 0f
                ? spriteRect.width / spriteRect.height
                : 4f / 3f;
        }
        photoImage.enabled = true;
    }

    private void ResolveStaticDurations(
        float totalDuration,
        out float attackDuration,
        out float holdDuration,
        out float releaseDuration)
    {
        float total = Mathf.Max(0f, totalDuration);
        float attackRatio = activeSequence != null
            ? activeSequence.StaticAttackRatio
            : 0.25f;
        float holdRatio = activeSequence != null
            ? activeSequence.StaticHoldRatio
            : 0.5f;
        attackDuration = total * attackRatio;
        holdDuration = total * holdRatio;
        releaseDuration = Mathf.Max(0f, total - attackDuration - holdDuration);
    }

    private IEnumerator AnimateStatic(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            SetStaticStrength(to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetStaticStrength(Mathf.Lerp(
                from,
                to,
                Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }
        SetStaticStrength(to);
    }

    private void SetStaticStrength(float strength)
    {
        float value = Mathf.Clamp01(strength);
        if (staticOverlay != null)
        {
            Color color = staticOverlay.color;
            color.a = value;
            staticOverlay.color = color;
            staticOverlay.enabled = value > 0.001f;
        }
        if (staticMaterialInstance != null)
            staticMaterialInstance.SetFloat(StaticStrengthId, value);
    }

    private IEnumerator FadeBlackout(float from, float to, float duration)
    {
        if (fullscreenBlackout == null)
            yield break;

        SetBlackoutAlpha(from);
        if (duration <= 0f)
        {
            SetBlackoutAlpha(to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetBlackoutAlpha(Mathf.Lerp(
                from,
                to,
                Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }
        SetBlackoutAlpha(to);
    }

    private static IEnumerator FadeCanvasGroup(
        CanvasGroup group,
        float from,
        float to,
        float duration)
    {
        if (group == null)
            yield break;

        group.alpha = from;
        if (duration <= 0f)
        {
            group.alpha = to;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        group.alpha = to;
    }

    private void SetBlackoutAlpha(float alpha)
    {
        if (fullscreenBlackout == null)
            return;
        Color color = fullscreenBlackout.color;
        color.a = Mathf.Clamp01(alpha);
        fullscreenBlackout.color = color;
    }

    private void SetContinueIndicator(bool visible)
    {
        if (continueIndicator == null)
            return;
        continueIndicator.SetActive(visible);
        CanvasGroup group = continueIndicator.GetComponent<CanvasGroup>();
        if (group != null)
            group.alpha = 1f;
    }

    private void ClearNarrativeText()
    {
        if (narrativeText == null)
            return;
        narrativeText.text = string.Empty;
        narrativeText.maxVisibleCharacters = 0;
    }

    private void CancelTyping()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }
    }

    private void CancelFinalAutoAdvance()
    {
        if (finalAdvanceRoutine != null)
        {
            StopCoroutine(finalAdvanceRoutine);
            finalAdvanceRoutine = null;
        }
    }

    private static IEnumerator WaitUnscaled(float duration)
    {
        float elapsed = 0f;
        float target = Mathf.Max(0f, duration);
        while (elapsed < target)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }
}
