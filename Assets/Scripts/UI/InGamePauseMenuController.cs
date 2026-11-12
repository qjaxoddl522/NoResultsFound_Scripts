using System;
using System.Collections;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

[DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
public sealed class InGamePauseMenuController : MonoBehaviour
{
    private const string PlaygroundSceneName = "Playground";
    private const string StandaloneOsSceneName = "OS";
    private const string FinaleSceneName = "Finale_Legacy";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSceneActivation()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneActivation()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode _)
    {
        InGamePauseMenuController[] menus = FindObjectsByType<InGamePauseMenuController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < menus.Length; i++)
        {
            InGamePauseMenuController menu = menus[i];
            if (menu == null
                || menu.gameObject.scene != scene
                || menu.gameObject.activeSelf)
            {
                continue;
            }

            menu.gameObject.SetActive(true);
        }
    }

    private static readonly Guid TitleTableGuid =
        new Guid("d3f1b6a4c8e2497fa021bd6ce0e6a901");

    private enum PauseView
    {
        Main,
        Settings,
        Confirmation
    }

    private enum PendingAction
    {
        None,
        ReturnToTitle,
        Quit,
        StartNewGame,
        ResetData,
        ResetDataCompleted,
        ResetDataFailed
    }

    [Header("Presentation")]
    [SerializeField] private CanvasGroup presentationGroup;
    [SerializeField] private Image dimBackground;
    [SerializeField, Range(0f, 1f)] private float dimAlpha = 0.72f;
    [SerializeField] private CanvasGroup exitFadeGroup;

    [Header("Main View")]
    [SerializeField] private CanvasGroup mainGroup;
    [SerializeField] private RectTransform mainRect;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button saveButton;
    [SerializeField] private Button loadButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button returnToTitleButton;
    [SerializeField] private Button quitButton;

    [Header("Settings View")]
    [SerializeField] private CanvasGroup settingsGroup;
    [SerializeField] private RectTransform settingsRect;
    [SerializeField] private SettingsWindowController settingsWindow;
    [SerializeField] private Button settingsBackButton;

    [Header("Confirmation View")]
    [SerializeField] private CanvasGroup confirmationGroup;
    [SerializeField] private RectTransform confirmationRect;
    [SerializeField] private TMP_Text confirmationText;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button cancelButton;

    [Header("Transition")]
    [SerializeField, Min(0.01f)] private float transitionDuration = 0.38f;
    [SerializeField, Min(0.01f)] private float overlayFadeDuration = 0.24f;
    [SerializeField, Min(0.01f)] private float exitFadeDuration = 1.1f;
    [SerializeField] private float slideDistance = 20f;
    [SerializeField] private AnimationCurve transitionCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(1f, 1f, 0f, 0f));

    [Header("Pause")]
    [SerializeField, Range(0f, 1f)] private float pauseBgmMultiplier = 0.35f;
    [SerializeField] private string titleSceneName = "TitleScene";

    [Header("Editor Preview")]
    [Tooltip("Select which pause-menu page is visible while editing the prefab or Playground scene.")]
    [SerializeField] private PauseView editorPreviewView = PauseView.Main;

    private readonly GameplayPauseLock gameplayPauseLock = new GameplayPauseLock();
    private Coroutine transitionRoutine;
    private PauseView currentView = PauseView.Main;
    private PendingAction pendingAction;
    private Action standaloneConfirmationAccepted;
    private Action standaloneMessageClosed;
    private float standaloneMessageDuration;
    private bool isStandaloneConfirmation;
    private bool isStandaloneSettings;
    private bool isOpen;
    private bool isTransitioning;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(GetComponentInParent<Canvas>());
        ApplyDimAlpha();
        if (saveButton != null)
            saveButton.interactable = false;
        if (loadButton != null)
            loadButton.interactable = false;
        SetClosedImmediate();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        ForceCloseImmediate();
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        ForceCloseImmediate();
    }

    private void OnValidate()
    {
        dimAlpha = Mathf.Clamp01(dimAlpha);
        pauseBgmMultiplier = Mathf.Clamp01(pauseBgmMultiplier);
        ApplyDimAlpha();

        if (!Application.isPlaying)
            ApplyEditorPreview();
    }

    private void LateUpdate()
    {
        if (gameplayPauseLock.IsActive)
            gameplayPauseLock.ForceCursorVisible();

        if (PlaygroundComputerIntroController.IsIntroActive)
            return;

        if (!Input.GetKeyDown(KeyCode.Escape) || isTransitioning)
            return;

        if (!isOpen)
        {
            if (GameplayModalEscapeGate.ShouldBlockToggle(KeyCode.Escape)
                || (SceneManager.GetActiveScene().name != FinaleSceneName && ShouldIgnoreOpenKey()))
            {
                return;
            }

            Open();
            return;
        }

        switch (currentView)
        {
            case PauseView.Settings:
                CloseSettings();
                break;
            case PauseView.Confirmation:
                CancelConfirmation();
                break;
            default:
                Resume();
                break;
        }
    }

    public void Open()
    {
        if (PlaygroundComputerIntroController.IsIntroActive
            || isOpen
            || isTransitioning)
            return;

        if (!CanOpenInActiveScene())
            return;

        StopTransition();
        isOpen = true;
        isTransitioning = true;
        pendingAction = PendingAction.None;
        currentView = PauseView.Main;

        gameplayPauseLock.Apply(pauseBgmMultiplier);
        SetViewImmediate(PauseView.Main);
        SetPresentationInteraction(false);
        presentationGroup.alpha = 0f;
        transitionRoutine = StartCoroutine(OpenRoutine());
    }

    public void OpenNewGameConfirmation(Action onAccepted)
    {
        OpenStandaloneConfirmation(PendingAction.StartNewGame, onAccepted);
    }

    public void OpenDataResetConfirmation(Action onAccepted)
    {
        OpenStandaloneConfirmation(PendingAction.ResetData, onAccepted);
    }

    public void OpenDataResetResult(bool succeeded, Action onClosed, float displayDuration = 1f)
    {
        if (!Application.isPlaying || isOpen || isTransitioning)
            return;

        StopTransition();
        standaloneMessageClosed = onClosed;
        standaloneMessageDuration = Mathf.Max(0f, displayDuration);
        isStandaloneConfirmation = true;
        isOpen = true;
        isTransitioning = true;
        pendingAction = succeeded
            ? PendingAction.ResetDataCompleted
            : PendingAction.ResetDataFailed;
        currentView = PauseView.Confirmation;

        ResetButtonVisuals(confirmationGroup);
        RefreshConfirmationPresentation();
        SetViewImmediate(PauseView.Confirmation);
        SetPresentationInteraction(false);
        presentationGroup.alpha = 0f;
        transitionRoutine = StartCoroutine(OpenRoutine());
    }

    private void OpenStandaloneConfirmation(PendingAction action, Action onAccepted)
    {
        if (!Application.isPlaying || onAccepted == null || isOpen || isTransitioning)
            return;

        StopTransition();
        standaloneConfirmationAccepted = onAccepted;
        isStandaloneConfirmation = true;
        isOpen = true;
        isTransitioning = true;
        pendingAction = action;
        currentView = PauseView.Confirmation;

        ResetButtonVisuals(confirmationGroup);
        RefreshConfirmationPresentation();
        SetViewImmediate(PauseView.Confirmation);
        SetPresentationInteraction(false);
        presentationGroup.alpha = 0f;
        transitionRoutine = StartCoroutine(OpenRoutine());
    }

    public void Resume()
    {
        if (!isOpen || isTransitioning || currentView != PauseView.Main)
            return;

        StopTransition();
        isTransitioning = true;
        SetPresentationInteraction(false);
        transitionRoutine = StartCoroutine(ResumeRoutine());
    }

    public void OpenSettings()
    {
        if (!CanChangeFromMain())
            return;

        settingsWindow?.BeginEditing();
        BeginViewTransition(PauseView.Settings);
    }

    public void OpenSettingsFromExternalAction()
    {
        if (PlaygroundComputerIntroController.IsIntroActive)
            return;

        if (isOpen && !isTransitioning && currentView == PauseView.Settings)
            return;

        if (SceneManager.GetActiveScene().name == StandaloneOsSceneName)
        {
            OpenStandaloneSettings();
            return;
        }

        if (!isOpen && !CanOpenInActiveScene())
            return;

        StopTransition();

        if (!isOpen)
        {
            isOpen = true;
            gameplayPauseLock.Apply(pauseBgmMultiplier);
        }

        isTransitioning = false;
        pendingAction = PendingAction.None;
        settingsWindow?.BeginEditing();
        SetViewImmediate(PauseView.Settings);
        presentationGroup.alpha = 1f;
        SetPresentationInteraction(true);
        SelectFirstControl(PauseView.Settings);
    }

    public void CloseSettings()
    {
        if (!isOpen || isTransitioning || currentView != PauseView.Settings)
            return;

        settingsWindow?.Close();

        if (isStandaloneSettings)
        {
            BeginStandaloneClose(null);
            return;
        }

        BeginViewTransition(PauseView.Main);
    }

    public void RequestTitle()
    {
        if (!CanChangeFromMain())
            return;

        pendingAction = PendingAction.ReturnToTitle;
        RefreshConfirmationText();
        BeginViewTransition(PauseView.Confirmation);
    }

    public void RequestQuit()
    {
        if (!CanChangeFromMain())
            return;

        pendingAction = PendingAction.Quit;
        RefreshConfirmationText();
        BeginViewTransition(PauseView.Confirmation);
    }

    public void CancelConfirmation()
    {
        if (!isOpen || isTransitioning || currentView != PauseView.Confirmation)
            return;

        if (isStandaloneConfirmation)
        {
            BeginStandaloneClose(null);
            return;
        }

        pendingAction = PendingAction.None;
        BeginViewTransition(PauseView.Main);
    }

    public void ConfirmPendingAction()
    {
        if (!isOpen || isTransitioning || currentView != PauseView.Confirmation ||
            pendingAction == PendingAction.None)
        {
            return;
        }

        if (pendingAction == PendingAction.StartNewGame
            || pendingAction == PendingAction.ResetData)
        {
            BeginStandaloneClose(standaloneConfirmationAccepted);
            return;
        }

        if (!GameSaveService.SaveAutosave())
        {
            Debug.LogWarning(
                $"{pendingAction} was cancelled because the current progress could not be saved.",
                this);
            return;
        }

        StopTransition();
        isTransitioning = true;
        SetAllViewInteraction(false);
        transitionRoutine = StartCoroutine(ExitRoutine(pendingAction));
    }

    public void ForceCloseImmediate()
    {
        StopTransition();

        if (isOpen && currentView == PauseView.Settings)
            settingsWindow?.Close();

        isOpen = false;
        isTransitioning = false;
        currentView = PauseView.Main;
        pendingAction = PendingAction.None;
        standaloneConfirmationAccepted = null;
        standaloneMessageClosed = null;
        standaloneMessageDuration = 0f;
        isStandaloneConfirmation = false;
        isStandaloneSettings = false;
        gameplayPauseLock.Release();
        SetClosedImmediate();
        ClearSelectionIfInside();
    }

    private IEnumerator OpenRoutine()
    {
        float duration = Mathf.Max(0.01f, overlayFadeDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            presentationGroup.alpha = EvaluateCurve(elapsed / duration);
            yield return null;
        }

        presentationGroup.alpha = 1f;

        if (pendingAction == PendingAction.ResetDataCompleted
            || pendingAction == PendingAction.ResetDataFailed)
        {
            SetPresentationInteraction(false);
            yield return new WaitForSecondsRealtime(standaloneMessageDuration);

            float closeElapsed = 0f;
            while (closeElapsed < duration)
            {
                closeElapsed += Time.unscaledDeltaTime;
                float t = EvaluateCurve(closeElapsed / duration);
                presentationGroup.alpha = 1f - t;
                yield return null;
            }

            Action onClosed = standaloneMessageClosed;
            presentationGroup.alpha = 0f;
            isOpen = false;
            isTransitioning = false;
            pendingAction = PendingAction.None;
            standaloneConfirmationAccepted = null;
            standaloneMessageClosed = null;
            standaloneMessageDuration = 0f;
            isStandaloneConfirmation = false;
            transitionRoutine = null;
            ClearSelectionIfInside();
            onClosed?.Invoke();
            yield break;
        }

        SetPresentationInteraction(true);
        isTransitioning = false;
        transitionRoutine = null;
        SelectFirstControl(currentView);
    }

    private void OpenStandaloneSettings()
    {
        if (!Application.isPlaying || isOpen || isTransitioning)
            return;

        StopTransition();
        isStandaloneSettings = true;
        isOpen = true;
        isTransitioning = true;
        pendingAction = PendingAction.None;
        currentView = PauseView.Settings;

        settingsWindow?.BeginEditing();
        SetViewImmediate(PauseView.Settings);
        SetPresentationInteraction(false);
        presentationGroup.alpha = 0f;
        transitionRoutine = StartCoroutine(OpenRoutine());
    }

    private void BeginStandaloneClose(Action onClosed)
    {
        StopTransition();
        isTransitioning = true;
        ResetButtonVisuals(confirmationGroup);
        SetPresentationInteraction(false);
        transitionRoutine = StartCoroutine(StandaloneCloseRoutine(onClosed));
    }

    private IEnumerator StandaloneCloseRoutine(Action onClosed)
    {
        float duration = Mathf.Max(0.01f, overlayFadeDuration);
        float startAlpha = presentationGroup.alpha;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = EvaluateCurve(elapsed / duration);
            presentationGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
            yield return null;
        }

        presentationGroup.alpha = 0f;
        isOpen = false;
        isTransitioning = false;
        pendingAction = PendingAction.None;
        standaloneConfirmationAccepted = null;
        standaloneMessageClosed = null;
        standaloneMessageDuration = 0f;
        isStandaloneConfirmation = false;
        isStandaloneSettings = false;
        transitionRoutine = null;
        ClearSelectionIfInside();
        onClosed?.Invoke();
    }

    private IEnumerator ResumeRoutine()
    {
        float duration = Mathf.Max(0.01f, overlayFadeDuration);
        float startAlpha = presentationGroup.alpha;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = EvaluateCurve(elapsed / duration);
            presentationGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
            yield return null;
        }

        presentationGroup.alpha = 0f;
        isOpen = false;
        isTransitioning = false;
        transitionRoutine = null;
        gameplayPauseLock.Release();
        ClearSelectionIfInside();
    }

    private void BeginViewTransition(PauseView targetView)
    {
        StopTransition();
        isTransitioning = true;
        ResetButtonVisuals(GetGroup(currentView));
        ResetButtonVisuals(GetGroup(targetView));
        SetAllViewInteraction(false);
        transitionRoutine = StartCoroutine(ViewTransitionRoutine(currentView, targetView));
    }

    private IEnumerator ViewTransitionRoutine(PauseView sourceView, PauseView targetView)
    {
        CanvasGroup sourceGroup = GetGroup(sourceView);
        CanvasGroup targetGroup = GetGroup(targetView);
        RectTransform sourceRect = GetRect(sourceView);
        RectTransform targetRect = GetRect(targetView);
        float duration = Mathf.Max(0.01f, transitionDuration);
        float elapsed = 0f;

        targetGroup.alpha = 0f;
        targetGroup.gameObject.SetActive(true);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = EvaluateCurve(elapsed / duration);
            sourceGroup.alpha = 1f - t;
            targetGroup.alpha = t;
            SetTransitionPosition(sourceRect, -slideDistance * t);
            SetTransitionPosition(targetRect, slideDistance * (1f - t));
            yield return null;
        }

        sourceGroup.alpha = 0f;
        targetGroup.alpha = 1f;
        SetTransitionPosition(sourceRect, 0f);
        SetTransitionPosition(targetRect, 0f);
        currentView = targetView;
        SetAllViewInteraction(false);
        targetGroup.interactable = true;
        targetGroup.blocksRaycasts = true;
        isTransitioning = false;
        transitionRoutine = null;
        SelectFirstControl(targetView);
    }

    private IEnumerator ExitRoutine(PendingAction action)
    {
        exitFadeGroup.gameObject.SetActive(true);
        exitFadeGroup.alpha = 0f;
        exitFadeGroup.blocksRaycasts = true;
        float duration = Mathf.Max(0.01f, exitFadeDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            exitFadeGroup.alpha = EvaluateCurve(elapsed / duration);
            yield return null;
        }

        exitFadeGroup.alpha = 1f;
        presentationGroup.alpha = 0f;
        isOpen = false;
        gameplayPauseLock.Release();

        if (action == PendingAction.ReturnToTitle)
        {
            SceneManager.LoadScene(titleSceneName);
            yield break;
        }

#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private bool CanChangeFromMain()
    {
        return isOpen && !isTransitioning && currentView == PauseView.Main;
    }

    private void SetClosedImmediate()
    {
        ResetButtonVisuals(presentationGroup);

        if (presentationGroup != null)
        {
            presentationGroup.alpha = 0f;
            presentationGroup.interactable = false;
            presentationGroup.blocksRaycasts = false;
        }

        if (exitFadeGroup != null)
        {
            exitFadeGroup.alpha = 0f;
            exitFadeGroup.interactable = false;
            exitFadeGroup.blocksRaycasts = false;
        }

        SetViewImmediate(PauseView.Main);
    }

    private void ApplyEditorPreview()
    {
        if (presentationGroup != null)
            presentationGroup.alpha = 1f;

        if (exitFadeGroup != null)
            exitFadeGroup.alpha = 0f;

        currentView = editorPreviewView;
        SetGroupPreview(mainGroup, editorPreviewView == PauseView.Main);
        SetGroupPreview(settingsGroup, editorPreviewView == PauseView.Settings);
        SetGroupPreview(confirmationGroup, editorPreviewView == PauseView.Confirmation);
        SetTransitionPosition(mainRect, 0f);
        SetTransitionPosition(settingsRect, 0f);
        SetTransitionPosition(confirmationRect, 0f);
    }

    private static void SetGroupPreview(CanvasGroup group, bool visible)
    {
        if (group != null)
            group.alpha = visible ? 1f : 0f;
    }

    private void SetViewImmediate(PauseView view)
    {
        currentView = view;
        SetGroupImmediate(mainGroup, view == PauseView.Main);
        SetGroupImmediate(settingsGroup, view == PauseView.Settings);
        SetGroupImmediate(confirmationGroup, view == PauseView.Confirmation);
        SetTransitionPosition(mainRect, 0f);
        SetTransitionPosition(settingsRect, 0f);
        SetTransitionPosition(confirmationRect, 0f);
    }

    private static void SetGroupImmediate(CanvasGroup group, bool visible)
    {
        if (group == null)
            return;

        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }

    private void SetPresentationInteraction(bool enabled)
    {
        presentationGroup.interactable = enabled;
        presentationGroup.blocksRaycasts = enabled;
        SetAllViewInteraction(false);

        if (enabled)
        {
            CanvasGroup activeGroup = GetGroup(currentView);
            activeGroup.interactable = true;
            activeGroup.blocksRaycasts = true;
        }
    }

    private void SetAllViewInteraction(bool enabled)
    {
        SetGroupInteraction(mainGroup, enabled && currentView == PauseView.Main);
        SetGroupInteraction(settingsGroup, enabled && currentView == PauseView.Settings);
        SetGroupInteraction(confirmationGroup, enabled && currentView == PauseView.Confirmation);
    }

    private static void SetGroupInteraction(CanvasGroup group, bool enabled)
    {
        if (group == null)
            return;

        group.interactable = enabled;
        group.blocksRaycasts = enabled;
    }

    private static void ResetButtonVisuals(CanvasGroup group)
    {
        if (group == null)
            return;

        TitleButtonTextHoverFade[] buttonVisuals =
            group.GetComponentsInChildren<TitleButtonTextHoverFade>(true);
        for (int i = 0; i < buttonVisuals.Length; i++)
            buttonVisuals[i]?.ResetVisualImmediate();
    }

    private CanvasGroup GetGroup(PauseView view)
    {
        return view switch
        {
            PauseView.Settings => settingsGroup,
            PauseView.Confirmation => confirmationGroup,
            _ => mainGroup
        };
    }

    private RectTransform GetRect(PauseView view)
    {
        return view switch
        {
            PauseView.Settings => settingsRect,
            PauseView.Confirmation => confirmationRect,
            _ => mainRect
        };
    }

    private static void SetTransitionPosition(RectTransform rect, float x)
    {
        if (rect == null)
            return;

        rect.anchoredPosition = new Vector2(x, 0f);
    }

    private void SelectFirstControl(PauseView view)
    {
        switch (view)
        {
            case PauseView.Settings:
                Select(settingsBackButton);
                break;
            case PauseView.Confirmation:
                Select(cancelButton);
                break;
            default:
                Select(continueButton);
                break;
        }
    }

    private static void Select(Selectable selectable)
    {
        if (EventSystem.current != null && selectable != null && selectable.IsInteractable())
            EventSystem.current.SetSelectedGameObject(selectable.gameObject);
    }

    private void StopTransition()
    {
        if (transitionRoutine == null)
            return;

        StopCoroutine(transitionRoutine);
        transitionRoutine = null;
    }

    private float EvaluateCurve(float value)
    {
        float t = Mathf.Clamp01(value);
        return transitionCurve != null ? Mathf.Clamp01(transitionCurve.Evaluate(t)) : t;
    }

    private void ApplyDimAlpha()
    {
        if (dimBackground == null)
            return;

        Color color = dimBackground.color;
        color.a = dimAlpha;
        dimBackground.color = color;
    }

    private void RefreshConfirmationText()
    {
        if (confirmationText == null)
            return;

        string key;
        string fallback;
        switch (pendingAction)
        {
            case PendingAction.ReturnToTitle:
                key = "pause.confirm_title";
                fallback = "타이틀 화면으로 이동하시겠습니까?\n지금까지의 변경 사항을 저장합니다.";
                break;
            case PendingAction.ResetData:
                key = "title.confirm_reset_data";
                fallback = "모든 저장 데이터가 삭제됩니다.\n삭제한 데이터는 복구할 수 없습니다.\n초기화하시겠습니까?";
                break;
            case PendingAction.ResetDataCompleted:
                key = "title.reset_data_complete";
                fallback = "데이터가 초기화되었습니다.";
                break;
            case PendingAction.ResetDataFailed:
                key = "title.reset_data_failed";
                fallback = "데이터 초기화에 실패했습니다.";
                break;
            case PendingAction.StartNewGame:
                key = "title.confirm_new_game";
                fallback = "새 게임을 시작하시겠습니까?\n기존 저장 데이터는 새 게임 진행 시 덮어씁니다.";
                break;
            default:
                key = "pause.confirm_quit";
                fallback = "게임을 종료하시겠습니까?\n지금까지의 변경 사항을 저장합니다.";
                break;
        }

        confirmationText.text = GetLocalizedText(key, fallback);
    }

    private void RefreshConfirmationPresentation()
    {
        RefreshConfirmationText();

        bool isMessage = pendingAction == PendingAction.ResetDataCompleted
            || pendingAction == PendingAction.ResetDataFailed;
        if (confirmButton != null)
            confirmButton.gameObject.SetActive(!isMessage);
        if (cancelButton != null)
            cancelButton.gameObject.SetActive(!isMessage);

        if (isMessage)
            return;

        bool isReset = pendingAction == PendingAction.ResetData;
        ConfigureButtonLocalization(
            confirmButton,
            isReset ? "title.reset" : "pause.yes",
            isReset ? "초기화" : "예");
        ConfigureButtonLocalization(
            cancelButton,
            isReset ? "title.cancel" : "pause.no",
            isReset ? "취소" : "아니오");
    }

    private static void ConfigureButtonLocalization(Button button, string key, string fallback)
    {
        if (button == null)
            return;

        TitleLocalizedText localizedText =
            button.GetComponentInChildren<TitleLocalizedText>(true);
        localizedText?.Configure(TitleTableGuid, key, fallback);
    }

    private void HandleSelectedLocaleChanged(Locale locale)
    {
        if (currentView == PauseView.Confirmation)
            RefreshConfirmationPresentation();
    }

    private static string GetLocalizedText(string key, string fallback)
    {
        if (LocalizationSettings.HasSettings && LocalizationSettings.StringDatabase != null)
        {
            string value = LocalizationSettings.StringDatabase.GetLocalizedString(TitleTableGuid, key);
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }

        return fallback;
    }

    private static bool ShouldIgnoreOpenKey()
    {
        GameObject selectedObject = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        if (selectedObject == null)
            return false;

        TMP_InputField tmpInput = selectedObject.GetComponentInParent<TMP_InputField>();
        if (tmpInput != null && tmpInput.isFocused)
            return true;

        InputField legacyInput = selectedObject.GetComponentInParent<InputField>();
        return legacyInput != null && legacyInput.isFocused;
    }

    private static bool CanOpenInActiveScene()
    {
        if (ProgramReportSubmissionSequence.IsWritingPresentationActive)
            return false;

        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == PlaygroundSceneName
            || sceneName == StandaloneOsSceneName)
            return true;

        if (sceneName != FinaleSceneName)
            return false;

        FinaleSequenceController sequence = UnityEngine.Object.FindFirstObjectByType<FinaleSequenceController>(
            FindObjectsInactive.Exclude);
        return sequence != null && sequence.CanOpenPauseMenu;
    }

    private void ClearSelectionIfInside()
    {
        if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null)
            return;

        if (EventSystem.current.currentSelectedGameObject.transform.IsChildOf(transform))
            EventSystem.current.SetSelectedGameObject(null);
    }

