using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(10000)]
public sealed class SettingsOverlayRuntime : MonoBehaviour
{
    private const string ConfigResourcePath = "SettingsOverlayConfig";
    private const string FinaleSceneName = "Finale_Legacy";
    private const string TitleSceneName = "TitleScene";

    private static SettingsOverlayRuntime instance;
    private static SettingsOverlayController overlay;
    private static SettingsOverlayConfigSO cachedConfig;
    private static bool hasAppliedInitialState;
    private static bool loggedMissingConfig;
    private static bool loggedMissingPrefab;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        instance = null;
        overlay = null;
        cachedConfig = null;
        hasAppliedInitialState = false;
        loggedMissingConfig = false;
        loggedMissingPrefab = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstanceAfterSceneLoad()
    {
        EnsureInstance();
    }

    public static void Open()
    {
        if (PlaygroundComputerIntroController.IsIntroActive)
        {
            CloseExistingOverlayInstant();
            return;
        }

        if (!IsSettingsAllowedInActiveScene())
        {
            CloseExistingOverlayInstant();
            return;
        }

        if (EnsureOverlay() != null)
            overlay.Open();
    }

    public static void Close()
    {
        SettingsOverlayController currentOverlay = overlay != null ? overlay : FindExistingOverlay();
        if (currentOverlay == null)
            return;

        overlay = currentOverlay;
        overlay.Close();
    }

    public static void Toggle()
    {
        if (PlaygroundComputerIntroController.IsIntroActive)
        {
            CloseExistingOverlayInstant();
            return;
        }

        if (!IsSettingsAllowedInActiveScene())
        {
            CloseExistingOverlayInstant();
            return;
        }

        if (EnsureOverlay() != null)
            overlay.Toggle();
    }

    private static SettingsOverlayRuntime EnsureInstance()
    {
        if (instance != null)
            return instance;

        GameObject runner = new GameObject(nameof(SettingsOverlayRuntime));
        instance = runner.AddComponent<SettingsOverlayRuntime>();
        DontDestroyOnLoad(runner);
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
        SceneManager.activeSceneChanged += HandleActiveSceneChanged;
    }

    private void Start()
    {
        SettingsOverlayController currentOverlay = EnsureOverlay();
        if (currentOverlay == null || hasAppliedInitialState)
            return;

        hasAppliedInitialState = true;
        bool openOnFirstLoad = Config != null && Config.OpenOnFirstLoad;
        currentOverlay.SetOpen(openOnFirstLoad, !openOnFirstLoad);
    }

    private void LateUpdate()
    {
        if (PlaygroundComputerIntroController.IsIntroActive)
        {
            CloseExistingOverlayInstant(false);
            return;
        }

        if (!IsSettingsAllowedInActiveScene())
        {
            CloseExistingOverlayInstant(false);
            return;
        }

        SettingsOverlayConfigSO config = Config;
        if (config == null || !config.EnableToggleKey || config.ToggleKey == KeyCode.None)
            return;

        // Gameplay UI can consume Escape through the Input System while this
        // runtime uses legacy Input. Keep the settings toggle blocked through
        // short input-system timing offsets and until the consumed key is up.
        if (GameplayModalEscapeGate.ShouldBlockToggle(config.ToggleKey))
            return;

        if (!Input.GetKeyDown(config.ToggleKey))
            return;

        if (ShouldIgnoreToggleKey())
            return;

        Toggle();
    }

    private static SettingsOverlayController EnsureOverlay()
    {
        if (!IsSettingsAllowedInActiveScene())
        {
            CloseExistingOverlayInstant();
            return null;
        }

        if (overlay != null)
            return overlay;

        overlay = FindExistingOverlay();
        if (overlay != null)
        {
            MakePersistent(overlay.gameObject);
            ConfigureOverlay(overlay);
            return overlay;
        }

        SettingsOverlayConfigSO config = Config;
        if (config == null)
        {
            if (!loggedMissingConfig)
            {
                Debug.LogWarning($"Settings overlay config not found at Resources/{ConfigResourcePath}.");
                loggedMissingConfig = true;
            }

            return null;
        }

        if (config.SettingCanvasPrefab == null)
        {
            if (!loggedMissingPrefab)
            {
                Debug.LogWarning("Settings overlay config has no setting canvas prefab assigned.", config);
                loggedMissingPrefab = true;
            }

            return null;
        }

        GameObject overlayObject = Instantiate(config.SettingCanvasPrefab);
        overlayObject.name = config.SettingCanvasPrefab.name;
        MakePersistent(overlayObject);

        overlay = SettingsOverlayController.Ensure(overlayObject);
        ConfigureOverlay(overlay);
        overlay.SetOpen(false, true);
        return overlay;
    }

