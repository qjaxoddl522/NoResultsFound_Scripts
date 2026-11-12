using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Program/Email/Mailbox Database", fileName = "EmailMailboxDatabase")]
public sealed class EmailMailboxDatabaseSO : ScriptableObject
{
    [SerializeField] private string siteAddress = "zmail.com";
    [SerializeField] private EmailMailboxKind defaultMailbox = EmailMailboxKind.Inbox;
    [SerializeField] private EmailMessageSO[] messages = Array.Empty<EmailMessageSO>();

    public string SiteAddress => string.IsNullOrWhiteSpace(siteAddress) ? "zmail.com" : siteAddress.Trim();
    public EmailMailboxKind DefaultMailbox => defaultMailbox;
    public EmailMessageSO[] Messages => messages;
}
