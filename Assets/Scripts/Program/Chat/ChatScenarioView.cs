using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Cysharp.Threading.Tasks.Triggers;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class ChatScenarioView : MonoBehaviour
{
    private static readonly Guid ProgramChatTableGuid =
        new Guid("7a966738ef0da384fb460a69a2127a53");
    private const string PlayerTypingTextKey = "ui.player_typing";
    private const string ScriptedInputTypingLabelKey = "ui.input_button.input";
    private const string ScriptedInputReadyLabelKey = "ui.input_button.send";
    private const float ScriptedInputHeightSafetyPadding = 2f;

    private enum ScriptedInputMode
    {
        None,
        Choice,
        TextAnswer
    }

    [SerializeField] private ChatScenarioSession controller;
    [SerializeField] private OSProgramWindow programWindow;
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private Transform messageGroup;
    [SerializeField] private GameObject contactMessagePrefab;
    [SerializeField] private GameObject playerMessagePrefab;
    [SerializeField] private GameObject contactPictureMessagePrefab;
    [SerializeField] private GameObject playerPictureMessagePrefab;
    [Header("Attachment")]
    [SerializeField] private GameObject attachmentFileBoxPrefab;
    [FormerlySerializedAs("attachmentInstalledAlert")]
    [SerializeField] private string attachmentCompletedAlert = "다운로드 완료";
    [Header("Copy Feedback")]
    [SerializeField] private GameObject copyTextPrefab;
    [SerializeField] private RectTransform copyTextRoot;
    [Tooltip("메시지 오른쪽 끝을 기준으로 한 가로 오프셋. 양수는 오른쪽, 음수는 왼쪽")]
    [SerializeField] private float copyTextHorizontalOffset;
    [SerializeField] private float copyTextFloatDistance = 60f;
    [SerializeField] private float copyTextDuration = 0.7f;
    [Tooltip("이미 설치된 첨부파일 링크에 붙일 접미사(예: \" (설치됨)\"). 비워두면 라벨만 표시")]
    [SerializeField] private string attachmentInstalledSuffix = " (설치됨)";
    [SerializeField] private string attachmentDownloadedSuffix = " (다운로드됨)";
    [Tooltip("첨부파일 라벨이 비었을 때 링크에 표시할 기본 텍스트")]
    [SerializeField] private string attachmentDefaultLabel = "[첨부파일]";
    [Tooltip("조직도 제출 메시지에 파일명처럼 표시할 텍스트")]
    [SerializeField] private string orgChartSubmissionFileName = "조직도";
    [SerializeField] private OSProgramDefinition orgChartSubmissionProgram;
    [SerializeField] private Color attachmentLinkColor = new Color(0.30f, 0.64f, 1f, 1f);
    [SerializeField] private Color attachmentInstalledColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    [SerializeField] private bool attachmentLinkUnderline = true;
    [Header("Scripted Typing")]
    [SerializeField] private TMP_Text scriptedInputText;
    [SerializeField] private TMP_Text scriptedInputStateText;
    [SerializeField] private Button scriptedInputButton;
    [SerializeField] private string scriptedTypingStateLabel = "Input";
    [SerializeField] private string scriptedReadyStateLabel = "Enter";
    [SerializeField] private string scriptedCursorText = "|";
    [SerializeField] private float scriptedCursorBlinkInterval = 0.45f;
    [SerializeField, Min(0f)] private float textAnswerAutoTypeInterval = 0.025f;
    [Header("Scripted Typing - Characters Per Key")]
    [Tooltip("Minimum number of Korean scripted-choice characters revealed per key press.")]
    [FormerlySerializedAs("scriptedTypingCharactersPerKeyMin")]
    [SerializeField, Min(1)] private int koreanTypingCharactersPerKeyMin = 2;
    [Tooltip("Maximum number of Korean scripted-choice characters revealed per key press.")]
    [FormerlySerializedAs("scriptedTypingCharactersPerKeyMax")]
    [SerializeField, Min(1)] private int koreanTypingCharactersPerKeyMax = 3;
    [Tooltip("Minimum number of English scripted-choice characters revealed per key press.")]
    [SerializeField, Min(1)] private int englishTypingCharactersPerKeyMin = 2;
    [Tooltip("Maximum number of English scripted-choice characters revealed per key press.")]
    [SerializeField, Min(1)] private int englishTypingCharactersPerKeyMax = 3;
    [Tooltip("Minimum number of Japanese scripted-choice characters revealed per key press.")]
    [SerializeField, Min(1)] private int japaneseTypingCharactersPerKeyMin = 2;
    [Tooltip("Maximum number of Japanese scripted-choice characters revealed per key press.")]
    [SerializeField, Min(1)] private int japaneseTypingCharactersPerKeyMax = 3;
    [Tooltip("Minimum number of Russian scripted-choice characters revealed per key press.")]
    [SerializeField, Min(1)] private int russianTypingCharactersPerKeyMin = 2;
    [Tooltip("Maximum number of Russian scripted-choice characters revealed per key press.")]
    [SerializeField, Min(1)] private int russianTypingCharactersPerKeyMax = 3;

    [Header("Scripted Input Send Button")]
    [SerializeField] private Image scriptedInputButtonImage;
    [Tooltip("No input or scripted typing is still in progress.")]
    [SerializeField] private Color scriptedInputTypingColor = new Color(0.254717f, 0.254717f, 0.254717f, 1f);
    [Tooltip("The scripted response is complete and can be sent.")]
    [SerializeField] private Color scriptedInputReadyColor = new Color(0.23673905f, 0.35978106f, 0.3773585f, 1f);
    [SerializeField, Min(0f)] private float scriptedInputButtonColorTransitionDuration = 0.18f;
    [Header("Scripted Input Field")]
    [SerializeField] private Image scriptedInputFieldImage;
    [Tooltip("Used only when the player message background cannot be resolved from its prefab.")]
    [SerializeField] private Color scriptedInputPlayerColorFallback = new Color(0.9840231f, 1f, 0.7877358f, 1f);
    [Header("Scripted Input Resize")]
    [SerializeField] private RectTransform scriptedInputFieldRect;
    [SerializeField] private RectTransform scriptedInputPanelRect;
    [SerializeField] private RectTransform scriptedMessageViewRect;
    [SerializeField, Min(1f)] private float scriptedInputSingleLinePanelHeight = 60f;
    [SerializeField, Min(0f)] private float scriptedInputAdditionalLinePanelHeight = 27f;
    [SerializeField, Min(1f)] private float orgChartSelecterPanelHeight = 120f;
    [SerializeField, Min(0f)] private float scriptedInputMessageViewBottomPadding;
    [SerializeField] private bool resizeMessageViewForScriptedInput = true;
    [SerializeField] private bool smoothScriptedInputResize = true;
    [SerializeField, Min(0f)] private float scriptedInputResizeDuration = 0.12f;
    [Header("Picture Selection")]
    [SerializeField] private Button pictureSelecterButton;
    [SerializeField] private GameObject gallerySelecterPrefab;
    [SerializeField] private OSProgramManager programManager;
    [SerializeField] private string picturePreviewText = "[사진]";
    [SerializeField] private bool clearMessagesOnScenarioStart = true;
    [SerializeField] private float stickToBottomThreshold = 0.001f;
    [SerializeField] private bool advanceWithSpacebar = true;
    [Header("Unread Message")]
    [SerializeField] private ChatUnreadMessageIndicator unreadMessageIndicator;
    [SerializeField] private float unreadScrollTweenDuration = 0.25f;
    [FormerlySerializedAs("showAlertWhenUnfocused")]
    [FormerlySerializedAs("focusWhenUnfocused")]
    [SerializeField] private bool showSystemNotificationWhenUnfocused = true;
    [Header("Auto Scroll")]
    [SerializeField] private bool smoothAutoScrollOnNewMessage = true;
    [SerializeField, Min(0f)] private float autoScrollTweenDuration = 0.16f;
    [Header("Scenario Ending")]
    [SerializeField] private bool activateTempEndOnScenarioCompleted = true;
    [SerializeField] private bool activateTempEndOnlyWhenNoNextScenario = true;
    [SerializeField] private GameObject tempEndObject;
    [SerializeField] private string desktopRootName = "OSDesktop";
    [SerializeField] private string tempEndObjectName = "TempEnd";
    [Header("Message Appear Tween")]
    [SerializeField] private bool playMessageAppearTween;
    [SerializeField] private float appearTweenDuration = 0.2f;
    [SerializeField] private float appearStartScale = 0.9f;
    [SerializeField] private float appearOvershootScale = 1.1f;
    [Header("Message Stepped Rise Tween")]
    [SerializeField] private bool playMessageSteppedRiseTween;
    [SerializeField, Min(0.01f)] private float messageSteppedRiseDuration = 0.12f;
    [SerializeField, Min(1)] private int messageSteppedRiseStepCount = 3;
    [Header("Message Slide Fade Tween")]
    [SerializeField] private bool playMessageSlideFadeTween = true;
    [SerializeField, Min(0.01f)] private float messageSlideFadeDuration = 0.22f;
    [SerializeField, Min(0f)] private float messageSlideDistance = 32f;
    [SerializeField, Range(0f, 1f)] private float messageSlideStartAlpha;
    [Header("Contact Typing")]
    [SerializeField] private TMP_Text contactTypingText;
    [SerializeField] private GameObject contactTypingRoot;
    [SerializeField] private TMP_Text conversationTitleText;
    [SerializeField] private string contactTypingTextObjectName = "isTypingText";
    [SerializeField] private string conversationTitleObjectName = "TitleText";
    [FormerlySerializedAs("contactTypingFormat")]
    [SerializeField] private string contactTypingFormatFallback = "{0}님이 입력 중입니다";
    [SerializeField] private string contactTypingFallbackName = "상대";
    [SerializeField, Min(0f)] private float contactTypingStartDelayMin = 0.3f;
    [SerializeField, Min(0f)] private float contactTypingStartDelayMax = 0.6f;
    [SerializeField] private float contactTypingDotInterval = 0.35f;
    [Header("Player Typing")]
    [SerializeField] private TMP_Text playerTypingText;
    [SerializeField] private GameObject playerTypingRoot;
    [SerializeField] private string playerTypingTextObjectName = "isTypingTextPlayer";
    [SerializeField] private string playerTypingFallback = "내 답장 작성 중";
    [Header("Standalone Presentation")]
    [SerializeField] private bool standalonePresentation;
    [SerializeField] private bool suppressContactTypingPresentation;

    private readonly List<GameObject> spawnedMessages = new List<GameObject>();
    private CancellationToken messageRiseCancellationToken;
    private Coroutine scrollToBottomSequence;
    private bool isScrollTweening;
    private bool isAutoFollowingLatest;
    private bool scrollRectWasEnabledBeforeTween;
    private bool hasUnreadContactMessage;
    private int ignoreUnreadAutoClearUntilFrame = -1;
    private string latestUnreadContactMessageText = string.Empty;
    private OSProgramWindow activePictureSelecterWindow;
    private ProgramGallerySelecterController activePictureSelecter;
    private ChatOrgChartDropTarget orgChartDropTarget;
    private ChatOrgChartSubmissionCoordinator orgChartSubmissionCoordinator;
    private ChatAttachmentSelecterFeedback attachmentSelecterFeedback;
    private OSProgramManager subscribedProgramManager;
    private bool preserveMessagesBetweenScenarios;
    private bool unreadManagedExternally;
    private GameObject scriptedInputRoot;
    private ScriptedInputMode scriptedInputMode;
    private ChatChoice scriptedChoice;
    private bool scriptedChoiceBlocked;
    private bool scriptedChoiceDeferred;
    private ChatTextAnswer scriptedTextAnswer;
    private bool scriptedInputActive;
    private bool scriptedErasingStaleText;
    private bool scriptedCursorVisible = true;
    private float scriptedCursorTimer;
    private string scriptedDisplayedText = string.Empty;
    // TMP_InputField keeps the active IME composition separate from its committed
    // text. The input field itself is intentionally invisible, so mirror that
    // transient text in our visible scripted-input label instead.
    private string scriptedCompositionText = string.Empty;
    private TMP_InputField scriptedTextAnswerInputField;
    private bool suppressTextAnswerInputEvent;
    private bool pendingTextAnswerSubmitAfterComposition;
    private int pendingTextAnswerSubmitFrame = -1;
    private Coroutine textAnswerAutoTypeSequence;
    private Coroutine scriptedInputResizeSequence;
    private Coroutine scriptedInputButtonColorSequence;
    private bool scriptedInputButtonColorInitialized;
    private bool scriptedInputButtonReady;
    private bool scriptedInputFieldColorsInitialized;
    private Color scriptedInputIdleColor = Color.white;
    private Color scriptedInputPlayerColor;
    private float scriptedInputTargetPanelHeight = -1f;
    private bool waitingToShowOrgChartSelecter;
    private bool contactTypingVisible;
    private float contactTypingDotTimer;
    private int contactTypingDotCount = 3;
    private string contactTypingBaseText = string.Empty;
    private Coroutine contactTypingDelaySequence;
    private bool playerTypingVisible;
    private string playerTypingBaseText = string.Empty;
    private LocalizedString defaultPlayerTypingText;
    private LocalizedString defaultScriptedInputTypingLabel;
    private LocalizedString defaultScriptedInputReadyLabel;
    private string localizedScriptedInputTypingLabel = string.Empty;
    private string localizedScriptedInputReadyLabel = string.Empty;
    private Coroutine localizedRebuildRestoreSequence;
    private ChatProfileSO activeContactProfile;
    private bool suppressScrollReadEvents;
    private bool suppressNextContactMessageAppearanceSound;

    public bool HasUnreadContactMessage => hasUnreadContactMessage;
    public string LatestUnreadContactMessageText => latestUnreadContactMessageText;
    public bool IsScrolledToLatestMessages => IsFollowingLatestMessages();
    public bool IsReadingLatestMessages => IsProgramWindowFocused() && IsFollowingLatestMessages();
    public event Action<bool, string> UnreadStateChanged;
    public event Action ManagedReadRequested;

    private void Awake()
    {
        if (controller == null)
            controller = GetComponent<ChatScenarioSession>();

        if (controller == null)
            controller = FindFirstObjectByType<ChatScenarioSession>();

        if (programWindow == null)
            programWindow = GetComponentInParent<OSProgramWindow>(true);

        if (scrollRect == null)
            scrollRect = GetComponentInChildren<ScrollRect>(true);

        CachePictureSelecterButton();
        EnsureScriptedInput();
        EnsureAttachmentSelecterFeedback();
        EnsureOrgChartSubmissionDropTarget();
        CacheUnreadMessageIndicator();
        CacheContactTypingText();
        CachePlayerTypingText();
        SetScriptedInputActive(false);
        SetPictureSelecterVisible(false, false, false);
        HideContactTyping();

        if (unreadMessageIndicator != null)
            unreadMessageIndicator.Hide();
    }

    private void OnEnable()
    {
        CacheUnreadMessageIndicator();
        EnsureScriptedInput();
        CacheContactTypingText();
        CachePlayerTypingText();

        if (scrollRect != null)
            scrollRect.onValueChanged.AddListener(HandleScrollValueChanged);

        if (unreadMessageIndicator != null)
            unreadMessageIndicator.Clicked += HandleUnreadMessageClicked;

        if (pictureSelecterButton != null)
        {
            pictureSelecterButton.onClick.RemoveListener(HandlePictureSelecterClicked);
            pictureSelecterButton.onClick.AddListener(HandlePictureSelecterClicked);
        }

        SubscribeProgramFocusEvents();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        RegisterPlayerTypingLocalization();
        RegisterScriptedInputLabelLocalization();

        SubscribeController();

        if (unreadMessageIndicator != null)
            unreadMessageIndicator.Hide();

        HideContactTyping();
        RebuildFromController();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        UnregisterPlayerTypingLocalization();
        UnregisterScriptedInputLabelLocalization();
        UnsubscribeController();

        if (scrollRect != null)
            scrollRect.onValueChanged.RemoveListener(HandleScrollValueChanged);

        if (unreadMessageIndicator != null)
            unreadMessageIndicator.Clicked -= HandleUnreadMessageClicked;

        if (pictureSelecterButton != null)
            pictureSelecterButton.onClick.RemoveListener(HandlePictureSelecterClicked);

        if (scriptedInputButton != null)
            scriptedInputButton.onClick.RemoveListener(HandleScriptedInputClicked);

        UnbindTextAnswerInputField();
        UnsubscribeProgramFocusEvents();

        UnbindActivePictureSelecter();
        if (attachmentSelecterFeedback != null)
            attachmentSelecterFeedback.HideOrgChartDragHover();

        HideContactTyping();
        HidePlayerTyping();
        StopScrollToBottomSequence();
        StopTextAnswerAutoTypeSequence();
        StopScriptedInputResizeSequence();
        StopScriptedInputButtonColorSequence();
        StopLocalizedRebuildRestoreSequence();
        suppressScrollReadEvents = false;
        suppressNextContactMessageAppearanceSound = false;
        scriptedInputButtonColorInitialized = false;
    }

    private void Update()
    {
        TrackScriptedConditionChange();
        HandleScriptedTypingKeyboardFallback();
        UpdateTextAnswerCompositionPreview();
        TrySubmitTextAnswerAfterComposition();
        UpdateScriptedCursor();
        UpdateContactTypingDots();

        if (!advanceWithSpacebar
            || PlaygroundComputerIntroController.IsIntroActive
            || controller == null
            || !controller.CanSkipCurrentLineDelay
            || !IsProgramWindowFocused()
            || IsTextInputFocused()
            || scriptedInputActive
            || !Input.GetKeyDown(KeyCode.Space))
            return;

        if (controller.IsContactTyping)
            suppressNextContactMessageAppearanceSound = true;

        controller.SkipCurrentLineDelay();
    }

    public void Advance()
    {
        if (controller != null)
            controller.Advance();
    }

    public void TryStartNextScenario()
    {
        if (controller != null)
            controller.TryStartNextScenario();
    }

    public void BindController(ChatScenarioSession nextController, bool preserveMessages)
    {
        if (controller == nextController && preserveMessagesBetweenScenarios == preserveMessages)
        {
            RebuildFromController();
            return;
        }

        if (isActiveAndEnabled)
            UnsubscribeController();

        controller = nextController;
        preserveMessagesBetweenScenarios = preserveMessages;
        EnsureOrgChartSubmissionDropTarget();

        if (isActiveAndEnabled)
            SubscribeController();

        RebuildFromController();
    }

    public void SetConversationListMode(bool enabled)
    {
        unreadManagedExternally = enabled;
        preserveMessagesBetweenScenarios = enabled;
    }

    public void SetManagedUnreadState(bool hasUnread, string latestMessage)
    {
        if (!unreadManagedExternally)
            return;

        if (hasUnread)
            ShowUnreadMessage(latestMessage);
        else
            MarkAllMessagesRead();
    }

    public bool IsProgramFocused => IsProgramWindowFocused();

    public void ConfigureStandalonePresentation()
    {
        standalonePresentation = true;
        suppressContactTypingPresentation = true;
        advanceWithSpacebar = false;
        showSystemNotificationWhenUnfocused = false;
        activateTempEndOnScenarioCompleted = false;
        playMessageAppearTween = false;
        playMessageSteppedRiseTween = false;
        playMessageSlideFadeTween = false;
        HideContactTyping();
        SetScriptedInputRootVisible(false);
    }

    public void HideInputArea()
    {
        HideScriptedInput();
        SetScriptedInputRootVisible(false);
        SetPictureSelecterVisible(false, false, false);
    }

    private void HandleScenarioStarted(ChatScenarioSO scenario)
    {
        suppressNextContactMessageAppearanceSound = false;
        RefreshConversationTitle(scenario);
        HideContactTyping();

        if (preserveMessagesBetweenScenarios)
            RebuildFromController();
        else if (clearMessagesOnScenarioStart)
            ClearMessages();

        ClearChoices();
        MarkAllMessagesRead();
    }

    private void HandleLineReceived(ChatLine line)
    {
        HideContactTyping();

        if (!ShouldSpawnLineMessage(line))
        {
            return;
        }

        bool isProgramWindowOpen = IsProgramWindowOpen();
        bool wasFollowingLatestMessages = isProgramWindowOpen && IsFollowingLatestMessages();
        SpawnMessage(line, true, wasFollowingLatestMessages);

        if (line.Speaker == ChatSpeaker.Contact)
        {
            bool suppressAppearanceSound = suppressNextContactMessageAppearanceSound;
            suppressNextContactMessageAppearanceSound = false;

            if (!suppressAppearanceSound)
                SoundEventRouter.Raise(SoundEventIds.ChatContactMessageAppeared);
        }

        UpdateUnreadMessageState(line, wasFollowingLatestMessages);
    }

    private void HandlePlayerPicturesSent(IReadOnlyList<Sprite> pictures)
    {
        HideContactTyping();

        bool isProgramWindowOpen = IsProgramWindowOpen();
        bool wasFollowingLatestMessages = isProgramWindowOpen && IsFollowingLatestMessages();
        SpawnPictureMessage(pictures, true, wasFollowingLatestMessages);
    }

    private void HandleChoicesPresented(IReadOnlyList<ChatChoice> choices)
    {
        HideContactTyping();
        ShowChoices(choices, true);
    }

    private void HandleContactTypingStarted(ChatLine line, float duration)
    {
        if (suppressContactTypingPresentation)
        {
            HideContactTyping();
            return;
        }

        ScheduleContactTyping(duration);
    }

    private void HandleContactTypingEnded(ChatLine line)
    {
        HideContactTyping();
    }

    private void HandleScenarioCompleted(ChatScenarioSO scenario)
    {
        if (preserveMessagesBetweenScenarios)
            return;

        if (controller != null && controller.LastEndNode != null)
            return;

        if (!activateTempEndOnScenarioCompleted)
            return;

        if (activateTempEndOnlyWhenNoNextScenario && controller != null && controller.ResolveNextScenario() != null)
            return;

        ActivateTempEnd();
    }

    private void HandleEndNodeReached(ChatEndNode endNode)
    {
        if (preserveMessagesBetweenScenarios || endNode == null || !endNode.ActivateTempEnd)
            return;

        ActivateTempEnd();
    }

    private void ActivateTempEnd()
    {
        GameObject target = ResolveTempEndObject();

        if (target == null)
        {
            Debug.LogWarning($"채팅 종료 후 활성화할 오브젝트를 찾지 못했습니다: {desktopRootName}/{tempEndObjectName}", this);
            return;
        }

        target.SetActive(true);
    }

    public void ShowTempEndFromAction()
    {
        ActivateTempEnd();
    }

    private void ShowChoices(IReadOnlyList<ChatChoice> choices, bool animate)
    {
        ClearChoices();

        ChatBranch currentBranch = controller != null ? controller.CurrentBranch : null;
        bool isPictureSubmission = currentBranch != null && currentBranch.IsPictureSubmission;
        bool isOrgChartSubmission = currentBranch != null && currentBranch.IsOrgChartSubmission;
        bool isTextAnswer = currentBranch != null && currentBranch.IsTextAnswer;
        bool isChoiceBranch = currentBranch == null || currentBranch.IsChoice;
        SetPictureSelecterVisible(isPictureSubmission || isOrgChartSubmission, isOrgChartSubmission, animate);

        if (attachmentSelecterFeedback != null)
            attachmentSelecterFeedback.SetSelecterMode(isOrgChartSubmission);

        if (isTextAnswer)
        {
            ShowTextAnswerInput(currentBranch.TextAnswer);
            return;
        }

        if (!isChoiceBranch)
            return;

        ShowScriptedInput(choices);
    }

    private void ClearChoices()
    {
        HideScriptedInput();
        SetPictureSelecterVisible(false);

        if (attachmentSelecterFeedback != null)
        {
            attachmentSelecterFeedback.HideOrgChartDragHover();
            attachmentSelecterFeedback.SetSelecterMode(false);
        }
    }

    private void SpawnMessage(ChatLine line, bool animate)
    {
        SpawnMessage(line, animate, IsFollowingLatestMessages());
    }

    private void SpawnMessage(ChatLine line, bool animate, bool shouldStickToBottom)
    {
        if (messageGroup == null || !ShouldSpawnLineMessage(line))
            return;

        if (line != null && line.MessageKind == ChatMessageKind.Photo)
        {
            SpawnPictureMessage(line.Pictures, line.Speaker, animate, shouldStickToBottom);
            return;
        }

        if (ShouldSpawnFileMessageBox(line))
        {
            SpawnAttachmentFileBoxMessage(line, animate, shouldStickToBottom);
            return;
        }

        GameObject prefab = GetMessagePrefab(line);

        if (prefab == null)
            return;

        GameObject message = Instantiate(prefab, messageGroup);
        message.SetActive(true);

        if (line.HasAttachment)
            SetupAttachmentMessage(message, line);
        else
            SetMessageText(message, line);

        if (standalonePresentation)
            ApplyStandaloneMessageStyle(message);

        spawnedMessages.Add(message);

        if (IsJapaneseLocale() || IsRussianLocale())
            LocalizedFontManager.RegisterHierarchy(message.transform);

        MessageBubbleWidthFitter widthFitter = RefreshMessageLayout(message);

        if (shouldStickToBottom)
            QueueScrollToBottom(ShouldSmoothAutoScroll(animate));

        if (animate)
            PlayMessageEntranceTween(message, line.Speaker, widthFitter);
    }

    private static void ApplyStandaloneMessageStyle(GameObject message)
    {
        if (message == null)
            return;

        Transform bubble = FindChildByName(message.transform, "Message");
        if (bubble != null)
        {
            Image bubbleImage = bubble.GetComponent<Image>();
            if (bubbleImage != null)
                bubbleImage.color = Color.black;

            Outline outline = bubble.GetComponent<Outline>();
            if (outline == null)
                outline = bubble.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.white;
            outline.effectDistance = new Vector2(1f, -1f);
            outline.useGraphicAlpha = true;
        }

        TMP_Text[] texts = message.GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text text in texts)
            text.color = Color.white;

        string[] borderNames = { "Top", "Bottom", "Left", "Right" };
        foreach (string borderName in borderNames)
        {
            Transform border = FindChildByName(message.transform, borderName);
            Image borderImage = border != null ? border.GetComponent<Image>() : null;
            if (borderImage != null)
                borderImage.color = Color.white;
        }
    }

    private static bool ShouldSpawnLineMessage(ChatLine line)
    {
        if (line == null)
            return false;

        if (line.MessageKind == ChatMessageKind.Photo)
            return line.HasPictures;

        return !string.IsNullOrWhiteSpace(line.Text)
            || line.HasAttachment
            || line.IsOrgChartSubmission;
    }

    private void SpawnPictureMessage(IReadOnlyList<Sprite> pictures, bool animate)
    {
        SpawnPictureMessage(pictures, ChatSpeaker.Player, animate, IsFollowingLatestMessages());
    }

    private void SpawnPictureMessage(IReadOnlyList<Sprite> pictures, bool animate, bool shouldStickToBottom)
    {
        SpawnPictureMessage(pictures, ChatSpeaker.Player, animate, shouldStickToBottom);
    }

    private void SpawnPictureMessage(IReadOnlyList<Sprite> pictures, ChatSpeaker speaker, bool animate, bool shouldStickToBottom)
    {
        if (messageGroup == null)
            return;

        GameObject message = InstantiatePictureMessage(speaker);

        if (message == null)
            return;

        message.SetActive(true);

        ChatPictureMessageView pictureView = GetOrAddPictureMessageView(message);

        if (pictureView != null)
            pictureView.SetPictures(pictures);

        spawnedMessages.Add(message);

        if (messageGroup is RectTransform messageGroupRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(messageGroupRect);

        if (shouldStickToBottom)
            QueueScrollToBottom(ShouldSmoothAutoScroll(animate));

        if (animate)
            PlayMessageEntranceTween(
                message,
                speaker,
                slideTarget: pictureView != null ? pictureView.transform : null);
    }

    private GameObject InstantiatePictureMessage(ChatSpeaker speaker)
    {
        GameObject prefab = GetPictureMessagePrefab(speaker);

        if (prefab != null)
            return Instantiate(prefab, messageGroup);

        GameObject textPrefab = speaker == ChatSpeaker.Player && playerMessagePrefab != null
            ? playerMessagePrefab
            : contactMessagePrefab;

        if (textPrefab != null)
        {
            GameObject message = Instantiate(textPrefab, messageGroup);
            PrepareTextMessageAsPictureMessage(message);
            return message;
        }

        return CreateRuntimePictureMessage(speaker);
    }

    private GameObject GetPictureMessagePrefab(ChatSpeaker speaker)
    {
        if (speaker == ChatSpeaker.Player && playerPictureMessagePrefab != null)
            return playerPictureMessagePrefab;

        if (speaker != ChatSpeaker.Player && contactPictureMessagePrefab != null)
            return contactPictureMessagePrefab;

        return null;
    }

    private void PrepareTextMessageAsPictureMessage(GameObject message)
    {
        if (message == null)
            return;

        TMP_Text text = message.GetComponentInChildren<TMP_Text>(true);
        RectTransform bubble = text != null && text.transform.parent != null
            ? text.transform.parent as RectTransform
            : FindFirstChildRect(message.transform);

        if (text != null)
            text.gameObject.SetActive(false);

        if (bubble == null)
            return;

        MessageBubbleWidthFitter widthFitter = bubble.GetComponent<MessageBubbleWidthFitter>();
        if (widthFitter != null)
            widthFitter.enabled = false;

        EnsurePictureMessageView(bubble);
    }

    private GameObject CreateRuntimePictureMessage(ChatSpeaker speaker)
    {
        GameObject row = new GameObject(
            speaker == ChatSpeaker.Player ? "PlayerPictureMessage" : "ContactPictureMessage",
            typeof(RectTransform));
        row.layer = gameObject.layer;
        row.transform.SetParent(messageGroup, false);

        RectTransform rowRect = row.GetComponent<RectTransform>();
        rowRect.sizeDelta = new Vector2(700f, 100f);

        GameObject bubbleObject = new GameObject(
            "PictureMessage",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        bubbleObject.layer = row.layer;
        bubbleObject.transform.SetParent(row.transform, false);

        Image bubbleImage = bubbleObject.GetComponent<Image>();
        bubbleImage.color = speaker == ChatSpeaker.Player
            ? new Color(1f, 0.98f, 0.74f, 1f)
            : new Color(0.9f, 0.9f, 0.9f, 1f);

        RectTransform bubbleRect = bubbleObject.GetComponent<RectTransform>();
        ConfigureRuntimePictureBubbleRect(bubbleRect, speaker);
        EnsurePictureMessageView(bubbleRect);

        return row;
    }

    private static void ConfigureRuntimePictureBubbleRect(RectTransform bubbleRect, ChatSpeaker speaker)
    {
        if (bubbleRect == null)
            return;

        bool isPlayer = speaker == ChatSpeaker.Player;
        Vector2 anchor = isPlayer ? Vector2.one : new Vector2(0f, 1f);
        bubbleRect.anchorMin = anchor;
        bubbleRect.anchorMax = anchor;
        bubbleRect.pivot = isPlayer ? Vector2.one : new Vector2(0f, 1f);
        bubbleRect.anchoredPosition = Vector2.zero;
        bubbleRect.sizeDelta = new Vector2(100f, 100f);
    }

    private static ChatPictureMessageView GetOrAddPictureMessageView(GameObject message)
    {
        if (message == null)
            return null;

        ChatPictureMessageView view = message.GetComponentInChildren<ChatPictureMessageView>(true);
        if (view != null)
            return view;

        Image thumbnail = FindPictureThumbnailImage(message.transform, true);

        if (thumbnail == null)
        {
            RectTransform container = FindFirstChildRect(message.transform);

            if (container == null)
                container = message.transform as RectTransform;

            thumbnail = CreatePictureThumbnail(container);
        }

        if (thumbnail == null)
            return message.AddComponent<ChatPictureMessageView>();

        view = thumbnail.GetComponent<ChatPictureMessageView>();

        if (view == null)
            view = thumbnail.gameObject.AddComponent<ChatPictureMessageView>();

        return view;
    }

    private static Image FindPictureThumbnailImage(Transform root, bool includeRootImage)
    {
        if (root == null)
            return null;

        Transform namedImage = FindChildByName(root, "Image");

        if (namedImage != null && namedImage.TryGetComponent(out Image namedThumbnail))
            return namedThumbnail;

        Image[] images = root.GetComponentsInChildren<Image>(true);

        if (images == null || images.Length == 0)
            return null;

        for (int i = images.Length - 1; i >= 0; i--)
        {
            Image image = images[i];

            if (image == null)
                continue;

            if (!includeRootImage && image.transform == root)
                continue;

            if (image.GetComponent<ChatPictureMessageView>() != null)
                return image;
        }

        for (int i = images.Length - 1; i >= 0; i--)
        {
            Image image = images[i];

            if (image == null)
                continue;

            if (!includeRootImage && image.transform == root)
                continue;

            return image;
        }

        return includeRootImage ? root.GetComponent<Image>() : null;
    }

    private static void EnsurePictureMessageView(RectTransform bubble)
    {
        if (bubble == null)
            return;

        CreatePictureThumbnail(bubble);
    }

    private static Image CreatePictureThumbnail(RectTransform container)
    {
        if (container == null)
            return null;

        Image existing = FindPictureThumbnailImage(container, false);

        if (existing != null)
            return existing;

        GameObject thumbnailObject = new GameObject(
            "Image",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        thumbnailObject.layer = container.gameObject.layer;
        thumbnailObject.transform.SetParent(container, false);

        RectTransform thumbnailRect = thumbnailObject.GetComponent<RectTransform>();
        thumbnailRect.anchorMin = Vector2.zero;
        thumbnailRect.anchorMax = Vector2.one;
        thumbnailRect.offsetMin = new Vector2(7f, 7f);
        thumbnailRect.offsetMax = new Vector2(-7f, -7f);

        Image thumbnail = thumbnailObject.GetComponent<Image>();
        thumbnail.preserveAspect = true;
        thumbnail.raycastTarget = true;

        if (thumbnail.GetComponent<ChatPictureMessageView>() == null)
            thumbnail.gameObject.AddComponent<ChatPictureMessageView>();

        return thumbnail;
    }

    private MessageBubbleWidthFitter RefreshMessageLayout(GameObject message)
    {
        MessageBubbleWidthFitter widthFitter = message.GetComponentInChildren<MessageBubbleWidthFitter>(true);

        if (widthFitter != null)
            widthFitter.RefreshSize();

        MessageRowHeightFitter heightFitter = message.GetComponent<MessageRowHeightFitter>();

        if (heightFitter != null)
            heightFitter.RefreshHeight();

        if (messageGroup is RectTransform messageGroupRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(messageGroupRect);

        return widthFitter;
    }

    private bool IsScrolledToBottom()
    {
        if (scrollRect == null)
            return false;

        RectTransform content = scrollRect.content;
        RectTransform viewport = scrollRect.viewport;

        if (content != null && viewport != null && content.rect.height <= viewport.rect.height + 0.5f)
            return true;

        return scrollRect.verticalNormalizedPosition <= stickToBottomThreshold;
    }

    private bool IsFollowingLatestMessages()
    {
        return isAutoFollowingLatest || IsScrolledToBottom();
    }

    private void UpdateUnreadMessageState(ChatLine line, bool wasFollowingLatestMessages)
    {
        if (line.Speaker != ChatSpeaker.Contact)
            return;

        if (unreadManagedExternally)
            return;

        string preview = line.MessageKind == ChatMessageKind.Photo
            ? picturePreviewText
            : !string.IsNullOrWhiteSpace(line.Text) ? line.Text : line.AttachmentDisplayLabel;
        bool isProgramWindowFocused = IsProgramWindowFocused();

        if (wasFollowingLatestMessages)
        {
            MarkAllMessagesRead();

            if (!isProgramWindowFocused)
                ShowUnfocusedChatAlert(preview);

            return;
        }

        ShowUnreadMessage(preview);

        if (!isProgramWindowFocused)
            ShowUnfocusedChatAlert(preview);
    }

    private void ShowUnreadMessage(string messageText)
    {
        hasUnreadContactMessage = true;
        ignoreUnreadAutoClearUntilFrame = Time.frameCount + 2;
        latestUnreadContactMessageText = messageText;

        if (unreadMessageIndicator != null)
            unreadMessageIndicator.Show(messageText);

        UnreadStateChanged?.Invoke(true, latestUnreadContactMessageText);
    }

    private void MarkAllMessagesRead()
    {
        hasUnreadContactMessage = false;
        ignoreUnreadAutoClearUntilFrame = -1;
        latestUnreadContactMessageText = string.Empty;
        HideUnreadMessage();
        UnreadStateChanged?.Invoke(false, latestUnreadContactMessageText);
    }

    private void HideUnreadMessage()
    {
        if (unreadMessageIndicator != null)
            unreadMessageIndicator.Hide();
    }

    private void HandleScrollValueChanged(Vector2 value)
    {
        if (suppressScrollReadEvents)
            return;

        if (unreadManagedExternally)
        {
            if (!isScrollTweening && IsScrolledToLatestMessages)
                ManagedReadRequested?.Invoke();

            return;
        }

        if (Time.frameCount <= ignoreUnreadAutoClearUntilFrame)
            return;

        if (!isScrollTweening && hasUnreadContactMessage && IsScrolledToBottom())
            MarkAllMessagesRead();
    }

    private void HandleUnreadMessageClicked()
    {
        MarkAllMessagesRead();

        if (unreadManagedExternally)
            ManagedReadRequested?.Invoke();

        StopScrollToBottomSequence();
        ScrollToBottomNow();
    }

    private bool IsProgramWindowOpen()
    {
        return programWindow == null || programWindow.IsOpen;
    }

    private static bool IsTextInputFocused()
    {
        GameObject selected = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        if (selected == null)
            return false;

        TMP_InputField tmpInput = selected.GetComponent<TMP_InputField>();
        if (tmpInput != null)
            return tmpInput.isActiveAndEnabled;

        InputField input = selected.GetComponent<InputField>();
        return input != null && input.isActiveAndEnabled;
    }

    private bool IsProgramWindowFocused()
    {
        if (standalonePresentation && programWindow == null)
            return true;

        if (!IsProgramWindowOpen() || programWindow == null || programWindow.IsMinimized)
            return false;

        OSProgramManager manager = ResolveProgramManager();
        return manager == null || manager.FocusedWindow == programWindow;
    }

    private void ShowUnfocusedChatAlert(string preview)
    {
        if (!showSystemNotificationWhenUnfocused)
            return;

        ShowChatSystemNotification(preview);
        RaiseChatAlertSound();
    }

    private void ShowChatSystemNotification(string preview)
    {
        AlertManager alertManager = AlertManager.Instance;
        if (alertManager == null)
        {
            Debug.LogWarning("Chat notification could not find an AlertManager.", this);
            return;
        }

        string contactName = GetConversationTitleText();
        string content = string.IsNullOrWhiteSpace(contactName)
            ? preview
            : $"{contactName.Trim()}: {preview}";
        OSProgramDefinition program = programWindow != null
            ? programWindow.ProgramDefinition
            : null;

        if (program != null)
            alertManager.ShowProgramAlert(program, program.Icon, content);
        else
            alertManager.ShowAlert((Sprite)null, content);
    }

    private void RaiseChatAlertSound()
    {
        SoundEventRouter.Raise(SoundEventIds.ChatMessageReceived);
    }

    private void SubscribeProgramFocusEvents()
    {
        OSProgramManager manager = ResolveProgramManager();

        if (manager == null || subscribedProgramManager == manager)
            return;

        UnsubscribeProgramFocusEvents();
        subscribedProgramManager = manager;
        subscribedProgramManager.ProgramFocused += HandleProgramFocused;
    }

    private void UnsubscribeProgramFocusEvents()
    {
        if (subscribedProgramManager == null)
            return;

        subscribedProgramManager.ProgramFocused -= HandleProgramFocused;
        subscribedProgramManager = null;
    }

    private void HandleProgramFocused(OSProgramWindow focusedWindow)
    {
        if (focusedWindow == programWindow && scriptedInputActive)
            ActivateScriptedInput();

        if (unreadManagedExternally)
        {
            if (focusedWindow == programWindow && IsScrolledToBottom())
                ManagedReadRequested?.Invoke();

            return;
        }

        if (focusedWindow == programWindow && hasUnreadContactMessage && IsScrolledToBottom())
            MarkAllMessagesRead();
    }

    private void SubscribeController()
    {
        if (controller == null)
            return;

        controller.ScenarioStarted += HandleScenarioStarted;
        controller.ContactTypingStarted += HandleContactTypingStarted;
        controller.ContactTypingEnded += HandleContactTypingEnded;
        controller.LineReceived += HandleLineReceived;
        controller.PlayerPicturesSent += HandlePlayerPicturesSent;
        controller.ChoicesPresented += HandleChoicesPresented;
        controller.ChoicesCleared += ClearChoices;
        controller.EndNodeReached += HandleEndNodeReached;
        controller.ScenarioCompleted += HandleScenarioCompleted;
    }

    private void UnsubscribeController()
    {
        if (controller == null)
            return;

        controller.ScenarioStarted -= HandleScenarioStarted;
        controller.ContactTypingStarted -= HandleContactTypingStarted;
        controller.ContactTypingEnded -= HandleContactTypingEnded;
        controller.LineReceived -= HandleLineReceived;
        controller.PlayerPicturesSent -= HandlePlayerPicturesSent;
        controller.ChoicesPresented -= HandleChoicesPresented;
        controller.ChoicesCleared -= ClearChoices;
        controller.EndNodeReached -= HandleEndNodeReached;
        controller.ScenarioCompleted -= HandleScenarioCompleted;
    }

    private bool ShouldSmoothAutoScroll(bool animate)
    {
        return animate
            && smoothAutoScrollOnNewMessage
            && autoScrollTweenDuration > 0f;
    }

    private void QueueScrollToBottom()
    {
        QueueScrollToBottom(false);
    }

    private void QueueScrollToBottom(bool smooth)
    {
        if (scrollRect == null)
            return;

        StopScrollToBottomSequence();
        isAutoFollowingLatest = true;
        scrollToBottomSequence = StartCoroutine(smooth
            ? TweenScrollToBottomAfterLayout(autoScrollTweenDuration)
            : ScrollToBottomAfterLayout());
    }

    private IEnumerator ScrollToBottomAfterLayout()
    {
        ScrollToBottomNow();
        yield return null;
        ScrollToBottomNow();
        isAutoFollowingLatest = false;
        scrollToBottomSequence = null;
    }

    private void ScrollToBottomNow()
    {
        if (scrollRect == null)
            return;

        Canvas.ForceUpdateCanvases();

        if (scrollRect.content != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);

        scrollRect.verticalNormalizedPosition = 0f;
        scrollRect.velocity = Vector2.zero;
    }

    private void TweenScrollToBottom()
    {
        if (scrollRect == null)
            return;

        StopScrollToBottomSequence();
        scrollToBottomSequence = StartCoroutine(TweenScrollToBottomAfterLayout(unreadScrollTweenDuration));
    }

    private IEnumerator TweenScrollToBottomAfterLayout(float tweenDuration)
    {
        Canvas.ForceUpdateCanvases();

        if (scrollRect.content != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);

        float startPosition = scrollRect.verticalNormalizedPosition;
        float duration = Mathf.Max(0f, tweenDuration);

        if (duration <= 0f || startPosition <= 0.0001f)
        {
            ScrollToBottomNow();
            isAutoFollowingLatest = false;
            scrollToBottomSequence = null;
            yield break;
        }

        DisableScrollInputForTween();

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EaseOut(t);
            scrollRect.verticalNormalizedPosition = Mathf.Lerp(startPosition, 0f, eased);
            scrollRect.velocity = Vector2.zero;
            yield return null;
        }

        scrollRect.verticalNormalizedPosition = 0f;
        scrollRect.velocity = Vector2.zero;
        RestoreScrollInputAfterTween();
        isAutoFollowingLatest = false;
        MarkUnreadReadAfterAutoScroll();
        scrollToBottomSequence = null;
    }

    private void MarkUnreadReadAfterAutoScroll()
    {
        if (!hasUnreadContactMessage || !IsScrolledToBottom())
            return;

        if (unreadManagedExternally)
            ManagedReadRequested?.Invoke();
        else
            MarkAllMessagesRead();
    }

    private void DisableScrollInputForTween()
    {
        if (scrollRect == null)
            return;

        isScrollTweening = true;
        scrollRectWasEnabledBeforeTween = scrollRect.enabled;
        scrollRect.velocity = Vector2.zero;
        scrollRect.enabled = false;
    }

    private void RestoreScrollInputAfterTween()
    {
        if (scrollRect == null)
            return;

        scrollRect.enabled = scrollRectWasEnabledBeforeTween;
        scrollRect.velocity = Vector2.zero;
        isScrollTweening = false;
    }

    private void StopScrollToBottomSequence()
    {
        if (scrollToBottomSequence != null)
        {
            StopCoroutine(scrollToBottomSequence);
            scrollToBottomSequence = null;
        }

        isAutoFollowingLatest = false;

        if (isScrollTweening)
            RestoreScrollInputAfterTween();
    }

    private GameObject GetMessagePrefab(ChatLine line)
    {
        if (line.Speaker == ChatSpeaker.Player && playerMessagePrefab != null)
            return playerMessagePrefab;

        return contactMessagePrefab;
    }

    private bool ShouldSpawnFileMessageBox(ChatLine line)
    {
        return line != null
            && line.HasFileAttachment
            && attachmentFileBoxPrefab != null;
    }

    private void SpawnAttachmentFileBoxMessage(ChatLine line, bool animate, bool shouldStickToBottom)
    {
        bool alreadyCompleted = IsAttachmentCompleted(line);
        GameObject fileBoxObject = Instantiate(attachmentFileBoxPrefab, messageGroup);
        fileBoxObject.SetActive(true);

        ChatAttachmentFileBox fileBox = fileBoxObject.GetComponent<ChatAttachmentFileBox>();

        if (fileBox == null)
            fileBox = fileBoxObject.AddComponent<ChatAttachmentFileBox>();

        fileBox.Setup(GetAttachmentLabel(line), alreadyCompleted, () =>
        {
            bool completed = CompleteAttachment(line);

            if (completed)
                RefreshMessageGroupLayout();

            return completed;
        }, () =>
        {
            OpenCompletedAttachment(line);
        });

        spawnedMessages.Add(fileBoxObject);
        RefreshMessageGroupLayout();

        if (shouldStickToBottom)
            QueueScrollToBottom(ShouldSmoothAutoScroll(animate));

        if (animate)
            PlayMessageEntranceTween(fileBoxObject, line.Speaker);
    }

    private void RefreshMessageGroupLayout()
    {
        if (messageGroup is RectTransform messageGroupRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(messageGroupRect);
    }

    private void SetupAttachmentMessage(GameObject message, ChatLine line)
    {
        TMP_Text textComponent = message.GetComponentInChildren<TMP_Text>(true);

        if (textComponent == null)
        {
            SetMessageText(message, line);
            return;
        }

        bool isFileAttachment = line.HasFileAttachment;
        bool alreadyCompleted = isFileAttachment && IsAttachmentCompleted(line);

        textComponent.richText = true;
        textComponent.raycastTarget = true;
        textComponent.text = BuildAttachmentText(line, alreadyCompleted);
        SelectableTMPText.Ensure(textComponent);

        ChatAttachmentLink linkHandler = textComponent.GetComponent<ChatAttachmentLink>();

        if (linkHandler == null)
            linkHandler = textComponent.gameObject.AddComponent<ChatAttachmentLink>();

        linkHandler.Setup(textComponent, _ =>
        {
            if (IsAttachmentCompleted(line) && IsDownloadAttachment(line))
            {
                OpenCompletedAttachment(line);
                return;
            }

            if (!CompleteAttachment(line))
                return;

            textComponent.text = BuildAttachmentText(line, true);
            linkHandler.SetEnabled(ShouldKeepAttachmentLinkEnabled(line));
            RefreshMessageLayout(message);
        });
        linkHandler.SetEnabled(!isFileAttachment || ShouldKeepAttachmentLinkEnabled(line));
    }

    private string GetAttachmentLabel(ChatLine line)
    {
        string label = line != null ? line.AttachmentDisplayLabel : string.Empty;
        return string.IsNullOrEmpty(label) ? attachmentDefaultLabel : label;
    }

    private string GetAttachmentBodyText(ChatLine line)
    {
        if (line == null || string.IsNullOrWhiteSpace(line.Text))
            return string.Empty;

        return line.Text
            .Replace("<link=\"install\"></link>", string.Empty)
            .Replace("<link=\"file\"></link>", string.Empty)
            .Replace("<link=\"copy\"></link>", string.Empty)
            .Trim();
    }

    private string BuildAttachmentText(ChatLine line, bool completed)
    {
        string label = GetAttachmentLabel(line);
        string body = GetAttachmentBodyText(line);
        string linkPart;

        if (line.HasFileAttachment && completed && !IsDownloadAttachment(line))
        {
            string installedHex = ColorUtility.ToHtmlStringRGB(attachmentInstalledColor);
            linkPart = $"<color=#{installedHex}>{label}{attachmentInstalledSuffix}</color>";
        }
        else
        {
            string linkHex = ColorUtility.ToHtmlStringRGB(completed ? attachmentInstalledColor : attachmentLinkColor);
            string underlineOpen = attachmentLinkUnderline ? "<u>" : string.Empty;
            string underlineClose = attachmentLinkUnderline ? "</u>" : string.Empty;
            string linkId = line.HasFileAttachment ? "file" : "copy";
            string suffix = line.HasFileAttachment && completed
                ? attachmentDownloadedSuffix
                : string.Empty;
            linkPart = $"<link=\"{linkId}\"><color=#{linkHex}>{underlineOpen}{label}{suffix}{underlineClose}</color></link>";
        }

        if (string.IsNullOrWhiteSpace(body))
            return linkPart;

        return body + linkPart;
    }

    private bool IsAttachmentCompleted(ChatLine line)
    {
        if (line == null || !line.HasFileAttachment)
            return false;

        if (IsDownloadAttachment(line))
            return OSDownloadRuntime.IsDownloaded(line.AttachmentFileNode);

        return IsAttachmentInstalled(ResolveAttachmentProgram(line));
    }

    private bool ShouldKeepAttachmentLinkEnabled(ChatLine line)
    {
        if (line == null || !line.HasFileAttachment)
            return true;

        return !IsAttachmentCompleted(line) || IsDownloadAttachment(line);
    }

    private bool CompleteAttachment(ChatLine line)
    {
        if (line == null || !line.HasFileAttachment)
            return false;

        if (IsDownloadAttachment(line))
            return DownloadAttachment(line.AttachmentFileNode);

        return InstallAttachment(ResolveAttachmentProgram(line));
    }

    private void OpenCompletedAttachment(ChatLine line)
    {
        if (line == null || !line.HasFileAttachment)
            return;

        if (IsDownloadAttachment(line))
        {
            OpenAttachmentFileNode(line.AttachmentFileNode);
            return;
        }

        OpenAttachmentProgram(ResolveAttachmentProgram(line));
    }

    private static bool IsDownloadAttachment(ChatLine line)
    {
        return line != null
            && line.HasFileAttachment
            && line.AttachmentFileNode != null
            && line.AttachmentFileNode is not OSProgramFileSO;
    }

    private static OSProgramDefinition ResolveAttachmentProgram(ChatLine line)
    {
        if (line == null)
            return null;

        if (line.AttachmentFileNode is OSProgramFileSO programFile && programFile.Program != null)
            return programFile.Program;

        return line.AttachmentProgram;
    }

    private string BuildOrgChartSubmissionText()
    {
        string label = string.IsNullOrWhiteSpace(orgChartSubmissionFileName)
            ? "조직도"
            : orgChartSubmissionFileName.Trim();
        string linkHex = ColorUtility.ToHtmlStringRGB(attachmentLinkColor);
        string underlineOpen = attachmentLinkUnderline ? "<u>" : string.Empty;
        string underlineClose = attachmentLinkUnderline ? "</u>" : string.Empty;

        return $"<link=\"orgchart\"><color=#{linkHex}>{underlineOpen}{label}{underlineClose}</color></link>";
    }

    private bool InstallAttachment(OSProgramDefinition program)
    {
        OSProgramIcon icon = OSProgramAttachmentAction.FindProgramIcon(program);

        if (icon == null)
        {
            Debug.LogWarning($"첨부파일이 설치할 프로그램 아이콘을 찾지 못함: {(program != null ? program.name : "null")}", this);
            return false;
        }

        icon.gameObject.SetActive(true);

        if (program != null && program.UsesAttachmentReceivedFlag)
            program.MarkAttachmentReceived();
        else
            icon.ShowAlert(attachmentCompletedAlert);

        return true;
    }

    private bool DownloadAttachment(OSFileNodeSO fileNode)
    {
        if (fileNode == null)
            return false;

        bool added = OSDownloadRuntime.Add(fileNode);
        bool downloaded = added || OSDownloadRuntime.IsDownloaded(fileNode);

        if (added && AlertManager.Instance != null && !string.IsNullOrWhiteSpace(attachmentCompletedAlert))
            AlertManager.Instance.ShowAlert(fileNode.Icon, attachmentCompletedAlert);

        return downloaded;
    }

    private void OpenAttachmentProgram(OSProgramDefinition program)
    {
        if (program == null)
            return;

        OSProgramManager manager = ResolveProgramManager();

        if (manager == null)
        {
            Debug.LogWarning($"첨부파일을 열 OSProgramManager를 찾지 못했습니다: {program.name}", this);
            return;
        }

        manager.OpenProgram(program);
    }

    private void OpenAttachmentFileNode(OSFileNodeSO fileNode)
    {
        if (fileNode == null)
            return;

        OSFileNodeOpener opener = GetComponentInParent<OSFileNodeOpener>();

        if (opener == null)
            opener = FindFirstObjectByType<OSFileNodeOpener>();

        if (opener == null)
        {
            Debug.LogWarning($"첨부파일을 열 OSFileNodeOpener를 찾지 못했습니다: {fileNode.name}", this);
            return;
        }

        opener.OpenNode(fileNode);
    }

    private void CopyAttachmentText(string value, RectTransform sourceMessage)
    {
        if (string.IsNullOrEmpty(value))
            return;

        GUIUtility.systemCopyBuffer = value;
        ShowCopyTextFeedback(sourceMessage);
    }

    private void ShowCopyTextFeedback(RectTransform sourceMessage)
    {
        if (copyTextPrefab == null)
            return;

        RectTransform parent = copyTextRoot != null ? copyTextRoot : transform as RectTransform;
        GameObject feedback = Instantiate(copyTextPrefab, parent);
        feedback.SetActive(true);
        feedback.transform.SetAsLastSibling();

        RectTransform feedbackRect = feedback.transform as RectTransform;
        if (feedbackRect == null)
        {
            Destroy(feedback);
            return;
        }

        if (IsRussianLocale())
        {
            TMP_Text feedbackText = feedback.GetComponentInChildren<TMP_Text>(true);
            if (feedbackText != null)
                feedbackText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        if (sourceMessage != null)
        {
            Vector3[] worldCorners = new Vector3[4];
            sourceMessage.GetWorldCorners(worldCorners);
            feedbackRect.position = Vector3.Lerp(worldCorners[2], worldCorners[3], 0.5f);
            feedbackRect.anchoredPosition += Vector2.right * copyTextHorizontalOffset;
        }

        CanvasGroup canvasGroup = feedback.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = feedback.AddComponent<CanvasGroup>();

        canvasGroup.alpha = 1f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        StartCoroutine(PlayCopyTextFeedback(feedbackRect, canvasGroup));
    }

    private IEnumerator PlayCopyTextFeedback(RectTransform feedback, CanvasGroup canvasGroup)
    {
        Vector2 startPosition = feedback.anchoredPosition;
        Vector2 targetPosition = startPosition + Vector2.up * copyTextFloatDistance;
        float duration = Mathf.Max(0f, copyTextDuration);

        if (duration <= 0f)
        {
            Destroy(feedback.gameObject);
            yield break;
        }

        const int stepCount = 5;
        float stepDelay = duration / stepCount;

        for (int step = 1; step <= stepCount && feedback != null; step++)
        {
            yield return new WaitForSecondsRealtime(stepDelay);

            if (feedback == null)
                yield break;

            float t = step / (float)stepCount;
            float eased = EaseOut(t);
            feedback.anchoredPosition = Vector2.LerpUnclamped(startPosition, targetPosition, eased);
            canvasGroup.alpha = 1f - t;
        }

        if (feedback != null)
            Destroy(feedback.gameObject);
    }

    private static bool IsAttachmentInstalled(OSProgramDefinition program)
    {
        OSProgramIcon icon = OSProgramAttachmentAction.FindProgramIcon(program);
        return icon != null
            && icon.gameObject.activeSelf
            && (program == null || program.IsAttachmentReceived);
    }

    private void SetMessageText(GameObject message, string text)
    {
        TMP_Text messageText = message.GetComponentInChildren<TMP_Text>(true);

        if (messageText != null)
        {
            messageText.richText = true;
            messageText.text = StyleCopyTextLinks(text);
            SelectableTMPText.Ensure(messageText);
            SetupCopyTextLinks(messageText);
        }
    }

    private void SetMessageText(GameObject message, ChatLine line)
    {
        TMP_Text messageText = message.GetComponentInChildren<TMP_Text>(true);

        if (messageText == null)
            return;

        messageText.richText = true;
        messageText.text = line != null && line.IsOrgChartSubmission
            ? BuildOrgChartSubmissionText()
            : line != null ? StyleCopyTextLinks(line.Text) : string.Empty;
        SelectableTMPText.Ensure(messageText);

        if (line != null && line.IsOrgChartSubmission)
            SetupOrgChartSubmissionLink(messageText);
        else
            SetupCopyTextLinks(messageText);
    }

    private void SetupCopyTextLinks(TMP_Text textComponent)
    {
        if (textComponent == null)
            return;

        textComponent.raycastTarget = true;

        ChatAttachmentLink linkHandler = textComponent.GetComponent<ChatAttachmentLink>();

        if (linkHandler == null)
            linkHandler = textComponent.gameObject.AddComponent<ChatAttachmentLink>();

        linkHandler.Setup(textComponent, linkId =>
        {
            if (!TryGetCopyLinkText(linkId, out string copyText))
                return;

            CopyAttachmentText(copyText, textComponent.rectTransform.parent as RectTransform);
        });
    }

    private string StyleCopyTextLinks(string text)
    {
        if (string.IsNullOrEmpty(text)
            || text.IndexOf("<link", StringComparison.OrdinalIgnoreCase) < 0
            || text.IndexOf("copy:", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return text ?? string.Empty;
        }

        return Regex.Replace(
            text,
            "(<link\\s*=\\s*\"copy:[^\"]*\"\\s*>)(.*?)(</link>)",
            match =>
            {
                string label = match.Groups[2].Value;
                if (label.IndexOf("<color", StringComparison.OrdinalIgnoreCase) >= 0
                    || label.IndexOf("<u>", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return match.Value;
                }

                string linkHex = ColorUtility.ToHtmlStringRGB(attachmentLinkColor);
                string underlineOpen = attachmentLinkUnderline ? "<u>" : string.Empty;
                string underlineClose = attachmentLinkUnderline ? "</u>" : string.Empty;
                return $"{match.Groups[1].Value}<color=#{linkHex}>{underlineOpen}{label}{underlineClose}</color>{match.Groups[3].Value}";
            },
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
    }

    private static bool TryGetCopyLinkText(string linkId, out string copyText)
    {
        const string Prefix = "copy:";
        copyText = string.Empty;

        if (string.IsNullOrEmpty(linkId) || !linkId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        copyText = Uri.UnescapeDataString(linkId.Substring(Prefix.Length));
        return !string.IsNullOrEmpty(copyText);
    }

    private void SetupOrgChartSubmissionLink(TMP_Text textComponent)
    {
        if (textComponent == null)
            return;

        textComponent.raycastTarget = true;

        ChatAttachmentLink linkHandler = textComponent.GetComponent<ChatAttachmentLink>();

        if (linkHandler == null)
            linkHandler = textComponent.gameObject.AddComponent<ChatAttachmentLink>();

        linkHandler.Setup(textComponent, linkId =>
        {
            if (linkId == "orgchart")
                OpenOrgChartSubmissionProgram();
        });
    }

    private void OpenOrgChartSubmissionProgram()
    {
        OSProgramDefinition program = ResolveOrgChartSubmissionProgram();

        if (program == null)
        {
            Debug.LogWarning("조직도 첨부 링크가 열 ProgramDiagram을 찾지 못했습니다.", this);
            return;
        }

        OSProgramManager manager = ResolveProgramManager();

        if (manager == null)
        {
            Debug.LogWarning("조직도 첨부 링크가 OSProgramManager를 찾지 못했습니다.", this);
            return;
        }

        manager.OpenProgram(program);
    }

    private OSProgramDefinition ResolveOrgChartSubmissionProgram()
    {
        if (orgChartSubmissionProgram != null)
            return orgChartSubmissionProgram;

        OSProgramIcon icon = FindOrgChartSubmissionIcon();

        if (icon == null)
            return null;

        icon.gameObject.SetActive(true);
        orgChartSubmissionProgram = icon.Program;
        return orgChartSubmissionProgram;
    }

    private static OSProgramIcon FindOrgChartSubmissionIcon()
    {
#if UNITY_2023_1_OR_NEWER
        OSProgramIcon[] icons = FindObjectsByType<OSProgramIcon>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        OSProgramIcon[] icons = FindObjectsOfType<OSProgramIcon>(true);
#endif

        for (int i = 0; i < icons.Length; i++)
        {
            OSProgramIcon icon = icons[i];

            if (icon != null && icon.Program != null && icon.Program.IsOrgChartSubmissionProgram)
                return icon;
        }

        return null;
    }

    private void ClearMessages()
    {
        ClearMessages(true);
    }

    private void ClearMessages(bool markMessagesRead)
    {
        for (int i = 0; i < spawnedMessages.Count; i++)
        {
            if (spawnedMessages[i] != null)
                Destroy(spawnedMessages[i]);
        }

        spawnedMessages.Clear();

        if (markMessagesRead)
            MarkAllMessagesRead();
    }

    private void RebuildFromController()
    {
        HideContactTyping();
        ClearMessages();
        ClearChoices();

        if (controller == null)
            return;

        RefreshConversationTitle(controller.CurrentScenario);

        IReadOnlyList<ChatTranscriptEntry> entries = controller.TranscriptEntries;

        if (entries.Count > 0)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] == null)
                    continue;

                if (entries[i].IsPictures)
                    SpawnPictureMessage(entries[i].Pictures.Pictures, entries[i].Pictures.Speaker, false, IsScrolledToBottom());
                else
                    SpawnMessage(entries[i].Line, false);
            }
        }
        else
        {
            IReadOnlyList<ChatLineSnapshot> transcript = controller.Transcript;

            for (int i = 0; i < transcript.Count; i++)
                SpawnMessage(transcript[i], false);
        }

        if (controller.IsWaitingForChoice && (controller.CurrentBranch != null || controller.CurrentChoices.Count > 0))
            ShowChoices(controller.CurrentChoices, false);
        else if (controller.IsContactTyping)
            ShowContactTyping();

        MarkAllMessagesRead();
    }

    private void HandleSelectedLocaleChanged(Locale locale)
    {
        if (!isActiveAndEnabled)
            return;

        RefreshActiveContactPresentation();
        RebuildLocalizedContentPreservingState();
    }

    private void RefreshActiveContactPresentation()
    {
        if (conversationTitleText != null && activeContactProfile != null)
            conversationTitleText.text = activeContactProfile.DisplayName;

        if (!contactTypingVisible)
            return;

        contactTypingBaseText = BuildContactTypingBaseText();
        ApplyContactTypingText();
    }

    private void RebuildLocalizedContentPreservingState()
    {
        bool wasAtBottom = IsScrolledToBottom();
        float previousScrollPosition = scrollRect != null
            ? scrollRect.verticalNormalizedPosition
            : 0f;

        StopLocalizedRebuildRestoreSequence();
        StopScrollToBottomSequence();
        suppressScrollReadEvents = true;

        ClearMessages(false);
        ClearChoices();

        if (controller != null)
        {
            IReadOnlyList<ChatTranscriptEntry> entries = controller.TranscriptEntries;

            if (entries.Count > 0)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    ChatTranscriptEntry entry = entries[i];
                    if (entry == null)
                        continue;

                    if (entry.IsPictures)
                    {
                        SpawnPictureMessage(
                            entry.Pictures.Pictures,
                            entry.Pictures.Speaker,
                            false,
                            false);
                    }
                    else
                    {
                        SpawnMessage(entry.Line, false, false);
                    }
                }
            }
            else
            {
                IReadOnlyList<ChatLineSnapshot> transcript = controller.Transcript;

                for (int i = 0; i < transcript.Count; i++)
                    SpawnMessage(transcript[i], false, false);
            }

            if (controller.IsWaitingForChoice
                && (controller.CurrentBranch != null || controller.CurrentChoices.Count > 0))
            {
                // Locale changes intentionally discard partially typed scripted input.
                ShowChoices(controller.CurrentChoices, false);
            }
        }

        RefreshLocalizedUnreadPreview();
        localizedRebuildRestoreSequence = StartCoroutine(
            RestoreScrollAfterLocalizedRebuild(previousScrollPosition, wasAtBottom));
    }

    private IEnumerator RestoreScrollAfterLocalizedRebuild(float previousPosition, bool wasAtBottom)
    {
        // Destroyed message objects and the scripted-input panel both settle after layout.
        yield return null;

        while (scriptedInputResizeSequence != null)
            yield return null;

        Canvas.ForceUpdateCanvases();

        if (scrollRect != null)
        {
            if (scrollRect.content != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);

            scrollRect.verticalNormalizedPosition = wasAtBottom
                ? 0f
                : Mathf.Clamp01(previousPosition);
            scrollRect.velocity = Vector2.zero;
        }

        suppressScrollReadEvents = false;
        localizedRebuildRestoreSequence = null;
    }

    private void StopLocalizedRebuildRestoreSequence()
    {
        if (localizedRebuildRestoreSequence == null)
            return;

        StopCoroutine(localizedRebuildRestoreSequence);
        localizedRebuildRestoreSequence = null;
    }

    private void RefreshLocalizedUnreadPreview()
    {
        if (unreadManagedExternally || !hasUnreadContactMessage || controller == null)
            return;

        IReadOnlyList<ChatTranscriptEntry> entries = controller.TranscriptEntries;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            ChatTranscriptEntry entry = entries[i];
            if (entry == null)
                continue;

            if (entry.IsPictures)
            {
                if (entry.Pictures.Speaker != ChatSpeaker.Contact)
                    continue;

                latestUnreadContactMessageText = picturePreviewText;
                if (unreadMessageIndicator != null)
                    unreadMessageIndicator.Show(picturePreviewText);
                return;
            }

            if (entry.Line == null)
                continue;

            ChatLine line = entry.Line;
            if (line.Speaker != ChatSpeaker.Contact)
                continue;

            string preview = line.MessageKind == ChatMessageKind.Photo
                ? picturePreviewText
                : !string.IsNullOrWhiteSpace(line.Text)
                    ? line.Text
                    : line.AttachmentDisplayLabel;

            if (string.IsNullOrWhiteSpace(preview))
                continue;

            latestUnreadContactMessageText = preview;
            if (unreadMessageIndicator != null)
                unreadMessageIndicator.Show(preview);
            return;
        }
    }

    private void CacheUnreadMessageIndicator()
    {
        if (unreadMessageIndicator != null)
            return;

        Transform root = FindChildByName(transform, "NotReadMessage");

        if (root == null)
            return;

        unreadMessageIndicator = root.GetComponent<ChatUnreadMessageIndicator>();

        if (unreadMessageIndicator == null)
            unreadMessageIndicator = root.gameObject.AddComponent<ChatUnreadMessageIndicator>();
    }

    private void CachePictureSelecterButton()
    {
        if (pictureSelecterButton != null)
            return;

        Transform root = FindChildByName(transform, "PictureSelecter");

        if (root != null)
            pictureSelecterButton = root.GetComponent<Button>();
    }

    private void CacheContactTypingText()
    {
        if (contactTypingText == null)
        {
            Transform root = FindChildByName(transform, contactTypingTextObjectName);

            if (root != null)
                contactTypingText = root.GetComponent<TMP_Text>();
        }

        if (contactTypingRoot == null && contactTypingText != null)
            contactTypingRoot = contactTypingText.gameObject;

        if (conversationTitleText == null)
        {
            Transform root = FindChildByName(transform, conversationTitleObjectName);

            if (root != null)
                conversationTitleText = root.GetComponent<TMP_Text>();
        }
    }

    private void CachePlayerTypingText()
    {
        if (playerTypingText == null)
        {
            Transform root = FindChildByName(transform, playerTypingTextObjectName);

            if (root != null)
                playerTypingText = root.GetComponent<TMP_Text>();
        }

        if (playerTypingRoot == null && playerTypingText != null)
            playerTypingRoot = playerTypingText.gameObject;
    }

    private void RefreshConversationTitle(ChatScenarioSO scenario)
    {
        CacheContactTypingText();

        activeContactProfile = scenario != null ? scenario.Contact : null;
        string contactName = activeContactProfile != null
            ? activeContactProfile.DisplayName
            : string.Empty;
        if (conversationTitleText != null && !string.IsNullOrWhiteSpace(contactName))
            conversationTitleText.text = contactName.Trim();
    }

    private void ShowContactTyping()
    {
        CacheContactTypingText();

        if (contactTypingText == null)
            return;

        contactTypingVisible = true;
        contactTypingDotTimer = 0f;
        contactTypingDotCount = 3;
        contactTypingBaseText = BuildContactTypingBaseText();
        ApplyContactTypingText();

        if (contactTypingRoot != null)
            contactTypingRoot.SetActive(true);
    }

    private void ScheduleContactTyping(float duration)
    {
        HideContactTyping();

        float startDelay = GetRandomContactTypingStartDelay();

        if (duration > 0f && startDelay >= duration)
            return;

        if (startDelay <= 0f)
        {
            ShowContactTyping();
            return;
        }

        contactTypingDelaySequence = StartCoroutine(ShowContactTypingAfterDelay(startDelay));
    }

    private IEnumerator ShowContactTypingAfterDelay(float delay)
    {
        float remaining = Mathf.Max(0f, delay);

        while (remaining > 0f)
        {
            remaining -= Time.deltaTime;
            yield return null;
        }

        contactTypingDelaySequence = null;
        ShowContactTyping();
    }

    private float GetRandomContactTypingStartDelay()
    {
        float min = Mathf.Max(0f, Mathf.Min(contactTypingStartDelayMin, contactTypingStartDelayMax));
        float max = Mathf.Max(0f, Mathf.Max(contactTypingStartDelayMin, contactTypingStartDelayMax));

        if (Mathf.Approximately(min, max))
            return min;

        return UnityEngine.Random.Range(min, max);
    }

    private void HideContactTyping()
    {
        StopContactTypingDelay();
        contactTypingVisible = false;
        contactTypingDotTimer = 0f;

        if (contactTypingRoot == null && contactTypingText != null)
            contactTypingRoot = contactTypingText.gameObject;

        if (contactTypingRoot != null)
            contactTypingRoot.SetActive(false);
    }

    private void StopContactTypingDelay()
    {
        if (contactTypingDelaySequence == null)
            return;

        StopCoroutine(contactTypingDelaySequence);
        contactTypingDelaySequence = null;
    }

    private string BuildContactTypingBaseText()
    {
        string contactName = conversationTitleText != null
            ? GetConversationTitleText()
            : string.Empty;

        if (string.IsNullOrWhiteSpace(contactName))
            contactName = contactTypingFallbackName;

        contactName = contactName.Trim();
        string format = ResolveContactTypingFormat();

        try
        {
            return string.Format(format, contactName);
        }
        catch (FormatException)
        {
            return string.Format("{0}님이 입력 중입니다", contactName);
        }
    }

    private string ResolveContactTypingFormat()
    {
        string fallback = string.IsNullOrWhiteSpace(contactTypingFormatFallback)
            ? "{0}님이 입력 중입니다"
            : contactTypingFormatFallback;
        LocalizedString localizedFormat = activeContactProfile != null
            ? activeContactProfile.ContactTypingFormat
            : null;

        if (localizedFormat == null || localizedFormat.IsEmpty)
            return fallback;

        try
        {
            string resolved = localizedFormat.GetLocalizedString();
            return string.IsNullOrWhiteSpace(resolved) ? fallback : resolved;
        }
        catch
        {
            return fallback;
        }
    }

    private string GetConversationTitleText()
    {
        if (conversationTitleText == null)
            return string.Empty;

        string parsed = conversationTitleText.GetParsedText();
        return string.IsNullOrWhiteSpace(parsed)
            ? conversationTitleText.text
            : parsed;
    }

    private void UpdateContactTypingDots()
    {
        if (!contactTypingVisible || contactTypingText == null)
            return;

        float interval = Mathf.Max(0.05f, contactTypingDotInterval);
        contactTypingDotTimer += Time.deltaTime;

        if (contactTypingDotTimer < interval)
            return;

        contactTypingDotTimer = 0f;
        contactTypingDotCount = contactTypingDotCount >= 3 ? 1 : contactTypingDotCount + 1;
        ApplyContactTypingText();
    }

    private void ApplyContactTypingText()
    {
        if (contactTypingText == null)
            return;

        contactTypingText.text = contactTypingBaseText + new string('.', Mathf.Clamp(contactTypingDotCount, 1, 3));
    }

    private void ShowPlayerTyping()
    {
        CachePlayerTypingText();

        if (playerTypingText == null)
            return;

        playerTypingVisible = true;
        playerTypingBaseText = ResolvePlayerTypingText();
        ApplyPlayerTypingText();

        if (playerTypingRoot != null)
            playerTypingRoot.SetActive(true);
    }

    private void HidePlayerTyping()
    {
        playerTypingVisible = false;

        if (playerTypingRoot == null && playerTypingText != null)
            playerTypingRoot = playerTypingText.gameObject;

        if (playerTypingRoot != null)
            playerTypingRoot.SetActive(false);
    }

    private void ApplyPlayerTypingText()
    {
        if (playerTypingText == null)
            return;

        playerTypingText.text = playerTypingBaseText + "...";
    }

    private string ResolvePlayerTypingText()
    {
        EnsurePlayerTypingLocalizedString();

        try
        {
            string localizedText = defaultPlayerTypingText.GetLocalizedString();
            if (!string.IsNullOrWhiteSpace(localizedText))
                return localizedText.TrimEnd('.');
        }
        catch
        {
            // The fallback keeps the indicator usable while localization initializes.
        }

        string fallback = string.IsNullOrWhiteSpace(playerTypingFallback)
            ? "내 답장 작성 중"
            : playerTypingFallback;
        return fallback.TrimEnd('.');
    }

    private void EnsurePlayerTypingLocalizedString()
    {
        defaultPlayerTypingText ??=
            new LocalizedString(ProgramChatTableGuid, PlayerTypingTextKey);
    }

    private void RegisterPlayerTypingLocalization()
    {
        EnsurePlayerTypingLocalizedString();
        defaultPlayerTypingText.StringChanged -= HandlePlayerTypingLocalizedStringChanged;
        defaultPlayerTypingText.StringChanged += HandlePlayerTypingLocalizedStringChanged;
    }

    private void UnregisterPlayerTypingLocalization()
    {
        if (defaultPlayerTypingText == null)
            return;

        defaultPlayerTypingText.StringChanged -= HandlePlayerTypingLocalizedStringChanged;
    }

    private void HandlePlayerTypingLocalizedStringChanged(string localizedText)
    {
        string fallback = string.IsNullOrWhiteSpace(playerTypingFallback)
            ? "내 답장 작성 중"
            : playerTypingFallback;
        playerTypingBaseText = string.IsNullOrWhiteSpace(localizedText)
            ? fallback.TrimEnd('.')
            : localizedText.TrimEnd('.');

        if (playerTypingVisible)
            ApplyPlayerTypingText();
    }

    private void EnsureScriptedInputLabelLocalizedStrings()
    {
        defaultScriptedInputTypingLabel ??=
            new LocalizedString(ProgramChatTableGuid, ScriptedInputTypingLabelKey);
        defaultScriptedInputReadyLabel ??=
            new LocalizedString(ProgramChatTableGuid, ScriptedInputReadyLabelKey);
    }

    private void RegisterScriptedInputLabelLocalization()
    {
        EnsureScriptedInputLabelLocalizedStrings();
        defaultScriptedInputTypingLabel.StringChanged -= HandleScriptedInputTypingLabelChanged;
        defaultScriptedInputTypingLabel.StringChanged += HandleScriptedInputTypingLabelChanged;
        defaultScriptedInputReadyLabel.StringChanged -= HandleScriptedInputReadyLabelChanged;
        defaultScriptedInputReadyLabel.StringChanged += HandleScriptedInputReadyLabelChanged;
    }

    private void UnregisterScriptedInputLabelLocalization()
    {
        if (defaultScriptedInputTypingLabel != null)
            defaultScriptedInputTypingLabel.StringChanged -= HandleScriptedInputTypingLabelChanged;

        if (defaultScriptedInputReadyLabel != null)
            defaultScriptedInputReadyLabel.StringChanged -= HandleScriptedInputReadyLabelChanged;
    }

    private void HandleScriptedInputTypingLabelChanged(string localizedText)
    {
        localizedScriptedInputTypingLabel = localizedText ?? string.Empty;
        UpdateScriptedInputStateText(IsScriptedInputReadyToSubmit());
    }

    private void HandleScriptedInputReadyLabelChanged(string localizedText)
    {
        localizedScriptedInputReadyLabel = localizedText ?? string.Empty;
        UpdateScriptedInputStateText(IsScriptedInputReadyToSubmit());
    }

    private void EnsureScriptedInput()
    {
        CacheScriptedInputButton();

        if (scriptedInputButton != null)
        {
            if (scriptedInputButton.targetGraphic == null)
                scriptedInputButton.targetGraphic = scriptedInputButton.GetComponent<Graphic>();

            scriptedInputButton.onClick.RemoveListener(HandleScriptedInputClicked);
            scriptedInputButton.onClick.AddListener(HandleScriptedInputClicked);
        }

        if (scriptedInputRoot == null)
        {
            if (scriptedInputFieldRect != null)
            {
                scriptedInputRoot = scriptedInputFieldRect.gameObject;
            }
            else
            {
                Transform root = FindChildByName(transform, "ScriptedTypingInput");
                scriptedInputRoot = root != null
                    ? root.gameObject
                    : ResolveScriptedInputRoot(scriptedInputText);
            }
        }

        if (scriptedInputStateText == null && scriptedInputRoot != null)
        {
            Transform stateTextRoot = FindChildByName(scriptedInputRoot.transform, "EnterText");

            if (stateTextRoot != null)
                scriptedInputStateText = stateTextRoot.GetComponent<TMP_Text>();
        }

        CacheScriptedInputFieldAppearance();
        SetScriptedInputRootVisible(true);
        EnsureTextAnswerInputField();

        CacheScriptedInputResizeRects();
        SetScriptedInputActive(scriptedInputActive);
    }

    private void CacheScriptedInputButton()
    {
        if (scriptedInputButton == null)
        {
            Transform buttonRoot = FindChildByName(transform, "SendButton");
            if (buttonRoot != null)
                scriptedInputButton = buttonRoot.GetComponent<Button>();
        }

        if (scriptedInputButtonImage == null && scriptedInputButton != null)
            scriptedInputButtonImage = scriptedInputButton.GetComponent<Image>();
    }

    private void CacheScriptedInputFieldAppearance()
    {
        if (scriptedInputFieldImage == null)
        {
            GameObject fieldRoot = scriptedInputFieldRect != null
                ? scriptedInputFieldRect.gameObject
                : scriptedInputRoot;

            if (fieldRoot != null)
                scriptedInputFieldImage = fieldRoot.GetComponent<Image>();
        }

        if (scriptedInputFieldImage == null || scriptedInputFieldColorsInitialized)
            return;

        scriptedInputIdleColor = scriptedInputFieldImage.color;
        scriptedInputPlayerColor = ResolvePlayerMessageBackgroundColor();
        scriptedInputFieldColorsInitialized = true;
    }

    private Color ResolvePlayerMessageBackgroundColor()
    {
        if (playerMessagePrefab != null)
        {
            Image[] playerMessageImages = playerMessagePrefab.GetComponentsInChildren<Image>(true);

            for (int i = 0; i < playerMessageImages.Length; i++)
            {
                Image candidate = playerMessageImages[i];
                if (candidate != null && candidate.gameObject.name == "Message")
                    return candidate.color;
            }
        }

        return scriptedInputPlayerColorFallback;
    }

    private void ApplyScriptedInputFieldColor()
    {
        CacheScriptedInputFieldAppearance();

        if (scriptedInputFieldImage == null)
            return;

        scriptedInputFieldImage.color = scriptedInputActive
            ? scriptedInputPlayerColor
            : scriptedInputIdleColor;
    }

    private GameObject ResolveScriptedInputRoot(TMP_Text inputText)
    {
        if (inputText == null)
            return null;

        Transform current = inputText.transform;

        while (current != null)
        {
            if (current.name == "ScriptedInputField" || current.name == "ScriptedTypingInput")
                return current.gameObject;

            current = current.parent;
        }

        return inputText.gameObject;
    }

    private void EnsureTextAnswerInputField()
    {
        GameObject fieldRoot = scriptedInputFieldRect != null
            ? scriptedInputFieldRect.gameObject
            : scriptedInputRoot;

        if (fieldRoot == null)
            return;

        if (scriptedTextAnswerInputField == null)
            scriptedTextAnswerInputField = fieldRoot.GetComponent<TMP_InputField>();

        if (scriptedTextAnswerInputField == null)
        {
            scriptedTextAnswerInputField = fieldRoot.AddComponent<TMP_InputField>();
            scriptedTextAnswerInputField.transition = Selectable.Transition.None;
        }

        TMP_Text hiddenText = scriptedTextAnswerInputField.textComponent;
        if (hiddenText == null || hiddenText == scriptedInputText)
            hiddenText = EnsureHiddenTextAnswerInputText();

        if (hiddenText != null)
        {
            hiddenText.raycastTarget = false;
            hiddenText.color = new Color(0f, 0f, 0f, 0f);
            scriptedTextAnswerInputField.textComponent = hiddenText;

            if (hiddenText.transform.parent is RectTransform hiddenViewport)
                scriptedTextAnswerInputField.textViewport = hiddenViewport;
        }
        else if (scriptedInputFieldRect != null)
        {
            scriptedTextAnswerInputField.textViewport = scriptedInputFieldRect;
        }

        if (scriptedTextAnswerInputField.targetGraphic == null)
            scriptedTextAnswerInputField.targetGraphic = fieldRoot.GetComponent<Graphic>();

        scriptedTextAnswerInputField.lineType = TMP_InputField.LineType.SingleLine;
        scriptedTextAnswerInputField.contentType = TMP_InputField.ContentType.Standard;
        scriptedTextAnswerInputField.inputType = TMP_InputField.InputType.Standard;
        scriptedTextAnswerInputField.characterValidation = TMP_InputField.CharacterValidation.None;
        scriptedTextAnswerInputField.caretWidth = 0;
        scriptedTextAnswerInputField.customCaretColor = true;
        scriptedTextAnswerInputField.caretColor = new Color(0f, 0f, 0f, 0f);
        scriptedTextAnswerInputField.selectionColor = new Color(0f, 0f, 0f, 0f);
        TMPInputFieldImeSupport.Ensure(scriptedTextAnswerInputField);

        scriptedTextAnswerInputField.onValueChanged.RemoveListener(HandleTextAnswerInputFieldChanged);
        scriptedTextAnswerInputField.onValueChanged.AddListener(HandleTextAnswerInputFieldChanged);
        scriptedTextAnswerInputField.onSubmit.RemoveListener(HandleTextAnswerInputFieldSubmitted);
        scriptedTextAnswerInputField.onSubmit.AddListener(HandleTextAnswerInputFieldSubmitted);

        SetTextAnswerInputFieldActive(
            scriptedInputActive
            && scriptedInputMode == ScriptedInputMode.TextAnswer
            && scriptedTextAnswer != null);
    }

    private TMP_Text EnsureHiddenTextAnswerInputText()
    {
        Transform parent = scriptedInputText != null && scriptedInputText.transform.parent != null
            ? scriptedInputText.transform.parent
            : scriptedInputFieldRect;

        if (parent == null)
            return null;

        Transform existing = FindChildByName(parent, "ScriptedInputIMEText");
        TMP_Text hiddenText = existing != null ? existing.GetComponent<TMP_Text>() : null;

        if (hiddenText == null)
        {
            GameObject hiddenObject = new GameObject(
                "ScriptedInputIMEText",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            hiddenObject.transform.SetParent(parent, false);
            hiddenText = hiddenObject.GetComponent<TextMeshProUGUI>();
        }

        if (hiddenText.transform is RectTransform hiddenRect)
        {
            hiddenRect.anchorMin = Vector2.zero;
            hiddenRect.anchorMax = Vector2.one;
            hiddenRect.offsetMin = Vector2.zero;
            hiddenRect.offsetMax = Vector2.zero;
            hiddenRect.pivot = new Vector2(0.5f, 0.5f);
        }

        if (scriptedInputText != null)
        {
            hiddenText.font = scriptedInputText.font;
            hiddenText.fontSize = scriptedInputText.fontSize;
            hiddenText.fontStyle = scriptedInputText.fontStyle;
            hiddenText.alignment = scriptedInputText.alignment;
            hiddenText.textWrappingMode = scriptedInputText.textWrappingMode;
            hiddenText.overflowMode = scriptedInputText.overflowMode;
        }

        hiddenText.text = string.Empty;
        hiddenText.color = new Color(0f, 0f, 0f, 0f);
        hiddenText.raycastTarget = false;
        hiddenText.gameObject.SetActive(true);
        return hiddenText;
    }

    private void HandleTextAnswerInputFieldChanged(string value)
    {
        if (suppressTextAnswerInputEvent
            || scriptedInputMode != ScriptedInputMode.TextAnswer
            || scriptedTextAnswer == null)
        {
            return;
        }

        if (textAnswerAutoTypeSequence != null)
        {
            scriptedCompositionText = string.Empty;
            SyncTextAnswerInputFieldText(scriptedDisplayedText);
            RefreshScriptedInputText(true);
            return;
        }

        // The value-change callback contains committed text only. Clearing the
        // preview here prevents a just-committed Hangul syllable from being
        // drawn twice for a frame.
        scriptedCompositionText = string.Empty;
        SetScriptedInputText(value ?? string.Empty);
        UpdateScriptedInputState();
    }

    private void HandleTextAnswerInputFieldSubmitted(string value)
    {
        // When the final Hangul syllable is still composing, the first Enter
        // should commit it and submit the completed answer rather than asking
        // the player to press Enter a second time.
        if (HasActiveTextAnswerComposition())
        {
            pendingTextAnswerSubmitAfterComposition = true;
            pendingTextAnswerSubmitFrame = Time.frameCount;
            return;
        }

        SubmitTextAnswerFromEnter();
    }

    private bool HasActiveTextAnswerComposition()
    {
        return scriptedInputActive
            && scriptedInputMode == ScriptedInputMode.TextAnswer
            && scriptedTextAnswerInputField != null
            && scriptedTextAnswerInputField.isFocused
            && !string.IsNullOrEmpty(Input.compositionString);
    }

    private void UpdateTextAnswerCompositionPreview()
    {
        string nextComposition = HasActiveTextAnswerComposition()
            ? Input.compositionString
            : string.Empty;

        if (string.Equals(scriptedCompositionText, nextComposition, StringComparison.Ordinal))
            return;

        scriptedCompositionText = nextComposition;
        RefreshScriptedInputText(true);
    }

    private void TrySubmitTextAnswerAfterComposition()
    {
        if (!pendingTextAnswerSubmitAfterComposition)
            return;

        if (!scriptedInputActive || scriptedInputMode != ScriptedInputMode.TextAnswer)
        {
            ClearPendingTextAnswerSubmit();
            return;
        }

        // Wait at least one frame so TMP can write the committed composition to
        // its text value and invoke HandleTextAnswerInputFieldChanged first.
        if (Time.frameCount <= pendingTextAnswerSubmitFrame || HasActiveTextAnswerComposition())
            return;

        ClearPendingTextAnswerSubmit();
        SubmitTextAnswerFromEnter();
    }

    private void SubmitTextAnswerFromEnter()
    {
        if (textAnswerAutoTypeSequence != null)
            return;

        if (!HasTextAnswerSubmitCandidate())
        {
            // A wrong answer is intentionally silent, but it should not remain
            // in the field after Enter. This makes the next attempt immediate.
            ClearRejectedTextAnswerInput();
        }
        else
        {
            StartTextAnswerAutoTypeSubmission(true);
        }

        if (scriptedInputActive
            && scriptedInputMode == ScriptedInputMode.TextAnswer
            && textAnswerAutoTypeSequence == null)
        {
            ActivateTextAnswerInputField();
        }
    }

    private void StartTextAnswerAutoTypeSubmission(bool clearRejectedInput)
    {
        if (textAnswerAutoTypeSequence != null)
            return;

        if (!HasTextAnswerSubmitCandidate())
        {
            if (clearRejectedInput)
                ClearRejectedTextAnswerInput();
            else
                UpdateScriptedInputState();

            return;
        }

        if (!TryBuildTextAnswerSubmission(out string submittedText))
        {
            if (clearRejectedInput)
                ClearRejectedTextAnswerInput();
            else
                UpdateScriptedInputState();

            return;
        }

        string currentText = scriptedDisplayedText ?? string.Empty;
        if (submittedText.Length <= currentText.Length
            || textAnswerAutoTypeInterval <= 0f
            || !isActiveAndEnabled)
        {
            SubmitTextAnswerNow(submittedText);
            return;
        }

        StopTextAnswerAutoTypeSequence();
        scriptedCompositionText = string.Empty;
        ClearPendingTextAnswerSubmit();
        textAnswerAutoTypeSequence = StartCoroutine(AutoTypeTextAnswerAndSubmit(submittedText));
        UpdateScriptedInputState();
    }

    private IEnumerator AutoTypeTextAnswerAndSubmit(string submittedText)
    {
        string targetText = submittedText ?? string.Empty;

        while (scriptedInputActive
            && scriptedInputMode == ScriptedInputMode.TextAnswer
            && scriptedTextAnswer != null)
        {
            string currentText = scriptedDisplayedText ?? string.Empty;
            if (currentText.Length >= targetText.Length)
                break;

            if (!targetText.StartsWith(currentText, StringComparison.Ordinal))
            {
                SetScriptedInputText(targetText);
                break;
            }

            SetScriptedInputText(targetText.Substring(0, currentText.Length + 1));
            UpdateScriptedInputState();

            if (textAnswerAutoTypeInterval > 0f)
                yield return new WaitForSecondsRealtime(textAnswerAutoTypeInterval);
            else
                yield return null;
        }

        textAnswerAutoTypeSequence = null;

        if (scriptedInputActive
            && scriptedInputMode == ScriptedInputMode.TextAnswer
            && scriptedTextAnswer != null)
        {
            SubmitTextAnswerNow(targetText);
        }
    }

    private void SubmitTextAnswerNow(string submittedText)
    {
        if (controller == null)
        {
            UpdateScriptedInputState();
            return;
        }

        if (controller.SubmitTextAnswer(submittedText))
            HideScriptedInput();
        else
            UpdateScriptedInputState();
    }

    private void StopTextAnswerAutoTypeSequence()
    {
        if (textAnswerAutoTypeSequence == null)
            return;

        StopCoroutine(textAnswerAutoTypeSequence);
        textAnswerAutoTypeSequence = null;
    }

    private void ClearRejectedTextAnswerInput()
    {
        if (scriptedInputMode != ScriptedInputMode.TextAnswer)
            return;

        scriptedCompositionText = string.Empty;
        ClearPendingTextAnswerSubmit();
        StopTextAnswerAutoTypeSequence();
        SetScriptedInputText(string.Empty);
        UpdateScriptedInputState();
    }

    private void ClearPendingTextAnswerSubmit()
    {
        pendingTextAnswerSubmitAfterComposition = false;
        pendingTextAnswerSubmitFrame = -1;
    }

    private void SyncTextAnswerInputFieldText(string value)
    {
        if (scriptedInputMode != ScriptedInputMode.TextAnswer || scriptedTextAnswerInputField == null)
            return;

        string nextValue = value ?? string.Empty;
        if (string.Equals(scriptedTextAnswerInputField.text, nextValue, StringComparison.Ordinal))
            return;

        suppressTextAnswerInputEvent = true;
        scriptedTextAnswerInputField.SetTextWithoutNotify(nextValue);
        scriptedTextAnswerInputField.caretPosition = nextValue.Length;
        suppressTextAnswerInputEvent = false;
    }

    private void SetTextAnswerInputFieldActive(bool active)
    {
        if (scriptedTextAnswerInputField == null)
            return;

        scriptedTextAnswerInputField.interactable = active;
        scriptedTextAnswerInputField.enabled = active;

        if (active)
            SyncTextAnswerInputFieldText(scriptedDisplayedText);
        else
            DeactivateTextAnswerInputField();
    }

    private void ActivateTextAnswerInputField()
    {
        EnsureTextAnswerInputField();

        if (scriptedTextAnswerInputField == null || !scriptedTextAnswerInputField.isActiveAndEnabled)
            return;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(scriptedTextAnswerInputField.gameObject);

        scriptedTextAnswerInputField.ActivateInputField();
        scriptedTextAnswerInputField.caretPosition = scriptedTextAnswerInputField.text.Length;
    }

    private void DeactivateTextAnswerInputField()
    {
        if (scriptedTextAnswerInputField == null)
            return;

        if (EventSystem.current != null
            && EventSystem.current.currentSelectedGameObject == scriptedTextAnswerInputField.gameObject)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        scriptedTextAnswerInputField.DeactivateInputField();
        ClearTextAnswerInputField();
        ClearTextAnswerCompositionPreview();
        ClearPendingTextAnswerSubmit();
    }

    private void ClearTextAnswerCompositionPreview()
    {
        if (string.IsNullOrEmpty(scriptedCompositionText))
            return;

        scriptedCompositionText = string.Empty;
        RefreshScriptedInputText(true);
    }

    private void ClearTextAnswerInputField()
    {
        if (scriptedTextAnswerInputField == null)
            return;

        suppressTextAnswerInputEvent = true;
        scriptedTextAnswerInputField.SetTextWithoutNotify(string.Empty);
        scriptedTextAnswerInputField.caretPosition = 0;
        suppressTextAnswerInputEvent = false;
    }

    private void UnbindTextAnswerInputField()
    {
        if (scriptedTextAnswerInputField == null)
            return;

        scriptedTextAnswerInputField.onValueChanged.RemoveListener(HandleTextAnswerInputFieldChanged);
        scriptedTextAnswerInputField.onSubmit.RemoveListener(HandleTextAnswerInputFieldSubmitted);
    }

    private void ShowScriptedInput(IReadOnlyList<ChatChoice> choices)
    {
        EnsureScriptedInput();
        scriptedInputMode = ScriptedInputMode.Choice;
        scriptedChoice = null;
        scriptedChoiceBlocked = false;
        scriptedChoiceDeferred = false;
        scriptedTextAnswer = null;
        StopTextAnswerAutoTypeSequence();
        scriptedErasingStaleText = false;
        RefreshScriptedChoiceForCurrentConditions(false);

        if (scriptedInputText == null
            || (scriptedChoice == null
                && !scriptedChoiceBlocked
                && !scriptedChoiceDeferred))
            return;

        SetScriptedInputText(string.Empty);

        if (scriptedChoiceDeferred)
        {
            SetScriptedInputActive(false);
            UpdateScriptedInputState();
            return;
        }

        SetScriptedInputActive(true);
        UpdateScriptedInputState();

        if (IsProgramWindowFocused())
            ActivateScriptedInput();
    }

    private void ShowTextAnswerInput(ChatTextAnswer textAnswer)
    {
        EnsureScriptedInput();
        scriptedInputMode = ScriptedInputMode.TextAnswer;
        scriptedChoice = null;
        scriptedChoiceBlocked = false;
        scriptedChoiceDeferred = false;
        scriptedTextAnswer = textAnswer;
        scriptedCompositionText = string.Empty;
        ClearPendingTextAnswerSubmit();
        StopTextAnswerAutoTypeSequence();
        scriptedErasingStaleText = false;

        if (scriptedInputText == null || scriptedTextAnswer == null)
            return;

        SetScriptedInputText(string.Empty);
        SyncTextAnswerInputFieldText(string.Empty);
        SetScriptedInputActive(true);
        UpdateScriptedInputState();

        if (IsProgramWindowFocused())
            ActivateScriptedInput();
    }

    private void RefreshScriptedChoiceForCurrentConditions(bool eraseIncompleteText)
    {
        ChatChoice nextChoice = controller != null ? controller.ResolveCurrentChoice() : null;
        bool nextChoiceDeferred = nextChoice == null
            && controller != null
            && controller.ShouldDeferCurrentChoiceInput();
        bool nextChoiceBlocked = nextChoice == null
            && !nextChoiceDeferred
            && controller != null
            && controller.HasBlockedChoiceFailureRoute();

        if (nextChoice == scriptedChoice
            && nextChoiceBlocked == scriptedChoiceBlocked
            && nextChoiceDeferred == scriptedChoiceDeferred)
            return;

        string currentText = scriptedDisplayedText ?? string.Empty;
        string nextTarget = nextChoice != null ? nextChoice.Text ?? string.Empty : string.Empty;
        bool shouldErase = eraseIncompleteText
            && currentText.Length > 0
            && !nextTarget.StartsWith(currentText, StringComparison.Ordinal);

        scriptedChoice = nextChoice;
        scriptedChoiceBlocked = nextChoiceBlocked;
        scriptedChoiceDeferred = nextChoiceDeferred;
        scriptedErasingStaleText = shouldErase;
        UpdateScriptedInputState();
    }

    private void TrackScriptedConditionChange()
    {
        if (scriptedInputMode != ScriptedInputMode.Choice
            || (!scriptedInputActive && !scriptedChoiceDeferred)
            || scriptedInputText == null)
            return;

        bool wasDeferred = scriptedChoiceDeferred;
        RefreshScriptedChoiceForCurrentConditions(true);

        if (scriptedChoiceDeferred)
        {
            if (scriptedInputActive)
            {
                scriptedErasingStaleText = false;
                SetScriptedInputText(string.Empty);
                SetScriptedInputActive(false);
            }

            return;
        }

        if (!wasDeferred || !HasScriptedInputTarget())
            return;

        scriptedErasingStaleText = false;
        SetScriptedInputText(string.Empty);
        SetScriptedInputActive(true);

        if (IsProgramWindowFocused())
            ActivateScriptedInput();
    }

    private void HandleScriptedTypingKeyboardFallback()
    {
        if (!scriptedInputActive
            || scriptedInputText == null
            || !IsProgramWindowFocused()
            || (scriptedInputMode != ScriptedInputMode.TextAnswer && IsTextInputFocused()))
            return;

        if (scriptedInputMode == ScriptedInputMode.TextAnswer)
        {
            if (scriptedTextAnswerInputField != null)
            {
                if (!scriptedTextAnswerInputField.isFocused && !IsTextInputFocused())
                    ActivateTextAnswerInputField();

                return;
            }

            HandleTextAnswerKeyboardInput();
            return;
        }

        if (ScriptedTypingInput.SubmitPressed)
        {
            if (TryRejectBlockedChoiceAttempt())
                return;

            SubmitScriptedInput();
            return;
        }

        if (ScriptedTypingInput.CountPressedTypingKeys() == 0)
            return;

        if (TryRejectBlockedChoiceAttempt())
            return;

        HandleScriptedTypingStep();
    }

    private void HandleTextAnswerKeyboardInput()
    {
        if (textAnswerAutoTypeSequence != null)
            return;

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            SubmitTextAnswerFromEnter();
            return;
        }

        string input = Input.inputString;
        bool handledBackspaceFromInput = false;
        bool changed = false;

        if (!string.IsNullOrEmpty(input))
        {
            for (int i = 0; i < input.Length; i++)
            {
                char character = input[i];

                if (character == '\b')
                {
                    handledBackspaceFromInput = true;
                    changed |= HandleTextAnswerBackspace();
                    continue;
                }

                if (character == '\n' || character == '\r')
                {
                    SubmitScriptedInput();
                    return;
                }

                if (char.IsControl(character))
                    continue;

                changed |= HandleTextAnswerCharacter(character);
            }
        }

        if (!handledBackspaceFromInput && Input.GetKeyDown(KeyCode.Backspace))
            changed |= HandleTextAnswerBackspace();

        if (changed)
            UpdateScriptedInputState();
    }

    private void HandleScriptedTypingStep()
    {
        if (!scriptedInputActive || scriptedInputText == null)
            return;

        RefreshScriptedChoiceForCurrentConditions(true);

        if (TryRejectBlockedChoiceAttempt())
            return;

        string currentText = scriptedDisplayedText ?? string.Empty;

        if (scriptedErasingStaleText && TryEraseScriptedStaleText())
            return;

        if (scriptedChoice == null)
            return;

        string targetText = scriptedChoice.Text ?? string.Empty;

        if (currentText.Length >= targetText.Length)
        {
            UpdateScriptedInputState();
            return;
        }

        GetScriptedTypingCharactersPerKeyRange(
            out int configuredMinCharacters,
            out int configuredMaxCharacters);
        int minCharacters = Mathf.Max(1, Mathf.Min(
            configuredMinCharacters,
            configuredMaxCharacters));
        int maxCharacters = Mathf.Max(1, Mathf.Max(
            configuredMinCharacters,
            configuredMaxCharacters));
        int charactersToReveal = UnityEngine.Random.Range(
            minCharacters,
            maxCharacters + 1);
        int nextLength = Mathf.Min(
            currentText.Length + charactersToReveal,
            targetText.Length);

        SetScriptedInputText(targetText.Substring(0, nextLength));
        UpdateScriptedInputState();
    }

    private void GetScriptedTypingCharactersPerKeyRange(
        out int minCharacters,
        out int maxCharacters)
    {
        string localeCode = LocalizationSettings.SelectedLocale?.Identifier.Code
            ?? string.Empty;

        if (localeCode.StartsWith("en", StringComparison.OrdinalIgnoreCase))
        {
            minCharacters = englishTypingCharactersPerKeyMin;
            maxCharacters = englishTypingCharactersPerKeyMax;
            return;
        }

        if (localeCode.StartsWith("ja", StringComparison.OrdinalIgnoreCase))
        {
            minCharacters = japaneseTypingCharactersPerKeyMin;
            maxCharacters = japaneseTypingCharactersPerKeyMax;
            return;
        }

        if (IsRussianLocale())
        {
            minCharacters = russianTypingCharactersPerKeyMin;
            maxCharacters = russianTypingCharactersPerKeyMax;
            return;
        }

        minCharacters = koreanTypingCharactersPerKeyMin;
        maxCharacters = koreanTypingCharactersPerKeyMax;
    }

    private bool TryEraseScriptedStaleText()
    {
        if (!scriptedErasingStaleText || scriptedInputText == null)
            return false;

        string currentText = scriptedDisplayedText ?? string.Empty;

        if (currentText.Length > 0)
        {
            SetScriptedInputText(currentText.Substring(0, currentText.Length - 1));
            UpdateScriptedInputState();
            return true;
        }

        scriptedErasingStaleText = false;
        UpdateScriptedInputState();
        return false;
    }

    private bool HandleTextAnswerCharacter(char character)
    {
        if (scriptedInputMode != ScriptedInputMode.TextAnswer || scriptedTextAnswer == null)
            return false;

        SetScriptedInputText((scriptedDisplayedText ?? string.Empty) + character);
        return true;
    }

    private bool HandleTextAnswerBackspace()
    {
        if (scriptedInputMode != ScriptedInputMode.TextAnswer || scriptedInputText == null)
            return false;

        string currentText = scriptedDisplayedText ?? string.Empty;

        if (currentText.Length <= 0)
            return false;

        SetScriptedInputText(currentText.Substring(0, currentText.Length - 1));
        return true;
    }

    private bool HasTextAnswerSubmitCandidate()
    {
        return scriptedInputMode == ScriptedInputMode.TextAnswer
            && scriptedTextAnswer != null
            && !string.IsNullOrWhiteSpace(scriptedDisplayedText);
    }

    private bool TryBuildTextAnswerSubmission(out string submittedText)
    {
        submittedText = string.Empty;

        if (scriptedInputMode != ScriptedInputMode.TextAnswer || scriptedTextAnswer == null)
            return false;

        // Accepted answers intentionally ignore leading/trailing whitespace.
        // Preserve the player's casing while composing the visible sent message.
        string answerText = (scriptedDisplayedText ?? string.Empty).Trim();
        if (!scriptedTextAnswer.TryMatchAnswerPrefix(answerText, out _))
            return false;

        submittedText = answerText + scriptedTextAnswer.SuffixText;
        return true;
    }

    private void SubmitScriptedInput()
    {
        if (scriptedInputText == null || controller == null)
            return;

        if (scriptedInputMode == ScriptedInputMode.Choice)
            RefreshScriptedChoiceForCurrentConditions(true);

        if (TryRejectBlockedChoiceAttempt())
            return;

        if (!IsScriptedInputReadyToSubmit())
        {
            UpdateScriptedInputState();
            return;
        }

        if (scriptedInputMode == ScriptedInputMode.TextAnswer)
        {
            StartTextAnswerAutoTypeSubmission(true);
            return;
        }

        if (scriptedChoice == null)
            return;

        ChatChoice choiceToSubmit = scriptedChoice;
        HideScriptedInput();
        controller.Choose(choiceToSubmit);
    }

    private void HandleScriptedInputClicked()
    {
        if (!scriptedInputActive)
            return;

        if (scriptedInputMode == ScriptedInputMode.TextAnswer)
        {
            if (textAnswerAutoTypeSequence != null)
                return;

            if (IsScriptedInputReadyToSubmit())
                StartTextAnswerAutoTypeSubmission(true);
            else
                ActivateScriptedInput();

            return;
        }

        if (TryRejectBlockedChoiceAttempt())
            return;

        ActivateScriptedInput();

        if (IsScriptedInputReadyToSubmit())
            SubmitScriptedInput();
    }

    private void ActivateScriptedInput()
    {
        if (!scriptedInputActive)
            return;

        if (scriptedInputMode == ScriptedInputMode.TextAnswer)
        {
            if (textAnswerAutoTypeSequence != null)
                return;

            ActivateTextAnswerInputField();
            UpdateScriptedInputState();
            return;
        }

        if (EventSystem.current != null && scriptedInputButton != null)
            EventSystem.current.SetSelectedGameObject(scriptedInputButton.gameObject);

        UpdateScriptedInputState();
    }

    private void SetScriptedInputText(string value)
    {
        scriptedDisplayedText = value ?? string.Empty;
        SyncTextAnswerInputFieldText(scriptedDisplayedText);
        RefreshScriptedInputText(true);
    }

    private void RefreshScriptedInputText(bool updateLayout)
    {
        if (scriptedInputText == null)
            return;

        scriptedInputText.richText = true;

        string cursor = BuildScriptedCursorText();
        scriptedInputText.text = scriptedDisplayedText + scriptedCompositionText + cursor;
        scriptedInputText.SetVerticesDirty();

        if (updateLayout)
            UpdateScriptedInputResize(false);
    }

    private string BuildScriptedCursorText()
    {
        if (!scriptedInputActive || string.IsNullOrEmpty(scriptedCursorText))
            return string.Empty;

        return scriptedCursorVisible
            ? scriptedCursorText
            : $"<alpha=#00>{scriptedCursorText}";
    }

    private void UpdateScriptedCursor()
    {
        if (!scriptedInputActive || scriptedInputText == null)
            return;

        scriptedCursorTimer += Time.unscaledDeltaTime;

        if (scriptedCursorTimer < Mathf.Max(0.05f, scriptedCursorBlinkInterval))
            return;

        scriptedCursorTimer = 0f;
        scriptedCursorVisible = !scriptedCursorVisible;
        RefreshScriptedInputText(false);
    }

    private void UpdateScriptedInputState()
    {
        bool readyToSubmit = IsScriptedInputReadyToSubmit();
        UpdateScriptedInputStateText(readyToSubmit);
        SetScriptedInputButtonReady(readyToSubmit);
    }

    private void SetScriptedInputButtonReady(bool readyToSubmit)
    {
        if (scriptedInputButtonImage == null)
            CacheScriptedInputButton();

        if (scriptedInputButtonImage == null)
            return;

        Color targetColor = readyToSubmit
            ? scriptedInputReadyColor
            : scriptedInputTypingColor;

        if (!scriptedInputButtonColorInitialized)
        {
            scriptedInputButtonColorInitialized = true;
            scriptedInputButtonReady = readyToSubmit;
            StopScriptedInputButtonColorSequence();
            scriptedInputButtonImage.color = targetColor;
            return;
        }

        if (scriptedInputButtonReady == readyToSubmit)
            return;

        scriptedInputButtonReady = readyToSubmit;
        StopScriptedInputButtonColorSequence();

        if (!isActiveAndEnabled || scriptedInputButtonColorTransitionDuration <= 0f)
        {
            scriptedInputButtonImage.color = targetColor;
            return;
        }

        scriptedInputButtonColorSequence = StartCoroutine(
            AnimateScriptedInputButtonColor(targetColor));
    }

    private IEnumerator AnimateScriptedInputButtonColor(Color targetColor)
    {
        Color startColor = scriptedInputButtonImage.color;
        float duration = Mathf.Max(0.01f, scriptedInputButtonColorTransitionDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (scriptedInputButtonImage == null)
            {
                scriptedInputButtonColorSequence = null;
                yield break;
            }

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            scriptedInputButtonImage.color = Color.Lerp(startColor, targetColor, t);
            yield return null;
        }

        scriptedInputButtonImage.color = targetColor;
        scriptedInputButtonColorSequence = null;
    }

    private void StopScriptedInputButtonColorSequence()
    {
        if (scriptedInputButtonColorSequence == null)
            return;

        StopCoroutine(scriptedInputButtonColorSequence);
        scriptedInputButtonColorSequence = null;
    }

    private bool IsScriptedInputReadyToSubmit()
    {
        if (!scriptedInputActive || scriptedInputText == null)
            return false;

        if (textAnswerAutoTypeSequence != null)
            return false;

        if (scriptedInputMode == ScriptedInputMode.TextAnswer)
            return HasTextAnswerSubmitCandidate();

        return scriptedInputMode == ScriptedInputMode.Choice
            && scriptedChoice != null
            && string.Equals(
                scriptedDisplayedText,
                scriptedChoice.Text ?? string.Empty,
                StringComparison.Ordinal);
    }

    private void HideScriptedInput()
    {
        scriptedInputMode = ScriptedInputMode.None;
        scriptedChoice = null;
        scriptedChoiceBlocked = false;
        scriptedChoiceDeferred = false;
        scriptedTextAnswer = null;
        scriptedErasingStaleText = false;
        StopTextAnswerAutoTypeSequence();
        DeactivateTextAnswerInputField();
        SetScriptedInputText(string.Empty);
        SetScriptedInputActive(false);
    }

    private void SetScriptedInputActive(bool active)
    {
        SetScriptedInputRootVisible(true);

        scriptedInputActive = active && HasScriptedInputTarget() && scriptedInputText != null;
        ApplyScriptedInputFieldColor();

        SetTextAnswerInputFieldActive(
            scriptedInputActive
            && scriptedInputMode == ScriptedInputMode.TextAnswer
            && scriptedTextAnswer != null);

        scriptedCursorTimer = 0f;
        scriptedCursorVisible = scriptedInputActive;
        RefreshScriptedInputText(true);

        if (scriptedInputActive)
            ShowPlayerTyping();
        else
            HidePlayerTyping();

        UpdateScriptedInputState();
    }

    private bool HasScriptedInputTarget()
    {
        switch (scriptedInputMode)
        {
            case ScriptedInputMode.Choice:
                return scriptedChoice != null || scriptedChoiceBlocked;

            case ScriptedInputMode.TextAnswer:
                return scriptedTextAnswer != null;

            default:
                return false;
        }
    }

    private bool TryRejectBlockedChoiceAttempt()
    {
        if (!scriptedInputActive
            || scriptedInputMode != ScriptedInputMode.Choice
            || scriptedChoice != null
            || !scriptedChoiceBlocked
            || controller == null)
        {
            return false;
        }

        if (!controller.TryRejectBlockedChoiceAttempt())
        {
            RefreshScriptedChoiceForCurrentConditions(false);
            return false;
        }

        HideScriptedInput();
        return true;
    }

    private void CacheScriptedInputResizeRects()
    {
        if (scriptedInputFieldRect == null && scriptedInputButton != null)
            scriptedInputFieldRect = scriptedInputButton.transform as RectTransform;

        if (scriptedInputPanelRect == null)
        {
            Transform searchRoot = scriptedInputFieldRect != null
                ? scriptedInputFieldRect
                : scriptedInputText != null
                    ? scriptedInputText.transform
                    : null;

            scriptedInputPanelRect = FindParentRectByName(searchRoot, "Down");

            if (scriptedInputPanelRect == null && scriptedInputFieldRect != null)
                scriptedInputPanelRect = scriptedInputFieldRect.parent as RectTransform;
        }

        if (scriptedMessageViewRect == null && scrollRect != null)
            scriptedMessageViewRect = scrollRect.transform as RectTransform;
    }

    private void UpdateScriptedInputResize(bool animate)
    {
        ResizeScriptedInputPanelHeight(CalculateScriptedInputPanelHeight(), animate);
    }

    private void ResizeScriptedInputPanelHeight(float targetHeight, bool animate, Action onCompleted = null)
    {
        CacheScriptedInputResizeRects();

        if (scriptedInputPanelRect == null)
        {
            onCompleted?.Invoke();
            return;
        }

        targetHeight = Mathf.Max(0f, targetHeight);

        if (Mathf.Approximately(scriptedInputTargetPanelHeight, targetHeight))
        {
            if (scriptedInputResizeSequence == null)
                onCompleted?.Invoke();

            return;
        }

        scriptedInputTargetPanelHeight = targetHeight;

        if (!animate || !smoothScriptedInputResize || !isActiveAndEnabled || scriptedInputResizeDuration <= 0f)
        {
            StopScriptedInputResizeSequence();
            ApplyScriptedInputPanelHeight(targetHeight);
            onCompleted?.Invoke();
            return;
        }

        StopScriptedInputResizeSequence();
        scriptedInputResizeSequence = StartCoroutine(AnimateScriptedInputPanelHeight(targetHeight, onCompleted));
    }

    private float CalculateScriptedInputPanelHeight()
    {
        if (!scriptedInputActive || scriptedInputText == null)
            return scriptedInputSingleLinePanelHeight;

        string measuredText = scriptedDisplayedText ?? string.Empty;

        if (!string.IsNullOrEmpty(scriptedCursorText))
            measuredText += scriptedCursorText;

        if (string.IsNullOrEmpty(measuredText))
            return scriptedInputSingleLinePanelHeight;

        RectTransform textRect = scriptedInputText.rectTransform;
        float width = textRect != null ? textRect.rect.width : 0f;

        if (width <= 1f && scriptedInputFieldRect != null)
            width = scriptedInputFieldRect.rect.width;

        if (width <= 1f)
            return scriptedInputSingleLinePanelHeight;

        float preferredHeight = scriptedInputText.GetPreferredValues(measuredText, width, 0f).y;

        bool isRussianLocale = IsRussianLocale();
        if (IsJapaneseLocale() || isRussianLocale)
        {
            string singleLineSample = isRussianLocale ? "\u0410" : "あ";
            float localizedSingleLineHeight = scriptedInputText.GetPreferredValues(singleLineSample, width, 0f).y;

            if (localizedSingleLineHeight <= 0f
                || preferredHeight <= localizedSingleLineHeight * 1.25f)
                return scriptedInputSingleLinePanelHeight;

            float panelHeight = GetRectHeight(scriptedInputPanelRect);
            float textHeight = textRect != null ? textRect.rect.height : 0f;
            float panelChromeHeight = Mathf.Max(0f, panelHeight - textHeight);

            return Mathf.Max(
                scriptedInputSingleLinePanelHeight,
                Mathf.Ceil(
                    preferredHeight
                    + panelChromeHeight
                    + ScriptedInputHeightSafetyPadding));
        }

        float singleLineHeight = scriptedInputText.GetPreferredValues("A", width, 0f).y;

        if (singleLineHeight <= 0f || preferredHeight <= singleLineHeight * 1.25f)
            return scriptedInputSingleLinePanelHeight;

        int lineCount = Mathf.Max(2, Mathf.CeilToInt(preferredHeight / singleLineHeight));
        return scriptedInputSingleLinePanelHeight
            + (lineCount - 1) * scriptedInputAdditionalLinePanelHeight;
    }

    private static bool IsJapaneseLocale()
    {
        string localeCode = LocalizationSettings.SelectedLocale?.Identifier.Code
            ?? string.Empty;
        return localeCode.StartsWith("ja", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRussianLocale()
    {
        string localeCode = LocalizationSettings.SelectedLocale?.Identifier.Code
            ?? string.Empty;
        return string.Equals(localeCode, "ru", StringComparison.OrdinalIgnoreCase)
            || localeCode.StartsWith("ru-", StringComparison.OrdinalIgnoreCase);
    }

    private IEnumerator AnimateScriptedInputPanelHeight(float targetHeight, Action onCompleted = null)
    {
        float startHeight = GetRectHeight(scriptedInputPanelRect);
        float duration = Mathf.Max(0.01f, scriptedInputResizeDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (scriptedInputPanelRect == null)
                yield break;

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            ApplyScriptedInputPanelHeight(Mathf.Lerp(startHeight, targetHeight, EaseOut(t)));
            yield return null;
        }

        ApplyScriptedInputPanelHeight(targetHeight);
        scriptedInputResizeSequence = null;
        onCompleted?.Invoke();
    }

    private void ApplyScriptedInputPanelHeight(float height)
    {
        bool shouldStayAtBottom = resizeMessageViewForScriptedInput
            && scriptedMessageViewRect != null
            && IsScrolledToBottom();

        SetRectHeight(scriptedInputPanelRect, height);

        if (resizeMessageViewForScriptedInput && scriptedMessageViewRect != null)
            SetRectBottomOffset(scriptedMessageViewRect, height + scriptedInputMessageViewBottomPadding);

        if (transform is RectTransform rootRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(rootRect);

        if (shouldStayAtBottom)
            ScrollToBottomNow();
    }

    private void StopScriptedInputResizeSequence()
    {
        if (scriptedInputResizeSequence == null)
            return;

        StopCoroutine(scriptedInputResizeSequence);
        scriptedInputResizeSequence = null;
    }

    private static float GetRectHeight(RectTransform rect)
    {
        if (rect == null)
            return 0f;

        float height = rect.rect.height;
        return height > 0f ? height : rect.sizeDelta.y;
    }

    private static void SetRectHeight(RectTransform rect, float height)
    {
        if (rect == null)
            return;

        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(0f, height));
    }

    private static void SetRectBottomOffset(RectTransform rect, float bottomOffset)
    {
        if (rect == null)
            return;

        Vector2 offsetMin = rect.offsetMin;
        offsetMin.y = bottomOffset;
        rect.offsetMin = offsetMin;
    }

    private void UpdateScriptedInputStateText(bool readyToSubmit)
    {
        if (scriptedInputStateText == null)
            return;

        if (!scriptedInputActive)
        {
            scriptedInputStateText.text = string.Empty;
            return;
        }

        scriptedInputStateText.text = readyToSubmit
            ? ResolveScriptedInputLabel(localizedScriptedInputReadyLabel, scriptedReadyStateLabel)
            : ResolveScriptedInputLabel(localizedScriptedInputTypingLabel, scriptedTypingStateLabel);
    }

    private static string ResolveScriptedInputLabel(string localizedLabel, string fallback)
    {
        return string.IsNullOrWhiteSpace(localizedLabel)
            ? fallback ?? string.Empty
            : localizedLabel;
    }

    private void EnsureAttachmentSelecterFeedback()
    {
        if (attachmentSelecterFeedback == null)
        {
            attachmentSelecterFeedback = GetComponent<ChatAttachmentSelecterFeedback>();

            if (attachmentSelecterFeedback == null)
                attachmentSelecterFeedback = gameObject.AddComponent<ChatAttachmentSelecterFeedback>();
        }

        attachmentSelecterFeedback.Configure(pictureSelecterButton);
    }

    private void EnsureOrgChartSubmissionDropTarget()
    {
        EnsureAttachmentSelecterFeedback();

        if (orgChartSubmissionCoordinator == null)
        {
            orgChartSubmissionCoordinator = GetComponent<ChatOrgChartSubmissionCoordinator>();

            if (orgChartSubmissionCoordinator == null)
                orgChartSubmissionCoordinator = gameObject.AddComponent<ChatOrgChartSubmissionCoordinator>();
        }

        orgChartSubmissionCoordinator.Configure(controller, ResolveProgramManager());

        GameObject dropAreaObject = attachmentSelecterFeedback != null
            ? attachmentSelecterFeedback.FileOnObject
            : null;

        RectTransform dropArea = dropAreaObject != null
            ? dropAreaObject.transform as RectTransform
            : null;

        if (dropArea != null)
            orgChartDropTarget = ConfigureOrgChartDropTarget(gameObject, dropArea, orgChartDropTarget);
    }

    private ChatOrgChartDropTarget ConfigureOrgChartDropTarget(
        GameObject targetObject,
        RectTransform dropArea,
        ChatOrgChartDropTarget cachedTarget)
    {
        if (targetObject == null)
            return cachedTarget;

        ChatOrgChartDropTarget dropTarget = cachedTarget;

        if (dropTarget != null && dropTarget.gameObject != targetObject)
            dropTarget = null;

        if (dropTarget == null)
            dropTarget = targetObject.GetComponent<ChatOrgChartDropTarget>();

        if (dropTarget == null)
            dropTarget = targetObject.AddComponent<ChatOrgChartDropTarget>();

        dropTarget.Configure(
            controller,
            orgChartSubmissionCoordinator,
            attachmentSelecterFeedback,
            dropArea);
        return dropTarget;
    }

    private void SetPictureSelecterVisible(bool visible, bool waitForOrgChartPanel = false, bool animatePanel = true)
    {
        if (pictureSelecterButton == null)
            return;

        waitingToShowOrgChartSelecter = false;
        SetScriptedInputRootVisible(!waitForOrgChartPanel);

        if (!visible)
        {
            if (attachmentSelecterFeedback != null)
                attachmentSelecterFeedback.SetFileOnDropAreaEnabled(false);

            SetScriptedInputRootVisible(true);
            SetPictureSelecterImmediate(false);
            ResizeScriptedInputPanelHeight(scriptedInputSingleLinePanelHeight, animatePanel);
            return;
        }

        if (waitForOrgChartPanel)
        {
            if (attachmentSelecterFeedback != null)
            {
                // The panel expansion is presentation only. A player can begin
                // dragging as soon as this branch is waiting for an org-chart
                // submission, so enable the logical target before its visual
                // expansion has completed.
                attachmentSelecterFeedback.SetFileOnDropAreaEnabled(true);
            }

            SetPictureSelecterImmediate(false);
            waitingToShowOrgChartSelecter = true;
            ResizeScriptedInputPanelHeight(
                orgChartSelecterPanelHeight,
                animatePanel,
                ShowOrgChartSelecterAfterPanelExpanded);
            return;
        }

        if (attachmentSelecterFeedback != null)
            attachmentSelecterFeedback.SetFileOnDropAreaEnabled(false);

        SetPictureSelecterImmediate(true);
    }

    private void ShowOrgChartSelecterAfterPanelExpanded()
    {
        if (!waitingToShowOrgChartSelecter)
            return;

        waitingToShowOrgChartSelecter = false;

        if (controller != null && !controller.IsWaitingForOrgChartSubmission)
            return;

        SetPictureSelecterImmediate(true);

        if (attachmentSelecterFeedback != null)
            attachmentSelecterFeedback.SetFileOnDropAreaEnabled(true);
    }

    private void SetScriptedInputRootVisible(bool visible)
    {
        GameObject targetRoot = scriptedInputFieldRect != null
            ? scriptedInputFieldRect.gameObject
            : scriptedInputRoot;

        if (targetRoot == null)
            return;

        targetRoot.SetActive(visible && !ShouldHideScriptedInputRootForOrgChartSubmission());
    }

    private bool ShouldHideScriptedInputRootForOrgChartSubmission()
    {
        return waitingToShowOrgChartSelecter
            || (controller != null && controller.IsWaitingForOrgChartSubmission);
    }

    private void SetPictureSelecterImmediate(bool visible)
    {
        if (pictureSelecterButton == null)
            return;

        pictureSelecterButton.gameObject.SetActive(visible);
        pictureSelecterButton.interactable = visible;
    }

    private void HandlePictureSelecterClicked()
    {
        if (controller == null || !controller.IsWaitingForPictureSubmission)
            return;

        OSProgramManager manager = ResolveProgramManager();

        if (manager == null || gallerySelecterPrefab == null)
        {
            Debug.LogWarning("사진 선택기를 열 수 없습니다. ProgramManager 또는 Gallery Selecter Prefab 참조를 확인하세요.", this);
            return;
        }

        OSProgramWindow window = manager.OpenProgram(gallerySelecterPrefab);

        if (window == null)
            return;

        ProgramGallerySelecterController selecter = window.GetComponentInChildren<ProgramGallerySelecterController>(true);

        if (selecter == null)
        {
            Debug.LogWarning("ProgramGallerySelecterController를 찾지 못했습니다.", window);
            return;
        }

        UnbindActivePictureSelecter();
        activePictureSelecterWindow = window;
        activePictureSelecter = selecter;
        activePictureSelecter.SelectionConfirmed += HandlePicturesSelected;
        activePictureSelecter.ClearSelection();
    }

    private void HandlePicturesSelected(IReadOnlyList<Sprite> selectedPictures)
    {
        if (controller != null)
            controller.SubmitPictureSelection(selectedPictures);

        if (activePictureSelecterWindow != null)
            activePictureSelecterWindow.RequestClose();

        UnbindActivePictureSelecter();
    }

    private void UnbindActivePictureSelecter()
    {
        if (activePictureSelecter != null)
            activePictureSelecter.SelectionConfirmed -= HandlePicturesSelected;

        activePictureSelecter = null;
        activePictureSelecterWindow = null;
    }

    private OSProgramManager ResolveProgramManager()
    {
        if (programManager != null)
            return programManager;

        programManager = GetComponentInParent<OSProgramManager>();

        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();

        return programManager;
    }

    private GameObject ResolveTempEndObject()
    {
        if (tempEndObject != null)
            return tempEndObject;

        Transform desktopRoot = FindTransformByNameInScene(desktopRootName);
        Transform tempEnd = desktopRoot != null
            ? FindChildByName(desktopRoot, tempEndObjectName)
            : FindTransformByNameInScene(tempEndObjectName);

        if (tempEnd == null)
            return null;

        tempEndObject = tempEnd.gameObject;
        return tempEndObject;
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName)
                return children[i];
        }

        return null;
    }

    private static RectTransform FindParentRectByName(Transform start, string parentName)
    {
        if (start == null || string.IsNullOrWhiteSpace(parentName))
            return null;

        Transform current = start;

        while (current != null)
        {
            if (current.name == parentName && current is RectTransform rect)
                return rect;

            current = current.parent;
        }

        return null;
    }

    private static RectTransform FindFirstChildRect(Transform root)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            if (root.GetChild(i) is RectTransform childRect)
                return childRect;
        }

        return null;
    }

    private static Transform FindTransformByNameInScene(string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName))
            return null;

