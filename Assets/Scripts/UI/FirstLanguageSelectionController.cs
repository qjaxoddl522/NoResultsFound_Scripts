using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasGroup))]
[DefaultExecutionOrder(1000)]
public sealed class FirstLanguageSelectionController : MonoBehaviour
{
    private const string ViewName = "FirstLanguageSelectionView";
    private const string SettingsViewName = "TitleSettingsView";
    private const string SettingsColumnName = "SettingsColumn";
    private const string SelectionColumnName = "FirstLanguageSelectionColumn";
    private const string LanguageHeaderName = "LanguageHeader";
    private const string LanguageRowName = "Language";
    private const string BackButtonName = "BackButton";
    private const string ConfirmButtonName = "ConfirmButton";
    private const string PreviousButtonName = "LeftButton";
    private const string NextButtonName = "RightButton";
    private const string SelectedLanguageTextName = "SelectedLanguageText";

    [Header("Presentation")]
    [SerializeField, Min(0.01f)] private float fadeInDuration = 0.55f;

    private static readonly System.Guid TitleTableGuid =
        new System.Guid("d3f1b6a4c8e2497fa021bd6ce0e6a901");
    private static readonly System.Guid OSTableGuid =
        new System.Guid("efdbdb1b9f42235478989c816e20de51");

    private readonly List<Locale> availableLocales = new List<Locale>();

    private CanvasGroup viewCanvasGroup;
    private CanvasGroup mainMenuCanvasGroup;
    private CanvasGroup mainButtonsCanvasGroup;
    private CanvasGroup searchWindowCanvasGroup;
    private Button previousLanguageButton;
    private Button nextLanguageButton;
    private Button confirmButton;
    private TMP_Text selectedLanguageText;
    private Coroutine initializationRoutine;
    private Coroutine fadeRoutine;
    private bool requiresSelection;
    private bool presentationStarted;
    private bool menuStateCaptured;
    private float originalMenuAlpha = 1f;
    private bool originalMenuInteractable = true;
    private bool originalMenuBlocksRaycasts = true;
    private bool mainButtonsStateCaptured;
    private float originalMainButtonsAlpha = 1f;
    private bool originalMainButtonsInteractable = true;
    private bool originalMainButtonsBlocksRaycasts = true;
    private bool searchWindowStateCaptured;
    private float originalSearchWindowAlpha = 1f;

    private void Awake()
    {
        gameObject.name = ViewName;
        viewCanvasGroup = GetComponent<CanvasGroup>();
        ResolveMainMenuCanvasGroup();
        CaptureMainMenuState();
        SetViewVisible(false);

        requiresSelection = !PlayerProgressMetaSaveService.HasSelectedLocale();
        if (!requiresSelection)
        {
            RestoreMainMenuState();
            return;
        }

        BlockMainMenu();
        if (!BuildViewFromSettingsTemplate())
        {
            Debug.LogWarning(
                $"[{nameof(FirstLanguageSelectionController)}] Could not build the first-language "
                + "selection view from TitleSettingsView. The title menu will remain available.",
                this);
            requiresSelection = false;
            RestoreMainMenuState();
            return;
        }

        WireButtons();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        initializationRoutine = StartCoroutine(InitializeSelection());
    }

    private void LateUpdate()
    {
        if (requiresSelection)
            BlockMainMenu();
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        UnwireButtons();
        TitleSearchWindowView.ClearProgrammaticText(this);

        if (initializationRoutine != null)
            StopCoroutine(initializationRoutine);

        if (fadeRoutine != null)
            StopCoroutine(fadeRoutine);
    }

    private IEnumerator InitializeSelection()
    {
        yield return LocalizationSettings.InitializationOperation;
        initializationRoutine = null;

        RefreshAvailableLocales();
        if (availableLocales.Count == 0 || LocalizationSettings.SelectedLocale == null)
        {
            Debug.LogWarning(
                $"[{nameof(FirstLanguageSelectionController)}] No selectable Locale is available. "
                + "The title menu will remain available.",
                this);
            requiresSelection = false;
            SetViewVisible(false);
            RestoreMainMenuState();
            yield break;
        }

        RefreshLanguageSelector();
        transform.SetAsLastSibling();
        BeginFadeIn();

        if (EventSystem.current != null && confirmButton != null)
            EventSystem.current.SetSelectedGameObject(confirmButton.gameObject);
    }

