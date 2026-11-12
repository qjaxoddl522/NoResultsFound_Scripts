using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TitleSettingsMenuController : MonoBehaviour
{
    private static readonly Guid TitleTableGuid = new Guid("d3f1b6a4c8e2497fa021bd6ce0e6a901");
    private static readonly Guid OSTableGuid = new Guid("efdbdb1b9f42235478989c816e20de51");

    private const float SettingsColumnWidth = 650f;
    private const float SettingsColumnHeight = 820f;

    [Header("Transition")]
    [SerializeField, Min(0.01f)] private float transitionDuration = 0.38f;
    [SerializeField, Min(0.01f)] private float mainFadeDuration = 0.24f;
    [SerializeField, Min(0f)] private float settingsFadeDelay = 0.10f;
    [SerializeField, Min(0.01f)] private float settingsFadeDuration = 0.28f;
    [SerializeField] private float slideDistance = 20f;
    [SerializeField, Range(0f, 1f)] private float searchWindowSettingsAlpha = 0.16f;
    [SerializeField] private AnimationCurve transitionCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(1f, 1f, 0f, 0f));

    [Header("Scene References")]
    [SerializeField] private RectTransform titleCanvas;
    [SerializeField] private RectTransform mainMenuRoot;
    [SerializeField] private CanvasGroup mainMenuCanvasGroup;
    [SerializeField] private TitleSaveDataMenuController saveDataMenuController;
    [SerializeField] private GameObject developersPanel;
    [SerializeField] private Button settingsButton;

    // These objects live inside a prefab instance. Keeping them as serialized scene
    // references can resolve to the prefab asset itself instead of the scene instance.
    // Always resolve them from TitleMenuCanvas at runtime.
    private RectTransform settingsRoot;
    private CanvasGroup settingsCanvasGroup;
    private SettingsWindowController settingsWindowController;
    private RectTransform mainButtonsRoot;
    private CanvasGroup mainButtonsCanvasGroup;
    private Vector2 mainButtonsRestPosition;
    private CanvasGroup searchWindowCanvasGroup;
    private Button backButton;
    private Selectable firstSettingsControl;

    [Header("Layout Rest Positions")]
    [SerializeField] private Vector2 mainMenuRestPosition = Vector2.zero;
    [SerializeField] private Vector2 settingsRestPosition = Vector2.zero;

    private TMP_Text titleTextTemplate;

    private Coroutine transitionRoutine;
    private float transitionProgress;
    private bool targetOpen;
    private bool isInitialized;

    public bool IsOpen => targetOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ResetControllersAfterSceneLoad()
    {
        TitleSettingsMenuController[] controllers = FindObjectsByType<TitleSettingsMenuController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < controllers.Length; i++)
            controllers[i].ResetToClosedState();
    }

    private void Awake()
    {
        ResetToClosedState();
    }

    private void Update()
    {
        if ((targetOpen || transitionProgress > 0.001f) && Input.GetKeyDown(KeyCode.Escape))
            CloseSettings();
    }

    private void OnDisable()
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }
    }

    public void OpenSettings()
    {
        Initialize();
        if (!isInitialized || targetOpen)
            return;

        targetOpen = true;

        if (saveDataMenuController != null)
            saveDataMenuController.CloseLoadDataSelection();

        if (developersPanel != null)
            developersPanel.SetActive(false);

        if (mainMenuRoot != null && !mainMenuRoot.gameObject.activeSelf)
            mainMenuRoot.gameObject.SetActive(true);

        settingsWindowController?.BeginEditing();
        ClearSelection();
        BeginTransition();
    }

    public void CloseSettings()
    {
        Initialize();
        if (!isInitialized || (!targetOpen && transitionProgress <= 0.001f))
            return;

        targetOpen = false;
        settingsWindowController?.Close();

        if (mainMenuRoot != null && !mainMenuRoot.gameObject.activeSelf)
            mainMenuRoot.gameObject.SetActive(true);

        ClearSelection();
        BeginTransition();
    }

    public void ToggleSettings()
    {
        if (targetOpen)
            CloseSettings();
        else
            OpenSettings();
    }

    private void Initialize()
    {
        if (isInitialized)
            return;

        ResolveSceneReferences();
        if (titleCanvas == null || mainMenuRoot == null || settingsRoot == null ||
            settingsCanvasGroup == null || settingsWindowController == null)
        {
            Debug.LogWarning(
                $"{nameof(TitleSettingsMenuController)} is missing its serialized title settings prefab references.",
                this);
            return;
        }

        mainMenuCanvasGroup = GetOrAddComponent<CanvasGroup>(mainMenuRoot.gameObject);
        mainButtonsCanvasGroup = mainButtonsRoot != null
            ? GetOrAddComponent<CanvasGroup>(mainButtonsRoot.gameObject)
            : null;
        if (mainButtonsRoot != null)
            mainButtonsRestPosition = mainButtonsRoot.anchoredPosition;

        WireBackButton();

        transitionProgress = 0f;
        targetOpen = false;
        ApplyTransitionVisuals();
        SetGroupsInteractable(true, false);
        isInitialized = true;
    }

    private void ResetToClosedState()
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        isInitialized = false;
        ResolveSceneReferences();

        if (mainMenuRoot != null && !mainMenuRoot.gameObject.activeSelf)
            mainMenuRoot.gameObject.SetActive(true);

        if (developersPanel != null)
            developersPanel.SetActive(false);

        Initialize();
        if (!isInitialized)
            return;

        transitionProgress = 0f;
        targetOpen = false;
        ApplyTransitionVisuals();
        SetGroupsInteractable(true, false);
    }

    private void ResolveSceneReferences()
    {
        if (!IsLoadedSceneObject(titleCanvas))
            titleCanvas = FindDeepChild(transform, "TitleMenuCanvas") as RectTransform;

        if (titleCanvas == null)
            return;

        if (!IsLoadedSceneObject(mainMenuRoot) || !mainMenuRoot.IsChildOf(titleCanvas))
            mainMenuRoot = FindDeepChild(titleCanvas, "Menu") as RectTransform;

        mainButtonsRoot = mainMenuRoot != null
            ? FindDeepChild(mainMenuRoot, "MainButtons") as RectTransform
            : null;
        Transform searchWindow = mainMenuRoot != null
            ? FindDeepChild(mainMenuRoot, "TitleSearchBar")
            : null;
        searchWindowCanvasGroup = searchWindow != null
            ? searchWindow.GetComponent<CanvasGroup>()
            : null;

        RectTransform resolvedSettingsRoot =
            FindDeepChild(titleCanvas, "TitleSettingsView") as RectTransform;
        settingsRoot = IsLoadedSceneObject(resolvedSettingsRoot)
            ? resolvedSettingsRoot
            : null;
        settingsCanvasGroup = settingsRoot != null
            ? settingsRoot.GetComponent<CanvasGroup>()
            : null;
        settingsWindowController = settingsRoot != null
            ? settingsRoot.GetComponent<SettingsWindowController>()
            : null;

        if (settingsButton == null)
        {
            Transform settingsButtonTransform = FindDeepChild(titleCanvas, "SettingButton");
            settingsButton = settingsButtonTransform != null
                ? settingsButtonTransform.GetComponent<Button>()
                : null;
        }

        if (settingsButton != null)
            titleTextTemplate = settingsButton.GetComponentInChildren<TMP_Text>(true);

        if (developersPanel == null)
        {
            Transform developersTransform = FindDeepChild(titleCanvas, "DevelopersPanel");
            developersPanel = developersTransform != null ? developersTransform.gameObject : null;
        }

        if (saveDataMenuController == null)
            saveDataMenuController = GetComponent<TitleSaveDataMenuController>();

        if (saveDataMenuController == null)
            saveDataMenuController = GetComponentInParent<TitleSaveDataMenuController>();

        backButton = null;
        firstSettingsControl = null;
        if (settingsRoot != null)
        {
            Transform backTransform = FindDeepChild(settingsRoot, "BackButton");
            backButton = backTransform != null ? backTransform.GetComponent<Button>() : null;

            Transform firstControlTransform = FindDeepChild(settingsRoot, "Slider");
            firstSettingsControl = firstControlTransform != null
                ? firstControlTransform.GetComponent<Selectable>()
                : null;
        }
    }

    private static bool IsLoadedSceneObject(Component component)
    {
        return component != null &&
               component.gameObject.scene.IsValid() &&
               component.gameObject.scene.isLoaded;
    }

    private void WireBackButton()
    {
        if (backButton == null)
            return;

        backButton.onClick.RemoveListener(CloseSettings);
        backButton.onClick.AddListener(CloseSettings);
    }

