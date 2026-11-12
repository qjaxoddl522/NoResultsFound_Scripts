using System.Collections;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

public sealed class TitleMenuController : MonoBehaviour
{
    [Header("Scene")]
    [SerializeField] private string introSceneName = "IntroNewsScene";
    [SerializeField] private string gameSceneName = "OS";

    [Header("Buttons")]
    [SerializeField] private Button startButton;
    [SerializeField] private Button quitButton;

    [Header("Main Menu Button Text Style")]
    [Tooltip("Font used by every button below MainButtons.")]
    [SerializeField] private TMP_FontAsset mainMenuButtonFont;
    [Tooltip("Normal color for every button below MainButtons. The A channel controls normal opacity.")]
    [SerializeField] private Color mainMenuButtonNormalTextColor =
        new Color(1f, 1f, 1f, 200f / 255f);
    [Tooltip("Hover color for every button below MainButtons. The A channel controls hover opacity.")]
    [SerializeField] private Color mainMenuButtonHoverTextColor = Color.white;
    [Tooltip("Scale multiplier used by title-scene buttons while hovered.")]
    [SerializeField, Min(1f)] private float titleButtonHoverScale = 1.035f;

    [Header("Settings")]
    [SerializeField] private TitleSettingsMenuController settingsMenuController;
    [SerializeField] private Button resetDataButton;
    [SerializeField, Min(0f)] private float resetCompleteMessageDuration = 1f;

    [Header("Audio")]
    [SerializeField] private GameObject soundEssentialsPrefab;
    [SerializeField, Min(0f)] private float titleBgmFadeInDuration = 1.5f;
    [SerializeField, Min(0f)] private float titleBgmFadeOutDuration = 1.5f;

    [Header("Confirmation")]
    [SerializeField] private InGamePauseMenuController newGameConfirmationPrefab;

    [Header("Transition")]
    [SerializeField] private CanvasGroup fadeCanvasGroup;
    [SerializeField] private float fadeDuration = 1.1f;
    [SerializeField, Min(0f), Tooltip("게임 씬 로드 후 Zmail 등장 전까지 검정 화면을 유지하는 최소 시간")]
    private float computerIntroBlackHoldDuration = 0.2f;
    [SerializeField] private TitleExitTransitionController exitTransitionController;
    [SerializeField] private Transform mainMenuTransitionScope;

    [Header("CRT Presentation")]
    [SerializeField] private StandaloneOSCrtPresentation crtPresentation;

    private Coroutine transitionRoutine;
    private InGamePauseMenuController newGameConfirmationInstance;
    private bool isTransitioning;
    private bool titleBgmFadeOutStarted;

    private void Awake()
    {
        EnsureTitleAudioRuntime();
        ResolveSettingsMenuController();
        ResolveExitTransitionController();
        ResolveMainMenuTransitionScope();
        ApplyConfiguredTitleTextStyle();
        ResolveCrtPresentation();
        ValidateReferences();
        SetFadeAlpha(0f);
        WireButtons();
        DisableGameplayControls();
        EnsureCursorVisible();
    }

    private void Start()
    {
        StartTitleBgm();
    }

    private void Update()
    {
        if (!Application.isPlaying)
            return;

        EnsureCursorVisible();
    }

