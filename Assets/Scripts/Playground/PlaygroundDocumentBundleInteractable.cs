using UnityEngine;

public sealed class PlaygroundDocumentBundleInteractable : RoomInteractable
{
    [SerializeField] private PlaygroundDocumentBundleDefinitionSO documentBundle;
    [SerializeField] private PlaygroundDocumentBundleOverlay documentBundleOverlay;
    [SerializeField] private string promptOverride;
    [SerializeField] private string openSoundEventId = "playground_document_bundle_open";

    public PlaygroundDocumentBundleDefinitionSO DocumentBundle => documentBundle;

    public override string PromptText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(promptOverride))
                return promptOverride.Trim();

            return documentBundle != null ? documentBundle.PromptText : base.PromptText;
        }
    }

    public void Configure(PlaygroundDocumentBundleDefinitionSO bundle, PlaygroundDocumentBundleOverlay overlay = null)
    {
        documentBundle = bundle;
        documentBundleOverlay = overlay;
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        return base.CanInteract(interactor)
            && documentBundle != null
            && documentBundle.HasValidDocuments;
    }

    public override void Interact(RoomInteractionController interactor)
    {
        if (!CanInteract(interactor))
            return;

        PlaygroundDocumentBundleOverlay overlay = documentBundleOverlay != null
            ? documentBundleOverlay
            : PlaygroundDocumentBundleOverlay.GetOrCreate();

        if (overlay == null)
            return;

        overlay.Open(documentBundle, this, interactor);
        if (overlay.IsOpen && overlay.CurrentDefinition == documentBundle)
            SoundEventRouter.Raise(openSoundEventId, transform);
    }
}
