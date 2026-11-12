using UnityEngine;
using UnityEngine.UI;

public sealed class EvidenceBoardPhotoSlot : RoomInteractable
{
    private enum PhotoSlotRole
    {
        PlayerAttachable = 0,
        ProvidedPhoto = 1
    }

    private enum PhotoSlotPresentation
    {
        LegacyPlaceholderReplacement,
        PinAnchoredPhoto
    }

    private enum PinnedPhotoRotationMode
    {
        MatchSlotRoot,
        MatchPhotoTopAnchor,
        MatchPhotoRootInitialRotation,
        MatchCustomTransform
    }

    [SerializeField] private string slotId;
    [SerializeField] private PhotoSlotRole photoSlotRole = PhotoSlotRole.PlayerAttachable;
    [SerializeField] private Sprite providedSprite;
    [SerializeField] private string slotPrompt = "\uC0AC\uC9C4 \uBD99\uC774\uAE30";
    [SerializeField] private string attachedPhotoPrompt = "\uC0AC\uC9C4 \uBCF4\uAE30";
    [SerializeField] private PhotoSlotPresentation slotPresentation = PhotoSlotPresentation.LegacyPlaceholderReplacement;
    [SerializeField] private SpriteRenderer targetSpriteRenderer;
    [SerializeField] private Image targetImage;
    [SerializeField] private bool hideTargetWhenEmpty = true;
    [Header("Correct Answer")]
    [SerializeField] private bool enableCorrectAnswerCheck;
    [SerializeField] private string correctSourceId = string.Empty;
    [SerializeField] private bool lockWhenCorrect = true;
    [SerializeField] private EvidenceBoardCorrectMemoryCueSO correctMemoryCue;
    [SerializeField] private StoryMonologuePresenter correctMemoryPresenter;
    [SerializeField, Min(0f)] private float correctMemoryVisibleSeconds = 0f;
    [Header("Pin Anchored Photo")]
    [SerializeField] private Transform pinRoot;
    [SerializeField] private Collider pinCollider;
    [SerializeField] private Transform photoRoot;
    [SerializeField] private Transform photoTopAnchor;
    [SerializeField] private Transform photoAttachRoot;
    [SerializeField] private Transform lineAnchor;
    [SerializeField] private EvidenceBoardPhotoSurface photoSurface;
    [SerializeField] private Vector2 photoMaxSize = new Vector2(1.15f, 1.45f);
    [SerializeField] private Vector3 photoSurfaceOffset = new Vector3(0f, 0f, 0.04f);
    [SerializeField] private float photoTopPadding = 0.03f;
    [SerializeField] private PinnedPhotoRotationMode pinnedPhotoRotationMode = PinnedPhotoRotationMode.MatchSlotRoot;
    [SerializeField] private Transform photoRotationRoot;
    [SerializeField] private Vector3 photoRotationEulerOffset;
    [SerializeField] private bool forcePinColliderEnabled = true;
    [SerializeField] private bool ensurePinOutlineProxy = true;
    [SerializeField] private bool disablePhotoCollidersInPinMode = true;
    [Header("Slot Placeholder")]
    [SerializeField] private bool hidePlaceholderRenderersWhenPhotoAttached = true;
    [SerializeField] private Renderer[] placeholderRenderers;
    [SerializeField] private bool disablePlaceholderCollidersWhenPhotoAttached = true;
    [SerializeField] private Collider[] placeholderColliders;
    [Header("Attached Photo Collider")]
    [SerializeField] private bool usePhotoColliderWhenAttached = true;
    [SerializeField] private BoxCollider photoCollider;
    [SerializeField, Min(0.001f)] private float photoColliderDepth = 0.04f;
    [SerializeField] private Vector2 photoColliderPadding = new Vector2(0.02f, 0.02f);
    [SerializeField] private bool ensurePhotoOutlineProxy = true;
    [Header("Runtime Display Fallback")]
    [SerializeField] private bool createRuntimeSpriteRendererWhenMissing = true;
    [SerializeField] private Vector2 runtimeSpriteRendererSize = new Vector2(1.15f, 1.45f);
    [SerializeField] private Vector3 runtimeSpriteRendererLocalOffset = new Vector3(0f, 0f, 0.04f);
    [Header("Sound Events")]
    [SerializeField] private string photoPinSoundEventId = "evidence_board_photo_pin";