    public void StartGame()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (isTransitioning)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(gameSceneName))
        {
            Debug.LogWarning($"{nameof(TitleMenuController)} has no game scene name.", this);
            return;
        }

        if (GameSaveService.HasAutosave())
        {
            ShowNewGameConfirmation();
            return;
        }

        BeginNewGame();
    }

    private void BeginNewGame()
    {
        if (isTransitioning)
            return;

        transitionRoutine = StartCoroutine(StartGameSequence(
            false,
            startButton != null ? startButton.transform as RectTransform : null,
            ResolveMainMenuTransitionScope()));
    }

    private void ShowNewGameConfirmation()
    {
        if (newGameConfirmationPrefab == null)
        {
            Debug.LogWarning(
                $"{nameof(TitleMenuController)} has no new game confirmation prefab. " +
                "New game was not started to protect the existing save data.",
                this);
            return;
        }

        EnsureConfirmationInstance("TitleNewGameConfirmation");
        newGameConfirmationInstance.OpenNewGameConfirmation(BeginNewGame);
    }

    public void StartGameFromAutosave()
    {
        StartGameFromAutosave(null, null);
    }

    public void StartGameFromAutosave(SaveDataItem selectedItem, Transform transitionScope)
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (isTransitioning)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(gameSceneName))
        {
            Debug.LogWarning($"{nameof(TitleMenuController)} has no game scene name.", this);
            return;
        }

        RectTransform selectedTarget = selectedItem != null
            ? selectedItem.transform as RectTransform
            : null;
        string savePath = selectedItem != null ? selectedItem.SavePath : string.Empty;
        transitionRoutine = StartCoroutine(
            StartGameSequence(true, selectedTarget, transitionScope, savePath));
    }

    public void QuitGame()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (isTransitioning)
        {
            return;
        }

        transitionRoutine = StartCoroutine(QuitGameSequence(
            quitButton != null ? quitButton.transform as RectTransform : null,
            ResolveMainMenuTransitionScope()));
    }

    public void OpenSettings()
    {
        if (!Application.isPlaying || isTransitioning)
        {
            return;
        }

        ResolveSettingsMenuController();
        if (settingsMenuController != null)
            settingsMenuController.OpenSettings();
    }

    public void RequestDataReset()
    {
        if (!Application.isPlaying || isTransitioning)
            return;

        if (newGameConfirmationPrefab == null)
        {
            Debug.LogWarning(
                $"{nameof(TitleMenuController)} has no confirmation prefab. "
                + "Local data was not reset to protect against an accidental deletion.",
                this);
            return;
        }

        EnsureConfirmationInstance("TitleDataResetConfirmation");
        newGameConfirmationInstance?.OpenDataResetConfirmation(ResetLocalPlayerData);
    }

    private void ResetLocalPlayerData()
    {
        bool succeeded = LocalPlayerDataResetService.ResetAllLocalData();
        if (resetDataButton != null)
            resetDataButton.interactable = false;

        if (newGameConfirmationInstance != null)
        {
            newGameConfirmationInstance.OpenDataResetResult(
                succeeded,
                succeeded ? ReloadTitleAfterDataReset : RestoreDataResetButton,
                resetCompleteMessageDuration);
            return;
        }

        if (succeeded)
            ReloadTitleAfterDataReset();
        else
            RestoreDataResetButton();
    }

    private void ReloadTitleAfterDataReset()
    {
        if (transitionRoutine != null)
            StopCoroutine(transitionRoutine);

        transitionRoutine = StartCoroutine(RestartFromSplashAfterDataReset());
    }

    private IEnumerator RestartFromSplashAfterDataReset()
    {
        isTransitioning = true;
        SetButtonsInteractable(false);

        yield return FadeTitleToBlack();

        SplashScreen.Begin();
        while (!SplashScreen.isFinished)
        {
            SplashScreen.Draw();
            yield return null;
        }

        transitionRoutine = null;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void RestoreDataResetButton()
    {
        if (resetDataButton != null)
            resetDataButton.interactable = true;
    }

    private void OnDisable()
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        if (exitTransitionController != null)
            exitTransitionController.ResetImmediate();

        isTransitioning = false;
    }

    private IEnumerator StartGameSequence(
        bool loadAutosave,
        RectTransform selectedTarget,
        Transform transitionScope,
        string savePath = "")
    {
        isTransitioning = true;
        if (!loadAutosave)
            PlayExitTransition(selectedTarget, transitionScope);
        SetButtonsInteractable(false);

        yield return FadeTitleToBlack();

        if (loadAutosave)
        {
            PlaygroundStartupRequest.RequestLoadSaveData(savePath);
        }
        else
        {
            GamePlaytimeRuntime.StartNewGame();
            TruthProgressRuntime.ResetForNewGame();
            ResetNewGameRuntimeState();
            IntroSceneController.PrepareForNewGame(
                computerIntroBlackHoldDuration);
        }

        EnsureGameplayCursorLocked();
        string targetSceneName = loadAutosave ? gameSceneName : introSceneName;
        if (string.IsNullOrWhiteSpace(targetSceneName))
            targetSceneName = gameSceneName;

        SceneManager.LoadScene(targetSceneName);
    }

    private static void ResetNewGameRuntimeState()
    {
        RansomwareRuntime.ResetForNewGame();
        WebRuntime.ClearAll();
        ChatRuntime.ClearAll();
        EmailSessionState.Clear();
        DeliveryInventoryRuntime.Clear();
        ChatScenarioStartBus.ClearPendingRequests();
        OSDownloadRuntime.Clear();
        OSFolderUnlockState.Clear();
        TodoRuntime.ImportSnapshot(new TodoRuntimeSnapshot());
        EvidenceBoardRuntime.ImportSnapshot(new EvidenceBoardRuntimeSnapshot());
        DodgeGameRuntime.ResetForNewGame();
        MusicPlayerRuntime.ResetForNewGame();
    }

    private IEnumerator QuitGameSequence(RectTransform selectedTarget, Transform transitionScope)
    {
        isTransitioning = true;
        PlayExitTransition(selectedTarget, transitionScope);
        SetButtonsInteractable(false);

        yield return FadeTitleToBlack();

#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void WireButtons()
    {
        if (startButton != null)
        {
            startButton.onClick.RemoveListener(StartGame);
            startButton.onClick.AddListener(StartGame);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveListener(QuitGame);
            quitButton.onClick.AddListener(QuitGame);
        }

        ResolveDataResetButton();
        if (resetDataButton != null)
        {
            resetDataButton.onClick.RemoveListener(RequestDataReset);
            resetDataButton.onClick.AddListener(RequestDataReset);
        }
    }

    private void ResolveDataResetButton()
    {
        if (resetDataButton != null)
            return;

        Transform titleCanvas = FindDescendant(transform, "TitleMenuCanvas");
        Transform resetTransform = FindDescendant(titleCanvas, "ResetButton");
        resetDataButton = resetTransform != null
            ? resetTransform.GetComponent<Button>()
            : null;
    }

    private void EnsureConfirmationInstance(string instanceName)
    {
        if (newGameConfirmationInstance != null)
            return;

        newGameConfirmationInstance = Instantiate(newGameConfirmationPrefab);
        newGameConfirmationInstance.name = instanceName;
        RegisterConfirmationCanvasWithCrt();
    }

    private IEnumerator FadeTitleToBlack()
    {
        BeginTitleBgmFadeOut();

        if (fadeCanvasGroup == null)
        {
            SoundManager.Instance?.StopBgm();
            yield break;
        }

        float startAlpha = fadeCanvasGroup.alpha;
        float duration = Mathf.Max(0f, fadeDuration);
        if (duration <= 0f)
        {
            SetFadeAlpha(1f);
            SoundManager.Instance?.StopBgm();
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            SetFadeAlpha(Mathf.Lerp(startAlpha, 1f, t));
            yield return null;
        }

        SetFadeAlpha(1f);
    }

    private void EnsureTitleAudioRuntime()
    {
        if (SoundManager.Instance == null && soundEssentialsPrefab != null)
            Instantiate(soundEssentialsPrefab);
    }

    private void StartTitleBgm()
    {
        titleBgmFadeOutStarted = false;
        SoundManager.Instance?.PlayBgmWithFade(
            SoundIds.BgmTitle,
            titleBgmFadeInDuration,
            loop: true);
    }

    private void BeginTitleBgmFadeOut()
    {
        if (titleBgmFadeOutStarted)
            return;

        titleBgmFadeOutStarted = true;
        SoundManager.Instance?.FadeOutBgm(titleBgmFadeOutDuration);
    }

    private void ValidateReferences()
    {
        if (startButton == null)
            Debug.LogWarning($"{nameof(TitleMenuController)} has no startButton reference.", this);

        if (quitButton == null)
            Debug.LogWarning($"{nameof(TitleMenuController)} has no quitButton reference.", this);

        if (fadeCanvasGroup == null)
            Debug.LogWarning($"{nameof(TitleMenuController)} has no fadeCanvasGroup reference. Title transitions will skip fading.", this);

        if (newGameConfirmationPrefab == null)
            Debug.LogWarning($"{nameof(TitleMenuController)} has no newGameConfirmationPrefab reference.", this);
    }

    private void ResolveSettingsMenuController()
    {
        if (settingsMenuController != null)
            return;

        settingsMenuController = GetComponent<TitleSettingsMenuController>();
        if (settingsMenuController == null)
            settingsMenuController = gameObject.AddComponent<TitleSettingsMenuController>();
    }

    private void ResolveExitTransitionController()
    {
        if (exitTransitionController != null)
            return;

        exitTransitionController = GetComponent<TitleExitTransitionController>();
        if (exitTransitionController == null)
            exitTransitionController = gameObject.AddComponent<TitleExitTransitionController>();
    }

    private void ResolveCrtPresentation()
    {
        if (crtPresentation != null)
            return;

        crtPresentation = GetComponent<StandaloneOSCrtPresentation>();
        if (crtPresentation == null)
        {
            crtPresentation = FindFirstObjectByType<StandaloneOSCrtPresentation>(
                FindObjectsInactive.Include);
        }
    }

    private void RegisterConfirmationCanvasWithCrt()
    {
        if (newGameConfirmationInstance == null)
            return;

        ResolveCrtPresentation();
        if (crtPresentation == null)
            return;

        Canvas confirmationCanvas =
            newGameConfirmationInstance.GetComponentInChildren<Canvas>(true);
        if (confirmationCanvas == null)
            return;

        ApplyFontToTextHierarchy(confirmationCanvas.transform);
        ApplyHoverScaleStyle(confirmationCanvas.transform);
        crtPresentation.TryConfigureFullscreenCanvas(
            confirmationCanvas,
            confirmationCanvas.sortingOrder);
    }

    private Transform ResolveMainMenuTransitionScope()
    {
        if (mainMenuTransitionScope != null)
            return mainMenuTransitionScope;

        Button referenceButton = startButton != null ? startButton : quitButton;
        if (referenceButton == null)
            return null;

        CanvasGroup closestGroup = referenceButton.GetComponentInParent<CanvasGroup>();
        mainMenuTransitionScope = closestGroup != null
            ? closestGroup.transform
            : referenceButton.transform.parent;
        return mainMenuTransitionScope;
    }

    private void ApplyConfiguredTitleTextStyle()
    {
        ApplyMainMenuButtonTextStyle();
        ApplySettingsTextStyle();
        ApplyTitleHoverScaleStyle();
    }

    private void ApplyMainMenuButtonTextStyle()
    {
        Transform menuScope = ResolveMainMenuTransitionScope();
        Transform mainButtons = FindDescendant(menuScope, "MainButtons");
        if (mainButtons == null)
            return;

        TitleButtonTextHoverFade[] hoverVisuals =
            mainButtons.GetComponentsInChildren<TitleButtonTextHoverFade>(true);
        for (int i = 0; i < hoverVisuals.Length; i++)
        {
            TitleButtonTextHoverFade hoverVisual = hoverVisuals[i];
            if (hoverVisual != null)
            {
                TMP_Text buttonText = hoverVisual.GetComponentInChildren<TMP_Text>(true);
                if (buttonText != null && mainMenuButtonFont != null)
                    buttonText.font = mainMenuButtonFont;

                hoverVisual.ApplyTextColors(
                    mainMenuButtonNormalTextColor,
                    mainMenuButtonHoverTextColor);
            }
        }
    }

    private void ApplySettingsTextStyle()
    {
        Transform menuScope = ResolveMainMenuTransitionScope();
        Canvas titleCanvas = menuScope != null
            ? menuScope.GetComponentInParent<Canvas>()
            : null;
        Transform searchRoot = titleCanvas != null
            ? titleCanvas.transform
            : menuScope != null ? menuScope.root : null;
        Transform settingsRoot = FindDescendant(searchRoot, "TitleSettingsView");
        if (settingsRoot == null)
            return;

        TMP_Text[] settingsTexts = settingsRoot.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < settingsTexts.Length; i++)
        {
            TMP_Text settingsText = settingsTexts[i];
            if (settingsText == null)
                continue;

            if (mainMenuButtonFont != null)
                settingsText.font = mainMenuButtonFont;

            settingsText.color = mainMenuButtonNormalTextColor;
        }

        TitleButtonTextHoverFade[] hoverVisuals =
            settingsRoot.GetComponentsInChildren<TitleButtonTextHoverFade>(true);
        for (int i = 0; i < hoverVisuals.Length; i++)
        {
            TitleButtonTextHoverFade hoverVisual = hoverVisuals[i];
            if (hoverVisual != null)
            {
                hoverVisual.ApplyTextColors(
                    mainMenuButtonNormalTextColor,
                    mainMenuButtonHoverTextColor);
            }
        }

        ApplySettingsControlColors(settingsRoot);
    }

    private void ApplySettingsControlColors(Transform settingsRoot)
    {
        if (settingsRoot == null)
            return;

        Color activeColor = mainMenuButtonHoverTextColor;
        Color inactiveColor = mainMenuButtonNormalTextColor;
        inactiveColor.a = Mathf.Clamp01(inactiveColor.a * 0.55f);

        Slider[] sliders = settingsRoot.GetComponentsInChildren<Slider>(true);
        for (int i = 0; i < sliders.Length; i++)
        {
            Slider slider = sliders[i];
            if (slider == null)
                continue;

            SetGraphicColor(slider.fillRect, activeColor);
            SetGraphicColor(slider.handleRect, activeColor);

            Transform track = FindDescendant(slider.transform, "Track");
            SetGraphicColor(track, inactiveColor);
        }

        Toggle[] toggles = settingsRoot.GetComponentsInChildren<Toggle>(true);
        for (int i = 0; i < toggles.Length; i++)
        {
            Toggle toggle = toggles[i];
            if (toggle == null)
                continue;

            if (toggle.targetGraphic != null)
                toggle.targetGraphic.color = inactiveColor;

            if (toggle.graphic != null)
                toggle.graphic.color = activeColor;
        }
    }

    private static void SetGraphicColor(Transform target, Color color)
    {
        if (target == null)
            return;

        Graphic graphic = target.GetComponent<Graphic>();
        if (graphic != null)
            graphic.color = color;
    }

    private void ApplyTitleHoverScaleStyle()
    {
        Transform menuScope = ResolveMainMenuTransitionScope();
        Canvas titleCanvas = menuScope != null
            ? menuScope.GetComponentInParent<Canvas>()
            : null;
        Transform scope = titleCanvas != null
            ? titleCanvas.transform
            : menuScope;
        ApplyHoverScaleStyle(scope);
    }

    private void ApplyHoverScaleStyle(Transform scope)
    {
        if (scope == null)
            return;

        TitleButtonTextHoverFade[] hoverVisuals =
            scope.GetComponentsInChildren<TitleButtonTextHoverFade>(true);
        for (int i = 0; i < hoverVisuals.Length; i++)
        {
            hoverVisuals[i]?.ApplyScaleStyle(titleButtonHoverScale);
        }
    }

    private void ApplyFontToTextHierarchy(Transform scope)
    {
        if (scope == null || mainMenuButtonFont == null)
            return;

        TMP_Text[] texts = scope.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null)
                texts[i].font = mainMenuButtonFont;
        }
    }

    private static Transform FindDescendant(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDescendant(root.GetChild(i), childName);
            if (found != null)
                return found;
        }

        return null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        ApplyConfiguredTitleTextStyle();
    }
