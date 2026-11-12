using System;
using System.Collections.Generic;
using UnityEngine;

public enum EvidenceBoardPresentationStage
{
    PersonalLocked = 0,
    PersonalReady = 1,
    Empty = 2,
    CaseBoard = 3
}

public static class EvidenceBoardRuntime
{
    private static readonly Dictionary<string, string> photoBySlotId =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> nameByNoteId =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> relationshipByNoteId =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static EvidenceBoardPresentationStage presentationStage =
        EvidenceBoardPresentationStage.PersonalLocked;

    public static event Action<string> Changed;
    public static event Action<string> NameNoteChanged;
    public static event Action<string> RelationshipNoteChanged;
    public static event Action<EvidenceBoardPresentationStage> PresentationStageChanged;

    public static EvidenceBoardPresentationStage PresentationStage => presentationStage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        photoBySlotId.Clear();
        nameByNoteId.Clear();
        relationshipByNoteId.Clear();
        presentationStage = EvidenceBoardPresentationStage.PersonalLocked;
        Changed = null;
        NameNoteChanged = null;
        RelationshipNoteChanged = null;
        PresentationStageChanged = null;
    }

    public static bool SetPresentationStage(EvidenceBoardPresentationStage nextStage)
    {
        nextStage = NormalizePresentationStage((int)nextStage);
        if (presentationStage == nextStage)
            return false;

        presentationStage = nextStage;
        PresentationStageChanged?.Invoke(presentationStage);
        return true;
    }

    public static bool SetPhoto(string slotId, string sourceId)
    {
        string normalizedSlotId = Normalize(slotId);
        string normalizedSourceId = Normalize(sourceId);
        if (string.IsNullOrEmpty(normalizedSlotId)
            || string.IsNullOrEmpty(normalizedSourceId)
            || !PrintedPhotoRuntime.ContainsSource(normalizedSourceId))
        {
            return false;
        }

        if (photoBySlotId.TryGetValue(normalizedSlotId, out string current)
            && string.Equals(current, normalizedSourceId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        bool movedFromOtherSlot = ClearPhotoBySourceInternal(normalizedSourceId, normalizedSlotId);
        photoBySlotId[normalizedSlotId] = normalizedSourceId;
        Changed?.Invoke(movedFromOtherSlot ? string.Empty : normalizedSlotId);
        return true;
    }

    public static bool ClearPhoto(string slotId)
    {
        string normalizedSlotId = Normalize(slotId);
        if (string.IsNullOrEmpty(normalizedSlotId) || !photoBySlotId.Remove(normalizedSlotId))
            return false;

        Changed?.Invoke(normalizedSlotId);
        return true;
    }

    public static bool ClearPhotoBySource(string sourceId)
    {
        string normalizedSourceId = Normalize(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId))
            return false;

        bool changed = ClearPhotoBySourceInternal(normalizedSourceId, null);
        if (changed)
            Changed?.Invoke(string.Empty);

        return changed;
    }

    public static bool IsSourceAttached(string sourceId)
    {
        string normalizedSourceId = Normalize(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId))
            return false;

        foreach (KeyValuePair<string, string> pair in photoBySlotId)
        {
            if (string.Equals(pair.Value, normalizedSourceId, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static bool TryGetPhotoSource(string slotId, out string sourceId)
    {
        sourceId = string.Empty;

        string normalizedSlotId = Normalize(slotId);
        if (string.IsNullOrEmpty(normalizedSlotId)
            || !photoBySlotId.TryGetValue(normalizedSlotId, out sourceId))
        {
            return false;
        }

        sourceId = Normalize(sourceId);
        return !string.IsNullOrEmpty(sourceId);
    }

    public static bool TryGetPhoto(string slotId, out string sourceId, out Sprite sprite)
    {
        sprite = null;
        if (!TryGetPhotoSource(slotId, out sourceId))
            return false;

        return SavedPhotoRuntime.TryGetSource(sourceId, out sprite);
    }

    public static bool SetNameNote(string noteId, string name)
    {
        string normalizedNoteId = Normalize(noteId);
        if (string.IsNullOrEmpty(normalizedNoteId))
            return false;

        string value = name ?? string.Empty;
        if (nameByNoteId.TryGetValue(normalizedNoteId, out string current)
            && string.Equals(current, value, StringComparison.Ordinal))
        {
            return true;
        }

        nameByNoteId[normalizedNoteId] = value;
        NameNoteChanged?.Invoke(normalizedNoteId);
        return true;
    }

    public static bool TryGetNameNote(string noteId, out string name)
    {
        name = string.Empty;

        string normalizedNoteId = Normalize(noteId);
        if (string.IsNullOrEmpty(normalizedNoteId))
            return false;

        return nameByNoteId.TryGetValue(normalizedNoteId, out name);
    }

    public static bool SetRelationshipNote(string noteId, string relationship)
    {
        string normalizedNoteId = Normalize(noteId);
        if (string.IsNullOrEmpty(normalizedNoteId))
            return false;

        string value = relationship ?? string.Empty;
        if (relationshipByNoteId.TryGetValue(normalizedNoteId, out string current)
            && string.Equals(current, value, StringComparison.Ordinal))
        {
            return true;
        }

        relationshipByNoteId[normalizedNoteId] = value;
        RelationshipNoteChanged?.Invoke(normalizedNoteId);
        return true;
    }

    public static bool TryGetRelationshipNote(string noteId, out string relationship)
    {
        relationship = string.Empty;

        string normalizedNoteId = Normalize(noteId);
        if (string.IsNullOrEmpty(normalizedNoteId))
            return false;

        return relationshipByNoteId.TryGetValue(normalizedNoteId, out relationship);
    }

    public static EvidenceBoardRuntimeSnapshot ExportSnapshot()
    {
        var snapshot = new EvidenceBoardRuntimeSnapshot
        {
            presentationStage = (int)presentationStage,
            slots = new List<EvidenceBoardSlotSnapshot>(),
            nameNotes = new List<EvidenceBoardNameNoteSnapshot>(),
            relationshipNotes = new List<EvidenceBoardRelationshipNoteSnapshot>()
        };

        HashSet<string> persistablePhotoSlotIds = CollectPersistablePhotoSlotIds();
        foreach (KeyValuePair<string, string> pair in photoBySlotId)
        {
            if (string.IsNullOrEmpty(pair.Key) || string.IsNullOrEmpty(pair.Value))
                continue;
            if (persistablePhotoSlotIds != null && !persistablePhotoSlotIds.Contains(pair.Key))
                continue;

            snapshot.slots.Add(new EvidenceBoardSlotSnapshot
            {
                slotId = pair.Key,
                sourceId = pair.Value
            });
        }

        snapshot.slots.Sort((left, right) => string.Compare(left.slotId, right.slotId, StringComparison.OrdinalIgnoreCase));
        HashSet<string> persistableNameNoteIds = CollectPersistableNameNoteIds();
        foreach (KeyValuePair<string, string> pair in nameByNoteId)
        {
            if (string.IsNullOrEmpty(pair.Key))
                continue;
            if (persistableNameNoteIds != null && !persistableNameNoteIds.Contains(pair.Key))
                continue;

            snapshot.nameNotes.Add(new EvidenceBoardNameNoteSnapshot
            {
                noteId = pair.Key,
                name = pair.Value ?? string.Empty
            });
        }

        snapshot.nameNotes.Sort((left, right) => string.Compare(left.noteId, right.noteId, StringComparison.OrdinalIgnoreCase));
        HashSet<string> persistableRelationshipNoteIds = CollectPersistableRelationshipNoteIds();
        foreach (KeyValuePair<string, string> pair in relationshipByNoteId)
        {
            if (string.IsNullOrEmpty(pair.Key))
                continue;
            if (persistableRelationshipNoteIds != null && !persistableRelationshipNoteIds.Contains(pair.Key))
                continue;

            snapshot.relationshipNotes.Add(new EvidenceBoardRelationshipNoteSnapshot
            {
                noteId = pair.Key,
                relationship = pair.Value ?? string.Empty
            });
        }

        snapshot.relationshipNotes.Sort((left, right) => string.Compare(left.noteId, right.noteId, StringComparison.OrdinalIgnoreCase));
        return snapshot;
    }

    private static HashSet<string> CollectPersistablePhotoSlotIds()
    {
        EvidenceBoardPhotoSlot[] photoSlots = UnityEngine.Object.FindObjectsByType<EvidenceBoardPhotoSlot>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        if (photoSlots == null || photoSlots.Length == 0)
            return null;

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < photoSlots.Length; i++)
        {
            EvidenceBoardPhotoSlot photoSlot = photoSlots[i];
            if (photoSlot != null && photoSlot.ShouldPersistPhotoSlot)
                ids.Add(photoSlot.SlotId);
        }

        return ids;
    }

    private static HashSet<string> CollectPersistableNameNoteIds()
    {
        EvidenceBoardNameNoteSlot[] noteSlots = UnityEngine.Object.FindObjectsByType<EvidenceBoardNameNoteSlot>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        if (noteSlots == null || noteSlots.Length == 0)
            return null;

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < noteSlots.Length; i++)
        {
            EvidenceBoardNameNoteSlot noteSlot = noteSlots[i];
            if (noteSlot != null && noteSlot.ShouldPersistNameNote)
                ids.Add(noteSlot.NoteId);
        }

        return ids;
    }

    private static HashSet<string> CollectPersistableRelationshipNoteIds()
    {
        EvidenceBoardNameNoteSlot[] noteSlots = UnityEngine.Object.FindObjectsByType<EvidenceBoardNameNoteSlot>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        if (noteSlots == null || noteSlots.Length == 0)
            return null;

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < noteSlots.Length; i++)
        {
            EvidenceBoardNameNoteSlot noteSlot = noteSlots[i];
            if (noteSlot != null && noteSlot.ShouldPersistRelationshipNote)
                ids.Add(noteSlot.NoteId);
        }

        return ids;
    }

    public static void ImportSnapshot(EvidenceBoardRuntimeSnapshot snapshot)
    {
        photoBySlotId.Clear();
        nameByNoteId.Clear();
        relationshipByNoteId.Clear();
        presentationStage = NormalizePresentationStage(snapshot != null ? snapshot.presentationStage : 0);

        if (snapshot != null && snapshot.slots != null)
        {
            for (int i = 0; i < snapshot.slots.Count; i++)
            {
                EvidenceBoardSlotSnapshot slot = snapshot.slots[i];
                if (slot == null)
                    continue;

                string slotId = Normalize(slot.slotId);
                string sourceId = Normalize(slot.sourceId);
                if (!string.IsNullOrEmpty(slotId) && !string.IsNullOrEmpty(sourceId))
                {
                    ClearPhotoBySourceInternal(sourceId, slotId);
                    photoBySlotId[slotId] = sourceId;
                }
            }
        }

        if (snapshot != null && snapshot.nameNotes != null)
        {
            for (int i = 0; i < snapshot.nameNotes.Count; i++)
            {
                EvidenceBoardNameNoteSnapshot note = snapshot.nameNotes[i];
                if (note == null)
                    continue;

                string noteId = Normalize(note.noteId);
                if (!string.IsNullOrEmpty(noteId))
                    nameByNoteId[noteId] = note.name ?? string.Empty;
            }
        }

        if (snapshot != null && snapshot.relationshipNotes != null)
        {
            for (int i = 0; i < snapshot.relationshipNotes.Count; i++)
            {
                EvidenceBoardRelationshipNoteSnapshot note = snapshot.relationshipNotes[i];
                if (note == null)
                    continue;

                string noteId = Normalize(note.noteId);
                if (!string.IsNullOrEmpty(noteId))
                    relationshipByNoteId[noteId] = note.relationship ?? string.Empty;
            }
        }

        Changed?.Invoke(string.Empty);
        NameNoteChanged?.Invoke(string.Empty);
        RelationshipNoteChanged?.Invoke(string.Empty);
        PresentationStageChanged?.Invoke(presentationStage);
    }

    private static EvidenceBoardPresentationStage NormalizePresentationStage(int value)
    {
        return value >= (int)EvidenceBoardPresentationStage.PersonalLocked
            && value <= (int)EvidenceBoardPresentationStage.CaseBoard
                ? (EvidenceBoardPresentationStage)value
                : EvidenceBoardPresentationStage.PersonalLocked;
    }

    private static bool ClearPhotoBySourceInternal(string sourceId, string exceptSlotId)
    {
        string normalizedSourceId = Normalize(sourceId);
        string normalizedExceptSlotId = Normalize(exceptSlotId);
        if (string.IsNullOrEmpty(normalizedSourceId))
            return false;

        var slotsToClear = new List<string>();
        foreach (KeyValuePair<string, string> pair in photoBySlotId)
        {
            if (!string.IsNullOrEmpty(normalizedExceptSlotId)
                && string.Equals(pair.Key, normalizedExceptSlotId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(pair.Value, normalizedSourceId, StringComparison.OrdinalIgnoreCase))
                slotsToClear.Add(pair.Key);
        }

        for (int i = 0; i < slotsToClear.Count; i++)
            photoBySlotId.Remove(slotsToClear[i]);

        return slotsToClear.Count > 0;
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
