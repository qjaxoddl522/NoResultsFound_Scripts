using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MystericNoteSequenceController : MonoBehaviour
{
    private const string PopupShownKey = "event.note-popup.shown";
    private const string PopupClaimKey = "event.note-popup.appear";
    private const string FirstNoteClaimKey = "event.note.first.delay";
    private const string SecondNoteClaimKey = "event.note.second.delay";

    [Header("Website State")]
    [SerializeField] private string siteAddress = "mysteric.com";
    [SerializeField] private string[] noteIds = { "contest-reward", "secret-invitation" };
    [SerializeField] private GameObject popupRoot;
    [SerializeField] private Button popupButton;
    [SerializeField] private GameObject pageRoot;
    [SerializeField] private MystericPageNoteController noteController;
    [SerializeField] private NoteDataSO[] notes;
    [Header("Popup")]
    [SerializeField] private float popupAppearDelay = 2f;
    [SerializeField] private float popupScaleDuration = 0.25f;
    [SerializeField] private float firstNoteDelay = 3f;
    [SerializeField] private float nextNoteDelay = 3f;
    [SerializeField] private bool clearExistingNotesOnAwake = true;
    [Header("Alert")]
    [SerializeField] private bool showAlertOnNoteReceived = true;
    [SerializeField] private Sprite alertIcon;
    [SerializeField] private string alertMessageFormat = "새 쪽지";
    [SerializeField] private float alertVisibleSeconds = 3f;

    private Coroutine firstNoteSequence;
    private Coroutine secondNoteSequence;
    private Coroutine popupAppearSequence;
    private bool isWaitingForSecondNote;
    private int highestSpawnedNoteIndex = -1;
    private Vector3 popupOriginalScale = Vector3.one;
    private bool hasCachedPopupOriginalScale;
    private bool ownsPopupClaim;
    private bool ownsFirstNoteClaim;
    private bool ownsSecondNoteClaim;
    private bool hasRestoredProgress;

    private bool IsPopupShown => WebsiteSessionState.GetBool(siteAddress, PopupShownKey);
    private bool IsFirstNoteReceived => WebsiteNoteState.IsReceived(siteAddress, GetNoteId(0));
    private bool IsSecondNoteReceived => WebsiteNoteState.IsReceived(siteAddress, GetNoteId(1));

    private void Awake()
    {
        CacheReferences();

        if (clearExistingNotesOnAwake)
            noteController?.ClearNotes();

        if (pageRoot != null)
            pageRoot.SetActive(false);

        HidePopupImmediately();
        BindPopupButton();
        RestoreProgress();
    }

    private void OnEnable()
    {
        CacheReferences();
        BindPopupButton();
        RestoreProgress();
        SchedulePopupAppearance();
    }

    private void OnDisable()
    {
        if (popupButton != null)
            popupButton.onClick.RemoveListener(OpenPageAndScheduleFirstNote);

        StopPendingSequences();
        ReleaseOwnedClaims();
    }

    public void OpenPageAndScheduleFirstNote()
    {
        StopPopupAppearance();
        ReleasePopupClaim();

        if (popupRoot != null)
            popupRoot.SetActive(false);

        if (pageRoot != null)
            pageRoot.SetActive(true);

        if (IsFirstNoteReceived)
            return;

        if (firstNoteSequence != null || !WebsiteSessionState.TryClaim(siteAddress, FirstNoteClaimKey))
            return;

        ownsFirstNoteClaim = true;
        firstNoteSequence = StartCoroutine(SpawnFirstNoteAfterDelay());
    }

    private IEnumerator SpawnFirstNoteAfterDelay()
    {
        yield return new WaitForSeconds(firstNoteDelay);

        WebsiteNoteState.MarkReceived(siteAddress, GetNoteId(0));
        ReleaseFirstNoteClaim();
        SpawnNote(0, true);
        firstNoteSequence = null;
    }

    private void HandleNoteSelected(NoteItem selectedNote)
    {
        if (selectedNote == null || selectedNote.Data == null)
            return;

        if (highestSpawnedNoteIndex != 0 || isWaitingForSecondNote || IsSecondNoteReceived)
            return;

        if (notes == null || notes.Length < 2 || notes[0] != selectedNote.Data)
            return;

        if (!WebsiteSessionState.TryClaim(siteAddress, SecondNoteClaimKey))
            return;

        ownsSecondNoteClaim = true;
        secondNoteSequence = StartCoroutine(SpawnSecondNoteAfterDelay());
    }

    private IEnumerator SpawnSecondNoteAfterDelay()
    {
        isWaitingForSecondNote = true;
        yield return new WaitForSeconds(nextNoteDelay);

        WebsiteNoteState.MarkReceived(siteAddress, GetNoteId(1));
        ReleaseSecondNoteClaim();
        SpawnNote(1, true);
        isWaitingForSecondNote = false;
        secondNoteSequence = null;
    }

    private void SpawnNote(int noteIndex, bool showAlert)
    {
        if (notes == null || noteIndex < 0 || noteIndex >= notes.Length || notes[noteIndex] == null)
            return;

        if (noteController == null)
        {
            Debug.LogWarning("MystericNoteSequenceController needs a MystericPageNoteController.", this);
            return;
        }

        string noteId = GetNoteId(noteIndex);
        NoteItem noteItem = noteController.Receive(
            notes[noteIndex],
            HandleNoteSelected,
            showAlert && showAlertOnNoteReceived,
            alertIcon,
            alertMessageFormat,
            alertVisibleSeconds,
            this,
            siteAddress,
            noteId);

        if (noteItem != null)
        {
            highestSpawnedNoteIndex = Mathf.Max(highestSpawnedNoteIndex, noteIndex);

            if (showAlert)
                RaiseNoteReceivedInvestigation(noteId, noteIndex);
        }
    }

    private void RaiseNoteReceivedInvestigation(string noteId, int noteIndex)
    {
        InvestigationEventBus.Raise(
            "note.received",
            this,
            BuildNoteSubjectKey(noteId),
            new Dictionary<string, string>
            {
                ["siteAddress"] = siteAddress,
                ["noteId"] = noteId,
                ["noteIndex"] = noteIndex.ToString()
            });
    }

    private string BuildNoteSubjectKey(string noteId)
    {
        return $"{siteAddress}:{noteId}";
    }

    private void SchedulePopupAppearance()
    {
        if (popupRoot == null || popupButton == null || IsFirstNoteReceived || IsPopupShown)
            return;

        if (!WebsiteSessionState.TryClaim(siteAddress, PopupClaimKey))
            return;

        ownsPopupClaim = true;
        popupAppearSequence = StartCoroutine(ShowPopupAfterDelay());
    }

    private IEnumerator ShowPopupAfterDelay()
    {
        HidePopupImmediately();

        if (popupAppearDelay > 0f)
            yield return new WaitForSeconds(popupAppearDelay);

        if (popupRoot == null || popupButton == null || IsFirstNoteReceived)
        {
            ReleasePopupClaim();
            popupAppearSequence = null;
            yield break;
        }

        popupRoot.SetActive(true);

        Transform popupTransform = popupRoot.transform;
        float duration = Mathf.Max(0.01f, popupScaleDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            popupTransform.localScale = Vector3.LerpUnclamped(Vector3.zero, popupOriginalScale, eased);
            yield return null;
        }

        popupTransform.localScale = popupOriginalScale;
        WebsiteSessionState.SetBool(siteAddress, PopupShownKey, true);
        ReleasePopupClaim();
        popupAppearSequence = null;
    }

    private void RestoreProgress()
    {
        if (hasRestoredProgress)
            return;

        hasRestoredProgress = true;
        highestSpawnedNoteIndex = -1;

        // Rebuild the account's existing inbox without treating restored notes as new delivery.
        if (IsFirstNoteReceived)
            SpawnNote(0, false);

        if (IsSecondNoteReceived)
            SpawnNote(1, false);

        if (IsPopupShown && popupRoot != null)
        {
            CachePopupOriginalScale();
            popupRoot.SetActive(true);
            popupRoot.transform.localScale = popupOriginalScale;
        }
    }

    private string GetNoteId(int noteIndex)
    {
        if (noteIds != null
            && noteIndex >= 0
            && noteIndex < noteIds.Length
            && !string.IsNullOrWhiteSpace(noteIds[noteIndex]))
        {
            return noteIds[noteIndex];
        }

        return $"note-{noteIndex + 1}";
    }

    private void HidePopupImmediately()
    {
        if (popupRoot == null)
            return;

        CachePopupOriginalScale();
        popupRoot.transform.localScale = Vector3.zero;
        popupRoot.SetActive(false);
    }

    private void StopPopupAppearance()
    {
        if (popupAppearSequence == null)
            return;

        StopCoroutine(popupAppearSequence);
        popupAppearSequence = null;
    }

    private void StopPendingSequences()
    {
        StopPopupAppearance();

        if (firstNoteSequence != null)
        {
            StopCoroutine(firstNoteSequence);
            firstNoteSequence = null;
        }

        if (secondNoteSequence != null)
        {
            StopCoroutine(secondNoteSequence);
            secondNoteSequence = null;
        }

        isWaitingForSecondNote = false;
    }

    private void ReleaseOwnedClaims()
    {
        ReleasePopupClaim();
        ReleaseFirstNoteClaim();
        ReleaseSecondNoteClaim();
    }

    private void ReleasePopupClaim()
    {
        if (!ownsPopupClaim)
            return;

        WebsiteSessionState.ReleaseClaim(siteAddress, PopupClaimKey);
        ownsPopupClaim = false;
    }

    private void ReleaseFirstNoteClaim()
    {
        if (!ownsFirstNoteClaim)
            return;

        WebsiteSessionState.ReleaseClaim(siteAddress, FirstNoteClaimKey);
        ownsFirstNoteClaim = false;
    }

    private void ReleaseSecondNoteClaim()
    {
        if (!ownsSecondNoteClaim)
            return;

        WebsiteSessionState.ReleaseClaim(siteAddress, SecondNoteClaimKey);
        ownsSecondNoteClaim = false;
    }

    private void CachePopupOriginalScale()
    {
        if (popupRoot == null || hasCachedPopupOriginalScale)
            return;

        Vector3 currentScale = popupRoot.transform.localScale;
        if (currentScale == Vector3.zero)
            return;

        popupOriginalScale = currentScale;
        hasCachedPopupOriginalScale = true;
    }

    private void CacheReferences()
    {
        if (popupRoot == null)
        {
            Transform popup = FindChild(transform, "Popup");
            if (popup != null)
                popupRoot = popup.gameObject;
        }

        if (popupButton == null && popupRoot != null)
            popupButton = popupRoot.GetComponentInChildren<Button>(true);

        CachePopupOriginalScale();

        if (pageRoot == null)
            pageRoot = FindChild(transform, "Page")?.gameObject;

        if (noteController == null)
            noteController = GetComponentInChildren<MystericPageNoteController>(true);

        if (noteController == null)
            noteController = GetComponentInParent<MystericPageNoteController>(true);
    }

    private void BindPopupButton()
    {
        if (popupButton == null)
            return;

        popupButton.onClick.RemoveListener(OpenPageAndScheduleFirstNote);
        popupButton.onClick.AddListener(OpenPageAndScheduleFirstNote);
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChild(root.GetChild(i), childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