    private bool BuildViewFromSettingsTemplate()
    {
        Transform titleCanvas = transform.parent;
        Transform settingsView = FindDeepChild(titleCanvas, SettingsViewName);
        Transform settingsColumn = FindDeepChild(settingsView, SettingsColumnName);
        if (settingsColumn == null)
            return false;

        Transform existingColumn = FindDeepChild(transform, SelectionColumnName);
        GameObject columnObject;
        if (existingColumn != null)
        {
            columnObject = existingColumn.gameObject;
        }
        else
        {
            columnObject = Instantiate(settingsColumn.gameObject, transform, false);
            columnObject.name = SelectionColumnName;
        }

        KeepOnlySelectionControls(columnObject.transform);
        ConfigureSelectionLayout(columnObject.transform);
        ResolveSelectionControls(columnObject.transform);
        ConfigureLocalizedLabels(columnObject.transform);
        return previousLanguageButton != null
            && nextLanguageButton != null
            && selectedLanguageText != null
            && confirmButton != null;
    }

    private static void KeepOnlySelectionControls(Transform column)
    {
        for (int i = column.childCount - 1; i >= 0; i--)
        {
            Transform child = column.GetChild(i);
            bool keep = child.name == LanguageHeaderName
                || child.name == LanguageRowName
                || child.name == BackButtonName
                || child.name == ConfirmButtonName;
            if (keep)
                continue;

            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }

    private static void ConfigureSelectionLayout(Transform column)
    {
        RectTransform columnRect = column as RectTransform;
        if (columnRect != null)
            columnRect.anchoredPosition = new Vector2(103f, -260f);

        SetAnchoredPosition(FindDirectChild(column, LanguageHeaderName), 0f, 0f);
        SetAnchoredPosition(FindDirectChild(column, LanguageRowName), 0f, -56f);

        Transform confirm = FindDirectChild(column, ConfirmButtonName)
            ?? FindDirectChild(column, BackButtonName);
        if (confirm is RectTransform confirmRect)
        {
            confirmRect.name = ConfirmButtonName;
            confirmRect.anchorMin = Vector2.up;
            confirmRect.anchorMax = Vector2.up;
            confirmRect.pivot = Vector2.up;
            confirmRect.anchoredPosition = new Vector2(0f, -144f);
        }
    }

    private void ResolveSelectionControls(Transform column)
    {
        Transform previous = FindDeepChild(column, PreviousButtonName);
        Transform next = FindDeepChild(column, NextButtonName);
        Transform selected = FindDeepChild(column, SelectedLanguageTextName);
        Transform confirm = FindDeepChild(column, ConfirmButtonName);

        previousLanguageButton = previous != null ? previous.GetComponent<Button>() : null;
        nextLanguageButton = next != null ? next.GetComponent<Button>() : null;
        selectedLanguageText = selected != null ? selected.GetComponent<TMP_Text>() : null;
        confirmButton = confirm != null ? confirm.GetComponent<Button>() : null;
    }

    private static void ConfigureLocalizedLabels(Transform column)
    {
        Transform header = FindDeepChild(column, LanguageHeaderName);
        TitleLocalizedText headerLocalization = header != null
            ? header.GetComponent<TitleLocalizedText>()
            : null;
        headerLocalization?.Configure(
            OSTableGuid,
            "settings.language_header",
            "언어 / Language");

        Transform confirm = FindDeepChild(column, ConfirmButtonName);
        TitleLocalizedText confirmLocalization = confirm != null
            ? confirm.GetComponentInChildren<TitleLocalizedText>(true)
            : null;
        confirmLocalization?.Configure(
            TitleTableGuid,
            "title.confirm_language",
            "확인");
    }

    private void WireButtons()
    {
        previousLanguageButton.onClick.RemoveListener(SelectPreviousLanguage);
        previousLanguageButton.onClick.AddListener(SelectPreviousLanguage);
        nextLanguageButton.onClick.RemoveListener(SelectNextLanguage);
        nextLanguageButton.onClick.AddListener(SelectNextLanguage);
        confirmButton.onClick.RemoveListener(ConfirmSelection);
        confirmButton.onClick.AddListener(ConfirmSelection);
    }

    private void UnwireButtons()
    {
        if (previousLanguageButton != null)
            previousLanguageButton.onClick.RemoveListener(SelectPreviousLanguage);

        if (nextLanguageButton != null)
            nextLanguageButton.onClick.RemoveListener(SelectNextLanguage);

        if (confirmButton != null)
            confirmButton.onClick.RemoveListener(ConfirmSelection);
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
            return;

        int selectedIndex = GetSelectedLocaleIndex();
        if (selectedIndex < 0)
            selectedIndex = 0;

        int nextIndex = (selectedIndex + offset + availableLocales.Count)
            % availableLocales.Count;
        Locale nextLocale = availableLocales[nextIndex];
        if (nextLocale != null)
            LocalizationSettings.SelectedLocale = nextLocale;

        RefreshLanguageSelector();
    }

    private void ConfirmSelection()
    {
        Locale selectedLocale = LocalizationSettings.SelectedLocale;
        if (selectedLocale == null)
            return;

        SettingsRuntimeState.SaveLocale(selectedLocale);
        requiresSelection = false;
        StopFadeRoutine();
        TitleSearchWindowView.ClearProgrammaticText(this);
        SetViewVisible(false);
        RestoreMainMenuState();

        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        RefreshLanguageSelector();
    }

    private void RefreshLanguageSelector()
    {
        RefreshAvailableLocales();
        Locale selectedLocale = LocalizationSettings.SelectedLocale;
        string displayName = GetLocaleDisplayName(selectedLocale);
        if (selectedLanguageText != null)
            selectedLanguageText.text = displayName;

        if (requiresSelection && selectedLocale != null)
            TitleSearchWindowView.ShowProgrammaticText(this, displayName);

        bool canChange = availableLocales.Count > 1;
        if (previousLanguageButton != null)
            previousLanguageButton.interactable = canChange;

        if (nextLanguageButton != null)
            nextLanguageButton.interactable = canChange;

        if (confirmButton != null)
            confirmButton.interactable = selectedLocale != null;
    }

    private void RefreshAvailableLocales()
    {
        availableLocales.Clear();
        if (!LocalizationSettings.HasSettings
            || LocalizationSettings.AvailableLocales == null)
        {
            return;
        }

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
            if (locale == selectedLocale
                || locale.Identifier.Equals(selectedLocale.Identifier))
            {
                return i;
            }
        }

        return -1;
    }

