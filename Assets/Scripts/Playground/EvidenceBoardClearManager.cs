using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class EvidenceBoardClearManager : MonoBehaviour
{
    [Header("Required Notes")]
    [SerializeField] private EvidenceBoardNameNoteSlot[] requiredNameNotes = Array.Empty<EvidenceBoardNameNoteSlot>();
    [SerializeField] private EvidenceBoardNameNoteSlot[] requiredRelationshipNotes = Array.Empty<EvidenceBoardNameNoteSlot>();

    [Header("Required Photos")]
    [SerializeField] private EvidenceBoardPhotoSlot[] requiredPhotoSlots = Array.Empty<EvidenceBoardPhotoSlot>();

    [Header("Clear")]
    [SerializeField] private bool logWhenCleared = true;
    [SerializeField] private string clearLogMessage = "[EvidenceBoardClearManager] Board clear.";
    [SerializeField] private bool fireOnlyOnce = true;
    [SerializeField, Min(0)] private int settleEvaluationFrames = 5;

    [Header("Story Trigger")]
    [SerializeField] private StoryEventSO clearedStoryEvent;
    [SerializeField] private string clearedStoryEventId = "evidence.board.cleared";
    [SerializeField] private string clearedSubjectKey = "evidence-board";

    private bool evaluationPending;
    private int remainingSettleEvaluationFrames;
    private bool hasCleared;

    public bool IsCleared => hasCleared;

    private void OnEnable()
    {
        EvidenceBoardRuntime.Changed -= HandleEvidenceBoardPhotoChanged;
        EvidenceBoardRuntime.Changed += HandleEvidenceBoardPhotoChanged;
        EvidenceBoardRuntime.NameNoteChanged -= HandleEvidenceBoardNoteChanged;
        EvidenceBoardRuntime.NameNoteChanged += HandleEvidenceBoardNoteChanged;
        EvidenceBoardRuntime.RelationshipNoteChanged -= HandleEvidenceBoardNoteChanged;
        EvidenceBoardRuntime.RelationshipNoteChanged += HandleEvidenceBoardNoteChanged;
        RequestEvaluation(settleEvaluationFrames);
    }

    private void OnDisable()
    {
        EvidenceBoardRuntime.Changed -= HandleEvidenceBoardPhotoChanged;
        EvidenceBoardRuntime.NameNoteChanged -= HandleEvidenceBoardNoteChanged;
        EvidenceBoardRuntime.RelationshipNoteChanged -= HandleEvidenceBoardNoteChanged;
        evaluationPending = false;
        remainingSettleEvaluationFrames = 0;
    }

    private void LateUpdate()
    {
        if (!evaluationPending && remainingSettleEvaluationFrames <= 0)
            return;

        evaluationPending = false;
        bool cleared = TryEvaluateClearCondition();
        if (!cleared && !hasCleared && remainingSettleEvaluationFrames > 0)
        {
            remainingSettleEvaluationFrames--;
            evaluationPending = true;
        }
    }

    [ContextMenu("Evaluate Clear Condition")]
    public void EvaluateClearCondition()
    {
        TryEvaluateClearCondition();
    }

    private bool TryEvaluateClearCondition()
    {
        if (fireOnlyOnce && hasCleared)
            return true;

        RefreshRequiredConditionState();
        if (!AreAllRequiredConditionsSolved())
            return false;

        hasCleared = true;
        remainingSettleEvaluationFrames = 0;
        if (logWhenCleared)
            Debug.Log(clearLogMessage, this);

        RaiseClearedStoryEvent();
        return true;
    }

    private void RaiseClearedStoryEvent()
    {
        string subjectKey = Normalize(clearedSubjectKey);
        if (clearedStoryEvent != null)
        {
            StoryEventBus.Raise(clearedStoryEvent, subjectKey, this);
            return;
        }

        StoryEventBus.Raise(clearedStoryEventId, subjectKey, this);
    }

    private void HandleEvidenceBoardNoteChanged(string _)
    {
        RequestEvaluation(settleEvaluationFrames);
    }

    private void HandleEvidenceBoardPhotoChanged(string _)
    {
        RequestEvaluation(settleEvaluationFrames);
    }

    private void RequestEvaluation(int settleFrames)
    {
        evaluationPending = true;
        remainingSettleEvaluationFrames = Mathf.Max(
            remainingSettleEvaluationFrames,
            Mathf.Max(0, settleFrames));
    }

    private void RefreshRequiredConditionState()
    {
        RefreshNotes(requiredNameNotes);
        RefreshNotes(requiredRelationshipNotes);
        RefreshPhotoSlots(requiredPhotoSlots);
    }

    private bool AreAllRequiredConditionsSolved()
    {
        return HasAnyRequiredCondition()
            && AreAllNotesSolved(requiredNameNotes, EvidenceBoardNameNoteSlot.NoteRole.PlayerInputName)
            && AreAllNotesSolved(requiredRelationshipNotes, EvidenceBoardNameNoteSlot.NoteRole.PlayerInputRelationship)
            && AreAllPhotoSlotsSolved(requiredPhotoSlots);
    }

    private bool HasAnyRequiredCondition()
    {
        return HasAnyNote(requiredNameNotes)
            || HasAnyNote(requiredRelationshipNotes)
            || HasAnyPhotoSlot(requiredPhotoSlots);
    }

    private static bool HasAnyNote(EvidenceBoardNameNoteSlot[] slots)
    {
        return slots != null && slots.Length > 0;
    }

    private static bool HasAnyPhotoSlot(EvidenceBoardPhotoSlot[] slots)
    {
        return slots != null && slots.Length > 0;
    }

    private static bool AreAllNotesSolved(
        EvidenceBoardNameNoteSlot[] slots,
        EvidenceBoardNameNoteSlot.NoteRole expectedRole)
    {
        if (slots == null)
            return true;

        for (int i = 0; i < slots.Length; i++)
        {
            EvidenceBoardNameNoteSlot slot = slots[i];
            if (slot == null || slot.Role != expectedRole || !slot.IsCorrectSolved)
                return false;
        }

        return true;
    }

    private static bool AreAllPhotoSlotsSolved(EvidenceBoardPhotoSlot[] slots)
    {
        if (slots == null)
            return true;

        for (int i = 0; i < slots.Length; i++)
        {
            EvidenceBoardPhotoSlot slot = slots[i];
            if (slot == null || !slot.HasCorrectAnswer || !slot.IsCorrectSolved)
                return false;
        }

        return true;
    }

    private static void RefreshNotes(EvidenceBoardNameNoteSlot[] slots)
    {
        if (slots == null)
            return;

        for (int i = 0; i < slots.Length; i++)
        {
            EvidenceBoardNameNoteSlot slot = slots[i];
            if (slot != null)
                slot.RefreshRuntimeState();
        }
    }

    private static void RefreshPhotoSlots(EvidenceBoardPhotoSlot[] slots)
    {
        if (slots == null)
            return;

        for (int i = 0; i < slots.Length; i++)
        {
            EvidenceBoardPhotoSlot slot = slots[i];
            if (slot != null)
                slot.RefreshRuntimeState();
        }
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
