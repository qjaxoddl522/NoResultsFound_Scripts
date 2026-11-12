using System.Collections.Generic;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
public sealed class PlaygroundDocumentBundleOverlay : MonoBehaviour
{
    private static PlaygroundDocumentBundleOverlay activeOverlay;

    [Header("References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform documentRoot;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text hintText;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button backdropButton;
    [SerializeField] private Image backdropImage;
    [SerializeField] private PlaygroundDocumentCardView cardPrefab;

    [Header("Fallback UI")]
    [SerializeField] private bool buildFallbackUI = true;
    [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);

    [Header("Carousel Tuning")]
    [SerializeField, Min(0.01f)] private float cardMoveSpeed = 14f;
    [SerializeField] private Vector2 normalCardSize = new Vector2(330f, 470f);
    [SerializeField] private Vector2 sideCardSize = new Vector2(215f, 305f);
    [SerializeField] private Vector2 expandedCardSize = new Vector2(720f, 960f);
    [SerializeField, Min(0f)] private float cardSpacing = 405f;
    [SerializeField, Min(0f)] private float expandedCardSpacing = 575f;
    [SerializeField] private float normalCardYOffset = -10f;
    [SerializeField] private float expandedCardYOffset = -10f;
    [SerializeField, Range(0f, 1f)] private float expandedSideAlpha = 0.22f;
    [SerializeField, Min(0)] private int maxVisibleSideDistance = 2;
    [SerializeField, Min(0f)] private float documentContentPadding = 10f;
    [SerializeField, Min(1f)] private float hoverScale = 1.04f;
    [SerializeField, Min(0.01f)] private float hoverScaleSpeed = 18f;

    [Header("Sound")]
    [SerializeField] private string documentClickSoundEventId = "playground_document_click";
    [SerializeField] private string documentTurnSoundEventId = "playground_document_turn";

    private readonly List<DocumentCard> cards = new List<DocumentCard>();

    private PlaygroundDocumentBundleDefinitionSO currentDefinition;
    private RoomInteractionController suspendedController;
    private bool shouldRestoreInteraction;
    private bool isOpen;
    private bool built;
    private bool expanded;
    private bool waitingForCloseInputRelease;
    private int selectedIndex = -1;

    private StarterAssetsInputs[] suspendedInputs;
    private bool[] previousCursorLockedValues;
    private bool[] previousCursorLookValues;
    private FirstPersonController[] suspendedControllers;
    private bool[] previousControllerEnabledValues;
    private PlayerZoomController[] suspendedZoomControllers;
    private bool[] previousZoomControllerEnabledValues;
    private CursorLockMode previousCursorLockState;
    private bool previousCursorVisible;
    private bool inputSnapshotValid;

    public bool IsOpen => isOpen;
    public bool IsExpanded => expanded;
    public int SelectedIndex => selectedIndex;
    public PlaygroundDocumentBundleDefinitionSO CurrentDefinition => currentDefinition;

    public static PlaygroundDocumentBundleOverlay GetOrCreate()
    {
        if (activeOverlay != null)
        {
            activeOverlay.EnsureBuilt();
            return activeOverlay;
        }

        PlaygroundDocumentBundleOverlay[] overlays = FindObjectsByType<PlaygroundDocumentBundleOverlay>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < overlays.Length; i++)
        {
            PlaygroundDocumentBundleOverlay overlay = overlays[i];
            if (overlay == null)
                continue;

            activeOverlay = overlay;
            overlay.EnsureBuilt();
            return overlay;
        }

        activeOverlay = CreateOverlay();
        return activeOverlay;
    }

    public void Open(
        PlaygroundDocumentBundleDefinitionSO definition,
        Component context = null,
        RoomInteractionController interactor = null)
    {
        if (definition == null || !definition.HasValidDocuments)
        {
            Debug.LogWarning("Cannot open Playground document bundle because it has no valid document prefabs.", this);
            return;
        }

        if (isOpen)
            Close();

        activeOverlay = this;
        EnsureEventSystem();
        EnsureBuilt();

        currentDefinition = definition;
        selectedIndex = -1;
        expanded = false;
        waitingForCloseInputRelease = IsCloseInputPressed();
        isOpen = true;

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        SetOverlayVisible(true);

        CreateDocumentCards(definition);
        if (cards.Count == 0)
        {
            Debug.LogWarning($"Cannot open Playground document bundle '{definition.name}' because all document prefab references are empty.", this);
            Close();
            return;
        }

        SuspendRoomInteraction(context, interactor);
        ApplyInputMode();
        RefreshLabels();
        SnapCardsToTargets();
    }

    public void Close()
    {
        if (!isOpen && !inputSnapshotValid && suspendedController == null)
        {
            SetOverlayVisible(false);
            gameObject.SetActive(false);
            return;
        }

        isOpen = false;
        expanded = false;
        waitingForCloseInputRelease = false;
        selectedIndex = -1;
        currentDefinition = null;
        ClearCards();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        RestoreInputMode();
        RestoreRoomInteraction();
        SetOverlayVisible(false);
        gameObject.SetActive(false);
    }

    private static PlaygroundDocumentBundleOverlay CreateOverlay()
    {
        EnsureEventSystem();

        GameObject root = new GameObject(
            "PlaygroundDocumentBundleOverlay",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(PlaygroundDocumentBundleOverlay));

        PlaygroundDocumentBundleOverlay overlay = root.GetComponent<PlaygroundDocumentBundleOverlay>();
        overlay.EnsureBuilt();
        root.SetActive(false);
        return overlay;
    }

    private static void EnsureEventSystem()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            GameObject eventSystemObject = new GameObject(
                "EventSystem",
                typeof(EventSystem),
                typeof(InputSystemUIInputModule));
            eventSystemObject.hideFlags = HideFlags.DontSave;
            eventSystemObject.GetComponent<EventSystem>().sendNavigationEvents = false;
            return;
        }

