using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-1000)]
public sealed class PlaygroundComputerIntroController : MonoBehaviour
{
    private const string PlaygroundSceneName = "Playground";
    private const string StandaloneOsSceneName = "OS";
    private const float DefaultReadyTimeout = 2f;
    private const float DefaultRevealDuration = 3f;
    private const float FallbackRevealDuration = 0.35f;
    private const float SaveLoadRevealDuration = 0.2f;
    private const float SaveLoadUiSettleDuration = 1f;
    private const float DialogueStartedRevealDelay = 5f;
    private const int BlackoutSortingOrder = 30000;
    private const int ChatSortingOrder = BlackoutSortingOrder + 1;

    private static PlaygroundComputerIntroController instance;

    private Canvas overlayCanvas;
    private CanvasGroup overlayCanvasGroup;
    private Image blackBackground;
    private MonitorOSInteractionController monitorController;
    private StandaloneOSCrtPresentation standalonePresentation;
    private OSProgramManager programManager;
    private RoomDayTimeController timeController;
    private RoomInteractionController roomInteractionController;
    private FirstDayControlsHintController controlsHintController;
    private OSProgramWindow introChatWindow;
    private ChatScenarioSession introChatSession;
    private ChatConversationController introConversationController;
    private Canvas introChatSortingCanvas;
    private GraphicRaycaster introChatRaycaster;
    private CanvasGroup introChatCanvasGroup;
    private Coroutine introRoutine;
    private bool waitsForSaveLoad;
    private float blackHoldDuration;
    private float sceneLoadedAt;
    private OSProgramDefinition introProgram;
    private ChatScenarioSO introScenario;
    private Color introBackgroundColor = Color.black;
    private float introAppearDelay;
    private bool introActive = true;
    private bool clockWasRunning;
    private bool clockStateCaptured;
    private bool roomInteractionSuspended;
    private bool addedChatSortingCanvas;
    private bool addedChatRaycaster;
    private bool savedChatOverrideSorting;
    private int savedChatSortingOrder;
    private AdditionalCanvasShaderChannels savedChatShaderChannels;
    private bool savedChatRaycasterEnabled;
    private bool savedChatIgnoreParentGroups;
    private float savedChatAlpha = 1f;
    private Vector3 introChatBaseScale = Vector3.one;
    private InputSystemUIInputModule introUIInputModule;
    private InputActionReference savedPointAction;
    private InputActionReference savedLeftClickAction;
    private InputActionReference savedRightClickAction;
    private InputActionReference savedMiddleClickAction;
    private InputActionReference savedScrollWheelAction;
    private bool introPointerInputSuppressed;

    public static bool IsIntroActive => instance != null && instance.introActive;

    /// <summary>
    /// Returns the background colour that was configured for the fullscreen
    /// chat intro. The controller remains in the active game scene after the
    /// intro has finished, so later presentation sequences can reuse the exact
    /// same backdrop instead of maintaining a duplicate colour setting.
    /// </summary>
    public static bool TryGetIntroBackgroundColor(out Color color)
    {
        if (instance == null)
        {
            color = Color.black;
            return false;
        }

        color = instance.introBackgroundColor;
        color.a = 1f;
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void SubscribeSceneLoaded()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (IsComputerIntroScene(scene)
            && PlaygroundStartupRequest.IsComputerIntroRequested)
            EnsureForCurrentScene();
    }

    public static PlaygroundComputerIntroController EnsureForCurrentScene()
    {
        if (instance != null)
            return instance;

        if (!PlaygroundStartupRequest.IsComputerIntroRequested
            || !IsComputerIntroScene(SceneManager.GetActiveScene()))
            return null;

        GameObject runner = new GameObject(nameof(PlaygroundComputerIntroController));
        instance = runner.AddComponent<PlaygroundComputerIntroController>();
        return instance;
    }

    private static bool IsComputerIntroScene(Scene scene)
    {
        return scene.IsValid()
            && (string.Equals(
                    scene.name,
                    PlaygroundSceneName,
                    System.StringComparison.Ordinal)
                || IsStandaloneOsScene(scene));
    }

