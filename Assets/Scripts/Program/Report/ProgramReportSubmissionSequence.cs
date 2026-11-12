using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public sealed class ProgramReportSubmissionSnapshot
{
    private readonly Dictionary<string, string> blankValues;

    public ProgramReportSubmissionSnapshot(
        string reportId,
        string title,
        string body,
        IReadOnlyDictionary<string, string> submittedBlankValues,
        TMP_FontAsset font,
        float fontSize,
        float lineHeight,
        float wordSpacing,
        float lineSpacing,
        Color textColor,
        Color blankColor)
    {
        ReportId = reportId ?? string.Empty;
        Title = title ?? string.Empty;
        Body = body ?? string.Empty;
        Font = font;
        FontSize = Mathf.Max(8f, fontSize);
        LineHeight = Mathf.Max(12f, lineHeight);
        WordSpacing = Mathf.Max(0f, wordSpacing);
        LineSpacing = Mathf.Max(0f, lineSpacing);
        TextColor = textColor;
        BlankColor = blankColor;
        blankValues = new Dictionary<string, string>(StringComparer.Ordinal);

        if (submittedBlankValues == null)
            return;

        foreach (KeyValuePair<string, string> pair in submittedBlankValues)
            blankValues[pair.Key ?? string.Empty] = pair.Value ?? string.Empty;
    }

    public string ReportId { get; }
    public string Title { get; }
    public string Body { get; }
    public TMP_FontAsset Font { get; }
    public float FontSize { get; }
    public float LineHeight { get; }
    public float WordSpacing { get; }
    public float LineSpacing { get; }
    public Color TextColor { get; }
    public Color BlankColor { get; }

    public string GetSubmittedValue(string blankId)
    {
        return !string.IsNullOrEmpty(blankId)
            && blankValues.TryGetValue(blankId, out string value)
                ? value
                : string.Empty;
    }
}

public enum ProgramReportSubmissionCompletionMode
{
    RestoreToProgramWindow = 0,
    RetainCenteredForExternalTransition = 1
}

public sealed class ProgramReportPostTypingChatRequest
{
    public ProgramReportPostTypingChatRequest(
        string reportId,
        ChatScenarioSO scenario,
        float delay,
        ProgramReportPostTypingChatCompletion completion,
        OSProgramDefinition chatProgram)
    {
        ReportId = reportId ?? string.Empty;
        Scenario = scenario;
        Delay = Mathf.Max(0f, delay);
        Completion = completion;
        ChatProgram = chatProgram;
    }

    public string ReportId { get; }
    public ChatScenarioSO Scenario { get; }
    public float Delay { get; }
    public ProgramReportPostTypingChatCompletion Completion { get; }
    public OSProgramDefinition ChatProgram { get; }
    public bool IsValid =>
        Scenario != null
        && ChatProgram != null
        && Completion != ProgramReportPostTypingChatCompletion.None;
}

[DisallowMultipleComponent]
public sealed class ProgramReportSubmissionSequence : MonoBehaviour
{
    private const float ScrollMargin = 32f;
    public const string PostTypingChatCompletedEventId =
        "program.report.post_typing_chat.completed";

    private static bool DebugFastForwardEnabled =>
        ChatScenarioSession.DebugAutoAdvanceEnabled;

    private static int activeWritingPresentationCount;

    public static bool IsWritingPresentationActive =>
        activeWritingPresentationCount > 0;

    [Header("Writing Timing")]
    [SerializeField, Min(0f)] private float typingStartDelay = 0.5f;
    [FormerlySerializedAs("wordInterval")]
    [SerializeField, Min(0f)] private float characterInterval = 0.045f;
    [SerializeField, Min(1)]
    [Tooltip(
        "Number of characters revealed on each typing step. " +
        "The Character Interval is applied once per step.")]
    private int charactersPerStep = 1;
    [Header("Typing Sound")]
    [SerializeField, Min(1)]
    [Tooltip(
        "Play one typing sound for every N visible characters. " +
        "Spaces and line breaks are not counted.")]
    private int typingSoundCharacterInterval = 1;
    [Header("Writing Pauses")]
    [SerializeField, Min(0f)] private float sentenceEndDelay = 0.15f;
    [SerializeField, Min(0f)] private float paragraphDelay = 0.3f;
    [SerializeField, Min(0f)] private float headingEndDelay = 0.5f;
    [SerializeField, Min(0f)] private float typingCompleteHoldDuration = 1f;
    [SerializeField, Min(0f)] private float autoScrollDuration = 0.14f;

    [Header("Exit")]
    [SerializeField, Min(0f)] private float fadeOutDuration = 0.5f;
    [SerializeField, Min(0f)]
    [Tooltip(
        "Time the completed final chat remains visible before EndingChoiceScene starts.")]
    private float endingChoiceChatHoldDuration = 3f;

    [Header("Overlay")]
    [FormerlySerializedAs("blackoutColor")]
    [SerializeField]
    [Tooltip(
        "Fallback colour for the area surrounding the completed report. " +
        "At runtime the fullscreen chat-intro background colour is reused when available.")]
    private Color surroundingBackgroundColor = new Color32(39, 46, 40, 255);

