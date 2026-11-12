using System.Collections;
using StarterAssets;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
public sealed class EvidenceBoardNameNoteOverlay : MonoBehaviour
{
    private const string TitleText = "\uC774\uB984 \uC785\uB825";
    private const string InfoTitleText = "\uC815\uBCF4";

    private static EvidenceBoardNameNoteOverlay activeOverlay;

    [SerializeField, Min(0f)] private float focusEnterDuration = 0.35f;
    [SerializeField, Min(0f)] private float focusExitDuration = 0.25f;
    [SerializeField] private string writeSoundEventId = "evidence_board_note_write";
    [SerializeField] private string paperSoundEventId = "evidence_board_note_paper";

    private RectTransform rootRect;
    private RectTransform panelRect;
    private TMP_InputField inputField;
    private Image backdropImage;
    private TMP_Text promptTitle;

    private EvidenceBoardNameNoteSlot targetSlot;
    private string editingOriginalName = string.Empty;
    private bool readOnlyMode;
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
    private Keyboard imeKeyboard;
    private string imeCompositionString = string.Empty;
    private string lastPreviewText = string.Empty;
    private int ignoreLegacyCompositionFrame = -1;
    private Camera mainCamera;
    private CinemachineBrain cinemachineBrain;
    private bool cameraSnapshotValid;
    private bool savedBrainEnabled;
    private Vector3 savedCameraPosition;
    private Quaternion savedCameraRotation;
    private float savedCameraFieldOfView;
    private Coroutine focusRoutine;
    private bool built;
    private bool isOpen;
    private bool closing;
    private bool enforceCameraFrame;
    private Vector3 enforcedCameraPosition;
    private Quaternion enforcedCameraRotation;
    private float enforcedCameraFieldOfView;

    public static void ShowForSlot(Component context, EvidenceBoardNameNoteSlot slot, RoomInteractionController interactor)
    {
        if (slot == null)
            return;

        EvidenceBoardNameNoteOverlay overlay = ResolveOverlay();
        overlay.Open(context, slot, interactor, readOnly: false, TitleText);
    }

    public static void ShowReadOnlyForSlot(Component context, EvidenceBoardNameNoteSlot slot, RoomInteractionController interactor)
    {
        if (slot == null)
            return;

        EvidenceBoardNameNoteOverlay overlay = ResolveOverlay();
        overlay.Open(context, slot, interactor, readOnly: true, InfoTitleText);
    }

    private static EvidenceBoardNameNoteOverlay ResolveOverlay()
    {
        if (activeOverlay != null)
            return activeOverlay;

        EvidenceBoardNameNoteOverlay[] overlays = FindObjectsByType<EvidenceBoardNameNoteOverlay>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < overlays.Length; i++)
        {
            EvidenceBoardNameNoteOverlay overlay = overlays[i];
            if (overlay == null)
                continue;

            activeOverlay = overlay;
            overlay.EnsureBuilt();
            return overlay;
        }

