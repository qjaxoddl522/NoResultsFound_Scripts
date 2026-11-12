using UnityEngine;

[CreateAssetMenu(menuName = "Program/Mysteric/Note Data")]
public class NoteDataSO : ScriptableObject
{
    [SerializeField] private string title;
    [SerializeField] private string writer;
    [SerializeField, TextArea(3, 12)] private string content;
    [SerializeField] private bool hasAttachment;
    [SerializeField] private string attachmentId;
    [SerializeField] private string attachmentLabel;

    public string Title => title;
    public string Writer => writer;
    public string Content => content;
    public bool HasAttachment => hasAttachment;
    public string AttachmentId => attachmentId;
    public string AttachmentLabel => attachmentLabel;

    public void SetTitle(string value)
    {
        title = value ?? string.Empty;
    }

    public void SetWriter(string value)
    {
        writer = value ?? string.Empty;
    }

    public void SetContent(string value)
    {
        content = value ?? string.Empty;
    }

    public void SetHasAttachment(bool value)
    {
        hasAttachment = value;
    }

    public void SetAttachmentId(string value)
    {
        attachmentId = value ?? string.Empty;
    }

    public void SetAttachmentLabel(string value)
    {
        attachmentLabel = value ?? string.Empty;
    }

    public void SetData(string title, string writer, string content)
    {
        SetTitle(title);
        SetWriter(writer);
        SetContent(content);
    }

    public void SetData(string title, string writer, string content, bool hasAttachment)
    {
        SetData(title, writer, content);
        SetHasAttachment(hasAttachment);
    }

    public void SetData(string title, string writer, string content, bool hasAttachment, string attachmentId)
    {
        SetData(title, writer, content, hasAttachment);
        SetAttachmentId(attachmentId);
    }
}
