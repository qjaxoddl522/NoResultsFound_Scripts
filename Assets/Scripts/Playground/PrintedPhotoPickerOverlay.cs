using System.Collections.Generic;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
public sealed class PrintedPhotoPickerOverlay : MonoBehaviour
{
    private const string EmptyText = "\uCD9C\uB825\uB41C \uC0AC\uC9C4\uC774 \uC5C6\uC2B5\uB2C8\uB2E4.";
    private const string AttachLabel = "\uBD99\uC774\uAE30";
    private const string DiscardLabel = "\uBC84\uB9AC\uAE30";
    private const string AttachedLabel = "\uBD99\uC5B4\uC788\uC74C";
    private const string ReplaceLabel = "\uAD50\uCCB4\uD558\uAE30";
    private const string DetachLabel = "\uB5BC\uAE30";

    private static PrintedPhotoPickerOverlay activeOverlay;

    [Header("Carousel Tuning")]
    [SerializeField, Min(0.01f)] private float cardMoveSpeed = 14f;
    [SerializeField] private Vector2 normalCardSize = new Vector2(230f, 300f);
    [SerializeField] private Vector2 sideCardSize = new Vector2(165f, 215f);
    [SerializeField] private Vector2 expandedCardSize = new Vector2(560f, 430f);
    [SerializeField, Min(0f)] private float cardSpacing = 210f;
    [SerializeField, Min(0f)] private float expandedCardSpacing = 260f;
    [SerializeField] private float normalCardYOffset = 32f;
    [SerializeField] private float expandedCardYOffset = 12f;
    [SerializeField, Range(0f, 1f)] private float nonSelectedBaseAlpha = 0.82f;
    [SerializeField, Range(0f, 1f)] private float nonSelectedAlphaStep = 0.22f;
    [SerializeField, Range(0f, 1f)] private float expandedNonSelectedAlpha = 0.14f;
    [SerializeField, Min(0)] private int maxVisibleSideDistance = 4;
    [SerializeField, Min(1f)] private float hoverScale = 1.08f;
    [SerializeField, Min(0.01f)] private float hoverScaleSpeed = 18f;

    [Header("Backdrop")]
    [SerializeField, Range(0f, 1f)] private float backdropAlpha = 0.68f;

    [Header("Typography")]
    [SerializeField] private TMP_FontAsset uiFont;

    [Header("Sound Events")]
    [SerializeField] private string photoUnpinSoundEventId = "evidence_board_photo_unpin";

    [Header("Editable UI")]
    [SerializeField] private PrintedPhotoCardView cardPrefab;
    [SerializeField] private Image backdropImage;
    [SerializeField] private Button backdropButton;
    [SerializeField] private RectTransform carouselRoot;
    [SerializeField] private RectTransform actionRoot;
    [SerializeField] private TMP_Text emptyLabel;
    [SerializeField] private TMP_Text selectedNameLabel;
    [SerializeField] private TMP_Text expandedAttachedLabel;
    [SerializeField] private Button attachButton;
    [SerializeField] private Button discardButton;
    [SerializeField] private Button replaceButton;
    [SerializeField] private Button detachButton;

    private readonly List<PhotoCard> cards = new List<PhotoCard>();
    private readonly List<PrintedPhotoViewData> photos = new List<PrintedPhotoViewData>();

    private RectTransform rootRect;
    private EvidenceBoardPhotoSlot targetSlot;
    private RoomInteractionController suspendedController;
    private bool shouldRestoreInteraction;
    private StarterAssetsInputs[] suspendedInputs;
    private bool[] previousCursorLockedValues;
    private bool[] previousCursorLookValues;
    private bool hasCursorSnapshot;
    private int selectedIndex;
    private bool expanded;
    private bool built;
    private bool isOpen;
    private string selectedSourceId = string.Empty;
    private string preferredSourceId = string.Empty;
    private OverlayMode mode;

    private enum OverlayMode
    {
        StackCarousel,
        SlotCarousel,
        AttachedDetail
    }

    public static void ShowStack(Component context)
    {
        Show(context, null);
    }

    public static void ShowForSlot(Component context, EvidenceBoardPhotoSlot slot)
    {
        Show(context, slot);
    }

    private static void Show(Component context, EvidenceBoardPhotoSlot slot)
    {
        PrintedPhotoPickerOverlay overlay = ResolveOverlay();
        overlay.Open(context, slot);
    }

    private static PrintedPhotoPickerOverlay ResolveOverlay()
    {
        if (activeOverlay != null)
            return activeOverlay;

        PrintedPhotoPickerOverlay[] overlays = FindObjectsByType<PrintedPhotoPickerOverlay>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < overlays.Length; i++)
        {
            PrintedPhotoPickerOverlay overlay = overlays[i];
            if (overlay == null || overlay.transform as RectTransform == null)
                continue;

            activeOverlay = overlay;
            overlay.EnsureBuilt();
            return overlay;
        }