#if UNITY_2023_1_OR_NEWER
        Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        Transform[] transforms = FindObjectsOfType<Transform>(true);
#endif

        for (int i = 0; i < transforms.Length; i++)
        {
            Transform candidate = transforms[i];

            if (candidate == null || candidate.hideFlags != HideFlags.None || !candidate.gameObject.scene.IsValid())
                continue;

            if (candidate.name == targetName)
                return candidate;
        }

        return null;
    }

    private void PlayMessageEntranceTween(
        GameObject message,
        ChatSpeaker speaker,
        MessageBubbleWidthFitter widthFitter = null,
        Transform slideTarget = null)
    {
        if (message == null)
            return;

        if (playMessageSteppedRiseTween)
        {
            PlayMessageSteppedRiseTween(
                message,
                ResolveMessageRiseRect(
                    message,
                    slideTarget != null
                        ? slideTarget
                        : widthFitter != null ? widthFitter.transform : null));
            return;
        }

        if (playMessageSlideFadeTween)
        {
            PlayMessageSlideFadeTween(
                message,
                speaker,
                ResolveMessageSlideRect(message, slideTarget != null ? slideTarget : widthFitter != null ? widthFitter.transform : null));
            return;
        }

        if (playMessageAppearTween)
            PlayAppearTween(message, widthFitter);
    }

    private RectTransform ResolveMessageRiseRect(GameObject message, Transform preferredTarget)
    {
        if (preferredTarget is RectTransform preferredRect
            && preferredTarget != message.transform)
        {
            return preferredRect;
        }

        if (message == null)
            return null;

        Transform messageChild = FindChildByName(message.transform, "Message");

        if (messageChild is RectTransform messageRect && messageChild != message.transform)
            return messageRect;

        Transform backChild = FindChildByName(message.transform, "Back");

        if (backChild is RectTransform backRect && backChild != message.transform)
            return backRect;

        RectTransform firstChild = FindFirstChildRect(message.transform);
        return firstChild != null ? firstChild : message.transform as RectTransform;
    }

    private void PlayMessageSteppedRiseTween(GameObject message, RectTransform riseRect)
    {
        if (message == null || riseRect == null || !gameObject.activeInHierarchy)
            return;

        if (!DoesMessageContentOverflowViewport())
            return;

        float riseDistance = ResolveMessageOccupiedHeight(message);

        if (riseDistance <= 0f)
            return;

        // 같은 활성 수명의 메시지가 중단 토큰을 공유한다. 컴포넌트만 꺼지면 계속 진행한다.
        if (!messageRiseCancellationToken.CanBeCanceled || messageRiseCancellationToken.IsCancellationRequested)
            messageRiseCancellationToken = gameObject.GetAsyncDisableTrigger()
                .OnDisableAsync().ToCancellationToken(destroyCancellationToken);

        HorizontalLayoutGroup rowLayout = message.GetComponent<HorizontalLayoutGroup>();

        if (rowLayout != null && message.transform is RectTransform rowRect)
        {
            PlayMessageLayoutSteppedRiseAsync(
                rowRect,
                rowLayout,
                riseDistance,
                messageRiseCancellationToken).Forget();
            return;
        }

        PlayMessageSteppedRiseAsync(riseRect, riseDistance, messageRiseCancellationToken).Forget();
    }

    private bool DoesMessageContentOverflowViewport()
    {
        if (scrollRect == null)
            return true;

        RectTransform content = scrollRect.content;
        RectTransform viewport = scrollRect.viewport;

        if (content == null || viewport == null)
            return true;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        return content.rect.height > viewport.rect.height + 0.5f;
    }

    private float ResolveMessageOccupiedHeight(GameObject message)
    {
        RectTransform rowRect = message != null ? message.transform as RectTransform : null;

        if (rowRect == null)
            return 0f;

        float rowHeight = rowRect.rect.height;

        if (rowHeight <= 0f)
            rowHeight = LayoutUtility.GetPreferredHeight(rowRect);

        if (rowHeight <= 0f)
            rowHeight = rowRect.sizeDelta.y;

        VerticalLayoutGroup messageLayout = messageGroup != null
            ? messageGroup.GetComponent<VerticalLayoutGroup>()
            : null;
        float spacing = messageLayout != null ? Mathf.Max(0f, messageLayout.spacing) : 0f;
        return Mathf.Max(0f, rowHeight) + spacing;
    }

    private async UniTask PlayMessageLayoutSteppedRiseAsync(
        RectTransform rowRect,
        HorizontalLayoutGroup rowLayout,
        float riseDistance,
        CancellationToken cancellationToken)
    {
        if (rowRect == null || rowLayout == null)
            return;

        int finalLeft = rowLayout.padding.left;
        int finalRight = rowLayout.padding.right;
        int finalTop = rowLayout.padding.top;
        int finalBottom = rowLayout.padding.bottom;
        int stepCount = Mathf.Max(1, messageSteppedRiseStepCount);
        float stepDelay = Mathf.Max(0f, messageSteppedRiseDuration) / stepCount;

        SetMessageRowRisePadding(
            rowLayout,
            riseDistance,
            finalLeft,
            finalRight,
            finalTop,
            finalBottom);
        LayoutRebuilder.ForceRebuildLayoutImmediate(rowRect);

        for (int step = 1; step <= stepCount; step++)
        {
            if (rowRect == null || rowLayout == null)
                return;

            float t = step / (float)stepCount;
            float remainingDistance = Mathf.LerpUnclamped(
                riseDistance,
                0f,
                EaseOut(t));
            SetMessageRowRisePadding(
                rowLayout,
                remainingDistance,
                finalLeft,
                finalRight,
                finalTop,
                finalBottom);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rowRect);

            if (step < stepCount && stepDelay > 0f)
                await UniTask.Delay(TimeSpan.FromSeconds(stepDelay), DelayType.Realtime,
                    PlayerLoopTiming.LastUpdate, cancellationToken);
        }

        if (rowLayout != null)
        {
            rowLayout.padding = new RectOffset(
                finalLeft,
                finalRight,
                finalTop,
                finalBottom);

            if (rowRect != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(rowRect);
        }
    }

    private static void SetMessageRowRisePadding(
        HorizontalLayoutGroup rowLayout,
        float downwardOffset,
        int finalLeft,
        int finalRight,
        int finalTop,
        int finalBottom)
    {
        if (rowLayout == null)
            return;

        int roundedOffset = Mathf.RoundToInt(downwardOffset);
        rowLayout.padding = new RectOffset(
            finalLeft,
            finalRight,
            finalTop + roundedOffset,
            finalBottom - roundedOffset);
    }

    private async UniTask PlayMessageSteppedRiseAsync(
        RectTransform target, float riseDistance, CancellationToken cancellationToken)
    {
        if (target == null)
            return;

        Vector2 endPosition = target.anchoredPosition;
        Vector2 startPosition = endPosition + Vector2.down * riseDistance;
        int stepCount = Mathf.Max(1, messageSteppedRiseStepCount);
        float stepDelay = Mathf.Max(0f, messageSteppedRiseDuration) / stepCount;
        target.anchoredPosition = startPosition;

        for (int step = 1; step <= stepCount; step++)
        {
            if (target == null)
                return;

            float t = step / (float)stepCount;
            target.anchoredPosition = Vector2.LerpUnclamped(
                startPosition,
                endPosition,
                EaseOut(t));

            if (step < stepCount && stepDelay > 0f)
                await UniTask.Delay(TimeSpan.FromSeconds(stepDelay), DelayType.Realtime,
                    PlayerLoopTiming.LastUpdate, cancellationToken);
        }

        if (target != null)
            target.anchoredPosition = endPosition;
    }

    private RectTransform ResolveMessageSlideRect(GameObject message, Transform preferredTarget)
    {
        if (preferredTarget is RectTransform preferredRect)
            return preferredRect;

        if (message == null)
            return null;

        Transform messageChild = FindChildByName(message.transform, "Message");

        if (messageChild is RectTransform messageRect && messageChild != message.transform)
            return messageRect;

        Transform backChild = FindChildByName(message.transform, "Back");

        if (backChild is RectTransform backRect && backChild != message.transform)
            return backRect;

        return message.transform as RectTransform;
    }

    private void PlayMessageSlideFadeTween(GameObject message, ChatSpeaker speaker, RectTransform slideRect)
    {
        if (message == null || slideRect == null)
            return;

        CanvasGroup canvasGroup = message.GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = message.AddComponent<CanvasGroup>();

        canvasGroup.alpha = Mathf.Clamp01(messageSlideStartAlpha);

        HorizontalLayoutGroup rowLayout = message.GetComponent<HorizontalLayoutGroup>();

        if (rowLayout != null && message.transform is RectTransform rowRect)
        {
            StartCoroutine(PlayMessageLayoutSlideFadeRoutine(rowRect, rowLayout, canvasGroup, speaker));
            return;
        }

        StartCoroutine(PlayMessageSlideFadeRoutine(slideRect, canvasGroup, speaker));
    }

    private IEnumerator PlayMessageLayoutSlideFadeRoutine(
        RectTransform rowRect,
        HorizontalLayoutGroup rowLayout,
        CanvasGroup canvasGroup,
        ChatSpeaker speaker)
    {
        if (rowRect == null || rowLayout == null || canvasGroup == null)
            yield break;

        yield return null;

        if (rowRect == null || rowLayout == null || canvasGroup == null)
            yield break;

        int finalLeft = rowLayout.padding.left;
        int finalRight = rowLayout.padding.right;
        int finalTop = rowLayout.padding.top;
        int finalBottom = rowLayout.padding.bottom;
        bool playerMessage = speaker == ChatSpeaker.Player;
        float finalPadding = playerMessage ? finalRight : finalLeft;
        float startPadding = finalPadding - messageSlideDistance;
        float duration = Mathf.Max(0.01f, messageSlideFadeDuration);
        float startAlpha = Mathf.Clamp01(messageSlideStartAlpha);
        float elapsed = 0f;

        SetMessageRowSlidePadding(rowLayout, playerMessage, startPadding, finalLeft, finalRight, finalTop, finalBottom);
        LayoutRebuilder.ForceRebuildLayoutImmediate(rowRect);
        canvasGroup.alpha = startAlpha;

        while (elapsed < duration)
        {
            if (rowRect == null || rowLayout == null || canvasGroup == null)
                yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EaseOut(t);
            float padding = Mathf.Lerp(startPadding, finalPadding, eased);
            SetMessageRowSlidePadding(rowLayout, playerMessage, padding, finalLeft, finalRight, finalTop, finalBottom);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rowRect);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, eased);
            yield return null;
        }

        if (rowLayout != null)
        {
            rowLayout.padding = new RectOffset(finalLeft, finalRight, finalTop, finalBottom);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rowRect);
        }

        if (canvasGroup != null)
            canvasGroup.alpha = 1f;
    }

    private static void SetMessageRowSlidePadding(
        HorizontalLayoutGroup rowLayout,
        bool playerMessage,
        float slidePadding,
        int finalLeft,
        int finalRight,
        int finalTop,
        int finalBottom)
    {
        if (rowLayout == null)
            return;

        int roundedPadding = Mathf.RoundToInt(slidePadding);
        int left = playerMessage ? finalLeft : roundedPadding;
        int right = playerMessage ? roundedPadding : finalRight;
        rowLayout.padding = new RectOffset(left, right, finalTop, finalBottom);
    }

    private IEnumerator PlayMessageSlideFadeRoutine(RectTransform target, CanvasGroup canvasGroup, ChatSpeaker speaker)
    {
        if (target == null || canvasGroup == null)
            yield break;

        yield return null;

        if (target == null || canvasGroup == null)
            yield break;

        Canvas.ForceUpdateCanvases();

        if (messageGroup is RectTransform messageGroupRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(messageGroupRect);

        Vector2 endPosition = target.anchoredPosition;
        float direction = speaker == ChatSpeaker.Player ? 1f : -1f;
        Vector2 startPosition = endPosition + Vector2.right * (messageSlideDistance * direction);
        float duration = Mathf.Max(0.01f, messageSlideFadeDuration);
        float startAlpha = Mathf.Clamp01(messageSlideStartAlpha);
        float elapsed = 0f;

        target.anchoredPosition = startPosition;
        canvasGroup.alpha = startAlpha;

        while (elapsed < duration)
        {
            if (target == null || canvasGroup == null)
                yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EaseOut(t);
            target.anchoredPosition = Vector2.LerpUnclamped(startPosition, endPosition, eased);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, eased);
            yield return null;
        }

        if (target != null)
            target.anchoredPosition = endPosition;

        if (canvasGroup != null)
            canvasGroup.alpha = 1f;
    }

    private void PlayAppearTween(GameObject message, MessageBubbleWidthFitter widthFitter)
    {
        Transform target = widthFitter != null ? widthFitter.transform : message.transform;
        StartCoroutine(PlayScaleBounce(target));
    }

    private void PlayAppearTween(GameObject message, Transform target)
    {
        StartCoroutine(PlayScaleBounce(target != null ? target : message.transform));
    }

    private IEnumerator PlayScaleBounce(Transform target)
    {
        if (target == null)
            yield break;

        Vector3 baseScale = target.localScale;
        float duration = Mathf.Max(0.1f, appearTweenDuration);
        float overshootTime = duration * 0.6f;
        float elapsed = 0f;

        target.localScale = baseScale * appearStartScale;

        while (elapsed < overshootTime)
        {
            if (target == null)
                yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / overshootTime);
            float scale = Mathf.Lerp(appearStartScale, appearOvershootScale, EaseOutBack(t));
            target.localScale = baseScale * scale;
            yield return null;
        }

        elapsed = 0f;
        float settleTime = Mathf.Max(0.1f, duration - overshootTime);

        while (elapsed < settleTime)
        {
            if (target == null)
                yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / settleTime);
            float scale = Mathf.Lerp(appearOvershootScale, 1f, EaseOut(t));
            target.localScale = baseScale * scale;
            yield return null;
        }

        if (target != null)
            target.localScale = baseScale;
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.7f;
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    private static float EaseOut(float t)
    {
        return 1f - (1f - t) * (1f - t);
    }
}