    private readonly List<PlaybackWordView> revealWords = new List<PlaybackWordView>();
    private CanvasGroup overlayGroup;
    private ProgramReportController reportController;
    private OrgChartBoard diagramBoard;
    private RectTransform overlayHost;
    private RectTransform reportWindow;
    private RectTransform viewportRect;
    private RectTransform contentRect;
    private RectTransform inputShield;
    private ProgramSubmissionModal activeModal;
    private Coroutine playbackRoutine;
    private Action resultConfirmed;
    private Action sequenceFinished;
    private Action sequenceFailed;
    private bool resultHandled;
    private bool shuttingDown;
    private bool reportRestored;
    private bool reportGeometryRestored;
    private bool reportPlaybackRestored;
    private bool programmaticTypingStarted;
    private ProgramReportSubmissionCompletionMode completionMode;
    private ProgramReportPostTypingChatRequest postTypingChatRequest;
    private ChatWindowPresentation chatPresentation;
    private ChatScenarioSession postTypingChatSession;
    private bool postTypingChatCompleted;
    private bool handoffRegistered;
    private bool writingPauseBlockHeld;
    private WindowGeometry originalGeometry;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetWritingPresentationState()
    {
        activeWritingPresentationCount = 0;
    }

    public static ProgramReportSubmissionSequence Create(
        ProgramReportSubmissionSequence prefab,
        RectTransform host)
    {
        if (prefab == null || host == null)
            return null;

        ProgramReportSubmissionSequence instance = Instantiate(prefab, host, false);
        instance.name = prefab.name;
        if (instance.transform is RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        instance.transform.SetAsLastSibling();
        return instance;
    }

    public bool Begin(
        ProgramReportController owner,
        ProgramReportSubmissionSnapshot snapshot,
        ProgramSubmissionModal modalPrefab,
        string modalTitle,
        IReadOnlyList<string> stageMessages,
        Func<string> completionCallback,
        Action resultConfirmedCallback,
        Action sequenceFinishedCallback,
        Action sequenceFailedCallback,
        ProgramReportSubmissionCompletionMode completionMode =
            ProgramReportSubmissionCompletionMode.RestoreToProgramWindow,
        ProgramReportPostTypingChatRequest postTypingChatRequest = null)
    {
        if (owner == null
            || snapshot == null
            || snapshot.Font == null
            || modalPrefab == null
            || playbackRoutine != null)
        {
            return false;
        }

        reportController = owner;
        resultConfirmed = resultConfirmedCallback;
        sequenceFinished = sequenceFinishedCallback;
        sequenceFailed = sequenceFailedCallback;
        this.completionMode = completionMode;
        this.postTypingChatRequest = postTypingChatRequest;
        overlayHost = transform.parent as RectTransform;

        try
        {
            PrepareOverlay();
            if (!reportController.PrepareSubmissionPlayback(
                    snapshot,
                    revealWords,
                    out reportWindow,
                    out viewportRect,
                    out contentRect))
            {
                RestoreReportForReveal();
                return false;
            }

            PresentExistingReportWindow();
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"[ProgramReport] Could not prepare submission playback: {exception}",
                this);
            RestoreReportForReveal();
            return false;
        }

        AcquireWritingPauseBlock();
        playbackRoutine = StartCoroutine(PlaySequence(
            snapshot.Font,
            modalPrefab,
            modalTitle,
            stageMessages,
            completionCallback));
        return true;
    }

    public bool Begin(
        OrgChartBoard owner,
        TMP_FontAsset font,
        ProgramSubmissionModal modalPrefab,
        string modalTitle,
        IReadOnlyList<string> stageMessages,
        Func<string> completionCallback,
        Action resultConfirmedCallback,
        Action sequenceFinishedCallback,
        Action sequenceFailedCallback)
    {
        if (owner == null
            || font == null
            || modalPrefab == null
            || playbackRoutine != null)
        {
            return false;
        }

        diagramBoard = owner;
        resultConfirmed = resultConfirmedCallback;
        sequenceFinished = sequenceFinishedCallback;
        sequenceFailed = sequenceFailedCallback;
        completionMode = ProgramReportSubmissionCompletionMode.RestoreToProgramWindow;
        overlayHost = transform.parent as RectTransform;

        try
        {
            PrepareOverlay();
            if (!diagramBoard.PrepareSubmissionPlayback(
                    revealWords,
                    out reportWindow,
                    out viewportRect,
                    out contentRect))
            {
                RestoreReportForReveal();
                return false;
            }

            PresentExistingReportWindow();
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"[ProgramDiagram] Could not prepare submission playback: {exception}",
                this);
            RestoreReportForReveal();
            return false;
        }