    private static SettingsOverlayController FindExistingOverlay()
    {
        SettingsOverlayController[] controllers = FindObjectsByType<SettingsOverlayController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < controllers.Length; i++)
        {
            SettingsOverlayController controller = controllers[i];
            if (controller != null)
                return controller;
        }

        Canvas[] canvases = FindObjectsByType<Canvas>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas != null && canvas.name == "SettingCanvas")
                return SettingsOverlayController.Ensure(canvas.gameObject);
        }

        return null;
    }

    private static void ConfigureOverlay(SettingsOverlayController controller)
    {
        if (controller == null || Config == null)
            return;

        controller.SetSortingOrder(Config.SortingOrder);
    }

    private static void MakePersistent(GameObject target)
    {
        if (target == null)
            return;

        if (target.transform.parent != null)
            target.transform.SetParent(null, true);

        DontDestroyOnLoad(target);
    }

    private static bool ShouldIgnoreToggleKey()
    {
        if (overlay != null && overlay.IsOpen)
            return false;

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

    private void HandleActiveSceneChanged(Scene previousScene, Scene nextScene)
    {
        if (!IsSettingsAllowedInScene(nextScene))
            CloseExistingOverlayInstant();
    }

    private void OnDestroy()
    {
        if (instance == this)
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
    }

    private static bool IsSettingsAllowedInActiveScene()
    {
        return IsSettingsAllowedInScene(SceneManager.GetActiveScene());
    }

    private static bool IsSettingsAllowedInScene(Scene scene)
    {
        return !scene.IsValid() ||
               (scene.name != FinaleSceneName && scene.name != TitleSceneName);
    }

    private static void CloseExistingOverlayInstant(bool searchIfMissing = true)
    {
        SettingsOverlayController currentOverlay = overlay;
        if (currentOverlay == null && searchIfMissing)
            currentOverlay = FindExistingOverlay();

        if (currentOverlay == null)
            return;

        overlay = currentOverlay;
        overlay.SetOpen(false, true);
    }

    private static SettingsOverlayConfigSO Config
    {
        get
        {
            if (cachedConfig == null)
                cachedConfig = Resources.Load<SettingsOverlayConfigSO>(ConfigResourcePath);

            return cachedConfig;
        }
    }
}

/// <summary>
/// Prevents one Escape press from closing a gameplay modal and opening the
/// settings overlay in the same frame.
/// Kept with SettingsOverlayRuntime so it is available before Unity regenerates
/// its solution file after an editor script refresh.
/// </summary>
public static class GameplayModalEscapeGate
{
    private const int DefaultBlockFrameCount = 8;

    private static int consumedFrame = -1;
    private static int blockUntilFrame = -1;
    private static KeyCode consumedKey = KeyCode.None;
    private static bool waitingForRelease;

    public static bool WasConsumedThisFrame => consumedFrame == Time.frameCount;

    public static void Consume()
    {
        Consume(KeyCode.Escape);
    }

    public static void Consume(KeyCode key, int blockFrameCount = DefaultBlockFrameCount)
    {
        consumedFrame = Time.frameCount;
        consumedKey = key;
        waitingForRelease = key != KeyCode.None;
        blockUntilFrame = Mathf.Max(blockUntilFrame, Time.frameCount + Mathf.Max(1, blockFrameCount));
    }

    public static bool ShouldBlockToggle(KeyCode key)
    {
        if (key == KeyCode.None || key != consumedKey)
            return false;

        if (Time.frameCount <= blockUntilFrame)
            return true;

        if (!waitingForRelease)
            return false;

        if (Input.GetKey(key))
            return true;

        waitingForRelease = false;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        consumedFrame = -1;
        blockUntilFrame = -1;
        consumedKey = KeyCode.None;
        waitingForRelease = false;
    }
}