    private static string GetLocaleDisplayName(Locale locale)
    {
        if (locale == null)
            return string.Empty;

        string localeCode = locale.Identifier.Code;
        if (string.Equals(localeCode, "zh-Hans", System.StringComparison.OrdinalIgnoreCase))
            return "简体中文";

        if (string.Equals(localeCode, "zh-Hant", System.StringComparison.OrdinalIgnoreCase))
            return "繁體中文";

        if (locale.Identifier.CultureInfo != null
            && !string.IsNullOrWhiteSpace(locale.Identifier.CultureInfo.NativeName))
        {
            return locale.Identifier.CultureInfo.NativeName;
        }

        if (!string.IsNullOrWhiteSpace(locale.LocaleName))
            return locale.LocaleName;

        return locale.Identifier.Code;
    }

    private void ResolveMainMenuCanvasGroup()
    {
        Transform menu = FindDeepChild(transform.parent, "Menu");
        mainMenuCanvasGroup = menu != null ? menu.GetComponent<CanvasGroup>() : null;

        Transform mainButtons = FindDeepChild(menu, "MainButtons");
        if (mainButtons != null)
        {
            mainButtonsCanvasGroup = mainButtons.GetComponent<CanvasGroup>();
            if (mainButtonsCanvasGroup == null)
                mainButtonsCanvasGroup = mainButtons.gameObject.AddComponent<CanvasGroup>();
        }

        Transform searchWindow = FindDeepChild(menu, "TitleSearchBar");
        searchWindowCanvasGroup = searchWindow != null
            ? searchWindow.GetComponent<CanvasGroup>()
            : null;
    }

