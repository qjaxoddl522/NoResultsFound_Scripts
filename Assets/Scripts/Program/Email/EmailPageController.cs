using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class EmailPageController : MonoBehaviour, IProgramBrowserHistoryPage
{
    private const string LocalizationTableName = "Zmail";

    private enum EmailViewMode
    {
        List,
        Detail
    }

    [Serializable]
    private sealed class EmailBrowserState
    {
        public EmailMailboxKind Mailbox;
        public EmailViewMode ViewMode;
        public string SelectedMailId;
    }

    private sealed class MailboxButtonBinding
    {
        public EmailMailboxKind Mailbox;
        public Button Button;
        public Image Background;
        public Outline Outline;
        public TMP_Text[] Labels;
    }

    [Header("Data")]
    [SerializeField] private EmailMailboxDatabaseSO database;
    [SerializeField] private EmailMessageSO initialMessage;
    [SerializeField] private bool emitInvestigationEvents = true;

    [Header("Auto-wired UI")]
    [SerializeField] private RectTransform contentWrapper;
    [SerializeField] private TMP_Text mailboxTitleLabel;
    [SerializeField] private RectTransform mailTable;
    [SerializeField] private RectTransform mailHeaderRow;
    [SerializeField] private RectTransform toolbar;

    [Header("Mail Row Prefab")]
    [SerializeField] private EmailMailRowView mailRowPrefab;

    [Header("Style")]
    [SerializeField] private Color selectedMailboxBackground = new Color(0.918f, 0.957f, 1f, 1f);
    [SerializeField] private Color selectedMailboxText = new Color(0.086f, 0.349f, 0.784f, 1f);
    [SerializeField] private Color normalMailboxBackground = new Color(0.969f, 0.976f, 0.992f, 1f);
    [SerializeField] private Color normalMailboxText = new Color(0.235f, 0.267f, 0.318f, 1f);
    [SerializeField] private Color rowLineColor = new Color(0.886f, 0.91f, 0.949f, 1f);
    [SerializeField] private Color unreadTextColor = new Color(0.118f, 0.149f, 0.188f, 1f);
    [SerializeField] private Color readTextColor = new Color(0.42f, 0.45f, 0.5f, 1f);

    public event Action BrowserHistoryStateChanged;
    public event Action<RectTransform> BrowserRevealRequested;
    public string BrowserHistoryStateKey => "browser.email";

    private readonly List<GameObject> dynamicObjects = new List<GameObject>();
    private readonly List<GameObject> staticListObjects = new List<GameObject>();
    private readonly List<MailboxButtonBinding> mailboxButtons = new List<MailboxButtonBinding>();
    private readonly Dictionary<string, EmailMessageSO> messagesById = new Dictionary<string, EmailMessageSO>();

    private TMP_FontAsset regularFont;
    private TMP_FontAsset boldFont;
    private EmailMailboxKind currentMailbox;
    private EmailViewMode currentViewMode;
    private string selectedMailId = string.Empty;
    private bool initialized;

    private string SiteAddress => database != null ? database.SiteAddress : "zmail.com";

    private void Awake()
    {
        Initialize();
    }

    private void OnEnable()
    {
        Initialize();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;

        if (initialMessage != null)
            ShowDetail(initialMessage, false, false);
        else
            ShowMailbox(database != null ? database.DefaultMailbox : EmailMailboxKind.Inbox, false);
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        ClearDynamicObjects();
    }

    public object CaptureBrowserHistoryState()
    {
        return new EmailBrowserState
        {
            Mailbox = currentMailbox,
            ViewMode = currentViewMode,
            SelectedMailId = selectedMailId
        };
    }

    public bool RestoreBrowserHistoryState(object state)
    {
        if (!(state is EmailBrowserState emailState))
            return false;

        if (emailState.ViewMode == EmailViewMode.Detail)
        {
            EmailMessageSO message = FindMessage(emailState.SelectedMailId);
            if (message != null)
            {
                ShowDetail(message, false, false);
                return true;
            }
        }

        ShowMailbox(emailState.Mailbox, false);
        return true;
    }

    public string CaptureBrowserHistoryStateJson()
    {
        return JsonUtility.ToJson(CaptureBrowserHistoryState());
    }

    public bool RestoreBrowserHistoryStateJson(string json)
    {
        return RestoreBrowserHistoryState(JsonUtility.FromJson<EmailBrowserState>(json));
    }

    private void Initialize()
    {
        if (initialized)
            return;

        CacheReferences();
        CacheFonts();
        IndexMessages();
        HideStaticMailRows();
        CacheStaticListObjects();
        BindMailboxButtons();
        DisableNestedButtonGraphicRaycasts();
        initialized = true;
    }

    private void CacheReferences()
    {
        if (contentWrapper == null)
            contentWrapper = FindRect("ContentWrapper");

        if (mailboxTitleLabel == null)
            mailboxTitleLabel = FindTMP("MailboxTitle");

        if (mailTable == null)
            mailTable = FindRect("MailTable");

        if (mailHeaderRow == null)
            mailHeaderRow = FindRect("MailHeaderRow");

        if (toolbar == null)
            toolbar = FindRect("Toolbar");
    }

    private void CacheFonts()
    {
        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] == null || labels[i].font == null)
                continue;

            if (regularFont == null)
                regularFont = labels[i].font;

            if (labels[i].fontStyle.HasFlag(FontStyles.Bold))
                boldFont = labels[i].font;
        }

        if (boldFont == null)
            boldFont = regularFont;
    }

    private void IndexMessages()
    {
        messagesById.Clear();

        if (database == null || database.Messages == null)
            return;

        for (int i = 0; i < database.Messages.Length; i++)
        {
            EmailMessageSO message = database.Messages[i];
            if (message == null)
                continue;

            messagesById[message.MailId] = message;
        }
    }

    private void HideStaticMailRows()
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child == null || child == transform)
                continue;

            if (child.name.StartsWith("MailRow_", StringComparison.Ordinal))
                child.gameObject.SetActive(false);
        }
    }

    private void CacheStaticListObjects()
    {
        staticListObjects.Clear();
        AddStaticListObject("Toolbar");
        AddStaticListObject("DeleteButton");
        AddStaticListObject("MoveButton");
        AddStaticListObject("RefreshButton");
        AddStaticListObject("ListViewButton");
        AddStaticListObject("MailHeaderRow");
        AddStaticListObject("MailHeaderSender");
        AddStaticListObject("MailHeaderSubject");
        AddStaticListObject("MailHeaderDate");
        AddStaticListObject("MailHeaderSize");
    }

    private void AddStaticListObject(string objectName)
    {
        Transform target = FindChild(transform, objectName);
        if (target != null)
            staticListObjects.Add(target.gameObject);
    }

    private void BindMailboxButtons()
    {
        mailboxButtons.Clear();
        BindMailboxButton(EmailMailboxKind.Inbox);
        BindMailboxButton(EmailMailboxKind.Sent);
        BindMailboxButton(EmailMailboxKind.Drafts);
        BindMailboxButton(EmailMailboxKind.Spam);
        BindMailboxButton(EmailMailboxKind.Trash);
    }

    private void BindMailboxButton(EmailMailboxKind mailbox)
    {
        Transform target = FindChild(transform, GetMailboxObjectName(mailbox));
        if (target == null)
            target = FindObjectWithText(GetMailboxFallbackLabel(mailbox));

        if (target == null)
            return;

        Button button = target.GetComponent<Button>();
        if (button == null)
        {
            button = target.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
        }

        Image background = target.GetComponent<Image>();
        if (background != null)
        {
            background.raycastTarget = true;
            button.targetGraphic = background;
        }

        EmailMailboxKind capturedMailbox = mailbox;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => ShowMailbox(capturedMailbox, true));
        DisableButtonChildGraphicRaycasts(button);
        TMP_Text[] labels = FindMailboxButtonLabels(mailbox, target);
        for (int i = 0; i < labels.Length; i++)
            DisableTextSelectionForLabel(labels[i]);

        mailboxButtons.Add(new MailboxButtonBinding
        {
            Mailbox = mailbox,
            Button = button,
            Background = background,
            Outline = target.GetComponent<Outline>(),
            Labels = labels
        });
    }

    private void ShowMailbox(EmailMailboxKind mailbox, bool notifyHistory)
    {
        currentMailbox = mailbox;
        currentViewMode = EmailViewMode.List;
        selectedMailId = string.Empty;

        ClearDynamicObjects();
        SetListChromeVisible(true);
        RefreshMailboxButtons();
        UpdateMailboxTitle(mailbox);
        BuildMessageRows(mailbox);

        if (notifyHistory)
            BrowserHistoryStateChanged?.Invoke();

        RequestReveal(mailTable);
    }

    private void ShowDetail(EmailMessageSO message, bool notifyHistory, bool userAction)
    {
        if (message == null)
            return;

        currentMailbox = message.Mailbox;
        currentViewMode = EmailViewMode.Detail;
        selectedMailId = message.MailId;

        if (userAction)
        {
            EmailSessionState.MarkRead(SiteAddress, message);
            RaiseMailOpened(message);
        }

        ClearDynamicObjects();
        SetListChromeVisible(false);
        RefreshMailboxButtons();
        UpdateMailboxTitle(currentMailbox);
        BuildDetailView(message);

        if (notifyHistory)
            BrowserHistoryStateChanged?.Invoke();

        RequestReveal(mailTable);
    }

    private void BuildMessageRows(EmailMailboxKind mailbox)
    {
        IReadOnlyList<EmailMessageSO> messages = GetMessages(mailbox);
        if (messages.Count <= 0)
        {
            CreateText("EmailEmptyText", GetLocalizedText("ui.empty", "\uBA54\uC77C\uC774 \uC5C6\uC2B5\uB2C8\uB2E4."), TableX(), TableY() + 96f, TableWidth(), 36f, 18f, readTextColor, TextAlignmentOptions.Center, false, true);
            return;
        }

        float rowY = ListStartY();
        float rowHeight = mailRowPrefab != null ? mailRowPrefab.PreferredHeight : 52f;
        for (int i = 0; i < messages.Count; i++)
        {
            CreateMailRow(messages[i], rowY + i * rowHeight, rowHeight);
        }
    }

    private void CreateMailRow(EmailMessageSO message, float y, float rowHeight)
    {
        bool isRead = EmailSessionState.IsRead(SiteAddress, message);
        Color textColor = isRead ? readTextColor : unreadTextColor;
        bool bold = !isRead;

        if (mailRowPrefab != null)
        {
            EmailMailRowView rowView = Instantiate(
                mailRowPrefab,
                contentWrapper != null ? contentWrapper : transform);
            rowView.gameObject.name = $"EmailDynamicRow_{message.MailId}";
            rowView.SetLayout(TableX(), y, TableWidth(), rowHeight);
            rowView.Configure(
                GetLocalizedMessageText(message.SenderLocalizationKey, message.Sender),
                GetLocalizedMessageText(message.SubjectLocalizationKey, message.Subject),
                message.DateText,
                message.SizeText,
                bold,
                textColor,
                readTextColor,
                rowLineColor,
                () => ShowDetail(message, true, true));

            MarkTextSelectionDisabled(rowView.transform);
            DisableButtonChildGraphicRaycasts(rowView.GetComponent<Button>());
            dynamicObjects.Add(rowView.gameObject);
            return;
        }

        CreateFallbackMailRow(message, y, rowHeight, textColor, bold);
    }

    private void CreateFallbackMailRow(
        EmailMessageSO message,
        float y,
        float rowHeight,
        Color textColor,
        bool bold)
    {
        Debug.LogWarning(
            "Email mail-row prefab is not assigned. Using the code fallback layout.",
            this);

        GameObject row = CreatePanel($"EmailDynamicRow_{message.MailId}", TableX(), y, TableWidth(), rowHeight, Color.white);
        MarkTextSelectionDisabled(row.transform);
        Image rowImage = row.GetComponent<Image>();
        rowImage.raycastTarget = true;

        Button rowButton = row.AddComponent<Button>();
        rowButton.targetGraphic = rowImage;
        rowButton.transition = Selectable.Transition.None;
        rowButton.onClick.AddListener(() => ShowDetail(message, true, true));

        CreatePanel($"EmailDynamicRow_{message.MailId}_Line", TableX(), y + rowHeight - 1f, TableWidth(), 1f, rowLineColor);
        CreateText($"EmailDynamicRow_{message.MailId}_Sender", GetLocalizedMessageText(message.SenderLocalizationKey, message.Sender), TableX() + 20f, y + 14f, 150f, 24f, 16f, textColor, TextAlignmentOptions.Left, bold, true);
        CreateText($"EmailDynamicRow_{message.MailId}_Subject", GetLocalizedMessageText(message.SubjectLocalizationKey, message.Subject), TableX() + 190f, y + 14f, 495f, 24f, 16f, textColor, TextAlignmentOptions.Left, bold, true);
        CreateText($"EmailDynamicRow_{message.MailId}_Date", message.DateText, TableX() + 713f, y + 14f, 150f, 24f, 15f, readTextColor, TextAlignmentOptions.Left, false, true);
        CreateText($"EmailDynamicRow_{message.MailId}_Size", message.SizeText, TableX() + 891f, y + 14f, 45f, 24f, 15f, readTextColor, TextAlignmentOptions.Left, false, true);
    }

    private void BuildDetailView(EmailMessageSO message)
    {
        float x = TableX() + 24f;
        float y = TableY() + 22f;
        float width = TableWidth() - 48f;

        Button backButton = CreateButton("EmailDetailBackButton", GetLocalizedText("ui.action.back_to_list", "\uBAA9\uB85D\uC73C\uB85C"), x, y, 88f, 30f);
        backButton.onClick.AddListener(ReturnToList);

        CreateText("EmailDetailSubject", GetLocalizedMessageText(message.SubjectLocalizationKey, message.Subject), x, y + 52f, width, 34f, 22f, unreadTextColor, TextAlignmentOptions.Left, true, true);
        CreatePanel("EmailDetailLineA", x, y + 94f, width, 1f, rowLineColor);
        CreateText("EmailDetailSender", $"{GetLocalizedText("ui.detail.sender", "\uBCF4\uB0B8\uC0AC\uB78C")}   {GetLocalizedMessageText(message.SenderLocalizationKey, message.Sender)}", x, y + 112f, width * 0.55f, 24f, 15f, unreadTextColor, TextAlignmentOptions.Left, false, true);
        CreateText("EmailDetailDate", $"{message.DateText}     {message.SizeText}", x + width * 0.58f, y + 112f, width * 0.42f, 24f, 15f, readTextColor, TextAlignmentOptions.Right, false, true);
        CreateText("EmailDetailRecipient", $"{GetLocalizedText("ui.detail.recipient", "\uBC1B\uB294\uC0AC\uB78C")}   {message.Recipient}", x, y + 142f, width, 24f, 15f, readTextColor, TextAlignmentOptions.Left, false, true);
        CreatePanel("EmailDetailLineB", x, y + 176f, width, 1f, rowLineColor);

        TMP_Text body = CreateText("EmailDetailBody", GetLocalizedMessageText(message.BodyLocalizationKey, message.Body), x, y + 202f, width, 210f, 16f, unreadTextColor, TextAlignmentOptions.TopLeft, false);
        body.textWrappingMode = TextWrappingModes.Normal;
        body.overflowMode = TextOverflowModes.Overflow;

        if (message.HasAttachments)
        {
            string attachments = string.Join("   ", message.AttachmentNames);
            CreatePanel("EmailDetailAttachmentBox", x, y + 432f, width, 42f, new Color(0.969f, 0.976f, 0.992f, 1f), rowLineColor);
            CreateText("EmailDetailAttachments", $"{GetLocalizedText("ui.detail.attachments", "\uCCA8\uBD80")}   {attachments}", x + 14f, y + 443f, width - 28f, 22f, 15f, readTextColor, TextAlignmentOptions.Left, false, true);
        }
    }

    private void ReturnToList()
    {
        ProgramBrowserController browser = GetComponentInParent<ProgramBrowserController>(true);
        if (browser != null && browser.NavigateBack())
            return;

        ShowMailbox(currentMailbox, true);
    }

    private void HandleSelectedLocaleChanged(Locale locale)
    {
        if (!isActiveAndEnabled)
            return;

        if (currentViewMode == EmailViewMode.Detail)
        {
            EmailMessageSO selectedMessage = FindMessage(selectedMailId);
            if (selectedMessage != null)
            {
                ShowDetail(selectedMessage, false, false);
                return;
            }
        }

        ShowMailbox(currentMailbox, false);
    }

    private IReadOnlyList<EmailMessageSO> GetMessages(EmailMailboxKind mailbox)
    {
        List<EmailMessageSO> result = new List<EmailMessageSO>();
        if (database == null || database.Messages == null)
            return result;

        for (int i = 0; i < database.Messages.Length; i++)
        {
            EmailMessageSO message = database.Messages[i];
            if (message != null && message.Mailbox == mailbox)
                result.Add(message);
        }

        return result;
    }

    private EmailMessageSO FindMessage(string mailId)
    {
        if (string.IsNullOrWhiteSpace(mailId))
            return null;

        messagesById.TryGetValue(mailId, out EmailMessageSO message);
        return message;
    }

    private void UpdateMailboxTitle(EmailMailboxKind mailbox)
    {
        if (mailboxTitleLabel == null)
            return;

        int total = CountMessages(mailbox);
        int unread = CountUnread(mailbox);
        mailboxTitleLabel.richText = true;
        mailboxTitleLabel.text = $"{GetMailboxLabel(mailbox)}  <color=#E44141>{unread}</color> / {total}";
    }

    private int CountMessages(EmailMailboxKind mailbox)
    {
        int count = 0;
        if (database == null || database.Messages == null)
            return count;

        for (int i = 0; i < database.Messages.Length; i++)
        {
            if (database.Messages[i] != null && database.Messages[i].Mailbox == mailbox)
                count++;
        }

        return count;
    }

    private int CountUnread(EmailMailboxKind mailbox)
    {
        int count = 0;
        if (database == null || database.Messages == null)
            return count;

        for (int i = 0; i < database.Messages.Length; i++)
        {
            EmailMessageSO message = database.Messages[i];
            if (message != null
                && message.Mailbox == mailbox
                && !EmailSessionState.IsRead(SiteAddress, message))
            {
                count++;
            }
        }

        return count;
    }

    private void RefreshMailboxButtons()
    {
        for (int i = 0; i < mailboxButtons.Count; i++)
        {
            MailboxButtonBinding binding = mailboxButtons[i];
            bool selected = binding.Mailbox == currentMailbox;

            DisableButtonChildGraphicRaycasts(binding.Button);

            if (binding.Background != null)
                binding.Background.color = selected ? selectedMailboxBackground : normalMailboxBackground;

            if (binding.Outline != null)
                binding.Outline.effectColor = selected ? new Color(0.777f, 0.847f, 0.965f, 1f) : normalMailboxBackground;

            RefreshMailboxButtonText(binding, selected);
        }
    }

    private void RefreshMailboxButtonText(MailboxButtonBinding binding, bool selected)
    {
        if (binding.Labels == null)
            return;

        string baseLabel = GetMailboxLabel(binding.Mailbox);
        int unread = CountUnread(binding.Mailbox);

        for (int j = 0; j < binding.Labels.Length; j++)
        {
            TMP_Text label = binding.Labels[j];
            if (label == null)
                continue;

            DisableTextSelectionForLabel(label);
            label.color = selected ? selectedMailboxText : normalMailboxText;

            bool isMailboxNameLabel = IsMailboxNameLabel(label, baseLabel);
            if (!isMailboxNameLabel)
            {
                label.fontStyle = FontStyles.Normal;
                continue;
            }

            label.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;

            TMP_FontAsset targetFont = selected ? boldFont : regularFont;
            if (targetFont != null)
                label.font = targetFont;

            if (label.name.EndsWith("_Text", StringComparison.Ordinal)
                || label.text.Contains(baseLabel, StringComparison.Ordinal))
            {
                label.text = unread > 0 ? $"{baseLabel}  {unread}" : baseLabel;
            }
        }
    }

    private void SetListChromeVisible(bool visible)
    {
        for (int i = 0; i < staticListObjects.Count; i++)
        {
            if (staticListObjects[i] != null)
                staticListObjects[i].SetActive(visible);
        }
    }

    private void RaiseMailOpened(EmailMessageSO message)
    {
        if (!emitInvestigationEvents || message == null)
            return;

        InvestigationEventBus.Raise(
            "mail.opened",
            this,
            message.MailId,
            new Dictionary<string, string>
            {
                ["siteAddress"] = SiteAddress,
                ["mailbox"] = message.Mailbox.ToString(),
                ["sender"] = message.Sender,
                ["subject"] = message.Subject
            });
    }

    private static string GetLocalizedMessageText(string key, string fallback)
    {
        return GetLocalizedText(key, fallback);
    }

    private static string GetLocalizedText(string key, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(key)
            && LocalizationSettings.HasSettings
            && LocalizationSettings.StringDatabase != null)
        {
            var entry = LocalizationSettings.StringDatabase
                .GetTableEntry(LocalizationTableName, key, null, FallbackBehavior.DontUseFallback)
                .Entry;
            if (entry != null && !string.IsNullOrWhiteSpace(entry.LocalizedValue))
                return entry.GetLocalizedString();
        }

        return fallback ?? string.Empty;
    }

    private void RequestReveal(RectTransform target)
    {
        if (target != null)
            BrowserRevealRequested?.Invoke(target);
    }

    private GameObject CreatePanel(string objectName, float x, float y, float width, float height, Color color)
    {
        GameObject panel = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(contentWrapper != null ? contentWrapper : transform, false);
        SetTopLeft(panel.GetComponent<RectTransform>(), x, y, width, height);

        Image image = panel.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;

        dynamicObjects.Add(panel);
        return panel;
    }

    private GameObject CreatePanel(string objectName, float x, float y, float width, float height, Color color, Color outlineColor)
    {
        GameObject panel = CreatePanel(objectName, x, y, width, height, color);
        Outline outline = panel.AddComponent<Outline>();
        outline.effectColor = outlineColor;
        outline.effectDistance = new Vector2(1f, -1f);
        return panel;
    }

    private Button CreateButton(string objectName, string label, float x, float y, float width, float height)
    {
        GameObject buttonObject = CreatePanel(objectName, x, y, width, height, Color.white);
        Image image = buttonObject.GetComponent<Image>();
        image.raycastTarget = true;

        Outline outline = buttonObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.73f, 0.78f, 0.86f, 1f);
        outline.effectDistance = new Vector2(1f, -1f);

        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        DisableButtonChildGraphicRaycasts(button);

        CreateText($"{objectName}_Text", label, x, y + 4f, width, height - 8f, 14f, readTextColor, TextAlignmentOptions.Center, false, true);
        return button;
    }

    private void DisableNestedButtonGraphicRaycasts()
    {
        Button[] buttons = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
            DisableButtonChildGraphicRaycasts(buttons[i]);
    }

    private static void DisableButtonChildGraphicRaycasts(Button button)
    {
        if (button == null)
            return;

        Graphic targetGraphic = button.targetGraphic;
        MarkTextSelectionDisabled(button.transform);
        DisableSelectableTextUnder(button.transform);

        Graphic[] graphics = button.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            Graphic graphic = graphics[i];
            if (graphic == null || graphic == targetGraphic)
                continue;

            graphic.raycastTarget = false;
        }
    }

    private TMP_Text CreateText(string objectName, string text, float x, float y, float width, float height, float fontSize, Color color, TextAlignmentOptions alignment, bool bold)
    {
        return CreateText(objectName, text, x, y, width, height, fontSize, color, alignment, bold, false);
    }

    private TMP_Text CreateText(string objectName, string text, float x, float y, float width, float height, float fontSize, Color color, TextAlignmentOptions alignment, bool bold, bool disableTextSelection)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(contentWrapper != null ? contentWrapper : transform, false);
        SetTopLeft(textObject.GetComponent<RectTransform>(), x, y, width, height);

        if (disableTextSelection)
            MarkTextSelectionDisabled(textObject.transform);

        TextMeshProUGUI label = textObject.GetComponent<TextMeshProUGUI>();
        label.text = text ?? string.Empty;
        label.font = bold && boldFont != null ? boldFont : regularFont;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = alignment;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;

        dynamicObjects.Add(textObject);
        return label;
    }

    private static void MarkTextSelectionDisabled(Transform target)
    {
        if (target == null || target.GetComponent<OSDisableTextSelection>() != null)
            return;

        target.gameObject.AddComponent<OSDisableTextSelection>();
    }

    private static void DisableSelectableTextUnder(Transform root)
    {
        if (root == null)
            return;

        SelectableTMPText[] selectables = root.GetComponentsInChildren<SelectableTMPText>(true);
        for (int i = 0; i < selectables.Length; i++)
        {
            if (selectables[i] == null)
                continue;

            selectables[i].ClearSelection();
            selectables[i].enabled = false;
            Destroy(selectables[i]);
        }

        TMP_Text[] labels = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] == null)
                continue;

            DisableTextSelectionForLabel(labels[i]);
        }
    }

    private TMP_Text[] FindMailboxButtonLabels(EmailMailboxKind mailbox, Transform buttonRoot)
    {
        List<TMP_Text> labels = new List<TMP_Text>();
        if (buttonRoot == null)
            return labels.ToArray();

        AddMailboxButtonLabels(labels, mailbox, buttonRoot);

        // In the edited EmailPage prefab, the visible sidebar label/icon objects are
        // siblings of the button background rather than children of it.
        if (buttonRoot.parent != null)
            AddMailboxButtonLabels(labels, mailbox, buttonRoot.parent);

        return labels.ToArray();
    }

    private void AddMailboxButtonLabels(List<TMP_Text> labels, EmailMailboxKind mailbox, Transform searchRoot)
    {
        if (labels == null || searchRoot == null)
            return;

        string baseLabel = GetMailboxLabel(mailbox);
        string fallbackLabel = GetMailboxFallbackLabel(mailbox);
        TMP_Text[] candidates = searchRoot.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < candidates.Length; i++)
        {
            TMP_Text candidate = candidates[i];
            if (candidate == null || candidate == mailboxTitleLabel)
                continue;

            if (IsMailboxButtonLabel(candidate, baseLabel, fallbackLabel))
                AddDistinctLabel(labels, candidate);
        }
    }

    private static bool IsMailboxButtonLabel(TMP_Text label, string baseLabel, string fallbackLabel)
    {
        if (label == null)
            return false;

        string labelName = label.name ?? string.Empty;
        if (MatchesMailboxLabelName(labelName, baseLabel)
            || MatchesMailboxLabelName(labelName, fallbackLabel))
        {
            return true;
        }

        string text = label.text ?? string.Empty;
        return ContainsLabel(text, baseLabel) || ContainsLabel(text, fallbackLabel);
    }

    private static bool MatchesMailboxLabelName(string labelName, string label)
    {
        return !string.IsNullOrEmpty(label)
            && (string.Equals(labelName, $"{label}_Text", StringComparison.Ordinal)
                || string.Equals(labelName, $"{label}_Icon", StringComparison.Ordinal));
    }

    private static bool ContainsLabel(string text, string label)
    {
        return !string.IsNullOrEmpty(text)
            && !string.IsNullOrEmpty(label)
            && text.Contains(label, StringComparison.Ordinal);
    }

    private static void AddDistinctLabel(List<TMP_Text> labels, TMP_Text label)
    {
        if (label == null || labels.Contains(label))
            return;

        labels.Add(label);
    }

    private static void DisableTextSelectionForLabel(TMP_Text label)
    {
        if (label == null)
            return;

        MarkTextSelectionDisabled(label.transform);
        label.raycastTarget = false;

        SelectableTMPText selectable = label.GetComponent<SelectableTMPText>();
        if (selectable == null)
            return;

        selectable.ClearSelection();
        selectable.enabled = false;
        Destroy(selectable);
    }

    private static bool IsMailboxNameLabel(TMP_Text label, string baseLabel)
    {
        if (label == null)
            return false;

        if (label.name.EndsWith("_Text", StringComparison.Ordinal))
            return true;

        return !string.IsNullOrEmpty(baseLabel)
            && label.text.Contains(baseLabel, StringComparison.Ordinal);
    }

    private void ClearDynamicObjects()
    {
        for (int i = dynamicObjects.Count - 1; i >= 0; i--)
        {
            if (dynamicObjects[i] != null)
                Destroy(dynamicObjects[i]);
        }

        dynamicObjects.Clear();
    }

    private float TableX()
    {
        return mailTable != null ? mailTable.anchoredPosition.x + 1f : 232f;
    }

    private float TableY()
    {
        return mailTable != null ? -mailTable.anchoredPosition.y + 1f : 201f;
    }

    private float TableWidth()
    {
        return mailTable != null ? Mathf.Max(0f, mailTable.sizeDelta.x - 2f) : 938f;
    }

    private float ListStartY()
    {
        if (mailHeaderRow != null)
            return -mailHeaderRow.anchoredPosition.y + mailHeaderRow.sizeDelta.y;

        return TableY() + 42f;
    }

    private RectTransform FindRect(string objectName)
    {
        Transform found = FindChild(transform, objectName);
        return found != null ? found as RectTransform : null;
    }

    private TMP_Text FindTMP(string objectName)
    {
        Transform found = FindChild(transform, objectName);
        return found != null ? found.GetComponent<TMP_Text>() : null;
    }

    private Transform FindObjectWithText(string text)
    {
        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            TMP_Text label = labels[i];
            if (label == null || !label.text.Contains(text, StringComparison.Ordinal))
                continue;

            Transform parent = label.transform.parent;
            while (parent != null && parent != transform)
            {
                if (parent.GetComponent<Image>() != null)
                    return parent;

                parent = parent.parent;
            }
        }

        return null;
    }

    private static Transform FindChild(Transform root, string objectName)
    {
        if (root == null || string.IsNullOrEmpty(objectName))
            return null;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] != null && children[i].name == objectName)
                return children[i];
        }

        return null;
    }

    private static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static string GetMailboxObjectName(EmailMailboxKind mailbox)
    {
        switch (mailbox)
        {
            case EmailMailboxKind.Sent:
                return "\uBCF4\uB0B8\uBA54\uC77C\uD568_Item";
            case EmailMailboxKind.Drafts:
                return "\uC784\uC2DC\uBCF4\uAD00\uD568_Item";
            case EmailMailboxKind.Spam:
                return "\uC2A4\uD338\uBA54\uC77C\uD568_Item";
            case EmailMailboxKind.Trash:
                return "\uD734\uC9C0\uD1B5_Item";
            default:
                return "\uBC1B\uC740\uBA54\uC77C\uD568_Item";
        }
    }

    private static string GetMailboxLabel(EmailMailboxKind mailbox)
    {
        return GetLocalizedText(GetMailboxLocalizationKey(mailbox), GetMailboxFallbackLabel(mailbox));
    }

    private static string GetMailboxLocalizationKey(EmailMailboxKind mailbox)
    {
        switch (mailbox)
        {
            case EmailMailboxKind.Sent:
                return "ui.mailbox.sent";
            case EmailMailboxKind.Drafts:
                return "ui.mailbox.drafts";
            case EmailMailboxKind.Spam:
                return "ui.mailbox.spam";
            case EmailMailboxKind.Trash:
                return "ui.mailbox.trash";
            default:
                return "ui.mailbox.inbox";
        }
    }

    private static string GetMailboxFallbackLabel(EmailMailboxKind mailbox)
    {
        switch (mailbox)
        {
            case EmailMailboxKind.Sent:
                return "\uBCF4\uB0B8\uBA54\uC77C\uD568";
            case EmailMailboxKind.Drafts:
                return "\uC784\uC2DC\uBCF4\uAD00\uD568";
            case EmailMailboxKind.Spam:
                return "\uC2A4\uD338\uBA54\uC77C\uD568";
            case EmailMailboxKind.Trash:
                return "\uD734\uC9C0\uD1B5";
            default:
                return "\uBC1B\uC740\uBA54\uC77C\uD568";
        }
    }
}
