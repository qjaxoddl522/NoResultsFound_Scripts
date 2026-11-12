using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum OrgChartSubmissionOutcome
{
    NoneCorrect = 0,
    PartialCorrect = 1,
    AllCorrect = 2
}

public struct OrgChartAcceptedField
{
    public OrgChartAcceptedField(OrgChartCard card, OrgChartFieldId fieldId)
    {
        Card = card;
        FieldId = fieldId;
    }

    public OrgChartCard Card { get; }
    public OrgChartFieldId FieldId { get; }
}

public sealed class OrgChartSubmissionResult
{
    public OrgChartSubmissionResult(
        OrgChartSubmissionOutcome outcome,
        int evaluatedCount,
        int correctCount,
        int incorrectCount,
        int remainingCount,
        bool completed,
        IReadOnlyList<OrgChartAcceptedField> acceptedFields,
        IReadOnlyList<OrgChartCard> acceptedCards)
    {
        Outcome = outcome;
        EvaluatedCount = evaluatedCount;
        CorrectCount = correctCount;
        IncorrectCount = incorrectCount;
        RemainingCount = remainingCount;
        Completed = completed;
        AcceptedFields = acceptedFields != null
            ? new List<OrgChartAcceptedField>(acceptedFields)
            : new List<OrgChartAcceptedField>();
        AcceptedCards = acceptedCards != null
            ? new List<OrgChartCard>(acceptedCards)
            : new List<OrgChartCard>();
    }

    public OrgChartSubmissionOutcome Outcome { get; }
    public int EvaluatedCount { get; }
    public int CorrectCount { get; }
    public int IncorrectCount { get; }
    public int RemainingCount { get; }
    public bool Completed { get; }
    public IReadOnlyList<OrgChartAcceptedField> AcceptedFields { get; }
    public IReadOnlyList<OrgChartCard> AcceptedCards { get; }
    public bool HasAnyCorrect => CorrectCount > 0;
    public bool IsAllCorrect => Outcome == OrgChartSubmissionOutcome.AllCorrect;
    public bool IsPartialCorrect => Outcome == OrgChartSubmissionOutcome.PartialCorrect;
    public bool IsNoneCorrect => Outcome == OrgChartSubmissionOutcome.NoneCorrect;
}

public enum OrgChartBoardValidationSeverity
{
    Info,
    Warning,
    Error
}

public sealed class OrgChartBoardValidationIssue
{
    public OrgChartBoardValidationIssue(
        OrgChartBoardValidationSeverity severity,
        string message,
        OrgChartCard card = null)
    {
        Severity = severity;
        Message = message;
        Card = card;
    }

    public OrgChartBoardValidationSeverity Severity { get; }
    public string Message { get; }
    public OrgChartCard Card { get; }
}

[DisallowMultipleComponent]
public class OrgChartBoard : MonoBehaviour
{
    private readonly struct SubmissionPlaybackTextState
    {
        public SubmissionPlaybackTextState(
            TMP_Text text,
            int maxVisibleCharacters)
        {
            Text = text;
            MaxVisibleCharacters = maxVisibleCharacters;
        }

        public TMP_Text Text { get; }
        public int MaxVisibleCharacters { get; }
    }

    private struct OrgChartLogFieldSnapshot
    {
        public OrgChartLogFieldSnapshot(string itemId, OrgChartFieldId fieldId, bool isCorrect)
        {
            ItemId = itemId ?? string.Empty;
            FieldId = fieldId;
            IsCorrect = isCorrect;
        }

        public string ItemId { get; }
        public OrgChartFieldId FieldId { get; }
        public bool IsCorrect { get; }
    }

    private static readonly OrgChartFieldId[] EvaluatedFields =
    {
        OrgChartFieldId.Nickname,
        OrgChartFieldId.Role
    };

    [SerializeField] private string saveId = "program_diagram_org_chart";
    [SerializeField] private RectTransform cardRoot;
    [SerializeField] private List<OrgChartCard> cards = new List<OrgChartCard>();
    [SerializeField] private Button submitButton;

    [Header("History Navigation")]
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Color disabledNavigationButtonColor =
        new Color32(229, 229, 229, 255);

    [Header("Submission")]
    [SerializeField] private ProgramSubmissionModal submissionModalPrefab;
    [SerializeField] private ProgramReportSubmissionSequence submissionSequencePrefab;

