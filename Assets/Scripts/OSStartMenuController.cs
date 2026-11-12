using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

public class OSStartMenuController : MonoBehaviour
{
    private static readonly Guid LocalizationTableGuid = new Guid("efdbdb1b9f42235478989c816e20de51");
    private const string ControlPanelLabelKey = "start.control_panel";

    [SerializeField] private Button menuButton;
    [SerializeField] private RectTransform menuPanel;
    [SerializeField] private Transform itemRoot;
    [SerializeField] private OSStartMenuItem itemPrefab;
    [SerializeField] private OSProgramManager programManager;
    [Header("Additional Programs")]
    [SerializeField, Tooltip("바탕화면 아이콘 없이 시작 메뉴에 추가로 표시할 프로그램입니다.")]
    private OSProgramDefinition[] customPrograms = Array.Empty<OSProgramDefinition>();
    [SerializeField] private bool buildItemsOnAwake = true;
    [SerializeField] private bool startClosed = true;
    [SerializeField] private bool closeWhenItemClicked = true;
    [SerializeField] private bool closeWhenClickOutside = true;
    [SerializeField] private float openDuration = 0.12f;
    [SerializeField] private float closeDuration = 0.08f;
    [SerializeField] private float closedExtraOffset = 8f;
    [Header("System Actions")]
    [SerializeField] private RectTransform systemActionRoot;
    [SerializeField] private OSStartMenuItem systemActionItemPrefab;
    [SerializeField] private bool buildSystemActions = true;
    [SerializeField] private string controlPanelLabel = "제어판";
    [SerializeField] private Sprite controlPanelIcon;
    [SerializeField] private OSProgramDefinition controlPanelProgram;
    [SerializeField] private InGamePauseMenuController controlPanelMenuPrefab;

    private CanvasGroup canvasGroup;
    private Coroutine slideCoroutine;
    private Vector2 openPosition;
    private bool isOpen;
    private Canvas rootCanvas;
    private InGamePauseMenuController controlPanelMenuInstance;

    private void Awake()
    {
        CacheReferences();
        BindButton();

        openPosition = menuPanel != null ? menuPanel.anchoredPosition : Vector2.zero;

        if (buildItemsOnAwake)
            BuildItems();

        BuildSystemActions();
        RebuildMenuLayout();

        if (startClosed)
            SetOpen(false, true);
    }

    private void Start()
    {
        EnsureControlPanelMenu();
    }

    private void OnEnable()
    {
        CacheReferences();
        BindButton();
        SubscribeLocalizationEvents();

        BuildItems();
        BuildSystemActions();
        RebuildMenuLayout();
    }

    private void OnDisable()
    {
        if (menuButton != null)
            menuButton.onClick.RemoveListener(Toggle);

        UnsubscribeLocalizationEvents();
    }

    private void Update()
    {
        if (!isOpen || !closeWhenClickOutside || !Input.GetMouseButtonDown(0))
            return;

        if (!IsScreenPointInsideMenuOrButton(Input.mousePosition))
            Close();
    }

    public void Toggle()
    {
        if (isOpen)
            Close();
        else
            Open();
    }

    public void Open()
    {
        RefreshMenuContentsAndLayout();

        if (!isOpen && menuPanel != null)
            menuPanel.anchoredPosition = GetClosedPosition();

        SetOpen(true, false);
    }

    public void Close()
    {
        SetOpen(false, false);
    }

    public void BuildItems()
    {
        UISelectableRegistryGuard.RepairIfNeeded();
        CacheReferences();

        if (itemRoot == null || itemPrefab == null)
            return;

        for (int i = itemRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = itemRoot.GetChild(i);
            if (child.GetComponent<OSStartMenuItem>() != null)
                DestroyMenuObject(child.gameObject);
        }

        List<MenuProgramEntry> menuPrograms = GetMenuPrograms();
        for (int i = 0; i < menuPrograms.Count; i++)
        {
            MenuProgramEntry entry = menuPrograms[i];
            if (!entry.IsValid)
                continue;

            OSStartMenuItem item = Instantiate(itemPrefab, itemRoot, false);
            item.Configure(entry.Program, programManager);
            item.Clicked += HandleItemClicked;
        }
    }

    private void BuildSystemActions()
    {
        if (!buildSystemActions)
            return;

        CacheReferences();

        OSStartMenuItem actionPrefab = systemActionItemPrefab != null ? systemActionItemPrefab : itemPrefab;
        if (systemActionRoot == null || actionPrefab == null)
            return;

        for (int i = systemActionRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = systemActionRoot.GetChild(i);
            if (child.GetComponent<OSStartMenuItem>() != null)
                DestroyMenuObject(child.gameObject);
        }

        CreateActionItem(actionPrefab, GetLocalizedText(ControlPanelLabelKey, controlPanelLabel), ResolveControlPanelIcon(), OpenControlPanel);
    }