    private static bool IsStandaloneOsScene(Scene scene)
    {
        return scene.IsValid()
            && string.Equals(
                scene.name,
                StandaloneOsSceneName,
                System.StringComparison.Ordinal);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        waitsForSaveLoad = PlaygroundStartupRequest.ComputerIntroWaitsForSaveLoad;
        blackHoldDuration = PlaygroundStartupRequest.ComputerIntroBlackHoldDuration;
        introProgram = PlaygroundStartupRequest.ComputerIntroProgram;
        introScenario = PlaygroundStartupRequest.ComputerIntroScenario;
        introBackgroundColor =
            PlaygroundStartupRequest.ComputerIntroBackgroundColor;
        introAppearDelay =
            PlaygroundStartupRequest.ComputerIntroAppearDelay;
        sceneLoadedAt = Time.unscaledTime;

        CreateOverlay();
        ResolveReferences();
        PrepareStandaloneSaveLoadBlackout();
        SuppressDefaultStartupProgramIfNeeded();
    }

    private void Start()
    {
        if (waitsForSaveLoad)
            return;

        if (!PlaygroundStartupRequest.ConsumeComputerIntroRequest(
                out PlaygroundStartupRequest.ComputerIntroRequest request))
        {
            AbortIntro(false);
            return;
        }

        ApplyRequest(request);
        StartIntroRoutine(false, false);
    }

    private void OnDestroy()
    {
        if (monitorController != null)
            monitorController.OSExited -= HandleOSExited;

        RestoreIntroPointerInput();
        ResetChatWindowSorting();
        RestoreClockState();

        if (instance == this)
            instance = null;
    }

    public void BeginAfterSaveLoad(bool loadSucceeded)
    {
        if (introRoutine != null)
            return;

        if (!PlaygroundStartupRequest.ConsumeComputerIntroRequest(
                out PlaygroundStartupRequest.ComputerIntroRequest request))
        {
            AbortIntro(false);
            return;
        }

        ApplyRequest(request);
        StartIntroRoutine(!loadSucceeded, true);
    }

    private void ApplyRequest(PlaygroundStartupRequest.ComputerIntroRequest request)
    {
        waitsForSaveLoad = request.WaitsForSaveLoad;
        blackHoldDuration = request.BlackHoldDuration;
        introProgram = request.IntroProgram;
        introScenario = request.IntroScenario;
        introBackgroundColor = request.BackgroundColor;
        introAppearDelay = request.AppearDelay;
        ApplyIntroBackgroundColor();
        SuppressDefaultStartupProgramIfNeeded();
    }

    private void StartIntroRoutine(bool loadFailed, bool isSaveLoad)
    {
        if (introRoutine != null)
            StopCoroutine(introRoutine);

        introRoutine = StartCoroutine(PlayIntro(loadFailed, isSaveLoad));
    }

    private void PrepareStandaloneSaveLoadBlackout()
    {
        if (!waitsForSaveLoad
            || !IsStandaloneOsScene(SceneManager.GetActiveScene())
            || standalonePresentation == null)
        {
            return;
        }

        standalonePresentation.SetEffectEnabled(true);
        standalonePresentation.TryConfigureFullscreenCanvas(
            overlayCanvas,
            BlackoutSortingOrder);
    }