#if UNITY_EDITOR
    public void EditorConfigure(
        CanvasGroup presentation,
        Image dim,
        CanvasGroup main,
        RectTransform mainTransform,
        Button continueControl,
        Button saveControl,
        Button loadControl,
        Button settingsControl,
        Button titleControl,
        Button quitControl,
        CanvasGroup settings,
        RectTransform settingsTransform,
        SettingsWindowController settingsController,
        Button settingsBackControl,
        CanvasGroup confirmation,
        RectTransform confirmationTransform,
        TMP_Text confirmationLabel,
        Button yesControl,
        Button noControl,
        CanvasGroup exitFade)
    {
        presentationGroup = presentation;
        dimBackground = dim;
        mainGroup = main;
        mainRect = mainTransform;
        continueButton = continueControl;
        saveButton = saveControl;
        loadButton = loadControl;
        settingsButton = settingsControl;
        returnToTitleButton = titleControl;
        quitButton = quitControl;
        settingsGroup = settings;
        settingsRect = settingsTransform;
        settingsWindow = settingsController;
        settingsBackButton = settingsBackControl;
        confirmationGroup = confirmation;
        confirmationRect = confirmationTransform;
        confirmationText = confirmationLabel;
        confirmButton = yesControl;
        cancelButton = noControl;
        exitFadeGroup = exitFade;
        ApplyDimAlpha();
    }