        activeOverlay = CreateOverlay();
        return activeOverlay;
    }

    private static PrintedPhotoPickerOverlay CreateOverlay()
    {
        EnsureEventSystem();

        GameObject root = new GameObject(
            "PrintedPhotoPickerOverlay",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(PrintedPhotoPickerOverlay));

        PrintedPhotoPickerOverlay overlay = root.GetComponent<PrintedPhotoPickerOverlay>();
        overlay.EnsureBuilt();
        root.SetActive(false);
        return overlay;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.sendNavigationEvents = false;
            return;
        }

        GameObject eventSystemObject = new GameObject(
            "EventSystem",
            typeof(EventSystem),
            typeof(InputSystemUIInputModule));
        eventSystemObject.hideFlags = HideFlags.DontSave;
        eventSystemObject.GetComponent<EventSystem>().sendNavigationEvents = false;
    }

    private void Awake()
    {
        if (activeOverlay == null)
            activeOverlay = this;

        EnsureBuilt();
        if (!isOpen)
            gameObject.SetActive(false);
    }

    private void OnValidate()
    {
        cardMoveSpeed = Mathf.Max(0.01f, cardMoveSpeed);
        normalCardSize = Positive(normalCardSize);
        sideCardSize = Positive(sideCardSize);
        expandedCardSize = Positive(expandedCardSize);
        cardSpacing = Mathf.Max(0f, cardSpacing);
        expandedCardSpacing = Mathf.Max(0f, expandedCardSpacing);
        maxVisibleSideDistance = Mathf.Max(0, maxVisibleSideDistance);
        hoverScale = Mathf.Max(1f, hoverScale);
        hoverScaleSpeed = Mathf.Max(0.01f, hoverScaleSpeed);
        ApplyBackdropSettings();
        ApplyFontSettings();
    }

    private void OnDestroy()
    {
        UnsubscribeRuntimeEvents();
        RestoreOverlayCursorState();
        RestoreRoomInteraction();

        if (activeOverlay == this)
            activeOverlay = null;
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            GameplayModalEscapeGate.Consume();

            if (mode != OverlayMode.AttachedDetail && expanded)
                SetExpanded(false);
            else
                Close();
        }

        AnimateCards();
    }

    private void EnsureBuilt()
    {
        if (built)
            return;

        rootRect = transform as RectTransform;
        if (rootRect == null)
        {
            Debug.LogWarning("PrintedPhotoPickerOverlay must be placed on a UI RectTransform. Falling back may be required.");
            return;
        }

        Stretch(rootRect);

        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(canvas);
        if (backdropImage == null)
        {
            GameObject backdrop = CreateUIObject("Backdrop", rootRect);
            Stretch(backdrop.transform as RectTransform);
            backdropImage = backdrop.AddComponent<Image>();
        }

        ApplyBackdropSettings();

        if (backdropButton == null && backdropImage != null)
            backdropButton = backdropImage.GetComponent<Button>();

        if (backdropButton == null && backdropImage != null)
            backdropButton = backdropImage.gameObject.AddComponent<Button>();

        if (backdropButton != null)
        {
            backdropButton.targetGraphic = backdropImage;
            backdropButton.onClick.AddListener(HandleBackdropClicked);
        }

        if (carouselRoot == null)
        {
            carouselRoot = CreateUIObject("Carousel", rootRect).transform as RectTransform;
            Stretch(carouselRoot);
        }

        if (emptyLabel == null)
        {
            emptyLabel = CreateText("EmptyLabel", rootRect, EmptyText, 28f, TextAlignmentOptions.Center);
            Stretch(emptyLabel.rectTransform);
        }

        emptyLabel.gameObject.SetActive(false);

        if (selectedNameLabel == null)
        {
            selectedNameLabel = CreateText("SelectedName", rootRect, string.Empty, 20f, TextAlignmentOptions.Center);
            RectTransform selectedNameRect = selectedNameLabel.rectTransform;
            selectedNameRect.anchorMin = new Vector2(0.5f, 0.5f);
            selectedNameRect.anchorMax = new Vector2(0.5f, 0.5f);
            selectedNameRect.pivot = new Vector2(0.5f, 0.5f);
            selectedNameRect.anchoredPosition = new Vector2(0f, -205f);
            selectedNameRect.sizeDelta = new Vector2(520f, 36f);
        }

        if (actionRoot == null)
        {
            actionRoot = CreateUIObject("Actions", rootRect).transform as RectTransform;
            actionRoot.anchorMin = new Vector2(0.5f, 0.5f);
            actionRoot.anchorMax = new Vector2(0.5f, 0.5f);
            actionRoot.pivot = new Vector2(0.5f, 0.5f);
            actionRoot.anchoredPosition = new Vector2(0f, -285f);
            actionRoot.sizeDelta = new Vector2(460f, 44f);

            HorizontalLayoutGroup actionsLayout = actionRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
            actionsLayout.childAlignment = TextAnchor.MiddleCenter;
            actionsLayout.childControlWidth = false;
            actionsLayout.childControlHeight = false;
            actionsLayout.childForceExpandWidth = false;
            actionsLayout.childForceExpandHeight = false;
            actionsLayout.spacing = 18f;
        }

        if (attachButton == null)
            attachButton = CreateButton("AttachButton", actionRoot, AttachLabel, new Vector2(130f, 42f));
        attachButton.onClick.AddListener(AttachSelectedPhoto);

        if (discardButton == null)
            discardButton = CreateButton("DiscardButton", actionRoot, DiscardLabel, new Vector2(130f, 42f));
        discardButton.onClick.AddListener(DiscardSelectedPhoto);

        if (replaceButton == null)
            replaceButton = CreateButton("ReplaceButton", actionRoot, ReplaceLabel, new Vector2(130f, 42f));
        replaceButton.onClick.AddListener(ReplaceAttachedPhoto);

        if (detachButton == null)
            detachButton = CreateButton("DetachButton", actionRoot, DetachLabel, new Vector2(130f, 42f));
        detachButton.onClick.AddListener(DetachAttachedPhoto);

        if (expandedAttachedLabel == null)
        {
            expandedAttachedLabel = CreateText("ExpandedAttachedLabel", rootRect, AttachedLabel, 22f, TextAlignmentOptions.Center);
            RectTransform attachedRect = expandedAttachedLabel.rectTransform;
            attachedRect.anchorMin = new Vector2(0.5f, 0.5f);
            attachedRect.anchorMax = new Vector2(0.5f, 0.5f);
            attachedRect.pivot = new Vector2(0.5f, 0.5f);
            attachedRect.anchoredPosition = new Vector2(0f, 270f);
            attachedRect.sizeDelta = new Vector2(180f, 38f);
            expandedAttachedLabel.color = new Color(1f, 0.92f, 0.45f, 1f);
        }

        ApplyFontSettings();

        built = true;
    }

    private void Open(Component context, EvidenceBoardPhotoSlot slot)
    {
        EnsureBuilt();
        if (!built)
            return;

        targetSlot = slot;
        selectedIndex = 0;
        selectedSourceId = string.Empty;
        preferredSourceId = string.Empty;
        expanded = false;
        mode = targetSlot == null ? OverlayMode.StackCarousel : OverlayMode.SlotCarousel;

        if (targetSlot != null
            && EvidenceBoardRuntime.TryGetPhoto(targetSlot.SlotId, out string attachedSourceId, out _))
        {
            mode = OverlayMode.AttachedDetail;
            preferredSourceId = attachedSourceId;
        }

        isOpen = true;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        ApplyBackdropSettings();

        SuspendRoomInteraction(context);
        ApplyOverlayCursorState();

        SubscribeRuntimeEvents();
        if (mode == OverlayMode.AttachedDetail)
            RefreshAttachedDetail();
        else
            RefreshList();
    }

    private void SubscribeRuntimeEvents()
    {
        UnsubscribeRuntimeEvents();
        PrintedPhotoRuntime.Changed += RefreshList;
        EvidenceBoardRuntime.Changed += HandleBoardChanged;
        SavedPhotoRuntime.Changed += RefreshList;
        SavedPhotoRuntime.SourcesChanged += RefreshList;
    }

    private void UnsubscribeRuntimeEvents()
    {
        PrintedPhotoRuntime.Changed -= RefreshList;
        EvidenceBoardRuntime.Changed -= HandleBoardChanged;
        SavedPhotoRuntime.Changed -= RefreshList;
        SavedPhotoRuntime.SourcesChanged -= RefreshList;
    }

    private void HandleBoardChanged(string _)
    {
        if (mode == OverlayMode.AttachedDetail)
            RefreshAttachedDetail();
        else
            RefreshBadges();

        RefreshSelectionDetails();
    }

    private void RefreshList()
    {
        if (!isOpen)
            return;

        if (mode == OverlayMode.AttachedDetail)
        {
            RefreshAttachedDetail();
            return;
        }

        string preferredSelection = !string.IsNullOrEmpty(selectedSourceId)
            ? selectedSourceId
            : preferredSourceId;

        ClearCards();
        photos.Clear();
        photos.AddRange(PrintedPhotoRuntime.GetPrintedPhotos());

        bool empty = photos.Count == 0;
        if (emptyLabel != null)
            emptyLabel.gameObject.SetActive(empty);

        if (empty)
        {
            selectedIndex = 0;
            selectedSourceId = string.Empty;
            SetExpanded(false);
            RefreshSelectionDetails();
            return;
        }

        selectedIndex = FindPhotoIndex(preferredSelection);
        if (selectedIndex < 0)
            selectedIndex = Mathf.Clamp(selectedIndex, 0, photos.Count - 1);

        for (int i = 0; i < photos.Count; i++)
            CreatePhotoCard(i, photos[i]);

        SelectIndex(selectedIndex, false);
        SnapCardsToTargets();
    }

    private void RefreshAttachedDetail()
    {
        ClearCards();
        photos.Clear();

        if (targetSlot == null
            || !EvidenceBoardRuntime.TryGetPhoto(targetSlot.SlotId, out string sourceId, out Sprite sprite)
            || sprite == null)
        {
            mode = targetSlot == null ? OverlayMode.StackCarousel : OverlayMode.SlotCarousel;
            RefreshList();
            return;
        }

        string fileName = ResolveDisplayFileName(sourceId);
        photos.Add(new PrintedPhotoViewData(sourceId, fileName, 0, sprite));
        CreatePhotoCard(0, photos[0]);

        selectedIndex = 0;
        selectedSourceId = sourceId;
        preferredSourceId = sourceId;
        expanded = true;

        if (emptyLabel != null)
            emptyLabel.gameObject.SetActive(false);

        RefreshSelectionDetails();
        BringSelectedCardForward();
        SnapCardsToTargets();
    }

    private string ResolveDisplayFileName(string sourceId)
    {
        if (PrintedPhotoRuntime.TryGetPrintedPhoto(sourceId, out PrintedPhotoViewData printed))
            return printed.FileName;

        if (SavedPhotoRuntime.TryGetSavedPhoto(sourceId, out string savedFileName, out _))
            return savedFileName;

        return sourceId ?? string.Empty;
    }

    private int FindPhotoIndex(string sourceId)
    {
        if (string.IsNullOrEmpty(sourceId))
            return -1;

        for (int i = 0; i < photos.Count; i++)
        {
            if (string.Equals(photos[i].SourceId, sourceId, System.StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    private void CreatePhotoCard(int index, PrintedPhotoViewData photo)
    {
        PrintedPhotoCardView cardView = null;
        GameObject cardObject;

        if (cardPrefab != null)
        {
            cardView = Instantiate(cardPrefab, carouselRoot);
            cardView.ResolveMissingReferences();
            cardObject = cardView.gameObject;
        }
        else
        {
            cardObject = CreateFallbackPhotoCard(photo, out cardView);
        }

        RectTransform cardRect = cardObject.transform as RectTransform;
        if (cardRect == null)
            cardRect = cardObject.AddComponent<RectTransform>();

        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = sideCardSize;

        CanvasGroup group = cardView != null ? cardView.CanvasGroup : null;
        if (group == null)
            group = cardObject.GetComponent<CanvasGroup>();
        if (group == null)
            group = cardObject.AddComponent<CanvasGroup>();

        Button button = cardView != null ? cardView.Button : null;
        if (button == null)
            button = cardObject.GetComponent<Button>();
        if (button == null)
            button = EnsureCardButton(cardObject);

        int capturedIndex = index;
        button.onClick.AddListener(() => HandleCardClicked(capturedIndex));

        bool attached = EvidenceBoardRuntime.IsSourceAttached(photo.SourceId);
        if (cardView != null)
            cardView.Configure(photo.Sprite, attached, uiFont);

        PhotoCard card = new PhotoCard
        {
            Root = cardObject,
            Rect = cardRect,
            Group = group,
            Background = cardView != null ? cardView.Background : null,
            Button = button,
            Badge = cardView != null ? cardView.AttachedBadge : null,
            View = cardView,
            UsesFallbackVisuals = cardPrefab == null,
            SourceId = photo.SourceId,
            FileName = photo.FileName
        };

        PhotoCardHoverRelay hoverRelay = cardObject.AddComponent<PhotoCardHoverRelay>();
        hoverRelay.Configure(card);

        cards.Add(card);
        RefreshCardBadge(card);
    }

    private GameObject CreateFallbackPhotoCard(PrintedPhotoViewData photo, out PrintedPhotoCardView cardView)
    {
        GameObject cardObject = CreateUIObject("PrintedPhotoCard", carouselRoot);
        RectTransform cardRect = cardObject.transform as RectTransform;

        CanvasGroup group = cardObject.AddComponent<CanvasGroup>();

        Image background = cardObject.AddComponent<Image>();
        background.color = Color.clear;

        Button button = cardObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;

        Image photoImage = CreateUIObject("Photo", cardRect).AddComponent<Image>();
        photoImage.sprite = photo.Sprite;
        photoImage.preserveAspect = true;
        photoImage.color = Color.white;
        RectTransform photoRect = photoImage.rectTransform;
        Stretch(photoRect);
        photoRect.offsetMin = new Vector2(12f, 12f);
        photoRect.offsetMax = new Vector2(-12f, -12f);

        TMP_Text badge = CreateText("AttachedBadge", cardRect, AttachedLabel, 17f, TextAlignmentOptions.Center);
        badge.color = new Color(1f, 0.92f, 0.45f, 1f);
        RectTransform badgeRect = badge.rectTransform;
        badgeRect.anchorMin = new Vector2(1f, 1f);
        badgeRect.anchorMax = new Vector2(1f, 1f);
        badgeRect.pivot = new Vector2(1f, 1f);
        badgeRect.anchoredPosition = new Vector2(-10f, -10f);
        badgeRect.sizeDelta = new Vector2(96f, 28f);

        cardView = cardObject.AddComponent<PrintedPhotoCardView>();
        cardView.SetReferences(photoImage, badge, button, group, background);
        cardView.Configure(photo.Sprite, false, uiFont);
        return cardObject;
    }

    private static Button EnsureCardButton(GameObject cardObject)
    {
        Image hitArea = cardObject.GetComponent<Image>();
        if (hitArea == null)
        {
            hitArea = cardObject.AddComponent<Image>();
            hitArea.color = Color.clear;
        }

        Button button = cardObject.AddComponent<Button>();
        button.targetGraphic = hitArea;
        button.transition = Selectable.Transition.None;
        return button;
    }

    private void HandleCardClicked(int index)
    {
        if (mode == OverlayMode.AttachedDetail || index < 0 || index >= cards.Count)
            return;

        if (index != selectedIndex)
        {
            SelectIndex(index, false);
            return;
        }

        if (!expanded)
            SetExpanded(true);
    }

    private void SelectIndex(int index, bool keepExpanded)
    {
        selectedIndex = Mathf.Clamp(index, 0, photos.Count - 1);
        selectedSourceId = photos.Count > 0 ? photos[selectedIndex].SourceId : string.Empty;
        preferredSourceId = selectedSourceId;

        if (!keepExpanded)
            expanded = false;

        RefreshSelectionDetails();
        BringSelectedCardForward();
    }

    private void SetExpanded(bool value)
    {
        expanded = value && photos.Count > 0;
        RefreshSelectionDetails();
        BringSelectedCardForward();
    }

    private void RefreshSelectionDetails()
    {
        PrintedPhotoViewData selected = photos.Count > 0
            ? photos[Mathf.Clamp(selectedIndex, 0, photos.Count - 1)]
            : default;
        bool hasSelection = photos.Count > 0 && !string.IsNullOrEmpty(selected.SourceId);
        bool attached = hasSelection && EvidenceBoardRuntime.IsSourceAttached(selected.SourceId);
        bool attachedDetail = mode == OverlayMode.AttachedDetail;
        bool carouselExpanded = mode != OverlayMode.AttachedDetail && expanded;

        if (selectedNameLabel != null)
        {
            selectedNameLabel.text = hasSelection && !carouselExpanded ? selected.FileName : string.Empty;
            selectedNameLabel.gameObject.SetActive(hasSelection && !carouselExpanded);
        }

        // A centered photo is already a complete selection. Keep the actions
        // available without requiring the optional second click that expands
        // the card, so a player can attach it immediately.
        if (actionRoot != null)
            actionRoot.gameObject.SetActive(hasSelection);

        if (attachButton != null)
            attachButton.gameObject.SetActive(mode == OverlayMode.SlotCarousel && hasSelection);

        if (discardButton != null)
            discardButton.gameObject.SetActive(mode != OverlayMode.AttachedDetail && hasSelection);

        if (replaceButton != null)
            replaceButton.gameObject.SetActive(attachedDetail && hasSelection);

        if (detachButton != null)
            detachButton.gameObject.SetActive(attachedDetail && hasSelection);

        if (expandedAttachedLabel != null)
            expandedAttachedLabel.gameObject.SetActive(hasSelection && attached && carouselExpanded);

        RefreshBadges();
    }

    private void RefreshBadges()
    {
        for (int i = 0; i < cards.Count; i++)
            RefreshCardBadge(cards[i]);
    }

    private void RefreshCardBadge(PhotoCard card)
    {
        if (card == null)
            return;

        bool visible =
            mode != OverlayMode.AttachedDetail
            && EvidenceBoardRuntime.IsSourceAttached(card.SourceId);

        if (card.View != null)
            card.View.SetAttachedBadgeVisible(visible);
        else if (card.Badge != null)
            card.Badge.gameObject.SetActive(visible);
    }

    private void AttachSelectedPhoto()
    {
        if (targetSlot == null || string.IsNullOrEmpty(selectedSourceId))
            return;

        if (targetSlot.AttachPrintedPhoto(selectedSourceId))
            Close();
    }

    private void DiscardSelectedPhoto()
    {
        if (string.IsNullOrEmpty(selectedSourceId))
            return;

        string sourceToDiscard = selectedSourceId;
        EvidenceBoardRuntime.ClearPhotoBySource(sourceToDiscard);
        PrintedPhotoRuntime.RemovePrinted(sourceToDiscard);

        selectedSourceId = string.Empty;
        preferredSourceId = string.Empty;
        expanded = false;
        RefreshList();
    }

    private void ReplaceAttachedPhoto()
    {
        if (targetSlot == null)
            return;

        mode = OverlayMode.SlotCarousel;
        preferredSourceId = selectedSourceId;
        expanded = false;
        RefreshList();
    }

    private void DetachAttachedPhoto()
    {
        if (targetSlot == null)
            return;

        if (EvidenceBoardRuntime.ClearPhoto(targetSlot.SlotId))
            SoundEventRouter.Raise(photoUnpinSoundEventId, targetSlot.transform);

        Close();
    }

    private void HandleBackdropClicked()
    {
        if (mode != OverlayMode.AttachedDetail && expanded)
            SetExpanded(false);
        else
            Close();
    }

    private void Close()
    {
        UnsubscribeRuntimeEvents();
        RestoreRoomInteraction();
        isOpen = false;
        RestoreOverlayCursorState();
        gameObject.SetActive(false);
    }

    private void AnimateCards()
    {
        if (cards.Count == 0)
            return;

        float t = 1f - Mathf.Exp(-Time.unscaledDeltaTime * Mathf.Max(0.01f, cardMoveSpeed));
        for (int i = 0; i < cards.Count; i++)
        {
            PhotoCard card = cards[i];
            if (card == null || card.Rect == null)
                continue;

            CalculateCardTargets(i, out Vector2 targetPosition, out Vector2 targetSize, out float targetAlpha, out bool selected, out bool effectiveExpanded);

            card.Rect.anchoredPosition = Vector2.Lerp(card.Rect.anchoredPosition, targetPosition, t);
            card.Rect.sizeDelta = Vector2.Lerp(card.Rect.sizeDelta, targetSize, t);
            float hoverT = 1f - Mathf.Exp(-Time.unscaledDeltaTime * Mathf.Max(0.01f, hoverScaleSpeed));
            float targetScale = ShouldApplyHoverScale(card, selected, effectiveExpanded)
                ? hoverScale
                : 1f;
            card.CurrentScale = Mathf.Lerp(card.CurrentScale <= 0f ? 1f : card.CurrentScale, targetScale, hoverT);
            card.Rect.localScale = Vector3.one * card.CurrentScale;

            if (card.Group != null)
            {
                card.Group.alpha = Mathf.Lerp(card.Group.alpha, targetAlpha, t);
                card.Group.blocksRaycasts = targetAlpha > 0.05f && (mode != OverlayMode.AttachedDetail || selected) && (!effectiveExpanded || selected);
                card.Group.interactable = card.Group.blocksRaycasts;
            }

            if (card.Button != null)
                card.Button.interactable = true;

            if (card.Background != null && card.UsesFallbackVisuals)
                card.Background.color = Color.clear;
        }
    }

    private void BringSelectedCardForward()
    {
        if (selectedIndex >= 0 && selectedIndex < cards.Count && cards[selectedIndex]?.Rect != null)
            cards[selectedIndex].Rect.SetAsLastSibling();

        if (actionRoot != null)
            actionRoot.SetAsLastSibling();
        if (expandedAttachedLabel != null)
            expandedAttachedLabel.rectTransform.SetAsLastSibling();
    }

    private void SnapCardsToTargets()
    {
        for (int i = 0; i < cards.Count; i++)
        {
            PhotoCard card = cards[i];
            if (card == null || card.Rect == null)
                continue;

            CalculateCardTargets(i, out Vector2 targetPosition, out Vector2 targetSize, out float targetAlpha, out bool selected, out bool effectiveExpanded);
            card.Rect.anchoredPosition = targetPosition;
            card.Rect.sizeDelta = targetSize;
            card.CurrentScale = ShouldApplyHoverScale(card, selected, effectiveExpanded) ? hoverScale : 1f;
            card.Rect.localScale = Vector3.one * card.CurrentScale;

            if (card.Group != null)
            {
                card.Group.alpha = targetAlpha;
                card.Group.blocksRaycasts = targetAlpha > 0.05f && (mode != OverlayMode.AttachedDetail || selected) && (!effectiveExpanded || selected);
                card.Group.interactable = card.Group.blocksRaycasts;
            }
        }
    }

    private void CalculateCardTargets(
        int index,
        out Vector2 targetPosition,
        out Vector2 targetSize,
        out float targetAlpha,
        out bool selected,
        out bool effectiveExpanded)
    {
        int distance = mode == OverlayMode.AttachedDetail ? 0 : index - selectedIndex;
        int absDistance = Mathf.Abs(distance);
        selected = mode == OverlayMode.AttachedDetail || index == selectedIndex;
        effectiveExpanded = mode == OverlayMode.AttachedDetail || expanded;

        targetPosition = new Vector2(
            distance * (effectiveExpanded ? expandedCardSpacing : cardSpacing),
            effectiveExpanded ? expandedCardYOffset : normalCardYOffset);
        targetSize = selected
            ? effectiveExpanded ? expandedCardSize : normalCardSize
            : sideCardSize;
        targetAlpha = selected
            ? 1f
            : effectiveExpanded ? expandedNonSelectedAlpha : Mathf.Clamp01(nonSelectedBaseAlpha - absDistance * nonSelectedAlphaStep);

        if (absDistance > maxVisibleSideDistance)
            targetAlpha = 0f;
    }

    private static bool ShouldApplyHoverScale(PhotoCard card, bool selected, bool effectiveExpanded)
    {
        return card != null && card.Hovered && !selected && !effectiveExpanded;
    }

    private void SuspendRoomInteraction(Component context)
    {
        RestoreRoomInteraction();

        suspendedController = context != null
            ? context.GetComponentInParent<RoomInteractionController>()
            : null;

        if (suspendedController == null)
            suspendedController = FindFirstObjectByType<RoomInteractionController>();

        if (suspendedController == null)
            return;

        shouldRestoreInteraction = !suspendedController.IsSuspended;
        if (shouldRestoreInteraction)
            suspendedController.SetSuspended(true);
    }

    private void RestoreRoomInteraction()
    {
        if (suspendedController != null && shouldRestoreInteraction)
            suspendedController.SetSuspended(false);

        suspendedController = null;
        shouldRestoreInteraction = false;
    }

    private void ApplyOverlayCursorState()
    {
        RestoreOverlayCursorState();

        hasCursorSnapshot = true;

        suspendedInputs = FindObjectsByType<StarterAssetsInputs>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        previousCursorLockedValues = new bool[suspendedInputs.Length];
        previousCursorLookValues = new bool[suspendedInputs.Length];

        for (int i = 0; i < suspendedInputs.Length; i++)
        {
            StarterAssetsInputs input = suspendedInputs[i];
            if (input == null)
                continue;

            previousCursorLockedValues[i] = input.cursorLocked;
            previousCursorLookValues[i] = input.cursorInputForLook;
            input.MoveInput(Vector2.zero);
            input.LookInput(Vector2.zero);
            input.JumpInput(false);
            input.SprintInput(false);
            input.CrouchInput(false);
            input.cursorLocked = false;
            input.cursorInputForLook = false;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RestoreOverlayCursorState()
    {
        if (!hasCursorSnapshot)
            return;

        if (suspendedInputs != null)
        {
            for (int i = 0; i < suspendedInputs.Length; i++)
            {
                StarterAssetsInputs input = suspendedInputs[i];
                if (input == null)
                    continue;

                input.cursorLocked = previousCursorLockedValues != null && i < previousCursorLockedValues.Length
                    ? previousCursorLockedValues[i]
                    : input.cursorLocked;
                input.cursorInputForLook = previousCursorLookValues != null && i < previousCursorLookValues.Length
                    ? previousCursorLookValues[i]
                    : input.cursorInputForLook;
                input.MoveInput(Vector2.zero);
                input.LookInput(Vector2.zero);
                input.JumpInput(false);
                input.SprintInput(false);
                input.CrouchInput(false);
            }
        }

        suspendedInputs = null;
        previousCursorLockedValues = null;
        previousCursorLookValues = null;
        hasCursorSnapshot = false;

        if (!isOpen)
        {
            ModalCursorStateResolver.Apply();
            ModalCursorStateResolver.ScheduleRefresh();
        }
    }

    private void ClearCards()
    {
        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i]?.Root != null)
                Destroy(cards[i].Root);
        }

        cards.Clear();
    }

    private void ApplyBackdropSettings()
    {
        if (backdropImage != null)
            backdropImage.color = new Color(0f, 0f, 0f, backdropAlpha);
    }

    private static GameObject CreateUIObject(string objectName, Transform parent)
    {
        GameObject item = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer));
        item.transform.SetParent(parent, false);
        return item;
    }

    private TMP_Text CreateText(string objectName, Transform parent, string text, float fontSize, TextAlignmentOptions alignment)
    {
        GameObject textObject = CreateUIObject(objectName, parent);
        TextMeshProUGUI label = textObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.color = Color.white;
        label.raycastTarget = false;
        ApplyFont(label);
        return label;
    }

    private Button CreateButton(string objectName, Transform parent, string label, Vector2 size)
    {
        GameObject buttonObject = CreateUIObject(objectName, parent);
        RectTransform rect = buttonObject.transform as RectTransform;
        rect.sizeDelta = size;

        Image background = buttonObject.AddComponent<Image>();
        background.color = new Color(0.82f, 0.82f, 0.76f, 1f);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = background;

        TMP_Text text = CreateText("Label", buttonObject.transform, label, 18f, TextAlignmentOptions.Center);
        text.color = Color.black;
        Stretch(text.rectTransform);
        return button;
    }

    private void ApplyFontSettings()
    {
        if (uiFont == null)
            return;

        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
            ApplyFont(labels[i]);
    }

    private void ApplyFont(TMP_Text label)
    {
        if (label != null && uiFont != null)
            label.font = uiFont;
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("CONTEXT/PrintedPhotoPickerOverlay/Create Editable UI Children")]
    private static void ContextCreateEditableUIChildren(UnityEditor.MenuCommand command)
    {
        if (command.context is PrintedPhotoPickerOverlay overlay)
            overlay.EditorCreateEditableUIChildren();
    }

    [UnityEditor.MenuItem("CONTEXT/PrintedPhotoPickerOverlay/Create Default Card Prefab")]
    private static void ContextCreateDefaultCardPrefab(UnityEditor.MenuCommand command)
    {
        if (command.context is PrintedPhotoPickerOverlay overlay)
            overlay.EditorCreateDefaultCardPrefab();
    }

    [ContextMenu("Create Editable UI Children")]
    public void EditorCreateEditableUIChildren()
    {
        rootRect = transform as RectTransform;
        if (rootRect == null)
            return;

        Stretch(rootRect);

        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
        }

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        if (backdropImage == null)
        {
            GameObject backdrop = CreateEditorUIObject("Backdrop", rootRect);
            Stretch(backdrop.transform as RectTransform);
            backdropImage = backdrop.AddComponent<Image>();
            backdropImage.raycastTarget = true;
        }

        if (backdropButton == null && backdropImage != null)
            backdropButton = backdropImage.GetComponent<Button>() ?? backdropImage.gameObject.AddComponent<Button>();

        if (backdropButton != null)
            backdropButton.targetGraphic = backdropImage;

        ApplyBackdropSettings();

        if (carouselRoot == null)
        {
            carouselRoot = CreateEditorUIObject("Carousel", rootRect).transform as RectTransform;
            Stretch(carouselRoot);
        }

        if (emptyLabel == null)
        {
            emptyLabel = CreateText("EmptyLabel", rootRect, EmptyText, 28f, TextAlignmentOptions.Center);
            Stretch(emptyLabel.rectTransform);
            emptyLabel.gameObject.SetActive(false);
        }

        if (selectedNameLabel == null)
        {
            selectedNameLabel = CreateText("SelectedName", rootRect, string.Empty, 20f, TextAlignmentOptions.Center);
            RectTransform selectedNameRect = selectedNameLabel.rectTransform;
            selectedNameRect.anchorMin = new Vector2(0.5f, 0.5f);
            selectedNameRect.anchorMax = new Vector2(0.5f, 0.5f);
            selectedNameRect.pivot = new Vector2(0.5f, 0.5f);
            selectedNameRect.anchoredPosition = new Vector2(0f, -205f);
            selectedNameRect.sizeDelta = new Vector2(520f, 36f);
        }

        if (actionRoot == null)
        {
            actionRoot = CreateEditorUIObject("Actions", rootRect).transform as RectTransform;
            actionRoot.anchorMin = new Vector2(0.5f, 0.5f);
            actionRoot.anchorMax = new Vector2(0.5f, 0.5f);
            actionRoot.pivot = new Vector2(0.5f, 0.5f);
            actionRoot.anchoredPosition = new Vector2(0f, -285f);
            actionRoot.sizeDelta = new Vector2(460f, 44f);

            HorizontalLayoutGroup actionsLayout = actionRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
            actionsLayout.childAlignment = TextAnchor.MiddleCenter;
            actionsLayout.childControlWidth = false;
            actionsLayout.childControlHeight = false;
            actionsLayout.childForceExpandWidth = false;
            actionsLayout.childForceExpandHeight = false;
            actionsLayout.spacing = 18f;
        }

        if (attachButton == null)
            attachButton = CreateButton("AttachButton", actionRoot, AttachLabel, new Vector2(130f, 42f));
        if (discardButton == null)
            discardButton = CreateButton("DiscardButton", actionRoot, DiscardLabel, new Vector2(130f, 42f));
        if (replaceButton == null)
            replaceButton = CreateButton("ReplaceButton", actionRoot, ReplaceLabel, new Vector2(130f, 42f));
        if (detachButton == null)
            detachButton = CreateButton("DetachButton", actionRoot, DetachLabel, new Vector2(130f, 42f));

        if (expandedAttachedLabel == null)
        {
            expandedAttachedLabel = CreateText("ExpandedAttachedLabel", rootRect, AttachedLabel, 22f, TextAlignmentOptions.Center);
            RectTransform attachedRect = expandedAttachedLabel.rectTransform;
            attachedRect.anchorMin = new Vector2(0.5f, 0.5f);
            attachedRect.anchorMax = new Vector2(0.5f, 0.5f);
            attachedRect.pivot = new Vector2(0.5f, 0.5f);
            attachedRect.anchoredPosition = new Vector2(0f, 270f);
            attachedRect.sizeDelta = new Vector2(180f, 38f);
            expandedAttachedLabel.color = new Color(1f, 0.92f, 0.45f, 1f);
        }

        if (cardPrefab == null)
            EditorCreateDefaultCardPrefab();

        ApplyFontSettings();
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }

    [ContextMenu("Create Default Card Prefab")]
    public void EditorCreateDefaultCardPrefab()
    {
        const string folderPath = "Assets/Prefabs/Playground";
        if (!UnityEditor.AssetDatabase.IsValidFolder(folderPath))
            UnityEditor.AssetDatabase.CreateFolder("Assets/Prefabs", "Playground");

        string path = UnityEditor.AssetDatabase.GenerateUniqueAssetPath(folderPath + "/PrintedPhotoCard.prefab");
        GameObject root = new GameObject(
            "PrintedPhotoCard",
            typeof(RectTransform),
            typeof(CanvasGroup),
            typeof(Image),
            typeof(Button),
            typeof(PrintedPhotoCardView));

        RectTransform rect = root.transform as RectTransform;
        rect.sizeDelta = normalCardSize;

        CanvasGroup group = root.GetComponent<CanvasGroup>();
        Image background = root.GetComponent<Image>();
        background.color = Color.clear;
        background.raycastTarget = true;

        Button button = root.GetComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;

        Image photo = CreateUIObject("Photo", root.transform).AddComponent<Image>();
        photo.preserveAspect = true;
        photo.color = Color.white;
        Stretch(photo.rectTransform);

        TMP_Text badge = CreateText("AttachedBadge", root.transform, AttachedLabel, 17f, TextAlignmentOptions.Center);
        badge.color = new Color(1f, 0.92f, 0.45f, 1f);
        RectTransform badgeRect = badge.rectTransform;
        badgeRect.anchorMin = new Vector2(1f, 1f);
        badgeRect.anchorMax = new Vector2(1f, 1f);
        badgeRect.pivot = new Vector2(1f, 1f);
        badgeRect.anchoredPosition = new Vector2(-10f, -10f);
        badgeRect.sizeDelta = new Vector2(96f, 28f);
        badge.gameObject.SetActive(false);

        PrintedPhotoCardView view = root.GetComponent<PrintedPhotoCardView>();
        view.SetReferences(photo, badge, button, group, background);
        view.ApplyFont(uiFont);

        GameObject prefab = UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);

        cardPrefab = prefab != null ? prefab.GetComponent<PrintedPhotoCardView>() : null;
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.AssetDatabase.SaveAssets();
    }

    private static GameObject CreateEditorUIObject(string objectName, Transform parent)
    {
        GameObject item = CreateUIObject(objectName, parent);
        UnityEditor.Undo.RegisterCreatedObjectUndo(item, "Create " + objectName);
        return item;
    }
#endif

    private static void Stretch(RectTransform rect)
    {
        if (rect == null)
            return;

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Vector2 Positive(Vector2 value)
    {
        return new Vector2(Mathf.Max(1f, value.x), Mathf.Max(1f, value.y));
    }

    private sealed class PhotoCard
    {
        public GameObject Root;
        public RectTransform Rect;
        public CanvasGroup Group;
        public Image Background;
        public Button Button;
        public TMP_Text Badge;
        public PrintedPhotoCardView View;
        public bool UsesFallbackVisuals;
        public string SourceId;
        public string FileName;
        public bool Hovered;
        public float CurrentScale = 1f;
    }

    private sealed class PhotoCardHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private PhotoCard card;

        public void Configure(PhotoCard target)
        {
            card = target;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (card != null)
                card.Hovered = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (card != null)
                card.Hovered = false;
        }
    }
}