#endif

    private void PlayExitTransition(RectTransform selectedTarget, Transform transitionScope)
    {
        ResolveExitTransitionController();
        if (exitTransitionController != null && selectedTarget != null && transitionScope != null)
            exitTransitionController.TryPlay(selectedTarget, transitionScope);
    }

    private void SetFadeAlpha(float alpha)
    {
        if (fadeCanvasGroup == null)
        {
            return;
        }

        fadeCanvasGroup.alpha = Mathf.Clamp01(alpha);
        fadeCanvasGroup.interactable = false;
        fadeCanvasGroup.blocksRaycasts = isTransitioning || fadeCanvasGroup.alpha > 0.001f;
    }

    private void SetButtonsInteractable(bool interactable)
    {
        if (startButton != null)
        {
            startButton.interactable = interactable;
        }

        if (quitButton != null)
        {
            quitButton.interactable = interactable;
        }
    }

    private void DisableGameplayControls()
    {
        FirstPersonController[] firstPersonControllers = FindObjectsByType<FirstPersonController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < firstPersonControllers.Length; i++)
            firstPersonControllers[i].enabled = false;

        StarterAssetsInputs[] starterInputs = FindObjectsByType<StarterAssetsInputs>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < starterInputs.Length; i++)
        {
            starterInputs[i].MoveInput(Vector2.zero);
            starterInputs[i].LookInput(Vector2.zero);
            starterInputs[i].JumpInput(false);
            starterInputs[i].SprintInput(false);
            starterInputs[i].CrouchInput(false);
            starterInputs[i].cursorInputForLook = false;
            starterInputs[i].cursorLocked = false;
            starterInputs[i].enabled = false;
        }

        PlayerInput[] playerInputs = FindObjectsByType<PlayerInput>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < playerInputs.Length; i++)
            playerInputs[i].enabled = false;

        RoomInteractionController[] interactionControllers = FindObjectsByType<RoomInteractionController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < interactionControllers.Length; i++)
            interactionControllers[i].SetSuspended(true);
    }

    private static void EnsureCursorVisible()
    {
        if (OSCursorController.HasActiveVirtualCursor)
            return;

        Cursor.lockState = OSCursorController.UnlockedCursorLockMode;
        Cursor.visible = true;
    }

    private static void EnsureGameplayCursorLocked()
    {
        OSCursorController.HideActive();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

}