    private void CreateActionItem(OSStartMenuItem actionPrefab, string label, Sprite icon, Action action)
    {
        OSStartMenuItem item = Instantiate(actionPrefab, systemActionRoot, false);
        item.ConfigureAction(label, icon, action);
        item.Clicked += HandleItemClicked;
    }

    private void OpenControlPanel()
    {
        InGamePauseMenuController pauseMenu = EnsureControlPanelMenu();

        if (pauseMenu == null)
        {
            Debug.LogWarning(
                "Control Panel action has no InGamePauseMenuController prefab assigned.",
                this);
            return;
        }

        pauseMenu.Open();
    }

    private InGamePauseMenuController EnsureControlPanelMenu()
    {
        if (controlPanelMenuInstance != null)
            return controlPanelMenuInstance;

        controlPanelMenuInstance = FindFirstObjectByType<InGamePauseMenuController>(
            FindObjectsInactive.Include);

        if (controlPanelMenuInstance == null && controlPanelMenuPrefab != null)
        {
            controlPanelMenuInstance = Instantiate(controlPanelMenuPrefab);
            controlPanelMenuInstance.name = controlPanelMenuPrefab.name;
        }

        return controlPanelMenuInstance;
    }

    private Sprite ResolveControlPanelIcon()
    {
        if (controlPanelIcon != null)
            return controlPanelIcon;

        return OSProgramIcon.FindIconSprite(controlPanelProgram);
    }

    private void RefreshMenuContentsAndLayout()
    {
        BuildItems();
        BuildSystemActions();
        RebuildMenuLayout();
    }

    private void RebuildMenuLayout()
    {
        Canvas.ForceUpdateCanvases();

        if (itemRoot is RectTransform itemRootRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(itemRootRect);

        if (systemActionRoot != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(systemActionRoot);

        if (menuPanel != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(menuPanel);

        Canvas.ForceUpdateCanvases();
    }

    private static void DestroyMenuObject(GameObject target)
    {
        if (target == null)
            return;

        target.SetActive(false);

        if (Application.isPlaying)
            Destroy(target);
        else
            DestroyImmediate(target);
    }

    private List<MenuProgramEntry> GetMenuPrograms()
    {
        List<MenuProgramEntry> menuPrograms = new List<MenuProgramEntry>();
        HashSet<UnityEngine.Object> addedPrograms = new HashSet<UnityEngine.Object>();

        OSProgramIcon[] icons = FindAllProgramIcons();
        AddInstalledIconPrograms(menuPrograms, addedPrograms, icons);
        AddCustomPrograms(menuPrograms, addedPrograms);
        return menuPrograms;
    }

    private void AddCustomPrograms(
        List<MenuProgramEntry> menuPrograms,
        HashSet<UnityEngine.Object> addedPrograms)
    {
        if (customPrograms == null)
            return;

        for (int i = 0; i < customPrograms.Length; i++)
            AddProgram(menuPrograms, addedPrograms, customPrograms[i]);
    }

    private void AddInstalledIconPrograms(
        List<MenuProgramEntry> menuPrograms,
        HashSet<UnityEngine.Object> addedPrograms,
        OSProgramIcon[] icons)
    {
        if (icons == null)
            return;

        for (int i = 0; i < icons.Length; i++)
        {
            OSProgramIcon icon = icons[i];
            if (IsInstalledIcon(icon))
                AddProgram(menuPrograms, addedPrograms, icon.Program);
        }
    }

    private static void AddProgram(
        List<MenuProgramEntry> menuPrograms,
        HashSet<UnityEngine.Object> addedPrograms,
        OSProgramDefinition program)
    {
        if (program == null || !addedPrograms.Add(program))
            return;

        menuPrograms.Add(new MenuProgramEntry(program));
    }

    private static bool IsInstalledIcon(OSProgramIcon icon)
    {
        return icon != null
            && icon.Program != null
            && icon.gameObject.activeSelf;
    }

    private static OSProgramIcon[] FindAllProgramIcons()
    {
#if UNITY_2023_1_OR_NEWER
        OSProgramIcon[] icons = FindObjectsByType<OSProgramIcon>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        OSProgramIcon[] icons = FindObjectsOfType<OSProgramIcon>(true);
#endif
        Array.Sort(icons, CompareIconsByHierarchy);
        return icons;
    }

    private static int CompareIconsByHierarchy(OSProgramIcon left, OSProgramIcon right)
    {
        if (ReferenceEquals(left, right))
            return 0;

        if (left == null)
            return 1;

        if (right == null)
            return -1;

        return string.CompareOrdinal(GetHierarchySortKey(left.transform), GetHierarchySortKey(right.transform));
    }

    private static string GetHierarchySortKey(Transform transform)
    {
        if (transform == null)
            return string.Empty;

        List<int> siblingIndexes = new List<int>();
        Transform current = transform;

        while (current != null)
        {
            siblingIndexes.Add(current.GetSiblingIndex());
            current = current.parent;
        }

        siblingIndexes.Reverse();
        return string.Join("/", siblingIndexes.ConvertAll(index => index.ToString("D5")));
    }

    private void SetOpen(bool open, bool instant)
    {
        CacheReferences();

        isOpen = open;

        if (slideCoroutine != null)
        {
            StopCoroutine(slideCoroutine);
            slideCoroutine = null;
        }

        Vector2 target = open ? openPosition : GetClosedPosition();

        if (open)
            gameObject.SetActive(true);

        ApplyMenuState(target, open ? 1f : 0f, open);
    }

    private IEnumerator PlaySlide(Vector2 targetPosition, bool open)
    {
        Vector2 startPosition = menuPanel.anchoredPosition;
        float startAlpha = canvasGroup != null ? canvasGroup.alpha : 1f;
        float targetAlpha = open ? 1f : 0f;
        float duration = Mathf.Max(0.01f, open ? openDuration : closeDuration);
        float elapsed = 0f;

        ApplyRaycastState(open);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            menuPanel.anchoredPosition = Vector2.LerpUnclamped(startPosition, targetPosition, eased);
            if (canvasGroup != null)
                canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, eased);

            yield return null;
        }

        ApplyMenuState(targetPosition, targetAlpha, open);
        slideCoroutine = null;
    }

    private void ApplyMenuState(Vector2 anchoredPosition, float alpha, bool open)
    {
        if (menuPanel != null)
            menuPanel.anchoredPosition = anchoredPosition;

        if (canvasGroup != null)
            canvasGroup.alpha = alpha;

        ApplyRaycastState(open);
    }

    private void ApplyRaycastState(bool open)
    {
        if (canvasGroup == null)
            return;

        canvasGroup.interactable = open;
        canvasGroup.blocksRaycasts = open;
    }

    private Vector2 GetClosedPosition()
    {
        if (menuPanel == null)
            return openPosition;

        float height = menuPanel.rect.height;
        if (height <= 0f)
            height = menuPanel.sizeDelta.y;

        return openPosition + Vector2.down * (height + closedExtraOffset);
    }

    private void HandleItemClicked(OSStartMenuItem item)
    {
        if (closeWhenItemClicked)
            SetOpen(false, false);
    }

    private void SubscribeLocalizationEvents()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
    }