    private readonly List<OrgChartAcceptedField> pendingAcceptedFields = new List<OrgChartAcceptedField>();
    private readonly List<SubmissionPlaybackTextState> submissionPlaybackTextStates =
        new List<SubmissionPlaybackTextState>();
    private OSProgramWindow programWindow;
    private ProgramSubmissionModal submissionModal;
    private ProgramReportSubmissionSequence activeSubmissionSequence;
    private OrgChartSubmissionResult pendingSuccessfulSubmission;
    private TMP_FontAsset submissionFont;
    private Vector2 submissionPlaybackContentPosition;
    private bool submissionPlaybackActive;
    private bool submissionSucceeded;
    private bool initialized;
    private bool readOnlyCompletedView;
    private Action readOnlyReturnRequested;
    private Graphic previousButtonGraphic;
    private Graphic nextButtonGraphic;
    private Color previousButtonEnabledColor;
    private Color nextButtonEnabledColor;
    private bool previousButtonColorCached;
    private bool nextButtonColorCached;
    private bool debugAutofillUsed;
    private string orgChartLogAttemptId;
    private float orgChartLogStartedAtPlaytime;
    private int orgChartLogSubmitCount;
    private bool orgChartCompletionLogSent;

    public IReadOnlyList<OrgChartCard> Cards => cards;
    public RectTransform CardRoot => cardRoot;
    public string SaveId => string.IsNullOrWhiteSpace(saveId) ? name : saveId.Trim();
    public bool IsReadOnlyCompletedView => readOnlyCompletedView;

    private void Awake()
    {
        ResolveReferences();
        BindSubmitButton();
        BindNavigationButtons();
    }

    private void OnEnable()
    {
        BindSubmitButton();
        BindNavigationButtons();
    }

    private void OnDestroy()
    {
        if (submitButton != null)
            submitButton.onClick.RemoveListener(SubmitCurrentDiagram);

        UnbindNavigationButtons();

        if (activeSubmissionSequence != null)
            activeSubmissionSequence.CancelImmediately();
    }

    private void Start()
    {
        if (!initialized)
            Initialize();
    }

