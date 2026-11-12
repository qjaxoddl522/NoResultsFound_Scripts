using System.Collections.Generic;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
public sealed class PlaygroundNoteReaderOverlay : MonoBehaviour
{
    private static PlaygroundNoteReaderOverlay activeOverlay;

    [Header("References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform pageMountRoot;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text pageText;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button backdropButton;

    [Header("Fallback UI")]
    [SerializeField] private bool buildFallbackUI = true;
    [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
    [SerializeField] private Vector2 fallbackPanelSize = new Vector2(860f, 620f);

    [Header("Page Container Layout")]
    [SerializeField] private bool sizePageMountRootToActivePage = true;
    [SerializeField] private Vector2 pageCenterOffset = Vector2.zero;

    [Header("Sound")]
    [SerializeField] private string pageTurnSoundEventId = "playground_note_page_turn";

    private readonly List<GameObject> activePages = new List<GameObject>();

    private PlaygroundNoteDefinitionSO currentDefinition;
    private int currentPage;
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
    public int CurrentPage => currentPage;
    public PlaygroundNoteDefinitionSO CurrentDefinition => currentDefinition;

    public static PlaygroundNoteReaderOverlay GetOrCreate()
    {
        if (activeOverlay != null)
        {
            activeOverlay.EnsureBuilt();
            return activeOverlay;
        }

        PlaygroundNoteReaderOverlay[] overlays = FindObjectsByType<PlaygroundNoteReaderOverlay>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < overlays.Length; i++)
        {
            PlaygroundNoteReaderOverlay overlay = overlays[i];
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
        PlaygroundNoteDefinitionSO definition,
        Component context = null,
        RoomInteractionController interactor = null)
    {
        if (definition == null || !definition.HasValidPages)
        {
            Debug.LogWarning("Cannot open Playground note because it has no valid page prefabs.", this);
            return;
        }

        if (isOpen)
            Close();

        activeOverlay = this;
        EnsureEventSystem();
        EnsureBuilt();

        currentDefinition = definition;
        currentPage = 0;
        waitingForCloseInputRelease = IsCloseInputPressed();
        isOpen = true;

        gameObject.SetActive(true);
        NormalizeRootRect();
        if (!gameObject.activeInHierarchy)
        {
            Debug.LogError(
                $"Cannot open Playground note '{definition.name}' because the note reader overlay is under an inactive object. Player input was not locked.",
                this);
            Close();
            return;
        }

        SetOverlayVisible(true);

        CreatePages(definition);
        if (activePages.Count == 0)
        {
            Debug.LogWarning($"Cannot open Playground note '{definition.name}' because all page prefab references are empty.", this);
            Close();
            return;
        }

        SuspendRoomInteraction(context, interactor);
        ApplyInputMode();
        RefreshPage();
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
        DestroyActivePages();
        currentDefinition = null;
        currentPage = 0;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        RestoreInputMode();
        RestoreRoomInteraction();
        SetOverlayVisible(false);
        gameObject.SetActive(false);
    }

    public void ShowPreviousPage()
    {
        if (!isOpen || currentPage <= 0)
            return;

        currentPage--;
        SoundEventRouter.Raise(pageTurnSoundEventId, transform);
        RefreshPage();
    }

    public void ShowNextPage()
    {
        if (!isOpen || currentPage >= activePages.Count - 1)
            return;

        currentPage++;
        SoundEventRouter.Raise(pageTurnSoundEventId, transform);
        RefreshPage();
    }

    private static PlaygroundNoteReaderOverlay CreateOverlay()
    {
        EnsureEventSystem();

        GameObject root = new GameObject(
            "PlaygroundNoteReaderOverlay",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(PlaygroundNoteReaderOverlay));

        PlaygroundNoteReaderOverlay overlay = root.GetComponent<PlaygroundNoteReaderOverlay>();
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
        // Scene/prefab editing can accidentally serialize this full-screen UI with
        // a zero scale. Repair it every time before checking the one-time build flag,
        // otherwise the reader opens invisibly while player input is suspended.
        NormalizeRootRect();

        if (built)
            return;

        built = true;

        RectTransform rootRect = transform as RectTransform;

        Canvas canvas = GetComponent<Canvas>();
        canvas.enabled = true;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, 4000);

        GraphicRaycaster raycaster = GetComponent<GraphicRaycaster>();
        raycaster.enabled = true;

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
        RefreshPage();
    }

    private void NormalizeRootRect()
    {
        RectTransform rootRect = transform as RectTransform;
        if (rootRect == null)
            return;

        rootRect.localScale = Vector3.one;
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
    }

    private bool NeedsFallbackUI()
    {
        return pageMountRoot == null
            || pageText == null
            || previousButton == null
            || nextButton == null
            || closeButton == null;
    }

    private void BuildFallbackUI(RectTransform rootRect)
    {
        if (rootRect == null)
            return;

        RectTransform backdropRect = CreateUIObject("Backdrop", rootRect);
        Stretch(backdropRect);
        Image backdropImage = backdropRect.gameObject.AddComponent<Image>();
        backdropImage.color = new Color(0f, 0f, 0f, 0.72f);
        backdropButton = backdropRect.gameObject.AddComponent<Button>();
        backdropButton.targetGraphic = backdropImage;
        backdropButton.transition = Selectable.Transition.None;

        RectTransform panelRect = CreateUIObject("Panel", rootRect);
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = fallbackPanelSize;
        Image panelImage = panelRect.gameObject.AddComponent<Image>();
        panelImage.color = Color.clear;
        panelImage.raycastTarget = false;

        titleText = CreateText("Title", panelRect, string.Empty, 28f, TextAlignmentOptions.MidlineLeft);
        RectTransform titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.offsetMin = new Vector2(36f, -68f);
        titleRect.offsetMax = new Vector2(-86f, -24f);

        closeButton = CreateButton("CloseButton", panelRect, "X", new Vector2(-42f, -44f), new Vector2(42f, 34f));
        RectTransform closeRect = closeButton.GetComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(1f, 1f);
        closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(0.5f, 0.5f);

        pageMountRoot = CreateUIObject("PageMountRoot", panelRect);
        pageMountRoot.anchorMin = new Vector2(0.5f, 0.5f);
        pageMountRoot.anchorMax = new Vector2(0.5f, 0.5f);
        pageMountRoot.pivot = new Vector2(0.5f, 0.5f);
        pageMountRoot.anchoredPosition = pageCenterOffset;
        pageMountRoot.sizeDelta = new Vector2(760f, 500f);

        previousButton = CreateButton("PreviousButton", panelRect, "<", new Vector2(-112f, 42f), new Vector2(56f, 36f));
        nextButton = CreateButton("NextButton", panelRect, ">", new Vector2(112f, 42f), new Vector2(56f, 36f));

        pageText = CreateText("PageText", panelRect, "0/0", 18f, TextAlignmentOptions.Center);
        RectTransform pageTextRect = pageText.rectTransform;
        pageTextRect.anchorMin = new Vector2(0.5f, 0f);
        pageTextRect.anchorMax = new Vector2(0.5f, 0f);
        pageTextRect.pivot = new Vector2(0.5f, 0.5f);
        pageTextRect.anchoredPosition = new Vector2(0f, 42f);
        pageTextRect.sizeDelta = new Vector2(120f, 32f);
    }

    private void WireButtonListeners()
    {
        if (previousButton != null)
        {
            previousButton.onClick.RemoveListener(ShowPreviousPage);
            previousButton.onClick.AddListener(ShowPreviousPage);
        }

        if (nextButton != null)
        {
            nextButton.onClick.RemoveListener(ShowNextPage);
            nextButton.onClick.AddListener(ShowNextPage);
        }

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

    private void CreatePages(PlaygroundNoteDefinitionSO definition)
    {
        DestroyActivePages();

        int pageCount = definition.PageCount;
        for (int i = 0; i < pageCount; i++)
        {
            GameObject pagePrefab = definition.GetPagePrefab(i);
            if (pagePrefab == null || pageMountRoot == null)
                continue;

            GameObject page = Instantiate(pagePrefab, pageMountRoot);
            page.name = $"{pagePrefab.name}_Page";

            if (page.transform is RectTransform pageRect)
            {
                if (sizePageMountRootToActivePage)
                    CenterWithoutResizing(pageRect);
                else
                    Stretch(pageRect);

                pageRect.localScale = Vector3.one;
                pageRect.localRotation = Quaternion.identity;
            }
            else
            {
                page.transform.localPosition = Vector3.zero;
                page.transform.localRotation = Quaternion.identity;
                page.transform.localScale = Vector3.one;
            }

            activePages.Add(page);
        }
    }

    private void DestroyActivePages()
    {
        for (int i = 0; i < activePages.Count; i++)
        {
            GameObject page = activePages[i];
            if (page == null)
                continue;

            page.SetActive(false);

            if (Application.isPlaying)
                Destroy(page);
            else
                DestroyImmediate(page);
        }

        activePages.Clear();
    }

    private void RefreshPage()
    {
        int pageCount = activePages.Count;
        if (pageCount > 0)
            currentPage = Mathf.Clamp(currentPage, 0, pageCount - 1);
        else
            currentPage = 0;

        for (int i = 0; i < activePages.Count; i++)
        {
            if (activePages[i] != null)
                activePages[i].SetActive(i == currentPage);
        }

        if (titleText != null)
            titleText.text = currentDefinition != null ? currentDefinition.DisplayName : string.Empty;

        ApplyPageDrivenLayout();

        if (pageText != null)
            pageText.text = pageCount > 0 ? $"{currentPage + 1}/{pageCount}" : "0/0";

        if (previousButton != null)
            previousButton.interactable = isOpen && currentPage > 0;
        if (nextButton != null)
            nextButton.interactable = isOpen && currentPage < pageCount - 1;
        if (closeButton != null)
            closeButton.interactable = isOpen;
    }

    private void ApplyPageDrivenLayout()
    {
        if (pageMountRoot == null || activePages.Count == 0 || currentPage < 0 || currentPage >= activePages.Count)
            return;

        RectTransform activePageRect = activePages[currentPage] != null
            ? activePages[currentPage].transform as RectTransform
            : null;
        if (activePageRect == null)
            return;

        Vector2 pageSize = GetRectSize(activePageRect);
        if (pageSize.x <= 1f || pageSize.y <= 1f)
            return;

        if (sizePageMountRootToActivePage)
        {
            pageMountRoot.anchorMin = new Vector2(0.5f, 0.5f);
            pageMountRoot.anchorMax = new Vector2(0.5f, 0.5f);
            pageMountRoot.pivot = new Vector2(0.5f, 0.5f);
            pageMountRoot.anchoredPosition = pageCenterOffset;
            pageMountRoot.sizeDelta = pageSize;
            CenterWithoutResizing(activePageRect);
        }

        // Button/title/page-number placement is authored in the overlay prefab.
        // Runtime only adapts the page container to the active page prefab.
    }

    private void HandleKeyboardInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        bool textInputSelected = IsTextInputSelected();

        if (waitingForCloseInputRelease)
        {
            if (!IsCloseInputPressed(keyboard))
                waitingForCloseInputRelease = false;
            return;
        }

        if (WasCloseInputPressed(keyboard))
        {
            GameplayModalEscapeGate.Consume();
            Close();
            return;
        }

        if (textInputSelected)
            return;

        if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
        {
            ShowPreviousPage();
            return;
        }

        if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
            ShowNextPage();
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

    private static bool WasCloseInputPressed(Keyboard keyboard)
    {
        return keyboard.escapeKey.wasPressedThisFrame;
    }

    private static bool IsTextInputSelected()
    {
        GameObject selected = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        return selected != null
            && (selected.GetComponent<TMP_InputField>() != null
                || selected.GetComponent<InputField>() != null);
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
        DestroyActivePages();
        currentDefinition = null;
        currentPage = 0;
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
        buttonRect.anchorMin = new Vector2(0.5f, 0f);
        buttonRect.anchorMax = new Vector2(0.5f, 0f);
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
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void CenterWithoutResizing(RectTransform rect)
    {
        Vector2 size = GetRectSize(rect);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        if (size.x > 1f && size.y > 1f)
            rect.sizeDelta = size;
    }

    private static Vector2 GetRectSize(RectTransform rect)
    {
        if (rect == null)
            return Vector2.zero;

        Vector2 size = rect.rect.size;
        if (size.x > 1f && size.y > 1f)
            return size;

        size = rect.sizeDelta;
        if (size.x > 1f && size.y > 1f)
            return size;

        return new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y));
    }

}
