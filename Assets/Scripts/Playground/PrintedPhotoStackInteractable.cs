using UnityEngine;

public sealed class PrintedPhotoStackInteractable : RoomInteractable
{
    [SerializeField] private string stackPrompt = "\uCD9C\uB825 \uC0AC\uC9C4 \uD655\uC778";

    public override string PromptText => stackPrompt;

    public override void Interact(RoomInteractionController interactor)
    {
        PrintedPhotoPickerOverlay.ShowStack(this);
    }
}
