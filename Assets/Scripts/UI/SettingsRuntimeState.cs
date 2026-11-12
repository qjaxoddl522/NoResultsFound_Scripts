using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public static class SettingsRuntimeState
{
    private static bool hasSettings;
    private static SettingsWindowController.SettingsSnapshot currentSettings;
    private static bool loadedFromMeta;
    private static string savedLocaleCode = string.Empty;
    private static bool savedLocaleApplyScheduled;
    private static bool startupWindowModeApplied;
    private static int lastWindowedWidth = -1;
    private static int lastWindowedHeight = -1;

    public static event Action<SettingsWindowController.SettingsSnapshot> SettingsApplied;

    public static bool HasSettings
    {
        get
        {
            EnsureLoadedFromMeta();
            return hasSettings;
        }
    }

    public static SettingsWindowController.SettingsSnapshot CurrentSettings
    {
        get
        {
            EnsureLoadedFromMeta();
            return currentSettings;
        }
    }

    public static bool ScreenEffectsEnabled
    {
        get
        {
            EnsureLoadedFromMeta();
            return !hasSettings || currentSettings.screenEffects;
        }
    }

    public static void Apply(SettingsWindowController.SettingsSnapshot settings)
    {
        EnsureLoadedFromMeta();
        currentSettings = Normalize(settings);
        hasSettings = true;

        ApplyWindowMode(currentSettings);
        ApplyVSync(currentSettings);
        ApplyAudio(currentSettings);
        SettingsApplied?.Invoke(currentSettings);
    }

    public static void SaveCurrentSettings()
    {
        EnsureLoadedFromMeta();
        if (hasSettings)
            PlayerProgressMetaSaveService.SaveSettings(currentSettings);
    }

    public static void SaveWithoutApplying(SettingsWindowController.SettingsSnapshot settings)
    {
        EnsureLoadedFromMeta();
        currentSettings = Normalize(settings);
        hasSettings = true;
        PlayerProgressMetaSaveService.SaveSettings(currentSettings);
    }

    public static void SaveLocale(Locale locale)
    {
        savedLocaleCode = locale != null ? locale.Identifier.Code : string.Empty;
        PlayerProgressMetaSaveService.SaveLocaleCode(savedLocaleCode);
    }

    public static void ForgetSavedStateAfterDataDeletion()
    {
        hasSettings = false;
        currentSettings = default;
        loadedFromMeta = false;
        savedLocaleCode = string.Empty;
        savedLocaleApplyScheduled = false;
    }

    private static void EnsureLoadedFromMeta()
    {
        if (loadedFromMeta)
            return;

        loadedFromMeta = true;
        if (PlayerProgressMetaSaveService.TryGetSettings(out SettingsWindowController.SettingsSnapshot settings))
        {
            currentSettings = Normalize(settings);
            hasSettings = true;
        }

        savedLocaleCode = PlayerProgressMetaSaveService.GetSavedLocaleCode();
    }

    private static SettingsWindowController.SettingsSnapshot Normalize(
        SettingsWindowController.SettingsSnapshot settings)
    {
        if (!Enum.IsDefined(typeof(SettingsWindowController.WindowMode), settings.windowMode))
            settings.windowMode = SettingsWindowController.WindowMode.Borderless;

        settings.frameRateLimit = SettingsWindowController.FrameRateLimit.Unlimited;
        settings.masterVolume = Mathf.Clamp01(settings.masterVolume);
        settings.bgmVolume = Mathf.Clamp01(settings.bgmVolume);
        settings.sfxVolume = Mathf.Clamp01(settings.sfxVolume);
        return settings;
    }

    private static void ApplySavedLocale()
    {
        if (string.IsNullOrWhiteSpace(savedLocaleCode)
            || !LocalizationSettings.HasSettings
            || LocalizationSettings.AvailableLocales == null)
        {
            return;
        }

        var locales = LocalizationSettings.AvailableLocales.Locales;
        for (int i = 0; locales != null && i < locales.Count; i++)
        {
            Locale locale = locales[i];
            if (locale != null
                && string.Equals(locale.Identifier.Code, savedLocaleCode, StringComparison.OrdinalIgnoreCase))
            {
                LocalizationSettings.SelectedLocale = locale;
                return;
            }
        }
    }

    private static void ScheduleSavedLocaleApply()
    {
        if (savedLocaleApplyScheduled)
            return;

        savedLocaleApplyScheduled = true;
        GameObject host = new GameObject(nameof(SettingsStartupLocaleApplyRunner));
        UnityEngine.Object.DontDestroyOnLoad(host);
        host.AddComponent<SettingsStartupLocaleApplyRunner>();
    }

    internal static void ApplyScheduledSavedLocale()
    {
        savedLocaleApplyScheduled = false;
        ApplySavedLocale();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    private static void ApplySavedWindowModeBeforeSplash()
    {
        EnsureLoadedFromMeta();
        if (!hasSettings)
            return;

        ApplyWindowMode(currentSettings);
        startupWindowModeApplied = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeFromMeta()
    {
        EnsureLoadedFromMeta();
        if (hasSettings)
        {
            // BeforeSplashScreen is the earliest managed-code hook available in
            // a player build. Avoid requesting the same display transition again
            // while Unity is still completing the first one asynchronously.
            if (!startupWindowModeApplied)
                ApplyWindowMode(currentSettings);

            ApplyVSync(currentSettings);
            ApplyAudio(currentSettings);
        }

        var initialization = LocalizationSettings.InitializationOperation;
        if (initialization.IsDone)
            ScheduleSavedLocaleApply();
        else
            initialization.Completed += _ => ScheduleSavedLocaleApply();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        hasSettings = false;
        currentSettings = default;
        loadedFromMeta = false;
        savedLocaleCode = string.Empty;
        savedLocaleApplyScheduled = false;
        startupWindowModeApplied = false;
        lastWindowedWidth = -1;
        lastWindowedHeight = -1;
        SettingsApplied = null;
    }

    private static void ApplyWindowMode(SettingsWindowController.SettingsSnapshot settings)
    {
        FullScreenMode mode = settings.windowMode switch
        {
            SettingsWindowController.WindowMode.Fullscreen =>
                FullScreenMode.ExclusiveFullScreen,
            SettingsWindowController.WindowMode.Borderless =>
                FullScreenMode.FullScreenWindow,
            SettingsWindowController.WindowMode.Windowed =>
                FullScreenMode.Windowed,
            _ => FullScreenMode.FullScreenWindow
        };

        if (mode == FullScreenMode.Windowed)
        {
            if (Screen.fullScreenMode == FullScreenMode.Windowed)
            {
                RememberWindowedResolution();
                return;
            }

            if (lastWindowedWidth > 0 && lastWindowedHeight > 0)
            {
                Screen.SetResolution(
                    lastWindowedWidth,
                    lastWindowedHeight,
                    FullScreenMode.Windowed);
            }
            else
            {
                Screen.fullScreenMode = FullScreenMode.Windowed;
            }

            return;
        }

        if (Screen.fullScreenMode == FullScreenMode.Windowed)
            RememberWindowedResolution();

        DisplayInfo display = Screen.mainWindowDisplayInfo;
        Resolution currentResolution = Screen.currentResolution;
        Vector2Int fullscreenSize = ResolveFullscreenSize(
            display.width,
            display.height,
            currentResolution.width,
            currentResolution.height);

        if (Screen.fullScreenMode == mode
            && Screen.width == fullscreenSize.x
            && Screen.height == fullscreenSize.y)
        {
            return;
        }

        // Assigning only Screen.fullScreenMode can carry a resized window's
        // small render resolution into fullscreen. Explicitly request the
        // monitor resolution whenever entering either fullscreen mode.
        Screen.SetResolution(fullscreenSize.x, fullscreenSize.y, mode);
    }

    private static void RememberWindowedResolution()
    {
        lastWindowedWidth = Mathf.Max(1, Screen.width);
        lastWindowedHeight = Mathf.Max(1, Screen.height);
    }

    public static Vector2Int ResolveFullscreenSize(
        int displayWidth,
        int displayHeight,
        int currentResolutionWidth,
        int currentResolutionHeight)
    {
        int width = displayWidth > 0 ? displayWidth : currentResolutionWidth;
        int height = displayHeight > 0 ? displayHeight : currentResolutionHeight;
        return new Vector2Int(Mathf.Max(1, width), Mathf.Max(1, height));
    }

    private static void ApplyVSync(SettingsWindowController.SettingsSnapshot settings)
    {
        QualitySettings.vSyncCount = settings.vSync ? 1 : 0;
        Application.targetFrameRate = -1;
    }

    private static void ApplyAudio(SettingsWindowController.SettingsSnapshot settings)
    {
        SoundManager soundManager = SoundManager.Instance;
        if (soundManager != null)
            soundManager.ApplyVolumeSettings(settings.masterVolume, settings.bgmVolume, settings.sfxVolume);
    }
}

internal sealed class SettingsStartupLocaleApplyRunner : MonoBehaviour
{
    private IEnumerator Start()
    {
        yield return null;
        SettingsRuntimeState.ApplyScheduledSavedLocale();
        Destroy(gameObject);
    }
}