    private IEnumerator PlayIntro(bool loadFailed, bool isSaveLoad)
    {
        introActive = true;
        SetOverlayVisible(true);
        SetBlackAlpha(1f);
        ResolveReferences();
        SuppressIntroPointerInput();
        SuppressDefaultStartupProgramIfNeeded();
        CaptureAndPauseClock();
        SuspendRoomInteraction();

        float readyElapsed = 0f;
        while (!HasCoreReferences() && readyElapsed < DefaultReadyTimeout)
        {
            readyElapsed += Time.unscaledDeltaTime;
            ResolveReferences();
            SuppressIntroPointerInput();
            SuppressDefaultStartupProgramIfNeeded();
            yield return null;
        }

        bool isStandaloneOs = IsStandaloneOsScene(SceneManager.GetActiveScene());
        if (!HasCoreReferences())
        {
            Debug.LogWarning(
                $"{nameof(PlaygroundComputerIntroController)} could not enter the OS. Revealing the scene without the live chat intro.",
                this);
            yield return FadeBlackOnly(GetRevealDuration(isSaveLoad, true));
            AbortIntro(true);
            yield break;
        }

        if (!isStandaloneOs)
        {
            if (!monitorController.TryEnterOSImmediate(true))
            {
                Debug.LogWarning(
                    $"{nameof(PlaygroundComputerIntroController)} could not enter the OS. Revealing the scene without the live chat intro.",
                    this);
                yield return FadeBlackOnly(GetRevealDuration(isSaveLoad, true));
                AbortIntro(true);
                yield break;
            }

            monitorController.OSExited -= HandleOSExited;
            monitorController.OSExited += HandleOSExited;
        }

        OSPowerController powerController = OSPowerController.Instance;
        if (powerController != null && powerController.IsPoweredOff)
            yield return powerController.PowerOnRoutine();

        bool presentationReady = isStandaloneOs
            ? standalonePresentation.SetEffectEnabled(true)
                && standalonePresentation.TryConfigureFullscreenCanvas(
                    overlayCanvas,
                    BlackoutSortingOrder)
            : monitorController.TryUseFullscreenPresentation()
                && monitorController.TryConfigureFullscreenCanvas(
                    overlayCanvas,
                    BlackoutSortingOrder);
        if (!presentationReady)
        {
            Debug.LogWarning(
                $"{nameof(PlaygroundComputerIntroController)} could not attach the OS intro to the fullscreen CRT presentation.",
                this);
            yield return FadeBlackOnly(GetRevealDuration(isSaveLoad, true));
            CompleteIntroPresentation();
            yield break;
        }

        if (isSaveLoad)
            yield return WaitForRestoredUiToSettle();

        if (!isSaveLoad)
        {
            if (introAppearDelay > 0f)
                yield return new WaitForSecondsRealtime(introAppearDelay);

            if (!TryPrepareLiveChatIntro())
            {
                Debug.LogWarning(
                    $"{nameof(PlaygroundComputerIntroController)} could not start the requested live ProgramChat intro.",
                    this);
                yield return FadeBlackOnly(GetRevealDuration(isSaveLoad, true));
                CompleteIntroPresentation();
                yield break;
            }

            // Let ChatScenarioSession.Start() finish its prefab-default
            // initialization before replacing it with the requested intro
            // scenario. The window stays hidden for this single frame.
            yield return null;

            if (!TryStartPreparedLiveChatScenario())
            {
                Debug.LogWarning(
                    $"{nameof(PlaygroundComputerIntroController)} could not start the prepared ProgramChat scenario.",
                    this);
                yield return FadeBlackOnly(GetRevealDuration(isSaveLoad, true));
                CompleteIntroPresentation();
                yield break;
            }

            ShowIntroChatImmediate();
            yield return new WaitForSecondsRealtime(DialogueStartedRevealDelay);
        }

        yield return WaitForConfiguredBlackHold();
        yield return FadeBlackOnly(GetRevealDuration(isSaveLoad, false));
        CompleteIntroPresentation();

        if (loadFailed)
        {
            Debug.LogWarning(
                "Save loading failed, so the fullscreen OS intro continued with the default runtime state.",
                this);
        }
    }

    private bool TryPrepareLiveChatIntro()
    {
        if (programManager == null || introProgram == null || introScenario == null)
        {
            Debug.LogWarning(
                "The ProgramChat intro requires an OSProgramDefinition and ChatScenarioSO reference.",
                this);
            return false;
        }

        programManager.CloseAllImmediately();
        introChatWindow = programManager.OpenProgram(
            introProgram,
            introProgram.AllowMultipleInstances,
            window =>
            {
                introChatWindow = window;
                window.SkipNextOpenTween();
                PrepareChatWindowPresentation();
            });
        if (introChatWindow == null)
            return false;

        introConversationController =
            introChatWindow.GetComponentInChildren<ChatConversationController>(true);
        if (introConversationController == null
            || !introConversationController.TryOpenScenarioConversation(
                introScenario,
                out introChatSession)
            || introChatSession == null)
        {
            return false;
        }

        programManager.BringToFront(introChatWindow);
        PrepareIntroChatForImmediateReveal();
        return true;
    }