    private Quaternion photoRootInitialRotation;
    private bool hasPhotoRootInitialRotation;

    public string SlotId => Normalize(slotId);
    public string CorrectSourceId => Normalize(correctSourceId);
    public bool HasCorrectAnswer => enableCorrectAnswerCheck && !string.IsNullOrEmpty(CorrectSourceId);
    public bool IsCorrectSolved => IsCorrectPhotoAttached();
    public bool HasAttachedPhoto => TryGetRuntimePhoto(out _);
    public bool HasDisplayPhoto => TryGetDisplayPhoto(out _);
    public bool ShouldPersistPhotoSlot => photoSlotRole == PhotoSlotRole.PlayerAttachable && !string.IsNullOrEmpty(SlotId);
    public Transform LineAnchor => lineAnchor;
    public override string PromptText => HasAttachedPhoto ? attachedPhotoPrompt : slotPrompt;
    private bool UsesPinAnchoredPhoto =>
        slotPresentation == PhotoSlotPresentation.PinAnchoredPhoto
        || pinRoot != null
        || pinCollider != null
        || photoAttachRoot != null
        || photoTopAnchor != null;

    public void ConfigureRuntimeSlot(string nextSlotId)
    {
        slotId = nextSlotId ?? string.Empty;
        ApplyCurrentPhoto();
    }

    private void Awake()
    {
        ResolveTargets();
        CapturePhotoRootInitialRotation();
        ApplyCurrentPhoto();
    }

    private void OnValidate()
    {
        photoMaxSize = Positive(photoMaxSize);
        runtimeSpriteRendererSize = Positive(runtimeSpriteRendererSize);
        photoColliderDepth = Mathf.Max(0.001f, photoColliderDepth);
        correctMemoryVisibleSeconds = Mathf.Max(0f, correctMemoryVisibleSeconds);

        if (!Application.isPlaying)
            ApplyCurrentPhoto();
    }

    private void OnEnable()
    {
        EvidenceBoardRuntime.Changed -= HandleBoardChanged;
        EvidenceBoardRuntime.Changed += HandleBoardChanged;
        PrintedPhotoRuntime.Changed -= HandlePrintedPhotosChanged;
        PrintedPhotoRuntime.Changed += HandlePrintedPhotosChanged;
        SavedPhotoRuntime.Changed -= HandleSavedPhotosChanged;
        SavedPhotoRuntime.Changed += HandleSavedPhotosChanged;
        SavedPhotoRuntime.SourcesChanged -= HandleSavedPhotosChanged;
        SavedPhotoRuntime.SourcesChanged += HandleSavedPhotosChanged;
        ApplyCurrentPhoto();
    }

    private void OnDisable()
    {
        EvidenceBoardRuntime.Changed -= HandleBoardChanged;
        PrintedPhotoRuntime.Changed -= HandlePrintedPhotosChanged;
        SavedPhotoRuntime.Changed -= HandleSavedPhotosChanged;
        SavedPhotoRuntime.SourcesChanged -= HandleSavedPhotosChanged;
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        if (photoSlotRole == PhotoSlotRole.ProvidedPhoto || IsInputLocked())
            return false;

        return base.CanInteract(interactor) && !string.IsNullOrEmpty(SlotId);
    }