    private void CaptureMainMenuState()
    {
        if (menuStateCaptured || mainMenuCanvasGroup == null)
            return;

        menuStateCaptured = true;
        originalMenuAlpha = mainMenuCanvasGroup.alpha;
        originalMenuInteractable = mainMenuCanvasGroup.interactable;
        originalMenuBlocksRaycasts = mainMenuCanvasGroup.blocksRaycasts;

        if (mainButtonsCanvasGroup != null)
        {
            mainButtonsStateCaptured = true;
            originalMainButtonsAlpha = mainButtonsCanvasGroup.alpha;
            originalMainButtonsInteractable = mainButtonsCanvasGroup.interactable;
            originalMainButtonsBlocksRaycasts = mainButtonsCanvasGroup.blocksRaycasts;
        }

        if (searchWindowCanvasGroup != null)
        {
            searchWindowStateCaptured = true;
            originalSearchWindowAlpha = searchWindowCanvasGroup.alpha;
        }
    }

    private void BlockMainMenu()
    {
        if (mainMenuCanvasGroup == null)
            return;

        mainMenuCanvasGroup.alpha = originalMenuAlpha;
        mainMenuCanvasGroup.interactable = false;
        mainMenuCanvasGroup.blocksRaycasts = false;

        if (mainButtonsCanvasGroup != null)
        {
            mainButtonsCanvasGroup.alpha = 0f;
            mainButtonsCanvasGroup.interactable = false;
            mainButtonsCanvasGroup.blocksRaycasts = false;
        }

        if (searchWindowCanvasGroup != null && !presentationStarted)
            searchWindowCanvasGroup.alpha = 0f;
    }

    private void RestoreMainMenuState()
    {
        if (!menuStateCaptured || mainMenuCanvasGroup == null)
            return;

        mainMenuCanvasGroup.alpha = originalMenuAlpha;
        mainMenuCanvasGroup.interactable = originalMenuInteractable;
        mainMenuCanvasGroup.blocksRaycasts = originalMenuBlocksRaycasts;

        if (mainButtonsStateCaptured && mainButtonsCanvasGroup != null)
        {
            mainButtonsCanvasGroup.alpha = originalMainButtonsAlpha;
            mainButtonsCanvasGroup.interactable = originalMainButtonsInteractable;
            mainButtonsCanvasGroup.blocksRaycasts = originalMainButtonsBlocksRaycasts;
        }

        if (searchWindowStateCaptured && searchWindowCanvasGroup != null)
            searchWindowCanvasGroup.alpha = originalSearchWindowAlpha;
    }

    private void BeginFadeIn()
    {
        StopFadeRoutine();
        presentationStarted = true;
        SetViewVisible(false);
        if (searchWindowCanvasGroup != null)
            searchWindowCanvasGroup.alpha = 0f;

        fadeRoutine = StartCoroutine(FadeInView());
    }

    private IEnumerator FadeInView()
    {
        float duration = Mathf.Max(0.01f, fadeInDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float eased = progress * progress * (3f - 2f * progress);
            viewCanvasGroup.alpha = eased;
            if (searchWindowCanvasGroup != null)
                searchWindowCanvasGroup.alpha = originalSearchWindowAlpha * eased;
            yield return null;
        }

        viewCanvasGroup.alpha = 1f;
        viewCanvasGroup.interactable = true;
        viewCanvasGroup.blocksRaycasts = true;
        if (searchWindowCanvasGroup != null)
            searchWindowCanvasGroup.alpha = originalSearchWindowAlpha;
        fadeRoutine = null;
    }

    private void StopFadeRoutine()
    {
        if (fadeRoutine == null)
            return;

        StopCoroutine(fadeRoutine);
        fadeRoutine = null;
    }

    private void SetViewVisible(bool visible)
    {
        if (viewCanvasGroup == null)
            return;

        viewCanvasGroup.alpha = visible ? 1f : 0f;
        viewCanvasGroup.interactable = visible;
        viewCanvasGroup.blocksRaycasts = visible;
    }

    private static void SetAnchoredPosition(Transform target, float x, float y)
    {
        if (target is RectTransform rectTransform)
            rectTransform.anchoredPosition = new Vector2(x, y);
    }

    private static Transform FindDirectChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName)
                return child;
        }

        return null;
    }

    private static Transform FindDeepChild(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDeepChild(root.GetChild(i), childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