    private void UnsubscribeLocalizationEvents()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        if (!isActiveAndEnabled)
            return;

        BuildSystemActions();
        RebuildMenuLayout();
    }

    private static string GetLocalizedText(string key, string fallback)
    {
        fallback ??= string.Empty;

        try
        {
            if (LocalizationSettings.HasSettings && LocalizationSettings.StringDatabase != null)
            {
                string localizedText = LocalizationSettings.StringDatabase.GetLocalizedString(LocalizationTableGuid, key);
                if (!string.IsNullOrWhiteSpace(localizedText)
                    && !string.Equals(localizedText, key, StringComparison.Ordinal))
                {
                    return localizedText;
                }
            }
        }
        catch (Exception)
        {
            return fallback;
        }

        return fallback;
    }

    private void CacheReferences()
    {
        if (menuPanel == null)
            menuPanel = transform as RectTransform;

        if (itemRoot == null)
            itemRoot = transform;

        if (systemActionItemPrefab == null)
            systemActionItemPrefab = itemPrefab;

        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();

        if (rootCanvas == null)
            rootCanvas = GetComponentInParent<Canvas>();

        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }
    }

    private void BindButton()
    {
        if (menuButton == null)
            return;

        menuButton.onClick.RemoveListener(Toggle);
        menuButton.onClick.AddListener(Toggle);
    }

    private bool IsScreenPointInsideMenuOrButton(Vector2 screenPoint)
    {
        Camera eventCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? rootCanvas.worldCamera
            : null;

        if (menuPanel != null && RectTransformUtility.RectangleContainsScreenPoint(menuPanel, screenPoint, eventCamera))
            return true;

        if (menuButton != null && menuButton.transform is RectTransform buttonRect)
            return RectTransformUtility.RectangleContainsScreenPoint(buttonRect, screenPoint, eventCamera);

        return false;
    }

    private readonly struct MenuProgramEntry
    {
        public readonly OSProgramDefinition Program;

        public MenuProgramEntry(OSProgramDefinition program)
        {
            Program = program;
        }

        public bool IsValid => Program != null;
    }
}