        eventSystem.sendNavigationEvents = false;

        if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
    }

    private void Awake()
    {
        if (activeOverlay == null)
            activeOverlay = this;

        EnsureBuilt();
        if (!isOpen)
        {
            SetOverlayVisible(false);
            gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (!isOpen)
            return;

        HandleKeyboardInput();
        AnimateCards();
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
        documentContentPadding = Mathf.Max(0f, documentContentPadding);
        hoverScale = Mathf.Max(1f, hoverScale);
        hoverScaleSpeed = Mathf.Max(0.01f, hoverScaleSpeed);
    }

    private void OnDisable()
    {
        if (isOpen || inputSnapshotValid || suspendedController != null)
            ForceRestoreImmediate();
    }

    private void OnDestroy()
    {
        if (activeOverlay == this)
            activeOverlay = null;

        ForceRestoreImmediate();
    }

    private void EnsureBuilt()
    {
        if (built)
            return;

        RectTransform rootRect = transform as RectTransform;
        if (rootRect != null)
            Stretch(rootRect);

        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, 4500);

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.matchWidthOrHeight = 0.5f;
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(canvas);

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (buildFallbackUI && NeedsFallbackUI())
            BuildFallbackUI(rootRect);

        WireButtonListeners();
        built = true;
    }

    private bool NeedsFallbackUI()
    {
        return documentRoot == null
            || closeButton == null
            || backdropButton == null;
    }

    private void BuildFallbackUI(RectTransform rootRect)
    {
        if (rootRect == null)
            return;

        RectTransform backdropRect = CreateUIObject("Backdrop", rootRect);
        Stretch(backdropRect);
        backdropImage = backdropRect.gameObject.AddComponent<Image>();
        backdropImage.color = new Color(0f, 0f, 0f, 0.72f);
        backdropButton = backdropRect.gameObject.AddComponent<Button>();
        backdropButton.targetGraphic = backdropImage;
        backdropButton.transition = Selectable.Transition.None;

        documentRoot = CreateUIObject("DocumentRoot", rootRect);
        Stretch(documentRoot);

        titleText = CreateText("TitleText", rootRect, string.Empty, 30f, TextAlignmentOptions.MidlineLeft);
        RectTransform titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.pivot = new Vector2(0f, 1f);
        titleRect.anchoredPosition = new Vector2(-720f, -48f);
        titleRect.sizeDelta = new Vector2(900f, 46f);

        hintText = CreateText("HintText", rootRect, "Click a document to inspect.", 18f, TextAlignmentOptions.Center);
        RectTransform hintRect = hintText.rectTransform;
        hintRect.anchorMin = new Vector2(0.5f, 0f);
        hintRect.anchorMax = new Vector2(0.5f, 0f);
        hintRect.pivot = new Vector2(0.5f, 0f);
        hintRect.anchoredPosition = new Vector2(0f, 40f);
        hintRect.sizeDelta = new Vector2(760f, 32f);

        closeButton = CreateButton("CloseButton", rootRect, "X", new Vector2(-58f, -48f), new Vector2(52f, 40f));
        RectTransform closeRect = closeButton.GetComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(1f, 1f);
        closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(0.5f, 0.5f);
    }

    private void WireButtonListeners()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
            closeButton.onClick.AddListener(Close);
        }

        if (backdropButton != null)
        {
            backdropButton.onClick.RemoveListener(HandleBackdropClicked);
            backdropButton.onClick.AddListener(HandleBackdropClicked);
        }
    }

    private void CreateDocumentCards(PlaygroundDocumentBundleDefinitionSO definition)
    {
        ClearCards();

        int documentCount = definition.DocumentCount;
        for (int i = 0; i < documentCount; i++)
        {
            GameObject documentPrefab = definition.GetDocumentPrefab(i);
            if (documentPrefab == null || documentRoot == null)
                continue;

            CreateDocumentCard(i, documentPrefab);
        }
    }

    private void CreateDocumentCard(int index, GameObject documentPrefab)
    {
        PlaygroundDocumentCardView cardView = null;
        GameObject cardObject;

        if (cardPrefab != null)
        {
            cardView = Instantiate(cardPrefab, documentRoot);
            cardView.EnsureRuntimeReferences();
            cardObject = cardView.gameObject;
        }
        else
        {
            cardObject = CreateFallbackCard(out cardView);
        }

        cardObject.name = $"DocumentCard_{index + 1:00}";

        RectTransform cardRect = cardObject.transform as RectTransform;
        if (cardRect == null)
            cardRect = cardObject.AddComponent<RectTransform>();

        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = normalCardSize;

        CanvasGroup group = cardView != null ? cardView.CanvasGroup : null;
        if (group == null)
            group = cardObject.GetComponent<CanvasGroup>();
        if (group == null)
            group = cardObject.AddComponent<CanvasGroup>();

        Button button = cardView != null ? cardView.Button : null;
        if (button == null)
            button = EnsureCardButton(cardObject);

        button.onClick.RemoveAllListeners();
        int capturedIndex = cards.Count;
        button.onClick.AddListener(() => HandleCardClicked(capturedIndex));

        if (cardView != null)
            cardView.Configure(documentPrefab);

        DocumentCard card = new DocumentCard
        {
            Root = cardObject,
            Rect = cardRect,
            Group = group,
            Button = button,
            View = cardView,
            Index = capturedIndex,
            CurrentScale = 1f
        };

        DocumentCardHoverRelay hoverRelay = cardObject.AddComponent<DocumentCardHoverRelay>();
        hoverRelay.Configure(card);

        cards.Add(card);
    }

    private GameObject CreateFallbackCard(out PlaygroundDocumentCardView cardView)
    {
        RectTransform cardRect = CreateUIObject("DocumentCard", documentRoot);
        Image background = cardRect.gameObject.AddComponent<Image>();
        background.color = Color.clear;
        background.raycastTarget = true;

        Button button = cardRect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;

        CanvasGroup group = cardRect.gameObject.AddComponent<CanvasGroup>();

        RectTransform contentRoot = CreateUIObject("ContentRoot", cardRect);
        Stretch(contentRoot);

        cardView = cardRect.gameObject.AddComponent<PlaygroundDocumentCardView>();
        cardView.SetReferences(contentRoot, button, group, background);
        return cardRect.gameObject;
    }

    private static Button EnsureCardButton(GameObject cardObject)
    {
        Image hitArea = cardObject.GetComponent<Image>();
        if (hitArea == null)
        {
            hitArea = cardObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            hitArea.raycastTarget = true;
        }

        Button button = cardObject.GetComponent<Button>();
        if (button == null)
            button = cardObject.AddComponent<Button>();

        button.targetGraphic = hitArea;
        button.transition = Selectable.Transition.None;
        return button;
    }

    private void HandleCardClicked(int index)
    {
        if (!isOpen || index < 0 || index >= cards.Count)
            return;

        int previousIndex = selectedIndex;
        selectedIndex = index;
        expanded = true;
        SoundEventRouter.Raise(documentClickSoundEventId, transform);
        if (previousIndex >= 0 && previousIndex != selectedIndex)
            SoundEventRouter.Raise(documentTurnSoundEventId, transform);
        RefreshLabels();
        BringSelectedCardForward();
    }

    private void ShowPreviousDocument()
    {
        if (!isOpen || !expanded || selectedIndex <= 0)
            return;

        selectedIndex--;
        SoundEventRouter.Raise(documentTurnSoundEventId, transform);
        RefreshLabels();
        BringSelectedCardForward();
    }

    private void ShowNextDocument()
    {
        if (!isOpen || !expanded || selectedIndex >= cards.Count - 1)
            return;

        selectedIndex++;
        SoundEventRouter.Raise(documentTurnSoundEventId, transform);
        RefreshLabels();
        BringSelectedCardForward();
    }

    private void SetExpanded(bool value)
    {
        expanded = value && cards.Count > 0;
        if (!expanded)
            selectedIndex = -1;
        else if (selectedIndex < 0)
            selectedIndex = Mathf.Clamp(0, 0, cards.Count - 1);

        RefreshLabels();
        BringSelectedCardForward();
    }

    private void HandleBackdropClicked()
    {
        if (expanded)
            SetExpanded(false);
        else
            Close();
    }

    private void RefreshLabels()
    {
        if (titleText != null)
            titleText.text = currentDefinition != null ? currentDefinition.DisplayName : string.Empty;

        if (hintText != null)
            hintText.text = expanded
                ? "Click another document, or press Esc to return."
                : "Click a document to inspect.";
    }

    private void AnimateCards()
    {
        if (cards.Count == 0)
            return;

        float t = 1f - Mathf.Exp(-Time.unscaledDeltaTime * Mathf.Max(0.01f, cardMoveSpeed));
        float hoverT = 1f - Mathf.Exp(-Time.unscaledDeltaTime * Mathf.Max(0.01f, hoverScaleSpeed));

        for (int i = 0; i < cards.Count; i++)
        {
            DocumentCard card = cards[i];
            if (card == null || card.Rect == null)
                continue;

            CalculateCardTargets(i, out Vector2 targetPosition, out Vector2 targetSize, out float targetAlpha, out bool selected);

            card.Rect.anchoredPosition = Vector2.Lerp(card.Rect.anchoredPosition, targetPosition, t);
            card.Rect.sizeDelta = Vector2.Lerp(card.Rect.sizeDelta, targetSize, t);

            float targetScale = ShouldApplyHoverScale(card, selected) ? hoverScale : 1f;
            card.CurrentScale = Mathf.Lerp(card.CurrentScale <= 0f ? 1f : card.CurrentScale, targetScale, hoverT);
            card.Rect.localScale = Vector3.one * card.CurrentScale;

            if (card.Group != null)
            {
                card.Group.alpha = Mathf.Lerp(card.Group.alpha, targetAlpha, t);
                card.Group.blocksRaycasts = targetAlpha > 0.05f;
                card.Group.interactable = card.Group.blocksRaycasts;
            }

            if (card.Button != null)
                card.Button.interactable = targetAlpha > 0.05f;

            if (card.View != null)
                card.View.ApplyContentFit(documentContentPadding);
        }
    }

    private void BringSelectedCardForward()
    {
        if (expanded && selectedIndex >= 0 && selectedIndex < cards.Count && cards[selectedIndex]?.Rect != null)
            cards[selectedIndex].Rect.SetAsLastSibling();

        if (hintText != null)
            hintText.rectTransform.SetAsLastSibling();
        if (titleText != null)
            titleText.rectTransform.SetAsLastSibling();
        if (closeButton != null)
            closeButton.transform.SetAsLastSibling();
    }

    private void SnapCardsToTargets()
    {
        for (int i = 0; i < cards.Count; i++)
        {
            DocumentCard card = cards[i];
            if (card == null || card.Rect == null)
                continue;

            CalculateCardTargets(i, out Vector2 targetPosition, out Vector2 targetSize, out float targetAlpha, out bool selected);
            card.Rect.anchoredPosition = targetPosition;
            card.Rect.sizeDelta = targetSize;
            card.CurrentScale = ShouldApplyHoverScale(card, selected) ? hoverScale : 1f;
            card.Rect.localScale = Vector3.one * card.CurrentScale;

            if (card.Group != null)
            {
                card.Group.alpha = targetAlpha;
                card.Group.blocksRaycasts = targetAlpha > 0.05f;
                card.Group.interactable = card.Group.blocksRaycasts;
            }

            if (card.Button != null)
                card.Button.interactable = targetAlpha > 0.05f;

            if (card.View != null)
                card.View.ApplyContentFit(documentContentPadding);
        }
    }

    private void CalculateCardTargets(
        int index,
        out Vector2 targetPosition,
        out Vector2 targetSize,
        out float targetAlpha,
        out bool selected)
    {
        selected = expanded && index == selectedIndex;

        if (!expanded)
        {
            float centerOffset = (cards.Count - 1) * 0.5f;
            float distanceFromCenter = index - centerOffset;
            targetPosition = new Vector2(distanceFromCenter * cardSpacing, normalCardYOffset);
            targetSize = normalCardSize;
            targetAlpha = 1f;
            return;
        }

        int safeSelectedIndex = Mathf.Clamp(selectedIndex, 0, Mathf.Max(0, cards.Count - 1));
        int distance = index - safeSelectedIndex;
        int absDistance = Mathf.Abs(distance);

        targetPosition = new Vector2(distance * expandedCardSpacing, expandedCardYOffset);
        targetSize = selected ? expandedCardSize : sideCardSize;
        targetAlpha = selected ? 1f : expandedSideAlpha;

        if (absDistance > maxVisibleSideDistance)
            targetAlpha = 0f;
    }

    private bool ShouldApplyHoverScale(DocumentCard card, bool selected)
    {
        return card != null && card.Hovered && !expanded && !selected;
    }

    private void ClearCards()
    {
        for (int i = 0; i < cards.Count; i++)
        {
            GameObject card = cards[i]?.Root;
            if (card == null)
                continue;

            if (Application.isPlaying)
                Destroy(card);
            else
                DestroyImmediate(card);
        }

        cards.Clear();
    }

    private void HandleKeyboardInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (waitingForCloseInputRelease)
        {
            if (!IsCloseInputPressed(keyboard))
                waitingForCloseInputRelease = false;
            return;
        }

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            GameplayModalEscapeGate.Consume();

            if (expanded)
                SetExpanded(false);
            else
                Close();
            return;
        }

        if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
        {
            ShowPreviousDocument();
            return;
        }

        if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
            ShowNextDocument();
    }

    private static bool IsCloseInputPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && IsCloseInputPressed(keyboard);
    }

    private static bool IsCloseInputPressed(Keyboard keyboard)
    {
        return keyboard.escapeKey.isPressed;
    }

    private void SuspendRoomInteraction(Component context, RoomInteractionController interactor)
    {
        RestoreRoomInteraction();

        suspendedController = interactor;
        if (suspendedController == null && context != null)
            suspendedController = context.GetComponentInParent<RoomInteractionController>();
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

    private void ApplyInputMode()
    {
        RestoreInputMode();

        previousCursorLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        inputSnapshotValid = true;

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

        suspendedControllers = FindObjectsByType<FirstPersonController>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        previousControllerEnabledValues = new bool[suspendedControllers.Length];
        for (int i = 0; i < suspendedControllers.Length; i++)
        {
            FirstPersonController controller = suspendedControllers[i];
            if (controller == null)
                continue;

            previousControllerEnabledValues[i] = controller.enabled;
            controller.enabled = false;
        }

        suspendedZoomControllers = FindObjectsByType<PlayerZoomController>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        previousZoomControllerEnabledValues = new bool[suspendedZoomControllers.Length];
        for (int i = 0; i < suspendedZoomControllers.Length; i++)
        {
            PlayerZoomController zoomController = suspendedZoomControllers[i];
            if (zoomController == null)
                continue;

            previousZoomControllerEnabledValues[i] = zoomController.enabled;
            zoomController.enabled = false;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RestoreInputMode()
    {
        if (!inputSnapshotValid)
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

        if (suspendedControllers != null)
        {
            for (int i = 0; i < suspendedControllers.Length; i++)
            {
                FirstPersonController controller = suspendedControllers[i];
                if (controller == null)
                    continue;

                controller.enabled = previousControllerEnabledValues != null && i < previousControllerEnabledValues.Length
                    ? previousControllerEnabledValues[i]
                    : controller.enabled;
            }
        }

        if (suspendedZoomControllers != null)
        {
            for (int i = 0; i < suspendedZoomControllers.Length; i++)
            {
                PlayerZoomController zoomController = suspendedZoomControllers[i];
                if (zoomController == null)
                    continue;

                zoomController.enabled = previousZoomControllerEnabledValues != null && i < previousZoomControllerEnabledValues.Length
                    ? previousZoomControllerEnabledValues[i]
                    : zoomController.enabled;
            }
        }

        Cursor.lockState = previousCursorLockState;
        Cursor.visible = previousCursorVisible;
        inputSnapshotValid = false;
        suspendedInputs = null;
        previousCursorLockedValues = null;
        previousCursorLookValues = null;
        suspendedControllers = null;
        previousControllerEnabledValues = null;
        suspendedZoomControllers = null;
        previousZoomControllerEnabledValues = null;
    }

    private void ForceRestoreImmediate()
    {
        isOpen = false;
        expanded = false;
        waitingForCloseInputRelease = false;
        selectedIndex = -1;
        currentDefinition = null;
        ClearCards();
        RestoreInputMode();
        RestoreRoomInteraction();
        SetOverlayVisible(false);
    }

    private void SetOverlayVisible(bool visible)
    {
        if (canvasGroup == null)
            return;

        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;
    }

    private static RectTransform CreateUIObject(string objectName, Transform parent)
    {
        GameObject uiObject = new GameObject(objectName, typeof(RectTransform));
        uiObject.transform.SetParent(parent, false);
        return uiObject.GetComponent<RectTransform>();
    }

    private static TMP_Text CreateText(
        string objectName,
        Transform parent,
        string textValue,
        float fontSize,
        TextAlignmentOptions alignment)
    {
        RectTransform textRect = CreateUIObject(objectName, parent);
        TextMeshProUGUI text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = textValue;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    private static Button CreateButton(
        string objectName,
        Transform parent,
        string label,
        Vector2 anchoredPosition,
        Vector2 size)
    {
        RectTransform buttonRect = CreateUIObject(objectName, parent);
        buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = anchoredPosition;
        buttonRect.sizeDelta = size;

        Image buttonImage = buttonRect.gameObject.AddComponent<Image>();
        buttonImage.color = new Color(0.16f, 0.16f, 0.16f, 1f);

        Button button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;

        TMP_Text text = CreateText("Label", buttonRect, label, 18f, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        return button;
    }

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

    private sealed class DocumentCard
    {
        public GameObject Root;
        public RectTransform Rect;
        public CanvasGroup Group;
        public Button Button;
        public PlaygroundDocumentCardView View;
        public int Index;
        public bool Hovered;
        public float CurrentScale = 1f;
    }

    private sealed class DocumentCardHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private DocumentCard card;

        public void Configure(DocumentCard target)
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