#endif

    private sealed class GameplayPauseLock
    {
        private bool active;
        private float savedTimeScale = 1f;
        private MonitorOSInteractionController[] monitorControllers;
        private RoomInteractionController[] roomControllers;
        private bool[] savedRoomSuspended;
        private StarterAssetsInputs[] starterInputs;
        private bool[] savedCursorInputForLook;
        private bool[] savedCursorLocked;
        private FirstPersonController[] firstPersonControllers;
        private bool[] savedFirstPersonEnabled;
        private PlayerZoomController[] zoomControllers;
        private bool[] savedZoomEnabled;
        private FinaleSequenceController[] finaleControllers;
        private bool[] savedFinalePauseStates;
        private CursorLockMode savedCursorLockState;
        private bool savedCursorVisible;
        private bool hasActiveFinaleController;

        public bool IsActive => active;

        public void Apply(float bgmMultiplier)
        {
            if (active)
                return;

            active = true;
            savedTimeScale = Time.timeScale;
            savedCursorLockState = Cursor.lockState;
            savedCursorVisible = Cursor.visible;

            finaleControllers = FindAll<FinaleSequenceController>();
            savedFinalePauseStates = new bool[finaleControllers.Length];
            for (int i = 0; i < finaleControllers.Length; i++)
            {
                FinaleSequenceController controller = finaleControllers[i];
                if (controller == null || !controller.isActiveAndEnabled)
                    continue;

                hasActiveFinaleController = true;
                savedFinalePauseStates[i] = controller.IsPauseMenuPaused;
                controller.SetPauseMenuPaused(true);
            }

            Time.timeScale = 0f;
            SoundManager.Instance?.SetPauseBgmMultiplier(bgmMultiplier);
            OSCursorController.PushSystemCursorOverride();

            monitorControllers = FindAll<MonitorOSInteractionController>();
            for (int i = 0; i < monitorControllers.Length; i++)
                monitorControllers[i]?.PushExternalInputBlock();

            roomControllers = FindAll<RoomInteractionController>();
            savedRoomSuspended = new bool[roomControllers.Length];
            for (int i = 0; i < roomControllers.Length; i++)
            {
                RoomInteractionController controller = roomControllers[i];
                if (controller == null)
                    continue;

                savedRoomSuspended[i] = controller.IsSuspended;
                controller.SetSuspended(true);
            }

            starterInputs = FindAll<StarterAssetsInputs>();
            savedCursorInputForLook = new bool[starterInputs.Length];
            savedCursorLocked = new bool[starterInputs.Length];
            for (int i = 0; i < starterInputs.Length; i++)
            {
                StarterAssetsInputs input = starterInputs[i];
                if (input == null)
                    continue;

                savedCursorInputForLook[i] = input.cursorInputForLook;
                savedCursorLocked[i] = input.cursorLocked;
                input.MoveInput(Vector2.zero);
                input.LookInput(Vector2.zero);
                input.JumpInput(false);
                input.SprintInput(false);
                input.CrouchInput(false);
                input.cursorInputForLook = false;
                input.cursorLocked = false;
            }

            firstPersonControllers = FindAll<FirstPersonController>();
            savedFirstPersonEnabled = new bool[firstPersonControllers.Length];
            for (int i = 0; i < firstPersonControllers.Length; i++)
            {
                FirstPersonController controller = firstPersonControllers[i];
                if (controller == null)
                    continue;

                savedFirstPersonEnabled[i] = controller.enabled;
                controller.enabled = false;
            }

            zoomControllers = FindAll<PlayerZoomController>();
            savedZoomEnabled = new bool[zoomControllers.Length];
            for (int i = 0; i < zoomControllers.Length; i++)
            {
                PlayerZoomController controller = zoomControllers[i];
                if (controller == null)
                    continue;

                savedZoomEnabled[i] = controller.enabled;
                controller.enabled = false;
            }

            ForceCursorVisible();
        }

        public void Release()
        {
            if (!active)
                return;

            for (int i = 0; i < (monitorControllers?.Length ?? 0); i++)
                monitorControllers[i]?.PopExternalInputBlock();

            for (int i = 0; i < (starterInputs?.Length ?? 0); i++)
            {
                StarterAssetsInputs input = starterInputs[i];
                if (input == null)
                    continue;

                if (savedCursorInputForLook != null && i < savedCursorInputForLook.Length)
                    input.cursorInputForLook = savedCursorInputForLook[i];
                if (savedCursorLocked != null && i < savedCursorLocked.Length)
                    input.cursorLocked = savedCursorLocked[i];
                input.MoveInput(Vector2.zero);
                input.LookInput(Vector2.zero);
                input.JumpInput(false);
                input.SprintInput(false);
                input.CrouchInput(false);
            }

            for (int i = 0; i < (firstPersonControllers?.Length ?? 0); i++)
            {
                FirstPersonController controller = firstPersonControllers[i];
                if (controller != null && savedFirstPersonEnabled != null && i < savedFirstPersonEnabled.Length)
                    controller.enabled = savedFirstPersonEnabled[i];
            }

            for (int i = 0; i < (zoomControllers?.Length ?? 0); i++)
            {
                PlayerZoomController controller = zoomControllers[i];
                if (controller != null && savedZoomEnabled != null && i < savedZoomEnabled.Length)
                    controller.enabled = savedZoomEnabled[i];
            }

            for (int i = 0; i < (roomControllers?.Length ?? 0); i++)
            {
                RoomInteractionController controller = roomControllers[i];
                if (controller != null)
                {
                    bool suspended = savedRoomSuspended != null &&
                                     i < savedRoomSuspended.Length &&
                                     savedRoomSuspended[i];
                    controller.SetSuspended(suspended);
                }
            }

            for (int i = 0; i < (finaleControllers?.Length ?? 0); i++)
            {
                FinaleSequenceController controller = finaleControllers[i];
                if (controller == null)
                    continue;

                bool wasPaused = savedFinalePauseStates != null
                    && i < savedFinalePauseStates.Length
                    && savedFinalePauseStates[i];
                if (!wasPaused)
                    controller.SetPauseMenuPaused(false);
            }

            SoundManager.Instance?.SetPauseBgmMultiplier(1f);
            Time.timeScale = savedTimeScale;
            active = false;
            OSCursorController.PopSystemCursorOverride();
            if (hasActiveFinaleController)
            {
                Cursor.lockState = savedCursorLockState;
                Cursor.visible = savedCursorVisible;
            }
            else
            {
                ModalCursorStateResolver.Apply();
                ModalCursorStateResolver.ScheduleRefresh();
            }
            ClearReferences();
        }

        public void ForceCursorVisible()
        {
            Cursor.lockState = OSCursorController.UnlockedCursorLockMode;
            Cursor.visible = true;
        }

        private static T[] FindAll<T>() where T : UnityEngine.Object
        {
            return UnityEngine.Object.FindObjectsByType<T>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
        }

        private void ClearReferences()
        {
            monitorControllers = null;
            roomControllers = null;
            savedRoomSuspended = null;
            starterInputs = null;
            savedCursorInputForLook = null;
            savedCursorLocked = null;
            firstPersonControllers = null;
            savedFirstPersonEnabled = null;
            zoomControllers = null;
            savedZoomEnabled = null;
            finaleControllers = null;
            savedFinalePauseStates = null;
            hasActiveFinaleController = false;
        }
    }
}
