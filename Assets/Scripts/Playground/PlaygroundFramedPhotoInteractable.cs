using UnityEngine;

public sealed class PlaygroundFramedPhotoInteractable : RoomInteractable
{
    [SerializeField] private PlaygroundFramedPhotoDefinitionSO photoDefinition;
    [SerializeField] private PlaygroundFramedPhotoOverlay framedPhotoOverlay;
    [SerializeField] private EvidenceBoardPhotoSurface photoSurface;
    [SerializeField] private Vector2 worldPhotoMaxSize = new Vector2(0.62f, 0.42f);
    [SerializeField] private string promptOverride;
    [SerializeField] private bool applyWorldPhotoOnEnable = true;
    [SerializeField] private bool updateWorldPhotoInEditMode = true;

    public PlaygroundFramedPhotoDefinitionSO PhotoDefinition => photoDefinition;
    public EvidenceBoardPhotoSurface PhotoSurface => photoSurface;

    public override string PromptText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(promptOverride))
                return promptOverride.Trim();

            return photoDefinition != null ? photoDefinition.PromptText : base.PromptText;
        }
    }

    public void Configure(
        PlaygroundFramedPhotoDefinitionSO definition,
        PlaygroundFramedPhotoOverlay overlay = null,
        EvidenceBoardPhotoSurface surface = null)
    {
        photoDefinition = definition;
        framedPhotoOverlay = overlay;

        if (surface != null)
            photoSurface = surface;

        ApplyWorldPhoto();
    }

    public void ApplyWorldPhoto()
    {
        ResolvePhotoSurface();

        if (photoSurface == null)
            return;

        Sprite sprite = photoDefinition != null ? photoDefinition.WorldPhotoSprite : null;
        if (sprite == null)
        {
            photoSurface.Clear();
            return;
        }

        photoSurface.ApplyPhoto(sprite, Positive(worldPhotoMaxSize));
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        return base.CanInteract(interactor)
            && photoDefinition != null
            && photoDefinition.HasValidPhoto;
    }

    public override bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return CanInteract(interactor);
    }

    public override bool ShouldShowPrompt(RoomInteractionController interactor)
    {
        return CanInteract(interactor);
    }

    public override void Interact(RoomInteractionController interactor)
    {
        if (!CanInteract(interactor))
            return;

        PlaygroundFramedPhotoOverlay overlay = framedPhotoOverlay != null
            ? framedPhotoOverlay
            : PlaygroundFramedPhotoOverlay.GetOrCreate();

        if (overlay == null)
            return;

        overlay.Open(photoDefinition, this, interactor);
    }

    private void Awake()
    {
        if (Application.isPlaying && applyWorldPhotoOnEnable)
            ApplyWorldPhoto();
    }

    private void OnEnable()
    {
        if (Application.isPlaying && applyWorldPhotoOnEnable)
            ApplyWorldPhoto();
    }

    private void Reset()
    {
        ResolvePhotoSurface();
    }

    private void OnValidate()
    {
        worldPhotoMaxSize = Positive(worldPhotoMaxSize);

        if (!Application.isPlaying && updateWorldPhotoInEditMode)
            ApplyWorldPhoto();
    }

    private void ResolvePhotoSurface()
    {
        if (photoSurface != null)
            return;

        photoSurface = GetComponentInChildren<EvidenceBoardPhotoSurface>(true);
    }

    private static Vector2 Positive(Vector2 value)
    {
        return new Vector2(Mathf.Max(0.01f, value.x), Mathf.Max(0.01f, value.y));
    }
}
