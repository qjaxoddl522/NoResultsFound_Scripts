using UnityEngine;

public sealed class PlaygroundNoteInteractable : RoomInteractable
{
    [SerializeField] private PlaygroundNoteDefinitionSO noteDefinition;
    [SerializeField] private PlaygroundNoteReaderOverlay noteReaderOverlay;
    [SerializeField] private string promptOverride;
    [SerializeField] private string pickupSoundEventId = "playground_note_pickup";

    public PlaygroundNoteDefinitionSO NoteDefinition => noteDefinition;

    public override string PromptText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(promptOverride))
                return promptOverride.Trim();

            return noteDefinition != null ? noteDefinition.PromptText : base.PromptText;
        }
    }

    public void Configure(PlaygroundNoteDefinitionSO definition, PlaygroundNoteReaderOverlay overlay = null)
    {
        noteDefinition = definition;
        noteReaderOverlay = overlay;
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        return base.CanInteract(interactor)
            && noteDefinition != null
            && noteDefinition.HasValidPages;
    }

    public override void Interact(RoomInteractionController interactor)
    {
        if (!CanInteract(interactor))
            return;

        PlaygroundNoteReaderOverlay overlay = noteReaderOverlay != null
            ? noteReaderOverlay
            : PlaygroundNoteReaderOverlay.GetOrCreate();

        if (overlay == null)
            return;

        overlay.Open(noteDefinition, this, interactor);
        SoundEventRouter.Raise(pickupSoundEventId, transform);
    }
}
