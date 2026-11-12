using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class MystericPageNoteController : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Transform noteListContainer = null;
    [SerializeField] private NoteItem noteItemPrefab = null;
    [SerializeField] private NoteContentViewer contentViewer = null;
    [SerializeField] private bool clearExistingNotesOnAwake = true;

    [Header("Alert")]
    [SerializeField] private bool showAlertOnNoteReceived = true;
    [SerializeField] private Sprite alertIcon = null;
    [SerializeField] private string alertMessageFormat = "새 쪽지";
    [SerializeField] private float alertVisibleSeconds = 3f;

    private bool hasClearedInitialNotes;
    private readonly Dictionary<NoteItem, NoteStateReference> noteStateReferences =
        new Dictionary<NoteItem, NoteStateReference>();

    private void Awake()
    {
        CacheReferences();
        ClearInitialNotesIfNeeded();

        if (contentViewer != null)
            contentViewer.ShowList();
    }

    private void OnEnable()
    {
        WebsiteSessionState.Changed -= HandleWebsiteStateChanged;
        WebsiteSessionState.Changed += HandleWebsiteStateChanged;
        RefreshTrackedReadStates();
    }

    private void OnDisable()
    {
        WebsiteSessionState.Changed -= HandleWebsiteStateChanged;
    }

    public NoteItem Receive(NoteDataSO noteData, Action<NoteItem> selected = null)
    {
        return Receive(
            noteData,
            selected,
            showAlertOnNoteReceived,
            alertIcon,
            alertMessageFormat,
            alertVisibleSeconds,
            this);
    }

    public NoteItem Receive(
        NoteDataSO noteData,
        Action<NoteItem> selected,
        bool showAlert,
        Sprite alertIcon,
        string alertMessageFormat,
        float alertVisibleSeconds,
        Component alertContext,
        string siteAddress = null,
        string noteId = null)
    {
        CacheReferences();
        ClearInitialNotesIfNeeded();

        if (noteData == null)
            return null;

        if (noteListContainer == null || noteItemPrefab == null)
        {
            Debug.LogWarning("Mysteric page note UI is not configured.", this);
            return null;
        }

        NoteItem noteItem = Instantiate(noteItemPrefab, noteListContainer, false);
        noteItem.gameObject.SetActive(true);
        noteItem.Configure(
            noteData,
            item => HandleNoteSelected(item, selected, siteAddress, noteId),
            contentViewer);

        if (!string.IsNullOrWhiteSpace(siteAddress) && !string.IsNullOrWhiteSpace(noteId))
        {
            WebsiteNoteState.MarkReceived(siteAddress, noteId);
            noteItem.SetRead(WebsiteNoteState.IsRead(siteAddress, noteId));
            noteStateReferences[noteItem] = new NoteStateReference(siteAddress, noteId);
        }
        else
        {
            noteItem.MarkUnread();
        }

        noteItem.transform.SetSiblingIndex(0);

        ShowNoteReceivedAlert(noteData, showAlert, alertIcon, alertMessageFormat, alertVisibleSeconds, alertContext);
        return noteItem;
    }

    public void ClearNotes()
    {
        CacheReferences();
        noteStateReferences.Clear();

        if (noteListContainer == null)
            return;

        for (int i = noteListContainer.childCount - 1; i >= 0; i--)
        {
            Transform child = noteListContainer.GetChild(i);
            NoteItem noteItem = child.GetComponent<NoteItem>();
            if (noteItem != null)
                Destroy(child.gameObject);
        }

        if (contentViewer != null)
            contentViewer.ShowList();
    }

    private void HandleNoteSelected(
        NoteItem item,
        Action<NoteItem> selected,
        string siteAddress,
        string noteId)
    {
        if (item == null)
            return;

        item.MarkRead();

        if (!string.IsNullOrWhiteSpace(siteAddress) && !string.IsNullOrWhiteSpace(noteId))
            WebsiteNoteState.MarkRead(siteAddress, noteId);

        InvestigationEventBus.Raise("note.read", this, BuildNoteSubjectKey(item, siteAddress, noteId));
        selected?.Invoke(item);
    }

    private static string BuildNoteSubjectKey(NoteItem item, string siteAddress, string noteId)
    {
        if (!string.IsNullOrWhiteSpace(siteAddress) && !string.IsNullOrWhiteSpace(noteId))
            return $"{siteAddress}:{noteId}";

        if (item != null && item.Data != null)
            return item.Data.name;

        return item != null ? item.Title : string.Empty;
    }

    private void HandleWebsiteStateChanged(string siteKey, string stateKey)
    {
        RefreshTrackedReadStates(siteKey);
    }

    private void RefreshTrackedReadStates(string changedSiteKey = null)
    {
        string normalizedChangedSite = WebsiteSessionState.NormalizeSiteKey(changedSiteKey);
        List<NoteItem> missingItems = null;

        foreach (KeyValuePair<NoteItem, NoteStateReference> pair in noteStateReferences)
        {
            NoteItem item = pair.Key;
            if (item == null)
            {
                missingItems ??= new List<NoteItem>();
                missingItems.Add(item);
                continue;
            }

            NoteStateReference reference = pair.Value;
            if (!string.IsNullOrEmpty(normalizedChangedSite)
                && !string.Equals(
                    WebsiteSessionState.NormalizeSiteKey(reference.SiteAddress),
                    normalizedChangedSite,
                    StringComparison.Ordinal))
            {
                continue;
            }

            item.SetRead(WebsiteNoteState.IsRead(reference.SiteAddress, reference.NoteId));
        }

        if (missingItems == null)
            return;

        for (int i = 0; i < missingItems.Count; i++)
            noteStateReferences.Remove(missingItems[i]);
    }

    private void ClearInitialNotesIfNeeded()
    {
        if (hasClearedInitialNotes)
            return;

        if (clearExistingNotesOnAwake)
            ClearNotes();

        hasClearedInitialNotes = true;
    }

    private void CacheReferences()
    {
        if (noteListContainer == null)
            noteListContainer = FindChild(transform, "NoteGroup");

        if (noteItemPrefab == null && noteListContainer != null)
            noteItemPrefab = noteListContainer.GetComponentInChildren<NoteItem>(true);

        if (contentViewer == null)
            contentViewer = GetComponentInChildren<NoteContentViewer>(true);
    }

    private void ShowNoteReceivedAlert(
        NoteDataSO noteData,
        bool showAlert,
        Sprite alertIcon,
        string alertMessageFormat,
        float alertVisibleSeconds,
        Component alertContext)
    {
        if (!showAlert || noteData == null || AlertManager.Instance == null)
            return;

        string title = string.IsNullOrEmpty(noteData.Title) ? "쪽지" : noteData.Title;
        string message = FormatAlertMessage(alertMessageFormat, title, noteData.Writer, noteData.Content);
        AlertManager.Instance.ShowAlert(ResolveAlertIcon(alertIcon, alertContext), message, alertVisibleSeconds);
    }

    private static Sprite ResolveAlertIcon(Sprite alertIcon, Component alertContext)
    {
        if (alertIcon != null)
            return alertIcon;

        if (alertContext == null)
            return null;

        OSProgramWindow window = alertContext.GetComponentInParent<OSProgramWindow>(true);
        if (window != null && window.ProgramDefinition != null)
            return OSProgramIcon.FindIconSprite(window.ProgramDefinition);

        return null;
    }

    private static string FormatAlertMessage(string alertMessageFormat, string title, string writer, string content)
    {
        if (string.IsNullOrEmpty(alertMessageFormat))
            return title;

        try
        {
            return string.Format(alertMessageFormat, title, writer, content);
        }
        catch (FormatException)
        {
            return title;
        }
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (string.Equals(root.name, childName, StringComparison.OrdinalIgnoreCase))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChild(root.GetChild(i), childName);
            if (found != null)
                return found;
        }

        return null;
    }

    private readonly struct NoteStateReference
    {
        public NoteStateReference(string siteAddress, string noteId)
        {
            SiteAddress = siteAddress;
            NoteId = noteId;
        }

        public string SiteAddress { get; }
        public string NoteId { get; }
    }
}
