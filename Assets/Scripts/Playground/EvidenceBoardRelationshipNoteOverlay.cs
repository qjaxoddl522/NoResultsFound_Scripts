using System;
using System.Collections;
using System.Collections.Generic;
using StarterAssets;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
public sealed class EvidenceBoardRelationshipNoteOverlay : MonoBehaviour
{
    private const string TitleText = "\uAD00\uACC4 \uC120\uD0DD";
    private const int SlotsPerPage = 6;

    private static EvidenceBoardRelationshipNoteOverlay activeOverlay;

    [SerializeField, Min(0f)] private float focusEnterDuration = 0.35f;
    [SerializeField, Min(0f)] private float focusExitDuration = 0.25f;
    [SerializeField] private string writeSoundEventId = "evidence_board_note_write";
    [SerializeField] private string paperSoundEventId = "evidence_board_note_paper";

    private readonly List<string> options = new List<string>();
    private readonly List<string> filteredOptions = new List<string>();
    private readonly List<OptionSlot> optionSlots = new List<OptionSlot>(SlotsPerPage);

    private RectTransform rootRect;
    private RectTransform titleRect;
    private RectTransform panelRect;
    private TMP_Text titleText;
    private TMP_Text pageText;
    private TMP_InputField searchField;
    private Button previousButton;
    private Button nextButton;
    private Button closeButton;
    private Image backdropImage;

    private EvidenceBoardNameNoteSlot targetSlot;
    private string emptyOptionText = "\uC120\uD0DD \uC548\uD568";
    private int currentPage;
    private bool built;
    private bool isOpen;
    private bool closing;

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

    private Camera mainCamera;
    private CinemachineBrain cinemachineBrain;
    private bool cameraSnapshotValid;
    private bool savedBrainEnabled;
    private Vector3 savedCameraPosition;
    private Quaternion savedCameraRotation;
    private float savedCameraFieldOfView;
    private Coroutine focusRoutine;
    private bool enforceCameraFrame;
    private Vector3 enforcedCameraPosition;
    private Quaternion enforcedCameraRotation;
    private float enforcedCameraFieldOfView;

    private sealed class OptionSlot
    {
        public GameObject Root;
        public Button Button;
        public TMP_Text Label;
        public GameObject SelectedIndicator;
        public string Value = string.Empty;
    }

    public static void ShowForSlot(Component context, EvidenceBoardNameNoteSlot slot, RoomInteractionController interactor)
    {
        if (slot == null)
            return;

        EvidenceBoardRelationshipNoteOverlay overlay = ResolveOverlay();
        overlay.Open(context, slot, interactor);
    }

    private static EvidenceBoardRelationshipNoteOverlay ResolveOverlay()
    {
        if (activeOverlay != null)
            return activeOverlay;

        EvidenceBoardRelationshipNoteOverlay[] overlays = FindObjectsByType<EvidenceBoardRelationshipNoteOverlay>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < overlays.Length; i++)
        {
            EvidenceBoardRelationshipNoteOverlay overlay = overlays[i];
            if (overlay == null)
                continue;

            activeOverlay = overlay;
            overlay.EnsureBuilt();
            return overlay;
        }

