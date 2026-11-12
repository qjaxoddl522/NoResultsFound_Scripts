using System;
using System.Collections;
using StarterAssets;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class MonitorOSInteractionController : MonoBehaviour
{
    private enum InteractionState
    {
        Free,
        Entering,
        InOS,
        Exiting
    }

    private enum PopupFocusCameraMode
    {
        PanAndFieldOfView,
        RotateAndFieldOfView,
        FieldOfViewOnly,
        MoveAndFieldOfView
    }

    [Header("References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Transform screenAnchor;
    [SerializeField] private Transform focusAnchor;
    [SerializeField] private Collider screenHitbox;
    [SerializeField] private Canvas osCanvas;
    [SerializeField] private GraphicRaycaster osRaycaster;
    [SerializeField] private CanvasGroup osCanvasGroup;
    [SerializeField] private OSCursorController osCursorController;
    [SerializeField] private OSPowerController osPowerController;
    [SerializeField] private CanvasGroup promptCanvasGroup;
    [SerializeField] private TextMeshProUGUI promptLabel;
    [SerializeField] private FirstPersonController firstPersonController;
    [SerializeField] private StarterAssetsInputs starterInputs;
    [SerializeField] private CinemachineCamera focusCamera;
    [SerializeField] private CinemachineBrain cinemachineBrain;

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 2.5f;
    [SerializeField] private float zoomDuration = 0.8f;
    [SerializeField] private int focusPriority = 100;
    [SerializeField] private int idleFocusPriority = -10;
    [SerializeField] private float screenWidthMeters = 1.6f;
    [SerializeField] private float screenHeightMeters = 0.9f;
    [SerializeField] private float focusFitPadding = 1.02f;

    [Header("Popup Focus")]
    [SerializeField, Min(0f)] private float popupFocusEnterDuration = 0.45f;
    [SerializeField, Min(0f)] private float popupFocusExitDuration = 0.45f;
    [SerializeField] private PopupFocusCameraMode popupFocusCameraMode = PopupFocusCameraMode.PanAndFieldOfView;
    [SerializeField, Min(0.01f)] private float popupFocusFitPadding = 1.15f;
    [SerializeField, Range(0.25f, 1.5f)] private float popupFocusDistanceScale = 0.72f;
    [SerializeField, Range(0f, 90f)] private float popupFocusFieldOfView = 0f;
    [SerializeField, Min(0f)] private float popupFocusReadyTimeout = 1.25f;
    [SerializeField] private AnimationCurve popupFocusEnterCurve = CreateDefaultPopupFocusCurve();
    [SerializeField] private AnimationCurve popupFocusExitCurve = CreateDefaultPopupFocusCurve();

    [Header("Visual Transition")]
    [SerializeField] private MonitorVisualTransitionController visualTransitionController;

    [Header("Sound Events")]
    [SerializeField] private string exitSoundEventId = "computer_exit";

    private InteractionState state = InteractionState.Free;
    private Coroutine transitionRoutine;
    private bool inputSnapshotValid;
    private bool savedControllerEnabled;
    private bool savedCursorInputForLook;
    private bool savedCursorLocked;
    private CursorLockMode savedCursorLockState;
    private bool savedCursorVisible;
    private CinemachineBlendDefinition savedDefaultBlend;
    private bool savedBlendValid;
    private bool cameraSnapshotValid;
    private bool savedBrainEnabled;
    private Vector3 savedMainCameraPosition;
    private Quaternion savedMainCameraRotation;
    private float savedMainCameraFieldOfView;
    private bool monitorPowered = true;
    private bool osEntryLocked;
    private bool warnedMissingFocusCamera;
    private bool warnedMissingOSCanvasGroup;
    private int osPopupFocusLockDepth;
    private int externalInputBlockDepth;
    private bool deferredImmediateInteraction;
    private bool computerEnteredEventRaised;

    public bool CanEnterOS => monitorPowered && !osEntryLocked && state == InteractionState.Free;
    public bool IsPowered => monitorPowered;
    public bool IsInOSMode => state == InteractionState.Entering || state == InteractionState.InOS || state == InteractionState.Exiting;
    public Canvas OSCanvas => osCanvas;

    public event Action OSExited;

    public void Configure(
        Camera cameraReference,
        Transform monitorScreenAnchor,
        Transform monitorFocusAnchor,
        Collider hitbox,
        Canvas worldCanvas,
        GraphicRaycaster raycaster,
        CanvasGroup promptGroup,
        TextMeshProUGUI prompt,
        FirstPersonController controller,
        StarterAssetsInputs inputs,
        CinemachineCamera monitorFocusCamera,
        CinemachineBrain brain,
        float maxInteractDistance,
        float focusBlendDuration)
    {
        mainCamera = cameraReference;
        screenAnchor = monitorScreenAnchor;
        focusAnchor = monitorFocusAnchor;
        screenHitbox = hitbox;
        osCanvas = worldCanvas;
        osRaycaster = raycaster;
        promptCanvasGroup = promptGroup;
        promptLabel = prompt;
        firstPersonController = controller;
        starterInputs = inputs;
        focusCamera = monitorFocusCamera;
        cinemachineBrain = brain;
        interactDistance = maxInteractDistance;
        zoomDuration = focusBlendDuration;

        InitializeReferences();
    }

    private void Awake()
    {
        InitializeReferences();
        SubscribePowerController();
    }

    private void OnEnable()
    {
        SubscribePowerController();
    }

    private void OnDisable()
    {
        UnsubscribePowerController();

        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        SetPromptVisible(false);
        SetOSInputEnabled(false);
        HideOSCursor();
        osPopupFocusLockDepth = 0;
        deferredImmediateInteraction = false;
        computerEnteredEventRaised = false;

        bool wasInOSMode = IsInOSMode;

        if (state != InteractionState.Free)
        {
            RestorePlayerInputMode();
            RestoreCameraMode();
            RestoreCinemachineBlend();
        }

        RestoreVisualsImmediate();

        if (focusCamera != null)
        {
            focusCamera.Priority = idleFocusPriority;
        }

        state = InteractionState.Free;

        if (wasInOSMode)
        {
            OSExited?.Invoke();
        }
    }

    public void PushExternalInputBlock()
    {
        externalInputBlockDepth++;
        RefreshPresentationInputBlock();
    }

    public void PopExternalInputBlock()
    {
        if (externalInputBlockDepth <= 0)
            return;

        externalInputBlockDepth--;
        RefreshPresentationInputBlock();
    }

    private bool IsExternalInputBlocked => externalInputBlockDepth > 0;

    private void RefreshPresentationInputBlock()
    {
        if (state != InteractionState.InOS)
            return;

        SetOSPresentationInputBlocked(osPopupFocusLockDepth > 0 || IsExternalInputBlocked);
    }

    private void InitializeReferences()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (mainCamera != null && cinemachineBrain == null)
        {
            cinemachineBrain = mainCamera.GetComponent<CinemachineBrain>();
        }

        if (screenAnchor == null)
        {
            screenAnchor = transform.Find("ScreenAnchor");
        }

        if (focusAnchor == null)
        {
            focusAnchor = transform.Find("FocusAnchor");
        }

        if (screenHitbox == null)
        {
            screenHitbox = transform.Find("ScreenAnchor/ScreenHitbox")?.GetComponent<Collider>();
        }

        if (osCanvas == null)
        {
            osCanvas = transform.Find("ScreenAnchor/OSWorldCanvas")?.GetComponent<Canvas>();
        }

        if (osCanvas == null)
        {
            Canvas[] canvases = GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i].renderMode == RenderMode.WorldSpace || canvases[i].name == "OSWorldCanvas")
                {
                    osCanvas = canvases[i];
                    break;
                }
            }
        }

        if (promptCanvasGroup == null)
        {
            promptCanvasGroup = transform.Find("MonitorPromptCanvas/Prompt")?.GetComponent<CanvasGroup>();
        }

        if (promptLabel == null && promptCanvasGroup != null)
        {
            promptLabel = promptCanvasGroup.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (osCanvas != null)
        {
            osCanvas.renderMode = RenderMode.WorldSpace;
            osCanvas.worldCamera = mainCamera;
        }

        if (osRaycaster == null && osCanvas != null)
        {
            osRaycaster = osCanvas.GetComponent<GraphicRaycaster>();
        }

        if (osCursorController == null && osCanvas != null)
        {
            osCursorController = osCanvas.GetComponentInChildren<OSCursorController>(true);
        }

        EnsureOSCanvasGroup();

        if (focusCamera != null)
        {
            focusCamera.Priority = idleFocusPriority;
        }
        else
        {
            Transform focusCameraTransform = transform.Find("MonitorFocusCamera");
            if (focusCameraTransform != null)
            {
                focusCamera = focusCameraTransform.GetComponent<CinemachineCamera>();
            }
        }

        if (focusCamera == null)
        {
            CinemachineCamera[] focusCameras = GetComponentsInChildren<CinemachineCamera>(true);
            for (int i = 0; i < focusCameras.Length; i++)
            {
                if (focusCameras[i].name == "MonitorFocusCamera")
                {
                    focusCamera = focusCameras[i];
                    break;
                }
            }

            if (focusCamera == null && focusCameras.Length == 1)
            {
                focusCamera = focusCameras[0];
            }
        }

        if (focusCamera != null)
        {
            focusCamera.Priority = idleFocusPriority;
        }

        if (focusCamera == null && !warnedMissingFocusCamera)
        {
            warnedMissingFocusCamera = true;
            Debug.LogWarning($"{nameof(MonitorOSInteractionController)} on {name} has no MonitorFocusCamera reference.", this);
        }

        if (firstPersonController == null)
        {
            firstPersonController = FindFirstObjectByType<FirstPersonController>();
        }

        if (starterInputs == null)
        {
            starterInputs = FindFirstObjectByType<StarterAssetsInputs>();
        }

        UpdateFocusCameraFrame();

        SetPromptVisible(false);
        SetOSInputEnabled(false);
        if (state == InteractionState.Free)
            HideOSCursor();
    }

    public bool TryEnterOS()
    {
        if (!CanEnterOS)
        {
            return false;
        }

        BeginEnter();
        return true;
    }

    public bool TryEnterOSImmediate(bool deferInteraction)
    {
        if (!CanEnterOS)
            return false;

        state = InteractionState.Entering;
        deferredImmediateInteraction = deferInteraction;
        computerEnteredEventRaised = false;

        SetPromptVisible(false);
        SetOSInputEnabled(false);
        HideOSCursor();
        UpdateFocusCameraFrame();
        CaptureCameraMode();
        CapturePlayerInputMode();
        ApplyOSInputMode();
        ApplyCinemachineBlend(0f);
        TransitionVisualsToFocused(0f);

        if (focusCamera != null)
            focusCamera.Priority = focusPriority;

        if (mainCamera != null && focusAnchor != null)
        {
            mainCamera.transform.SetPositionAndRotation(
                focusAnchor.position,
                focusAnchor.rotation);
            mainCamera.fieldOfView = savedMainCameraFieldOfView;
        }

        state = InteractionState.InOS;

        if (!deferredImmediateInteraction)
            return CompleteDeferredOSInteraction();

        return true;
    }

    public bool CompleteDeferredOSInteraction()
    {
        if (state != InteractionState.InOS)
            return false;

        OSPowerController powerController = GetPowerController();
        if (powerController != null && powerController.IsPoweredOff)
            return false;

        deferredImmediateInteraction = false;
        SetOSInputEnabled(true);
        RefreshPresentationInputBlock();
        ShowOSCursorInteractive();
        RaiseComputerEnteredOnce();
        return true;
    }

    public bool TryUseFullscreenPresentation()
    {
        InitializeReferences();

        if (osCanvas == null)
            return false;

        MonitorVisualTransitionController visuals = ResolveVisualTransitionController();
        if (visuals == null || !visuals.TryUseFullscreenCameraPresentation(osCanvas))
            return false;

        RectTransform rect = osCanvas.transform as RectTransform;
        if (rect != null)
        {
            rect.localPosition = Vector3.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
        }

        return true;
    }

    public bool TryConfigureFullscreenCanvas(Canvas targetCanvas, int sortingOrder)
    {
        MonitorVisualTransitionController visuals = ResolveVisualTransitionController();
        return visuals != null
            && visuals.TryConfigureFullscreenCanvas(targetCanvas, sortingOrder);
    }

    public IEnumerator PlayPopupFocusRoutine(
        RectTransform popupRect,
        IEnumerator focusedRoutine)
    {
        return PlayPopupFocusRoutine(
            popupRect,
            focusedRoutine,
            popupFocusEnterDuration,
            popupFocusExitDuration,
            popupFocusFitPadding,
            popupFocusDistanceScale,
            popupFocusFieldOfView,
            popupFocusReadyTimeout);
    }

    public IEnumerator PlayPopupFocusRoutine(
        RectTransform popupRect,
        IEnumerator focusedRoutine,
        float enterDuration,
        float exitDuration,
        float fitPadding)
    {
        return PlayPopupFocusRoutine(
            popupRect,
            focusedRoutine,
            enterDuration,
            exitDuration,
            fitPadding,
            popupFocusDistanceScale,
            popupFocusFieldOfView,
            popupFocusReadyTimeout);
    }

    public IEnumerator PlayPopupFocusRoutine(
        RectTransform popupRect,
        IEnumerator focusedRoutine,
        float enterDuration,
        float exitDuration,
        float fitPadding,
        float distanceScale,
        float fieldOfView,
        float readyTimeout)
    {
        InitializeReferences();

        if (state == InteractionState.Entering)
            yield return WaitForPopupFocusReady(readyTimeout);

        if (!CanFocusPopup(popupRect))
        {
            if (focusedRoutine != null)
                yield return focusedRoutine;

            yield break;
        }

        Vector3 returnPosition = mainCamera.transform.position;
        Quaternion returnRotation = mainCamera.transform.rotation;
        float returnFieldOfView = mainCamera.fieldOfView;
        bool lockApplied = false;
        bool restoredCamera = false;

        try
        {
            osPopupFocusLockDepth++;
            lockApplied = true;
            SetOSPresentationInputBlocked(true);
            ShowOSCursorIdle();

            if (TryCalculatePopupFocusPose(
                popupRect,
                Mathf.Max(0.01f, fitPadding),
                Mathf.Max(0.05f, distanceScale),
                fieldOfView,
                popupFocusCameraMode,
                out Vector3 focusPosition,
                out Quaternion focusRotation,
                out float focusFieldOfView))
            {
                yield return BlendMainCameraTo(
                    focusPosition,
                    focusRotation,
                    focusFieldOfView,
                    Mathf.Max(0f, enterDuration),
                    popupFocusEnterCurve);
            }

            if (focusedRoutine != null)
                yield return focusedRoutine;

            yield return BlendMainCameraTo(
                returnPosition,
                returnRotation,
                returnFieldOfView,
                Mathf.Max(0f, exitDuration),
                popupFocusExitCurve);
            restoredCamera = true;
        }
        finally
        {
            if (lockApplied)
            {
                if (!restoredCamera && mainCamera != null)
                {
                    mainCamera.transform.SetPositionAndRotation(returnPosition, returnRotation);
                    mainCamera.fieldOfView = returnFieldOfView;
                }

                osPopupFocusLockDepth = Mathf.Max(0, osPopupFocusLockDepth - 1);
                if (osPopupFocusLockDepth == 0 && state == InteractionState.InOS)
                {
                    RefreshPresentationInputBlock();
                    ShowOSCursorInteractive();
                }
            }
        }
    }

    private IEnumerator WaitForPopupFocusReady(float timeout)
    {
        if (timeout <= 0f)
            yield break;

        float elapsed = 0f;
        while (state == InteractionState.Entering && elapsed < timeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    public void SetPowered(bool powered)
    {
        if (monitorPowered == powered)
        {
            return;
        }

        monitorPowered = powered;

        if (!monitorPowered)
        {
            ExitOSImmediately();
            SetPromptVisible(false);
            SetOSInputEnabled(false);
            HideOSCursor();
        }
        else
        {
            if (state != InteractionState.Free)
                ShowOSCursorIdle();
            else
                HideOSCursor();
        }
    }

    public void ExitOSAndLock()
    {
        osEntryLocked = true;
        SetPromptVisible(false);

        if (state == InteractionState.InOS || state == InteractionState.Entering)
            BeginExit();
    }

    private bool ExitOSImmediately()
    {
        bool wasInOSMode = IsInOSMode;

        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        SetPromptVisible(false);
        SetOSInputEnabled(false);
        HideOSCursor();

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        if (state != InteractionState.Free)
        {
            RestorePlayerInputMode();
            RestoreCameraMode();
            RestoreCinemachineBlend();
        }

        RestoreVisualsImmediate();

        if (focusCamera != null)
        {
            focusCamera.Priority = idleFocusPriority;
        }

        state = InteractionState.Free;
        deferredImmediateInteraction = false;
        computerEnteredEventRaised = false;
        HideOSCursor();

        if (wasInOSMode)
        {
            OSExited?.Invoke();
        }

        return wasInOSMode;
    }

    private void BeginEnter()
    {
        if (state != InteractionState.Free)
        {
            return;
        }

        state = InteractionState.Entering;
        deferredImmediateInteraction = false;
        computerEnteredEventRaised = false;
        SetPromptVisible(false);
        SetOSInputEnabled(false);
        OSPowerController powerController = GetPowerController();
        if (powerController == null || !powerController.IsPoweredOff)
            ShowOSCursorIdle();
        else
            HideOSCursor();
        UpdateFocusCameraFrame();
        CaptureCameraMode();
        CapturePlayerInputMode();
        ApplyOSInputMode();
        ApplyCinemachineBlend(zoomDuration);
        TransitionVisualsToFocused(zoomDuration);

        if (focusCamera != null)
        {
            focusCamera.Priority = focusPriority;
        }

        StartTransition(FinishEnterAfterBlend());
    }

    private IEnumerator FinishEnterAfterBlend()
    {
        if (focusAnchor != null)
        {
            yield return BlendMainCameraTo(focusAnchor.position, focusAnchor.rotation, savedMainCameraFieldOfView, zoomDuration);
        }
        else
        {
            yield return new WaitForSeconds(zoomDuration);
        }

        state = InteractionState.InOS;
        OSPowerController powerController = GetPowerController();
        if (powerController != null && powerController.IsPoweredOff)
        {
            HideOSCursor();
            yield return powerController.PowerOnRoutine();
        }

        SetOSInputEnabled(true);
        RefreshPresentationInputBlock();
        ShowOSCursorInteractive();
        RaiseComputerEnteredOnce();
        transitionRoutine = null;
    }

    private void BeginExit()
    {
        if (state != InteractionState.InOS && state != InteractionState.Entering)
        {
            return;
        }

        state = InteractionState.Exiting;
        RaiseSoundEvent(exitSoundEventId);
        SetOSInputEnabled(false);
        ShowOSCursorIdle();

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        ApplyCinemachineBlend(zoomDuration);
        TransitionVisualsToNormal(zoomDuration);

        if (focusCamera != null)
        {
            focusCamera.Priority = idleFocusPriority;
        }

        StartTransition(FinishExitAfterBlend());
    }

    private IEnumerator FinishExitAfterBlend()
    {
        if (cameraSnapshotValid)
        {
            yield return BlendMainCameraTo(savedMainCameraPosition, savedMainCameraRotation, savedMainCameraFieldOfView, zoomDuration);
        }
        else
        {
            yield return new WaitForSeconds(zoomDuration);
        }

        RestorePlayerInputMode();
        RestoreCameraMode();
        RestoreCinemachineBlend();
        HideOSCursor();
        state = InteractionState.Free;
        deferredImmediateInteraction = false;
        computerEnteredEventRaised = false;
        transitionRoutine = null;
        OSExited?.Invoke();
    }

    private void RaiseComputerEnteredOnce()
    {
        if (computerEnteredEventRaised)
            return;

        computerEnteredEventRaised = true;
        InvestigationEventBus.Raise("computer.entered", this);
    }

    private void StartTransition(IEnumerator routine)
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
        }

        transitionRoutine = StartCoroutine(routine);
    }

    private void RaiseSoundEvent(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
            return;

        SoundEventRouter.Raise(eventId, transform);
    }

    private void CapturePlayerInputMode()
    {
        if (inputSnapshotValid)
        {
            return;
        }

        savedControllerEnabled = firstPersonController == null || firstPersonController.enabled;
        savedCursorInputForLook = starterInputs == null || starterInputs.cursorInputForLook;
        savedCursorLocked = starterInputs == null || starterInputs.cursorLocked;
        savedCursorLockState = Cursor.lockState;
        savedCursorVisible = Cursor.visible;
        inputSnapshotValid = true;
    }

    private void ApplyOSInputMode()
    {
        if (starterInputs != null)
        {
            starterInputs.MoveInput(Vector2.zero);
            starterInputs.LookInput(Vector2.zero);
            starterInputs.JumpInput(false);
            starterInputs.SprintInput(false);
            starterInputs.CrouchInput(false);
            starterInputs.cursorInputForLook = false;
            starterInputs.cursorLocked = false;
        }

        if (firstPersonController != null)
        {
            firstPersonController.enabled = false;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
    }

    private void CaptureCameraMode()
    {
        if (cameraSnapshotValid)
        {
            return;
        }

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (mainCamera != null)
        {
            savedMainCameraPosition = mainCamera.transform.position;
            savedMainCameraRotation = mainCamera.transform.rotation;
            savedMainCameraFieldOfView = mainCamera.fieldOfView;
        }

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
        {
            return;
        }

        if (mainCamera != null)
        {
            mainCamera.transform.SetPositionAndRotation(savedMainCameraPosition, savedMainCameraRotation);
            mainCamera.fieldOfView = savedMainCameraFieldOfView;
        }

        if (cinemachineBrain != null)
        {
            cinemachineBrain.enabled = savedBrainEnabled;
        }

        cameraSnapshotValid = false;
    }

    private IEnumerator BlendMainCameraTo(Vector3 targetPosition, Quaternion targetRotation, float targetFieldOfView, float duration)
    {
        return BlendMainCameraTo(targetPosition, targetRotation, targetFieldOfView, duration, null);
    }

    private IEnumerator BlendMainCameraTo(
        Vector3 targetPosition,
        Quaternion targetRotation,
        float targetFieldOfView,
        float duration,
        AnimationCurve curve)
    {
        if (mainCamera == null)
        {
            yield break;
        }

        Vector3 startPosition = mainCamera.transform.position;
        Quaternion startRotation = mainCamera.transform.rotation;
        float startFieldOfView = mainCamera.fieldOfView;

        if (duration <= 0f)
        {
            mainCamera.transform.SetPositionAndRotation(targetPosition, targetRotation);
            mainCamera.fieldOfView = targetFieldOfView;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EvaluateBlendCurve(curve, t);

            mainCamera.transform.SetPositionAndRotation(
                Vector3.Lerp(startPosition, targetPosition, eased),
                Quaternion.Slerp(startRotation, targetRotation, eased));
            mainCamera.fieldOfView = Mathf.Lerp(startFieldOfView, targetFieldOfView, eased);

            yield return null;
        }

        mainCamera.transform.SetPositionAndRotation(targetPosition, targetRotation);
        mainCamera.fieldOfView = targetFieldOfView;
    }

    private static float EvaluateBlendCurve(AnimationCurve curve, float time)
    {
        float t = Mathf.Clamp01(time);
        if (curve == null || curve.length == 0)
            return Mathf.SmoothStep(0f, 1f, t);

        return Mathf.Clamp01(curve.Evaluate(t));
    }

    private static AnimationCurve CreateDefaultPopupFocusCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(0.18f, 0.035f, 0.35f, 0.35f),
            new Keyframe(0.5f, 0.5f, 2.4f, 2.4f),
            new Keyframe(0.82f, 0.965f, 0.35f, 0.35f),
            new Keyframe(1f, 1f, 0f, 0f));
    }

    private bool CanFocusPopup(RectTransform popupRect)
    {
        return state == InteractionState.InOS
            && popupRect != null
            && mainCamera != null;
    }

    private bool TryCalculatePopupFocusPose(
        RectTransform popupRect,
        float fitPadding,
        float distanceScale,
        float fieldOfView,
        PopupFocusCameraMode cameraMode,
        out Vector3 focusPosition,
        out Quaternion focusRotation,
        out float focusFieldOfView)
    {
        focusPosition = mainCamera != null ? mainCamera.transform.position : default;
        focusRotation = mainCamera != null ? mainCamera.transform.rotation : default;
        focusFieldOfView = ResolvePopupFocusFieldOfView(fieldOfView);

        if (popupRect == null || mainCamera == null)
            return false;

        if (cameraMode == PopupFocusCameraMode.FieldOfViewOnly)
            return true;

        Vector3[] corners = new Vector3[4];
        popupRect.GetWorldCorners(corners);
        Vector3 center = (corners[0] + corners[2]) * 0.5f;
        Vector3 forward = screenAnchor != null ? screenAnchor.forward : popupRect.forward;
        if (forward.sqrMagnitude <= 0.0001f)
            forward = mainCamera.transform.forward;

        if (cameraMode == PopupFocusCameraMode.PanAndFieldOfView)
        {
            focusPosition = CalculateParallelPopupFocusPosition(center, forward.normalized);
            return true;
        }

        Vector3 up = screenAnchor != null ? screenAnchor.up : popupRect.up;

        if (up.sqrMagnitude <= 0.0001f)
            up = Vector3.up;

        Vector3 lookDirection = center - mainCamera.transform.position;
        if (lookDirection.sqrMagnitude > 0.0001f)
            focusRotation = Quaternion.LookRotation(lookDirection.normalized, up.normalized);

        if (cameraMode == PopupFocusCameraMode.RotateAndFieldOfView)
            return true;

        float width = Mathf.Max(
            Vector3.Distance(corners[0], corners[3]),
            Vector3.Distance(corners[1], corners[2]));
        float height = Mathf.Max(
            Vector3.Distance(corners[0], corners[1]),
            Vector3.Distance(corners[3], corners[2]));

        float distance = CalculateFitDistanceForSize(
            Mathf.Max(0.01f, width),
            Mathf.Max(0.01f, height),
            focusFieldOfView,
            mainCamera.aspect) * fitPadding * distanceScale;

        Vector3 normalizedForward = forward.normalized;
        distance = Mathf.Max(0.05f, distance);
        Vector3 nearSideCandidate = center - normalizedForward * distance;
        Vector3 farSideCandidate = center + normalizedForward * distance;
        focusPosition = Vector3.SqrMagnitude(mainCamera.transform.position - nearSideCandidate)
            <= Vector3.SqrMagnitude(mainCamera.transform.position - farSideCandidate)
            ? nearSideCandidate
            : farSideCandidate;

        lookDirection = center - focusPosition;
        if (lookDirection.sqrMagnitude <= 0.0001f)
            lookDirection = normalizedForward;

        focusRotation = Quaternion.LookRotation(lookDirection.normalized, up.normalized);
        return true;
    }

    private Vector3 CalculateParallelPopupFocusPosition(Vector3 popupCenter, Vector3 planeNormal)
    {
        if (mainCamera == null)
            return default;

        if (planeNormal.sqrMagnitude <= 0.0001f)
            planeNormal = mainCamera.transform.forward;

        planeNormal.Normalize();
        Plane popupPlane = new Plane(planeNormal, popupCenter);
        Ray centerRay = new Ray(mainCamera.transform.position, mainCamera.transform.forward);
        Vector3 currentViewCenter = screenAnchor != null ? screenAnchor.position : popupCenter;

        if (popupPlane.Raycast(centerRay, out float enter))
            currentViewCenter = centerRay.GetPoint(enter);

        Vector3 panDelta = Vector3.ProjectOnPlane(popupCenter - currentViewCenter, planeNormal);
        return mainCamera.transform.position + panDelta;
    }

    private float ResolvePopupFocusFieldOfView(float requestedFieldOfView)
    {
        float currentFieldOfView = mainCamera != null ? mainCamera.fieldOfView : 60f;
        if (requestedFieldOfView > 0f)
            return Mathf.Clamp(requestedFieldOfView, 1f, 179f);

        return Mathf.Clamp(currentFieldOfView * 0.55f, 1f, Mathf.Max(1f, currentFieldOfView));
    }

    private void RestorePlayerInputMode()
    {
        if (!inputSnapshotValid)
        {
            return;
        }

        if (starterInputs != null)
        {
            starterInputs.MoveInput(Vector2.zero);
            starterInputs.LookInput(Vector2.zero);
            starterInputs.JumpInput(false);
            starterInputs.SprintInput(false);
            starterInputs.CrouchInput(false);
            starterInputs.cursorInputForLook = savedCursorInputForLook;
            starterInputs.cursorLocked = savedCursorLocked;
        }

        if (firstPersonController != null)
        {
            firstPersonController.enabled = savedControllerEnabled;
        }

        Cursor.lockState = savedCursorLockState;
        Cursor.visible = savedCursorVisible;
        inputSnapshotValid = false;
    }

    private void ApplyCinemachineBlend(float duration)
    {
        if (cinemachineBrain == null)
        {
            return;
        }

        if (!savedBlendValid)
        {
            savedDefaultBlend = cinemachineBrain.DefaultBlend;
            savedBlendValid = true;
        }

        cinemachineBrain.DefaultBlend = new CinemachineBlendDefinition(
            CinemachineBlendDefinition.Styles.EaseInOut,
            Mathf.Max(0f, duration));
    }

    private void RestoreCinemachineBlend()
    {
        if (cinemachineBrain == null || !savedBlendValid)
        {
            return;
        }

        cinemachineBrain.DefaultBlend = savedDefaultBlend;
        savedBlendValid = false;
    }

    private void SetPromptVisible(bool visible)
    {
        if (promptCanvasGroup == null)
        {
            return;
        }

        promptCanvasGroup.alpha = visible ? 1f : 0f;
        promptCanvasGroup.interactable = false;
        promptCanvasGroup.blocksRaycasts = false;

        if (promptLabel != null)
        {
            promptLabel.enabled = visible;
        }
    }

    private void SetOSInputEnabled(bool enabled)
    {
        EnsureOSCanvasGroup();

        if (osCanvasGroup != null)
        {
            osCanvasGroup.interactable = true;
            osCanvasGroup.blocksRaycasts = enabled;
        }

        if (osCanvas == null)
        {
            if (osRaycaster != null)
            {
                osRaycaster.enabled = enabled;
            }

            return;
        }

        GraphicRaycaster[] raycasters = osCanvas.GetComponentsInChildren<GraphicRaycaster>(true);
        for (int i = 0; i < raycasters.Length; i++)
        {
            raycasters[i].enabled = enabled;
        }
    }

    private void SetOSPresentationInputBlocked(bool blocked)
    {
        EnsureOSCanvasGroup();

        bool raycastEnabled = !blocked;
        if (osCanvasGroup != null)
        {
            osCanvasGroup.interactable = true;
            osCanvasGroup.blocksRaycasts = raycastEnabled;
        }

        if (osCanvas == null)
        {
            if (osRaycaster != null)
                osRaycaster.enabled = raycastEnabled;

            return;
        }

        GraphicRaycaster[] raycasters = osCanvas.GetComponentsInChildren<GraphicRaycaster>(true);
        for (int i = 0; i < raycasters.Length; i++)
            raycasters[i].enabled = raycastEnabled;
    }

    private void SubscribePowerController()
    {
        OSPowerController.AnyPowerOffStarted -= HandlePowerOffStarted;
        OSPowerController.AnyPowerOffFinished -= HandlePowerOffFinished;
        OSPowerController.AnyPowerOnStarted -= HandlePowerOnStarted;
        OSPowerController.AnyPowerOnFinished -= HandlePowerOnFinished;

        OSPowerController.AnyPowerOffStarted += HandlePowerOffStarted;
        OSPowerController.AnyPowerOffFinished += HandlePowerOffFinished;
        OSPowerController.AnyPowerOnStarted += HandlePowerOnStarted;
        OSPowerController.AnyPowerOnFinished += HandlePowerOnFinished;
    }

    private void UnsubscribePowerController()
    {
        OSPowerController.AnyPowerOffStarted -= HandlePowerOffStarted;
        OSPowerController.AnyPowerOffFinished -= HandlePowerOffFinished;
        OSPowerController.AnyPowerOnStarted -= HandlePowerOnStarted;
        OSPowerController.AnyPowerOnFinished -= HandlePowerOnFinished;
    }

    private bool ShouldHandlePowerEvent(OSPowerController source)
    {
        return osPowerController == null || source == osPowerController;
    }

    private OSPowerController GetPowerController()
    {
        return osPowerController != null ? osPowerController : OSPowerController.Instance;
    }

    private void HandlePowerOffStarted(OSPowerController source)
    {
        if (!ShouldHandlePowerEvent(source))
            return;

        SetOSInputEnabled(false);
        HideOSCursor();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void HandlePowerOffFinished(OSPowerController source)
    {
        if (!ShouldHandlePowerEvent(source))
            return;

        ExitOSImmediately();
    }

    private void HandlePowerOnStarted(OSPowerController source)
    {
        if (!ShouldHandlePowerEvent(source))
            return;

        HideOSCursor();
    }

    private void HandlePowerOnFinished(OSPowerController source)
    {
        if (!ShouldHandlePowerEvent(source))
            return;

        if (state == InteractionState.InOS && !deferredImmediateInteraction)
            ShowOSCursorInteractive();
        else
            HideOSCursor();
    }

    private void ShowOSCursorIdle()
    {
        if (!monitorPowered)
            return;

        ResolveOSCursorController();

        if (osCursorController != null)
            osCursorController.ShowIdle();
    }

    private void ShowOSCursorInteractive()
    {
        if (!monitorPowered)
            return;

        ResolveOSCursorController();

        if (osCursorController != null)
            osCursorController.ShowInteractive();
    }

    private void HideOSCursor()
    {
        ResolveOSCursorController();

        if (osCursorController != null)
            osCursorController.Hide();
    }

    private void ResolveOSCursorController()
    {
        if (osCursorController == null && osCanvas != null)
            osCursorController = osCanvas.GetComponentInChildren<OSCursorController>(true);
    }

    private void EnsureOSCanvasGroup()
    {
        if (osCanvasGroup != null)
        {
            osCanvasGroup.interactable = true;
            return;
        }

        if (osCanvas == null)
        {
            return;
        }

        osCanvasGroup = osCanvas.GetComponent<CanvasGroup>();
        if (osCanvasGroup != null)
            osCanvasGroup.interactable = true;

        if (osCanvasGroup == null && !warnedMissingOSCanvasGroup)
        {
            warnedMissingOSCanvasGroup = true;
            Debug.LogWarning($"{nameof(MonitorOSInteractionController)} on {name} needs a pre-placed CanvasGroup on OSWorldCanvas.", this);
        }
    }

    private void UpdateFocusCameraFrame()
    {
        if (screenAnchor == null || focusAnchor == null || mainCamera == null)
        {
            return;
        }

        float distance = CalculateFitDistance(mainCamera.fieldOfView, mainCamera.aspect);
        Vector3 focusPosition = screenAnchor.position - screenAnchor.forward * distance;
        Quaternion focusRotation = Quaternion.LookRotation(screenAnchor.position - focusPosition, screenAnchor.up);
        focusAnchor.SetPositionAndRotation(focusPosition, focusRotation);

        if (focusCamera != null)
        {
            focusCamera.transform.SetPositionAndRotation(focusAnchor.position, focusAnchor.rotation);
            focusCamera.Lens.FieldOfView = mainCamera.fieldOfView;
        }
    }

    private float CalculateFitDistance(float verticalFieldOfView, float aspect)
    {
        float halfVerticalRadians = verticalFieldOfView * 0.5f * Mathf.Deg2Rad;
        float tanHalfVertical = Mathf.Tan(halfVerticalRadians);
        if (tanHalfVertical <= 0f)
        {
            return 1.25f;
        }

        float safeAspect = Mathf.Max(0.01f, aspect);
        float verticalDistance = (screenHeightMeters * 0.5f) / tanHalfVertical;
        float horizontalDistance = (screenWidthMeters * 0.5f) / (tanHalfVertical * safeAspect);
        return Mathf.Max(verticalDistance, horizontalDistance) * Mathf.Max(1f, focusFitPadding);
    }

    private static float CalculateFitDistanceForSize(float width, float height, float verticalFieldOfView, float aspect)
    {
        float halfVerticalRadians = verticalFieldOfView * 0.5f * Mathf.Deg2Rad;
        float tanHalfVertical = Mathf.Tan(halfVerticalRadians);
        if (tanHalfVertical <= 0f)
            return 1.25f;

        float safeAspect = Mathf.Max(0.01f, aspect);
        float verticalDistance = (height * 0.5f) / tanHalfVertical;
        float horizontalDistance = (width * 0.5f) / (tanHalfVertical * safeAspect);
        return Mathf.Max(verticalDistance, horizontalDistance);
    }

    private MonitorVisualTransitionController ResolveVisualTransitionController()
    {
        if (visualTransitionController == null)
            visualTransitionController = GetComponent<MonitorVisualTransitionController>();

        return visualTransitionController;
    }

    private void TransitionVisualsToFocused(float duration)
    {
        MonitorVisualTransitionController controller = ResolveVisualTransitionController();
        if (controller != null)
            controller.TransitionToFocused(duration);
    }

    private void TransitionVisualsToNormal(float duration)
    {
        MonitorVisualTransitionController controller = ResolveVisualTransitionController();
        if (controller != null)
            controller.TransitionToNormal(duration);
    }

    private void RestoreVisualsImmediate()
    {
        MonitorVisualTransitionController controller = ResolveVisualTransitionController();
        if (controller != null)
            controller.RestoreImmediate();
    }
}
