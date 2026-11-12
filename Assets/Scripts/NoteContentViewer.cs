using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class NoteContentViewer : MonoBehaviour
{
    [Serializable]
    private class AttachmentAction
    {
        [SerializeField] private string attachmentId;
        [SerializeField] private UnityEvent action = new UnityEvent();

        public string AttachmentId => attachmentId;

        public void Invoke()
        {
            action?.Invoke();
        }
    }

    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text writerText;
    [SerializeField] private TMP_Text contentText;
    [SerializeField] private GameObject contentRoot;
    [SerializeField] private GameObject groupToHideOnShow;
    [SerializeField] private Button backButton;
    [SerializeField] private Button attachmentButton;
    [SerializeField] private string listTitleText = "목록";
    [SerializeField] private string emptyTitleText = "쪽지";
    [SerializeField] private string emptyWriterText = string.Empty;
    [SerializeField] private string emptyContentText = string.Empty;
    [SerializeField] private AttachmentAction[] attachmentActions = Array.Empty<AttachmentAction>();
    [SerializeField] private UnityEvent attachmentButtonClicked = new UnityEvent();

    private readonly HashSet<string> openedAttachmentIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private NoteDataSO currentNoteData;
    public NoteDataSO CurrentNoteData => currentNoteData;

    private void Awake()
    {
        CacheReferences();
        BindBackButton();
        BindAttachmentButton();
        ShowList();
    }

    private void OnEnable()
    {
        CacheReferences();
        BindBackButton();
        BindAttachmentButton();
    }

    private void OnDisable()
    {
        if (backButton != null)
        {
            backButton.onClick.RemoveListener(Hide);
            backButton.onClick.RemoveListener(ShowList);
        }

        if (attachmentButton != null)
            attachmentButton.onClick.RemoveListener(OpenCurrentAttachment);
    }

    public void Show(NoteItem item)
    {
        if (item == null)
        {
            Clear();
            return;
        }

        currentNoteData = item.Data;
        Show(item.Title, item.Writer, item.Content, item.HasAttachment);
    }

    public void Show(NoteDataSO noteData)
    {
        if (noteData == null)
        {
            Clear();
            return;
        }

        currentNoteData = noteData;
        Show(noteData.Title, noteData.Writer, noteData.Content, noteData.HasAttachment);
    }

    public void Show(string title, string writer, string content)
    {
        Show(title, writer, content, false);
    }

    public void Show(string title, string writer, string content, bool hasAttachment)
    {
        CacheReferences();
        BindAttachmentButton();

        if (contentRoot != null)
            contentRoot.SetActive(true);

        if (groupToHideOnShow != null)
            groupToHideOnShow.SetActive(true);

        SetBackButtonVisible(true);

        if (titleText != null)
            titleText.text = string.IsNullOrEmpty(title) ? emptyTitleText : title;

        if (writerText != null)
            writerText.text = string.IsNullOrEmpty(writer) ? emptyWriterText : writer;

        if (contentText != null)
            contentText.text = string.IsNullOrEmpty(content) ? emptyContentText : content;

        SetAttachmentButtonVisible(hasAttachment);
    }

    public void Clear()
    {
        CacheReferences();

        if (titleText != null)
            titleText.text = emptyTitleText;

        if (writerText != null)
            writerText.text = emptyWriterText;

        if (contentText != null)
            contentText.text = emptyContentText;

        currentNoteData = null;
        SetAttachmentButtonVisible(false);
    }

    public void Hide()
    {
        ShowList();
    }

    public void ShowList()
    {
        CacheReferences();

        if (groupToHideOnShow != null)
            groupToHideOnShow.SetActive(true);

        if (contentRoot != null)
            contentRoot.SetActive(false);

        SetBackButtonVisible(false);

        if (titleText != null)
            titleText.text = listTitleText;

        if (writerText != null)
            writerText.text = emptyWriterText;

        if (contentText != null)
            contentText.text = emptyContentText;

        currentNoteData = null;
        SetAttachmentButtonVisible(false);
    }

    public void OpenCurrentAttachment()
    {
        if (currentNoteData == null || !currentNoteData.HasAttachment)
            return;

        string attachmentId = currentNoteData.AttachmentId;
        if (IsAttachmentOpened(attachmentId))
            return;

        bool invoked = TryInvokeAttachmentAction(attachmentId);
        if (!invoked)
            attachmentButtonClicked?.Invoke();

        MarkAttachmentOpened(attachmentId);
    }

    private bool IsAttachmentOpened(string attachmentId)
    {
        return !string.IsNullOrWhiteSpace(attachmentId) && openedAttachmentIds.Contains(attachmentId);
    }

    private void MarkAttachmentOpened(string attachmentId)
    {
        if (!string.IsNullOrWhiteSpace(attachmentId))
            openedAttachmentIds.Add(attachmentId);
    }

    private bool TryInvokeAttachmentAction(string attachmentId)
    {
        if (string.IsNullOrWhiteSpace(attachmentId) || attachmentActions == null)
            return false;

        for (int i = 0; i < attachmentActions.Length; i++)
        {
            AttachmentAction attachmentAction = attachmentActions[i];

            if (attachmentAction == null)
                continue;

            if (!string.Equals(attachmentAction.AttachmentId, attachmentId, StringComparison.OrdinalIgnoreCase))
                continue;

            attachmentAction.Invoke();
            return true;
        }

        return false;
    }

    private void CacheReferences()
    {
        if (titleText == null)
            titleText = FindText(transform, "NoteTitle", "Text_NoteTitle");

        if (writerText == null)
            writerText = FindText(transform, "NoteWriter", "Writer", "Text_Writer", "Author", "Text_Author");

        if (contentText == null)
            contentText = FindText(transform, "NoteContent", "Content", "Text_Content", "Body", "Text_Body");

        if (contentText == null)
        {
            Transform popup = FindChild(transform, "Popup");
            if (popup != null)
            {
                contentText = popup.GetComponentInChildren<TMP_Text>(true);

                if (writerText == null)
                    writerText = FindText(popup, "Writer", "Text_Writer", "Author", "Text_Author");
            }
        }

        if (contentText == null)
            contentText = FindText(transform, "Text (TMP)");

        if (contentRoot == null && contentText != null)
            contentRoot = contentText.transform.parent != null ? contentText.transform.parent.gameObject : contentText.gameObject;

        if (groupToHideOnShow == null)
            groupToHideOnShow = FindChild(transform, "NoteGroup")?.gameObject;

        if (backButton == null)
        {
            Transform back = FindChild(transform, "Back", "BackButton", "Btn_Back");
            if (back != null)
                backButton = back.GetComponent<Button>();
        }

        if (attachmentButton == null)
        {
            Transform attachment = FindChild(transform, "NoteFile", "AttachmentButton", "Btn_Attachment", "FileButton");
            if (attachment != null)
                attachmentButton = attachment.GetComponent<Button>();
        }
    }

    private void BindBackButton()
    {
        if (backButton == null)
            return;

        backButton.onClick.RemoveListener(Hide);
        backButton.onClick.RemoveListener(ShowList);
        backButton.onClick.AddListener(Hide);
    }

    private void BindAttachmentButton()
    {
        if (attachmentButton == null)
            return;

        attachmentButton.onClick.RemoveListener(OpenCurrentAttachment);
        attachmentButton.onClick.AddListener(OpenCurrentAttachment);
    }

    private void SetBackButtonVisible(bool visible)
    {
        if (backButton != null)
            backButton.gameObject.SetActive(visible);
    }

    private void SetAttachmentButtonVisible(bool visible)
    {
        if (attachmentButton != null)
            attachmentButton.gameObject.SetActive(visible);
    }

    private static TMP_Text FindText(Transform root, params string[] names)
    {
        Transform found = FindChild(root, names);
        return found != null ? found.GetComponent<TMP_Text>() : null;
    }

    private static Transform FindChild(Transform root, params string[] names)
    {
        if (root == null)
            return null;

        for (int i = 0; i < names.Length; i++)
        {
            if (string.Equals(root.name, names[i], StringComparison.OrdinalIgnoreCase))
                return root;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChild(root.GetChild(i), names);

            if (found != null)
                return found;
        }

        return null;
    }
}
