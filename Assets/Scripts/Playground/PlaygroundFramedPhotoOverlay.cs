using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
public sealed class PlaygroundFramedPhotoOverlay : MonoBehaviour
{
    private static PlaygroundFramedPhotoOverlay activeOverlay;

    [Header("References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image photoImage;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button backdropButton;

    [Header("Fallback UI")]
    [SerializeField] private bool buildFallbackUI = true;
    [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
    [SerializeField] private Vector2 fallbackPhotoAreaSize = new Vector2(1180f, 820f);
    [SerializeField] private Color fallbackBackdropColor = new Color(0f, 0f, 0f, 0.78f);

    private PlaygroundFramedPhotoDefinitionSO currentDefinition;
    private bool isOpen;
    private bool built;
    private bool waitingForCloseInputRelease;

    private RoomInteractionController suspendedController;
    private bool shouldRestoreInteraction;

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
    public PlaygroundFramedPhotoDefinitionSO CurrentDefinition => currentDefinition;

    public static PlaygroundFramedPhotoOverlay GetOrCreate()
    {
        if (activeOverlay != null)
        {
            activeOverlay.EnsureBuilt();
            return activeOverlay;
        }

        PlaygroundFramedPhotoOverlay[] overlays = FindObjectsByType<PlaygroundFramedPhotoOverlay>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < overlays.Length; i++)
        {
            PlaygroundFramedPhotoOverlay overlay = overlays[i];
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
        PlaygroundFramedPhotoDefinitionSO definition,
        Component context = null,
        RoomInteractionController interactor = null)
    {
        if (definition == null || !definition.HasValidPhoto)
        {
            Debug.LogWarning("Cannot open Playground framed photo because it has no valid sprite.", this);
            return;
        }

        if (isOpen)
            Close();

        activeOverlay = this;
        EnsureEventSystem();
        EnsureBuilt();

        currentDefinition = definition;
        waitingForCloseInputRelease = IsCloseInputPressed();
        isOpen = true;

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        SetOverlayVisible(true);
        ApplyPhoto(definition);

        SuspendRoomInteraction(context, interactor);
        ApplyInputMode();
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
        waitingForCloseInputRelease = false;
        currentDefinition = null;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        RestoreInputMode();
        RestoreRoomInteraction();
        SetOverlayVisible(false);
        ClearPhoto();
        gameObject.SetActive(false);
    }

    private static PlaygroundFramedPhotoOverlay CreateOverlay()
    {
        EnsureEventSystem();

        GameObject root = new GameObject(
            "PlaygroundFramedPhotoOverlay",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(PlaygroundFramedPhotoOverlay));

        PlaygroundFramedPhotoOverlay overlay = root.GetComponent<PlaygroundFramedPhotoOverlay>();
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

        built = true;

        RectTransform rootRect = transform as RectTransform;
        if (rootRect != null)
            Stretch(rootRect);

        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, 4600);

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
        ApplyPhoto(currentDefinition);
    }

    private bool NeedsFallbackUI()
    {
        return photoImage == null
            || closeButton == null
            || backdropButton == null;
    }

    private void BuildFallbackUI(RectTransform rootRect)
    {
        if (rootRect == null)
            return;

        RectTransform backdropRect = CreateUIObject("Backdrop", rootRect);
        Stretch(backdropRect);
        Image backdropImage = backdropRect.gameObject.AddComponent<Image>();
        backdropImage.color = fallbackBackdropColor;
        backdropButton = backdropRect.gameObject.AddComponent<Button>();
        backdropButton.targetGraphic = backdropImage;
        backdropButton.transition = Selectable.Transition.None;

        RectTransform photoFrameRect = CreateUIObject("PhotoFrame", rootRect);
        photoFrameRect.anchorMin = new Vector2(0.5f, 0.5f);
        photoFrameRect.anchorMax = new Vector2(0.5f, 0.5f);
        photoFrameRect.pivot = new Vector2(0.5f, 0.5f);
        photoFrameRect.anchoredPosition = Vector2.zero;
        photoFrameRect.sizeDelta = Positive(fallbackPhotoAreaSize);
        Image photoFrameImage = photoFrameRect.gameObject.AddComponent<Image>();
        photoFrameImage.color = new Color(0.04f, 0.04f, 0.04f, 0.92f);
        photoFrameImage.raycastTarget = false;

        photoImage = CreateImage("PhotoImage", photoFrameRect);
        RectTransform photoRect = photoImage.rectTransform;
        Stretch(photoRect);
        photoRect.offsetMin = new Vector2(28f, 28f);
        photoRect.offsetMax = new Vector2(-28f, -28f);
        photoImage.color = Color.white;
        photoImage.preserveAspect = true;
        photoImage.raycastTarget = false;

        titleText = CreateText("TitleText", rootRect, string.Empty, 30f, TextAlignmentOptions.MidlineLeft);
        RectTransform titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.pivot = new Vector2(0f, 1f);
        titleRect.anchoredPosition = new Vector2(-560f, -46f);
        titleRect.sizeDelta = new Vector2(1040f, 48f);

        closeButton = CreateButton("CloseButton", rootRect, "X", new Vector2(575f, -54f), new Vector2(44f, 36f));
        RectTransform closeRect = closeButton.GetComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(0.5f, 1f);
        closeRect.anchorMax = new Vector2(0.5f, 1f);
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
            backdropButton.onClick.RemoveListener(Close);
            backdropButton.onClick.AddListener(Close);
        }
    }

    private void ApplyPhoto(PlaygroundFramedPhotoDefinitionSO definition)
    {
        if (titleText != null)
            titleText.text = definition != null ? definition.DisplayName : string.Empty;

        if (photoImage == null)
            return;

        Sprite sprite = definition != null ? definition.DetailPhotoSprite : null;
        photoImage.sprite = sprite;
        photoImage.enabled = sprite != null;
        photoImage.preserveAspect = true;
    }

    private void ClearPhoto()
    {
        if (photoImage != null)
        {
            photoImage.sprite = null;
            photoImage.enabled = false;
        }

        if (titleText != null)
            titleText.text = string.Empty;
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
            Close();
            return;
        }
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
        waitingForCloseInputRelease = false;
        currentDefinition = null;
        RestoreInputMode();
        RestoreRoomInteraction();
        SetOverlayVisible(false);
        ClearPhoto();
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

    private static Image CreateImage(string objectName, Transform parent)
    {
        RectTransform imageRect = CreateUIObject(objectName, parent);
        return imageRect.gameObject.AddComponent<Image>();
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
        buttonRect.anchorMin = new Vector2(0.5f, 1f);
        buttonRect.anchorMax = new Vector2(0.5f, 1f);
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
}