    private void Update()
    {
        if (!initialized || !Input.GetKeyDown(KeyCode.Tab))
            return;

        TMPInputFieldImeSupport.CommitActiveComposition();

        MoveInputFocus(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
    }

    public void Initialize()
    {
        ResolveReferences();
        CollectCardsFromHierarchy();

        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i] != null)
                cards[i].Initialize();
        }

        pendingAcceptedFields.Clear();
        initialized = true;
        if (!readOnlyCompletedView)
            StartOrgChartLogAttempt();
    }

    public void ConfigureCompletedReadOnlyView(Action returnRequested = null)
    {
        readOnlyCompletedView = true;
        readOnlyReturnRequested = returnRequested;
        EnsureInitialized();
        CollectCardsFromHierarchy();

        for (int i = 0; i < cards.Count; i++)
        {
            OrgChartCard card = cards[i];
            if (card == null)
                continue;

            card.LockFieldAsAnswer(OrgChartFieldId.Nickname);
            card.LockFieldAsAnswer(OrgChartFieldId.Role);
        }

        pendingAcceptedFields.Clear();
        SetSubmissionInteraction(false);
        UpdateNavigationButtons();
    }

    public OrgChartBoardSnapshot ExportSnapshot()
    {
        EnsureInitialized();
        CollectCardsFromHierarchy();

        OrgChartBoardSnapshot snapshot = new OrgChartBoardSnapshot
        {
            boardSaveId = SaveId
        };

        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i] != null)
                snapshot.cards.Add(cards[i].ExportSnapshot());
        }

        return snapshot;
    }

    public void ImportSnapshot(OrgChartBoardSnapshot snapshot)
    {
        if (snapshot == null)
            return;

        EnsureInitialized();
        CollectCardsFromHierarchy();
        pendingAcceptedFields.Clear();

        Dictionary<string, OrgChartCard> cardsById = new Dictionary<string, OrgChartCard>(StringComparer.Ordinal);
        for (int i = 0; i < cards.Count; i++)
        {
            OrgChartCard card = cards[i];
            if (card == null)
                continue;

            string id = Normalize(card.GetSaveId());
            if (!string.IsNullOrEmpty(id) && !cardsById.ContainsKey(id))
                cardsById.Add(id, card);
        }

        if (snapshot.cards == null)
            return;

        for (int i = 0; i < snapshot.cards.Count; i++)
        {
            OrgChartCardSnapshot cardSnapshot = snapshot.cards[i];
            string id = cardSnapshot != null ? Normalize(cardSnapshot.definitionId) : string.Empty;
            if (!string.IsNullOrEmpty(id) && cardsById.TryGetValue(id, out OrgChartCard card))
                card.ImportSnapshot(cardSnapshot);
        }
    }

    public int FillCorrectAnswersForDebug()
    {
        EnsureInitialized();
        CollectCardsFromHierarchy();

        int filledFieldCount = 0;
        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i] != null)
                filledFieldCount += cards[i].FillCorrectAnswersForDebug();
        }

        if (filledFieldCount > 0)
            debugAutofillUsed = true;

        return filledFieldCount;
    }

    public bool HasUnavailableCorrectAnswersForDebug()
    {
        EnsureInitialized();
        CollectCardsFromHierarchy();

        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i] != null && cards[i].HasUnavailableCorrectAnswerForDebug())
                return true;
        }

        return false;
    }

    public int CompleteCorrectAnswersForDebug()
    {
        EnsureInitialized();
        CollectCardsFromHierarchy();

        int completedFieldCount = 0;
        for (int i = 0; i < cards.Count; i++)
        {
            OrgChartCard card = cards[i];
            if (card == null)
                continue;

            int completedOnCard = card.CompleteCorrectAnswersForDebug();
            completedFieldCount += completedOnCard;
            if (card.AreAllFieldsLocked)
                CompleteOrgChartPersonProgress(card);
        }

        if (completedFieldCount > 0)
            debugAutofillUsed = true;

        pendingAcceptedFields.Clear();
        return completedFieldCount;
    }

    public void SubmitCurrentDiagram()
    {
        ResolveReferences();
        if (readOnlyCompletedView
            || programWindow == null
            || activeSubmissionSequence != null)
        {
            return;
        }

        submissionSucceeded = false;

        bool evaluated = TryEvaluateCurrentSubmissionDetailed(out OrgChartSubmissionResult result);
        if (!evaluated)
            return;

        if (!result.IsAllCorrect)
        {
            CompleteTruthProgressForSubmissionResult(result);
            ApplyPendingAcceptedFields();
            SaveEditedDiagram();
            return;
        }

        pendingSuccessfulSubmission = result;
        if (TryBeginSubmissionSequence())
            return;

        BeginLegacySubmission();
    }

    private bool TryBeginSubmissionSequence()
    {
        if (submissionSequencePrefab == null
            || submissionModalPrefab == null
            || activeSubmissionSequence != null)
        {
            return false;
        }

        RectTransform overlayHost = ResolveSubmissionOverlayHost();
        if (overlayHost == null)
            return false;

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
            submissionFont,
            submissionModalPrefab,
            GetSubmissionModalTitle(),
            GetSubmissionStageMessages(),
            CompleteDiagramSubmission,
            HandleSubmissionResultConfirmed,
            HandleSubmissionSequenceFinished,
            HandleSubmissionSequenceFailed);
        if (started)
            return true;

        activeSubmissionSequence = null;
        Destroy(sequence.gameObject);
        BeginLegacySubmission();
        return true;
    }

    private void BeginLegacySubmission()
    {
        submissionModal ??= programWindow.GetComponentInChildren<ProgramSubmissionModal>(true);
        submissionModal ??= ProgramSubmissionModal.Create(
            submissionModalPrefab,
            programWindow.RectTransform);
        if (submissionModal == null)
        {
            pendingSuccessfulSubmission = null;
            pendingAcceptedFields.Clear();
            SetSubmissionInteraction(true);
            return;
        }

        submissionModal.Configure(submissionFont);
        bool started = submissionModal.Begin(
            GetSubmissionModalTitle(),
            GetSubmissionStageMessages(),
            CompleteDiagramSubmission,
            SetSubmissionInteraction,
            HandleSubmissionResultConfirmed);
        if (started)
            return;

        pendingSuccessfulSubmission = null;
        pendingAcceptedFields.Clear();
        SetSubmissionInteraction(true);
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
            "document.diagram.transmission.title",
            "NIRIS 조직도 전송");
    }

    private static IReadOnlyList<string> GetSubmissionStageMessages()
    {
        return new[]
        {
            DocumentUILocalization.Get(
                "document.transmission.check_inputs",
                "NIRIS 입력 항목을 확인하는 중..."),
            DocumentUILocalization.Get(
                "document.diagram.transmission.check_format",
                "조직도 형식을 검증하는 중..."),
            DocumentUILocalization.Get(
                "document.diagram.transmission.organize_people",
                "인물 데이터를 기록 체계에 맞게 정리하는 중..."),
            DocumentUILocalization.Get(
                "document.transmission.connecting",
                "NIRIS 중앙 기록 서버에 연결하는 중..."),
            DocumentUILocalization.Get(
                "document.diagram.transmission.sending",
                "조직도 패킷을 전송하는 중..."),
            DocumentUILocalization.Get(
                "document.transmission.waiting_response",
                "NIRIS 서버 응답을 기다리는 중...")
        };
    }

    private void HandleSubmissionSequenceFinished()
    {
        activeSubmissionSequence = null;
        SetSubmissionInteraction(true);
    }

    private void HandleSubmissionSequenceFailed()
    {
        activeSubmissionSequence = null;
        BeginLegacySubmission();
    }

    private string CompleteDiagramSubmission()
    {
        if (pendingSuccessfulSubmission != null)
        {
            CompleteTruthProgressForSubmissionResult(pendingSuccessfulSubmission);
            ApplyPendingAcceptedFields();
            pendingSuccessfulSubmission = null;
            AchievementProgressService.ReportOrgChartCompleted(debugAutofillUsed);
        }

        submissionSucceeded = true;
        return DocumentUILocalization.Get(
            "document.diagram.transmission.success",
            "조직도가 NIRIS 중앙 기록 서버에 등록되었습니다.");
    }

    private void HandleSubmissionResultConfirmed()
    {
        if (!submissionSucceeded)
            return;

        submissionSucceeded = false;
        StoryEventBus.Raise(
            ProgramSubmissionStoryEvents.SucceededEventId,
            ProgramSubmissionStoryEvents.DiagramSubjectKey,
            this);
        SaveEditedDiagram();
    }

    private void SaveEditedDiagram()
    {
        if (!GameSaveService.SaveAutosave())
        {
            Debug.LogWarning(
                "[OrgChartBoard] Diagram changes were applied, but autosave failed.",
                this);
        }
    }

    private void SetSubmissionInteraction(bool interactable)
    {
        if (readOnlyCompletedView)
            interactable = false;

        if (interactable && pendingSuccessfulSubmission != null && !submissionSucceeded)
        {
            pendingSuccessfulSubmission = null;
            pendingAcceptedFields.Clear();
        }

        if (submitButton != null)
            submitButton.interactable = interactable;

        CollectCardsFromHierarchy();
        for (int cardIndex = 0; cardIndex < cards.Count; cardIndex++)
        {
            OrgChartCard card = cards[cardIndex];
            if (card == null)
                continue;

            for (int fieldIndex = 0; fieldIndex < EvaluatedFields.Length; fieldIndex++)
            {
                OrgChartFieldId fieldId = EvaluatedFields[fieldIndex];
                TMP_InputField input = card.GetInputField(fieldId);
                if (input != null)
                    input.interactable = interactable && card.IsFieldUnlocked(fieldId);
            }
        }

        UpdateNavigationButtons();
    }

    internal bool PrepareSubmissionPlayback(
        List<ProgramReportSubmissionSequence.PlaybackWordView> revealWords,
        out RectTransform window,
        out RectTransform viewport,
        out RectTransform content)
    {
        window = null;
        viewport = null;
        content = null;

        EnsureInitialized();
        ResolveReferences();
        CollectCardsFromHierarchy();
        if (revealWords == null || programWindow == null || cardRoot == null)
            return false;

        if (submissionPlaybackActive)
            FinishSubmissionPlayback();

        submissionPlaybackActive = true;
        submissionPlaybackContentPosition = cardRoot.anchoredPosition;
        submissionPlaybackTextStates.Clear();
        revealWords.Clear();

        for (int cardIndex = 0; cardIndex < cards.Count; cardIndex++)
        {
            OrgChartCard card = cards[cardIndex];
            if (card == null)
                continue;

            card.ShowSubmissionPlaybackAsUnlocked();

            for (int fieldIndex = 0; fieldIndex < EvaluatedFields.Length; fieldIndex++)
            {
                TMP_InputField input = card.GetInputField(EvaluatedFields[fieldIndex]);
                if (input == null || input.textComponent == null)
                    continue;

                input.ForceLabelUpdate();
                TMP_Text text = input.textComponent;
                submissionPlaybackTextStates.Add(
                    new SubmissionPlaybackTextState(
                        text,
                        text.maxVisibleCharacters));
                text.maxVisibleCharacters = 0;
                text.ForceMeshUpdate();

                revealWords.Add(
                    new ProgramReportSubmissionSequence.PlaybackWordView(
                        text.rectTransform,
                        null,
                        new[] { text },
                        false,
                        false,
                        fieldIndex == EvaluatedFields.Length - 1));
            }
        }

        if (revealWords.Count == 0)
        {
            FinishSubmissionPlayback();
            return false;
        }

        ScrollRect scrollRect = cardRoot.GetComponentInParent<ScrollRect>(true);
        window = programWindow.RectTransform;
        viewport = scrollRect != null && scrollRect.viewport != null
            ? scrollRect.viewport
            : cardRoot.parent as RectTransform;
        content = cardRoot;
        return viewport != null;
    }

    internal void FinishSubmissionPlayback()
    {
        if (!submissionPlaybackActive)
            return;

        submissionPlaybackActive = false;
        for (int i = 0; i < submissionPlaybackTextStates.Count; i++)
        {
            SubmissionPlaybackTextState state = submissionPlaybackTextStates[i];
            if (state.Text == null)
                continue;

            state.Text.maxVisibleCharacters = state.MaxVisibleCharacters;
            state.Text.ForceMeshUpdate();
        }

        submissionPlaybackTextStates.Clear();
        CollectCardsFromHierarchy();
        for (int cardIndex = 0; cardIndex < cards.Count; cardIndex++)
        {
            OrgChartCard card = cards[cardIndex];
            if (card != null)
                card.RestoreSubmissionPlaybackVisuals();
        }

        if (cardRoot != null)
            cardRoot.anchoredPosition = submissionPlaybackContentPosition;
    }

    public bool TryEvaluateCurrentSubmissionDetailed(out OrgChartSubmissionResult result)
    {
        result = null;
        EnsureInitialized();

        if (pendingAcceptedFields.Count > 0)
            return false;

        CollectCardsFromHierarchy();
        List<OrgChartLogFieldSnapshot> logSnapshots = CaptureSubmissionLogSnapshots();
        List<OrgChartAcceptedField> acceptedFields = new List<OrgChartAcceptedField>();
        List<OrgChartCard> acceptedCards = new List<OrgChartCard>();
        int evaluatedCount = 0;
        int correctCount = 0;

        for (int cardIndex = 0; cardIndex < cards.Count; cardIndex++)
        {
            OrgChartCard card = cards[cardIndex];
            if (card == null)
                continue;

            bool cardHasAcceptedField = false;
            for (int fieldIndex = 0; fieldIndex < EvaluatedFields.Length; fieldIndex++)
            {
                OrgChartFieldId fieldId = EvaluatedFields[fieldIndex];
                if (!card.IsFieldUnlocked(fieldId))
                    continue;

                evaluatedCount++;
                if (!card.IsFieldCorrect(fieldId))
                    continue;

                correctCount++;
                cardHasAcceptedField = true;
                acceptedFields.Add(new OrgChartAcceptedField(card, fieldId));
            }

            if (cardHasAcceptedField)
                acceptedCards.Add(card);
        }

        if (evaluatedCount == 0)
            return false;

        int incorrectCount = evaluatedCount - correctCount;
        bool completed = WillBoardBeCompleteAfterAccepting(acceptedFields);
        OrgChartSubmissionOutcome outcome = correctCount == 0
            ? OrgChartSubmissionOutcome.NoneCorrect
            : incorrectCount == 0 && completed
                ? OrgChartSubmissionOutcome.AllCorrect
                : OrgChartSubmissionOutcome.PartialCorrect;

        result = new OrgChartSubmissionResult(
            outcome,
            evaluatedCount,
            correctCount,
            incorrectCount,
            incorrectCount,
            completed,
            acceptedFields,
            acceptedCards);

        if (correctCount > 0)
            pendingAcceptedFields.AddRange(acceptedFields);

        PublishSubmissionLogs(result, logSnapshots);
        return true;
    }

    public bool ApplyPendingAcceptedFields()
    {
        if (pendingAcceptedFields.Count == 0)
            return false;

        List<OrgChartAcceptedField> acceptedFields = new List<OrgChartAcceptedField>(pendingAcceptedFields);
        pendingAcceptedFields.Clear();

        for (int i = 0; i < acceptedFields.Count; i++)
        {
            OrgChartAcceptedField acceptedField = acceptedFields[i];
            if (acceptedField.Card != null)
                acceptedField.Card.LockFieldAsAnswer(acceptedField.FieldId);
        }

        return true;
    }

    public void CompleteTruthProgressForSubmissionResult(OrgChartSubmissionResult result)
    {
        if (result == null || !result.HasAnyCorrect || result.AcceptedCards == null)
            return;

        for (int i = 0; i < result.AcceptedCards.Count; i++)
        {
            OrgChartCard card = result.AcceptedCards[i];
            if (card != null && WillCardBeCompleteAfterAccepting(card, result.AcceptedFields))
                CompleteOrgChartPersonProgress(card);
        }
    }

    public List<OrgChartBoardValidationIssue> ValidateBoard()
    {
        CollectCardsFromHierarchy();
        List<OrgChartBoardValidationIssue> issues = new List<OrgChartBoardValidationIssue>();
        HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);

        if (cards.Count == 0)
            issues.Add(new OrgChartBoardValidationIssue(OrgChartBoardValidationSeverity.Error, "No OrgChartCard found under Card Root."));

        for (int i = 0; i < cards.Count; i++)
        {
            OrgChartCard card = cards[i];
            if (card == null)
            {
                issues.Add(new OrgChartBoardValidationIssue(OrgChartBoardValidationSeverity.Error, $"Card slot {i + 1} is empty."));
                continue;
            }

            string id = Normalize(card.GetSaveId());
            if (!string.IsNullOrEmpty(id) && !ids.Add(id))
                issues.Add(new OrgChartBoardValidationIssue(OrgChartBoardValidationSeverity.Error, $"Duplicate Definition ID: {id}", card));

            foreach (string message in card.GetValidationMessages())
                issues.Add(new OrgChartBoardValidationIssue(OrgChartBoardValidationSeverity.Warning, message, card));
        }

        return issues;
    }

    public void Editor_CollectCards()
    {
        ResolveReferences();
        CollectCardsFromHierarchy();
    }

    private void MoveInputFocus(bool backwards)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return;

        CollectCardsFromHierarchy();
        List<TMP_InputField> orderedInputs = new List<TMP_InputField>(cards.Count * EvaluatedFields.Length);

        for (int cardIndex = 0; cardIndex < cards.Count; cardIndex++)
        {
            OrgChartCard card = cards[cardIndex];
            if (card == null)
                continue;

            for (int fieldIndex = 0; fieldIndex < EvaluatedFields.Length; fieldIndex++)
            {
                TMP_InputField input = card.GetInputField(EvaluatedFields[fieldIndex]);
                if (input != null)
                    orderedInputs.Add(input);
            }
        }

        if (orderedInputs.Count == 0)
            return;

        int currentIndex = -1;
        for (int i = 0; i < orderedInputs.Count; i++)
        {
            TMP_InputField input = orderedInputs[i];
            if (input != null
                && (input.isFocused || eventSystem.currentSelectedGameObject == input.gameObject))
            {
                currentIndex = i;
                break;
            }
        }

        if (currentIndex < 0)
            return;

        int nextIndex = FindNextAvailableInputIndex(orderedInputs, currentIndex, backwards);
        if (nextIndex < 0)
            return;

        TMP_InputField target = orderedInputs[nextIndex];
        target.Select();
        target.ActivateInputField();
    }

    private static int FindNextAvailableInputIndex(
        IReadOnlyList<TMP_InputField> orderedInputs,
        int currentIndex,
        bool backwards)
    {
        if (orderedInputs == null || orderedInputs.Count == 0 || currentIndex < 0)
            return -1;

        int direction = backwards ? -1 : 1;
        for (int offset = 1; offset <= orderedInputs.Count; offset++)
        {
            int nextIndex = (currentIndex + direction * offset) % orderedInputs.Count;
            if (nextIndex < 0)
                nextIndex += orderedInputs.Count;

            TMP_InputField target = orderedInputs[nextIndex];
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

    private void EnsureInitialized()
    {
        if (!initialized)
            Initialize();
    }

    private void ResolveReferences()
    {
        if (cardRoot == null)
        {
            Transform rows = FindDescendant(transform, "RowsContent");
            cardRoot = rows as RectTransform;

            if (cardRoot == null)
                cardRoot = transform as RectTransform;
        }

        if (submitButton == null)
        {
            programWindow = GetComponentInParent<OSProgramWindow>(true);
            Transform searchRoot = programWindow != null ? programWindow.transform : transform.root;
            submitButton = FindDescendant(searchRoot, "SubmitButton")?.GetComponent<Button>();
        }

        if (programWindow == null)
            programWindow = GetComponentInParent<OSProgramWindow>(true);

        if (submissionFont == null)
        {
            submissionFont = submitButton != null
                ? submitButton.GetComponentInChildren<TMP_Text>(true)?.font
                : null;
            submissionFont ??= GetComponentInChildren<TMP_Text>(true)?.font;
        }
    }

    private void BindSubmitButton()
    {
        ResolveReferences();
        if (submitButton == null)
        {
            Debug.LogWarning("[OrgChartBoard] Submit button was not found.", this);
            return;
        }

        submitButton.onClick.RemoveListener(SubmitCurrentDiagram);
        submitButton.onClick.AddListener(SubmitCurrentDiagram);
    }

    private void BindNavigationButtons()
    {
        previousButton ??= FindDescendant(transform, "PreviousButton")?.GetComponent<Button>();
        nextButton ??= FindDescendant(transform, "NextButton")?.GetComponent<Button>();

        if (previousButton != null)
        {
            previousButton.onClick.RemoveListener(HandlePreviousClicked);
            previousButton.onClick.AddListener(HandlePreviousClicked);
            previousButtonGraphic = previousButton.targetGraphic;
            if (previousButtonGraphic != null && !previousButtonColorCached)
            {
                previousButtonEnabledColor = previousButtonGraphic.color;
                previousButtonColorCached = true;
            }
        }

        if (nextButton != null)
        {
            nextButton.onClick.RemoveListener(HandleNextClicked);
            nextButton.onClick.AddListener(HandleNextClicked);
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
            previousButton.onClick.RemoveListener(HandlePreviousClicked);
        if (nextButton != null)
            nextButton.onClick.RemoveListener(HandleNextClicked);
    }

    private void HandlePreviousClicked()
    {
        // The organization chart is the first item in NIRIS history.
    }

    private void HandleNextClicked()
    {
        if (readOnlyCompletedView)
            readOnlyReturnRequested?.Invoke();
    }

    private void UpdateNavigationButtons()
    {
        ApplyNavigationButtonState(
            previousButton,
            previousButtonGraphic,
            previousButtonEnabledColor,
            previousButtonColorCached,
            false);
        ApplyNavigationButtonState(
            nextButton,
            nextButtonGraphic,
            nextButtonEnabledColor,
            nextButtonColorCached,
            readOnlyCompletedView && readOnlyReturnRequested != null);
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

    private void CollectCardsFromHierarchy()
    {
        cards.Clear();
        Transform root = cardRoot != null ? cardRoot : transform;
        cards.AddRange(root.GetComponentsInChildren<OrgChartCard>(true));
    }

    private List<OrgChartLogFieldSnapshot> CaptureSubmissionLogSnapshots()
    {
        List<OrgChartLogFieldSnapshot> snapshots = new List<OrgChartLogFieldSnapshot>();

        for (int cardIndex = 0; cardIndex < cards.Count; cardIndex++)
        {
            OrgChartCard card = cards[cardIndex];
            if (card == null)
                continue;

            for (int fieldIndex = 0; fieldIndex < EvaluatedFields.Length; fieldIndex++)
            {
                OrgChartFieldId fieldId = EvaluatedFields[fieldIndex];
                if (!card.IsFieldUnlocked(fieldId))
                    continue;

                snapshots.Add(new OrgChartLogFieldSnapshot(
                    GetCardLogId(card),
                    fieldId,
                    card.IsFieldCorrect(fieldId)));
            }
        }

        return snapshots;
    }

    private void PublishSubmissionLogs(
        OrgChartSubmissionResult result,
        IReadOnlyList<OrgChartLogFieldSnapshot> snapshots)
    {
        if (debugAutofillUsed && !UgsLogSystemManager.SendAnalyticsAfterDebugAutofill)
            return;

        if (result == null || snapshots == null || snapshots.Count == 0)
            return;

        EnsureOrgChartLogAttemptStarted();
        orgChartLogSubmitCount = PlayerProgressMetaSaveService.IncrementOrgChartSubmitCount(SaveId);
        int elapsedSeconds = Mathf.Max(0, Mathf.RoundToInt(GamePlaytimeRuntime.ElapsedSeconds - orgChartLogStartedAtPlaytime));

        for (int i = 0; i < snapshots.Count; i++)
        {
            OrgChartLogFieldSnapshot snapshot = snapshots[i];
            GameLogEventBus.Publish(new OrgChartItemResultLog(
                orgChartLogAttemptId,
                orgChartLogSubmitCount,
                elapsedSeconds,
                snapshot.ItemId,
                GetFieldLogId(snapshot.FieldId),
                snapshot.IsCorrect));
        }

        if (!result.Completed || !PlayerProgressMetaSaveService.TryMarkOrgChartCompletionLogged(SaveId))
            return;

        orgChartCompletionLogSent = true;
        GameLogEventBus.Publish(new OrgChartCompletedLog(
            orgChartLogAttemptId,
            elapsedSeconds,
            orgChartLogSubmitCount));
    }

    private void StartOrgChartLogAttempt()
    {
        orgChartLogAttemptId = Guid.NewGuid().ToString("N");
        orgChartLogStartedAtPlaytime = GamePlaytimeRuntime.ElapsedSeconds;
        orgChartLogSubmitCount = 0;
        orgChartCompletionLogSent = PlayerProgressMetaSaveService.HasOrgChartCompletionLogged(SaveId);
    }

    private void EnsureOrgChartLogAttemptStarted()
    {
        if (string.IsNullOrEmpty(orgChartLogAttemptId))
            StartOrgChartLogAttempt();
    }

    private bool WillBoardBeCompleteAfterAccepting(IReadOnlyList<OrgChartAcceptedField> acceptedFields)
    {
        if (cards.Count == 0)
            return false;

        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i] != null && !WillCardBeCompleteAfterAccepting(cards[i], acceptedFields))
                return false;
        }

        return true;
    }

    private static bool WillCardBeCompleteAfterAccepting(
        OrgChartCard card,
        IReadOnlyList<OrgChartAcceptedField> acceptedFields)
    {
        if (card == null)
            return false;

        return WillFieldBeCompleteAfterAccepting(card, OrgChartFieldId.Nickname, acceptedFields)
            && WillFieldBeCompleteAfterAccepting(card, OrgChartFieldId.Role, acceptedFields);
    }

    private static bool WillFieldBeCompleteAfterAccepting(
        OrgChartCard card,
        OrgChartFieldId fieldId,
        IReadOnlyList<OrgChartAcceptedField> acceptedFields)
    {
        if (card.IsFieldLocked(fieldId))
            return true;

        if (acceptedFields == null)
            return false;

        for (int i = 0; i < acceptedFields.Count; i++)
        {
            if (acceptedFields[i].Card == card && acceptedFields[i].FieldId == fieldId)
                return true;
        }

        return false;
    }

    private static void CompleteOrgChartPersonProgress(OrgChartCard card)
    {
        string id = card != null ? Normalize(card.GetSaveId()) : string.Empty;
        if (!string.IsNullOrEmpty(id))
            TruthProgressRuntime.Complete(TruthProgressRuntime.OrgChartPersonPrefix + id);
    }

    private static string GetCardLogId(OrgChartCard card)
    {
        if (card == null)
            return string.Empty;

        return string.IsNullOrWhiteSpace(card.DefinitionId) ? card.name : card.DefinitionId.Trim();
    }

    private static string GetFieldLogId(OrgChartFieldId fieldId)
    {
        return fieldId == OrgChartFieldId.Nickname ? "id" : "role";
    }

    private static Transform FindDescendant(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (string.Equals(child.name, childName, StringComparison.Ordinal))
                return child;

            Transform nested = FindDescendant(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

}
