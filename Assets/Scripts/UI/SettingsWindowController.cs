using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SettingsWindowController : MonoBehaviour
{
    private static readonly Guid OSTableGuid = new Guid("efdbdb1b9f42235478989c816e20de51");

    private static readonly string[] DisplayModeOptionKeys =
    {
        "settings.display.fullscreen",
        "settings.display.borderless",
        "settings.display.windowed"
    };

    private static readonly string[] DisplayModeFallbacks =
    {
        "Fullscreen",
        "Borderless Window",
        "Windowed"
    };

    public enum WindowMode
    {
        Fullscreen = 0,
        Borderless = 1,
        Windowed = 2
    }

    public enum FrameRateLimit
    {
        Unlimited = 0,
        Fps30 = 1,
        Fps60 = 2,
        Fps120 = 3,
        Fps144 = 4
    }

    [Serializable]
    public struct SettingsSnapshot
    {
        public WindowMode windowMode;
        public FrameRateLimit frameRateLimit;
        public bool vSync;
        public bool screenEffects;
        [Range(0f, 1f)] public float masterVolume;
        [Range(0f, 1f)] public float bgmVolume;
        [Range(0f, 1f)] public float sfxVolume;
    }

    [Serializable]
    private sealed class PercentControl
    {
        [SerializeField] private Transform root;
        [SerializeField] private Slider slider;
        [SerializeField] private Image fillImage;
        [SerializeField] private TMP_Text valueText;

        public void Configure(Transform controlRoot)
        {
            root = controlRoot;
            slider = null;
            fillImage = null;
            valueText = null;
            Resolve();
        }

        public void Resolve()
        {
            if (root == null)
                return;

            if (slider == null)
                slider = root.GetComponentInChildren<Slider>(true);

            if (valueText == null)
            {
                Transform label = FindDeepChild(root, "ValueText");
                if (label != null)
                    valueText = label.GetComponent<TMP_Text>();
            }

            if (fillImage == null)
            {
                Transform fill = FindDeepChild(root, "Fill");
                if (fill != null)
                    fillImage = fill.GetComponent<Image>();
            }
        }

        public void Bind(UnityAction<float> callback)
        {
            if (slider == null || callback == null)
                return;

            slider.onValueChanged.RemoveListener(callback);
            slider.onValueChanged.AddListener(callback);
        }

        public void Unbind(UnityAction<float> callback)
        {
            if (slider == null || callback == null)
                return;

            slider.onValueChanged.RemoveListener(callback);
        }

        public float Read(float fallback)
        {
            if (slider == null)
                return Mathf.Clamp01(fallback);

            if (Mathf.Approximately(slider.maxValue, slider.minValue))
                return Mathf.Clamp01(slider.value);

            return Mathf.Clamp01(Mathf.InverseLerp(slider.minValue, slider.maxValue, slider.value));
        }

        public void Write(float value)
        {
            value = Mathf.Clamp01(value);

            if (slider != null)
            {
                float sliderValue = Mathf.Lerp(slider.minValue, slider.maxValue, value);
                slider.SetValueWithoutNotify(sliderValue);
            }

            if (fillImage != null && fillImage.type == Image.Type.Filled)
                fillImage.fillAmount = value;

            if (valueText != null)
                valueText.text = Mathf.RoundToInt(value * 100f).ToString();
        }
    }

    [Header("Graphic")]
    [SerializeField] private TMP_Dropdown displayModeDropdown;
    [SerializeField] private Button previousDisplayModeButton;
    [SerializeField] private Button nextDisplayModeButton;
    [SerializeField] private Toggle vSyncToggle;
    [SerializeField] private Toggle screenEffectsToggle;

    [Header("Language")]
    [SerializeField] private Button previousLanguageButton;
    [SerializeField] private Button nextLanguageButton;
    [SerializeField] private TMP_Text selectedLanguageText;
    [SerializeField] private TMP_Text translatedByText;

    [Header("Audio")]
    [SerializeField] private PercentControl masterVolume = new PercentControl();
    [SerializeField] private PercentControl bgmVolume = new PercentControl();
    [SerializeField] private PercentControl sfxVolume = new PercentControl();

    [Header("State")]
    [SerializeField] private SettingsSnapshot defaultSettings = new SettingsSnapshot
    {
        windowMode = WindowMode.Fullscreen,
        frameRateLimit = FrameRateLimit.Unlimited,
        vSync = true,
        screenEffects = true,
        masterVolume = 1f,
        bgmVolume = 1f,
        sfxVolume = 1f
    };

    [Header("Events")]
    [SerializeField] private UnityEvent settingsApplied = new UnityEvent();

    private SettingsSnapshot committedSettings;
    private SettingsSnapshot draftSettings;
    private readonly List<Locale> availableLocales = new List<Locale>();
    private Coroutine languageInitializationRoutine;
    private bool isBound;
    private bool suppressCallbacks;

    public SettingsSnapshot DraftSettings => draftSettings;
    public SettingsSnapshot CommittedSettings => committedSettings;

    public void ConfigureControls(
        TMP_Dropdown displayMode,
        Toggle vSync,
        Toggle screenEffects,
        Button previousLanguage,
        Button nextLanguage,
        TMP_Text selectedLanguage,
        Transform masterVolumeRoot,
        Transform bgmVolumeRoot,
        Transform sfxVolumeRoot)
    {
        UnbindControls();

        displayModeDropdown = displayMode;
        vSyncToggle = vSync;
        screenEffectsToggle = screenEffects;
        previousLanguageButton = previousLanguage;
        nextLanguageButton = nextLanguage;
        selectedLanguageText = selectedLanguage;
        masterVolume.Configure(masterVolumeRoot);
        bgmVolume.Configure(bgmVolumeRoot);
        sfxVolume.Configure(sfxVolumeRoot);
        ResolveDisplayModeButtons();

        if (!Application.isPlaying)
            return;

        BeginEditing();
        BindControls();

        if (isActiveAndEnabled)
            StartLanguageInitialization();
    }

    private void Awake()
    {
        ResolveReferences();
        committedSettings = SettingsRuntimeState.HasSettings
            ? SettingsRuntimeState.CurrentSettings
            : Clamp(defaultSettings);
        SettingsRuntimeState.Apply(committedSettings);
        BeginEditing();
        BindControls();
    }

    private void OnEnable()
    {
        ResolveReferences();
        BeginEditing();
        BindControls();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        StartLanguageInitialization();
    }

    private void OnDisable()
    {
        UnbindControls();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        StopLanguageInitialization();
    }

    public void BeginEditing()
    {
        if (SettingsRuntimeState.HasSettings)
            committedSettings = Clamp(SettingsRuntimeState.CurrentSettings);

        draftSettings = committedSettings;
        RefreshControls();
    }

    public void Apply()
    {
        CaptureDraftFromControls();
        CommitDraftSettings(true);
        RefreshControls();
        settingsApplied.Invoke();
    }

    public void Cancel()
    {
        Close();
    }

    public void Close()
    {
        CaptureDraftFromControls();
        draftSettings = Clamp(draftSettings);
        committedSettings = draftSettings;
        SettingsRuntimeState.SaveWithoutApplying(committedSettings);
        RefreshControls();
    }

    public void SetCommittedSettings(SettingsSnapshot settings)
    {
        committedSettings = Clamp(settings);
        draftSettings = committedSettings;
        RefreshControls();
        SettingsRuntimeState.Apply(committedSettings);
        SettingsRuntimeState.SaveCurrentSettings();
    }

    private void ResolveReferences()
    {
        if (displayModeDropdown == null)
            displayModeDropdown = FindChildComponent<TMP_Dropdown>("DisplayDropdown");

        ResolveDisplayModeButtons();

        if (previousLanguageButton == null)
            previousLanguageButton = FindChildComponent<Button>("LeftButton");

        if (nextLanguageButton == null)
            nextLanguageButton = FindChildComponent<Button>("RightButton");

        if (selectedLanguageText == null)
            selectedLanguageText = FindChildComponent<TMP_Text>("SelectedLanguageText");

        if (translatedByText == null)
            translatedByText = FindChildComponent<TMP_Text>("TranslatedByText");

        masterVolume.Resolve();
        bgmVolume.Resolve();
        sfxVolume.Resolve();
    }

    private void BindControls()
    {
        if (isBound)
            return;

        if (displayModeDropdown != null)
            displayModeDropdown.onValueChanged.AddListener(HandleDisplayModeChanged);

        if (previousDisplayModeButton != null)
            previousDisplayModeButton.onClick.AddListener(SelectPreviousDisplayMode);

        if (nextDisplayModeButton != null)
            nextDisplayModeButton.onClick.AddListener(SelectNextDisplayMode);

        if (vSyncToggle != null)
            vSyncToggle.onValueChanged.AddListener(HandleVSyncChanged);

        if (screenEffectsToggle != null)
            screenEffectsToggle.onValueChanged.AddListener(HandleScreenEffectsChanged);

        if (previousLanguageButton != null)
            previousLanguageButton.onClick.AddListener(SelectPreviousLanguage);

        if (nextLanguageButton != null)
            nextLanguageButton.onClick.AddListener(SelectNextLanguage);

        masterVolume.Bind(HandleMasterVolumeChanged);
        bgmVolume.Bind(HandleBgmVolumeChanged);
        sfxVolume.Bind(HandleSfxVolumeChanged);

        isBound = true;
    }

    private void UnbindControls()
    {
        if (!isBound)
            return;

        if (displayModeDropdown != null)
            displayModeDropdown.onValueChanged.RemoveListener(HandleDisplayModeChanged);

        if (previousDisplayModeButton != null)
            previousDisplayModeButton.onClick.RemoveListener(SelectPreviousDisplayMode);

        if (nextDisplayModeButton != null)
            nextDisplayModeButton.onClick.RemoveListener(SelectNextDisplayMode);

        if (vSyncToggle != null)
            vSyncToggle.onValueChanged.RemoveListener(HandleVSyncChanged);

        if (screenEffectsToggle != null)
            screenEffectsToggle.onValueChanged.RemoveListener(HandleScreenEffectsChanged);

        if (previousLanguageButton != null)
            previousLanguageButton.onClick.RemoveListener(SelectPreviousLanguage);

        if (nextLanguageButton != null)
            nextLanguageButton.onClick.RemoveListener(SelectNextLanguage);

        masterVolume.Unbind(HandleMasterVolumeChanged);
        bgmVolume.Unbind(HandleBgmVolumeChanged);
        sfxVolume.Unbind(HandleSfxVolumeChanged);

        isBound = false;
    }

    private void CaptureDraftFromControls()
    {
        if (displayModeDropdown != null)
            draftSettings.windowMode = ToWindowMode(displayModeDropdown.value);

        if (vSyncToggle != null)
            draftSettings.vSync = vSyncToggle.isOn;

        draftSettings.masterVolume = masterVolume.Read(draftSettings.masterVolume);
        draftSettings.bgmVolume = bgmVolume.Read(draftSettings.bgmVolume);
        draftSettings.sfxVolume = sfxVolume.Read(draftSettings.sfxVolume);

        if (screenEffectsToggle != null)
            draftSettings.screenEffects = screenEffectsToggle.isOn;

        draftSettings = Clamp(draftSettings);
    }

    private void RefreshControls()
    {
        suppressCallbacks = true;

        RefreshDropdownOptions();

        if (displayModeDropdown != null)
            displayModeDropdown.SetValueWithoutNotify((int)draftSettings.windowMode);

        if (vSyncToggle != null)
            vSyncToggle.SetIsOnWithoutNotify(draftSettings.vSync);

        if (screenEffectsToggle != null)
            screenEffectsToggle.SetIsOnWithoutNotify(draftSettings.screenEffects);

        masterVolume.Write(draftSettings.masterVolume);
        bgmVolume.Write(draftSettings.bgmVolume);
        sfxVolume.Write(draftSettings.sfxVolume);

        if (displayModeDropdown != null)
            displayModeDropdown.RefreshShownValue();

        suppressCallbacks = false;
    }

    private void HandleDisplayModeChanged(int value)
    {
        if (suppressCallbacks)
            return;

        draftSettings.windowMode = ToWindowMode(value);
        ApplyDraftSettings();
    }

    private void SelectPreviousDisplayMode()
    {
        SelectDisplayModeOffset(-1);
    }

    private void SelectNextDisplayMode()
    {
        SelectDisplayModeOffset(1);
    }

    private void SelectDisplayModeOffset(int offset)
    {
        if (displayModeDropdown == null || displayModeDropdown.options.Count == 0)
            return;

        int optionCount = displayModeDropdown.options.Count;
        int nextValue =
            (displayModeDropdown.value + offset + optionCount) % optionCount;
        displayModeDropdown.SetValueWithoutNotify(nextValue);
        displayModeDropdown.RefreshShownValue();
        draftSettings.windowMode = ToWindowMode(nextValue);
        ApplyDraftSettings();
    }

    private void HandleVSyncChanged(bool value)
    {
        if (suppressCallbacks)
            return;

        draftSettings.vSync = value;
        ApplyDraftSettings();
    }

    private void HandleScreenEffectsChanged(bool value)
    {
        if (suppressCallbacks)
            return;

        draftSettings.screenEffects = value;
        ApplyDraftSettings();
    }

    private void HandleMasterVolumeChanged(float value)
    {
        if (suppressCallbacks)
            return;

        draftSettings.masterVolume = masterVolume.Read(value);
        masterVolume.Write(draftSettings.masterVolume);
        ApplyDraftSettings();
    }

    private void HandleBgmVolumeChanged(float value)
    {
        if (suppressCallbacks)
            return;

        draftSettings.bgmVolume = bgmVolume.Read(value);
        bgmVolume.Write(draftSettings.bgmVolume);
        ApplyDraftSettings();
    }

    private void HandleSfxVolumeChanged(float value)
    {
        if (suppressCallbacks)
            return;

        draftSettings.sfxVolume = sfxVolume.Read(value);
        sfxVolume.Write(draftSettings.sfxVolume);
        ApplyDraftSettings();
    }

    private void ApplyDraftSettings()
    {
        CommitDraftSettings(false);
    }

    private void CommitDraftSettings(bool persist)
    {
        draftSettings = Clamp(draftSettings);
        committedSettings = draftSettings;
        SettingsRuntimeState.Apply(committedSettings);
        if (persist)
            SettingsRuntimeState.SaveCurrentSettings();
    }

    private void SelectPreviousLanguage()
    {
        SelectLanguageOffset(-1);
    }

    private void SelectNextLanguage()
    {
        SelectLanguageOffset(1);
    }

    private void SelectLanguageOffset(int offset)
    {
        RefreshAvailableLocales();

        if (availableLocales.Count == 0)
        {
            RefreshLanguageSelector();
            return;
        }

        int selectedIndex = GetSelectedLocaleIndex();
        if (selectedIndex < 0)
            selectedIndex = 0;

        int nextIndex = (selectedIndex + offset + availableLocales.Count) % availableLocales.Count;
        Locale nextLocale = availableLocales[nextIndex];
        if (nextLocale != null && LocalizationSettings.SelectedLocale != nextLocale)
        {
            LocalizationSettings.SelectedLocale = nextLocale;
            SettingsRuntimeState.SaveLocale(nextLocale);
        }

        RefreshLanguageSelector();
    }

    private void HandleSelectedLocaleChanged(Locale locale)
    {
        RefreshDropdownOptions();
        RefreshLanguageSelector();
    }

    private void StartLanguageInitialization()
    {
        StopLanguageInitialization();
        RefreshTranslationCredit(null);
        languageInitializationRoutine = StartCoroutine(InitializeLanguageSelector());
    }

    private void StopLanguageInitialization()
    {
        if (languageInitializationRoutine == null)
            return;

        StopCoroutine(languageInitializationRoutine);
        languageInitializationRoutine = null;
    }

    private IEnumerator InitializeLanguageSelector()
    {
        yield return LocalizationSettings.InitializationOperation;
        languageInitializationRoutine = null;
        RefreshDropdownOptions();
        RefreshLanguageSelector();
    }

    private void RefreshDropdownOptions()
    {
        RefreshDropdownOptions(displayModeDropdown, DisplayModeOptionKeys, DisplayModeFallbacks);
    }

    private static void RefreshDropdownOptions(TMP_Dropdown dropdown, IReadOnlyList<string> keys, IReadOnlyList<string> fallbacks)
    {
        if (dropdown == null || keys == null || fallbacks == null)
            return;

        int optionCount = Mathf.Min(keys.Count, fallbacks.Count);
        int selectedValue = dropdown.value;

        dropdown.options.Clear();
        for (int i = 0; i < optionCount; i++)
            dropdown.options.Add(new TMP_Dropdown.OptionData(GetLocalizedText(keys[i], fallbacks[i])));

        if (optionCount > 0)
            dropdown.SetValueWithoutNotify(Mathf.Clamp(selectedValue, 0, optionCount - 1));

        dropdown.RefreshShownValue();
    }

    private static string GetLocalizedText(string key, string fallback)
    {
        if (LocalizationSettings.HasSettings && LocalizationSettings.StringDatabase != null)
        {
            string localizedText = LocalizationSettings.StringDatabase.GetLocalizedString(OSTableGuid, key);
            if (!string.IsNullOrWhiteSpace(localizedText))
                return localizedText;
        }

        return fallback;
    }

    private void RefreshLanguageSelector()
    {
        RefreshAvailableLocales();

        Locale selectedLocale = LocalizationSettings.SelectedLocale;
        if (selectedLanguageText != null)
            selectedLanguageText.text = GetLocaleDisplayName(selectedLocale);

        RefreshTranslationCredit(selectedLocale);

        bool canSelectLanguage = availableLocales.Count > 1;
        if (previousLanguageButton != null)
            previousLanguageButton.interactable = canSelectLanguage;

        if (nextLanguageButton != null)
            nextLanguageButton.interactable = canSelectLanguage;
    }

    private void RefreshTranslationCredit(Locale locale)
    {
        if (translatedByText == null)
            return;

        bool isRussian = locale != null
            && string.Equals(locale.Identifier.Code, "ru", StringComparison.OrdinalIgnoreCase);
        translatedByText.text = isRussian ? "Перевод: pol4rcat" : string.Empty;
        translatedByText.gameObject.SetActive(isRussian);
    }

    private void RefreshAvailableLocales()
    {
        availableLocales.Clear();

        if (!LocalizationSettings.HasSettings || LocalizationSettings.AvailableLocales == null)
            return;

        IList<Locale> locales = LocalizationSettings.AvailableLocales.Locales;
        if (locales == null)
            return;

        for (int i = 0; i < locales.Count; i++)
        {
            if (locales[i] != null)
                availableLocales.Add(locales[i]);
        }
    }

    private int GetSelectedLocaleIndex()
    {
        Locale selectedLocale = LocalizationSettings.SelectedLocale;
        if (selectedLocale == null)
            return -1;

        for (int i = 0; i < availableLocales.Count; i++)
        {
            Locale locale = availableLocales[i];
            if (locale == selectedLocale || locale.Identifier.Equals(selectedLocale.Identifier))
                return i;
        }

        return -1;
    }

    private static string GetLocaleDisplayName(Locale locale)
    {
        if (locale == null)
            return string.Empty;

        string localeCode = locale.Identifier.Code;
        if (string.Equals(localeCode, "zh-Hans", StringComparison.OrdinalIgnoreCase))
            return "简体中文";

        if (string.Equals(localeCode, "zh-Hant", StringComparison.OrdinalIgnoreCase))
            return "繁體中文";

        if (locale.Identifier.CultureInfo != null && !string.IsNullOrWhiteSpace(locale.Identifier.CultureInfo.NativeName))
            return locale.Identifier.CultureInfo.NativeName;

        if (!string.IsNullOrWhiteSpace(locale.LocaleName))
            return locale.LocaleName;

        if (!string.IsNullOrWhiteSpace(locale.Identifier.Code))
            return locale.Identifier.Code;

        return locale.name;
    }

    private static SettingsSnapshot Clamp(SettingsSnapshot settings)
    {
        settings.windowMode = ToWindowMode((int)settings.windowMode);
        settings.frameRateLimit = FrameRateLimit.Unlimited;
        settings.masterVolume = Mathf.Clamp01(settings.masterVolume);
        settings.bgmVolume = Mathf.Clamp01(settings.bgmVolume);
        settings.sfxVolume = Mathf.Clamp01(settings.sfxVolume);
        return settings;
    }

    private static WindowMode ToWindowMode(int value)
    {
        if (Enum.IsDefined(typeof(WindowMode), value))
            return (WindowMode)value;

        return WindowMode.Borderless;
    }

    private void ResolveDisplayModeButtons()
    {
        if (previousDisplayModeButton == null)
        {
            previousDisplayModeButton =
                FindChildComponent<Button>("PreviousDisplayButton");
        }

        if (nextDisplayModeButton == null)
        {
            nextDisplayModeButton =
                FindChildComponent<Button>("NextDisplayButton");
        }
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform child = FindDeepChild(transform, childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private static Transform FindDeepChild(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName)
                return child;

            Transform found = FindDeepChild(child, childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
