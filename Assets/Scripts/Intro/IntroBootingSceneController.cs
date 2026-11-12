using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class IntroBootingSceneController : MonoBehaviour
{
    private const string StandaloneOsSceneName = "OS";
    private const string ComputerStartupLoopKey =
        "intro-booting-computer-startup";
    public enum BootingPhase
    {
        BootLog,
        PostBootHold,
        Blackout,
        Login,
        Loading,
        Completed
    }

#if UNITY_EDITOR
    public static float EditorTimingScale { get; set; } = 1f;
#endif

    [Header("Flow")]
    [SerializeField] private string playgroundSceneName = StandaloneOsSceneName;
    [SerializeField, Min(0.1f)]
    [Tooltip("Seconds Escape must be held to skip the boot/login intro.")]
    private float escapeSkipHoldDuration = 1.25f;

    [Header("Playground Chat Intro")]
    [SerializeField] private OSProgramDefinition introChatProgram;
    [SerializeField] private ChatScenarioSO introChatScenario;
    [ColorUsage(false, false)]
    [SerializeField]
    [Tooltip(
        "Background color shown behind the fullscreen ProgramChat intro " +
        "after entering Playground.")]
    private Color chatIntroBackgroundColor = Color.black;
    [SerializeField, Min(0f)]
    [Tooltip(
        "Time in seconds to keep only the intro background visible before " +
        "the ProgramChat window appears.")]
    private float chatIntroAppearDelay;
    [SerializeField, Min(0f)]
    private float fallbackComputerIntroBlackHoldDuration = 0.2f;

    [Header("Boot To Login Transition")]
    [SerializeField, Min(0f)] private float lastLogHoldDuration = 1f;
    [SerializeField, Min(0f)] private float blackoutHoldDuration = 1.5f;

    [Header("Boot Audio")]
    [SerializeField] private GameObject soundEssentialsPrefab;
    [SerializeField, Min(0f)] private float computerStartupFadeInDuration = 0.15f;
    [SerializeField, Min(0f)] private float computerStartupFadeOutDuration = 1.5f;

    [Header("Login Loading")]
    [FormerlySerializedAs("minimumLoadingDuration")]
    [SerializeField, Min(0f)]
    [Tooltip(
        "Minimum time in seconds to show the loading screen after login. " +
        "Playground opens immediately when this time and the actual scene load are both complete.")]
    private float loginLoadingDuration = 1.5f;

    [Header("Boot Log")]
    [SerializeField, Min(0f)]
    [Tooltip(
        "Time in seconds to keep the boot background empty before the " +
        "first log line appears.")]
    private float bootLogStartDelay = 1f;
    [SerializeField, Min(0f)]
    [InspectorName("Random Delay Multiplier Min")]
    [Tooltip(
        "Smallest multiplier randomly applied to each non-fixed boot-log delay.")]
    private float bootLogRandomDelayMultiplierMin = 0.8f;
    [SerializeField, Min(0f)]
    [InspectorName("Random Delay Multiplier Max")]
    [Tooltip(
        "Largest multiplier randomly applied to each non-fixed boot-log delay.")]
    private float bootLogRandomDelayMultiplierMax = 1.25f;
    [SerializeField] private IntroBootSequenceSO bootSequence;
    [SerializeField] private GameObject bootLogRoot;
    [SerializeField] private Image bootLogoImage;
    [SerializeField] private ScrollRect bootScrollRect;
    [SerializeField] private RectTransform bootLogContent;
    [SerializeField] private IntroBootLogRow bootLogRowTemplate;

    [Header("Login Credentials")]
    [SerializeField] private string userId = "zzangdolgames";
    [SerializeField, Min(1)] private int passwordLength = 8;

    [Header("Login")]
    [SerializeField] private GameObject loginScreenRoot;
    [SerializeField] private Image logoImage;
    [SerializeField] private GameObject credentialRoot;
    [SerializeField] private IntroScriptedCredentialField userIdField;
    [SerializeField] private IntroScriptedCredentialField passwordField;
    [SerializeField] private TMP_Text userIdLabelText;
    [SerializeField] private TMP_Text passwordLabelText;
    [SerializeField] private Button loginButton;
    [SerializeField] private TMP_Text loginButtonText;
    [SerializeField] private TMP_Text loadErrorText;

    [Header("Loading")]
    [SerializeField] private GameObject loadingRoot;
    [SerializeField] private IntroLoadingSpinnerGraphic loadingSpinner;
    [SerializeField] private TMP_Text loadingText;

    [Header("Transition")]
    [SerializeField] private GameObject blackoutRoot;

    [Header("CRT Presentation")]
    [SerializeField] private MonitorCRTProfileSO monitorCrtProfile;
    [SerializeField] private Material monitorCrtMaterialTemplate;

    private Coroutine presentationRoutine;
    private Coroutine loadingRoutine;
    private MonitorVisualTransitionController monitorCrtPresenter;
    private OSCursorController bootCursor;
    private IntroScriptedCredentialField selectedCredentialField;
    private BootingPhase currentPhase;
    private int displayedLogCount;
    private bool isLoadingPlayground;
    private bool skipRequested;
    private float escapeHeldDuration;
    private int credentialInputSoundGraceFrame = -1;

    public BootingPhase CurrentPhase => currentPhase;
    public int DisplayedLogCount => displayedLogCount;
    public int TotalLogCount =>
        bootSequence != null && bootSequence.Entries != null
            ? bootSequence.Entries.Count
            : 0;
    public Image LogoImage => logoImage;
    public IntroScriptedCredentialField UserIdField => userIdField;
    public IntroScriptedCredentialField PasswordField => passwordField;
    public bool IsLoginReady =>
        userIdField != null &&
        passwordField != null &&
        userIdField.IsComplete &&
        passwordField.IsComplete;
    public bool AcceptsCredentialInput =>
        isActiveAndEnabled &&
        ((currentPhase == BootingPhase.Login && !isLoadingPlayground)
            || credentialInputSoundGraceFrame == Time.frameCount);

    private void Awake()
    {
        bootCursor = GetComponent<OSCursorController>();
        Cursor.lockState = CursorLockMode.None;
        SetBootCursorVisible(false);

        EnsureAudioRuntime();
        SetupMonitorCrtPresentation();
        ConfigureCredentials();
        WireButtons();
        RefreshLocalizedText();
        RefreshLogoVisibility();
        ResetPresentation();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;

        if (Application.isPlaying)
            presentationRoutine = StartCoroutine(PlayPresentation());
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        SetBootCursorVisible(false);
        StopComputerStartupSound(immediate: true);

        if (presentationRoutine != null)
        {
            StopCoroutine(presentationRoutine);
            presentationRoutine = null;
        }

        if (loadingRoutine != null)
        {
            StopCoroutine(loadingRoutine);
            loadingRoutine = null;
        }
    }

    private void OnDestroy()
    {
        StopComputerStartupSound(immediate: true);

        if (loginButton != null)
            loginButton.onClick.RemoveListener(BeginLogin);

        UnwireCredentialButton(userIdField, SelectUserId);
        UnwireCredentialButton(passwordField, SelectPassword);
    }

    private void Update()
    {
        RefreshLogoVisibility();
        HandleEscapeSkipInput();

        if (currentPhase != BootingPhase.Login || isLoadingPlayground)
            return;

        HandleCredentialKeyboardInput();
    }

    private void HandleEscapeSkipInput()
    {
        if (currentPhase == BootingPhase.Completed || skipRequested)
            return;

        if (!Input.GetKey(KeyCode.Escape))
        {
            escapeHeldDuration = 0f;
            return;
        }

        escapeHeldDuration += Time.unscaledDeltaTime;
        if (escapeHeldDuration < Mathf.Max(0.1f, escapeSkipHoldDuration))
            return;

        SkipIntro();
    }

    private void SkipIntro()
    {
        skipRequested = true;
        escapeHeldDuration = 0f;
        StopComputerStartupSound(immediate: false);

        if (isLoadingPlayground)
            return;

        isLoadingPlayground = true;
        SetBootCursorVisible(false);
        if (presentationRoutine != null)
        {
            StopCoroutine(presentationRoutine);
            presentationRoutine = null;
        }

        SetCredentialInteraction(false);
        if (loginButton != null)
            loginButton.interactable = false;

        currentPhase = BootingPhase.Loading;
        loadingRoutine = StartCoroutine(LoadPlayground());
    }

    public void BeginLogin()
    {
        if (currentPhase != BootingPhase.Login ||
            isLoadingPlayground ||
            !IsLoginReady)
        {
            return;
        }

        // Keep the OS-input sound context alive through this frame. Depending
        // on script execution order, SoundEventRouter may process Enter after
        // this method has already changed the phase to Loading.
        credentialInputSoundGraceFrame = Time.frameCount;
        isLoadingPlayground = true;
        SetBootCursorVisible(false);
        SetCredentialInteraction(false);

        if (loginButton != null)
            loginButton.interactable = false;

        if (credentialRoot != null)
            credentialRoot.SetActive(false);

        if (loadingRoot != null)
            loadingRoot.SetActive(true);

        if (loadErrorText != null)
        {
            loadErrorText.text = string.Empty;
            loadErrorText.gameObject.SetActive(false);
        }

        currentPhase = BootingPhase.Loading;
        loadingRoutine = StartCoroutine(LoadPlayground());
    }

    private IEnumerator PlayPresentation()
    {
        currentPhase = BootingPhase.BootLog;
        ClearGeneratedLogRows();
        SetBootLogoVisible(false);

        yield return StartComputerStartupSoundWhenReady();
        if (skipRequested)
            yield break;

        if (bootLogStartDelay > 0f)
            yield return WaitRealtime(bootLogStartDelay);

        if (bootSequence != null && bootSequence.Entries != null)
        {
            for (int i = 0; i < bootSequence.Entries.Count; i++)
            {
                IntroBootSequenceSO.Entry entry = bootSequence.Entries[i];
                if (entry == null)
                    continue;

                AppendLogRow(entry.Message, string.Empty);

                float delayAfter =
                    bootSequence.GetDelayAfter(entry);
                if (!entry.UseFixedDelay)
                    delayAfter *= ResolveBootLogRandomDelayMultiplier();
                if (i < bootSequence.Entries.Count - 1 &&
                    delayAfter > 0f)
                {
                    yield return WaitRealtime(delayAfter);
                }
            }
        }

        currentPhase = BootingPhase.PostBootHold;
        yield return WaitRealtime(lastLogHoldDuration);

        // Keep the terminal background visible between the boot log and login.
        // Only the log layer disappears during this pause; the full-screen
        // blackout is reserved for the final Playground scene transition.
        SetBlackoutVisible(false);
        currentPhase = BootingPhase.Blackout;

        if (bootLogRoot != null)
            bootLogRoot.SetActive(false);

        SetBootLogoVisible(false);

        if (loginScreenRoot != null)
            loginScreenRoot.SetActive(false);

        yield return WaitRealtime(blackoutHoldDuration);

        ShowLogin();
        presentationRoutine = null;
    }

    private IEnumerator LoadPlayground()
    {
        if (string.IsNullOrWhiteSpace(playgroundSceneName))
        {
            HandleLoadFailure();
            yield break;
        }

        AsyncOperation operation;
        try
        {
            operation = SceneManager.LoadSceneAsync(playgroundSceneName);
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"Could not load '{playgroundSceneName}': {exception.Message}",
                this);
            HandleLoadFailure();
            yield break;
        }

        if (operation == null)
        {
            HandleLoadFailure();
            yield break;
        }

        operation.allowSceneActivation = false;
        float elapsed = 0f;
        float loadingDuration = ScaleDuration(loginLoadingDuration);

        while (operation.progress < 0.9f
            || (!skipRequested && elapsed < loadingDuration))
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        float blackHoldDuration =
            IntroSceneController.ConsumeComputerIntroBlackHoldDuration(
                fallbackComputerIntroBlackHoldDuration);
        PlaygroundStartupRequest.RequestComputerIntro(
            blackHoldDuration,
            introChatProgram,
            introChatScenario,
            chatIntroBackgroundColor,
            chatIntroAppearDelay);

        currentPhase = BootingPhase.Completed;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // Keep the loading presentation visible until the scene activation.
        // Playground's chat-intro background takes over without inserting a
        // separate full-screen blackout frame.
        operation.allowSceneActivation = true;

        while (!operation.isDone)
            yield return null;

        loadingRoutine = null;
    }

    private void ConfigureCredentials()
    {
        if (userIdField != null)
            userIdField.ConfigureFixedText(userId);

        if (passwordField != null)
            passwordField.ConfigureMaskedCount(passwordLength, '*');
    }

    private void WireButtons()
    {
        if (loginButton != null)
        {
            loginButton.onClick.RemoveListener(BeginLogin);
            loginButton.onClick.AddListener(BeginLogin);
        }

        WireCredentialButton(userIdField, SelectUserId);
        WireCredentialButton(passwordField, SelectPassword);
    }

    private static void WireCredentialButton(
        IntroScriptedCredentialField field,
        UnityEngine.Events.UnityAction callback)
    {
        if (field == null || field.SelectionButton == null)
            return;

        field.SelectionButton.onClick.RemoveListener(callback);
        field.SelectionButton.onClick.AddListener(callback);
    }

    private static void UnwireCredentialButton(
        IntroScriptedCredentialField field,
        UnityEngine.Events.UnityAction callback)
    {
        if (field != null && field.SelectionButton != null)
            field.SelectionButton.onClick.RemoveListener(callback);
    }

    private void SelectUserId()
    {
        if (currentPhase == BootingPhase.Login)
            SelectCredential(userIdField);
    }

    private void SelectPassword()
    {
        if (currentPhase != BootingPhase.Login)
            return;

        if (userIdField == null || !userIdField.IsComplete)
            return;

        SelectCredential(passwordField);
    }

    private void SelectCredential(IntroScriptedCredentialField field)
    {
        selectedCredentialField = field;

        if (userIdField != null)
            userIdField.SetSelected(userIdField == field);

        if (passwordField != null)
            passwordField.SetSelected(passwordField == field);

        if (EventSystem.current == null)
            return;

        if (field != null && field.SelectionButton != null)
        {
            EventSystem.current.SetSelectedGameObject(
                field.SelectionButton.gameObject);
        }
        else if (field == null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void HandleCredentialKeyboardInput()
    {
        if (ScriptedTypingInput.SubmitPressed)
        {
            BeginLogin();
            return;
        }

        if (ScriptedTypingInput.TabPressed)
        {
            if (selectedCredentialField == userIdField
                && userIdField != null
                && userIdField.IsComplete)
            {
                SelectCredential(passwordField);
            }
            else if (selectedCredentialField == passwordField)
            {
                SelectCredential(userIdField);
            }

            return;
        }

        if (ScriptedTypingInput.BackspacePressed)
        {
            RemoveCredentialCharacter();
            return;
        }

        int pressedKeys = ScriptedTypingInput.CountPressedTypingKeys();
        for (int i = 0; i < pressedKeys; i++)
            RevealCredentialCharacter();
    }

    private void RevealCredentialCharacter()
    {
        if (selectedCredentialField == null)
            return;

        selectedCredentialField.RevealNext();

        UpdateLoginReadyState();
    }

    private void RemoveCredentialCharacter()
    {
        if (selectedCredentialField == null)
            return;

        selectedCredentialField?.RemoveLast();
        UpdateLoginReadyState();
    }

    private void ShowLogin()
    {
        StopComputerStartupSound(immediate: false);
        SetBootLogoVisible(false);
        currentPhase = BootingPhase.Login;

        if (loginScreenRoot != null)
            loginScreenRoot.SetActive(true);

        if (credentialRoot != null)
            credentialRoot.SetActive(true);

        if (loadingRoot != null)
            loadingRoot.SetActive(false);

        if (loadErrorText != null)
        {
            loadErrorText.text = string.Empty;
            loadErrorText.gameObject.SetActive(false);
        }

        if (loginButtonText != null)
            loginButtonText.text = GetLocalizedBootText(BootText.Login);

        SetCredentialInteraction(true);
        SelectCredential(null);
        UpdateLoginReadyState();
        SetBootCursorVisible(true);
    }

    private void SetBootCursorVisible(bool visible)
    {
        if (bootCursor == null)
            bootCursor = GetComponent<OSCursorController>();

        Cursor.lockState = CursorLockMode.None;
        if (bootCursor != null)
        {
            if (visible)
                bootCursor.ShowInteractive();
            else
                bootCursor.Hide();

            Cursor.visible = false;
            return;
        }

        Cursor.visible = visible;
    }

    private void EnsureAudioRuntime()
    {
        if (SoundManager.Instance == null && soundEssentialsPrefab != null)
            Instantiate(soundEssentialsPrefab);

        if (FindFirstObjectByType<AudioListener>() != null)
            return;

        Camera listenerCamera = Camera.main;
        if (listenerCamera == null)
            listenerCamera = FindFirstObjectByType<Camera>();
        if (listenerCamera != null)
            listenerCamera.gameObject.AddComponent<AudioListener>();
    }

    private IEnumerator StartComputerStartupSoundWhenReady()
    {
        SoundManager.Instance?.StartSfxLoop(
            ComputerStartupLoopKey,
            SoundIds.ComputerStartup,
            computerStartupFadeInDuration);
        yield break;
    }

    private void StopComputerStartupSound(bool immediate)
    {
        SoundManager.Instance?.StopSfxLoop(
            ComputerStartupLoopKey,
            immediate ? 0f : computerStartupFadeOutDuration);
    }

    private void HandleLoadFailure()
    {
        isLoadingPlayground = false;
        skipRequested = false;
        escapeHeldDuration = 0f;
        loadingRoutine = null;
        currentPhase = BootingPhase.Login;

        if (loadingRoot != null)
            loadingRoot.SetActive(false);

        if (credentialRoot != null)
            credentialRoot.SetActive(true);

        if (loadErrorText != null)
        {
            loadErrorText.text = GetLocalizedBootText(BootText.LoadFailed);
            loadErrorText.gameObject.SetActive(true);
        }

        if (loginButtonText != null)
            loginButtonText.text = GetLocalizedBootText(BootText.Retry);

        SetCredentialInteraction(true);
        UpdateLoginReadyState();
        SetBootCursorVisible(true);
    }

    private enum BootText
    {
        UserId,
        Password,
        Login,
        Loading,
        LoadFailed,
        Retry
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        RefreshLocalizedText();
    }

    private void RefreshLocalizedText()
    {
        SetText(userIdLabelText, BootText.UserId);
        SetText(passwordLabelText, BootText.Password);
        SetText(loadingText, BootText.Loading);

        bool showingLoadFailure =
            loadErrorText != null && loadErrorText.gameObject.activeSelf;
        if (loadErrorText != null && showingLoadFailure)
            SetText(loadErrorText, BootText.LoadFailed);

        SetText(
            loginButtonText,
            showingLoadFailure ? BootText.Retry : BootText.Login);
    }

    private static void SetText(TMP_Text target, BootText text)
    {
        if (target != null)
            target.text = GetLocalizedBootText(text);
    }

    private static string GetLocalizedBootText(BootText text)
    {
        string localeCode =
            LocalizationSettings.SelectedLocale?.Identifier.Code ?? string.Empty;
        if (string.Equals(localeCode, "zh-Hans", StringComparison.OrdinalIgnoreCase))
            return GetSimplifiedChineseBootText(text);
        if (string.Equals(localeCode, "zh-Hant", StringComparison.OrdinalIgnoreCase))
            return GetTraditionalChineseBootText(text);

        return GetEnglishBootText(text);
    }

    private static string GetEnglishBootText(BootText text)
    {
        switch (text)
        {
            case BootText.UserId:
                return "USER ID";
            case BootText.Password:
                return "PASSWORD";
            case BootText.Login:
                return "LOGIN";
            case BootText.Loading:
                return "LOADING...";
            case BootText.LoadFailed:
                return "LOAD FAILED — RETRY";
            case BootText.Retry:
                return "RETRY";
            default:
                return string.Empty;
        }
    }

    private static string GetSimplifiedChineseBootText(BootText text)
    {
        switch (text)
        {
            case BootText.UserId:
                return "用户 ID";
            case BootText.Password:
                return "密码";
            case BootText.Login:
                return "登录";
            case BootText.Loading:
                return "正在载入...";
            case BootText.LoadFailed:
                return "载入失败 — 请重试";
            case BootText.Retry:
                return "重试";
            default:
                return string.Empty;
        }
    }

    private static string GetTraditionalChineseBootText(BootText text)
    {
        switch (text)
        {
            case BootText.UserId:
                return "使用者 ID";
            case BootText.Password:
                return "密碼";
            case BootText.Login:
                return "登入";
            case BootText.Loading:
                return "正在載入……";
            case BootText.LoadFailed:
                return "載入失敗 — 請重試";
            case BootText.Retry:
                return "重試";
            default:
                return string.Empty;
        }
    }

    private void UpdateLoginReadyState()
    {
        if (loginButton != null)
        {
            loginButton.interactable =
                currentPhase == BootingPhase.Login &&
                !isLoadingPlayground &&
                IsLoginReady;
        }
    }

    private void SetCredentialInteraction(bool interactable)
    {
        if (userIdField != null && userIdField.SelectionButton != null)
            userIdField.SelectionButton.interactable = interactable;

        if (passwordField != null && passwordField.SelectionButton != null)
            passwordField.SelectionButton.interactable = interactable;
    }

    private void ResetPresentation()
    {
        displayedLogCount = 0;
        isLoadingPlayground = false;
        skipRequested = false;
        escapeHeldDuration = 0f;
        credentialInputSoundGraceFrame = -1;
        currentPhase = BootingPhase.BootLog;
        SetBootCursorVisible(false);

        if (userIdField != null)
        {
            userIdField.ResetValue();
            userIdField.SetSelected(false);
        }

        if (passwordField != null)
        {
            passwordField.ResetValue();
            passwordField.SetSelected(false);
        }

        if (bootLogRoot != null)
            bootLogRoot.SetActive(true);

        SetBootLogoVisible(false);

        if (loginScreenRoot != null)
            loginScreenRoot.SetActive(false);

        if (credentialRoot != null)
            credentialRoot.SetActive(false);

        if (loadingRoot != null)
            loadingRoot.SetActive(false);

        if (loadErrorText != null)
            loadErrorText.gameObject.SetActive(false);

        SetBlackoutVisible(false);
        ClearGeneratedLogRows();
        UpdateLoginReadyState();
    }

    private void AppendLogRow(string message, string status)
    {
        if (bootLogRowTemplate == null || bootLogContent == null)
            return;

        bool isFirstLogRow = displayedLogCount == 0;
        IntroBootLogRow row = Instantiate(
            bootLogRowTemplate,
            bootLogContent);
        row.name = $"BootLog_{displayedLogCount + 1:00}";
        row.gameObject.SetActive(true);
        row.SetContent(message, status);
        displayedLogCount++;

        if (isFirstLogRow)
            SetBootLogoVisible(true);

        RefreshBootLogLayout();
    }

    private void RefreshBootLogLayout()
    {
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(bootLogContent);

        if (bootScrollRect != null)
        {
            bootScrollRect.StopMovement();
            bootScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private void ClearGeneratedLogRows()
    {
        if (bootLogContent == null)
            return;

        for (int i = bootLogContent.childCount - 1; i >= 0; i--)
        {
            Transform child = bootLogContent.GetChild(i);
            if (bootLogRowTemplate != null &&
                child == bootLogRowTemplate.transform)
            {
                continue;
            }

            if (Application.isPlaying)
                Destroy(child.gameObject);
            else
                DestroyImmediate(child.gameObject);
        }

        if (bootLogRowTemplate != null)
            bootLogRowTemplate.gameObject.SetActive(false);

        displayedLogCount = 0;
    }

    private float ResolveBootLogRandomDelayMultiplier()
    {
        float minimum = Mathf.Max(
            0f,
            Mathf.Min(
                bootLogRandomDelayMultiplierMin,
                bootLogRandomDelayMultiplierMax));
        float maximum = Mathf.Max(
            minimum,
            Mathf.Max(
                bootLogRandomDelayMultiplierMin,
                bootLogRandomDelayMultiplierMax));
        return Mathf.Approximately(minimum, maximum)
            ? minimum
            : UnityEngine.Random.Range(minimum, maximum);
    }

    private void SetBootLogoVisible(bool visible)
    {
        if (bootLogoImage != null)
            bootLogoImage.gameObject.SetActive(visible);
    }

    private void SetBlackoutVisible(bool visible)
    {
        if (blackoutRoot != null)
            blackoutRoot.SetActive(visible);
    }

    private void SetupMonitorCrtPresentation()
    {
        Canvas targetCanvas = GetComponentInParent<Canvas>();
        Camera targetCamera =
            targetCanvas != null && targetCanvas.worldCamera != null
                ? targetCanvas.worldCamera
                : Camera.main;

        if (targetCanvas == null
            || targetCamera == null
            || monitorCrtProfile == null
            || monitorCrtMaterialTemplate == null)
        {
            Debug.LogWarning(
                "Intro booting CRT presentation references are incomplete.",
                this);
            return;
        }

        GameObject presenterObject =
            new GameObject("Intro Booting CRT Presentation");
        presenterObject.SetActive(false);
        SceneManager.MoveGameObjectToScene(
            presenterObject,
            gameObject.scene);

        monitorCrtPresenter =
            presenterObject.AddComponent<MonitorVisualTransitionController>();
        bool configured =
            monitorCrtPresenter.ConfigureFullscreenCrtPresentation(
                targetCanvas,
                targetCamera,
                monitorCrtProfile,
                monitorCrtMaterialTemplate,
                0);

        presenterObject.SetActive(true);
        if (configured
            && monitorCrtPresenter.TryUseFullscreenCameraPresentation(
                targetCanvas))
        {
            return;
        }

        Debug.LogWarning(
            "Intro booting CRT presentation could not be initialized.",
            this);
        Destroy(presenterObject);
        monitorCrtPresenter = null;
    }

    private void RefreshLogoVisibility()
    {
        if (logoImage != null)
            logoImage.enabled = logoImage.sprite != null;
    }

    private static IEnumerator WaitRealtime(float duration)
    {
        float targetDuration = ScaleDuration(duration);
        float elapsed = 0f;
        while (elapsed < targetDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private static float ScaleDuration(float duration)
    {
        float scale = 1f;
#if UNITY_EDITOR
        scale = Mathf.Max(0f, EditorTimingScale);
#endif
        return Mathf.Max(0f, duration) * scale;
    }

#if UNITY_EDITOR
    public void EditorShowLoginImmediate()
    {
        if (presentationRoutine != null)
        {
            StopCoroutine(presentationRoutine);
            presentationRoutine = null;
        }

        if (bootLogRoot != null)
            bootLogRoot.SetActive(false);

        SetBootLogoVisible(false);

        SetBlackoutVisible(false);
        ShowLogin();
    }

    public void EditorPopulateAllBootLogs()
    {
        if (presentationRoutine != null)
        {
            StopCoroutine(presentationRoutine);
            presentationRoutine = null;
        }

        ClearGeneratedLogRows();
        if (bootLogRoot != null)
            bootLogRoot.SetActive(true);

        SetBootLogoVisible(false);

        if (loginScreenRoot != null)
            loginScreenRoot.SetActive(false);

        SetBlackoutVisible(false);

        if (bootSequence == null || bootSequence.Entries == null)
            return;

        for (int i = 0; i < bootSequence.Entries.Count; i++)
        {
            IntroBootSequenceSO.Entry entry = bootSequence.Entries[i];
            if (entry == null)
                continue;

            AppendLogRow(entry.Message, string.Empty);
        }
    }

    public void EditorCompleteCredentials()
    {
        if (userIdField != null)
        {
            while (!userIdField.IsComplete)
                userIdField.RevealNext();
        }

        if (passwordField != null)
        {
            while (!passwordField.IsComplete)
                passwordField.RevealNext();
        }

        SelectCredential(passwordField);
        UpdateLoginReadyState();
    }

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEditorOverrides()
    {
        EditorTimingScale = 1f;
    }
#endif
}
