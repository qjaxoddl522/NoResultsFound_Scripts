using UnityEngine;

[CreateAssetMenu(menuName = "Program/Email/Message", fileName = "EmailMessage")]
public sealed class EmailMessageSO : ScriptableObject
{
    [SerializeField] private string mailId = "mail-id";
    [SerializeField] private EmailMailboxKind mailbox = EmailMailboxKind.Inbox;
    [SerializeField] private string sender = "NOTE MAIL";
    [SerializeField] private string recipient = "inchomi@zmail.com";
    [SerializeField] private string subject = "Subject";
    [SerializeField, TextArea(4, 16)] private string body = "Mail body";
    [SerializeField] private string dateText = "2010-05-18 09:21";
    [SerializeField] private string sizeText = "12KB";
    [SerializeField] private bool unreadByDefault = true;
    [SerializeField] private string[] attachmentNames = new string[0];

    public string MailId => string.IsNullOrWhiteSpace(mailId) ? name : mailId.Trim();
    public EmailMailboxKind Mailbox => mailbox;
    public string Sender => sender;
    public string Recipient => recipient;
    public string Subject => subject;
    public string Body => body;
    public string SenderLocalizationKey => BuildLocalizationKey("sender");
    public string SubjectLocalizationKey => BuildLocalizationKey("subject");
    public string BodyLocalizationKey => BuildLocalizationKey("body");
    public string DateText => dateText;
    public string SizeText => sizeText;
    public bool UnreadByDefault => unreadByDefault;
    public string[] AttachmentNames => attachmentNames;
    public bool HasAttachments => attachmentNames != null && attachmentNames.Length > 0;

    private string BuildLocalizationKey(string field)
    {
        return $"{MailId}.{field}";
    }
}