        activeOverlay = CreateOverlay();
        return activeOverlay;
    }

    private static EvidenceBoardNameNoteOverlay CreateOverlay()
    {
        EnsureEventSystem();

        GameObject root = new GameObject(
            "EvidenceBoardNameNoteOverlay",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(EvidenceBoardNameNoteOverlay));

        EvidenceBoardNameNoteOverlay overlay = root.GetComponent<EvidenceBoardNameNoteOverlay>();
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
                BeginClose(save: false);
            return;
        }

        if (closing)
            return;

        if (!readOnlyMode)
            RefreshPreviewText();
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
        canvas.sortingOrder = 5200;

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
            backdropImage.color = new Color(0f, 0f, 0f, 0.04f);
            backdropImage.raycastTarget = true;

            Button backdropButton = backdrop.AddComponent<Button>();
            backdropButton.targetGraphic = backdropImage;
            backdropButton.transition = Selectable.Transition.None;
            backdropButton.onClick.AddListener(() => BeginClose(save: false));
        }

        CreatePanel();
        built = true;
    }

    private void CreatePanel()
    {
        GameObject panelObject = CreateUIObject("NameNotePrompt", rootRect);
        panelRect = panelObject.transform as RectTransform;
        panelRect.anchorMin = new Vector2(0.5f, 1f);
        panelRect.anchorMax = new Vector2(0.5f, 1f);
        panelRect.pivot = new Vector2(0.5f, 1f);
        panelRect.anchoredPosition = new Vector2(0f, -28f);
        panelRect.sizeDelta = new Vector2(180f, 42f);

        Image panelImage = panelObject.AddComponent<Image>();
        panelImage.color = new Color(0.98f, 0.9f, 0.42f, 0.9f);
        panelImage.raycastTarget = false;

        promptTitle = CreateText("Title", panelRect, TitleText, 22f, TextAlignmentOptions.Center);
        RectTransform titleRect = promptTitle.rectTransform;
        titleRect.anchorMin = Vector2.zero;
        titleRect.anchorMax = Vector2.one;
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.offsetMin = Vector2.zero;
        titleRect.offsetMax = Vector2.zero;

        CreateInput(rootRect);
    }

    private void CreateInput(RectTransform parent)
    {
        GameObject inputObject = CreateUIObject("HiddenNameInput", parent);
        RectTransform inputRect = inputObject.transform as RectTransform;
        inputRect.anchorMin = new Vector2(0.5f, 0.5f);
        inputRect.anchorMax = new Vector2(0.5f, 0.5f);
        inputRect.pivot = new Vector2(0.5f, 0.5f);
        inputRect.anchoredPosition = new Vector2(-10000f, -10000f);
        inputRect.sizeDelta = new Vector2(240f, 36f);

        Image background = inputObject.AddComponent<Image>();
        background.color = Color.clear;
        background.raycastTarget = false;

        inputField = inputObject.AddComponent<TMP_InputField>();
        inputField.textViewport = CreateInputTextViewport(inputRect);
        inputField.textComponent = CreateInputText(inputField.textViewport, "Text", string.Empty, false);
        inputField.placeholder = CreateInputText(inputField.textViewport, "Placeholder", string.Empty, true);
        inputField.lineType = TMP_InputField.LineType.SingleLine;
        inputField.characterLimit = 0;
        inputField.onSubmit.AddListener(_ => BeginClose(save: true));
        inputField.onValueChanged.AddListener(HandleInputChanged);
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
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        text.color = placeholder ? new Color(0.32f, 0.28f, 0.16f, 0.65f) : new Color(0.08f, 0.07f, 0.045f, 1f);
        return text;
    }

    private void Open(
        Component context,
        EvidenceBoardNameNoteSlot slot,
        RoomInteractionController interactor,
        bool readOnly,
        string title)
    {
        EnsureBuilt();
        if (!built || slot == null)
            return;

        if (isOpen)
            ForceRestoreImmediate();

        targetSlot = slot;
        readOnlyMode = readOnly;
        closing = false;
        isOpen = true;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        SetTitleText(title);

        string initialName = string.Empty;
        if (!readOnlyMode)
        {
            initialName = EvidenceBoardRuntime.TryGetNameNote(slot.NoteId, out string savedName)
                ? savedName ?? string.Empty
                : string.Empty;
        }
        editingOriginalName = initialName;

        if (inputField != null)
        {
            inputField.SetTextWithoutNotify(initialName);
            inputField.interactable = !readOnlyMode;
        }

        if (!readOnlyMode)
            targetSlot.PreviewName(initialName);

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
                focusInputWhenDone: !readOnlyMode));
        }
        else if (!readOnlyMode)
        {
            StartCoroutine(FocusInputNextFrame());
        }
    }

    private void BeginClose(bool save)
    {
        if (!isOpen || closing)
            return;

        closing = true;
        SetControlsInteractable(false);

        if (!readOnlyMode && save && targetSlot != null)
        {
            targetSlot.CommitName(BuildPreviewText(), playCorrectFeedbackImmediately: false);
            RaiseSoundEvent(paperSoundEventId);
        }
        else if (!readOnlyMode && !save && targetSlot != null)
        {
            targetSlot.PreviewName(editingOriginalName);
        }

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
                focusInputWhenDone: false);
        }

        RestoreCameraMode();
        RestoreInputMode();
        RestoreRoomInteraction();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        targetSlot = null;
        editingOriginalName = string.Empty;
        readOnlyMode = false;
        SetTitleText(TitleText);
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

    private IEnumerator BlendCameraTo(
        Vector3 targetPosition,
        Quaternion targetRotation,
        float targetFieldOfView,
        float duration,
        bool focusInputWhenDone)
    {
        if (mainCamera == null)
        {
            if (focusInputWhenDone)
                yield return FocusInputNextFrame();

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

        if (focusInputWhenDone)
            yield return FocusInputNextFrame();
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

    private IEnumerator FocusInputNextFrame()
    {
        yield return null;

        if (readOnlyMode)
            yield break;

        if (inputField == null)
            yield break;

        inputField.caretPosition = inputField.text != null ? inputField.text.Length : 0;
        inputField.selectionAnchorPosition = inputField.caretPosition;
        inputField.selectionFocusPosition = inputField.caretPosition;
        inputField.ActivateInputField();
        inputField.Select();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(inputField.gameObject);

        RefreshPreviewText();
    }

    private void HandleInputChanged(string value)
    {
        if (!isOpen || closing || readOnlyMode || targetSlot == null)
            return;

        if (!string.IsNullOrEmpty(imeCompositionString)
            && !string.IsNullOrEmpty(value)
            && value.EndsWith(imeCompositionString, System.StringComparison.Ordinal))
        {
            imeCompositionString = string.Empty;
            ignoreLegacyCompositionFrame = Time.frameCount;
        }

        if (RefreshPreviewText())
            RaiseSoundEvent(writeSoundEventId);
    }

    private void HandleImeCompositionChanged(IMECompositionString composition)
    {
        if (readOnlyMode)
            return;

        imeCompositionString = composition.ToString();
        if (RefreshPreviewText())
            RaiseSoundEvent(writeSoundEventId);
    }

    private void SubscribeImeComposition()
    {
        UnsubscribeImeComposition();

        imeCompositionString = string.Empty;
        lastPreviewText = string.Empty;
        imeKeyboard = Keyboard.current;
        if (imeKeyboard == null)
            return;

        imeKeyboard.onIMECompositionChange += HandleImeCompositionChanged;
        imeKeyboard.SetIMEEnabled(true);
    }

    private void UnsubscribeImeComposition()
    {
        bool restoreIme = imeKeyboard != null;
        if (imeKeyboard != null)
            imeKeyboard.onIMECompositionChange -= HandleImeCompositionChanged;

        imeKeyboard = null;
        imeCompositionString = string.Empty;
        lastPreviewText = string.Empty;
        ignoreLegacyCompositionFrame = -1;

        if (restoreIme)
            TMPInputFieldImeSupport.RestoreSystemIme();
    }

    private bool RefreshPreviewText()
    {
        if (!isOpen || closing || readOnlyMode || targetSlot == null)
            return false;

        string previewText = BuildPreviewText();
        if (string.Equals(previewText, lastPreviewText, System.StringComparison.Ordinal))
            return false;

        lastPreviewText = previewText;
        targetSlot.PreviewName(previewText);
        return true;
    }

    private void RaiseSoundEvent(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
            return;

        SoundEventRouter.Raise(eventId, targetSlot != null ? targetSlot.transform : transform);
    }

    private string BuildPreviewText()
    {
        string committedText = inputField != null ? inputField.text ?? string.Empty : string.Empty;
        string composition = GetActiveCompositionString();
        if (string.IsNullOrEmpty(composition))
            return committedText;

        int insertionIndex = committedText.Length;
        if (inputField != null)
            insertionIndex = Mathf.Clamp(inputField.stringPosition - composition.Length, 0, committedText.Length);

        return committedText.Insert(insertionIndex, composition);
    }

    private string GetActiveCompositionString()
    {
        if (!string.IsNullOrEmpty(imeCompositionString))
            return imeCompositionString;

        if (ignoreLegacyCompositionFrame == Time.frameCount)
            return string.Empty;

        string legacyComposition = GetLegacyCompositionString();
        if (!string.IsNullOrEmpty(legacyComposition))
        {
            imeCompositionString = legacyComposition;
            return legacyComposition;
        }

        return string.Empty;
    }

    private static string GetLegacyCompositionString()
    {
        try
        {
            return UnityEngine.Input.compositionString;
        }
        catch (System.InvalidOperationException)
        {
            return string.Empty;
        }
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

        if (readOnlyMode)
            UnsubscribeImeComposition();
        else
            SubscribeImeComposition();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RestoreInputMode()
    {
        if (!inputSnapshotValid)
        {
            UnsubscribeImeComposition();
            return;
        }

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
        UnsubscribeImeComposition();
    }

    private void ForceRestoreImmediate()
    {
        if (focusRoutine != null)
        {
            StopCoroutine(focusRoutine);
            focusRoutine = null;
        }

        if (isOpen && !closing && !readOnlyMode && targetSlot != null)
            targetSlot.PreviewName(editingOriginalName);

        enforceCameraFrame = false;
        RestoreCameraMode();
        RestoreInputMode();
        RestoreRoomInteraction();

        targetSlot = null;
        editingOriginalName = string.Empty;
        readOnlyMode = false;
        SetTitleText(TitleText);
        isOpen = false;
        closing = false;
    }

    private void SetControlsInteractable(bool interactable)
    {
        if (inputField != null)
            inputField.interactable = interactable && !readOnlyMode;
    }

    private void SetTitleText(string value)
    {
        if (promptTitle != null)
            promptTitle.text = string.IsNullOrWhiteSpace(value) ? TitleText : value;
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
}