#if UNITY_EDITOR
    public RectTransform EditorCreateSettingsView()
    {
        ResolveSceneReferences();
        if (titleCanvas == null || mainMenuRoot == null)
            return null;

        RectTransform existing = FindDeepChild(titleCanvas, "TitleSettingsView") as RectTransform;
        if (existing != null)
        {
            EditorAssignSettingsView(existing);
            return existing;
        }

        BuildSettingsView();
        return settingsRoot;
    }

    public void EditorAssignSettingsView(RectTransform viewRoot)
    {
        settingsRoot = viewRoot;
        settingsCanvasGroup = settingsRoot != null
            ? settingsRoot.GetComponent<CanvasGroup>()
            : null;
        settingsWindowController = settingsRoot != null
            ? settingsRoot.GetComponent<SettingsWindowController>()
            : null;

        backButton = null;
        firstSettingsControl = null;
        if (settingsRoot != null)
        {
            settingsRestPosition = settingsRoot.anchoredPosition;

            Transform backTransform = FindDeepChild(settingsRoot, "BackButton");
            backButton = backTransform != null ? backTransform.GetComponent<Button>() : null;

            Transform firstControlTransform = FindDeepChild(settingsRoot, "Slider");
            firstSettingsControl = firstControlTransform != null
                ? firstControlTransform.GetComponent<Selectable>()
                : null;
        }

        isInitialized = false;
    }

    public void EditorAssignSceneReferences(
        RectTransform canvas,
        RectTransform menuRoot,
        CanvasGroup menuCanvasGroup,
        TitleSaveDataMenuController saveDataController,
        GameObject developerPanel,
        Button titleSettingsButton)
    {
        titleCanvas = canvas;
        mainMenuRoot = menuRoot;
        mainMenuCanvasGroup = menuCanvasGroup;
        mainMenuRestPosition = mainMenuRoot != null
            ? mainMenuRoot.anchoredPosition
            : Vector2.zero;
        saveDataMenuController = saveDataController;
        developersPanel = developerPanel;
        settingsButton = titleSettingsButton;
        isInitialized = false;
    }