        AcquireWritingPauseBlock();
        playbackRoutine = StartCoroutine(PlaySequence(
            font,
            modalPrefab,
            modalTitle,
            stageMessages,
            completionCallback));
        return true;
    }

    public void CancelImmediately(bool restoreReport = true)
    {
        shuttingDown = true;
        UnbindPostTypingChat();
        RestoreChatWindowControls();
        EndReportTypingSound();
        ReleaseWritingPauseBlock();
        if (playbackRoutine != null)
        {
            StopCoroutine(playbackRoutine);
            playbackRoutine = null;
        }

        if (activeModal != null)
            Destroy(activeModal.gameObject);

        if (restoreReport)
            RestoreReportForReveal();

        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        EndReportTypingSound();
        ReleaseWritingPauseBlock();
        UnbindPostTypingChat();
        RestoreChatWindowControls();

        if (!shuttingDown)
            RestoreReportForReveal();
    }

    private void PrepareOverlay()
    {
        Image blackout = GetComponent<Image>();
        if (blackout == null)
            blackout = gameObject.AddComponent<Image>();
        blackout.color = ResolveSurroundingBackgroundColor();
        blackout.raycastTarget = true;

        overlayGroup = GetComponent<CanvasGroup>();
        if (overlayGroup == null)
            overlayGroup = gameObject.AddComponent<CanvasGroup>();
        overlayGroup.alpha = 1f;
        overlayGroup.interactable = true;
        overlayGroup.blocksRaycasts = true;

        transform.SetAsLastSibling();
    }

    private Color ResolveSurroundingBackgroundColor()
    {
        if (PlaygroundComputerIntroController.TryGetIntroBackgroundColor(out Color color))
            return color;

        color = surroundingBackgroundColor;
        color.a = 1f;
        return color;
    }

    private void PresentExistingReportWindow()
    {
        if (overlayHost == null || reportWindow == null)
            throw new InvalidOperationException("The existing report window is unavailable.");

        originalGeometry = WindowGeometry.Capture(reportWindow);
        Vector2 currentSize = reportWindow.rect.size;

        reportWindow.SetParent(overlayHost, false);
        reportWindow.anchorMin = new Vector2(0.5f, 0.5f);
        reportWindow.anchorMax = new Vector2(0.5f, 0.5f);
        reportWindow.pivot = new Vector2(0.5f, 0.5f);
        reportWindow.anchoredPosition = Vector2.zero;
        reportWindow.sizeDelta = currentSize;
        reportWindow.localScale = Vector3.one;
        reportWindow.localRotation = Quaternion.identity;
        reportWindow.SetAsLastSibling();

        inputShield = CreateRect("SubmissionInputShield", reportWindow);
        Stretch(inputShield, 0f, 0f, 0f, 0f);
        Image shieldImage = inputShield.gameObject.AddComponent<Image>();
        shieldImage.color = new Color(0f, 0f, 0f, 0.001f);
        shieldImage.raycastTarget = true;
        inputShield.SetAsLastSibling();
    }

    private IEnumerator PlaySequence(
        TMP_FontAsset modalFont,
        ProgramSubmissionModal modalPrefab,
        string modalTitle,
        IReadOnlyList<string> stageMessages,
        Func<string> completionCallback)
    {
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        SetContentScrollY(0f);
        yield return null;

        if (typingStartDelay > 0f)
            yield return WaitForPlaybackDelay(typingStartDelay);

        if (!DebugFastForwardEnabled)
            BeginReportTypingSound();

        int typingSoundCharacterCount = 0;
        for (int i = 0; i < revealWords.Count; i++)
        {
            PlaybackWordView word = revealWords[i];
            if (word == null || word.Rect == null)
                continue;

            if (word.Group != null)
                word.Group.alpha = 1f;
            yield return ScrollWordIntoView(word.Rect);

            IReadOnlyList<TMP_Text> textElements = word.TextElements;
            for (int textIndex = 0; textIndex < textElements.Count; textIndex++)
            {
                TMP_Text textElement = textElements[textIndex];
                if (textElement == null)
                    continue;

                bool[] typingSoundVisibility = BuildTypingSoundVisibility(
                    textElement,
                    out int characterCount);
                if (DebugFastForwardEnabled)
                {
                    EndReportTypingSound();
                    textElement.maxVisibleCharacters = characterCount;
                    continue;
                }

                int visibleCount = 0;
                int stepSize = Mathf.Max(1, charactersPerStep);
                while (visibleCount < characterCount)
                {
                    if (DebugFastForwardEnabled)
                    {
                        EndReportTypingSound();
                        textElement.maxVisibleCharacters = characterCount;
                        break;
                    }

                    int previousVisibleCount = visibleCount;
                    visibleCount = Mathf.Min(
                        characterCount,
                        visibleCount + stepSize);
                    textElement.maxVisibleCharacters = visibleCount;
                    bool playTypingSound = false;
                    for (int revealedCount = previousVisibleCount + 1;
                         revealedCount <= visibleCount;
                         revealedCount++)
                    {
                        if (!ShouldPlayTypingSound(
                                typingSoundVisibility,
                                revealedCount))
                        {
                            continue;
                        }

                        typingSoundCharacterCount++;
                        int soundInterval = Mathf.Max(
                            1,
                            typingSoundCharacterInterval);
                        if ((typingSoundCharacterCount - 1) % soundInterval == 0)
                            playTypingSound = true;
                    }

                    // Multiple characters can be revealed in the same frame.
                    // Emit at most one key sound for that visual step.
                    if (playTypingSound)
                        SoundEventRouter.PlayProgrammaticTypingKey();

                    if (characterInterval > 0f)
                        yield return WaitForPlaybackDelay(characterInterval);
                }
            }

            float delay = 0f;
            if (word.EndsSentence)
                delay += sentenceEndDelay;
            if (word.EndsParagraph)
                delay += paragraphDelay;
            if (word.IsHeading
                && (i + 1 >= revealWords.Count || !revealWords[i + 1].IsHeading))
            {
                delay += headingEndDelay;
            }

            if (delay > 0f)
                yield return WaitForPlaybackDelay(delay);
        }

        EndReportTypingSound();
        ReleaseWritingPauseBlock();

        if (postTypingChatRequest != null)
        {
            playbackRoutine = StartCoroutine(PlayPostTypingChat(completionCallback));
            yield break;
        }

        if (typingCompleteHoldDuration > 0f)
            yield return WaitForPlaybackDelay(typingCompleteHoldDuration);

        activeModal = ProgramSubmissionModal.Create(modalPrefab, reportWindow);
        if (activeModal == null)
        {
            FailSequence();
            yield break;
        }

        activeModal.Configure(modalFont);
        bool modalStarted = activeModal.Begin(
            modalTitle,
            stageMessages,
            completionCallback,
            IgnoreModalInteraction,
            HandleModalConfirmed);
        if (!modalStarted)
        {
            FailSequence();
            yield break;
        }

        playbackRoutine = null;
    }

    private IEnumerator PlayPostTypingChat(Func<string> completionCallback)
    {
        if (!postTypingChatRequest.IsValid)
        {
            Debug.LogError(
                "[ProgramReport] Post-typing chat configuration is incomplete.",
                this);
            FailSequence();
            yield break;
        }

        // Special reports are accepted automatically as soon as their typing
        // presentation finishes. This deliberately reuses the normal commit path
        // so flags, report locking and the succeeded story event still occur once.
        completionCallback?.Invoke();
        resultConfirmed?.Invoke();

        if (postTypingChatRequest.Delay > 0f)
            yield return WaitForPlaybackDelay(postTypingChatRequest.Delay);

        while (reportController != null
            && !reportController.IsSubmissionResultCommitComplete)
        {
            KeepCompletedReportAboveBlackout();
            yield return null;
        }

        if (!TryOpenPostTypingChat())
        {
            Debug.LogError(
                $"[ProgramReport] Could not start post-typing chat for "
                + $"'{postTypingChatRequest.ReportId}'.",
                this);
            // Submission has already been committed. Do not fall back to the
            // legacy modal, which would submit and emit success a second time.
            yield return FadeOutAfterPostTypingChat();
            yield break;
        }

        while (!postTypingChatCompleted && !shuttingDown)
        {
            KeepPostTypingChatAboveReport();
            yield return null;
        }

        if (shuttingDown)
            yield break;

        UnbindPostTypingChat();

        if (postTypingChatRequest.Completion ==
            ProgramReportPostTypingChatCompletion.EndingChoiceHandoff)
        {
            yield return HoldCompletedPostTypingChat(
                endingChoiceChatHoldDuration);

            // After the final bubble has remained readable, hide the chat while
            // the completed report is handed directly to EndingChoiceScene.
            chatPresentation?.HideForEndingTransition();

            if (!EndingChoiceReportHandoff.Register(this))
            {
                Debug.LogError(
                    "[ProgramReport] Could not register the FinalMotive report handoff.",
                    this);
                yield return FadeOutAfterPostTypingChat();
                yield break;
            }

            handoffRegistered = true;
            RetainCenteredReportAndFinish();
            StoryEventBus.Raise(
                PostTypingChatCompletedEventId,
                postTypingChatRequest.ReportId,
                this);
            yield break;
        }

        StoryEventBus.Raise(
            PostTypingChatCompletedEventId,
            postTypingChatRequest.ReportId,
            this);
        yield return FadeOutAfterPostTypingChat();
    }

    private bool TryOpenPostTypingChat()
    {
        OSProgramManager manager = FindFirstObjectByType<OSProgramManager>(
            FindObjectsInactive.Include);
        if (manager == null)
            return false;

        OSProgramWindow window = manager.OpenProgram(postTypingChatRequest.ChatProgram);
        if (window == null)
            return false;

        ChatConversationController conversation =
            window.GetComponentInChildren<ChatConversationController>(true);
        if (conversation == null
            || !conversation.TryStartAndOpenScenario(
                postTypingChatRequest.Scenario,
                out ChatScenarioSession session)
            || session == null)
        {
            return false;
        }

        chatPresentation = new ChatWindowPresentation(window, manager, overlayHost);
        chatPresentation.BeginCinematic();
        postTypingChatSession = session;
        postTypingChatCompleted = false;
        postTypingChatSession.ScenarioCompleted += HandlePostTypingChatCompleted;
        KeepPostTypingChatAboveReport();
        return true;
    }

    private void HandlePostTypingChatCompleted(ChatScenarioSO scenario)
    {
        if (scenario == postTypingChatRequest?.Scenario)
            postTypingChatCompleted = true;
    }

    private void UnbindPostTypingChat()
    {
        if (postTypingChatSession != null)
            postTypingChatSession.ScenarioCompleted -= HandlePostTypingChatCompleted;
        postTypingChatSession = null;
    }

    private void KeepPostTypingChatAboveReport()
    {
        if (overlayHost == null || reportWindow == null)
            return;

        transform.SetAsLastSibling();
        reportWindow.SetAsLastSibling();
        chatPresentation?.KeepAboveReport();
    }

    private IEnumerator HoldCompletedPostTypingChat(float duration)
    {
        float elapsed = 0f;
        float safeDuration = Mathf.Max(0f, duration);
        while (elapsed < safeDuration && !shuttingDown)
        {
            KeepPostTypingChatAboveReport();
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private IEnumerator FadeOutAfterPostTypingChat()
    {
        float duration = Mathf.Max(0f, fadeOutDuration);
        if (duration <= 0f)
        {
            overlayGroup.alpha = 0f;
        }
        else
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                KeepPostTypingChatAboveReport();
                elapsed += Time.unscaledDeltaTime;
                overlayGroup.alpha = 1f - Mathf.Clamp01(elapsed / duration);
                yield return null;
            }
        }

        // Report 05 and its completed chat both remain centered when the
        // surrounding blackout fades back to the normal OS presentation. Spread
        // their hierarchy changes over separate frames so the root Canvas does
        // not have to rebuild both windows on the reveal frame.
        yield return RestoreAfterFade(true);
        playbackRoutine = null;
        shuttingDown = true;
        sequenceFinished?.Invoke();
        Destroy(gameObject);
    }

    private void RestoreChatWindowControls()
    {
        chatPresentation?.RestoreControls();
        chatPresentation = null;
    }

    private void BeginReportTypingSound()
    {
        if (programmaticTypingStarted)
            return;

        programmaticTypingStarted = true;
        SoundEventRouter.BeginProgrammaticTyping();
    }

    private void EndReportTypingSound()
    {
        if (!programmaticTypingStarted)
            return;

        programmaticTypingStarted = false;
        SoundEventRouter.EndProgrammaticTyping();
    }

    private void AcquireWritingPauseBlock()
    {
        if (writingPauseBlockHeld)
            return;

        writingPauseBlockHeld = true;
        activeWritingPresentationCount++;
    }

    private void ReleaseWritingPauseBlock()
    {
        if (!writingPauseBlockHeld)
            return;

        writingPauseBlockHeld = false;
        activeWritingPresentationCount = Mathf.Max(
            0,
            activeWritingPresentationCount - 1);
    }

    private static bool[] BuildTypingSoundVisibility(
        TMP_Text textElement,
        out int characterCount)
    {
        characterCount = 0;
        if (textElement == null)
            return Array.Empty<bool>();

        int previousMaxVisibleCharacters = textElement.maxVisibleCharacters;
        textElement.maxVisibleCharacters = int.MaxValue;
        textElement.ForceMeshUpdate();

        TMP_TextInfo textInfo = textElement.textInfo;
        characterCount = textInfo != null ? textInfo.characterCount : 0;
        bool[] visibility = new bool[characterCount];
        for (int i = 0; i < characterCount; i++)
            visibility[i] = textInfo.characterInfo[i].isVisible;

        textElement.maxVisibleCharacters = previousMaxVisibleCharacters;
        textElement.ForceMeshUpdate();
        return visibility;
    }

    private static bool ShouldPlayTypingSound(
        bool[] typingSoundVisibility,
        int visibleCharacterCount)
    {
        int characterIndex = visibleCharacterCount - 1;
        return typingSoundVisibility != null
            && characterIndex >= 0
            && characterIndex < typingSoundVisibility.Length
            && typingSoundVisibility[characterIndex];
    }

    private void HandleModalConfirmed()
    {
        if (resultHandled || shuttingDown)
            return;

        resultHandled = true;
        if (activeModal != null)
        {
            Destroy(activeModal.gameObject);
            activeModal = null;
        }

        playbackRoutine = StartCoroutine(CommitRestoreAndFadeOut());
    }

    private IEnumerator CommitRestoreAndFadeOut()
    {
        // Let the hidden confirmation modal leave the canvas before committing
        // flags. The completed report remains above the fully opaque blackout.
        yield return null;

        resultConfirmed?.Invoke();

        if (completionMode ==
            ProgramReportSubmissionCompletionMode.RetainCenteredForExternalTransition)
        {
            RetainCenteredReportAndFinish();
            yield break;
        }

        while (reportController != null
            && !reportController.IsSubmissionResultCommitComplete)
        {
            // Keep the already completed report visually stable while report
            // progress changes are deliberately spread over several frames.
            KeepCompletedReportAboveBlackout();
            yield return null;
        }

        KeepCompletedReportAboveBlackout();
        yield return null;

        yield return FadeOutAndFinish();
    }

    private void RetainCenteredReportAndFinish()
    {
        if (reportRestored)
            return;

        reportRestored = true;
        if (reportWindow != null)
        {
            reportWindow.SetParent(overlayHost, true);
            reportWindow.SetAsLastSibling();
        }

        if (reportController != null)
            reportController.KeepCompletedSubmissionPlayback(false);

        playbackRoutine = null;
        shuttingDown = true;
        sequenceFinished?.Invoke();

        // The external ending transition fades the whole rendered frame to black.
        // Keep this sequence's surrounding blackout and the completed report alive
        // until that transition unloads the scene, so the OS cannot appear between
        // the report playback and the ending fade. The input shield is retained as
        // well to keep the completed report non-interactive during the transition.
    }

    private IEnumerator FadeOutAndFinish()
    {
        float duration = Mathf.Max(0f, fadeOutDuration);
        if (duration <= 0f)
        {
            overlayGroup.alpha = 0f;
        }
        else
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                KeepCompletedReportAboveBlackout();
                elapsed += Time.unscaledDeltaTime;
                overlayGroup.alpha = 1f - Mathf.Clamp01(elapsed / duration);
                yield return null;
            }
        }

        // Only the surrounding blackout fades. Once it is completely transparent,
        // return the same live report window to the OS hierarchy without rebuilding
        // its completed submission contents. Hierarchy restoration, deferred report
        // refresh setup, and cleanup deliberately land on different frames to avoid
        // a single Canvas rebuild spike at the end of the fade.
        yield return RestoreAfterFade(false);

        playbackRoutine = null;
        shuttingDown = true;
        sequenceFinished?.Invoke();
        Destroy(gameObject);
    }

    private void KeepCompletedReportAboveBlackout()
    {
        if (overlayHost == null || reportWindow == null)
            return;

        transform.SetAsLastSibling();
        reportWindow.SetAsLastSibling();
    }

    private void FailSequence()
    {
        if (shuttingDown)
            return;

        shuttingDown = true;
        playbackRoutine = null;
        RestoreReportForReveal();
        sequenceFailed?.Invoke();
        Destroy(gameObject);
    }

    private void RestoreReportForReveal(
        bool keepCentered = false,
        bool preserveCompletedSubmission = false)
    {
        if (reportRestored)
            return;

        RestoreReportGeometryForReveal(keepCentered);
        RestoreReportPlaybackForReveal(preserveCompletedSubmission);
        ReleaseInputShield();
        reportRestored = true;
    }

    private IEnumerator RestoreAfterFade(bool restorePostTypingChat)
    {
        if (reportRestored)
            yield break;

        // Reparenting the completed report dirties every TMP/Layout element below
        // it. Let the Canvas process that work before starting the next report's
        // loading presentation or destroying any other full-screen UI objects.
        RestoreReportGeometryForReveal(true);
        yield return null;

        if (restorePostTypingChat)
        {
            chatPresentation?.FinishAndKeepCentered();
            chatPresentation = null;
            yield return null;
        }

        // This can instantiate the deferred report-update overlay immediately.
        // Keep it off the same frame as the report/chat hierarchy restoration.
        RestoreReportPlaybackForReveal(true);
        yield return null;

        // The transparent sequence root continues to block input until the whole
        // restore is complete, so removing this child shield early cannot leak a
        // click into the report window.
        ReleaseInputShield();
        yield return null;

        reportRestored = true;
    }

    private void RestoreReportGeometryForReveal(bool keepCentered)
    {
        if (reportGeometryRestored)
            return;

        reportGeometryRestored = true;

        if (reportWindow != null && originalGeometry.Parent != null)
        {
            if (keepCentered)
                originalGeometry.RestoreCentered(reportWindow);
            else
                originalGeometry.Restore(reportWindow);
        }
    }

    private void RestoreReportPlaybackForReveal(bool preserveCompletedSubmission)
    {
        if (reportPlaybackRestored)
            return;

        reportPlaybackRestored = true;

        if (reportController != null)
        {
            if (preserveCompletedSubmission)
                reportController.KeepCompletedSubmissionPlayback();
            else
                reportController.FinishSubmissionPlayback();
        }

        if (diagramBoard != null)
            diagramBoard.FinishSubmissionPlayback();
    }

    private void ReleaseInputShield()
    {
        if (inputShield == null)
            return;

        Destroy(inputShield.gameObject);
        inputShield = null;
    }

    private IEnumerator ScrollWordIntoView(RectTransform word)
    {
        if (word == null || viewportRect == null || contentRect == null)
            yield break;

        Canvas.ForceUpdateCanvases();
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
            viewportRect,
            word);
        float bottomLimit = viewportRect.rect.yMin + ScrollMargin;
        float needed = bottomLimit - bounds.min.y;
        if (needed <= 0f)
            yield break;

        float maxScroll = Mathf.Max(0f, contentRect.rect.height - viewportRect.rect.height);
        float start = contentRect.anchoredPosition.y;
        float target = Mathf.Clamp(start + needed, 0f, maxScroll);
        if (target <= start + 0.01f)
            yield break;

        float duration = Mathf.Max(0f, autoScrollDuration);
        if (duration <= 0f || DebugFastForwardEnabled)
        {
            SetContentScrollY(target);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration && !DebugFastForwardEnabled)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            SetContentScrollY(Mathf.LerpUnclamped(start, target, t));
            yield return null;
        }

        SetContentScrollY(target);
    }

    private void SetContentScrollY(float value)
    {
        if (contentRect == null)
            return;

        Vector2 position = contentRect.anchoredPosition;
        position.y = value;
        contentRect.anchoredPosition = position;
    }

    private static IEnumerator WaitForPlaybackDelay(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && !DebugFastForwardEnabled)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private static void IgnoreModalInteraction(bool interactable)
    {
    }

    private static RectTransform CreateRect(string objectName, Transform parent)
    {
        GameObject gameObject = new GameObject(objectName, typeof(RectTransform));
        gameObject.layer = parent != null ? parent.gameObject.layer : 5;
        RectTransform rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        return rect;
    }

    private static void Stretch(
        RectTransform rect,
        float left,
        float right,
        float bottom,
        float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    internal bool PromoteForEndingChoice(RectTransform persistentHost)
    {
        if (!handoffRegistered
            || persistentHost == null
            || reportWindow == null)
        {
            return false;
        }

        transform.SetParent(persistentHost, false);
        if (transform is RectTransform overlayRect)
            Stretch(overlayRect, 0f, 0f, 0f, 0f);

        reportWindow.SetParent(persistentHost, false);
        CenterRect(reportWindow);
        transform.SetAsLastSibling();
        reportWindow.SetAsLastSibling();
        return true;
    }

    internal bool AdoptInEndingChoice(RectTransform sceneHost, Transform choiceRoot)
    {
        if (!handoffRegistered || sceneHost == null || reportWindow == null)
            return false;

        transform.SetParent(sceneHost, false);
        if (transform is RectTransform overlayRect)
            Stretch(overlayRect, 0f, 0f, 0f, 0f);

        reportWindow.SetParent(sceneHost, false);
        CenterRect(reportWindow);
        transform.SetAsLastSibling();
        reportWindow.SetAsLastSibling();
        if (choiceRoot != null)
            choiceRoot.SetAsLastSibling();
        return true;
    }

    internal void ReleaseEndingChoiceHandoff()
    {
        handoffRegistered = false;
        shuttingDown = true;
        UnbindPostTypingChat();
        if (reportWindow != null)
            Destroy(reportWindow.gameObject);
        reportWindow = null;
        Destroy(gameObject);
    }

    private static void CenterRect(RectTransform rect)
    {
        if (rect == null)
            return;

        Vector2 size = rect.rect.size;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
    }

    private sealed class ChatWindowPresentation
    {
        private readonly OSProgramWindow window;
        private readonly OSProgramManager manager;
        private readonly RectTransform rect;
        private readonly Transform originalParent;
        private readonly List<Behaviour> disabledBehaviours = new List<Behaviour>();
        private readonly List<GameObject> hiddenControls = new List<GameObject>();

        public ChatWindowPresentation(
            OSProgramWindow window,
            OSProgramManager manager,
            RectTransform overlayHost)
        {
            this.window = window;
            this.manager = manager;
            rect = window != null ? window.RectTransform : null;
            originalParent = rect != null ? rect.parent : null;

            if (rect != null && overlayHost != null)
            {
                rect.SetParent(overlayHost, false);
                CenterRect(rect);
            }
        }

        public void BeginCinematic()
        {
            if (window == null)
                return;

            DisableBehaviours(window.GetComponentsInChildren<OSProgramDragHandle>(true));
            DisableBehaviours(window.GetComponentsInChildren<OSProgramResizeHandle>(true));

            Transform[] descendants = window.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < descendants.Length; i++)
            {
                Transform candidate = descendants[i];
                if (candidate == null || !candidate.gameObject.activeSelf)
                    continue;

                if (string.Equals(candidate.name, "X", StringComparison.Ordinal)
                    || string.Equals(candidate.name, "Mini", StringComparison.Ordinal)
                    || string.Equals(candidate.name, "Max", StringComparison.Ordinal))
                {
                    hiddenControls.Add(candidate.gameObject);
                    candidate.gameObject.SetActive(false);
                }
            }
        }

        public void KeepAboveReport()
        {
            if (rect != null)
                rect.SetAsLastSibling();
        }

        public void FinishAndKeepCentered()
        {
            if (rect != null && originalParent != null)
            {
                rect.SetParent(originalParent, false);
                CenterRect(rect);
            }

            RestoreControls();
            if (window != null)
                manager?.BringToFront(window);
        }

        public void HideForEndingTransition()
        {
            if (rect != null)
                rect.gameObject.SetActive(false);
        }

        public void RestoreControls()
        {
            for (int i = 0; i < disabledBehaviours.Count; i++)
            {
                if (disabledBehaviours[i] != null)
                    disabledBehaviours[i].enabled = true;
            }
            disabledBehaviours.Clear();

            for (int i = 0; i < hiddenControls.Count; i++)
            {
                if (hiddenControls[i] != null)
                    hiddenControls[i].SetActive(true);
            }
            hiddenControls.Clear();
        }

        private void DisableBehaviours<T>(T[] behaviours) where T : Behaviour
        {
            for (int i = 0; i < behaviours.Length; i++)
            {
                T behaviour = behaviours[i];
                if (behaviour == null || !behaviour.enabled)
                    continue;
                disabledBehaviours.Add(behaviour);
                behaviour.enabled = false;
            }
        }
    }

    internal sealed class PlaybackWordView
    {
        public PlaybackWordView(
            RectTransform rect,
            CanvasGroup group,
            IReadOnlyList<TMP_Text> textElements,
            bool isHeading,
            bool endsSentence,
            bool endsParagraph)
        {
            Rect = rect;
            Group = group;
            TextElements = textElements ?? Array.Empty<TMP_Text>();
            IsHeading = isHeading;
            EndsSentence = endsSentence;
            EndsParagraph = endsParagraph;
        }

        public RectTransform Rect { get; }
        public CanvasGroup Group { get; }
        public IReadOnlyList<TMP_Text> TextElements { get; }
        public bool IsHeading { get; }
        public bool EndsSentence { get; }
        public bool EndsParagraph { get; }
    }

    internal sealed class PlaybackWordData
    {
        public PlaybackWordData(int gapCount, int breaksBefore)
        {
            GapCount = Mathf.Max(0, gapCount);
            BreaksBefore = Mathf.Max(0, breaksBefore);
        }

        public int GapCount { get; }
        public int BreaksBefore { get; }
        public List<PlaybackSpan> Spans { get; } = new List<PlaybackSpan>();
        public bool IsHeading { get; set; }
        public bool EndsSentence { get; set; }
        public bool EndsParagraph { get; set; }

        public bool HasVisibleText
        {
            get
            {
                for (int i = 0; i < Spans.Count; i++)
                {
                    if (!string.IsNullOrEmpty(Spans[i].Text))
                        return true;
                }

                return false;
            }
        }

        public bool IsEntirelyBold
        {
            get
            {
                bool hasText = false;
                for (int i = 0; i < Spans.Count; i++)
                {
                    PlaybackSpan span = Spans[i];
                    if (string.IsNullOrEmpty(span.Text))
                        continue;

                    hasText = true;
                    if (!span.Bold)
                        return false;
                }

                return hasText;
            }
        }

        public string PlainText
        {
            get
            {
                System.Text.StringBuilder builder = new System.Text.StringBuilder();
                for (int i = 0; i < Spans.Count; i++)
                    builder.Append(Spans[i].Text);
                return builder.ToString();
            }
        }
    }

    internal readonly struct PlaybackSpan
    {
        public PlaybackSpan(string text, bool bold, bool underline)
        {
            Text = text ?? string.Empty;
            Bold = bold;
            Underline = underline;
        }

        public string Text { get; }
        public bool Bold { get; }
        public bool Underline { get; }
    }

    internal static class PlaybackDocumentBuilder
    {
        public static List<PlaybackWordData> Build(ProgramReportSubmissionSnapshot snapshot)
        {
            ProgramReportMarkupDocument source = ProgramReportMarkupParser.Parse(snapshot.Body);
            List<PlaybackWordData> words = new List<PlaybackWordData>();
            bool boldOpen = false;

            for (int wordIndex = 0; wordIndex < source.Words.Count; wordIndex++)
            {
                ProgramReportMarkupWord sourceWord = source.Words[wordIndex];
                PlaybackWordData current = new PlaybackWordData(
                    sourceWord.GapCount,
                    source.BreaksBeforeWord[wordIndex]);

                for (int partIndex = 0; partIndex < sourceWord.Parts.Count; partIndex++)
                {
                    ProgramReportMarkupPart part = sourceWord.Parts[partIndex];
                    if (part.Kind == ProgramReportMarkupPartKind.Text)
                    {
                        AppendStyledText(current, part.Value, ref boldOpen);
                        continue;
                    }

                    string value = snapshot.GetSubmittedValue(part.Value).Trim();
                    if (value.Length == 0)
                        value = "\u00A0";
                    else
                        value = ReplaceAnswerWhitespaceWithNonBreakingSpaces(value);

                    // Keep the complete submitted answer in one underlined span.
                    // TMP does not draw an underline through layout spacing between
                    // separate word objects, while a non-breaking space inside the
                    // same span retains both the visual gap and the underline.
                    current.Spans.Add(new PlaybackSpan(value, boldOpen, true));
                }

                AddIfVisible(words, current);
            }

            MarkHeadings(words);
            MarkDelays(words);
            return words;
        }

        private static string ReplaceAnswerWhitespaceWithNonBreakingSpaces(string value)
        {
            char[] characters = value.ToCharArray();
            for (int i = 0; i < characters.Length; i++)
            {
                if (char.IsWhiteSpace(characters[i]))
                    characters[i] = '\u00A0';
            }

            return new string(characters);
        }

        private static void AppendStyledText(
            PlaybackWordData word,
            string value,
            ref bool boldOpen)
        {
            if (string.IsNullOrEmpty(value))
                return;

            int index = 0;
            while (index < value.Length)
            {
                int openIndex = value.IndexOf("<b>", index, StringComparison.OrdinalIgnoreCase);
                int closeIndex = value.IndexOf("</b>", index, StringComparison.OrdinalIgnoreCase);
                int tagIndex;
                bool opens;

                if (openIndex >= 0 && (closeIndex < 0 || openIndex < closeIndex))
                {
                    tagIndex = openIndex;
                    opens = true;
                }
                else if (closeIndex >= 0)
                {
                    tagIndex = closeIndex;
                    opens = false;
                }
                else
                {
                    word.Spans.Add(new PlaybackSpan(value.Substring(index), boldOpen, false));
                    break;
                }

                if (tagIndex > index)
                {
                    word.Spans.Add(new PlaybackSpan(
                        value.Substring(index, tagIndex - index),
                        boldOpen,
                        false));
                }

                boldOpen = opens;
                index = tagIndex + (opens ? 3 : 4);
            }
        }

        private static void AddIfVisible(
            List<PlaybackWordData> words,
            PlaybackWordData word)
        {
            if (word != null && word.HasVisibleText)
                words.Add(word);
        }

        private static void MarkHeadings(List<PlaybackWordData> words)
        {
            int lineStart = 0;
            while (lineStart < words.Count)
            {
                int lineEnd = lineStart + 1;
                while (lineEnd < words.Count && words[lineEnd].BreaksBefore == 0)
                    lineEnd++;

                bool allBold = true;
                for (int i = lineStart; i < lineEnd; i++)
                {
                    if (!words[i].IsEntirelyBold)
                    {
                        allBold = false;
                        break;
                    }
                }

                if (allBold)
                {
                    for (int i = lineStart; i < lineEnd; i++)
                        words[i].IsHeading = true;
                }

                lineStart = lineEnd;
            }
        }

        private static void MarkDelays(List<PlaybackWordData> words)
        {
            for (int i = 0; i < words.Count; i++)
            {
                string value = words[i].PlainText.TrimEnd();
                if (value.Length > 0)
                {
                    char last = value[value.Length - 1];
                    words[i].EndsSentence = last == '.'
                        || last == '!'
                        || last == '?'
                        || last == '。'
                        || last == '！'
                        || last == '？';
                }

                words[i].EndsParagraph = i + 1 < words.Count
                    && words[i + 1].BreaksBefore >= 2;
            }
        }
    }

    private readonly struct WindowGeometry
    {
        private WindowGeometry(
            RectTransform parent,
            int siblingIndex,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            Vector3 localScale,
            Quaternion localRotation)
        {
            Parent = parent;
            SiblingIndex = siblingIndex;
            AnchorMin = anchorMin;
            AnchorMax = anchorMax;
            Pivot = pivot;
            AnchoredPosition = anchoredPosition;
            SizeDelta = sizeDelta;
            LocalScale = localScale;
            LocalRotation = localRotation;
        }

        public RectTransform Parent { get; }
        private int SiblingIndex { get; }
        private Vector2 AnchorMin { get; }
        private Vector2 AnchorMax { get; }
        private Vector2 Pivot { get; }
        private Vector2 AnchoredPosition { get; }
        private Vector2 SizeDelta { get; }
        private Vector3 LocalScale { get; }
        private Quaternion LocalRotation { get; }

        public static WindowGeometry Capture(RectTransform rect)
        {
            return new WindowGeometry(
                rect.parent as RectTransform,
                rect.GetSiblingIndex(),
                rect.anchorMin,
                rect.anchorMax,
                rect.pivot,
                rect.anchoredPosition,
                rect.sizeDelta,
                rect.localScale,
                rect.localRotation);
        }

        public void Restore(RectTransform rect)
        {
            if (rect == null || Parent == null)
                return;

            rect.SetParent(Parent, false);
            rect.anchorMin = AnchorMin;
            rect.anchorMax = AnchorMax;
            rect.pivot = Pivot;
            rect.anchoredPosition = AnchoredPosition;
            rect.sizeDelta = SizeDelta;
            rect.localScale = LocalScale;
            rect.localRotation = LocalRotation;
            rect.SetSiblingIndex(Mathf.Clamp(SiblingIndex, 0, Parent.childCount - 1));
        }

        public void RestoreCentered(RectTransform rect)
        {
            if (rect == null || Parent == null)
                return;

            // The submission overlay and the OS desktop do not necessarily have
            // identical rect bounds. Recalculating anchoredPosition as zero after
            // reparenting therefore causes a small but visible jump. Preserve the
            // current world-space geometry so the completed report remains on the
            // exact same pixels when it returns to the OS hierarchy.
            rect.SetParent(Parent, true);
            rect.SetAsLastSibling();
        }

    }
}
