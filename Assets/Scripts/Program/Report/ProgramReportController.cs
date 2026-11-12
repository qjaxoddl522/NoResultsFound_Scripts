using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ProgramReportController : MonoBehaviour, IOSProgramWindowSaveState
{
    private const string DefaultSaveStateKey = "program.report";
    private const int BlankCharacterLimit = 32;
    private const int RussianBlankCharacterLimit = 64;

    [Header("Data")]
    [SerializeField] private ProgramReportDatabaseSO reportDatabase;

    [Header("Prefab UI")]
    [SerializeField] private RectTransform reportView;
    [SerializeField] private RectTransform documentViewport;
    [SerializeField] private RectTransform flowContent;
    [SerializeField] private TMP_Text reportTitle;
    [SerializeField] private TMP_Text bodyPreview;

    [Header("Submission")]
    [SerializeField] private ProgramSubmissionModal submissionModalPrefab;
    [SerializeField] private ProgramReportSubmissionSequence submissionSequencePrefab;
    [Tooltip("ProgramChat definition used by reports with an optional post-typing chat.")]
    [SerializeField] private OSProgramDefinition postTypingChatProgram;
    [SerializeField] private Color disabledSubmitTextColor =
        new Color32(142, 142, 142, 255);

    [Header("Report History Navigation")]
    [Tooltip("Completed org chart prefab shown before report 1.")]
    [SerializeField] private GameObject historicalOrgChartPrefab;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Color disabledNavigationButtonColor =
        new Color32(229, 229, 229, 255);

    [Header("Typography")]
    [FormerlySerializedAs("font")]
    [SerializeField] private TMP_FontAsset fallbackFont;
    [InspectorName("Fallback Body Font Size")]
    [Tooltip("Used only when the BodyPreview template has no valid font size.")]
    [SerializeField, Min(8f)] private float fontSize = 21f;
    [SerializeField, Min(12f)] private float lineHeight = 34f;

    [Header("Blank")]
    [SerializeField, Min(16f)] private float blankMinimumWidth = 104f;
    [SerializeField, Min(16f)] private float blankMaximumWidth = 320f;
    [SerializeField, Min(0f)] private float blankHorizontalPadding = 8f;
    [SerializeField, Min(0f)] private float blankCaretSafetyPadding = 4f;
    [SerializeField] private Color textColor = new Color32(30, 31, 35, 255);
    [SerializeField] private Color blankColor = new Color32(214, 37, 83, 255);

    [Header("Validation Feedback")]
    [SerializeField] private Color incorrectBackgroundColor =
        new Color32(214, 37, 83, 38);
    [SerializeField] private Color incorrectUnderlineColor =
        new Color32(196, 32, 65, 255);
    [SerializeField, Min(2f)] private float incorrectUnderlineThickness = 4f;

    [Header("Layout")]
    [SerializeField, Min(0f)] private float wordSpacing = 7f;
    [SerializeField, Min(0f)] private float lineSpacing = 7f;

    private readonly Dictionary<string, string> values =
        new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly List<ProgramReportBlankInput> visibleInputs =
        new List<ProgramReportBlankInput>();

    private RectTransform flowRoot;
    private ScrollRect documentScroll;
    private OSProgramWindow programWindow;
    private TMP_Text reportTitleText;
    private TMP_FontAsset bodyFont;
    private float bodyFontSize;
    private Button submitButton;
    private TMP_Text submitButtonLabel;
    private Color submitButtonEnabledTextColor;
    private bool submitButtonTextColorCached;
    private ProgramReportData reportData;
    private ProgramReportData currentProgressReport;
    private ProgramReportData debugReportOverride;
    private Graphic previousButtonGraphic;
    private Graphic nextButtonGraphic;
    private Color previousButtonEnabledColor;
    private Color nextButtonEnabledColor;
    private bool previousButtonColorCached;
    private bool nextButtonColorCached;
    private StoryFlagStore subscribedFlagStore;
    private Coroutine deferredFitRoutine;
    private Coroutine submissionCommitRoutine;
    private ProgramSubmissionModal submissionModal;
    private ProgramReportSubmissionSequence activeSubmissionSequence;
    private bool submissionSucceeded;
    private string pendingSubmittedReportId = string.Empty;
    private string submissionLockedReportId = string.Empty;
    private bool uiBuilt;
    private bool isRendering;
    private bool submissionPlaybackActive;
    private bool submissionInteractionAllowed = true;
    private bool reportUpdatePendingAfterSubmissionPlayback;
    private bool submissionResultCommitInProgress;
    private string reportLogAttemptId = string.Empty;
    private string reportLogAttemptReportId = string.Empty;
    private float reportLogStartedAtPlaytime;
    private int reportLogSubmitIndex;
    private bool debugAutofillUsed;

    public string SaveStateKey => DefaultSaveStateKey;
    public ProgramReportDatabaseSO ReportDatabase => reportDatabase;
    public ProgramReportData ReportData => currentProgressReport != null
        ? currentProgressReport
        : reportData;
    internal bool IsSubmissionResultCommitComplete => !submissionResultCommitInProgress;
    public event Action<ProgramReportBlankEvaluation> BlankEvaluated;

    private void Awake()
    {
        BindPrefabUi();
        BindSubmitButton();
        BindNavigationButtons();
        SubscribeProgress();
        ResolveCurrentReport();
        RenderCurrentReport();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
    }

    private void Update()
    {
        if (!uiBuilt || !Input.GetKeyDown(KeyCode.Tab))
            return;

        TMPInputFieldImeSupport.CommitActiveComposition();

        MoveBlankInputFocus(
            Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
    }

    private void OnDestroy()
    {
        if (activeSubmissionSequence != null)
            activeSubmissionSequence.CancelImmediately(false);

        if (deferredFitRoutine != null)
            StopCoroutine(deferredFitRoutine);

        if (submissionCommitRoutine != null)
        {
            StopCoroutine(submissionCommitRoutine);
            submissionCommitRoutine = null;
            submissionResultCommitInProgress = false;
        }

        if (submitButton != null)
            submitButton.onClick.RemoveListener(BeginSubmission);

        UnbindNavigationButtons();

        UnsubscribeProgress();
        ClearVisibleInputs();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (!uiBuilt || flowRoot == null)
            return;

        LayoutRebuilder.MarkLayoutForRebuild(flowRoot);
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        if (!Application.isPlaying || !uiBuilt)
            return;

        if (submissionPlaybackActive)
        {
            reportUpdatePendingAfterSubmissionPlayback = true;
            return;
        }

        RenderCurrentReport();
    }

    public void Configure(ProgramReportDatabaseSO database, TMP_FontAsset fallbackReportFont)
    {
        reportDatabase = database;
        debugReportOverride = null;
        fallbackFont = fallbackReportFont;

        if (!Application.isPlaying)
            return;

        BindPrefabUi();
        BindSubmitButton();
        BindNavigationButtons();
        SubscribeProgress();
        ResolveCurrentReport();
        RenderCurrentReport();
    }

    public bool BeginReadOnlySubmissionPlayback(
        string playbackId,
        string title,
        string body,
        string modalTitle,
        IReadOnlyList<string> stageMessages,
        Func<string> completionCallback,
        Action resultConfirmedCallback,
        Action sequenceFinishedCallback,
        Action sequenceFailedCallback)
    {
        if (activeSubmissionSequence != null)
            return false;

        BindPrefabUi();
        BindSubmitButton();
        if (!uiBuilt
            || programWindow == null
            || bodyFont == null
            || submissionSequencePrefab == null
            || submissionModalPrefab == null)
        {
            return false;
        }

        RectTransform overlayHost = ResolveSubmissionOverlayHost();
        if (overlayHost == null)
            return false;

        ProgramReportSubmissionSnapshot snapshot =
            new ProgramReportSubmissionSnapshot(
                playbackId,
                title,
                body,
                new Dictionary<string, string>(StringComparer.Ordinal),
                bodyFont,
                bodyFontSize,
                lineHeight,
                wordSpacing,
                lineSpacing,
                textColor,
                blankColor);

        ProgramReportSubmissionSequence sequence =
            ProgramReportSubmissionSequence.Create(
                submissionSequencePrefab,
                overlayHost);
        if (sequence == null)
            return false;

        activeSubmissionSequence = sequence;
        SetSubmissionInteraction(false);
        bool started = sequence.Begin(
            this,
            snapshot,
            submissionModalPrefab,
            modalTitle,
            stageMessages,
            completionCallback,
            resultConfirmedCallback,
            () =>
            {
                activeSubmissionSequence = null;
                sequenceFinishedCallback?.Invoke();
            },
            () =>
            {
                activeSubmissionSequence = null;
                sequenceFailedCallback?.Invoke();
            },
            ProgramReportSubmissionCompletionMode.RetainCenteredForExternalTransition);
        if (started)
            return true;

        activeSubmissionSequence = null;
        Destroy(sequence.gameObject);
        return false;
    }

    public ProgramReportEvaluationSummary EvaluateCurrentReport()
    {
        return EvaluateCurrentReport(null);
    }

    private ProgramReportEvaluationSummary EvaluateCurrentReport(
        ReportLogSubmissionContext? logContext)
    {
        if (reportData == null)
        {
            Debug.LogWarning("[ProgramReport] No current report to evaluate.", this);
            return new ProgramReportEvaluationSummary(string.Empty, 0, 0);
        }

        int correctCount = 0;
        IReadOnlyList<ProgramReportBlankData> blanks = reportData.Blanks;
        for (int i = 0; i < blanks.Count; i++)
        {
            ProgramReportBlankData blank = blanks[i];
            if (blank == null || string.IsNullOrWhiteSpace(blank.BlankId))
                continue;

            string input = GetValue(reportData.ReportId, blank.BlankId);
            bool isCorrect = IsCorrectAnswer(blank, input);
            SetBlankIncorrectState(blank.BlankId, !isCorrect);
            if (isCorrect)
                correctCount++;

            ProgramReportBlankEvaluation evaluation = new ProgramReportBlankEvaluation(
                reportData.ReportId,
                blank.BlankId,
                input,
                isCorrect);

            BlankEvaluated?.Invoke(evaluation);
            if (logContext.HasValue)
            {
                ReportLogSubmissionContext context = logContext.Value;
                GameLogEventBus.Publish(new ReportBlankResultLog(
                    context.AttemptId,
                    context.SubmitIndex,
                    reportData.ReportId,
                    blank.BlankId,
                    NormalizeAnswer(input),
                    isCorrect,
                    context.ElapsedSeconds));
            }

            Debug.Log(
                $"[ProgramReport] report={reportData.ReportId}, blank={blank.BlankId}, " +
                $"input=\"{input}\", correct={isCorrect}",
                this);
        }

        ProgramReportEvaluationSummary summary =
            new ProgramReportEvaluationSummary(reportData.ReportId, correctCount, blanks.Count);
        Debug.Log(
            $"[ProgramReport] report={reportData.ReportId} result={correctCount}/{blanks.Count}",
            this);
        return summary;
    }

    public int FillCorrectAnswersForDebug()
    {
        if (reportData == null)
            return 0;

        int filledCount = 0;
        for (int i = 0; i < visibleInputs.Count; i++)
        {
            ProgramReportBlankInput input = visibleInputs[i];
            if (input == null
                || !reportData.TryGetBlank(input.BlankId, out ProgramReportBlankData blank))
            {
                continue;
            }

            IReadOnlyList<string> answers = blank.Answers;
            string answer = string.Empty;
            if (answers != null)
            {
                for (int answerIndex = 0; answerIndex < answers.Count; answerIndex++)
                {
                    if (string.IsNullOrWhiteSpace(answers[answerIndex]))
                        continue;

                    answer = LimitBlankValue(answers[answerIndex]);
                    break;
                }
            }

            if (answer.Length == 0)
                continue;

            if (string.Equals(input.Value, answer, StringComparison.Ordinal))
                continue;

            input.SetValueWithoutNotify(answer);
            values[BuildValueKey(reportData.ReportId, input.BlankId)] = answer;
            filledCount++;
        }

        if (flowRoot != null)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(flowRoot);
            FitWindowToReport();
            ScheduleDeferredWindowFit();
        }

        if (filledCount > 0)
            debugAutofillUsed = true;

        return filledCount;
    }

    public bool TryAdvanceToNextReportForDebug(out string nextReportId)
    {
        nextReportId = string.Empty;
        if (reportDatabase == null || reportData == null)
        {
            Debug.LogWarning(
                "[ProgramReport] Debug advance needs a report database and current report.",
                this);
            return false;
        }

        IReadOnlyList<ProgramReportDatabaseEntry> reports = reportDatabase.Reports;
        int currentIndex = -1;
        for (int i = 0; i < reports.Count; i++)
        {
            ProgramReportData candidate = reports[i]?.Report;
            if (candidate == reportData
                || (candidate != null
                    && string.Equals(
                        candidate.ReportId,
                        reportData.ReportId,
                        StringComparison.Ordinal)))
            {
                currentIndex = i;
                break;
            }
        }

        if (currentIndex < 0)
        {
            Debug.LogWarning(
                $"[ProgramReport] Current report '{reportData.ReportId}' is not in the assigned database.",
                this);
            return false;
        }

        for (int i = currentIndex + 1; i < reports.Count; i++)
        {
            ProgramReportData nextReport = reports[i]?.Report;
            if (nextReport == null)
                continue;

            debugReportOverride = nextReport;
            reportData = nextReport;
            currentProgressReport = nextReport;
            nextReportId = nextReport.ReportId;
            RenderCurrentReportWithUpdateTransition();
            Debug.Log(
                $"[ProgramReport] Debug advanced to report '{nextReportId}' at database index {i}.",
                this);
            return true;
        }

        Debug.Log(
            $"[ProgramReport] Current report '{reportData.ReportId}' is the last valid report in the database.",
            this);
        return false;
    }

    public string CaptureWindowStateJson()
    {
        ProgramReportData saveReport = currentProgressReport != null
            ? currentProgressReport
            : reportData;
        ProgramReportSnapshot snapshot = new ProgramReportSnapshot
        {
            reportId = saveReport != null ? saveReport.ReportId : string.Empty,
            submissionLockedReportId = submissionLockedReportId
        };

        if (saveReport != null)
        {
            IReadOnlyList<ProgramReportBlankData> blanks = saveReport.Blanks;
            for (int blankIndex = 0; blankIndex < blanks.Count; blankIndex++)
            {
                ProgramReportBlankData blank = blanks[blankIndex];
                if (blank == null || string.IsNullOrWhiteSpace(blank.BlankId))
                    continue;

                snapshot.blanks.Add(new ProgramReportBlankSnapshot
                {
                    blankId = blank.BlankId,
                    value = GetValue(saveReport.ReportId, blank.BlankId)
                });
            }
        }

        return JsonUtility.ToJson(snapshot);
    }

    public void RestoreWindowStateJson(string json)
    {
        ProgramReportData restoreReport = currentProgressReport != null
            ? currentProgressReport
            : reportData;
        if (string.IsNullOrWhiteSpace(json) || restoreReport == null)
            return;

        ProgramReportSnapshot snapshot;
        try
        {
            snapshot = JsonUtility.FromJson<ProgramReportSnapshot>(json);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[ProgramReport] Could not restore state: {exception.Message}", this);
            return;
        }

        if (snapshot == null
            || !string.Equals(snapshot.reportId, restoreReport.ReportId, StringComparison.Ordinal))
        {
            Debug.LogWarning(
                $"[ProgramReport] Ignored state for report '{snapshot?.reportId ?? string.Empty}'.",
                this);
            return;
        }

        values.Clear();
        submissionLockedReportId = string.Equals(
            snapshot.submissionLockedReportId,
            restoreReport.ReportId,
            StringComparison.Ordinal)
                ? snapshot.submissionLockedReportId
                : string.Empty;
        if (snapshot.blanks != null)
        {
            for (int i = 0; i < snapshot.blanks.Count; i++)
            {
                ProgramReportBlankSnapshot saved = snapshot.blanks[i];
                if (saved == null
                    || !restoreReport.TryGetBlank(saved.blankId, out _))
                {
                    continue;
                }

                values[BuildValueKey(restoreReport.ReportId, saved.blankId)] =
                    LimitBlankValue(saved.value);
            }
        }

        BindPrefabUi();
        RenderCurrentReport();
    }

    public static string NormalizeAnswer(string value)
    {
        return ProgramReportAnswerMatcher.Normalize(value);
    }

    private bool IsCorrectAnswer(ProgramReportBlankData blank, string input)
    {
        bool matchesAnswer = ProgramReportAnswerMatcher.Matches(
                input,
                blank.Answers)
            || MatchesInterchangeableAnswerGroup(blank, input);

        if (!matchesAnswer)
            return false;

        return !IsDuplicateInterchangeableAnswer(blank, input);
    }

    private bool MatchesInterchangeableAnswerGroup(
        ProgramReportBlankData currentBlank,
        string currentInput)
    {
        string groupId = currentBlank.InterchangeableAnswerGroupId;
        if (string.IsNullOrEmpty(groupId))
            return false;

        IReadOnlyList<ProgramReportBlankData> blanks = reportData.Blanks;
        for (int i = 0; i < blanks.Count; i++)
        {
            ProgramReportBlankData candidate = blanks[i];
            if (candidate == null
                || !string.Equals(
                    candidate.InterchangeableAnswerGroupId,
                    groupId,
                    StringComparison.Ordinal))
            {
                continue;
            }

            if (ProgramReportAnswerMatcher.Matches(
                currentInput,
                candidate.Answers))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsDuplicateInterchangeableAnswer(
        ProgramReportBlankData currentBlank,
        string currentInput)
    {
        string groupId = currentBlank.InterchangeableAnswerGroupId;
        if (string.IsNullOrEmpty(groupId)
            || string.IsNullOrEmpty(ProgramReportAnswerMatcher.Normalize(currentInput)))
        {
            return false;
        }

        IReadOnlyList<ProgramReportBlankData> blanks = reportData.Blanks;
        for (int i = 0; i < blanks.Count; i++)
        {
            ProgramReportBlankData answerDefinition = blanks[i];
            if (answerDefinition == null
                || !string.Equals(
                    answerDefinition.InterchangeableAnswerGroupId,
                    groupId,
                    StringComparison.Ordinal)
                || !ProgramReportAnswerMatcher.Matches(
                    currentInput,
                    answerDefinition.Answers))
            {
                continue;
            }

            int matchingInputCount = 0;
            for (int blankIndex = 0; blankIndex < blanks.Count; blankIndex++)
            {
                ProgramReportBlankData submittedBlank = blanks[blankIndex];
                if (submittedBlank == null
                    || !string.Equals(
                        submittedBlank.InterchangeableAnswerGroupId,
                        groupId,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                string submittedInput = GetValue(
                    reportData.ReportId,
                    submittedBlank.BlankId);
                if (!ProgramReportAnswerMatcher.Matches(
                    submittedInput,
                    answerDefinition.Answers))
                {
                    continue;
                }

                matchingInputCount++;
                if (matchingInputCount > 1)
                    return true;
            }
        }

        return false;
    }

    private void BindPrefabUi()
    {
        if (uiBuilt)
            return;

        reportView ??= FindDescendant(transform, "ReportView") as RectTransform;
        documentViewport ??= FindDescendant(transform, "Viewport") as RectTransform;
        flowContent ??= FindDescendant(transform, "FlowContent") as RectTransform;
        reportTitle ??= FindDescendant(transform, "ReportTitle")?.GetComponent<TMP_Text>();
        bodyPreview ??= FindDescendant(transform, "BodyPreview")?.GetComponent<TMP_Text>();
        programWindow ??= GetComponentInParent<OSProgramWindow>(true);

        bodyFont = bodyPreview != null && bodyPreview.font != null
            ? bodyPreview.font
            : fallbackFont;
        bodyFontSize = bodyPreview != null && bodyPreview.fontSize > 0f
            ? bodyPreview.fontSize
            : fontSize;

        if (reportView == null
            || documentViewport == null
            || flowContent == null
            || reportTitle == null
            || programWindow == null)
        {
            Debug.LogError(
                "[ProgramReport] ProgramReport.prefab has incomplete UI references.",
                this);
            return;
        }

        flowRoot = flowContent;
        documentScroll = documentViewport.GetComponentInParent<ScrollRect>();
        reportTitleText = reportTitle;

        ProgramReportFlowLayoutGroup flow =
            flowRoot.GetComponent<ProgramReportFlowLayoutGroup>();
        if (flow != null)
        {
            flow.HorizontalSpacing = wordSpacing;
            flow.VerticalSpacing = lineSpacing;
            flow.DefaultLineHeight = lineHeight;
        }

        uiBuilt = true;
    }

    private void BindSubmitButton()
    {
        submitButton ??= FindDescendant(transform, "SumbitButton")?.GetComponent<Button>();
        submitButton ??= FindDescendant(transform, "SubmitButton")?.GetComponent<Button>();
        if (submitButton == null)
        {
            Debug.LogWarning("[ProgramReport] Submit button was not found.", this);
            return;
        }

        submitButton.onClick.RemoveListener(BeginSubmission);
        submitButton.onClick.AddListener(BeginSubmission);

        if (submitButtonLabel == null)
            submitButtonLabel = submitButton.GetComponentInChildren<TMP_Text>(true);

        if (submitButtonLabel != null && !submitButtonTextColorCached)
        {
            submitButtonEnabledTextColor = submitButtonLabel.color;
            submitButtonTextColorCached = true;
        }

        UpdateSubmitButtonTextColor(submitButton.interactable);
    }

    private void BindNavigationButtons()
    {
        previousButton ??= FindDescendant(transform, "PreviousButton")?.GetComponent<Button>();
        nextButton ??= FindDescendant(transform, "NextButton")?.GetComponent<Button>();

        if (previousButton != null)
        {
            previousButton.onClick.RemoveListener(HandlePreviousReportClicked);
            previousButton.onClick.AddListener(HandlePreviousReportClicked);
            previousButtonGraphic = previousButton.targetGraphic;
            if (previousButtonGraphic != null && !previousButtonColorCached)
            {
                previousButtonEnabledColor = previousButtonGraphic.color;
                previousButtonColorCached = true;
            }
        }

        if (nextButton != null)
        {
            nextButton.onClick.RemoveListener(HandleNextReportClicked);
            nextButton.onClick.AddListener(HandleNextReportClicked);
            nextButtonGraphic = nextButton.targetGraphic;
            if (nextButtonGraphic != null && !nextButtonColorCached)
            {
                nextButtonEnabledColor = nextButtonGraphic.color;
                nextButtonColorCached = true;
            }
        }

        UpdateNavigationButtons();
    }

    private void UnbindNavigationButtons()
    {
        if (previousButton != null)
            previousButton.onClick.RemoveListener(HandlePreviousReportClicked);
        if (nextButton != null)
            nextButton.onClick.RemoveListener(HandleNextReportClicked);
    }

    private void HandlePreviousReportClicked()
    {
        if (CanOpenHistoricalOrgChart())
        {
            OpenHistoricalOrgChart();
            return;
        }

        NavigateToReport(-1);
    }

    private void HandleNextReportClicked()
    {
        NavigateToReport(1);
    }

    private void NavigateToReport(int direction)
    {
        if (direction == 0
            || submissionPlaybackActive
            || activeSubmissionSequence != null
            || submissionResultCommitInProgress
            || !TryGetAdjacentAccessibleReport(direction, out ProgramReportData target))
        {
            return;
        }

        reportData = target;
        RenderCurrentReport();
    }

    public void BeginSubmission()
    {
        if (reportData == null
            || IsViewingHistoricalReport()
            || programWindow == null
            || IsCurrentReportSubmissionLocked()
            || activeSubmissionSequence != null)
        {
            return;
        }

        SaveBeforeSubmission();

        submissionSucceeded = false;
        pendingSubmittedReportId = string.Empty;

        ProgramReportEvaluationSummary summary = EvaluateCurrentReport(
            CreateReportLogSubmissionContext());
        if (!summary.IsFullyCorrect)
        {
            ProgramSubmissionFeedback.ShowInsufficientEvidence(this);
            return;
        }

        pendingSubmittedReportId = reportData.ReportId;

        if (TryBeginSubmissionSequence())
            return;

        BeginLegacySubmission();
    }

    private void BeginLegacySubmission()
    {
        submissionModal ??= programWindow.GetComponentInChildren<ProgramSubmissionModal>(true);
        submissionModal ??= ProgramSubmissionModal.Create(
            submissionModalPrefab,
            programWindow.RectTransform);
        if (submissionModal == null)
            return;

        submissionModal.Configure(bodyFont);
        submissionModal.Begin(
            DocumentUILocalization.Get(
                "document.report.transmission.title",
                "NIRIS 보고서 전송"),
            new[]
            {
                DocumentUILocalization.Get(
                    "document.transmission.check_inputs",
                    "NIRIS 입력 항목을 확인하는 중..."),
                DocumentUILocalization.Get(
                    "document.report.transmission.check_format",
                    "보고서 형식을 검증하는 중..."),
                DocumentUILocalization.Get(
                    "document.report.transmission.packetize",
                    "보고서 데이터를 전송 패킷으로 변환하는 중..."),
                DocumentUILocalization.Get(
                    "document.transmission.connecting",
                    "NIRIS 중앙 기록 서버에 연결하는 중..."),
                DocumentUILocalization.Get(
                    "document.report.transmission.sending",
                    "보고서 패킷을 전송하는 중..."),
                DocumentUILocalization.Get(
                    "document.transmission.waiting_response",
                    "NIRIS 서버 응답을 기다리는 중...")
            },
            CompleteReportSubmission,
            SetSubmissionInteraction,
            HandleSubmissionResultConfirmed);
    }

    private bool TryBeginSubmissionSequence()
    {
        if (submissionSequencePrefab == null
            || submissionModalPrefab == null
            || activeSubmissionSequence != null)
        {
            return false;
        }

        if (reportData != null
            && reportData.HasPostTypingChat
            && postTypingChatProgram == null)
        {
            Debug.LogError(
                $"[ProgramReport] '{reportData.ReportId}' needs a ProgramChat definition "
                + "for its post-typing chat.",
                this);
            return false;
        }

        RectTransform overlayHost = ResolveSubmissionOverlayHost();
        if (overlayHost == null)
            return false;

        Dictionary<string, string> submittedValues =
            new Dictionary<string, string>(StringComparer.Ordinal);
        IReadOnlyList<ProgramReportBlankData> blanks = reportData.Blanks;
        for (int i = 0; i < blanks.Count; i++)
        {
            ProgramReportBlankData blank = blanks[i];
            if (blank == null || string.IsNullOrWhiteSpace(blank.BlankId))
                continue;

            submittedValues[blank.BlankId] =
                GetValue(reportData.ReportId, blank.BlankId);
        }

        ProgramReportSubmissionSnapshot snapshot =
            new ProgramReportSubmissionSnapshot(
                reportData.ReportId,
                reportData.Title,
                reportData.Body,
                submittedValues,
                bodyFont,
                bodyFontSize,
                lineHeight,
                wordSpacing,
                lineSpacing,
                textColor,
                blankColor);

        ProgramReportSubmissionSequence sequence =
            ProgramReportSubmissionSequence.Create(
                submissionSequencePrefab,
                overlayHost);
        if (sequence == null)
            return false;

        activeSubmissionSequence = sequence;
        SetSubmissionInteraction(false);
        ProgramReportPostTypingChatRequest postTypingChat =
            CreatePostTypingChatRequest(reportData, postTypingChatProgram);
        ProgramReportSubmissionCompletionMode completionMode =
            ResolveSubmissionCompletionMode(reportData);
        bool started = sequence.Begin(
            this,
            snapshot,
            submissionModalPrefab,
            GetSubmissionModalTitle(),
            GetSubmissionStageMessages(),
            CompleteReportSubmission,
            HandleSubmissionResultConfirmed,
            HandleSubmissionSequenceFinished,
            HandleSubmissionSequenceFailed,
            completionMode,
            postTypingChat);
        if (started)
            return true;

        activeSubmissionSequence = null;
        SetSubmissionInteraction(true);
        Destroy(sequence.gameObject);
        return false;
    }

    private static ProgramReportSubmissionCompletionMode ResolveSubmissionCompletionMode(
        ProgramReportData data)
    {
        return data != null
            && data.HasPostTypingChat
            && data.PostTypingChatCompletion ==
                ProgramReportPostTypingChatCompletion.EndingChoiceHandoff
                ? ProgramReportSubmissionCompletionMode.RetainCenteredForExternalTransition
                : ProgramReportSubmissionCompletionMode.RestoreToProgramWindow;
    }

    private static ProgramReportPostTypingChatRequest CreatePostTypingChatRequest(
        ProgramReportData data,
        OSProgramDefinition chatProgram)
    {
        if (data == null || !data.HasPostTypingChat)
            return null;

        return new ProgramReportPostTypingChatRequest(
            data.ReportId,
            data.PostTypingChatScenario,
            data.PostTypingChatDelay,
            data.PostTypingChatCompletion,
            chatProgram);
    }

    private RectTransform ResolveSubmissionOverlayHost()
    {
        Canvas canvas = programWindow != null
            ? programWindow.GetComponentInParent<Canvas>(true)
            : null;
        Canvas rootCanvas = canvas != null ? canvas.rootCanvas : null;
        if (rootCanvas != null && rootCanvas.transform is RectTransform rootCanvasRect)
            return rootCanvasRect;

        return programWindow != null
            ? programWindow.RectTransform.parent as RectTransform
            : null;
    }

    private static string GetSubmissionModalTitle()
    {
        return DocumentUILocalization.Get(
            "document.report.transmission.title",
            "NIRIS 보고서 전송");
    }

    private static IReadOnlyList<string> GetSubmissionStageMessages()
    {
        return new[]
        {
            DocumentUILocalization.Get(
                "document.transmission.check_inputs",
                "NIRIS 입력 항목을 확인하는 중..."),
            DocumentUILocalization.Get(
                "document.report.transmission.check_format",
                "보고서 형식을 검증하는 중..."),
            DocumentUILocalization.Get(
                "document.report.transmission.packetize",
                "보고서 데이터를 전송 패킷으로 변환하는 중..."),
            DocumentUILocalization.Get(
                "document.transmission.connecting",
                "NIRIS 중앙 기록 서버에 연결하는 중..."),
            DocumentUILocalization.Get(
                "document.report.transmission.sending",
                "보고서 패킷을 전송하는 중..."),
            DocumentUILocalization.Get(
                "document.transmission.waiting_response",
                "NIRIS 서버 응답을 기다리는 중...")
        };
    }

    private void HandleSubmissionSequenceFinished()
    {
        activeSubmissionSequence = null;
    }

    private void HandleSubmissionSequenceFailed()
    {
        activeSubmissionSequence = null;
        SetSubmissionInteraction(true);
        BeginLegacySubmission();
    }

    private string CompleteReportSubmission()
    {
        submissionSucceeded = true;
        return DocumentUILocalization.Get(
            "document.report.transmission.success",
            "보고서가 NIRIS 중앙 기록 서버에 등록되었습니다.");
    }

    private void HandleSubmissionResultConfirmed()
    {
        if (!submissionSucceeded || submissionResultCommitInProgress)
            return;

        submissionSucceeded = false;
        string submittedReportId = pendingSubmittedReportId;
        submissionLockedReportId = submittedReportId;
        SetSubmissionInteraction(false);
        submissionResultCommitInProgress = true;
        submissionCommitRoutine = StartCoroutine(
            CommitSubmissionResultOverFrames(submittedReportId));
    }

    private IEnumerator CommitSubmissionResultOverFrames(string submittedReportId)
    {
        // Keep submission completion off the confirmation click frame. The modal
        // can disappear first, leaving a visually stable completed report.
        yield return null;

        pendingSubmittedReportId = string.Empty;

        // Keep the broader story event off the confirmation click frame so the
        // completed report remains visually stable while its modal disappears.
        yield return null;

        StoryEventBus.Raise(
            ProgramSubmissionStoryEvents.SucceededEventId,
            submittedReportId,
            this);

        yield return null;
        submissionCommitRoutine = null;
        submissionResultCommitInProgress = false;
    }

    private void SaveBeforeSubmission()
    {
        if (!GameSaveService.SaveAutosave())
        {
            Debug.LogWarning(
                "[ProgramReport] Could not create the pre-submission autosave.",
                this);
        }
    }

    private void SetSubmissionInteraction(bool interactable)
    {
        submissionInteractionAllowed = interactable;
        interactable &= !IsCurrentReportSubmissionLocked()
            && !IsViewingHistoricalReport();

        if (submitButton != null)
        {
            submitButton.interactable = interactable;
            UpdateSubmitButtonTextColor(interactable);
        }

        for (int i = 0; i < visibleInputs.Count; i++)
        {
            TMP_InputField field = visibleInputs[i] != null
                ? visibleInputs[i].InputField
                : null;
            if (field != null)
                field.interactable = interactable;
        }

        UpdateNavigationButtons();
    }

    private bool IsViewingHistoricalReport()
    {
        return reportData != null
            && currentProgressReport != null
            && reportData != currentProgressReport
            && !string.Equals(
                reportData.ReportId,
                currentProgressReport.ReportId,
                StringComparison.Ordinal);
    }

    private void UpdateNavigationButtons()
    {
        bool navigationAllowed = submissionInteractionAllowed
            && !submissionPlaybackActive
            && activeSubmissionSequence == null
            && !submissionResultCommitInProgress;
        bool canGoPrevious = navigationAllowed
            && (TryGetAdjacentAccessibleReport(-1, out _)
                || CanOpenHistoricalOrgChart());
        bool canGoNext = navigationAllowed
            && TryGetAdjacentAccessibleReport(1, out _);

        ApplyNavigationButtonState(
            previousButton,
            previousButtonGraphic,
            previousButtonEnabledColor,
            previousButtonColorCached,
            canGoPrevious);
        ApplyNavigationButtonState(
            nextButton,
            nextButtonGraphic,
            nextButtonEnabledColor,
            nextButtonColorCached,
            canGoNext);
    }

    private void ApplyNavigationButtonState(
        Button button,
        Graphic graphic,
        Color enabledColor,
        bool enabledColorCached,
        bool interactable)
    {
        if (button != null)
            button.interactable = interactable;

        if (graphic != null)
        {
            graphic.color = interactable && enabledColorCached
                ? enabledColor
                : disabledNavigationButtonColor;
        }
    }

    private bool TryGetAdjacentAccessibleReport(
        int direction,
        out ProgramReportData adjacentReport)
    {
        adjacentReport = null;
        if (reportDatabase == null || reportData == null || direction == 0)
            return false;

        IReadOnlyList<ProgramReportDatabaseEntry> reports = reportDatabase.Reports;
        int viewedIndex = FindReportIndex(reports, reportData);
        int currentIndex = FindReportIndex(reports, currentProgressReport);
        if (viewedIndex < 0 || currentIndex < 0)
            return false;

        int index = viewedIndex + Math.Sign(direction);
        while (index >= 0 && index <= currentIndex && index < reports.Count)
        {
            ProgramReportData candidate = reports[index]?.Report;
            if (candidate != null)
            {
                adjacentReport = candidate;
                return true;
            }

            index += Math.Sign(direction);
        }

        return false;
    }

    private bool CanOpenHistoricalOrgChart()
    {
        if (historicalOrgChartPrefab == null
            || reportDatabase == null
            || reportData == null)
        {
            return false;
        }

        IReadOnlyList<ProgramReportDatabaseEntry> reports = reportDatabase.Reports;
        int viewedIndex = FindReportIndex(reports, reportData);
        if (viewedIndex < 0)
            return false;

        for (int i = 0; i < viewedIndex; i++)
        {
            if (reports[i]?.Report != null)
                return false;
        }

        return true;
    }

    private void OpenHistoricalOrgChart()
    {
        if (!CanOpenHistoricalOrgChart()
            || !submissionInteractionAllowed
            || submissionPlaybackActive
            || activeSubmissionSequence != null
            || submissionResultCommitInProgress)
        {
            return;
        }

        BindPrefabUi();
        OSProgramManager programManager = programWindow != null
            ? programWindow.GetComponentInParent<OSProgramManager>(true)
            : null;
        if (programManager == null)
        {
            programManager = FindFirstObjectByType<OSProgramManager>(
                FindObjectsInactive.Include);
        }

        string viewedReportId = reportData != null
            ? reportData.ReportId
            : string.Empty;
        OSProgramWindow historicalWindow = programManager != null
            ? programManager.OpenHistoricalVariantInPlace(
                programWindow,
                historicalOrgChartPrefab,
                candidate =>
                {
                    OrgChartBoard candidateBoard = candidate != null
                        ? candidate.GetComponentInChildren<OrgChartBoard>(true)
                        : null;
                    candidateBoard?.ConfigureCompletedReadOnlyView(
                        () => programManager.ReturnToCurrentProgramVariant(candidate));
                },
                candidate =>
                {
                    ProgramReportController candidateReport = candidate != null
                        ? candidate.GetComponentInChildren<ProgramReportController>(true)
                        : null;
                    candidateReport?.ShowAccessibleReport(viewedReportId);
                })
            : null;
        OrgChartBoard board = historicalWindow != null
            ? historicalWindow.GetComponentInChildren<OrgChartBoard>(true)
            : null;
        board?.ConfigureCompletedReadOnlyView(
            () => programManager.ReturnToCurrentProgramVariant(historicalWindow));
    }

    private void ShowAccessibleReport(string reportId)
    {
        if (reportDatabase == null
            || !reportDatabase.TryFindReport(reportId, out ProgramReportData target)
            || !IsAccessibleReport(target, currentProgressReport))
        {
            return;
        }

        reportData = target;
        RenderCurrentReport();
    }

    private static int FindReportIndex(
        IReadOnlyList<ProgramReportDatabaseEntry> reports,
        ProgramReportData report)
    {
        if (reports == null || report == null)
            return -1;

        for (int i = 0; i < reports.Count; i++)
        {
            ProgramReportData candidate = reports[i]?.Report;
            if (candidate == report
                || (candidate != null
                    && string.Equals(
                        candidate.ReportId,
                        report.ReportId,
                        StringComparison.Ordinal)))
            {
                return i;
            }
        }

        return -1;
    }

    private void UpdateSubmitButtonTextColor(bool interactable)
    {
        if (submitButtonLabel == null || !submitButtonTextColorCached)
            return;

        submitButtonLabel.color = interactable
            ? submitButtonEnabledTextColor
            : disabledSubmitTextColor;
    }

    private bool IsCurrentReportSubmissionLocked()
    {
        return reportData != null
            && !string.IsNullOrWhiteSpace(submissionLockedReportId)
            && string.Equals(
                submissionLockedReportId,
                reportData.ReportId,
                StringComparison.Ordinal);
    }

    private void ReleaseSubmissionLockAfterReportUpdate()
    {
        ProgramReportData progressReport = currentProgressReport != null
            ? currentProgressReport
            : reportData;
        if (progressReport == null
            || string.IsNullOrWhiteSpace(submissionLockedReportId)
            || string.Equals(
                submissionLockedReportId,
                progressReport.ReportId,
                StringComparison.Ordinal))
        {
            return;
        }

        submissionLockedReportId = string.Empty;
    }

    internal bool PrepareSubmissionPlayback(
        ProgramReportSubmissionSnapshot snapshot,
        List<ProgramReportSubmissionSequence.PlaybackWordView> revealWords,
        out RectTransform window,
        out RectTransform viewport,
        out RectTransform content)
    {
        window = null;
        viewport = null;
        content = null;

        BindPrefabUi();
        if (!uiBuilt
            || snapshot == null
            || revealWords == null
            || programWindow == null
            || documentViewport == null
            || flowRoot == null)
        {
            return false;
        }

        if (deferredFitRoutine != null)
        {
            StopCoroutine(deferredFitRoutine);
            deferredFitRoutine = null;
        }

        submissionPlaybackActive = true;
        // The submission sequence controls the document position while typing.
        if (documentScroll != null)
        {
            documentScroll.StopMovement();
            SetDocumentScrollInputEnabled(false);
        }
        reportUpdatePendingAfterSubmissionPlayback = false;
        ClearVisibleInputs();
        ClearChildren(flowRoot);
        revealWords.Clear();

        reportTitleText.text = string.IsNullOrWhiteSpace(snapshot.Title)
            ? "Report"
            : snapshot.Title;
        flowRoot.anchoredPosition = Vector2.zero;

        List<ProgramReportSubmissionSequence.PlaybackWordData> words =
            ProgramReportSubmissionSequence.PlaybackDocumentBuilder.Build(snapshot);
        for (int wordIndex = 0; wordIndex < words.Count; wordIndex++)
        {
            ProgramReportSubmissionSequence.PlaybackWordData word = words[wordIndex];
            RectTransform wordRoot = CreateWordRoot(word.GapCount, word.BreaksBefore);
            CanvasGroup group = wordRoot.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            List<TMP_Text> wordTextElements = new List<TMP_Text>(word.Spans.Count);

            for (int spanIndex = 0; spanIndex < word.Spans.Count; spanIndex++)
            {
                ProgramReportSubmissionSequence.PlaybackSpan span = word.Spans[spanIndex];
                FontStyles style = span.Bold ? FontStyles.Bold : FontStyles.Normal;
                if (span.Underline)
                    style |= FontStyles.Underline;

                TMP_Text text = CreateText(
                    span.Underline ? "Answer" : "Text",
                    wordRoot,
                    span.Text,
                    bodyFontSize,
                    style);
                text.richText = false;
                text.color = textColor;
                text.alignment = TextAlignmentOptions.MidlineLeft;
                text.textWrappingMode = TextWrappingModes.Normal;
                text.overflowMode = TextOverflowModes.Overflow;
                text.raycastTarget = false;
                text.maxVisibleCharacters = 0;
                wordTextElements.Add(text);
            }

            revealWords.Add(new ProgramReportSubmissionSequence.PlaybackWordView(
                wordRoot,
                group,
                wordTextElements,
                word.IsHeading,
                word.EndsSentence,
                word.EndsParagraph));
        }

        Canvas.ForceUpdateCanvases();
        for (int i = 0; i < flowRoot.childCount; i++)
        {
            if (flowRoot.GetChild(i) is RectTransform child)
                LayoutRebuilder.ForceRebuildLayoutImmediate(child);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(flowRoot);
        window = programWindow.RectTransform;
        viewport = documentViewport;
        content = flowRoot;
        return true;
    }

    private void SetDocumentScrollInputEnabled(bool enabled)
    {
        if (documentScroll is ProgramReportScrollRect reportScroll)
            reportScroll.SetInputLocked(!enabled);
        else if (documentScroll != null)
            documentScroll.enabled = enabled;
    }

    internal void FinishSubmissionPlayback()
    {
        if (!submissionPlaybackActive)
            return;

        submissionPlaybackActive = false;
        reportUpdatePendingAfterSubmissionPlayback = false;
        SetDocumentScrollInputEnabled(true);
        if (flowRoot != null)
            flowRoot.anchoredPosition = Vector2.zero;
        RenderCurrentReport();
    }

    internal void KeepCompletedSubmissionPlayback(bool applyDeferredReportUpdate = true)
    {
        if (!submissionPlaybackActive)
            return;

        submissionPlaybackActive = false;

        SetDocumentScrollInputEnabled(true);

        bool shouldApplyDeferredUpdate =
            applyDeferredReportUpdate && reportUpdatePendingAfterSubmissionPlayback;
        reportUpdatePendingAfterSubmissionPlayback = false;

        // Keep the completed, underlined playback document unless report progress
        // changed while the submission animation was still active. In that case,
        // the flag event could not render safely, so apply the update now.
        if (shouldApplyDeferredUpdate)
            RenderCurrentReportWithUpdateTransition();
    }

    private void RenderCurrentReport()
    {
        if (!uiBuilt || isRendering || submissionPlaybackActive)
            return;

        isRendering = true;
        ClearVisibleInputs();
        ClearChildren(flowRoot);

        // New reports and locale changes start at the top of the document.
        if (documentScroll != null)
            documentScroll.StopMovement();
        flowRoot.anchoredPosition = Vector2.zero;

        if (reportData == null)
        {
            reportTitleText.text = "Report";
            UpdateNavigationButtons();
            isRendering = false;
            return;
        }

        reportTitleText.text =
            string.IsNullOrWhiteSpace(reportData.Title) ? "Report" : reportData.Title;

        ProgramReportMarkupDocument document = ProgramReportMarkupParser.Parse(reportData.Body);
        bool inlineBoldOpen = false;
        for (int wordIndex = 0; wordIndex < document.Words.Count; wordIndex++)
        {
            ProgramReportMarkupWord word = document.Words[wordIndex];
            RectTransform wordRoot = CreateWordRoot(
                word.GapCount,
                document.BreaksBeforeWord[wordIndex]);

            for (int partIndex = 0; partIndex < word.Parts.Count; partIndex++)
            {
                ProgramReportMarkupPart part = word.Parts[partIndex];
                if (part.Kind == ProgramReportMarkupPartKind.Text)
                {
                    string inlineText = BalanceBoldTagForInlineText(part.Value, ref inlineBoldOpen);
                    CreateInlineText(wordRoot, inlineText, textColor);
                    continue;
                }

                if (!reportData.TryGetBlank(part.Value, out ProgramReportBlankData blank))
                {
                    CreateInlineText(wordRoot, $"[[{part.Value}]]", Color.red);
                    Debug.LogWarning(
                        $"[ProgramReport] Report '{reportData.ReportId}' references " +
                        $"undefined blank '{part.Value}'.",
                        this);
                    continue;
                }

                ProgramReportBlankInput input = CreateBlankInput(wordRoot, blank);
                input.ValueChanged += HandleBlankValueChanged;
                input.PreferredWidthChanged += HandleBlankPreferredWidthChanged;
                visibleInputs.Add(input);
                input.SetValueWithoutNotify(
                    IsViewingHistoricalReport()
                        ? GetPrimaryAnswer(blank)
                        : GetValue(reportData.ReportId, blank.BlankId));
            }
        }

        Canvas.ForceUpdateCanvases();

        for (int i = 0; i < flowRoot.childCount; i++)
        {
            if (flowRoot.GetChild(i) is RectTransform child)
                LayoutRebuilder.ForceRebuildLayoutImmediate(child);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(flowRoot);
        FitWindowToReport(false);
        ScheduleDeferredWindowFit();

        ReleaseSubmissionLockAfterReportUpdate();
        SetSubmissionInteraction(true);

        isRendering = false;
    }

    private void ScheduleDeferredWindowFit()
    {
        if (!isActiveAndEnabled)
            return;

        if (deferredFitRoutine != null)
            StopCoroutine(deferredFitRoutine);

        deferredFitRoutine = StartCoroutine(FitWindowAfterLayoutSettles());
    }

    private IEnumerator FitWindowAfterLayoutSettles()
    {
        yield return null;
        deferredFitRoutine = null;
        FitWindowToReport();
    }

    private void FitWindowToReport(bool rebuildLayout = true)
    {
        if (programWindow == null || documentViewport == null || flowRoot == null)
            return;

        if (rebuildLayout)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(flowRoot);
        }

        float contentHeight = Mathf.Max(
            flowRoot.rect.height,
            LayoutUtility.GetPreferredHeight(flowRoot));
        float viewportHeight = documentViewport.rect.height;
        Vector2 windowSize = programWindow.RectTransform.rect.size;
        if (contentHeight <= 0f || viewportHeight <= 0f || windowSize.y <= 0f)
            return;

        float nonDocumentHeight = Mathf.Max(0f, windowSize.y - viewportHeight);
        Vector2 targetSize = new Vector2(
            windowSize.x,
            nonDocumentHeight + contentHeight);

        programWindow.SetContentDrivenFixedSize(targetSize);
        Canvas.ForceUpdateCanvases();
    }

    private RectTransform CreateWordRoot(int spacesBefore, int breaksBefore)
    {
        RectTransform root = CreateRect("Word", flowRoot);
        ProgramReportFlowItem item = root.gameObject.AddComponent<ProgramReportFlowItem>();
        item.Configure(spacesBefore, breaksBefore);

        HorizontalLayoutGroup layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset();
        layout.spacing = 0f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = root.gameObject.AddComponent<ContentSizeFitter>();
        // The outer flow layout owns the word width. Letting the fitter restore
        // the unconstrained preferred width prevents CJK text from wrapping.
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return root;
    }

    private TMP_Text CreateInlineText(RectTransform parent, string value, Color color)
    {
        TMP_Text text = CreateText("Text", parent, value, bodyFontSize, FontStyles.Normal);
        text.richText = true;
        text.color = color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static string BalanceBoldTagForInlineText(string value, ref bool boldOpen)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        bool boldWasOpen = boldOpen;
        int searchIndex = 0;
        while (searchIndex < value.Length)
        {
            int openIndex = value.IndexOf("<b>", searchIndex, StringComparison.OrdinalIgnoreCase);
            int closeIndex = value.IndexOf("</b>", searchIndex, StringComparison.OrdinalIgnoreCase);

            if (openIndex < 0 && closeIndex < 0)
                break;

            if (openIndex >= 0 && (closeIndex < 0 || openIndex < closeIndex))
            {
                boldOpen = true;
                searchIndex = openIndex + 3;
                continue;
            }

            boldOpen = false;
            searchIndex = closeIndex + 4;
        }

        if (!boldWasOpen && !boldOpen)
            return value;

        return (boldWasOpen ? "<b>" : string.Empty)
            + value
            + (boldOpen ? "</b>" : string.Empty);
    }

    private ProgramReportBlankInput CreateBlankInput(
        RectTransform parent,
        ProgramReportBlankData blank)
    {
        RectTransform root = CreateRect($"Blank_{blank.BlankId}", parent);
        // TMP_InputField creates its caret / selection renderer in OnEnable.
        // Build it while inactive so its text references exist before OnEnable runs.
        root.gameObject.SetActive(false);

        LayoutElement element = root.gameObject.AddComponent<LayoutElement>();
        element.minWidth = blankMinimumWidth;
        element.preferredWidth = blankMinimumWidth;
        element.minHeight = lineHeight;
        element.preferredHeight = lineHeight;

        Image hitTarget = root.gameObject.AddComponent<Image>();
        hitTarget.color = new Color(1f, 1f, 1f, 0.001f);
        hitTarget.raycastTarget = true;

        TMP_InputField field = root.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = hitTarget;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.contentType = TMP_InputField.ContentType.Standard;
        field.inputType = TMP_InputField.InputType.Standard;
        field.characterValidation = TMP_InputField.CharacterValidation.None;
        field.characterLimit = GetBlankCharacterLimit();
        field.onFocusSelectAll = false;
        field.restoreOriginalTextOnEscape = false;
        field.transition = Selectable.Transition.None;
        field.caretWidth = 2;
        field.customCaretColor = true;
        field.caretColor = textColor;
        field.selectionColor = new Color32(70, 110, 190, 190);
        field.navigation = new Navigation { mode = Navigation.Mode.None };

        RectTransform viewport = CreateRect("TextViewport", root);
        Stretch(viewport, blankHorizontalPadding, blankHorizontalPadding, 1f, 3f);
        viewport.gameObject.AddComponent<RectMask2D>();

        TMP_Text inputText = CreateText(
            "InputText",
            viewport,
            string.Empty,
            bodyFontSize,
            FontStyles.Normal);
        Stretch(inputText.rectTransform, 0f, 0f, 0f, 0f);
        inputText.color = textColor;
        inputText.alignment = TextAlignmentOptions.MidlineLeft;
        inputText.textWrappingMode = TextWrappingModes.NoWrap;
        inputText.overflowMode = TextOverflowModes.Overflow;
        inputText.raycastTarget = false;

        TMP_Text placeholder = CreateText(
            "Placeholder",
            viewport,
            string.Empty,
            bodyFontSize,
            FontStyles.Normal);
        Stretch(placeholder.rectTransform, 0f, 0f, 0f, 0f);
        placeholder.raycastTarget = false;

        RectTransform underline = CreateRect("Underline", root);
        underline.anchorMin = new Vector2(0f, 0f);
        underline.anchorMax = new Vector2(1f, 0f);
        underline.pivot = new Vector2(0.5f, 0f);
        underline.anchoredPosition = Vector2.zero;
        underline.sizeDelta = new Vector2(0f, 2f);
        Image underlineImage = underline.gameObject.AddComponent<Image>();
        underlineImage.color = blankColor;
        underlineImage.raycastTarget = false;

        field.textViewport = viewport;
        field.textComponent = inputText;
        field.placeholder = placeholder;
        field.pointSize = bodyFontSize;

        ProgramReportBlankInput input = root.gameObject.AddComponent<ProgramReportBlankInput>();
        input.Initialize(
            blank.BlankId,
            field,
            element,
            flowRoot,
            blankMinimumWidth,
            blankMaximumWidth,
            blankCaretSafetyPadding,
            hitTarget,
            underlineImage,
            incorrectBackgroundColor,
            incorrectUnderlineColor,
            incorrectUnderlineThickness,
            GetBlankCharacterLimit() == RussianBlankCharacterLimit);

        root.gameObject.SetActive(true);
        return input;
    }

    private void HandleBlankValueChanged(ProgramReportBlankInput input, string value)
    {
        if (reportData == null || input == null)
            return;

        string limitedValue = LimitBlankValue(value);
        if (!string.Equals(value, limitedValue, StringComparison.Ordinal))
            input.SetValueWithoutNotify(limitedValue);

        values[BuildValueKey(reportData.ReportId, input.BlankId)] = limitedValue;
        ClearIncorrectFeedbackForEditedInput(input);
    }

    private void HandleBlankPreferredWidthChanged(ProgramReportBlankInput input)
    {
        if (flowRoot == null || input == null)
            return;

        ScheduleDeferredWindowFit();
    }

    private void ClearIncorrectFeedbackForEditedInput(ProgramReportBlankInput editedInput)
    {
        if (editedInput == null || reportData == null)
            return;

        if (!reportData.TryGetBlank(
                editedInput.BlankId,
                out ProgramReportBlankData editedBlank))
        {
            editedInput.SetIncorrect(false);
            return;
        }

        string groupId = editedBlank.InterchangeableAnswerGroupId;
        if (string.IsNullOrEmpty(groupId))
        {
            SetBlankIncorrectState(editedBlank.BlankId, false);
            return;
        }

        for (int i = 0; i < visibleInputs.Count; i++)
        {
            ProgramReportBlankInput visibleInput = visibleInputs[i];
            if (visibleInput == null
                || !reportData.TryGetBlank(
                    visibleInput.BlankId,
                    out ProgramReportBlankData visibleBlank)
                || !string.Equals(
                    visibleBlank.InterchangeableAnswerGroupId,
                    groupId,
                    StringComparison.Ordinal))
            {
                continue;
            }

            visibleInput.SetIncorrect(false);
        }
    }

    private void SetBlankIncorrectState(string blankId, bool incorrect)
    {
        for (int i = 0; i < visibleInputs.Count; i++)
        {
            ProgramReportBlankInput input = visibleInputs[i];
            if (input != null
                && string.Equals(input.BlankId, blankId, StringComparison.Ordinal))
            {
                input.SetIncorrect(incorrect);
            }
        }
    }

    private void ClearVisibleInputs()
    {
        for (int i = 0; i < visibleInputs.Count; i++)
        {
            if (visibleInputs[i] != null)
            {
                visibleInputs[i].ValueChanged -= HandleBlankValueChanged;
                visibleInputs[i].PreferredWidthChanged -= HandleBlankPreferredWidthChanged;
            }
        }

        visibleInputs.Clear();
    }

    private void MoveBlankInputFocus(bool backwards)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || visibleInputs.Count == 0)
            return;

        int currentIndex = -1;
        for (int i = 0; i < visibleInputs.Count; i++)
        {
            TMP_InputField field = visibleInputs[i] != null
                ? visibleInputs[i].InputField
                : null;
            if (field != null
                && (field.isFocused
                    || eventSystem.currentSelectedGameObject == field.gameObject))
            {
                currentIndex = i;
                break;
            }
        }

        if (currentIndex < 0)
            return;

        int nextIndex = FindNextAvailableBlankInputIndex(currentIndex, backwards);
        if (nextIndex < 0)
            return;

        TMP_InputField target = visibleInputs[nextIndex].InputField;
        target.Select();
        target.ActivateInputField();
    }

    private int FindNextAvailableBlankInputIndex(int currentIndex, bool backwards)
    {
        if (visibleInputs.Count == 0 || currentIndex < 0)
            return -1;

        int direction = backwards ? -1 : 1;
        for (int offset = 1; offset <= visibleInputs.Count; offset++)
        {
            int nextIndex = (currentIndex + direction * offset) % visibleInputs.Count;
            if (nextIndex < 0)
                nextIndex += visibleInputs.Count;

            TMP_InputField target = visibleInputs[nextIndex] != null
                ? visibleInputs[nextIndex].InputField
                : null;
            if (target != null
                && target.gameObject.activeInHierarchy
                && target.interactable
                && !target.readOnly)
            {
                return nextIndex;
            }
        }

        return -1;
    }

    private void SubscribeProgress()
    {
        StoryFlagStore flagStore = StoryFlagStore.Instance != null
            ? StoryFlagStore.Instance
            : FindFirstObjectByType<StoryFlagStore>(FindObjectsInactive.Include);

        if (subscribedFlagStore == flagStore)
            return;

        UnsubscribeProgress();
        subscribedFlagStore = flagStore;
        if (subscribedFlagStore != null)
            subscribedFlagStore.FlagChanged += HandleProgressFlagChanged;
    }

    private void UnsubscribeProgress()
    {
        if (subscribedFlagStore != null)
            subscribedFlagStore.FlagChanged -= HandleProgressFlagChanged;

        subscribedFlagStore = null;
    }

    private void HandleProgressFlagChanged(StoryFlagSO _, bool __)
    {
        ProgramReportData previousReport = reportData;
        ProgramReportData previousProgressReport = currentProgressReport;
        bool wasViewingCurrentReport = !IsViewingHistoricalReport();
        ResolveProgressReport();
        if (!wasViewingCurrentReport && IsAccessibleReport(previousReport, currentProgressReport))
            reportData = previousReport;
        else
            reportData = currentProgressReport;

        RefreshReportLogAttempt();

        if (submissionPlaybackActive)
        {
            reportUpdatePendingAfterSubmissionPlayback |=
                reportData != previousReport
                || currentProgressReport != previousProgressReport;
            return;
        }

        if (reportData != previousReport
            || currentProgressReport != previousProgressReport)
            RenderCurrentReportWithUpdateTransition();
    }

    private void RenderCurrentReportWithUpdateTransition()
    {
        if (submissionPlaybackActive)
            return;

        BindPrefabUi();
        OSProgramManager programManager = programWindow != null
            ? programWindow.GetComponentInParent<OSProgramManager>(true)
            : null;
        if (programManager == null)
        {
            programManager = FindFirstObjectByType<OSProgramManager>(
                FindObjectsInactive.Include);
        }

        ProgramReportController controller = this;
        if (programManager != null
            && programManager.TryStartProgramContentUpdateTransition(
                programWindow,
                () =>
                {
                    if (controller != null)
                        controller.RenderCurrentReport();
                }))
        {
            return;
        }

        RenderCurrentReport();
    }

    private void ResolveCurrentReport()
    {
        ResolveProgressReport();
        reportData = currentProgressReport;
        RefreshReportLogAttempt();
    }

    private void ResolveProgressReport()
    {
        if (debugReportOverride != null && IsReportInDatabase(debugReportOverride))
        {
            currentProgressReport = debugReportOverride;
            return;
        }

        debugReportOverride = null;
        currentProgressReport = reportDatabase != null
            ? reportDatabase.ResolveCurrentReport(subscribedFlagStore)
            : null;
    }

    private bool IsAccessibleReport(
        ProgramReportData candidate,
        ProgramReportData progressReport)
    {
        if (candidate == null || progressReport == null || reportDatabase == null)
            return false;

        IReadOnlyList<ProgramReportDatabaseEntry> reports = reportDatabase.Reports;
        int candidateIndex = FindReportIndex(reports, candidate);
        int progressIndex = FindReportIndex(reports, progressReport);
        return candidateIndex >= 0
            && progressIndex >= 0
            && candidateIndex <= progressIndex;
    }

    private void RefreshReportLogAttempt()
    {
        string reportId = reportData != null ? reportData.ReportId : string.Empty;
        if (!string.IsNullOrEmpty(reportLogAttemptId)
            && string.Equals(reportLogAttemptReportId, reportId, StringComparison.Ordinal))
        {
            return;
        }

        reportLogAttemptId = string.IsNullOrEmpty(reportId)
            ? string.Empty
            : Guid.NewGuid().ToString("N");
        reportLogAttemptReportId = reportId;
        reportLogStartedAtPlaytime = GamePlaytimeRuntime.ElapsedSeconds;
        reportLogSubmitIndex = 0;
    }

    private ReportLogSubmissionContext? CreateReportLogSubmissionContext()
    {
        if (reportData == null
            || (debugAutofillUsed && !UgsLogSystemManager.SendAnalyticsAfterDebugAutofill))
        {
            return null;
        }

        RefreshReportLogAttempt();
        reportLogSubmitIndex++;
        int elapsedSeconds = Mathf.Max(
            0,
            Mathf.RoundToInt(
                GamePlaytimeRuntime.ElapsedSeconds - reportLogStartedAtPlaytime));
        return new ReportLogSubmissionContext(
            reportLogAttemptId,
            reportLogSubmitIndex,
            elapsedSeconds);
    }

    private bool IsReportInDatabase(ProgramReportData report)
    {
        if (reportDatabase == null || report == null)
            return false;

        IReadOnlyList<ProgramReportDatabaseEntry> reports = reportDatabase.Reports;
        for (int i = 0; i < reports.Count; i++)
        {
            if (reports[i]?.Report == report)
                return true;
        }

        return false;
    }

    private string GetValue(string reportId, string blankId)
    {
        return values.TryGetValue(BuildValueKey(reportId, blankId), out string value)
            ? value
            : string.Empty;
    }

    private static string GetPrimaryAnswer(ProgramReportBlankData blank)
    {
        if (blank == null || blank.Answers == null)
            return string.Empty;

        IReadOnlyList<string> answers = blank.Answers;
        for (int i = 0; i < answers.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(answers[i]))
                return LimitBlankValue(answers[i]);
        }

        return string.Empty;
    }

    private static string BuildValueKey(string reportId, string blankId)
    {
        return $"{reportId ?? string.Empty}\u001F{blankId ?? string.Empty}";
    }

    private static int GetBlankCharacterLimit()
    {
        string localeCode = ProgramReportLocaleUtility.GetSelectedLocale()?.Identifier.Code
            ?? string.Empty;
        return string.Equals(localeCode, "ru", StringComparison.OrdinalIgnoreCase)
            || localeCode.StartsWith("ru-", StringComparison.OrdinalIgnoreCase)
                ? RussianBlankCharacterLimit
                : BlankCharacterLimit;
    }

    private static string LimitBlankValue(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        int characterLimit = GetBlankCharacterLimit();
        return value.Length <= characterLimit
            ? value
            : value.Substring(0, characterLimit);
    }

    private TMP_Text CreateText(
        string objectName,
        RectTransform parent,
        string value,
        float size,
        FontStyles style)
    {
        RectTransform rect = CreateRect(objectName, parent);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = bodyFont != null ? bodyFont : TMP_Settings.defaultFontAsset;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = textColor;
        text.text = value ?? string.Empty;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform CreateRect(string objectName, RectTransform parent)
    {
        GameObject child = new GameObject(objectName, typeof(RectTransform));
        child.layer = parent != null ? parent.gameObject.layer : 5;
        RectTransform rect = child.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(
        RectTransform rect,
        float left,
        float right,
        float top,
        float bottom)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static Transform FindDescendant(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (string.Equals(root.name, objectName, StringComparison.Ordinal))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindDescendant(root.GetChild(i), objectName);
            if (result != null)
                return result;
        }

        return null;
    }

    private static void ClearChildren(RectTransform parent)
    {
        if (parent == null)
            return;

        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            GameObject child = parent.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }

    [Serializable]
    private sealed class ProgramReportSnapshot
    {
        public string reportId = string.Empty;
        public string submissionLockedReportId = string.Empty;
        public List<ProgramReportBlankSnapshot> blanks = new List<ProgramReportBlankSnapshot>();
    }

    private readonly struct ReportLogSubmissionContext
    {
        public ReportLogSubmissionContext(
            string attemptId,
            int submitIndex,
            int elapsedSeconds)
        {
            AttemptId = attemptId ?? string.Empty;
            SubmitIndex = submitIndex;
            ElapsedSeconds = elapsedSeconds;
        }

        public string AttemptId { get; }
        public int SubmitIndex { get; }
        public int ElapsedSeconds { get; }
    }

    [Serializable]
    private sealed class ProgramReportBlankSnapshot
    {
        public string blankId = string.Empty;
        public string value = string.Empty;
    }
}

public readonly struct ProgramReportBlankEvaluation
{
    public ProgramReportBlankEvaluation(
        string reportId,
        string blankId,
        string input,
        bool isCorrect)
    {
        ReportId = reportId ?? string.Empty;
        BlankId = blankId ?? string.Empty;
        Input = input ?? string.Empty;
        IsCorrect = isCorrect;
    }

    public string ReportId { get; }
    public string BlankId { get; }
    public string Input { get; }
    public bool IsCorrect { get; }
}

public readonly struct ProgramReportEvaluationSummary
{
    public ProgramReportEvaluationSummary(string reportId, int correctCount, int totalCount)
    {
        ReportId = reportId ?? string.Empty;
        CorrectCount = Mathf.Max(0, correctCount);
        TotalCount = Mathf.Max(0, totalCount);
    }

    public string ReportId { get; }
    public int CorrectCount { get; }
    public int TotalCount { get; }
    public bool IsFullyCorrect => TotalCount > 0 && CorrectCount == TotalCount;
}