#endif

    private void BuildSettingsView()
    {
        GameObject rootObject = CreateUIObject("TitleSettingsView", titleCanvas);
        settingsRoot = rootObject.GetComponent<RectTransform>();
        Stretch(settingsRoot);
        settingsRoot.SetSiblingIndex(Mathf.Min(mainMenuRoot.GetSiblingIndex() + 1, titleCanvas.childCount - 1));

        settingsCanvasGroup = rootObject.AddComponent<CanvasGroup>();
        settingsCanvasGroup.alpha = 0f;
        settingsCanvasGroup.interactable = false;
        settingsCanvasGroup.blocksRaycasts = false;

        GameObject columnObject = CreateUIObject("SettingsColumn", settingsRoot);
        RectTransform column = columnObject.GetComponent<RectTransform>();
        SetTopLeftRect(column, 103f, -150f, SettingsColumnWidth, SettingsColumnHeight);
        settingsRestPosition = settingsRoot.anchoredPosition;

        TMP_Text header = CreateText(column, "Header", "환경 설정", 36f, FontStyles.Normal, 1f);
        SetTopLeftRect(header.rectTransform, 0f, 0f, 620f, 52f);
        AddLocalization(header, TitleTableGuid, "title.settings", "환경 설정");

        TMP_Text audioHeader = CreateSectionHeader(column, "AudioHeader", 74f, "사운드");
        AddLocalization(audioHeader, OSTableGuid, "settings.audio", "사운드");

        Transform masterRoot = CreateSliderRow(column, "MasterVolume", 120f, "전체", out Slider masterSlider);
        AddLocalization(FindRowLabel(masterRoot), OSTableGuid, "settings.audio.master_volume", "전체");

        Transform bgmRoot = CreateSliderRow(column, "BgmVolume", 176f, "배경음", out _);
        AddLocalization(FindRowLabel(bgmRoot), OSTableGuid, "settings.audio.bgm_volume", "배경음");

        Transform sfxRoot = CreateSliderRow(column, "SfxVolume", 232f, "효과음", out _);
        AddLocalization(FindRowLabel(sfxRoot), OSTableGuid, "settings.audio.sfx_volume", "효과음");

        TMP_Text graphicsHeader = CreateSectionHeader(column, "GraphicsHeader", 306f, "그래픽");
        AddLocalization(graphicsHeader, OSTableGuid, "settings.graphics", "그래픽");

        TMP_Dropdown displayDropdown = CreateDisplayModeRow(column, 352f);
        AddLocalization(FindRowLabel(displayDropdown.transform.parent), OSTableGuid, "settings.display_mode", "화면 모드");

        Toggle vSyncToggle = CreateToggleRow(column, "VSync", 408f, "수직 동기화");
        AddLocalization(FindRowLabel(vSyncToggle.transform.parent), OSTableGuid, "settings.vsync", "수직 동기화");

        Toggle screenEffectsToggle = CreateToggleRow(column, "ScreenEffects", 464f, "모니터 효과");
        AddLocalization(FindRowLabel(screenEffectsToggle.transform.parent), OSTableGuid, "settings.monitor_effect", "모니터 효과");

        TMP_Text languageHeader = CreateSectionHeader(column, "LanguageHeader", 538f, "언어 / Language");
        AddLocalization(languageHeader, OSTableGuid, "settings.language_header", "언어 / Language");

        CreateLanguageRow(
            column,
            584f,
            out Button previousLanguage,
            out Button nextLanguage,
            out TMP_Text selectedLanguage);

        backButton = CreateTextButton(column, "BackButton", "뒤로", 0f, 672f, 280f, 54f, 27f);
        AddLocalization(backButton.GetComponentInChildren<TMP_Text>(true), TitleTableGuid, "title.back", "뒤로");

        settingsWindowController = rootObject.AddComponent<SettingsWindowController>();
        settingsWindowController.ConfigureControls(
            displayDropdown,
            vSyncToggle,
            screenEffectsToggle,
            previousLanguage,
            nextLanguage,
            selectedLanguage,
            masterRoot,
            bgmRoot,
            sfxRoot);

        firstSettingsControl = masterSlider;
    }

    private TMP_Text CreateSectionHeader(Transform parent, string name, float y, string text)
    {
        TMP_Text label = CreateText(parent, name, text, 27f, FontStyles.Normal, 0.92f);
        SetTopLeftRect(label.rectTransform, 0f, -y, 620f, 42f);
        return label;
    }

    private Transform CreateSliderRow(
        Transform parent,
        string name,
        float y,
        string fallbackLabel,
        out Slider slider)
    {
        GameObject rowObject = CreateUIObject(name, parent);
        RectTransform row = rowObject.GetComponent<RectTransform>();
        SetTopLeftRect(row, 0f, -y, 620f, 48f);

        TMP_Text label = CreateText(row, "Label", fallbackLabel, 23f, FontStyles.Normal, 0.72f);
        SetTopLeftRect(label.rectTransform, 0f, -2f, 218f, 44f);

        GameObject controlObject = CreateUIObject("Control", row);
        RectTransform control = controlObject.GetComponent<RectTransform>();
        SetTopLeftRect(control, 242f, -2f, 370f, 44f);

        GameObject sliderObject = CreateUIObject("Slider", control);
        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        SetTopLeftRect(sliderRect, 0f, 0f, 292f, 44f);
        Image sliderHitArea = sliderObject.AddComponent<Image>();
        sliderHitArea.color = new Color(1f, 1f, 1f, 0f);
        sliderHitArea.raycastTarget = true;
        slider = sliderObject.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 1f;
        slider.direction = Slider.Direction.LeftToRight;

        Image track = CreateImage(sliderRect, "Track", new Color(1f, 1f, 1f, 0.16f));
        SetMiddleStretch(track.rectTransform, 0f, 0f, 4f);
        track.raycastTarget = false;

        GameObject fillAreaObject = CreateUIObject("Fill Area", sliderRect);
        RectTransform fillArea = fillAreaObject.GetComponent<RectTransform>();
        SetMiddleStretch(fillArea, 0f, 0f, 4f);

        Image fill = CreateImage(fillArea, "Fill", new Color(0.86f, 0.91f, 0.90f, 0.92f));
        Stretch(fill.rectTransform);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        fill.raycastTarget = false;

        GameObject handleAreaObject = CreateUIObject("Handle Slide Area", sliderRect);
        RectTransform handleArea = handleAreaObject.GetComponent<RectTransform>();
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(5f, 0f);
        handleArea.offsetMax = new Vector2(-5f, 0f);

        Image handle = CreateImage(handleArea, "Handle", new Color(0.92f, 0.95f, 0.94f, 1f));
        RectTransform handleRect = handle.rectTransform;
        handleRect.anchorMin = new Vector2(0f, 0.5f);
        handleRect.anchorMax = new Vector2(0f, 0.5f);
        handleRect.pivot = new Vector2(0.5f, 0.5f);
        handleRect.sizeDelta = new Vector2(10f, 20f);

        slider.fillRect = fill.rectTransform;
        slider.handleRect = handleRect;
        slider.targetGraphic = handle;
        slider.navigation = new Navigation { mode = Navigation.Mode.Automatic };

        TMP_Text valueText = CreateText(control, "ValueText", "100", 21f, FontStyles.Normal, 0.84f);
        SetTopLeftRect(valueText.rectTransform, 308f, -1f, 58f, 44f);
        valueText.alignment = TextAlignmentOptions.MidlineRight;

        return row;
    }

    private TMP_Dropdown CreateDisplayModeRow(Transform parent, float y)
    {
        GameObject rowObject = CreateUIObject("DisplayMode", parent);
        RectTransform row = rowObject.GetComponent<RectTransform>();
        SetTopLeftRect(row, 0f, -y, 620f, 48f);

        TMP_Text label = CreateText(row, "Label", "화면 모드", 23f, FontStyles.Normal, 0.72f);
        SetTopLeftRect(label.rectTransform, 0f, -2f, 218f, 44f);

        GameObject controlObject = CreateUIObject("DisplayControl", row);
        RectTransform control = controlObject.GetComponent<RectTransform>();
        SetTopLeftRect(control, 242f, -2f, 370f, 44f);

        Button previousButton = CreateTextButton(control, "PreviousDisplayButton", "<", 0f, 0f, 44f, 44f, 25f);
        TMP_Text valueText = CreateText(control, "DisplayValueText", "전체화면", 21f, FontStyles.Normal, 0.86f);
        SetTopLeftRect(valueText.rectTransform, 52f, 0f, 260f, 44f);
        valueText.alignment = TextAlignmentOptions.Center;
        Button nextButton = CreateTextButton(control, "NextDisplayButton", ">", 322f, 0f, 44f, 44f, 25f);

        TMP_Dropdown dropdown = controlObject.AddComponent<TMP_Dropdown>();
        dropdown.captionText = valueText;
        dropdown.interactable = false;
        dropdown.navigation = new Navigation { mode = Navigation.Mode.None };
        dropdown.options.Clear();
        dropdown.options.Add(new TMP_Dropdown.OptionData("Fullscreen"));
        dropdown.options.Add(new TMP_Dropdown.OptionData("Borderless Window"));
        dropdown.options.Add(new TMP_Dropdown.OptionData("Windowed"));

        previousButton.onClick.AddListener(() => StepDropdown(dropdown, -1));
        nextButton.onClick.AddListener(() => StepDropdown(dropdown, 1));
        return dropdown;
    }

    private Toggle CreateToggleRow(Transform parent, string name, float y, string fallbackLabel)
    {
        GameObject rowObject = CreateUIObject(name, parent);
        RectTransform row = rowObject.GetComponent<RectTransform>();
        SetTopLeftRect(row, 0f, -y, 620f, 48f);

        TMP_Text label = CreateText(row, "Label", fallbackLabel, 23f, FontStyles.Normal, 0.72f);
        SetTopLeftRect(label.rectTransform, 0f, -2f, 218f, 44f);

        GameObject toggleObject = CreateUIObject("Toggle", row);
        RectTransform toggleRect = toggleObject.GetComponent<RectTransform>();
        SetTopLeftRect(toggleRect, 242f, -2f, 370f, 44f);
        Image hitArea = toggleObject.AddComponent<Image>();
        hitArea.color = new Color(1f, 1f, 1f, 0f);
        hitArea.raycastTarget = true;

        Toggle toggle = toggleObject.AddComponent<Toggle>();
        toggle.isOn = true;
        toggle.navigation = new Navigation { mode = Navigation.Mode.Automatic };

        Image box = CreateImage(toggleRect, "Box", new Color(1f, 1f, 1f, 0.16f));
        RectTransform boxRect = box.rectTransform;
        boxRect.anchorMin = new Vector2(0f, 0.5f);
        boxRect.anchorMax = new Vector2(0f, 0.5f);
        boxRect.pivot = new Vector2(0f, 0.5f);
        boxRect.anchoredPosition = Vector2.zero;
        boxRect.sizeDelta = new Vector2(24f, 24f);
        box.raycastTarget = false;

        Image check = CreateImage(boxRect, "Checkmark", new Color(0.90f, 0.94f, 0.93f, 1f));
        Stretch(check.rectTransform);
        check.rectTransform.offsetMin = new Vector2(6f, 6f);
        check.rectTransform.offsetMax = new Vector2(-6f, -6f);
        check.raycastTarget = false;

        toggle.targetGraphic = box;
        toggle.graphic = check;
        return toggle;
    }

    private void CreateLanguageRow(
        Transform parent,
        float y,
        out Button previousButton,
        out Button nextButton,
        out TMP_Text selectedLanguage)
    {
        GameObject rowObject = CreateUIObject("Language", parent);
        RectTransform row = rowObject.GetComponent<RectTransform>();
        SetTopLeftRect(row, 0f, -y, 620f, 48f);

        TMP_Text label = CreateText(row, "Label", "언어", 23f, FontStyles.Normal, 0.72f);
        SetTopLeftRect(label.rectTransform, 0f, -2f, 218f, 44f);
        AddLocalization(label, OSTableGuid, "settings.language", "언어");

        GameObject controlObject = CreateUIObject("LanguageControl", row);
        RectTransform control = controlObject.GetComponent<RectTransform>();
        SetTopLeftRect(control, 242f, -2f, 370f, 44f);

        previousButton = CreateTextButton(control, "LeftButton", "<", 0f, 0f, 44f, 44f, 25f);
        selectedLanguage = CreateText(control, "SelectedLanguageText", "한국어", 21f, FontStyles.Normal, 0.86f);
        SetTopLeftRect(selectedLanguage.rectTransform, 52f, 0f, 260f, 44f);
        selectedLanguage.alignment = TextAlignmentOptions.Center;
        nextButton = CreateTextButton(control, "RightButton", ">", 322f, 0f, 44f, 44f, 25f);
    }

    private Button CreateTextButton(
        Transform parent,
        string name,
        string text,
        float x,
        float y,
        float width,
        float height,
        float fontSize)
    {
        GameObject buttonObject = CreateUIObject(name, parent);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        SetTopLeftRect(rect, x, -y, width, height);

        Image hitArea = buttonObject.AddComponent<Image>();
        hitArea.color = new Color(1f, 1f, 1f, 0f);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = hitArea;
        button.navigation = new Navigation { mode = Navigation.Mode.Automatic };

        TMP_Text label = CreateText(rect, "Text", text, fontSize, FontStyles.Normal, 0.60f);
        Stretch(label.rectTransform);
        label.alignment = TextAlignmentOptions.MidlineLeft;

        buttonObject.AddComponent<TitleButtonTextHoverFade>();
        return button;
    }

    private TMP_Text CreateText(
        Transform parent,
        string name,
        string value,
        float fontSize,
        FontStyles fontStyle,
        float alpha)
    {
        GameObject textObject = CreateUIObject(name, parent);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = fontStyle;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;

        if (titleTextTemplate != null)
        {
            text.font = titleTextTemplate.font;
            text.fontSharedMaterial = titleTextTemplate.fontSharedMaterial;
            text.characterSpacing = Mathf.Min(titleTextTemplate.characterSpacing, 4f);
        }

        Color color = titleTextTemplate != null
            ? titleTextTemplate.color
            : new Color(0.92f, 0.97f, 0.96f, 1f);
        color.a = Mathf.Clamp01(alpha);
        text.color = color;
        return text;
    }

    private static Image CreateImage(Transform parent, string name, Color color)
    {
        GameObject imageObject = CreateUIObject(name, parent);
        Image image = imageObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = parent != null ? parent.gameObject.layer : 0;
        RectTransform rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        return gameObject;
    }

    private static void StepDropdown(TMP_Dropdown dropdown, int offset)
    {
        if (dropdown == null || dropdown.options.Count == 0)
            return;

        int count = dropdown.options.Count;
        dropdown.value = (dropdown.value + offset + count) % count;
        dropdown.RefreshShownValue();
    }

    private void AddLocalization(TMP_Text text, Guid tableGuid, string key, string fallback)
    {
        if (text == null)
            return;

        text.text = fallback;
        TitleLocalizedText localizer = text.GetComponent<TitleLocalizedText>();
        if (localizer == null)
            localizer = text.gameObject.AddComponent<TitleLocalizedText>();

        localizer.Configure(tableGuid, key, fallback);
    }

    private void BeginTransition()
    {
        SetGroupsInteractable(false, false);
        if (transitionRoutine == null && isActiveAndEnabled)
            transitionRoutine = StartCoroutine(TransitionRoutine());
    }

    private IEnumerator TransitionRoutine()
    {
        float duration = Mathf.Max(0.01f, transitionDuration);

        while (!Mathf.Approximately(transitionProgress, targetOpen ? 1f : 0f))
        {
            float target = targetOpen ? 1f : 0f;
            transitionProgress = Mathf.MoveTowards(
                transitionProgress,
                target,
                Time.unscaledDeltaTime / duration);
            ApplyTransitionVisuals();
            yield return null;
        }

        transitionProgress = targetOpen ? 1f : 0f;
        ApplyTransitionVisuals();
        CompleteTransition(targetOpen);
        transitionRoutine = null;
    }

    private void ApplyTransitionVisuals()
    {
        float time = Mathf.Clamp01(transitionProgress) * Mathf.Max(0.01f, transitionDuration);
        float mainT = Mathf.Clamp01(time / Mathf.Max(0.01f, mainFadeDuration));
        float settingsT = Mathf.Clamp01(
            (time - Mathf.Max(0f, settingsFadeDelay)) /
            Mathf.Max(0.01f, settingsFadeDuration));

        mainT = EvaluateCurve(mainT);
        settingsT = EvaluateCurve(settingsT);

        if (mainMenuCanvasGroup != null)
            mainMenuCanvasGroup.alpha = 1f;

        if (mainButtonsCanvasGroup != null)
            mainButtonsCanvasGroup.alpha = 1f - mainT;

        if (searchWindowCanvasGroup != null)
        {
            searchWindowCanvasGroup.alpha = Mathf.Lerp(
                1f,
                Mathf.Clamp01(searchWindowSettingsAlpha),
                settingsT);
        }

        if (settingsCanvasGroup != null)
            settingsCanvasGroup.alpha = settingsT;

        if (mainMenuRoot != null)
            mainMenuRoot.anchoredPosition = mainMenuRestPosition;

        if (mainButtonsRoot != null)
        {
            mainButtonsRoot.anchoredPosition =
                mainButtonsRestPosition + Vector2.left * (slideDistance * mainT);
        }

        if (settingsRoot != null)
            settingsRoot.anchoredPosition = settingsRestPosition + Vector2.right * (slideDistance * (1f - settingsT));
    }

    private void CompleteTransition(bool open)
    {
        SetGroupsInteractable(!open, open);

        if (mainMenuRoot != null && !mainMenuRoot.gameObject.activeSelf)
            mainMenuRoot.gameObject.SetActive(true);

        SelectAfterTransition(open ? firstSettingsControl : settingsButton);
    }

    private void SetGroupsInteractable(bool mainInteractable, bool settingsInteractable)
    {
        // CanvasGroup raycast changes do not guarantee PointerExit callbacks for
        // controls that were hovered on the preceding frame. Clear those visual
        // states before hiding either view so scale, text and optional hover
        // panels cannot remain latched behind the other screen.
        if (!mainInteractable)
            ResetHoverVisuals(mainMenuRoot);

        if (!settingsInteractable)
            ResetHoverVisuals(settingsRoot);

        if (mainMenuCanvasGroup != null)
        {
            mainMenuCanvasGroup.interactable = mainInteractable;
            mainMenuCanvasGroup.blocksRaycasts = mainInteractable;
        }

        if (settingsCanvasGroup != null)
        {
            settingsCanvasGroup.interactable = settingsInteractable;
            settingsCanvasGroup.blocksRaycasts = settingsInteractable;
        }
    }

    private static void ResetHoverVisuals(Transform root)
    {
        if (root == null)
            return;

        TitleButtonTextHoverFade[] hoverVisuals =
            root.GetComponentsInChildren<TitleButtonTextHoverFade>(true);
        for (int i = 0; i < hoverVisuals.Length; i++)
            hoverVisuals[i]?.ResetVisualImmediate();
    }

    private float EvaluateCurve(float value)
    {
        if (transitionCurve == null || transitionCurve.length == 0)
            return Mathf.SmoothStep(0f, 1f, value);

        return transitionCurve.Evaluate(Mathf.Clamp01(value));
    }

    private static void ClearSelection()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private static void SelectAfterTransition(Selectable selectable)
    {
        if (EventSystem.current == null || selectable == null || !selectable.IsActive())
            return;

        EventSystem.current.SetSelectedGameObject(selectable.gameObject);
    }

    private static TMP_Text FindRowLabel(Transform row)
    {
        Transform label = FindDirectChild(row, "Label");
        return label != null ? label.GetComponent<TMP_Text>() : null;
    }

    private static Transform FindDirectChild(Transform root, string name)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == name)
                return child;
        }

        return null;
    }

    private static Transform FindDeepChild(Transform root, string name)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == name)
                return child;

            Transform found = FindDeepChild(child, name);
            if (found != null)
                return found;
        }

        return null;
    }

    private static T GetOrAddComponent<T>(GameObject gameObject) where T : Component
    {
        T component = gameObject.GetComponent<T>();
        return component != null ? component : gameObject.AddComponent<T>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }

    private static void SetTopLeftRect(
        RectTransform rect,
        float x,
        float y,
        float width,
        float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void SetMiddleStretch(RectTransform rect, float left, float right, float height)
    {
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(-(left + right), height);
    }
}