    public override bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return photoSlotRole != PhotoSlotRole.ProvidedPhoto
            && !IsInputLocked()
            && base.ShouldShowHoverFeedback(interactor);
    }

    public override bool ShouldShowPrompt(RoomInteractionController interactor)
    {
        return photoSlotRole != PhotoSlotRole.ProvidedPhoto
            && !IsInputLocked()
            && base.ShouldShowPrompt(interactor);
    }

    public override void Interact(RoomInteractionController interactor)
    {
        if (photoSlotRole == PhotoSlotRole.ProvidedPhoto || IsInputLocked())
            return;

        if (string.IsNullOrEmpty(SlotId))
            return;

        PrintedPhotoPickerOverlay.ShowForSlot(this, this);
    }

    public bool AttachPrintedPhoto(string sourceId)
    {
        if (photoSlotRole != PhotoSlotRole.PlayerAttachable || IsInputLocked())
            return false;

        bool wasSolved = IsCorrectSolved;
        if (!EvidenceBoardRuntime.SetPhoto(SlotId, sourceId))
            return false;

        ApplyCurrentPhoto();
        RaiseSoundEvent(photoPinSoundEventId);
        if (!wasSolved && IsCorrectSolved)
            PlayCorrectFeedback();

        return true;
    }

    public void RefreshRuntimeState()
    {
        ApplyCurrentPhoto();
    }

    private void HandleBoardChanged(string changedSlotId)
    {
        if (string.IsNullOrEmpty(changedSlotId)
            || string.Equals(changedSlotId, SlotId, System.StringComparison.OrdinalIgnoreCase))
        {
            ApplyCurrentPhoto();
        }
    }

    private void HandlePrintedPhotosChanged()
    {
        ApplyCurrentPhoto();
    }

    private void HandleSavedPhotosChanged()
    {
        ApplyCurrentPhoto();
    }

    private void ApplyCurrentPhoto()
    {
        ResolveTargets();

        bool hasPhoto = TryGetDisplayPhoto(out Sprite sprite);

        if (UsesPinAnchoredPhoto)
        {
            ApplyPinAnchoredPhoto(hasPhoto, sprite);
            ApplyPinAnchoredState(hasPhoto, sprite);
            return;
        }

        if (targetSpriteRenderer != null)
        {
            targetSpriteRenderer.sprite = hasPhoto ? sprite : null;
            if (hasPhoto)
                targetSpriteRenderer.enabled = true;
            else if (hideTargetWhenEmpty)
                targetSpriteRenderer.enabled = hasPhoto;

            if (hasPhoto)
                FitSpriteRendererToSize(targetSpriteRenderer, sprite, runtimeSpriteRendererSize);
        }

        if (targetImage != null)
        {
            targetImage.sprite = hasPhoto ? sprite : null;
            targetImage.preserveAspect = true;
            if (hasPhoto)
                targetImage.enabled = true;
            else if (hideTargetWhenEmpty)
                targetImage.enabled = hasPhoto;
        }

        ApplyPlaceholderVisibility(!hasPhoto);
        ApplyColliderState(hasPhoto, sprite);
    }

    private void ApplyPinAnchoredPhoto(bool hasPhoto, Sprite sprite)
    {
        ResolvePhotoSurface();

        if (photoSurface != null)
        {
            if (targetSpriteRenderer != null)
            {
                targetSpriteRenderer.sprite = null;
                targetSpriteRenderer.enabled = false;
            }

            if (targetImage != null)
            {
                targetImage.sprite = null;
                targetImage.enabled = false;
            }

            if (hasPhoto)
                FitPhotoSurfaceToPinnedPhoto(photoSurface, sprite);
            else
                photoSurface.Clear();

            return;
        }

        if (targetSpriteRenderer == null)
            return;

        targetSpriteRenderer.sprite = hasPhoto ? sprite : null;
        if (hasPhoto)
        {
            targetSpriteRenderer.enabled = true;
            FitSpriteRendererToPinnedPhoto(targetSpriteRenderer, sprite);
        }
        else if (hideTargetWhenEmpty)
        {
            targetSpriteRenderer.enabled = false;
        }
    }

    private void ResolveTargets()
    {
        ResolvePhotoSurface();

        if (targetSpriteRenderer == null && UsesPinAnchoredPhoto && photoSurface == null)
        {
            Transform searchRoot = photoRoot != null
                ? photoRoot
                : photoAttachRoot != null
                    ? photoAttachRoot
                    : (transform.Find("EvidencePhotoDisplay") ?? transform.Find("PhotoDisplay"));
            if (searchRoot != null)
                targetSpriteRenderer = searchRoot.GetComponentInChildren<SpriteRenderer>(true);
        }

        if (targetSpriteRenderer == null && !UsesPinAnchoredPhoto)
            targetSpriteRenderer = GetComponentInChildren<SpriteRenderer>(true);

        if (targetImage == null)
            targetImage = GetComponentInChildren<Image>(true);

        if (targetSpriteRenderer == null
            && targetImage == null
            && photoSurface == null
            && createRuntimeSpriteRendererWhenMissing
            && Application.isPlaying)
        {
            targetSpriteRenderer = CreateRuntimeSpriteRenderer();
        }

        CapturePhotoRootInitialRotation();
    }

    private void ApplyPinAnchoredState(bool hasPhoto, Sprite sprite)
    {
        ResolvePinCollider();
        DisablePhotoCollidersForPinMode();

        if (pinCollider != null)
        {
            pinCollider.gameObject.layer = gameObject.layer;
            if (forcePinColliderEnabled)
                pinCollider.enabled = true;

            if (ensurePinOutlineProxy
                && photoSlotRole != PhotoSlotRole.ProvidedPhoto
                && pinCollider.GetComponent<InteractionOutlineProxy>() == null)
            {
                pinCollider.gameObject.AddComponent<InteractionOutlineProxy>();
            }
        }

        if (targetSpriteRenderer != null && hideTargetWhenEmpty)
            targetSpriteRenderer.enabled = photoSurface == null && hasPhoto;

        if (targetImage != null && hideTargetWhenEmpty)
            targetImage.enabled = photoSurface == null && hasPhoto;

        ApplyPinAnchoredPhotoColliderState(hasPhoto, sprite);
    }

    private void ResolvePinCollider()
    {
        if (pinCollider != null)
            return;

        if (pinRoot != null)
        {
            Collider[] pinColliders = pinRoot.GetComponentsInChildren<Collider>(true);
            pinCollider = FirstUsablePinCollider(pinColliders);
            if (pinCollider != null)
                return;
        }

        pinCollider = GetComponent<Collider>();
        if (pinCollider != null && pinCollider != photoCollider)
            return;

        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        pinCollider = FirstUsablePinCollider(colliders);
    }

    private Collider FirstUsablePinCollider(Collider[] colliders)
    {
        if (colliders == null)
            return null;

        for (int i = 0; i < colliders.Length; i++)
        {
            Collider candidate = colliders[i];
            if (candidate == null || candidate == photoCollider)
                continue;

            if (targetSpriteRenderer != null && candidate.transform.IsChildOf(targetSpriteRenderer.transform))
                continue;

            if (photoRoot != null && photoRoot != transform && candidate.transform.IsChildOf(photoRoot))
                continue;

            return candidate;
        }

        return null;
    }

    private void DisablePhotoCollidersForPinMode()
    {
        if (!disablePhotoCollidersInPinMode)
            return;

        if (photoCollider != null && photoCollider != pinCollider)
            photoCollider.enabled = false;

        if (targetSpriteRenderer != null)
            DisableCollidersUnder(targetSpriteRenderer.transform);

        if (photoRoot != null && photoRoot != transform)
            DisableCollidersUnder(photoRoot);
    }

    private void DisableCollidersUnder(Transform root)
    {
        if (root == null)
            return;

        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider targetCollider = colliders[i];
            if (targetCollider == null || targetCollider == pinCollider)
                continue;

            targetCollider.enabled = false;
        }
    }

    private void ApplyColliderState(bool hasPhoto, Sprite sprite)
    {
        ResolvePhotoCollider();
        ResolvePlaceholderColliders();

        bool usePhotoCollider = hasPhoto
            && usePhotoColliderWhenAttached
            && targetSpriteRenderer != null
            && photoCollider != null;

        if (photoCollider != null)
        {
            photoCollider.enabled = usePhotoCollider;
            if (usePhotoCollider)
                FitPhotoColliderToSprite(sprite);
        }

        if (!disablePlaceholderCollidersWhenPhotoAttached || placeholderColliders == null)
            return;

        bool placeholderEnabled = !hasPhoto || !usePhotoCollider;
        for (int i = 0; i < placeholderColliders.Length; i++)
        {
            Collider targetCollider = placeholderColliders[i];
            if (targetCollider == null || targetCollider == photoCollider)
                continue;

            targetCollider.enabled = placeholderEnabled;
        }
    }

    private void ApplyPinAnchoredPhotoColliderState(bool hasPhoto, Sprite sprite)
    {
        ResolvePhotoCollider();

        bool usePhotoCollider = photoSlotRole != PhotoSlotRole.ProvidedPhoto
            && hasPhoto
            && sprite != null
            && usePhotoColliderWhenAttached
            && photoCollider != null;

        if (photoCollider == null)
            return;

        photoCollider.enabled = usePhotoCollider;
        if (!usePhotoCollider)
            return;

        if (photoSurface != null && photoCollider.transform == photoSurface.transform)
        {
            FitPhotoColliderToSize(CalculateFittedPhotoSize(sprite, photoMaxSize));
            return;
        }

        FitPhotoColliderToSprite(sprite);
    }

    private void ResolvePhotoCollider()
    {
        if (!usePhotoColliderWhenAttached)
            return;

        Transform colliderRoot = ResolvePhotoColliderRoot();
        if (colliderRoot == null && photoCollider == null)
            return;

        if (photoCollider == null)
            photoCollider = colliderRoot.GetComponent<BoxCollider>();

        if (photoCollider == null && Application.isPlaying && colliderRoot != null)
            photoCollider = colliderRoot.gameObject.AddComponent<BoxCollider>();

        if (photoCollider == null)
            return;

        photoCollider.gameObject.layer = gameObject.layer;
        photoCollider.enabled = false;

        if (ensurePhotoOutlineProxy)
        {
            InteractionOutlineProxy outlineProxy = photoCollider.GetComponent<InteractionOutlineProxy>();
            if (outlineProxy == null)
                outlineProxy = photoCollider.gameObject.AddComponent<InteractionOutlineProxy>();

            outlineProxy.UseAutomaticVisualMeshesOnly();
        }
    }

    private Transform ResolvePhotoColliderRoot()
    {
        if (UsesPinAnchoredPhoto && photoSurface != null)
            return photoSurface.transform;

        if (targetSpriteRenderer != null)
            return targetSpriteRenderer.transform;

        if (photoSurface != null)
            return photoSurface.transform;

        return photoRoot;
    }

    private void ApplyPlaceholderVisibility(bool visible)
    {
        if (!hidePlaceholderRenderersWhenPhotoAttached)
            return;

        ResolvePlaceholderRenderers();
        if (placeholderRenderers == null)
            return;

        for (int i = 0; i < placeholderRenderers.Length; i++)
        {
            Renderer renderer = placeholderRenderers[i];
            if (renderer == null || renderer == targetSpriteRenderer)
                continue;

            renderer.enabled = visible;
        }
    }

    private void ResolvePlaceholderRenderers()
    {
        if (placeholderRenderers != null && placeholderRenderers.Length > 0)
            return;

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
            return;

        var placeholders = new System.Collections.Generic.List<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || renderer == targetSpriteRenderer)
                continue;

            placeholders.Add(renderer);
        }

        placeholderRenderers = placeholders.ToArray();
    }

    private void ResolvePlaceholderColliders()
    {
        if (placeholderColliders != null && placeholderColliders.Length > 0)
            return;

        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        if (colliders == null || colliders.Length == 0)
            return;

        var placeholders = new System.Collections.Generic.List<Collider>();
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider targetCollider = colliders[i];
            if (targetCollider == null || targetCollider == photoCollider)
                continue;

            placeholders.Add(targetCollider);
        }

        placeholderColliders = placeholders.ToArray();
    }

    private SpriteRenderer CreateRuntimeSpriteRenderer()
    {
        GameObject display = new GameObject("EvidencePhotoDisplay");
        display.layer = gameObject.layer;
        display.transform.SetParent(photoRoot != null ? photoRoot : photoAttachRoot != null ? photoAttachRoot : transform, false);
        display.transform.localPosition = UsesPinAnchoredPhoto ? Vector3.zero : runtimeSpriteRendererLocalOffset;
        display.transform.localRotation = Quaternion.identity;
        display.transform.localScale = Vector3.one;

        if (UsesPinAnchoredPhoto && photoRoot == null)
            photoRoot = display.transform;

        SpriteRenderer renderer = display.AddComponent<SpriteRenderer>();
        renderer.enabled = false;
        renderer.sortingOrder = 20;
        return renderer;
    }

    private void ResolvePhotoSurface()
    {
        if (!UsesPinAnchoredPhoto)
            return;

        if (photoSurface == null)
        {
            Transform searchRoot = photoRoot != null
                ? photoRoot
                : photoAttachRoot != null
                    ? photoAttachRoot
                    : (transform.Find("EvidencePhotoDisplay") ?? transform.Find("PhotoDisplay"));

            if (searchRoot != null)
                photoSurface = searchRoot.GetComponentInChildren<EvidenceBoardPhotoSurface>(true);
        }

        if (photoSurface == null && Application.isPlaying)
            photoSurface = CreateRuntimePhotoSurface();
    }

    private EvidenceBoardPhotoSurface CreateRuntimePhotoSurface()
    {
        Transform displayRoot = photoRoot;
        if (displayRoot == null)
        {
            GameObject display = new GameObject("EvidencePhotoDisplay");
            display.layer = gameObject.layer;
            display.transform.SetParent(photoAttachRoot != null ? photoAttachRoot : transform, false);
            display.transform.localPosition = Vector3.zero;
            display.transform.localRotation = Quaternion.identity;
            display.transform.localScale = Vector3.one;
            displayRoot = display.transform;
            photoRoot = displayRoot;
        }

        EvidenceBoardPhotoSurface surface = displayRoot.GetComponent<EvidenceBoardPhotoSurface>();
        if (surface == null)
            surface = displayRoot.gameObject.AddComponent<EvidenceBoardPhotoSurface>();

        return surface;
    }

    private void FitSpriteRendererToPinnedPhoto(SpriteRenderer renderer, Sprite sprite)
    {
        float scale = FitSpriteRendererToSize(renderer, sprite, photoMaxSize);
        if (scale <= 0f)
            return;

        Transform displayRoot = photoRoot != null ? photoRoot : renderer.transform;
        Transform attachRoot = ResolvePhotoAttachRoot();
        Quaternion photoRotation = photoAttachRoot != null
            ? photoAttachRoot.rotation
            : ResolvePinnedPhotoRotation(attachRoot);

        displayRoot.rotation = photoRotation;
        if (displayRoot != renderer.transform)
            renderer.transform.localRotation = Quaternion.identity;

        Vector2 spriteSize = sprite.bounds.size;
        float photoHeight = spriteSize.y * scale;
        Vector3 localOffset = photoSurfaceOffset + new Vector3(0f, -(photoHeight * 0.5f + photoTopPadding), 0f);
        Vector3 worldPosition = attachRoot != null
            ? attachRoot.TransformPoint(localOffset)
            : transform.position + photoRotation * localOffset;

        displayRoot.position = worldPosition;
    }

    private void FitPhotoSurfaceToPinnedPhoto(EvidenceBoardPhotoSurface surface, Sprite sprite)
    {
        if (surface == null || sprite == null)
            return;

        Vector2 fittedSize = surface.ApplyPhoto(sprite, photoMaxSize);
        if (fittedSize.x <= 0f || fittedSize.y <= 0f)
            return;

        Transform displayRoot = photoRoot != null ? photoRoot : surface.transform;
        Transform attachRoot = ResolvePhotoAttachRoot();
        Quaternion photoRotation = photoAttachRoot != null
            ? photoAttachRoot.rotation
            : ResolvePinnedPhotoRotation(attachRoot);

        displayRoot.rotation = photoRotation;
        if (displayRoot != surface.transform)
            surface.transform.localRotation = Quaternion.identity;

        Vector3 localOffset = photoSurfaceOffset + new Vector3(0f, -(fittedSize.y * 0.5f + photoTopPadding), 0f);
        Vector3 worldPosition = attachRoot != null
            ? attachRoot.TransformPoint(localOffset)
            : transform.position + photoRotation * localOffset;

        displayRoot.position = worldPosition;
    }

    private Transform ResolvePhotoAttachRoot()
    {
        if (photoAttachRoot != null)
            return photoAttachRoot;

        if (photoTopAnchor != null)
            return photoTopAnchor;

        if (pinRoot != null)
            return pinRoot;

        return transform;
    }

    private Quaternion ResolvePinnedPhotoRotation(Transform anchor)
    {
        Quaternion baseRotation = pinnedPhotoRotationMode switch
        {
            PinnedPhotoRotationMode.MatchPhotoTopAnchor when anchor != null => anchor.rotation,
            PinnedPhotoRotationMode.MatchPhotoRootInitialRotation when hasPhotoRootInitialRotation => photoRootInitialRotation,
            PinnedPhotoRotationMode.MatchCustomTransform when photoRotationRoot != null => photoRotationRoot.rotation,
            _ => transform.rotation
        };

        return baseRotation * Quaternion.Euler(photoRotationEulerOffset);
    }

    private void CapturePhotoRootInitialRotation()
    {
        if (hasPhotoRootInitialRotation)
            return;

        Transform displayRoot = photoRoot != null
            ? photoRoot
            : photoSurface != null
                ? photoSurface.transform
                : targetSpriteRenderer != null
                    ? targetSpriteRenderer.transform
                : null;

        if (displayRoot == null)
            return;

        photoRootInitialRotation = displayRoot.rotation;
        hasPhotoRootInitialRotation = true;
    }

    private float FitSpriteRendererToSize(SpriteRenderer renderer, Sprite sprite, Vector2 targetSize)
    {
        if (renderer == null || sprite == null)
            return 0f;

        Vector2 spriteSize = sprite.bounds.size;
        if (spriteSize.x <= 0f || spriteSize.y <= 0f)
            return 0f;

        if (targetSize.x <= 0f || targetSize.y <= 0f)
            return 0f;

        float scale = Mathf.Min(targetSize.x / spriteSize.x, targetSize.y / spriteSize.y);
        renderer.transform.localScale = new Vector3(scale, scale, 1f);
        return scale;
    }

    private void FitPhotoColliderToSprite(Sprite sprite)
    {
        if (photoCollider == null || sprite == null)
            return;

        Bounds bounds = sprite.bounds;
        Vector3 size = new Vector3(
            Mathf.Max(0.01f, bounds.size.x + photoColliderPadding.x),
            Mathf.Max(0.01f, bounds.size.y + photoColliderPadding.y),
            Mathf.Max(0.001f, photoColliderDepth));

        photoCollider.center = new Vector3(bounds.center.x, bounds.center.y, 0f);
        photoCollider.size = size;
    }

    private void FitPhotoColliderToSize(Vector2 fittedSize)
    {
        if (photoCollider == null || fittedSize.x <= 0f || fittedSize.y <= 0f)
            return;

        photoCollider.center = Vector3.zero;
        photoCollider.size = new Vector3(
            Mathf.Max(0.01f, fittedSize.x + photoColliderPadding.x),
            Mathf.Max(0.01f, fittedSize.y + photoColliderPadding.y),
            Mathf.Max(0.001f, photoColliderDepth));
    }

    private static Vector2 CalculateFittedPhotoSize(Sprite sprite, Vector2 maxSize)
    {
        if (sprite == null || maxSize.x <= 0f || maxSize.y <= 0f)
            return Vector2.zero;

        Vector2 spriteSize = sprite.bounds.size;
        if (spriteSize.x <= 0f || spriteSize.y <= 0f)
            return Vector2.zero;

        float scale = Mathf.Min(maxSize.x / spriteSize.x, maxSize.y / spriteSize.y);
        return spriteSize * scale;
    }

    private bool TryGetDisplayPhoto(out Sprite sprite)
    {
        if (photoSlotRole == PhotoSlotRole.ProvidedPhoto)
        {
            sprite = providedSprite;
            return sprite != null;
        }

        return TryGetRuntimePhoto(out sprite);
    }

    private bool IsCorrectPhotoAttached()
    {
        if (!HasCorrectAnswer || string.IsNullOrEmpty(SlotId))
            return false;

        if (!EvidenceBoardRuntime.TryGetPhotoSource(SlotId, out string currentSourceId))
            return false;

        return string.Equals(
            Normalize(currentSourceId),
            CorrectSourceId,
            System.StringComparison.OrdinalIgnoreCase);
    }

    private bool IsInputLocked()
    {
        return photoSlotRole == PhotoSlotRole.PlayerAttachable
            && enableCorrectAnswerCheck
            && lockWhenCorrect
            && IsCorrectSolved;
    }

    private void RaiseSoundEvent(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
            return;

        SoundEventRouter.Raise(eventId, transform);
    }

    private void PlayCorrectFeedback()
    {
        TryPlayCorrectMemory();
    }

    private bool TryPlayCorrectMemory()
    {
        if (correctMemoryCue == null)
            return false;

        ResolveCorrectMemoryPresenter();
        if (correctMemoryPresenter == null)
        {
            Debug.LogWarning(
                $"{nameof(EvidenceBoardPhotoSlot)} on {name} has a correct memory cue but no monologue presenter in the scene.",
                this);
            return false;
        }

        string monologue = correctMemoryCue.ResolveMonologueText();
        if (correctMemoryVisibleSeconds > 0f)
            correctMemoryPresenter.Show(monologue, correctMemoryCue.Image, correctMemoryVisibleSeconds);
        else
            correctMemoryPresenter.Show(monologue, correctMemoryCue.Image);

        return true;
    }

    private void ResolveCorrectMemoryPresenter()
    {
        if (correctMemoryPresenter != null)
            return;

        if (StoryMonologuePresenter.Instance != null)
        {
            correctMemoryPresenter = StoryMonologuePresenter.Instance;
            return;
        }

        correctMemoryPresenter = FindFirstObjectByType<StoryMonologuePresenter>(FindObjectsInactive.Include);
    }

    private bool TryGetRuntimePhoto(out Sprite sprite)
    {
        sprite = null;
        return EvidenceBoardRuntime.TryGetPhoto(SlotId, out _, out sprite) && sprite != null;
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static Vector2 Positive(Vector2 value)
    {
        return new Vector2(Mathf.Max(0.001f, value.x), Mathf.Max(0.001f, value.y));
    }
}