    private void PrepareIntroChatForImmediateReveal()
    {
        if (introChatWindow == null || introChatCanvasGroup == null)
            return;

        introChatBaseScale = introChatWindow.transform.localScale;
        savedChatAlpha = introChatCanvasGroup.alpha;
        introChatWindow.transform.localScale = introChatBaseScale;
        introChatCanvasGroup.alpha = 0f;
        Canvas.ForceUpdateCanvases();
    }

    private void ShowIntroChatImmediate()
    {
        if (introChatWindow == null || introChatCanvasGroup == null)
            return;

        introChatWindow.transform.localScale = introChatBaseScale;
        introChatCanvasGroup.alpha = 1f;
        Canvas.ForceUpdateCanvases();
    }

    private bool TryStartPreparedLiveChatScenario()
    {
        if (introConversationController == null
            || introChatSession == null
            || !introConversationController.TryStartAndOpenScenario(
                introScenario,
                out ChatScenarioSession startedSession)
            || startedSession == null
            || startedSession != introChatSession)
        {
            return false;
        }

        introChatSession = startedSession;
        return true;
    }

    private void PrepareChatWindowPresentation()
    {
        if (introChatWindow == null)
            return;

        introChatSortingCanvas = introChatWindow.GetComponent<Canvas>();
        addedChatSortingCanvas = introChatSortingCanvas == null;
        if (introChatSortingCanvas == null)
            introChatSortingCanvas = introChatWindow.gameObject.AddComponent<Canvas>();

        savedChatOverrideSorting = introChatSortingCanvas.overrideSorting;
        savedChatSortingOrder = introChatSortingCanvas.sortingOrder;
        savedChatShaderChannels = introChatSortingCanvas.additionalShaderChannels;
        introChatSortingCanvas.overrideSorting = true;
        introChatSortingCanvas.sortingOrder = ChatSortingOrder;

        Canvas osCanvas = monitorController != null
            ? monitorController.OSCanvas
            : standalonePresentation != null
                ? standalonePresentation.TargetCanvas
                : null;
        if (osCanvas != null)
            introChatSortingCanvas.additionalShaderChannels = osCanvas.additionalShaderChannels;

        introChatRaycaster = introChatWindow.GetComponent<GraphicRaycaster>();
        addedChatRaycaster = introChatRaycaster == null;
        if (introChatRaycaster == null)
            introChatRaycaster = introChatWindow.gameObject.AddComponent<GraphicRaycaster>();

        savedChatRaycasterEnabled = introChatRaycaster.enabled;
        introChatRaycaster.enabled = false;

        introChatCanvasGroup = introChatWindow.GetComponent<CanvasGroup>();
        if (introChatCanvasGroup != null)
        {
            savedChatIgnoreParentGroups = introChatCanvasGroup.ignoreParentGroups;
            introChatCanvasGroup.ignoreParentGroups = true;
        }
    }

    private void ResetChatWindowSorting()
    {
        if (introChatCanvasGroup != null)
        {
            introChatCanvasGroup.alpha = savedChatAlpha;
            introChatCanvasGroup.ignoreParentGroups = savedChatIgnoreParentGroups;
        }

        if (introChatWindow != null)
            introChatWindow.transform.localScale = introChatBaseScale;

        if (introChatRaycaster != null)
        {
            if (addedChatRaycaster)
            {
                if (Application.isPlaying)
                    Destroy(introChatRaycaster);
                else
                    DestroyImmediate(introChatRaycaster);
            }
            else
            {
                introChatRaycaster.enabled = savedChatRaycasterEnabled;
            }
        }

        if (introChatSortingCanvas != null)
        {
            if (addedChatSortingCanvas)
            {
                if (Application.isPlaying)
                    Destroy(introChatSortingCanvas);
                else
                    DestroyImmediate(introChatSortingCanvas);
            }
            else
            {
                introChatSortingCanvas.overrideSorting = savedChatOverrideSorting;
                introChatSortingCanvas.sortingOrder = savedChatSortingOrder;
                introChatSortingCanvas.additionalShaderChannels = savedChatShaderChannels;
            }
        }

        introChatSortingCanvas = null;
        introChatRaycaster = null;
        introChatCanvasGroup = null;
        addedChatSortingCanvas = false;
        addedChatRaycaster = false;
    }

