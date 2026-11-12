using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed partial class FakebookPageController : MonoBehaviour, IProgramBrowserHistoryPage, IProgramBrowserDocumentPage, ICanvasElement
{
    // Keep the three columns together in a centered, fixed-width layout.
    private const float ColumnWidth = 258 + 600 + 330;
    private const float ColumnGap = 48;
    private const float FeedOffset = -36;
    private const float TurnPause = .5f;
    public const float ElementScale = 1.3f;
    public const float TextScale = 1.5f;
    public const float MinimumDocumentWidth = 1872f;
    public FakebookContent content;
    public TMP_FontAsset font;
    [SerializeField] private VolFxUIDitherEffect photoEffectTemplate;
    [SerializeField] private Sprite linkDialogPanel, linkDialogButton;
    [SerializeField] private Sprite linkDialogTitleBar, linkDialogClose;
    [SerializeField] private TMP_FontAsset linkDialogTitleFont;
    [SerializeField] private RectTransform contentWrapper;
    [SerializeField, Min(1f)] private float incomingDelayMultiplier = 2f;
    private FakebookUI ui;
    private RectTransform header, feed, dock, logoRect, messagesLink, messagesUnreadDot, incomingNotification, notificationAvatar, typingBubble;
    private CanvasGroup messagesUnreadGroup;
    private TMP_Text notificationTitle, notificationPreview;
    private float unreadBlinkStartedAt, notificationHideAt;
    private string notificationConversationId;
    private readonly GameObject[] typingDots = new GameObject[3];
    private float chatBodyHeight, typingStartedAt;
    private int typingDotCount;
    private RectTransform contactTypingBubble, contactTypingAvatar;
    private readonly GameObject[] contactTypingDots = new GameObject[3];
    private float contactTypingAt;
    private int contactTypingDotCount;
    private RectTransform inputCaret;
    private bool caretHasDraft, caretFocused, caretPositionDirty;
    private float caretBlinkStartedAt;
    private TMP_FontAsset caretFont;
    private Component selectedTextControl;
    private int textSelectionFrame = -1, textInputBlockedFrame = -1;
    private bool textInputWasEditing;
    private ScrollRect profileScroll, chatScroll, browserScroll;
    private TMP_Text chatTitle, inputText;
    private float composerTextHeight = 44f;
    private Button inputButton, sendButton, backButton;
    private OSProgramWindow window;
    private OSProgramManager manager;
    private ProgramBrowserController browser;
    private string progressJson;
    private FakebookProgress.Snapshot progress;
    private readonly List<CanvasGroup> inputGroups = new List<CanvasGroup>();
    private FakebookProgress.ViewState view;
    private readonly Dictionary<string, RectTransform> postRects = new Dictionary<string, RectTransform>();
    private readonly Vector3[] corners = new Vector3[4];
    private string renderedChat;
    private sealed class TurnTiming
    {
        public string messageId;
        public float typingAt, deliverAt;
    }
    private readonly Dictionary<string, TurnTiming> turnTimings = new Dictionary<string, TurnTiming>();
    private System.Random inputRandom = new System.Random();
    private readonly FakebookChatEntrance chatEntrance = new FakebookChatEntrance();
    private readonly FakebookChatEntrance notificationEntrance = new FakebookChatEntrance();
    private sealed class ChatRow
    {
        public RectTransform bubble, avatar;
        public bool fromPlayer, system;
    }
    private readonly Dictionary<string, ChatRow> chatRows = new Dictionary<string, ChatRow>();
    private readonly List<ChatRow> orderedChatRows = new List<ChatRow>();
    private const float ConversationEndedDelay = 2f;
    private readonly Dictionary<string, float> conversationEndedNoticeAt = new Dictionary<string, float>();
    private readonly HashSet<string> readyConversationEndedNotices = new HashSet<string>();
    private ChatRow conversationEndedRow;
    private string renderedConversationId, playerPromptKey, contactPromptKey;
    private bool initialized, progressDirty, restoringScroll, endingStarted;
    private int restoreAfterFrame;
    private float chatScrollTarget;
    private int restoreChatAfterFrame = -1;
    public float DocumentHeight { get; private set; } = 900;
    public string BrowserHistoryStateKey => "browser.fakebook";
    public event Action BrowserHistoryStateChanged;
    public event Action<RectTransform> BrowserRevealRequested;

    private void Awake() { if (content != null) Initialize(); }
    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        WebRuntime.Changed += OnWebChanged;
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        EndingController.AnyEndingStarted += OnEndingStarted;
        // Another window may have advanced the conversation while this one was inactive.
        renderedChat = null;
        progressDirty = true;
        turnTimings.Clear();
        if (initialized && EnsureUiFactory()) RenderProfile();
        if (initialized && incomingNotification != null)
        {
            LocalizedFontManager.RegisterHierarchy(incomingNotification);
            LayoutIncomingNotificationText();
        }
    }
    private void OnDisable()
    {
        if (linkConfirmation != null) linkConfirmation.Close();
        autoOpenTimers.Clear();
        postReadTimers.Clear();
        CanvasUpdateRegistry.UnRegisterCanvasElementForRebuild(this);
        FinishChatAnimations();
        HideIncomingNotification();
        StopIncoming();
        WebRuntime.Changed -= OnWebChanged;
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        EndingController.AnyEndingStarted -= OnEndingStarted;
    }

    // Also used by the editor preview and integration tests.
    public void Initialize()
    {
        if (initialized || content == null) return;
        initialized = true;
        ui = new FakebookUI(font != null ? font : TMP_Settings.defaultFontAsset, photoEffectTemplate, TextScale / ElementScale);
        view = Application.isPlaying
            ? FakebookProgress.Parse<FakebookProgress.ViewState>(WebsiteSessionState.GetString(FakebookProgress.Site, FakebookProgress.ViewKey))
            : null;
        view = view ?? new FakebookProgress.ViewState();
        ValidateView();
        window = GetComponentInParent<OSProgramWindow>();
        manager = FindFirstObjectByType<OSProgramManager>();
        browserScroll = GetComponentInParent<ScrollRect>();
        browser = GetComponentInParent<ProgramBrowserController>();
        if (contentWrapper == null)
            contentWrapper = GetComponent<ProgramBrowserPageLayout>().ContentWrapper;
        ui.Fill((RectTransform)transform, FakebookUI.Paper, 0);
        BuildShell();
        RenderProfile();
        RenderChat();
        BuildLogin();
        RefreshLogin();
        LocalizedFontManager.RegisterHierarchy(transform);
        QueueScrollRestore();
        if (browserScroll != null) browserScroll.onValueChanged.AddListener(OnBrowserScroll);
    }

    private void ValidateView()
    {
        if (content.FindProfile(view.profileId) == null)
            view.profileId = content.FindProfile(content.homeProfileId)?.id
                ?? (content.profiles.Count > 0 ? content.profiles[0].id : string.Empty);
        if (content.FindConversation(view.conversationId) == null) view.conversationId = string.Empty;
    }

    private void BuildShell()
    {
        feed = ui.Rect(contentWrapper, "Feed", 0, 96, 600, 900);
        feed.anchorMin = feed.anchorMax = feed.pivot = new Vector2(.5f, 1);
        feed.anchoredPosition = new Vector2(FeedOffset, -96) * ElementScale;
        feed.localScale = Vector3.one * ElementScale;

        header = ui.Card(contentWrapper, "FakebookHeader", 0, 0, 1440, 76, FakebookUI.Paper, 0);
        header.anchorMin = header.anchorMax = header.pivot = new Vector2(.5f, 1);
        header.sizeDelta = new Vector2(MinimumDocumentWidth / ElementScale, 76);
        header.localScale = Vector3.one * ElementScale;
        header.gameObject.AddComponent<BrowserOverlayElement>();
        if (content.logo != null)
        {
            var logo = ui.Rect(header, "Logo", 0, 18, 178, 40).gameObject.AddComponent<Image>();
            logoRect = logo.rectTransform;
            logo.rectTransform.anchorMin = logo.rectTransform.anchorMax = new Vector2(.5f, 1);
            logo.sprite = content.logo;
            logo.color = content.logoColor;
            logo.preserveAspect = true;
            ui.Button(logo.rectTransform, () => SelectProfile(content.homeProfileId), logo);
        }
        else
        {
            var logo = ui.TextButton(header, "Logo", "fakebook", 0, 10, 195, 54,
                () => SelectProfile(content.homeProfileId), null, FakebookUI.Blue, 35).GetComponent<RectTransform>();
            logoRect = logo;
            var label = logo.GetComponentInChildren<TMP_Text>();
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            logo.anchorMin = logo.anchorMax = new Vector2(.5f, 1);
        }
        if (content.messageIcon != null)
        {
            var icon = ui.Rect(contentWrapper, "OpenMessages", 0, 0, 76, 72).gameObject.AddComponent<Image>();
            icon.sprite = content.messageIcon;
            icon.preserveAspect = true;
            ui.Button(icon.rectTransform, OpenMessages, icon);
            messagesLink = icon.rectTransform;
        }
        else
        {
            messagesLink = ui.TextButton(contentWrapper, "OpenMessages", content.messages.Resolve(), 0, 0, 114, 36,
                OpenMessages, null, FakebookUI.Blue).GetComponent<RectTransform>();
        }
        messagesLink.anchorMin = messagesLink.anchorMax = messagesLink.pivot = new Vector2(1, 0);
        messagesLink.localScale = Vector3.one * ElementScale;
        messagesLink.gameObject.AddComponent<BrowserOverlayElement>();
        messagesUnreadDot = ui.Card(messagesLink, "UnreadDot", 0, 0, 10, 10,
            new Color32(217, 45, 54, 255), 5);
        messagesUnreadDot.anchorMin = messagesUnreadDot.anchorMax = new Vector2(1, 1);
        messagesUnreadDot.pivot = new Vector2(.5f, .5f);
        messagesUnreadDot.anchoredPosition = new Vector2(-7, -7);
        messagesUnreadDot.GetComponent<Graphic>().raycastTarget = false;
        messagesUnreadGroup = messagesUnreadDot.gameObject.AddComponent<CanvasGroup>();
        messagesUnreadDot.gameObject.SetActive(false);

        incomingNotification = ui.Card(contentWrapper, "IncomingMessageNotification", 0, 0, 300, 78,
            Color.white, 14);
        incomingNotification.anchorMin = incomingNotification.anchorMax = incomingNotification.pivot = new Vector2(1, 1);
        incomingNotification.localScale = Vector3.one * ElementScale;
        incomingNotification.gameObject.AddComponent<BrowserOverlayElement>();
        ui.Elevation(incomingNotification, 16, .18f, .10f);
        // CJK font profiles have taller line metrics than the base Pretendard
        // font. Ellipsis suppresses the whole line when its rect is even slightly
        // shorter than one glyph line, so reserve enough vertical room here.
        notificationTitle = ui.Text(incomingNotification, "Sender", "", 68, 4, 208, 18, null, true, 34);
        notificationTitle.fontStyle = FontStyles.Bold;
        notificationTitle.fontWeight = FontWeight.Bold;
        notificationTitle.alignment = TextAlignmentOptions.MidlineLeft;
        notificationTitle.textWrappingMode = TextWrappingModes.NoWrap;
        notificationTitle.overflowMode = TextOverflowModes.Ellipsis;
        notificationPreview = ui.Text(incomingNotification, "Preview", "", 68, 39, 208, 15,
            FakebookUI.Muted, false, 30);
        notificationPreview.textWrappingMode = TextWrappingModes.NoWrap;
        notificationPreview.overflowMode = TextOverflowModes.Ellipsis;
        LayoutIncomingNotificationText();
        ui.Button(incomingNotification, OpenIncomingNotification);
        incomingNotification.gameObject.SetActive(false);

        profileScroll = ui.Scroll(contentWrapper, "ProfileSidebar", 0, 96, 258, 600);
        ((RectTransform)profileScroll.transform).anchorMin = ((RectTransform)profileScroll.transform).anchorMax = new Vector2(.5f, 1);
        // The sidebar is a compact profile card rather than a second document. Keep
        // every profile line visible together and reserve no space for a scrollbar.
        profileScroll.horizontal = false;
        profileScroll.vertical = false;
        profileScroll.scrollSensitivity = 0;
        if (profileScroll.verticalScrollbar != null)
            profileScroll.verticalScrollbar.gameObject.SetActive(false);
        if (profileScroll.viewport != null)
            FakebookUI.Stretch(profileScroll.viewport);
        profileScroll.gameObject.AddComponent<BrowserOverlayElement>();
        profileScroll.transform.localScale = Vector3.one * ElementScale;
        // The profile sidebar is mounted outside the document hierarchy. Associate it
        // with the feed so a profile navigation reveals both halves as one page.
        feed.gameObject.AddComponent<ProgramBrowserRevealGroup>()
            .SetRoots(profileScroll.content, feed);

        dock = ui.Card(contentWrapper, "MessageDock", -362, 16, 330, 590, Color.white, 18);
        dock.anchorMin = dock.anchorMax = new Vector2(1, 0);
        dock.pivot = new Vector2(1, 0);
        dock.localScale = Vector3.one * ElementScale;
        dock.gameObject.AddComponent<BrowserOverlayElement>();
        ui.Elevation(dock, 22, .20f, .10f);
        backButton = ui.IconButton(dock, "BackToContacts", FakebookIconGraphic.Symbol.Back, 10, 9, 34, 40, ShowContacts);
        chatTitle = ui.Text(dock, "ChatTitle", "", 52, 18, 220, 19, null, true, 34);
        chatTitle.overflowMode = TextOverflowModes.Ellipsis;
        ui.IconButton(dock, "CloseMessages", FakebookIconGraphic.Symbol.Close, 288, 9, 34, 40, CloseMessages);
        chatScroll = ui.Scroll(dock, "ChatScroll", 8, 62, 314, 440);
        FakebookUI.Stretch((RectTransform)chatScroll.transform, 8, 62, 8, 90);
        chatScroll.onValueChanged.AddListener(OnChatScroll);
        var input = ui.Card(dock, "Composer", 0, 0, 330, 84, FakebookUI.Paper, 18);
        input.anchorMin = input.anchorMax = input.pivot = Vector2.zero;
        var line = ui.Card(input, "Divider", 0, 0, 330, 1, FakebookUI.Grey, 0);
        inputButton = ui.TextButton(input, "ScriptedInput", "", 12, 6, 256, 54, FocusInput);
        inputButton.gameObject.AddComponent<RectMask2D>();
        inputText = ui.Text(inputButton.transform, "Draft", "", 4, 6, 246, 15, FakebookUI.Ink, false, 44);
        inputText.overflowMode = TextOverflowModes.Overflow;
        inputText.margin = new Vector4(2, 0, 4, 0);
        inputCaret = ui.Card(inputText.transform, "InputCaret", 0, 0, 2, 16, FakebookUI.Ink, 0);
        inputCaret.GetComponent<Graphic>().raycastTarget = false;
        inputCaret.gameObject.SetActive(false);
        sendButton = ui.IconButton(input, "Send", FakebookIconGraphic.Symbol.Send, 280, 14, 34, 34, Send, FakebookUI.Blue, Color.white);
        var sendRect = (RectTransform)sendButton.transform;
        sendRect.anchorMin = sendRect.anchorMax = Vector2.zero;
        sendRect.anchoredPosition = new Vector2(280, 70);
        ui.SubtleOutline(dock);
        header.SetAsLastSibling();
        ResizeOverlays();
    }

    private void RenderProfile()
    {
        EnsureUiFactory();
        FakebookUI.Clear(profileScroll.content);
        FakebookUI.Clear(feed);
        postRects.Clear();
        postBodies.Clear();
        postReadTimers.Clear();
        var profile = content.FindProfile(view.profileId);
        if (profile == null) { DocumentHeight = 300 * ElementScale; return; }
        ui.Avatar(profileScroll.content, "ProfileAvatar", profile.displayName.Resolve(), profile.avatar,
            profile.avatarColor, 12, 12, 208);
        var name = ui.Text(profileScroll.content, "ProfileName", profile.displayName.Resolve(), 12, 240, 228, 32, null, true);
        float y = 240 + name.rectTransform.sizeDelta.y + 14;
        ui.Text(profileScroll.content, "Followers", content.followers.Resolve().Replace("{0}", profile.followerCount.ToString("N0")),
            12, y, 228, 16, FakebookUI.Muted, true);
        y += 52;
        foreach (var intro in profile.introduction)
        {
            var text = ui.Text(profileScroll.content, "Introduction", intro.Resolve(), 12, y, 228, 15);
            BindMentions(text, intro.Resolve());
            y += text.rectTransform.sizeDelta.y + 13;
        }
        profileScroll.content.sizeDelta = new Vector2(0, y + 24);
        FitProfileSidebar();
        float feedY = 0;
        foreach (var post in content.posts)
        {
            if (post == null || post.profileId != profile.id || !FakebookProgress.IsPublished(post, ReadProgress())) continue;
            var card = ui.Card(feed, "Post_" + post.id, 0, feedY, 600, 180, Color.white, 12);
            ui.Elevation(card);
            ui.Avatar(card, "AuthorAvatar", profile.displayName.Resolve(), profile.avatar, profile.avatarColor,
                18, 18, 38, () => SelectProfile(profile.id));
            var authorLink = ui.TextButton(card, "Author", profile.displayName.Resolve(), 61, 13, 260, 27,
                () => SelectProfile(profile.id), null, FakebookUI.Ink, 16);
            authorLink.GetComponentInChildren<TMP_Text>().alignment = TextAlignmentOptions.MidlineLeft;
            ui.Text(card, "Timestamp", post.timestamp.Resolve(), 69, 42, 300, 12, FakebookUI.Muted);
            float bodyY = 75;
            string bodyText = post.body.Resolve();
            if (!string.IsNullOrWhiteSpace(bodyText))
            {
                var body = ui.Text(card, "Body", bodyText, 18, bodyY, 564, 18);
                BindMentions(body, bodyText);
                postBodies[post.id] = body.rectTransform;
                bodyY += body.rectTransform.sizeDelta.y + 18;
            }
            if (post.externalCard != null && post.externalCard.enabled && !string.IsNullOrEmpty(post.externalCard.url))
                bodyY = BuildExternalCard(card, post.externalCard, bodyY);
            if (post.image != null)
            {
                float height = Mathf.Min(1000, 600 * post.image.rect.height / Mathf.Max(1, post.image.rect.width));
                var image = ui.Rect(card, "PostImage", 0, bodyY, 600, height).gameObject.AddComponent<Image>();
                image.sprite = post.image;
                image.preserveAspect = true;
                image.raycastTarget = false;
                ui.ApplyPhotoEffect(image);
                bodyY += height + 20;
            }
            else if (post.placeholderImage)
            {
                BuildPlaceholder(card, bodyY);
                bodyY += 360;
            }
            foreach (var comment in post.comments)
            {
                string target = comment.profileId;
                var linkedProfile = content.FindProfile(target);
                bool linked = linkedProfile != null;
                ui.Avatar(card, "CommentAvatar", comment.author.Resolve(), comment.avatar != null ? comment.avatar : linkedProfile?.avatar,
                    linked ? linkedProfile.avatarColor : new Color32(167, 181, 194, 255), 18, bodyY, 36,
                    linked ? (Action)(() => SelectProfile(target)) : null);
                var author = ui.Text(card, "CommentAuthor", comment.author.Resolve(), 68, bodyY - 1, 508, 15, null, true);
                float headerHeight = author.rectTransform.sizeDelta.y;
                string timestamp = comment.timestamp?.Resolve();
                if (!string.IsNullOrWhiteSpace(timestamp))
                {
                    float authorWidth = Mathf.Clamp(Mathf.Ceil(author.preferredWidth) + 2, 1, 380);
                    headerHeight = Mathf.Ceil(author.GetPreferredValues(author.text, authorWidth, 0).y) + 2;
                    author.rectTransform.sizeDelta = new Vector2(authorWidth, headerHeight);
                    var date = ui.Text(card, "CommentTimestamp", timestamp, 68 + authorWidth + 10,
                        bodyY + 1, 508 - authorWidth - 10, 12, FakebookUI.Muted);
                    headerHeight = Mathf.Max(headerHeight, date.rectTransform.sizeDelta.y + 2);
                }
                if (linked)
                {
                    author.raycastTarget = true;
                    ui.Button(author.rectTransform, () => SelectProfile(target), author);
                }
                var commentText = ui.Text(card, "CommentBody", comment.body.Resolve(), 68,
                    bodyY + headerHeight, 508, 16);
                BindMentions(commentText, comment.body.Resolve());
                bodyY += Mathf.Max(38, headerHeight + commentText.rectTransform.sizeDelta.y) + 16;
            }
            card.sizeDelta = new Vector2(600, bodyY + 10);
            ui.SubtleOutline(card);
            postRects[post.id] = card;
            feedY += card.sizeDelta.y + 22;
        }
        if (postRects.Count == 0) ui.Text(feed, "EmptyFeed", content.emptyFeed.Resolve(), 18, 20, 564, 18, FakebookUI.Muted);
        DocumentHeight = Mathf.Max(360, feedY + 120) * ElementScale;
        feed.sizeDelta = new Vector2(600, Mathf.Max(180, feedY));
        contentWrapper.sizeDelta = new Vector2(contentWrapper.sizeDelta.x, DocumentHeight);
        renderedFeed = FeedSignature();
        LocalizedFontManager.RegisterHierarchy(profileScroll.content);
        LocalizedFontManager.RegisterHierarchy(feed);
    }

    private void BuildPlaceholder(RectTransform parent, float y)
    {
        // A temporary, code-drawn postcard. Supplying Post.image replaces it entirely.
        var art = ui.Card(parent, "TemporaryPostcard", 0, y, 600, 340, new Color32(226, 232, 240, 255), 0);
        ui.Card(art, "Sun", 428, 48, 70, 70, new Color32(250, 223, 168, 255), 35);
        ui.Card(art, "DistantHill", -35, 207, 400, 260, new Color32(170, 193, 185, 255), 125);
        ui.Card(art, "NearHill", 260, 168, 430, 310, new Color32(131, 160, 157, 255), 150);
        art.gameObject.AddComponent<RectMask2D>();
        ui.Text(art, "PostcardTitle", "a little moment", 34, 34, 340, 28, new Color32(74, 95, 107, 255), true);
    }

    private FakebookConversation CurrentConversation
    {
        get
        {
            var conversation = content.FindConversation(view.conversationId);
            return FakebookProgress.IsActive(conversation, ReadProgress()) ? conversation : null;
        }
    }

    private void RenderChat()
    {
        if (EnsureUiFactory()) RenderProfile();
        var conversation = CurrentConversation;
        var snapshot = ReadProgress();
        var conversationState = conversation == null ? null : snapshot.Conversation(conversation.id);
        bool conversationEndedNoticeReady = ConversationEndedNoticeReady(conversation, conversationState, Time.time);
        string signature = conversation == null ? "contacts:" + JsonUtility.ToJson(snapshot)
            : conversation.id + ":" + string.Join(",", conversationState.delivered) + ":"
                + conversationState.completed + ":" + conversationEndedNoticeReady;
        bool showDock = IsLoggedIn && !view.chatClosed;
        dock.gameObject.SetActive(showDock);
        RefreshMessagesUnreadDot(snapshot);
        if (!showDock)
        {
            // Incoming messages continue to update their saved state while the dock is closed.
            // Defer their visual construction until the dock is active: TMP can report invalid
            // preferred sizes under an inactive hierarchy, leaving reopened bubbles clipped.
            renderedChat = null;
            return;
        }
        backButton.gameObject.SetActive(conversation != null);
        inputButton.transform.parent.gameObject.SetActive(conversation != null);
        FakebookUI.Stretch((RectTransform)chatScroll.transform, 8, 62, 8,
            conversation != null ? ((RectTransform)inputButton.transform.parent).rect.height + 6 : 10);
        chatTitle.text = conversation != null ? conversation.displayName.Resolve() : content.messages.Resolve();
        if (renderedChat == signature) { RefreshComposer(); return; }
        bool sameConversation = conversation != null && renderedChat != null && renderedConversationId == conversation.id;
        if (sameConversation)
            foreach (var id in chatRows.Keys)
                if (!snapshot.Conversation(conversation.id).delivered.Contains(id)) { sameConversation = false; break; }
        bool preserveReadingPosition = sameConversation && chatScroll.content.rect.height > chatScroll.viewport.rect.height + 1
            && chatScroll.verticalNormalizedPosition > .02f
            && !conversation.messages.Exists(m => m != null && m.fromPlayer
                && snapshot.Conversation(conversation.id).delivered.Contains(m.id) && !chatRows.ContainsKey(m.id));
        float readingOffset = Mathf.Max(0, chatScroll.content.anchoredPosition.y);
        if (!sameConversation)
        {
            chatEntrance.FinishAll();
            chatRows.Clear();
            orderedChatRows.Clear();
            playerPromptKey = contactPromptKey = null;
            FakebookUI.Clear(chatScroll.content);
            typingBubble = null;
            contactTypingBubble = contactTypingAvatar = null;
            conversationEndedRow = null;
        }
        renderedConversationId = conversation?.id;
        renderedChat = signature;
        float y = 4;
        if (conversation == null)
        {
            foreach (var contact in content.conversations)
            {
                if (!FakebookProgress.IsActive(contact, snapshot)) continue;
                var row = ui.Card(chatScroll.content, "Contact_" + contact.id, 2, y, 302, 76, Color.white, 8);
                ui.Avatar(row, "Avatar", contact.displayName.Resolve(), contact.avatar, contact.avatarColor, 12, 12, 46);
                var name = ui.Text(row, "Name", contact.displayName.Resolve(), 70, 13, 202, 16, null, true, 24);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
                var state = snapshot.Conversation(contact.id);
                var unread = ui.Card(row, "UnreadDot", 284, 22, 7, 7, new Color32(217, 79, 100, 255), 3.5f);
                unread.GetComponent<Graphic>().raycastTarget = false;
                unread.gameObject.SetActive(FakebookProgress.HasUnread(contact, state));
                var last = contact.messages.FindLast(m => state.delivered.Contains(m.id));
                var preview = ui.Text(row, "Preview", last?.body.Resolve() ?? content.sendMessage.Resolve(),
                    70, 39, 210, 13, FakebookUI.Muted, false, 22);
                preview.textWrappingMode = TextWrappingModes.NoWrap;
                preview.overflowMode = TextOverflowModes.Ellipsis;
                string id = contact.id;
                ui.Button(row, () => SelectConversation(id));
                y += 78;
            }
            if (y <= 4)
                ui.Text(chatScroll.content, "EmptyMessages", content.emptyMessages.Resolve(), 14, 12, 280, 16, FakebookUI.Muted);
            chatScrollTarget = 1;
        }
        else
        {
            var state = snapshot.Conversation(conversation.id);
            orderedChatRows.Clear();
            foreach (var message in conversation.messages)
            {
                if (!state.delivered.Contains(message.id)) continue;
                if (!chatRows.TryGetValue(message.id, out var row))
                    chatRows.Add(message.id, row = CreateMessageRow(conversation, message, y, sameConversation && CanAnimateChat()));
                orderedChatRows.Add(row);
                y += row.bubble.sizeDelta.y + 9;
            }
            if (conversationEndedNoticeReady)
            {
                if (conversationEndedRow == null) conversationEndedRow = CreateConversationEndedRow(y);
                orderedChatRows.Add(conversationEndedRow);
                y += conversationEndedRow.bubble.sizeDelta.y + 9;
            }
            chatScrollTarget = state.scroll;
            CreateTypingIndicators(conversation, y);
            LayoutChat();
            if (preserveReadingPosition)
            {
                float scrollableHeight = chatScroll.content.sizeDelta.y - chatScroll.viewport.rect.height;
                chatScrollTarget = scrollableHeight > 0 ? Mathf.Clamp01(1 - readingOffset / scrollableHeight) : 0;
            }
        }
        if (conversation == null)
        {
            chatBodyHeight = y + 12;
            chatScroll.content.sizeDelta = new Vector2(0, chatBodyHeight);
        }
        restoreChatAfterFrame = Time.frameCount + 1;
        RefreshComposer();
        LocalizedFontManager.RegisterHierarchy(dock);
    }

    private bool ConversationEndedNoticeReady(FakebookConversation conversation,
        FakebookProgress.ConversationState state, float now)
    {
        if (conversation == null) return false;
        if (state == null || !state.completed)
        {
            conversationEndedNoticeAt.Remove(conversation.id);
            readyConversationEndedNotices.Remove(conversation.id);
            return false;
        }
        if (readyConversationEndedNotices.Contains(conversation.id)) return true;
        if (!conversationEndedNoticeAt.TryGetValue(conversation.id, out float readyAt))
        {
            conversationEndedNoticeAt[conversation.id] = now + ConversationEndedDelay;
            return false;
        }
        if (now < readyAt) return false;
        conversationEndedNoticeAt.Remove(conversation.id);
        readyConversationEndedNotices.Add(conversation.id);
        return true;
    }

    private void RefreshConversationEndedNotice(float now)
    {
        var conversation = CurrentConversation;
        if (conversation == null || conversationEndedRow != null) return;
        var state = ReadProgress().Conversation(conversation.id);
        if (ConversationEndedNoticeReady(conversation, state, now)) RenderChat();
    }

    private void RefreshMessagesUnreadDot(FakebookProgress.Snapshot snapshot)
    {
        if (messagesUnreadDot == null) return;
        bool hasUnread = false;
        if (IsLoggedIn && view.chatClosed)
        {
            foreach (var conversation in content.conversations)
            {
                if (conversation == null || !FakebookProgress.IsActive(conversation, snapshot)) continue;
                if (!FakebookProgress.HasUnread(conversation, snapshot.Conversation(conversation.id))) continue;
                hasUnread = true;
                break;
            }
        }
        if (hasUnread && !messagesUnreadDot.gameObject.activeSelf) unreadBlinkStartedAt = Time.time;
        messagesUnreadDot.gameObject.SetActive(hasUnread);
        if (!hasUnread && messagesUnreadGroup != null) messagesUnreadGroup.alpha = 1;
    }

    private void UpdateMessagesUnreadBlink(float now)
    {
        if (messagesUnreadDot == null || messagesUnreadGroup == null || !messagesUnreadDot.gameObject.activeSelf) return;
        // Deliberately stepped instead of smoothly fading, matching the low-frame-rate UI motion.
        messagesUnreadGroup.alpha = Mathf.FloorToInt(Mathf.Max(0, now - unreadBlinkStartedAt) * 2) % 2 == 0 ? 1f : .18f;
    }

    private void ShowIncomingNotification(FakebookConversation conversation, FakebookMessage message)
    {
        if (incomingNotification == null || conversation == null || message == null) return;
        if (!view.chatClosed && CurrentConversation == conversation) return;
        notificationEntrance.FinishAll();
        if (notificationAvatar != null)
        {
            notificationAvatar.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(notificationAvatar.gameObject); else DestroyImmediate(notificationAvatar.gameObject);
        }
        notificationAvatar = ui.Avatar(incomingNotification, "Avatar", conversation.displayName.Resolve(),
            conversation.avatar, conversation.avatarColor, 14, 18, 42);
        notificationTitle.text = conversation.displayName.Resolve();
        notificationPreview.text = message.body.Resolve();
        // This card is mounted outside the page hierarchy by the browser. Apply
        // the active locale's font here as well as during locale changes; otherwise
        // CJK text can remain on the previous locale's atlas and render as blank.
        LocalizedFontManager.RegisterHierarchy(incomingNotification);
        // Also repair cards that survived a script/domain reload with the old,
        // shorter bounds.
        LayoutIncomingNotificationText();
        notificationConversationId = conversation.id;
        notificationHideAt = Time.time + 5f;
        incomingNotification.gameObject.SetActive(true);
        // The fixed white header is mounted after this card and otherwise draws over
        // most of it. Promote each arriving notification above every page overlay.
        incomingNotification.SetAsLastSibling();
        PositionAtViewportTopRight(incomingNotification, new Vector2(-64, -16) * ElementScale);
        notificationEntrance.Bind("incoming:" + conversation.id + "/" + message.id,
            incomingNotification, true, Application.isPlaying);
    }

    private void LayoutIncomingNotificationText()
    {
        if (notificationTitle != null)
        {
            RectTransform title = notificationTitle.rectTransform;
            title.anchoredPosition = new Vector2(68, -4);
            title.sizeDelta = new Vector2(208, 34);
        }
        if (notificationPreview != null)
        {
            RectTransform preview = notificationPreview.rectTransform;
            preview.anchoredPosition = new Vector2(68, -39);
            preview.sizeDelta = new Vector2(208, 30);
        }
    }

    private void PresentIncomingMessage(FakebookConversation conversation, FakebookMessage message)
    {
        if (Application.isPlaying)
        {
            SoundEventRouter.Raise(SoundEventIds.ChatContactMessageAppeared);
            if (view.chatClosed || CurrentConversation != conversation)
                SoundEventRouter.Raise(SoundEventIds.ChatMessageReceived);
        }
        ShowIncomingNotification(conversation, message);
    }

    private void OpenIncomingNotification()
    {
        string id = notificationConversationId;
        HideIncomingNotification();
        if (!string.IsNullOrEmpty(id)) SelectConversation(id);
    }

    private void HideIncomingNotification()
    {
        notificationEntrance.FinishAll();
        notificationConversationId = null;
        if (incomingNotification != null) incomingNotification.gameObject.SetActive(false);
    }

    private ChatRow CreateMessageRow(FakebookConversation conversation, FakebookMessage message, float y, bool animate)
    {
        string body = message.body.Resolve();
        var measure = ui.Text(chatScroll.content, "Measure", body, 0, 0, 226, 15);
        float width = Mathf.Clamp(measure.GetPreferredValues(body, 226, 0).x + 22, 68, 248);
        float height = Mathf.Max(40, Mathf.Ceil(measure.GetPreferredValues(body, width - 22, 0).y + 18));
        measure.gameObject.SetActive(false);
        if (Application.isPlaying) Destroy(measure.gameObject); else DestroyImmediate(measure.gameObject);

        var bubble = message.fromPlayer ? typingBubble : contactTypingBubble;
        string promptKey = message.fromPlayer ? playerPromptKey : contactPromptKey;
        bool promote = bubble != null && bubble.gameObject.activeSelf
            && promptKey == (message.fromPlayer ? "player" : "contact") + "-typing:" + conversation.id + "/" + message.id;
        RectTransform avatar = null;
        if (promote)
        {
            // Keep both root objects alive: remove only the dots, never the bubble or avatar.
            chatEntrance.Finish(bubble);
            FakebookUI.Clear(bubble);
            bubble.name = "Message_" + message.id;
            if (message.fromPlayer) { typingBubble = null; playerPromptKey = null; }
            else
            {
                avatar = contactTypingAvatar;
                chatEntrance.Finish(avatar);
                avatar.name = "Sender_" + message.id;
                contactTypingBubble = contactTypingAvatar = null;
                contactPromptKey = null;
            }
        }
        else
        {
            bubble = ui.Card(chatScroll.content, "Message_" + message.id, message.fromPlayer ? 304 - width : 47,
                y, width, height, message.fromPlayer ? FakebookUI.Blue : FakebookUI.Grey, 20);
            if (!message.fromPlayer)
                avatar = ui.Avatar(chatScroll.content, "Sender_" + message.id, conversation.displayName.Resolve(),
                    conversation.avatar, conversation.avatarColor, 6, y + 8, 32);
        }
        // Reserve the complete message size before its entrance; only the bubble
        // slides/fades. The retained avatar stays fully visible at its original position.
        bubble.sizeDelta = new Vector2(width, height);
        bubble.anchoredPosition = new Vector2(message.fromPlayer ? 304 - width : 47, -y);
        var clip = ui.Rect(bubble, "TextClip", 0, 0, width, height);
        FakebookUI.Stretch(clip, 6, 3, 6, 3);
        clip.gameObject.AddComponent<RectMask2D>();
        var bodyText = ui.Text(clip, "Body", body, 5, 4, width - 22, 15,
            message.fromPlayer ? Color.white : FakebookUI.Ink, false, height - 14);
        // Center the visible glyphs in the bubble, including short single-line replies.
        bodyText.alignment = TextAlignmentOptions.MidlineLeft;
        chatEntrance.Bind("message:" + conversation.id + "/" + message.id, bubble, message.fromPlayer, animate);
        return new ChatRow { bubble = bubble, avatar = avatar, fromPlayer = message.fromPlayer };
    }

    private ChatRow CreateConversationEndedRow(float y)
    {
        string body = content.conversationEnded.Resolve();
        var measure = ui.Text(chatScroll.content, "Measure", body, 0, 0, 260, 15);
        float width = Mathf.Clamp(measure.GetPreferredValues(body, 260, 0).x + 26, 120, 280);
        float height = Mathf.Max(40, Mathf.Ceil(measure.GetPreferredValues(body, width - 22, 0).y + 18));
        measure.gameObject.SetActive(false);
        if (Application.isPlaying) Destroy(measure.gameObject); else DestroyImmediate(measure.gameObject);

        var bubble = ui.Card(chatScroll.content, "ConversationEnded", (304 - width) / 2, y,
            width, height, FakebookUI.Grey, 20);
        var bodyText = ui.Text(bubble, "Body", body, 11, 4, width - 22, 15, FakebookUI.Muted, false, height - 8);
        bodyText.alignment = TextAlignmentOptions.Midline;
        return new ChatRow { bubble = bubble, system = true };
    }

    private void CreateTypingIndicators(FakebookConversation conversation, float y)
    {
        if (typingBubble == null)
        {
            typingBubble = ui.Card(chatScroll.content, "PlayerTyping", 236, y, 68, 40, FakebookUI.Blue, 20);
            typingBubble.GetComponent<Graphic>().raycastTarget = false;
            for (int i = 0; i < typingDots.Length; i++)
            {
                var dot = ui.Card(typingBubble, "Dot" + (i + 1), 17 + i * 14, 17, 6, 6, Color.white, 3);
                dot.GetComponent<Graphic>().raycastTarget = false;
                typingDots[i] = dot.gameObject;
            }
            typingBubble.gameObject.SetActive(false);
        }
        if (contactTypingBubble == null)
        {
            contactTypingBubble = ui.Card(chatScroll.content, "ContactTyping", 47, y, 68, 40, FakebookUI.Grey, 20);
            contactTypingBubble.GetComponent<Graphic>().raycastTarget = false;
            contactTypingAvatar = ui.Avatar(chatScroll.content, "ContactTypingAvatar", conversation.displayName.Resolve(),
                conversation.avatar, conversation.avatarColor, 6, y + 8, 32);
            for (int i = 0; i < contactTypingDots.Length; i++)
            {
                var dot = ui.Card(contactTypingBubble, "Dot" + (i + 1), 17 + i * 14, 17, 6, 6, FakebookUI.Muted, 3);
                dot.GetComponent<Graphic>().raycastTarget = false;
                contactTypingDots[i] = dot.gameObject;
            }
            contactTypingBubble.gameObject.SetActive(false);
            contactTypingAvatar.gameObject.SetActive(false);
        }
    }

    private void LayoutChat()
    {
        if (chatScroll == null || CurrentConversation == null) return;
        float y = 4;
        foreach (var row in orderedChatRows)
        {
            float x = row.system ? (304 - row.bubble.sizeDelta.x) / 2
                : row.fromPlayer ? 304 - row.bubble.sizeDelta.x : 47;
            chatEntrance.MoveOrigin(row.bubble, new Vector2(x, -y));
            if (row.avatar != null) row.avatar.anchoredPosition = new Vector2(6, -y - 8);
            y += row.bubble.sizeDelta.y + 9;
        }
        chatEntrance.MoveOrigin(typingBubble, new Vector2(236, -y));
        chatEntrance.MoveOrigin(contactTypingBubble, new Vector2(47, -y));
        chatEntrance.MoveOrigin(contactTypingAvatar, new Vector2(6, -y - 8));
        chatBodyHeight = y + 12;
        UpdateChatHeight();
    }

    private void UpdateChatHeight()
    {
        bool prompt = (typingBubble != null && typingBubble.gameObject.activeSelf)
            || (contactTypingBubble != null && contactTypingBubble.gameObject.activeSelf);
        chatScroll.content.sizeDelta = new Vector2(0, chatBodyHeight + (prompt ? 49 : 0));
    }

    private void FinishChatAnimations()
    {
        chatEntrance.FinishAll();
    }

    private void RefreshComposer()
    {
        var conversation = CurrentConversation;
        if (conversation == null)
        {
            caretFocused = false;
            inputCaret.gameObject.SetActive(false);
            composerTextHeight = 44;
            UpdateComposerLayout(0);
            return;
        }
        var state = ReadProgress().Conversation(conversation.id);
        var next = FakebookProgress.Next(conversation, state, ReadProgress());
        bool player = next != null && next.fromPlayer && CanUseTurn(conversation, next, Time.time);
        var pending = FakebookProgress.Pending(conversation, state);
        string draft = FakebookProgress.Draft(next, state);
        string displayed = !string.IsNullOrEmpty(draft) ? draft : pending == null ? string.Empty
            : player ? content.messagePlaceholder.Resolve() : string.Empty;
        if (inputText.text != displayed || caretHasDraft != (draft.Length > 0))
        {
            caretHasDraft = draft.Length > 0;
            caretPositionDirty = true;
            caretBlinkStartedAt = Time.time;
        }
        inputText.text = displayed;
        inputText.color = draft.Length > 0 ? FakebookUI.Ink : FakebookUI.Muted;
        inputButton.interactable = player;
        sendButton.interactable = player && FakebookProgress.Ready(next, state);
        RefreshFlowAction(conversation, pending);
        // TMP's explicit-width measurement expects the usable width, excluding
        // the RectTransform margins. Measuring the full rect can count two lines
        // while the displayed draft already wraps onto a clipped third line.
        float textWidth = Mathf.Max(1, inputText.rectTransform.rect.width - inputText.margin.x - inputText.margin.z);
        composerTextHeight = inputButton.gameObject.activeSelf && draft.Length > 0
            ? Mathf.Max(44, Mathf.Ceil(inputText.GetPreferredValues(displayed, textWidth, 0).y) + 2)
            : 44;
        UpdateComposerLayout(0);
        RefreshTypingIndicators(Time.time);
        UpdateInputCaret(Time.time);
    }

    private void UpdateComposerLayout(float delta)
    {
        if (inputText == null) return;
        var composer = (RectTransform)inputButton.transform.parent;
        // Leave room for the title and at least a few lines of chat. Extremely
        // long drafts follow their last line inside the clipped input area.
        float maximum = Mathf.Max(84, dock.rect.height - 128);
        float target = Mathf.Clamp(composerTextHeight + 40, 84, maximum);
        float height = Application.isPlaying && composer.gameObject.activeInHierarchy
            ? Mathf.MoveTowards(composer.rect.height, target, 800 * delta) : target;
        if (!Mathf.Approximately(composer.rect.height, height))
        {
            bool wasAtBottom = chatScroll.verticalNormalizedPosition <= .02f
                || chatScroll.content.rect.height <= chatScroll.viewport.rect.height + 1;
            composer.sizeDelta = new Vector2(330, height);
            ((RectTransform)inputButton.transform).sizeDelta = new Vector2(256, height - 30);
            if (wasAtBottom && CurrentConversation != null)
            {
                chatScrollTarget = 0;
                restoreChatAfterFrame = Time.frameCount + 1;
            }
            caretPositionDirty = true;
        }
        inputText.rectTransform.sizeDelta = new Vector2(246, composerTextHeight);
        inputText.rectTransform.anchoredPosition = new Vector2(4, -6 + Mathf.Max(0, composerTextHeight - (height - 40)));
        FakebookUI.Stretch((RectTransform)chatScroll.transform, 8, 62, 8,
            CurrentConversation != null ? height + 6 : 10);
    }

    private TurnTiming GetTurnTiming(FakebookConversation conversation, FakebookMessage next, float now)
    {
        if (!turnTimings.TryGetValue(conversation.id, out var timing) || timing.messageId != next.id)
        {
            timing = new TurnTiming
            {
                messageId = next.id,
                typingAt = now + TurnPause,
                // Preserve the existing reading/typing pace, including longer authored waits.
                deliverAt = now + Mathf.Max(next.delay,
                    ChatLine.CalculateAutoDelay(next.body.Resolve()) * Mathf.Max(1f, incomingDelayMultiplier))
            };
            turnTimings[conversation.id] = timing;
        }
        return timing;
    }

    private void RefreshTypingIndicators(float now)
    {
        var conversation = CurrentConversation;
        var next = conversation == null ? null : FakebookProgress.Next(conversation, ReadProgress().Conversation(conversation.id), ReadProgress());
        if (view.chatClosed || next == null) { SetTypingIndicators(false, false); return; }
        // A player prompt starts even without keyboard input. Incoming timers are
        // started by the receiver, independently of the selected conversation.
        TurnTiming timing = null;
        if (next.fromPlayer) timing = GetTurnTiming(conversation, next, now);
        else if (turnTimings.TryGetValue(conversation.id, out var incoming) && incoming.messageId == next.id) timing = incoming;
        bool ready = timing != null && now >= timing.typingAt;
        if (timing != null && !next.fromPlayer) contactTypingAt = timing.typingAt;
        SetTypingIndicators(ready && next.fromPlayer, ready && !next.fromPlayer);
    }

    private void UpdateInputCaret(float now)
    {
        bool focused = !view.chatClosed && CurrentConversation != null && InputHasFocus();
        if (focused && !caretFocused)
        {
            caretPositionDirty = true;
            caretBlinkStartedAt = now;
        }
        caretFocused = focused;
        if (focused && (caretPositionDirty || inputText.havePropertiesChanged || caretFont != inputText.font)) PositionInputCaret();
        bool visible = focused && Mathf.Repeat(Mathf.Max(0, now - caretBlinkStartedAt), 1f) < .5f;
        if (inputCaret.gameObject.activeSelf != visible) inputCaret.gameObject.SetActive(visible);
    }

    private void PositionInputCaret()
    {
        // Use the rendered glyph metrics so wrapping, localized fonts and ellipsis
        // are reflected without appending a fake character to the saved draft.
        inputText.ForceMeshUpdate();
        Rect rect = inputText.rectTransform.rect;
        var info = inputText.textInfo;
        float x = rect.xMin;
        int lineIndex = 0;
        if (caretHasDraft)
        {
            for (int i = 0; i < info.characterCount; i++)
            {
                var character = info.characterInfo[i];
                if (character.character == '\u0003') break;
                if (!character.isVisible && !char.IsWhiteSpace(character.character)) continue;
                x = character.xAdvance + 1;
                lineIndex = character.lineNumber;
            }
        }
        float height = inputText.fontSize;
        float top = rect.yMax;
        if (info.lineCount > 0)
        {
            var line = info.lineInfo[Mathf.Clamp(lineIndex, 0, info.lineCount - 1)];
            height = Mathf.Clamp(line.ascender - line.descender, inputText.fontSize, rect.height);
            top = Mathf.Clamp(line.ascender, rect.yMin + height, rect.yMax);
        }
        inputCaret.sizeDelta = new Vector2(2, height);
        inputCaret.anchoredPosition = new Vector2(Mathf.Clamp(x, rect.xMin, rect.xMax - 2) - rect.xMin, top - rect.yMax);
        caretFont = inputText.font;
        caretPositionDirty = false;
    }

    private void SetTypingIndicators(bool player, bool contact)
    {
        if (typingBubble == null || contactTypingBubble == null) return;
        bool playerWasVisible = typingBubble.gameObject.activeSelf;
        bool contactWasVisible = contactTypingBubble.gameObject.activeSelf;
        if (playerWasVisible == player && contactWasVisible == contact) return;
        bool wasAtBottom = chatScroll.verticalNormalizedPosition <= .02f
            || chatScroll.content.rect.height <= chatScroll.viewport.rect.height;
        if (!player)
        {
            chatEntrance.Finish(typingBubble);
            playerPromptKey = null;
        }
        if (!contact)
        {
            chatEntrance.Finish(contactTypingBubble);
            chatEntrance.Finish(contactTypingAvatar);
            contactPromptKey = null;
        }
        typingBubble.gameObject.SetActive(player);
        contactTypingBubble.gameObject.SetActive(contact);
        contactTypingAvatar.gameObject.SetActive(contact);
        UpdateChatHeight();
        if (player && !playerWasVisible)
        {
            typingStartedAt = Time.time;
            typingDotCount = 0;
            AnimateTyping(0);
            string key = TypingEntranceKey("player");
            chatEntrance.Bind(key, typingBubble, true, CanAnimateChat() && playerPromptKey != key);
            playerPromptKey = key;
        }
        if (contact && !contactWasVisible)
        {
            contactTypingDotCount = 0;
            AnimateContactTyping(0);
            string key = TypingEntranceKey("contact");
            bool animate = CanAnimateChat() && contactPromptKey != key;
            chatEntrance.Bind(key, contactTypingBubble, false, animate);
            chatEntrance.Bind(key + ":avatar", contactTypingAvatar, false, animate);
            contactPromptKey = key;
        }
        // Follow the first appearance only if the reader was already at the end.
        // Dot animation never resizes the content, rebuilds messages, or saves state.
        if (restoreChatAfterFrame < 0 && wasAtBottom)
        {
            chatScrollTarget = 0;
            restoreChatAfterFrame = Time.frameCount + 1;
        }
    }

    private bool CanAnimateChat() => Application.isPlaying && CanProgress() && !view.chatClosed;
    private string TypingEntranceKey(string speaker)
    {
        var conversation = CurrentConversation;
        var next = FakebookProgress.Next(conversation, ReadProgress().Conversation(conversation.id), ReadProgress());
        return speaker + "-typing:" + conversation.id + "/" + next?.id;
    }

    private void AnimateTyping(float elapsed)
    {
        if (typingBubble == null || !typingBubble.gameObject.activeSelf) return;
        int count = 1 + Mathf.FloorToInt(Mathf.Max(0, elapsed) / .3f) % 3;
        if (count == typingDotCount) return;
        typingDotCount = count;
        for (int i = 0; i < typingDots.Length; i++) typingDots[i].SetActive(i < count);
    }

    private void AnimateContactTyping(float elapsed)
    {
        if (contactTypingBubble == null || !contactTypingBubble.gameObject.activeSelf) return;
        int count = 1 + Mathf.FloorToInt(Mathf.Max(0, elapsed) / .35f) % 3;
        if (count == contactTypingDotCount) return;
        contactTypingDotCount = count;
        for (int i = 0; i < contactTypingDots.Length; i++) contactTypingDots[i].SetActive(i < count);
    }

    private void StopIncoming()
    {
        turnTimings.Clear();
        SetTypingIndicators(false, false);
    }

    private void TickIncoming(FakebookConversation conversation, FakebookMessage next, float now)
    {
        var timing = GetTurnTiming(conversation, next, now);
        if (now < timing.deliverAt)
        {
            if (CurrentConversation == conversation) RefreshTypingIndicators(now);
            return;
        }
        // Leave the visible prompt intact until RenderChat promotes it to this message.
        turnTimings.Remove(conversation.id);
        if (FakebookProgress.Deliver(conversation, next.id, false))
        {
            PresentIncomingMessage(conversation, next);
            var following = FakebookProgress.Next(conversation, ReadProgress().Conversation(conversation.id), ReadProgress());
            if (following != null) GetTurnTiming(conversation, following, now);
            RenderChat();
        }
    }

    private void TickConversations(float now)
    {
        if (!CanProgress()) { StopIncoming(); return; }
        foreach (var conversation in content.conversations)
        {
            if (conversation == null) continue;
            if (AutoOpenPending(conversation)) continue;
            var next = FakebookProgress.Next(conversation, ReadProgress().Conversation(conversation.id), ReadProgress());
            if (next == null) { turnTimings.Remove(conversation.id); continue; }
            if (next.fromPlayer) GetTurnTiming(conversation, next, now);
            else TickIncoming(conversation, next, now);
        }
        RefreshTypingIndicators(now);
        MarkVisibleConversationRead();
    }

    private void MarkVisibleConversationRead()
    {
        // An unfocused browser must not silently clear a new-message notification.
        if (!view.chatClosed && CurrentConversation != null && CanInteract()
            && FakebookProgress.HasUnread(CurrentConversation, ReadProgress().Conversation(view.conversationId))
            && IsLatestMessageVisible())
            FakebookProgress.MarkRead(view.conversationId);
    }

    private bool IsLatestMessageVisible()
    {
        if (chatScroll.content.rect.height > chatScroll.viewport.rect.height + 1
            && chatScroll.verticalNormalizedPosition > .02f) return false;
        if (browserScroll == null || browserScroll.viewport == null) return true;
        if (orderedChatRows.Count == 0) return false;
        RectTransform latest = orderedChatRows[orderedChatRows.Count - 1].bubble;
        return IsInsideViewport(latest, chatScroll.viewport) && IsInsideViewport(latest, browserScroll.viewport);
    }

    private bool IsInsideViewport(RectTransform target, RectTransform viewport)
    {
        target.GetWorldCorners(corners);
        Vector3 min = viewport.InverseTransformPoint(corners[0]);
        Vector3 max = viewport.InverseTransformPoint(corners[2]);
        Rect visible = viewport.rect;
        // Very long messages can exceed a small viewport. Reaching their last
        // text line still counts as reading them; the whole bubble need not fit.
        float tailTop = Mathf.Min(max.y, min.y + 20);
        return min.x >= visible.xMin - 1 && max.x <= visible.xMax + 1
            && min.y >= visible.yMin - 1 && tailTop <= visible.yMax + 1;
    }

    private void Update()
    {
        if (!initialized || !Application.isPlaying) return;
        RefreshLogin();
        if (!IsLoggedIn)
        {
            StopIncoming();
            loginScreen?.Tick(LoginHasFocus());
            return;
        }
        if (Time.frameCount == loginCompletedFrame) return;
        TickFlow(Time.deltaTime);
        if (progressDirty) { progressDirty = false; RefreshPublishedFeed(); RenderChat(); }
        TickConversations(Time.time);
        RefreshConversationEndedNotice(Time.time);
        if (CurrentConversation != null) RefreshComposer();
        if (!CanProgress()) return;
        var conversation = CurrentConversation;
        if (view.chatClosed || conversation == null) return;
        var state = ReadProgress().Conversation(conversation.id);
        var next = FakebookProgress.Next(conversation, state, ReadProgress());
        if (next == null || !next.fromPlayer || !CanUseTurn(conversation, next, Time.time)) return;
        if (!InputHasFocus()) return;
        if (ScriptedTypingInput.SubmitPressed) { Send(); return; }
        if (ScriptedTypingInput.CountPressedTypingKeys() > 0) TryTypeCharacters();
    }

    private bool TryTypeCharacters()
    {
        if (!InputHasFocus() || view.chatClosed || CurrentConversation == null) return false;
        var next = FakebookProgress.Next(CurrentConversation, ReadProgress().Conversation(CurrentConversation.id), ReadProgress());
        if (next == null || !CanUseTurn(CurrentConversation, next, Time.time)) return false;
        return FakebookProgress.Type(CurrentConversation, inputRandom.Next(4) == 0 ? 2 : 1);
    }

    private bool CanProgress() => linkConfirmation == null && IsLoggedIn && PageCanRun();
    private bool PageCanRun() => isActiveAndEnabled && !endingStarted && !GameSaveService.IsApplyingSave
        && Time.timeScale > 0f && (window == null || (window.IsOpen && !window.IsMinimized))
        && IsRegisteredWindow() && IsCurrentBrowserPage();

    private bool IsRegisteredWindow()
    {
        if (window == null || manager == null) return true;
        // Save restoration removes old windows from the manager before Unity's
        // deferred Destroy runs. They must not mutate the newly loaded save.
        foreach (var opened in manager.OpenedPrograms) if (opened == window) return true;
        return false;
    }

    private bool IsCurrentBrowserPage()
    {
        if (browser == null) return true;
        if (browser.CurrentSite == null || !browser.CurrentSite.Matches(FakebookProgress.Site)) return false;
        // LoadSite appends the replacement page to its content container while
        // the previous root can survive until the end of this frame.
        return browserScroll != null && browserScroll.content != null && transform.parent == browserScroll.content
            && transform.GetSiblingIndex() == browserScroll.content.childCount - 1;
    }

    private bool CanInteract()
    {
        if (!CanProgress() || (window != null && manager != null && manager.FocusedWindow != window)) return false;
        // Monitor focus and story popups block raycasts while leaving Selectables enabled.
        // Raw keyboard polling must honor that block as well.
        for (Transform parent = inputButton.transform; parent != null; parent = parent.parent)
        {
            parent.GetComponents(inputGroups);
            bool stop = false;
            foreach (var group in inputGroups)
            {
                if (!group.isActiveAndEnabled) continue;
                if (!group.interactable || !group.blocksRaycasts) return false;
                stop |= group.ignoreParentGroups;
            }
            if (stop) break;
        }
        return true;
    }

    private bool InputHasFocus()
    {
        if (!CanInteract() || !inputButton.IsInteractable() || !inputButton.gameObject.activeInHierarchy
            || EventSystem.current == null || EventSystem.current.alreadySelecting) return false;
        if (IsEditingTextControl()) return false;
        // A focused browser owns reply input automatically. Selecting the composer
        // also prevents Enter from activating a previously clicked page button.
        if (EventSystem.current.currentSelectedGameObject != inputButton.gameObject)
            EventSystem.current.SetSelectedGameObject(inputButton.gameObject);
        return EventSystem.current.currentSelectedGameObject == inputButton.gameObject;
    }

    private bool IsEditingTextControl()
    {
        var selected = EventSystem.current.currentSelectedGameObject;
        TMP_InputField tmp = null;
        InputField legacy = null;
        if (selected != null && selected.activeInHierarchy)
        {
            tmp = selected.GetComponentInParent<TMP_InputField>();
            if (tmp == null) legacy = selected.GetComponentInParent<InputField>();
        }
        Component control = tmp != null ? (Component)tmp : legacy;
        if (control != selectedTextControl)
        {
            selectedTextControl = control;
            textSelectionFrame = Time.frameCount;
        }
        // InputField activates in LateUpdate, after its selection event. Respect
        // that pending frame as well as active editing, without stealing focus.
        bool editing = control != null && (textSelectionFrame == Time.frameCount
            || (tmp != null ? tmp.isFocused : legacy.isFocused));
        if (editing || textInputWasEditing) textInputBlockedFrame = Time.frameCount;
        textInputWasEditing = editing;
        // The Enter that ended address editing must not also send a ready reply.
        return editing || textInputBlockedFrame == Time.frameCount;
    }
    private void FocusInput()
    {
        if (inputButton.interactable && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(inputButton.gameObject);
    }
    private void Send()
    {
        if (!CanInteract() || view.chatClosed || Time.frameCount == loginCompletedFrame) return;
        var conversation = CurrentConversation;
        if (conversation == null) return;
        var next = FakebookProgress.Next(conversation, ReadProgress().Conversation(conversation.id), ReadProgress());
        if (next != null && CanUseTurn(conversation, next, Time.time) && FakebookProgress.Deliver(conversation, next.id, true)) RenderChat();
    }

    private void LateUpdate()
    {
        if (!initialized) return;
        // The browser/ScrollRects may still change bounds after LateUpdate.
        // Position the fixed columns in the final canvas layout pass instead.
        CanvasUpdateRegistry.RegisterCanvasElementForLayoutRebuild(this);
        if (CanProgress() && !view.chatClosed)
        {
            UpdateComposerLayout(Time.deltaTime);
            chatEntrance.Tick(Time.deltaTime);
            AnimateTyping(Time.time - typingStartedAt);
            AnimateContactTyping(Time.time - contactTypingAt);
        }
        if (CanProgress())
        {
            notificationEntrance.Tick(Time.deltaTime);
            UpdateMessagesUnreadBlink(Time.time);
            if (incomingNotification != null && incomingNotification.gameObject.activeSelf && Time.time >= notificationHideAt)
                HideIncomingNotification();
        }
        UpdateInputCaret(Time.time);
        if (restoringScroll && Time.frameCount >= restoreAfterFrame)
        {
            if (browserScroll != null) { browserScroll.StopMovement(); browserScroll.normalizedPosition = new Vector2(view.horizontal, view.vertical); }
            restoringScroll = false;
        }
        if (restoreChatAfterFrame >= 0 && Time.frameCount >= restoreChatAfterFrame)
        {
            chatScroll.StopMovement();
            chatScroll.verticalNormalizedPosition = chatScrollTarget;
            restoreChatAfterFrame = -1;
        }
        if (Application.isPlaying) MarkVisibleConversationRead();
        if (Application.isPlaying) RecordVisiblePosts();
        RestoreFeedTarget();
    }

    public void Rebuild(CanvasUpdate executing)
    {
        if (executing != CanvasUpdate.PostLayout || !initialized || !isActiveAndEnabled) return;
        if (Application.isPlaying && (!IsRegisteredWindow() || !IsCurrentBrowserPage())) return;
        if (browser != null) browser.SynchronizeDocumentLayout();
        ResizeOverlays();
    }
    public void LayoutComplete() { }
    public void GraphicUpdateComplete() { }
    public bool IsDestroyed() => this == null;

    private void ResizeOverlays()
    {
        float halfSpan = ColumnWidth / 2 + ColumnGap;
        header.sizeDelta = new Vector2(((RectTransform)header.parent).rect.width / ElementScale, 76);
        var profileRect = (RectTransform)profileScroll.transform;
        profileRect.anchoredPosition = new Vector2(-halfSpan, -96) * ElementScale;
        // Match the 12px left inset used by the profile name and introduction.
        logoRect.anchoredPosition = new Vector2(-halfSpan + 12 - (content.logo == null ? 9 : 0), logoRect.anchoredPosition.y);
        PositionAtViewportBottomRight(messagesLink, new Vector2(-96, 28) * ElementScale);
        PositionAtViewportTopRight(incomingNotification, new Vector2(-64, -16) * ElementScale);
        float height = browserScroll != null && browserScroll.viewport != null ? browserScroll.viewport.rect.height : 900;
        float logicalHeight = height / ElementScale;
        float width = browserScroll != null && browserScroll.viewport != null ? browserScroll.viewport.rect.width : 1440;
        // Keep the header, conversation and composer inside even very small windows.
        float dockScale = Mathf.Min(ElementScale, Mathf.Max(1, width - 64 * ElementScale) / 330,
            Mathf.Max(1, height - 32 * ElementScale) / 280);
        dock.localScale = Vector3.one * dockScale;
        dock.sizeDelta = new Vector2(330, Mathf.Clamp(height / dockScale - 104, 280, 530));
        PositionAtViewportBottomRight(dock, new Vector2(-64, 16) * ElementScale);
        UpdateComposerLayout(0);
        profileRect.sizeDelta = new Vector2(258, Mathf.Max(70, logicalHeight - 112));
        FitProfileSidebar();
        if (loginScreen != null) loginScreen.Resize(browserScroll?.viewport);
    }

    private void FitProfileSidebar()
    {
        if (profileScroll == null || profileScroll.content == null) return;

        RectTransform profileRect = (RectTransform)profileScroll.transform;
        float availableHeight = Mathf.Max(1, profileRect.rect.height);
        float contentHeight = Mathf.Max(1, profileScroll.content.sizeDelta.y);
        float contentScale = Mathf.Min(1, availableHeight / contentHeight);

        profileScroll.StopMovement();
        profileScroll.content.localScale = Vector3.one * contentScale;
        profileScroll.content.anchoredPosition = Vector2.zero;
    }

    private void RecordVisiblePosts()
    {
        RecordReadBodies(Time.deltaTime);
    }

    private void PositionAtViewportBottomRight(RectTransform overlay, Vector2 offset)
    {
        var parent = (RectTransform)overlay.parent;
        var viewport = browserScroll != null ? browserScroll.viewport : null;
        Vector2 bottomRight = new Vector2(parent.rect.xMax, parent.rect.yMin);
        if (viewport != null)
            bottomRight = parent.InverseTransformPoint(viewport.TransformPoint(
                new Vector3(viewport.rect.xMax, viewport.rect.yMin)));
        // Convert the visible corner to the overlay's coordinates so horizontal
        // document scrolling cannot carry floating controls off screen.
        overlay.anchorMin = overlay.anchorMax = overlay.pivot = new Vector2(1, 0);
        overlay.anchoredPosition = bottomRight
            - new Vector2(parent.rect.xMax, parent.rect.yMin)
            + offset;
    }

    private void PositionAtViewportTopRight(RectTransform overlay, Vector2 offset)
    {
        if (overlay == null) return;
        var parent = (RectTransform)overlay.parent;
        var viewport = browserScroll != null ? browserScroll.viewport : null;
        Vector2 topRight = new Vector2(parent.rect.xMax, parent.rect.yMax);
        if (viewport != null)
            topRight = parent.InverseTransformPoint(viewport.TransformPoint(
                new Vector3(viewport.rect.xMax, viewport.rect.yMax)));
        overlay.anchorMin = overlay.anchorMax = overlay.pivot = new Vector2(1, 1);
        notificationEntrance.MoveOrigin(overlay, topRight
            - new Vector2(parent.rect.xMax, parent.rect.yMax)
            + offset);
    }

    public void SelectProfile(string id)
    {
        if (!IsLoggedIn || content.FindProfile(id) == null) return;
        bool changed = view.profileId != id;
        if (changed && browser != null) browser.ReplaceCurrentHistoryState();
        view.profileId = id;
        view.vertical = 1;
        RenderProfile();
        QueueScrollRestore();
        PersistView();
        if (Application.isPlaying && CanInteract()) FakebookProgress.MarkViewed(id, null);
        if (changed)
        {
            BrowserRevealRequested?.Invoke(feed);
            BrowserHistoryStateChanged?.Invoke();
        }
    }

    public void SelectConversation(string id)
    {
        if (!IsLoggedIn || !FakebookProgress.IsActive(content.FindConversation(id), ReadProgress())) return;
        HideIncomingNotification();
        view.conversationId = id;
        view.chatClosed = false;
        RenderChat();
        MarkVisibleConversationRead();
        PersistView();
    }
    public void ShowContacts() { view.conversationId = string.Empty; OpenMessages(); }
    private void OpenMessages()
    {
        view.chatClosed = false;
        if (CurrentConversation != null) HideIncomingNotification();
        RenderChat();
        MarkVisibleConversationRead();
        PersistView();
    }
    private void CloseMessages() { view.chatClosed = true; FinishChatAnimations(); SetTypingIndicators(false, false); RenderChat(); PersistView(); }
    private void PersistView()
    {
        if (Application.isPlaying && CanProgress())
            WebsiteSessionState.SetString(FakebookProgress.Site, FakebookProgress.ViewKey, JsonUtility.ToJson(view));
    }
    private void OnBrowserScroll(Vector2 value)
    {
        if (restoringScroll || !initialized) return;
        view.horizontal = value.x;
        view.vertical = value.y;
        PersistView();
    }
    private void OnChatScroll(Vector2 value)
    {
        if (!Application.isPlaying || !CanProgress() || restoreChatAfterFrame >= 0 || CurrentConversation == null) return;
        FakebookProgress.SaveConversationScroll(view.conversationId, value.y);
    }
    private void QueueScrollRestore() { restoringScroll = true; restoreAfterFrame = Time.frameCount + 2; }
    private void OnEndingStarted(int endingNumber) { endingStarted = true; FinishChatAnimations(); }
    private void OnWebChanged(WebRuntimeChange change)
    {
        if (change == null) return;
        if (string.IsNullOrEmpty(change.SiteKey) || change.SiteKey == FakebookProgress.Site && change.Store == WebRuntimeStore.Cookie)
            loginScreen?.ReloadDraft();
        if (string.IsNullOrEmpty(change.SiteKey))
        {
            // Import/reset replaces the source of truth. Never write stale state on destruction.
            turnTimings.Clear();
            renderedChat = null;
            progressDirty = true;
            autoOpenTimers.Clear();
            postReadTimers.Clear();
            targetPost = null;
            restoreFeedOffset = false;
        }
        else if (change.SiteKey == FakebookProgress.Site && change.Store == WebRuntimeStore.Server)
        {
            if (string.IsNullOrEmpty(change.StateKey))
            {
                turnTimings.Clear();
                renderedChat = null;
                progressDirty = true;
            }
            else if (change.StateKey == FakebookProgress.StateKey) progressDirty = true;
        }
    }

    private FakebookProgress.Snapshot ReadProgress()
    {
        string json = WebsiteSessionState.GetString(FakebookProgress.Site, FakebookProgress.StateKey);
        if (progress == null || !string.Equals(progressJson, json, StringComparison.Ordinal))
        {
            progressJson = json;
            progress = FakebookProgress.Read();
        }
        return progress;
    }
    private void OnLocaleChanged(Locale locale)
    {
        if (!initialized) return;
        var messagesLabel = messagesLink.Find("Label");
        if (messagesLabel != null) messagesLabel.GetComponent<TMP_Text>().text = content.messages.Resolve();
        RenderProfile();
        renderedChat = null;
        RenderChat();
        RebuildLoginUi();
        LocalizedFontManager.RegisterHierarchy(transform);
        LocalizedFontManager.RegisterHierarchy(header);
        LocalizedFontManager.RegisterHierarchy(dock);
        // Mounted notifications are no longer descendants of this page, so they
        // must be refreshed explicitly after a locale switch.
        LocalizedFontManager.RegisterHierarchy(incomingNotification);
        LayoutIncomingNotificationText();
    }
    private void OnDestroy()
    {
        if (browserScroll != null) browserScroll.onValueChanged.RemoveListener(OnBrowserScroll);
        // Mounted overlays are outside this page's hierarchy. Also release them
        // when a script reload has cleared the browser's runtime tracking list.
        ReleaseMountedOverlay(header);
        ReleaseMountedOverlay(messagesLink);
        ReleaseMountedOverlay(incomingNotification);
        ReleaseMountedOverlay(dock);
        ReleaseMountedOverlay(profileScroll != null ? (RectTransform)profileScroll.transform : null);
        ReleaseMountedOverlay(loginScreen != null ? (RectTransform)loginScreen.transform : null);
    }

    private void ReleaseMountedOverlay(RectTransform overlay)
    {
        if (overlay == null || overlay.IsChildOf(transform)) return;
        overlay.gameObject.SetActive(false);
        if (Application.isPlaying) Destroy(overlay.gameObject); else DestroyImmediate(overlay.gameObject);
    }

    private bool EnsureUiFactory()
    {
        if (ui != null) return false;
        // Unity preserves scene objects on script reload, but not this plain C#
        // factory or the generated controls' runtime listeners.
        ui = new FakebookUI(font != null ? font : TMP_Settings.defaultFontAsset, photoEffectTemplate, TextScale / ElementScale);
        inputRandom = new System.Random();
        if (!initialized || header == null) return true;
        BindClick(header.Find("Logo").GetComponent<Button>(), () => SelectProfile(content.homeProfileId));
        // Retire the old header control on pages preserved through a script reload.
        var oldProfileLink = header.Find("ProfileHome");
        if (oldProfileLink != null) oldProfileLink.gameObject.SetActive(false);
        BindClick(messagesLink.GetComponent<Button>(), OpenMessages);
        if (incomingNotification != null) BindClick(incomingNotification.GetComponent<Button>(), OpenIncomingNotification);
        BindClick(backButton, ShowContacts);
        BindClick(dock.Find("CloseMessages").GetComponent<Button>(), CloseMessages);
        BindClick(inputButton, FocusInput);
        BindClick(sendButton, Send);
        if (flowAction != null) BindClick(flowAction, () => NavigateToPost(flowTarget));
        RebuildLoginUi();
        chatScroll.onValueChanged.RemoveListener(OnChatScroll);
        chatScroll.onValueChanged.AddListener(OnChatScroll);
        if (browserScroll != null)
        {
            browserScroll.onValueChanged.RemoveListener(OnBrowserScroll);
            browserScroll.onValueChanged.AddListener(OnBrowserScroll);
        }
        renderedChat = null;
        return true;
    }

    private static void BindClick(Button button, Action action)
    {
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => action());
    }
    public object CaptureBrowserHistoryState() => FakebookProgress.Parse<FakebookProgress.ViewState>(CaptureBrowserHistoryStateJson());
    public string CaptureBrowserHistoryStateJson() => JsonUtility.ToJson(view);
    public bool RestoreBrowserHistoryState(object state)
    {
        if (!(state is FakebookProgress.ViewState restored)) return false;
        view = FakebookProgress.Parse<FakebookProgress.ViewState>(JsonUtility.ToJson(restored));
        ValidateView();
        RenderProfile();
        renderedChat = null;
        RenderChat();
        QueueScrollRestore();
        // Only navigation is restored; browser history must never rewind conversations.
        return true;
    }
    public bool RestoreBrowserHistoryStateJson(string json) => RestoreBrowserHistoryState(FakebookProgress.Parse<FakebookProgress.ViewState>(json));
}
