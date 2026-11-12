using System;
using System.Collections;
using StarterAssets;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class RoomSleepController : MonoBehaviour
{
    private enum SleepState
    {
        Awake,
        GoingToSleep,
        AwaitingWakeInput,
        WakingUp
    }

    [Header("References")]
    [SerializeField] private RoomDayTimeController timeController;
    [SerializeField] private RoomInteractionController roomInteractionController;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private FirstPersonController firstPersonController;
    [SerializeField] private StarterAssetsInputs starterInputs;
    [SerializeField] private CinemachineBrain cinemachineBrain;
    [SerializeField] private FinaleSleepEntryController finaleSleepEntryController;

    [Header("Anchors")]
    [SerializeField] private Transform sleepViewAnchor;

    [Header("UI")]
    [SerializeField] private CanvasGroup sleepFadeCanvasGroup;
    [SerializeField] private CanvasGroup wakePromptCanvasGroup;
    [SerializeField] private TextMeshProUGUI wakePromptLabel;
    [SerializeField] private string wakePromptText = "일어나기";

    [Header("Timing")]
    [SerializeField] private float defaultSleepHours = 8f;
    [SerializeField] private float lieDownDuration = 1.2f;
    [SerializeField] private float fadeOutDuration = 1.2f;
    [SerializeField] private float blackHoldDuration = 0.35f;
    [SerializeField] private float fadeInDuration = 1f;
    [SerializeField] private float wakeMoveDuration = 1.2f;

    [Header("Sound Events")]
    [SerializeField] private string wakeSoundEventId = "bed_wake";

    private SleepState state = SleepState.Awake;
    private Coroutine sleepRoutine;
    private Vector3 returnCameraPosition;
    private Quaternion returnCameraRotation;
    private float returnCameraFieldOfView;
    private bool returnCameraSnapshotValid;
    private bool savedControllerEnabled;
    private bool savedCursorInputForLook;
    private bool savedCursorLocked;
    private CursorLockMode savedCursorLockState;
    private bool savedCursorVisible;
    private bool savedBrainEnabled;
    private CinemachineBlendDefinition savedDefaultBlend;
    private bool inputSnapshotValid;
    private bool savedDefaultBlendValid;
    private bool awaitingStartupLoadResult;
    private bool warnedMissingReferences;

    public bool IsBusy => state != SleepState.Awake;

    public event Action<RoomSleepController> WakeCompleted;

    private void Awake()
    {
        ResolveReferences();
        SetFadeAlpha(PlaygroundStartupRequest.IsWakeIntroRequested || PlaygroundStartupRequest.IsLoadSleepRequested ? 1f : 0f);
        SetWakePromptVisible(false);
    }

    private void Start()
    {
        if (PlaygroundStartupRequest.ConsumeWakeIntroRequest())
        {
            BeginStartupWakeIntro();
            return;
        }

        if (PlaygroundStartupRequest.ConsumeLoadSleepRequest())
            PrepareStartupLoadSleep();
    }

    private void Update()
    {
        if (state != SleepState.AwaitingWakeInput)
        {
            return;
        }

        if (WasWakeInputPressed())
        {
            StartWake();
        }
    }

    private void OnDisable()
    {
        if (sleepRoutine != null)
        {
            StopCoroutine(sleepRoutine);
            sleepRoutine = null;
        }

        SetWakePromptVisible(false);
        SetFadeAlpha(0f);
        RestoreInputAndCameraControl();
        RestoreSavedCinemachineBlend();
        awaitingStartupLoadResult = false;
        state = SleepState.Awake;
    }

    public bool TrySleep()
    {
        return TrySleepForHours(defaultSleepHours);
    }

    private bool TrySleepForHours(float hours)
    {
        ResolveReferences();

        if (hours <= 0f)
        {
            return false;
        }

        if (state != SleepState.Awake)
        {
            return false;
        }

        if (!HasRequiredReferences())
        {
            WarnMissingReferences();
            return false;
        }

        int sleepMinutes = Mathf.Max(1, Mathf.RoundToInt(hours * 60f));
        sleepRoutine = StartCoroutine(SleepSequence(sleepMinutes));
        return true;
    }

    private void BeginStartupWakeIntro()
    {
        ResolveReferences();

        if (state != SleepState.Awake || sleepRoutine != null)
        {
            return;
        }

        if (!HasRequiredReferences())
        {
            WarnMissingReferences();
            SetFadeAlpha(0f);
            return;
        }

        sleepRoutine = StartCoroutine(StartupWakeIntroSequence());
    }

    private void PrepareStartupLoadSleep()
    {
        ResolveReferences();

        if (state != SleepState.Awake || sleepRoutine != null)
            return;

        if (!HasRequiredReferences())
        {
            WarnMissingReferences();
            SetFadeAlpha(0f);
            return;
        }

        state = SleepState.GoingToSleep;
        awaitingStartupLoadResult = true;
        SetWakePromptVisible(false);
        CaptureReturnCameraTransform();
        CaptureInputAndCameraControl();
        ApplyLockedInputMode();
        if (timeController != null)
            timeController.PauseClock();
        SetFadeAlpha(1f);
    }

    public void CompleteStartupLoad(bool loadSucceeded)
    {
        if (!awaitingStartupLoadResult || sleepRoutine != null)
            return;

        awaitingStartupLoadResult = false;

        if (loadSucceeded)
        {
            // ImportSnapshot restores the clock's saved running state. Keep it paused
            // while the loaded game waits for the player to wake up.
            if (timeController != null)
                timeController.PauseClock();

            SetCameraToAnchor(sleepViewAnchor);
            sleepRoutine = StartCoroutine(StartupLoadedSleepSequence());
            return;
        }

        sleepRoutine = StartCoroutine(StartupLoadFailureSequence());
    }

    private IEnumerator StartupWakeIntroSequence()
    {
        state = SleepState.GoingToSleep;
        SetWakePromptVisible(false);
        CaptureReturnCameraTransform();
        CaptureInputAndCameraControl();
        ApplyLockedInputMode();
        if (timeController != null)
            timeController.PauseClock();
        SetFadeAlpha(1f);
        SetCameraToAnchor(sleepViewAnchor);

        yield return null;
        yield return FadeTo(0f, fadeInDuration);

        state = SleepState.AwaitingWakeInput;
        SetWakePromptVisible(true);
        sleepRoutine = null;
    }

    private IEnumerator StartupLoadedSleepSequence()
    {
        SetWakePromptVisible(false);
        SetFadeAlpha(1f);
        yield return null;
        yield return FadeTo(0f, fadeInDuration);

        state = SleepState.AwaitingWakeInput;
        SetWakePromptVisible(true);
        sleepRoutine = null;
    }

    private IEnumerator StartupLoadFailureSequence()
    {
        state = SleepState.WakingUp;
        SetWakePromptVisible(false);
        SetFadeAlpha(1f);

        yield return null;
        yield return FadeTo(0f, fadeInDuration);

        RestoreInputAndCameraControl();
        if (timeController != null)
            timeController.ResumeClock();

        yield return null;
        RestoreSavedCinemachineBlend();

        returnCameraSnapshotValid = false;
        state = SleepState.Awake;
        sleepRoutine = null;
    }

    private IEnumerator SleepSequence(int sleepMinutes)
    {
        state = SleepState.GoingToSleep;
        SetWakePromptVisible(false);
        CaptureReturnCameraTransform();
        CaptureInputAndCameraControl();
        ApplyLockedInputMode();
        if (timeController != null)
            timeController.PauseClock();

        yield return MoveCameraAndFade(
            sleepViewAnchor.position,
            sleepViewAnchor.rotation,
            lieDownDuration,
            0f,
            1f,
            fadeOutDuration);

        if (blackHoldDuration > 0f)
        {
            yield return new WaitForSeconds(blackHoldDuration);
        }

        if (finaleSleepEntryController != null
            && finaleSleepEntryController.TryEnterFinaleAtBlackout())
        {
            yield break;
        }

        if (timeController != null)
            timeController.AdvanceMinutes(sleepMinutes);
        SetCameraToAnchor(sleepViewAnchor);

        yield return FadeTo(0f, fadeInDuration);

        state = SleepState.AwaitingWakeInput;
        SetWakePromptVisible(true);
        sleepRoutine = null;
    }

    private void StartWake()
    {
        if (state != SleepState.AwaitingWakeInput || sleepRoutine != null)
        {
            return;
        }

        RaiseSoundEvent(wakeSoundEventId);
        sleepRoutine = StartCoroutine(WakeSequence());
    }

    private IEnumerator WakeSequence()
    {
        state = SleepState.WakingUp;
        SetWakePromptVisible(false);

        if (returnCameraSnapshotValid)
        {
            yield return MoveCameraTo(
                returnCameraPosition,
                returnCameraRotation,
                returnCameraFieldOfView,
                wakeMoveDuration);
        }

        RestoreInputAndCameraControl();
        WakeCompleted?.Invoke(this);
        InvestigationEventBus.Raise("wake.completed", this, "bed");

        if (timeController != null)
            timeController.ResumeClock();

        yield return null;
        RestoreSavedCinemachineBlend();

        returnCameraSnapshotValid = false;
        state = SleepState.Awake;
        sleepRoutine = null;
    }

    private IEnumerator MoveCameraAndFade(
        Vector3 targetPosition,
        Quaternion targetRotation,
        float moveDuration,
        float startAlpha,
        float targetAlpha,
        float fadeDuration)
    {
        float duration = Mathf.Max(moveDuration, fadeDuration);
        if (duration <= 0f)
        {
            SetCamera(targetPosition, targetRotation);
            SetFadeAlpha(targetAlpha);
            yield break;
        }

        Vector3 startPosition = mainCamera.transform.position;
        Quaternion startRotation = mainCamera.transform.rotation;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float moveT = moveDuration <= 0f ? 1f : Mathf.Clamp01(elapsed / moveDuration);
            float fadeT = fadeDuration <= 0f ? 1f : Mathf.Clamp01(elapsed / fadeDuration);

            SetCamera(
                Vector3.Lerp(startPosition, targetPosition, Smooth(moveT)),
                Quaternion.Slerp(startRotation, targetRotation, Smooth(moveT)));
            SetFadeAlpha(Mathf.Lerp(startAlpha, targetAlpha, Smooth(fadeT)));
            yield return null;
        }

        SetCamera(targetPosition, targetRotation);
        SetFadeAlpha(targetAlpha);
    }

    private IEnumerator MoveCameraTo(Vector3 targetPosition, Quaternion targetRotation, float targetFieldOfView, float duration)
    {
        if (duration <= 0f)
        {
            SetCamera(targetPosition, targetRotation, targetFieldOfView);
            yield break;
        }

        Vector3 startPosition = mainCamera.transform.position;
        Quaternion startRotation = mainCamera.transform.rotation;
        float startFieldOfView = mainCamera.fieldOfView;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Smooth(Mathf.Clamp01(elapsed / duration));
            SetCamera(
                Vector3.Lerp(startPosition, targetPosition, t),
                Quaternion.Slerp(startRotation, targetRotation, t),
                Mathf.Lerp(startFieldOfView, targetFieldOfView, t));
            yield return null;
        }

        SetCamera(targetPosition, targetRotation, targetFieldOfView);
    }

    private IEnumerator FadeTo(float targetAlpha, float duration)
    {
        if (sleepFadeCanvasGroup == null)
        {
            yield break;
        }

        float startAlpha = sleepFadeCanvasGroup.alpha;
        if (duration <= 0f)
        {
            SetFadeAlpha(targetAlpha);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Smooth(Mathf.Clamp01(elapsed / duration));
            SetFadeAlpha(Mathf.Lerp(startAlpha, targetAlpha, t));
            yield return null;
        }

        SetFadeAlpha(targetAlpha);
    }

    private void CaptureInputAndCameraControl()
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
        savedBrainEnabled = cinemachineBrain == null || cinemachineBrain.enabled;

        if (cinemachineBrain != null)
        {
            savedDefaultBlend = cinemachineBrain.DefaultBlend;
            savedDefaultBlendValid = true;
            cinemachineBrain.enabled = false;
        }

        if (roomInteractionController != null)
        {
            roomInteractionController.SetSuspended(true);
        }

        inputSnapshotValid = true;
    }

    private void CaptureReturnCameraTransform()
    {
        if (mainCamera == null)
        {
            ResolveReferences();
        }

        if (mainCamera == null)
        {
            returnCameraSnapshotValid = false;
            return;
        }

        returnCameraPosition = mainCamera.transform.position;
        returnCameraRotation = mainCamera.transform.rotation;
        returnCameraFieldOfView = mainCamera.fieldOfView;
        returnCameraSnapshotValid = true;
    }

    private void ApplyLockedInputMode()
    {
        if (starterInputs != null)
        {
            starterInputs.MoveInput(Vector2.zero);
            starterInputs.LookInput(Vector2.zero);
            starterInputs.JumpInput(false);
            starterInputs.SprintInput(false);
            starterInputs.CrouchInput(false);
            starterInputs.cursorInputForLook = false;
            starterInputs.cursorLocked = true;
        }

        if (firstPersonController != null)
        {
            firstPersonController.enabled = false;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void RestoreInputAndCameraControl()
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

        if (cinemachineBrain != null)
        {
            if (savedBrainEnabled)
            {
                cinemachineBrain.DefaultBlend = new CinemachineBlendDefinition(
                    CinemachineBlendDefinition.Styles.Cut,
                    0f);
            }

            cinemachineBrain.enabled = savedBrainEnabled;
        }

        if (roomInteractionController != null)
        {
            roomInteractionController.SetSuspended(false);
        }

        Cursor.lockState = savedCursorLockState;
        Cursor.visible = savedCursorVisible;
        inputSnapshotValid = false;
    }

    private void RestoreSavedCinemachineBlend()
    {
        if (cinemachineBrain == null || !savedDefaultBlendValid)
        {
            return;
        }

        cinemachineBrain.DefaultBlend = savedDefaultBlend;
        savedDefaultBlendValid = false;
    }

    private void ResolveReferences()
    {
        if (timeController == null)
        {
            timeController = FindFirstObjectByType<RoomDayTimeController>();
        }

        if (roomInteractionController == null)
        {
            roomInteractionController = FindFirstObjectByType<RoomInteractionController>();
        }

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (mainCamera != null && cinemachineBrain == null)
        {
            cinemachineBrain = mainCamera.GetComponent<CinemachineBrain>();
        }

        if (firstPersonController == null)
        {
            firstPersonController = FindFirstObjectByType<FirstPersonController>();
        }

        if (starterInputs == null)
        {
            starterInputs = FindFirstObjectByType<StarterAssetsInputs>();
        }

        if (finaleSleepEntryController == null)
        {
            finaleSleepEntryController = GetComponent<FinaleSleepEntryController>();
        }

    }

    private void RaiseSoundEvent(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
            return;

        SoundEventRouter.Raise(eventId, sleepViewAnchor != null ? sleepViewAnchor : transform);
    }

    private bool HasRequiredReferences()
    {
        return mainCamera != null
            && roomInteractionController != null
            && firstPersonController != null
            && sleepViewAnchor != null;
    }

    private void WarnMissingReferences()
    {
        if (warnedMissingReferences)
        {
            return;
        }

        warnedMissingReferences = true;
        Debug.LogWarning($"{nameof(RoomSleepController)} is missing required scene references. Connect time controller, player, interaction controller, camera, and sleep view anchor in the Inspector.", this);
    }

    private void SetCameraToAnchor(Transform anchor)
    {
        if (anchor != null)
        {
            SetCamera(anchor.position, anchor.rotation);
        }
    }

    private void SetCamera(Vector3 position, Quaternion rotation)
    {
        if (mainCamera != null)
        {
            mainCamera.transform.SetPositionAndRotation(position, rotation);
        }
    }

    private void SetCamera(Vector3 position, Quaternion rotation, float fieldOfView)
    {
        if (mainCamera != null)
        {
            mainCamera.transform.SetPositionAndRotation(position, rotation);
            mainCamera.fieldOfView = fieldOfView;
        }
    }

    private void SetFadeAlpha(float alpha)
    {
        if (sleepFadeCanvasGroup == null)
        {
            return;
        }

        sleepFadeCanvasGroup.alpha = Mathf.Clamp01(alpha);
        sleepFadeCanvasGroup.interactable = false;
        sleepFadeCanvasGroup.blocksRaycasts = alpha > 0.001f;
    }

    private void SetWakePromptVisible(bool visible)
    {
        if (wakePromptLabel != null)
        {
            wakePromptLabel.text = wakePromptText;
            wakePromptLabel.enabled = visible;
        }

        if (wakePromptCanvasGroup == null)
        {
            return;
        }

        wakePromptCanvasGroup.alpha = visible ? 1f : 0f;
        wakePromptCanvasGroup.interactable = false;
        wakePromptCanvasGroup.blocksRaycasts = false;
    }

    private void OnValidate()
    {
        defaultSleepHours = Mathf.Max(0.01f, defaultSleepHours);
        lieDownDuration = Mathf.Max(0f, lieDownDuration);
        fadeOutDuration = Mathf.Max(0f, fadeOutDuration);
        blackHoldDuration = Mathf.Max(0f, blackHoldDuration);
        fadeInDuration = Mathf.Max(0f, fadeInDuration);
        wakeMoveDuration = Mathf.Max(0f, wakeMoveDuration);
    }

    private static float Smooth(float value)
    {
        return Mathf.SmoothStep(0f, 1f, value);
    }

    private static bool WasWakeInputPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            return true;
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0))
            return true;
#endif

        return false;
    }
}