    private IEnumerator WaitForConfiguredBlackHold()
    {
        while (Time.unscaledTime - sceneLoadedAt < blackHoldDuration)
            yield return null;
    }

    private static IEnumerator WaitForRestoredUiToSettle()
    {
        yield return new WaitForSecondsRealtime(SaveLoadUiSettleDuration);
        Canvas.ForceUpdateCanvases();
        yield return new WaitForEndOfFrame();
        Canvas.ForceUpdateCanvases();
    }

    private static float GetRevealDuration(bool isSaveLoad, bool fallback)
    {
        if (isSaveLoad)
            return SaveLoadRevealDuration;

        return fallback ? FallbackRevealDuration : DefaultRevealDuration;
    }

    private IEnumerator FadeBlackOnly(float duration)
    {
        float startAlpha = blackBackground != null ? blackBackground.color.a : 1f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = duration <= 0f
                ? 1f
                : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            SetBlackAlpha(Mathf.Lerp(startAlpha, 0f, t));
            yield return null;
        }

        SetBlackAlpha(0f);
    }

    private void CompleteIntroPresentation()
    {
        bool interactionEnabled = IsStandaloneOsScene(SceneManager.GetActiveScene())
            || (monitorController != null
                && monitorController.CompleteDeferredOSInteraction());
        if (!interactionEnabled)
        {
            Debug.LogWarning(
                $"{nameof(PlaygroundComputerIntroController)} could not enable OS interaction after the reveal.",
                this);
        }

        RestoreIntroPointerInput();
        RestoreClockState();
        introActive = false;
        SetOverlayVisible(false);
        ResetChatWindowSorting();
        introRoutine = null;
    }

    private void ResolveReferences()
    {
        if (monitorController == null)
            monitorController = FindFirstObjectByType<MonitorOSInteractionController>();

        if (standalonePresentation == null)
        {
            standalonePresentation =
                FindFirstObjectByType<StandaloneOSCrtPresentation>(
                    FindObjectsInactive.Include);
        }

        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();

        if (timeController == null)
            timeController = FindFirstObjectByType<RoomDayTimeController>();

        if (roomInteractionController == null)
            roomInteractionController = FindFirstObjectByType<RoomInteractionController>();

        if (controlsHintController == null)
            controlsHintController = FindFirstObjectByType<FirstDayControlsHintController>();
    }

    private void SuppressIntroPointerInput()
    {
        if (introPointerInputSuppressed || EventSystem.current == null)
            return;

        introUIInputModule =
            EventSystem.current.currentInputModule as InputSystemUIInputModule
            ?? EventSystem.current.GetComponent<InputSystemUIInputModule>();
        if (introUIInputModule == null)
            return;

        savedPointAction = introUIInputModule.point;
        savedLeftClickAction = introUIInputModule.leftClick;
        savedRightClickAction = introUIInputModule.rightClick;
        savedMiddleClickAction = introUIInputModule.middleClick;
        savedScrollWheelAction = introUIInputModule.scrollWheel;
        introPointerInputSuppressed = true;

        introUIInputModule.point = null;
        introUIInputModule.leftClick = null;
        introUIInputModule.rightClick = null;
        introUIInputModule.middleClick = null;
        introUIInputModule.scrollWheel = null;
    }

    private void RestoreIntroPointerInput()
    {
        if (!introPointerInputSuppressed)
            return;

        if (introUIInputModule != null)
        {
            introUIInputModule.point = savedPointAction;
            introUIInputModule.leftClick = savedLeftClickAction;
            introUIInputModule.rightClick = savedRightClickAction;
            introUIInputModule.middleClick = savedMiddleClickAction;
            introUIInputModule.scrollWheel = savedScrollWheelAction;
        }

        introUIInputModule = null;
        savedPointAction = null;
        savedLeftClickAction = null;
        savedRightClickAction = null;
        savedMiddleClickAction = null;
        savedScrollWheelAction = null;
        introPointerInputSuppressed = false;
    }

    private bool HasCoreReferences()
    {
        bool hasPresentation = IsStandaloneOsScene(SceneManager.GetActiveScene())
            ? standalonePresentation != null
            : monitorController != null;
        return hasPresentation && programManager != null;
    }

    private void SuppressDefaultStartupProgramIfNeeded()
    {
        if (programManager != null && introProgram != null && introScenario != null)
            programManager.SuppressStartupPrograms();
    }

    private void CaptureAndPauseClock()
    {
        if (timeController == null || clockStateCaptured)
            return;

        clockWasRunning = timeController.IsClockRunning;
        clockStateCaptured = true;
        timeController.PauseClock();
    }

    private void RestoreClockState()
    {
        if (!clockStateCaptured)
            return;

        if (clockWasRunning && timeController != null)
            timeController.ResumeClock();

        clockStateCaptured = false;
    }

    private void SuspendRoomInteraction()
    {
        if (roomInteractionController == null || roomInteractionSuspended)
            return;

        roomInteractionController.SetSuspended(true);
        roomInteractionSuspended = true;
    }

    private void HandleOSExited()
    {
        if (roomInteractionSuspended && roomInteractionController != null)
            roomInteractionController.SetSuspended(false);

        roomInteractionSuspended = false;

        if (controlsHintController != null)
            controlsHintController.ShowNow();
    }

    private void AbortIntro(bool restoreRoomInteraction)
    {
        RestoreIntroPointerInput();
        RestoreClockState();
        ResetChatWindowSorting();

        if (restoreRoomInteraction
            && roomInteractionSuspended
            && roomInteractionController != null)
        {
            roomInteractionController.SetSuspended(false);
        }

        if (restoreRoomInteraction)
            roomInteractionSuspended = false;

        introActive = false;
        SetOverlayVisible(false);
        introRoutine = null;
    }

    private void CreateOverlay()
    {
        GameObject canvasObject = new GameObject(
            "ComputerIntroCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);

        overlayCanvas = canvasObject.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = BlackoutSortingOrder;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(overlayCanvas);

        overlayCanvasGroup = canvasObject.GetComponent<CanvasGroup>();
        overlayCanvasGroup.alpha = 1f;
        overlayCanvasGroup.interactable = true;
        overlayCanvasGroup.blocksRaycasts = true;

        GameObject backgroundObject = new GameObject(
            "BlackBackground",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        backgroundObject.transform.SetParent(canvasObject.transform, false);
        blackBackground = backgroundObject.GetComponent<Image>();
        blackBackground.color = introBackgroundColor;
        SetBlackAlpha(1f);
        blackBackground.raycastTarget = true;
        StretchToParent(blackBackground.rectTransform);
    }

    private void ApplyIntroBackgroundColor()
    {
        if (blackBackground == null)
            return;

        float currentAlpha = blackBackground.color.a;
        Color color = introBackgroundColor;
        color.a = currentAlpha;
        blackBackground.color = color;
    }

    private static void StretchToParent(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
    }

    private void SetOverlayVisible(bool visible)
    {
        if (overlayCanvas != null)
            overlayCanvas.gameObject.SetActive(visible);

        if (overlayCanvasGroup == null)
            return;

        overlayCanvasGroup.alpha = visible ? 1f : 0f;
        overlayCanvasGroup.interactable = visible;
        overlayCanvasGroup.blocksRaycasts = visible;
    }

    private void SetBlackAlpha(float alpha)
    {
        if (blackBackground == null)
            return;

        Color color = blackBackground.color;
        color.a = Mathf.Clamp01(alpha);
        blackBackground.color = color;
    }
}