        activeOverlay = CreateOverlay();
        return activeOverlay;
    }

    private static EvidenceBoardRelationshipNoteOverlay CreateOverlay()
    {
        EnsureEventSystem();

        GameObject root = new GameObject(
            "EvidenceBoardRelationshipNoteOverlay",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(EvidenceBoardRelationshipNoteOverlay));

        EvidenceBoardRelationshipNoteOverlay overlay = root.GetComponent<EvidenceBoardRelationshipNoteOverlay>();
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

    private void OnDestroy()
    {
        if (activeOverlay == this)
            activeOverlay = null;

        ForceRestoreImmediate();
    }

    private void Update()
    {
        if (!isOpen)
            return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            GameplayModalEscapeGate.Consume();
            if (!closing)
                BeginClose();
        }
    }

    private void LateUpdate()
    {
        if (!enforceCameraFrame || mainCamera == null)
            return;

        mainCamera.transform.SetPositionAndRotation(enforcedCameraPosition, enforcedCameraRotation);
        mainCamera.fieldOfView = enforcedCameraFieldOfView;
    }

    private void EnsureBuilt()
    {
        if (built)
            return;

        rootRect = transform as RectTransform;
        if (rootRect == null)
            rootRect = gameObject.AddComponent<RectTransform>();

        Stretch(rootRect);

        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5210;

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(canvas);

        CreateBackdrop();
        CreateTitle();
        CreateChoicePanel();
        built = true;
    }

    private void CreateBackdrop()
    {
        GameObject backdrop = CreateUIObject("Backdrop", rootRect);
        Stretch(backdrop.transform as RectTransform);
        backdropImage = backdrop.AddComponent<Image>();
        backdropImage.color = new Color(0f, 0f, 0f, 0.05f);
        backdropImage.raycastTarget = true;

        Button backdropButton = backdrop.AddComponent<Button>();
        backdropButton.targetGraphic = backdropImage;
        backdropButton.transition = Selectable.Transition.None;
        backdropButton.onClick.AddListener(BeginClose);
    }

    private void CreateTitle()
    {
        GameObject titleObject = CreateUIObject("RelationshipTitle", rootRect);
        titleRect = titleObject.transform as RectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -28f);
        titleRect.sizeDelta = new Vector2(190f, 42f);

        Image titleImage = titleObject.AddComponent<Image>();
        titleImage.color = new Color(0.98f, 0.9f, 0.42f, 0.9f);
        titleImage.raycastTarget = false;

        titleText = CreateText("Title", titleRect, TitleText, 22f, TextAlignmentOptions.Center);
        Stretch(titleText.rectTransform);
    }

    private void CreateChoicePanel()
    {
        GameObject panelObject = CreateUIObject("RelationshipChoicePanel", rootRect);
        panelRect = panelObject.transform as RectTransform;
        panelRect.anchorMin = new Vector2(0.5f, 1f);
        panelRect.anchorMax = new Vector2(0.5f, 1f);
        panelRect.pivot = new Vector2(0.5f, 1f);
        panelRect.anchoredPosition = new Vector2(0f, -86f);
        panelRect.sizeDelta = new Vector2(520f, 330f);

        Image panelImage = panelObject.AddComponent<Image>();
        panelImage.color = new Color(0.12f, 0.105f, 0.075f, 0.92f);
        panelImage.raycastTarget = true;

        searchField = CreateSearchField(panelRect);
        previousButton = CreateButton("PreviousButton", panelRect, "<", new Vector2(-178f, -286f), new Vector2(52f, 34f), ShowPreviousPage);
        nextButton = CreateButton("NextButton", panelRect, ">", new Vector2(178f, -286f), new Vector2(52f, 34f), ShowNextPage);
        closeButton = CreateButton("CloseButton", panelRect, "X", new Vector2(236f, -22f), new Vector2(34f, 30f), BeginClose);

        pageText = CreateText("PageText", panelRect, "1/1", 16f, TextAlignmentOptions.Center);
        RectTransform pageRect = pageText.rectTransform;
        pageRect.anchorMin = new Vector2(0.5f, 1f);
        pageRect.anchorMax = new Vector2(0.5f, 1f);
        pageRect.pivot = new Vector2(0.5f, 1f);
        pageRect.anchoredPosition = new Vector2(0f, -288f);
        pageRect.sizeDelta = new Vector2(110f, 28f);
        pageText.color = Color.white;

        for (int i = 0; i < SlotsPerPage; i++)
            optionSlots.Add(CreateOptionSlot(i));
    }

    private TMP_InputField CreateSearchField(RectTransform parent)
    {
        GameObject inputObject = CreateUIObject("SearchField", parent);
        RectTransform inputRect = inputObject.transform as RectTransform;
        inputRect.anchorMin = new Vector2(0.5f, 1f);
        inputRect.anchorMax = new Vector2(0.5f, 1f);
        inputRect.pivot = new Vector2(0.5f, 1f);
        inputRect.anchoredPosition = new Vector2(0f, -54f);
        inputRect.sizeDelta = new Vector2(430f, 38f);

        Image background = inputObject.AddComponent<Image>();
        background.color = new Color(1f, 0.97f, 0.82f, 0.98f);

        TMP_InputField field = inputObject.AddComponent<TMP_InputField>();
        field.textViewport = CreateInputTextViewport(inputRect);
        field.textComponent = CreateInputText(field.textViewport, "Text", string.Empty, false);
        field.placeholder = CreateInputText(field.textViewport, "Placeholder", "\uAC80\uC0C9", true);
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.characterLimit = 0;
        TMPInputFieldImeSupport.Ensure(field);
        field.onValueChanged.AddListener(_ => RefreshFilter());
        return field;
    }

    private RectTransform CreateInputTextViewport(RectTransform parent)
    {
        GameObject viewportObject = new GameObject("TextViewport", typeof(RectTransform), typeof(RectMask2D));
        viewportObject.layer = gameObject.layer;
        viewportObject.transform.SetParent(parent, false);

        RectTransform viewportRect = viewportObject.GetComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = new Vector2(10f, 2f);
        viewportRect.offsetMax = new Vector2(-10f, -2f);
        return viewportRect;
    }

    private TextMeshProUGUI CreateInputText(RectTransform parent, string objectName, string textValue, bool placeholder)
    {
        TextMeshProUGUI text = CreateText(objectName, parent, textValue, 18f, TextAlignmentOptions.MidlineLeft);
        Stretch(text.rectTransform);
        text.color = placeholder ? new Color(0.32f, 0.28f, 0.16f, 0.65f) : new Color(0.08f, 0.07f, 0.045f, 1f);
        return text;
    }

    private OptionSlot CreateOptionSlot(int index)
    {
        int column = index % 2;
        int row = index / 2;
        Vector2 position = new Vector2(column == 0 ? -128f : 128f, -112f - row * 56f);

        GameObject optionObject = CreateUIObject($"Option_{index:00}", panelRect);
        RectTransform optionRect = optionObject.transform as RectTransform;
        optionRect.anchorMin = new Vector2(0.5f, 1f);
        optionRect.anchorMax = new Vector2(0.5f, 1f);
        optionRect.pivot = new Vector2(0.5f, 1f);
        optionRect.anchoredPosition = position;
        optionRect.sizeDelta = new Vector2(230f, 44f);

        Image image = optionObject.AddComponent<Image>();
        image.color = new Color(0.95f, 0.86f, 0.35f, 0.95f);

        Button button = optionObject.AddComponent<Button>();
        button.targetGraphic = image;

        TMP_Text label = CreateText("Label", optionRect, string.Empty, 18f, TextAlignmentOptions.Center);
        Stretch(label.rectTransform);

        GameObject selectedObject = CreateUIObject("Selected", optionRect);
        RectTransform selectedRect = selectedObject.transform as RectTransform;
        selectedRect.anchorMin = Vector2.zero;
        selectedRect.anchorMax = Vector2.one;
        selectedRect.offsetMin = new Vector2(4f, 4f);
        selectedRect.offsetMax = new Vector2(-4f, -4f);
        Image selectedImage = selectedObject.AddComponent<Image>();
        selectedImage.color = new Color(1f, 1f, 1f, 0.2f);
        selectedImage.raycastTarget = false;

        OptionSlot slot = new OptionSlot
        {
            Root = optionObject,
            Button = button,
            Label = label,
            SelectedIndicator = selectedObject
        };
        button.onClick.AddListener(() => SelectOption(slot.Value));
        return slot;
    }

    private Button CreateButton(
        string objectName,
        RectTransform parent,
        string label,
        Vector2 anchoredPosition,
        Vector2 size,
        UnityEngine.Events.UnityAction action)
    {
        GameObject buttonObject = CreateUIObject(objectName, parent);
        RectTransform buttonRect = buttonObject.transform as RectTransform;
        buttonRect.anchorMin = new Vector2(0.5f, 1f);
        buttonRect.anchorMax = new Vector2(0.5f, 1f);
        buttonRect.pivot = new Vector2(0.5f, 1f);
        buttonRect.anchoredPosition = anchoredPosition;
        buttonRect.sizeDelta = size;

        Image image = buttonObject.AddComponent<Image>();
        image.color = new Color(0.78f, 0.68f, 0.24f, 0.95f);

        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);

        TMP_Text text = CreateText("Label", buttonRect, label, 18f, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        return button;
    }

    private void Open(Component context, EvidenceBoardNameNoteSlot slot, RoomInteractionController interactor)
    {
        EnsureBuilt();
        if (!built || slot == null)
            return;

        if (isOpen)
            ForceRestoreImmediate();

        targetSlot = slot;
        closing = false;
        isOpen = true;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();

        BuildOptions(slot);
        ClearSearch();
        RefreshFilter();
        SetControlsInteractable(true);

        SuspendRoomInteraction(context, interactor);
        CaptureCameraMode();
        ApplyInputMode();

        if (targetSlot.TryGetFocusPose(mainCamera, out Vector3 focusPosition, out Quaternion focusRotation, out float focusFieldOfView))
        {
            StartFocusRoutine(BlendCameraTo(
                focusPosition,
                focusRotation,
                focusFieldOfView,
                focusEnterDuration,
                focusSearchWhenDone: true));
        }
        else
        {
            StartCoroutine(FocusSearchNextFrame());
        }
    }

    private void BuildOptions(EvidenceBoardNameNoteSlot slot)
    {
        options.Clear();
        options.Add(string.Empty);
        emptyOptionText = slot != null ? slot.GetRelationshipEmptyOptionText() : "\uC120\uD0DD \uC548\uD568";

        HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<string> sourceOptions = slot != null ? slot.GetRelationshipOptions() : null;
        if (sourceOptions == null)
            return;

        for (int i = 0; i < sourceOptions.Count; i++)
        {
            string option = NormalizeOption(sourceOptions[i]);
            if (!string.IsNullOrEmpty(option) && seen.Add(option))
                options.Add(option);
        }
    }

    private void ClearSearch()
    {
        if (searchField != null)
            searchField.SetTextWithoutNotify(string.Empty);
    }

    private void RefreshFilter()
    {
        filteredOptions.Clear();
        string filter = NormalizeOption(searchField != null ? searchField.text : string.Empty);

        if (string.IsNullOrEmpty(filter))
        {
            filteredOptions.AddRange(options);
        }
        else
        {
            for (int i = 1; i < options.Count; i++)
            {
                if (options[i].IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    filteredOptions.Add(options[i]);
            }
        }

        currentPage = 0;
        RefreshPage();
    }

    private void RefreshPage()
    {
        int totalPages = GetTotalPages();
        currentPage = Mathf.Clamp(currentPage, 0, totalPages - 1);

        if (pageText != null)
            pageText.text = $"{currentPage + 1}/{totalPages}";
        if (previousButton != null)
            previousButton.interactable = currentPage > 0;
        if (nextButton != null)
            nextButton.interactable = currentPage < totalPages - 1;

        string selectedValue = targetSlot != null ? targetSlot.CurrentRelationship : string.Empty;
        int startIndex = currentPage * SlotsPerPage;
        for (int i = 0; i < optionSlots.Count; i++)
        {
            OptionSlot slot = optionSlots[i];
            int optionIndex = startIndex + i;
            bool visible = optionIndex < filteredOptions.Count;
            slot.Root.SetActive(visible);
            if (!visible)
                continue;

            slot.Value = filteredOptions[optionIndex];
            slot.Label.text = string.IsNullOrEmpty(slot.Value) ? emptyOptionText : slot.Value;
            slot.SelectedIndicator.SetActive(IsSameValue(slot.Value, selectedValue));
            slot.Button.interactable = true;
        }
    }

    private void ShowPreviousPage()
    {
        if (currentPage <= 0)
            return;

        currentPage--;
        RefreshPage();
    }

    private void ShowNextPage()
    {
        int totalPages = GetTotalPages();
        if (currentPage >= totalPages - 1)
            return;

        currentPage++;
        RefreshPage();
    }

    private int GetTotalPages()
    {
        return Mathf.Max(1, Mathf.CeilToInt(filteredOptions.Count / (float)SlotsPerPage));
    }

    private void SelectOption(string selectedValue)
    {
        if (!isOpen || closing)
            return;

        RaiseSoundEvent(writeSoundEventId);

        if (targetSlot != null)
            targetSlot.CommitRelationship(selectedValue, playCorrectFeedbackImmediately: false);

        RaiseSoundEvent(paperSoundEventId);
        BeginClose();
    }

    private void BeginClose()
    {
        if (!isOpen || closing)
            return;

        closing = true;
        SetControlsInteractable(false);

        if (focusRoutine != null)
        {
            StopCoroutine(focusRoutine);
            focusRoutine = null;
        }

        StartFocusRoutine(CloseRoutine());
    }

    private IEnumerator CloseRoutine()
    {
        EvidenceBoardNameNoteSlot closedSlot = targetSlot;

        if (cameraSnapshotValid)
        {
            yield return BlendCameraTo(
                savedCameraPosition,
                savedCameraRotation,
                savedCameraFieldOfView,
                focusExitDuration,
                focusSearchWhenDone: false);
        }

        RestoreCameraMode();
        RestoreInputMode();
        RestoreRoomInteraction();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        targetSlot = null;
        isOpen = false;
        closing = false;
        gameObject.SetActive(false);

        if (closedSlot != null)
            closedSlot.PlayPendingCorrectFeedback();
    }

    private void StartFocusRoutine(IEnumerator routine)
    {
        if (focusRoutine != null)
            StopCoroutine(focusRoutine);

        focusRoutine = StartCoroutine(routine);
    }

    private void RaiseSoundEvent(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
            return;

        SoundEventRouter.Raise(eventId, targetSlot != null ? targetSlot.transform : transform);
    }

    private IEnumerator BlendCameraTo(
        Vector3 targetPosition,
        Quaternion targetRotation,
        float targetFieldOfView,
        float duration,
        bool focusSearchWhenDone)
    {
        if (mainCamera == null)
        {
            if (focusSearchWhenDone)
                yield return FocusSearchNextFrame();

            yield break;
        }

        Vector3 startPosition = mainCamera.transform.position;
        Quaternion startRotation = mainCamera.transform.rotation;
        float startFieldOfView = mainCamera.fieldOfView;
        duration = Mathf.Max(0f, duration);

        if (duration <= 0f)
        {
            ApplyCameraFrame(targetPosition, targetRotation, targetFieldOfView);
        }
        else
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = Mathf.SmoothStep(0f, 1f, t);

                ApplyCameraFrame(
                    Vector3.Lerp(startPosition, targetPosition, eased),
                    Quaternion.Slerp(startRotation, targetRotation, eased),
                    Mathf.Lerp(startFieldOfView, targetFieldOfView, eased));
                yield return null;
            }

            ApplyCameraFrame(targetPosition, targetRotation, targetFieldOfView);
        }

        if (focusSearchWhenDone)
            yield return FocusSearchNextFrame();
    }

    private void ApplyCameraFrame(Vector3 position, Quaternion rotation, float fieldOfView)
    {
        if (mainCamera == null)
            return;

        fieldOfView = Mathf.Clamp(fieldOfView, 1f, 179f);
        enforcedCameraPosition = position;
        enforcedCameraRotation = rotation;
        enforcedCameraFieldOfView = fieldOfView;
        enforceCameraFrame = true;

        mainCamera.transform.SetPositionAndRotation(position, rotation);
        mainCamera.fieldOfView = fieldOfView;
    }

    private IEnumerator FocusSearchNextFrame()
    {
        yield return null;

        if (searchField == null)
            yield break;

        searchField.ActivateInputField();
        searchField.Select();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(searchField.gameObject);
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

    private void CaptureCameraMode()
    {
        if (cameraSnapshotValid)
            return;

        mainCamera = Camera.main;
        if (mainCamera == null)
            return;

        savedCameraPosition = mainCamera.transform.position;
        savedCameraRotation = mainCamera.transform.rotation;
        savedCameraFieldOfView = mainCamera.fieldOfView;

        cinemachineBrain = mainCamera.GetComponent<CinemachineBrain>();
        if (cinemachineBrain != null)
        {
            savedBrainEnabled = cinemachineBrain.enabled;
            cinemachineBrain.enabled = false;
        }

        cameraSnapshotValid = true;
    }

    private void RestoreCameraMode()
    {
        if (!cameraSnapshotValid)
            return;

        enforceCameraFrame = false;

        if (mainCamera != null)
        {
            mainCamera.transform.SetPositionAndRotation(savedCameraPosition, savedCameraRotation);
            mainCamera.fieldOfView = savedCameraFieldOfView;
        }

        if (cinemachineBrain != null)
            cinemachineBrain.enabled = savedBrainEnabled;

        cameraSnapshotValid = false;
        cinemachineBrain = null;
        mainCamera = null;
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

        if (cameraSnapshotValid && mainCamera != null)
            mainCamera.fieldOfView = savedCameraFieldOfView;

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
        if (focusRoutine != null)
        {
            StopCoroutine(focusRoutine);
            focusRoutine = null;
        }

        enforceCameraFrame = false;
        RestoreCameraMode();
        RestoreInputMode();
        RestoreRoomInteraction();

        targetSlot = null;
        isOpen = false;
        closing = false;
    }

    private void SetControlsInteractable(bool interactable)
    {
        if (searchField != null)
            searchField.interactable = interactable;
        if (previousButton != null)
            previousButton.interactable = interactable && currentPage > 0;
        if (nextButton != null)
            nextButton.interactable = interactable && currentPage < GetTotalPages() - 1;
        if (closeButton != null)
            closeButton.interactable = interactable;

        for (int i = 0; i < optionSlots.Count; i++)
        {
            if (optionSlots[i].Button != null)
                optionSlots[i].Button.interactable = interactable;
        }
    }

    private static GameObject CreateUIObject(string objectName, Transform parent)
    {
        GameObject uiObject = new GameObject(objectName, typeof(RectTransform));
        uiObject.transform.SetParent(parent, false);
        return uiObject;
    }

    private static TextMeshProUGUI CreateText(
        string objectName,
        RectTransform parent,
        string value,
        float fontSize,
        TextAlignmentOptions alignment)
    {
        GameObject textObject = CreateUIObject(objectName, parent);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.text = value ?? string.Empty;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = new Color(0.08f, 0.07f, 0.045f, 1f);
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private static bool IsSameValue(string left, string right)
    {
        return string.Equals(NormalizeOption(left), NormalizeOption(right), StringComparison.Ordinal);
    }

    private static string NormalizeOption(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
