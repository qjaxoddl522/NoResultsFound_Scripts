using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class OSProgramWindow : MonoBehaviour, IPointerDownHandler
{
    [Header("Required")]
    [SerializeField] private Button closeButton;
    [SerializeField] private Button minimizeButton;
    [SerializeField] private Button maximizeButton;
    [SerializeField] private Sprite maximizedButtonSprite;
    [SerializeField] private TMP_Text stateText;
    [SerializeField] private Vector2 minimumSize = new Vector2(320f, 220f);
    [SerializeField] private bool allowResize = true;
    [SerializeField] private bool focusInteractiveChildrenOnPointerDown = true;
    [SerializeField] private float focusRelayRefreshInterval = 0.25f;

    [Header("Open Tween")]
    [SerializeField] private bool playOpenTween = true;
    [SerializeField] private float openTweenDuration = 0.2f;
    [SerializeField] private float openStartScale = 0.9f;
    [SerializeField] private float openOvershootScale = 1.1f;
    [Header("Close Tween")]
    [SerializeField] private bool playCloseTween = true;
    [SerializeField] private float closeTweenDuration = 0.2f;
    [SerializeField] private float closeEndScale = 0.9f;
    [SerializeField] private bool fadeOutOnClose = true;
    [SerializeField] private bool hideInsteadOfDeactivateOnClose;
    [Header("Minimize Tween")]
    [SerializeField] private float minimizeTweenDuration = 0.2f;
    [SerializeField] private float minimizeEndScale = 0.12f;

    private OSProgramManager owner;
    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private int openTweenVersion;
    private int closeTweenVersion;
    private int minimizeTweenVersion;
    private bool isOpenTweenPlaying;
    private Vector3 defaultScale = Vector3.one;
    private Vector2 restoreAnchoredPosition;
    private Vector3 restoreScale = Vector3.one;
    private Vector2 normalAnchoredPosition;
    private Vector2 normalSizeDelta;
    private bool hasNormalGeometry;
    private bool isOpen;
    private bool isMinimized;
    private bool isMaximized;
    private bool isRestoringFromMinimize;
    private OSProgramDefinition programDefinition;
    private GameObject sourcePrefab;
    private bool isInstallingFocusRelays;
    private float nextFocusRelayRefreshAt;
    private Image maximizeButtonImage;
    private Sprite normalMaximizeButtonSprite;
    private bool hasCachedNormalMaximizeButtonSprite;
    private string stateTextOverride;
    private OSProgramDefinition displayNameDefinition;
    private Vector2 fixedSizeDelta;
    private bool hasCachedFixedSize;
    private bool skipNextOpenTween;

    public RectTransform RectTransform
    {
        get
        {
            if (rectTransform == null)
                rectTransform = GetComponent<RectTransform>();

            return rectTransform;
        }
    }

    public bool IsOpen => isOpen;
    public bool IsMinimized => isMinimized;
    public bool IsMaximized => isMaximized;
    public bool AllowResize => allowResize;
    public Vector2 MinimumSize => minimumSize;
    public OSProgramDefinition ProgramDefinition => programDefinition;
    public GameObject SourcePrefab => sourcePrefab;
    public string DisplayName => ResolveDisplayName();
    public float OpenAnimationStartScale => openStartScale;
    public float OpenAnimationOvershootScale => openOvershootScale;
    public float OpenAnimationFirstPhaseDuration =>
        Mathf.Max(0.1f, openTweenDuration) * 0.6f;
    public float OpenAnimationSecondPhaseDuration =>
        Mathf.Max(
            0.1f,
            Mathf.Max(0.1f, openTweenDuration) - OpenAnimationFirstPhaseDuration);
    public bool IsOpenAnimationPlaying => isOpenTweenPlaying;

    public event Action<string> DisplayNameChanged;

    public void SkipNextOpenTween()
    {
        skipNextOpenTween = true;
    }

    public void SetStateTextOverride(string text)
    {
        if (string.Equals(stateTextOverride, text, StringComparison.Ordinal))
            return;

        stateTextOverride = text;
        RefreshStateText();
        DisplayNameChanged?.Invoke(DisplayName);
    }

    public void ClearStateTextOverride()
    {
        if (string.IsNullOrEmpty(stateTextOverride))
            return;

        stateTextOverride = string.Empty;
        RefreshStateText();
        DisplayNameChanged?.Invoke(DisplayName);
    }

    public bool IsWindowControlTarget(GameObject target)
    {
        if (target == null)
            return false;

        return IsButtonTarget(target, closeButton)
            || IsButtonTarget(target, minimizeButton)
            || IsButtonTarget(target, maximizeButton);
    }

    private void Awake()
    {
        CacheComponents();
        CacheFixedSize();
        defaultScale = transform.localScale;
        restoreScale = defaultScale;
        BindCloseButton();
        BindMinimizeButton();
        BindMaximizeButton();
        CacheMaximizeButtonVisual();
        RefreshMaximizeButtonVisual();
        RefreshStateText();
        InstallInteractiveChildFocusRelays();
    }

    private void OnEnable()
    {
        InstallInteractiveChildFocusRelays();
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying
            || !focusInteractiveChildrenOnPointerDown
            || focusRelayRefreshInterval <= 0f
            || Time.unscaledTime < nextFocusRelayRefreshAt)
        {
            return;
        }

        nextFocusRelayRefreshAt = Time.unscaledTime + focusRelayRefreshInterval;
        InstallInteractiveChildFocusRelays();
    }

    private void OnDisable()
    {
        StopOpenTween(true);
        StopCloseTween(true);
        StopMinimizeTween(true);
    }

    private void OnDestroy()
    {
        UnsubscribeProgramDefinitionDisplayName();

        if (closeButton != null)
            closeButton.onClick.RemoveListener(RequestClose);

        if (minimizeButton != null)
            minimizeButton.onClick.RemoveListener(RequestMinimize);

        if (maximizeButton != null)
            maximizeButton.onClick.RemoveListener(RequestMaximizeToggle);
    }

    public void Initialize(OSProgramManager manager)
    {
        Initialize(manager, null, null);
    }

    public void Initialize(OSProgramManager manager, OSProgramDefinition definition)
    {
        Initialize(manager, definition, null);
    }

    public void Initialize(
        OSProgramManager manager,
        OSProgramDefinition definition,
        GameObject instantiatedFromPrefab)
    {
        owner = manager;
        UnsubscribeProgramDefinitionDisplayName();
        programDefinition = definition;
        sourcePrefab = instantiatedFromPrefab;
        CacheComponents();
        CacheFixedSize();
        SubscribeProgramDefinitionDisplayName();
        BindCloseButton();
        BindMinimizeButton();
        BindMaximizeButton();
        CacheMaximizeButtonVisual();
        RefreshMaximizeButtonVisual();
        RefreshStateText();
        InstallInteractiveChildFocusRelays();
        ValidateRequiredReferences();
    }

    public OSProgramWindowSnapshot ExportWindowSnapshot(string programSaveId)
    {
        CacheComponents();

        OSProgramWindowSnapshot snapshot = new OSProgramWindowSnapshot
        {
            programSaveId = programSaveId ?? string.Empty,
            anchoredPosition = isMinimized ? restoreAnchoredPosition : RectTransform.anchoredPosition,
            sizeDelta = RectTransform.sizeDelta,
            maximized = isMaximized,
            minimized = isMinimized,
            hasNormalGeometry = hasNormalGeometry,
            normalAnchoredPosition = normalAnchoredPosition,
            normalSizeDelta = normalSizeDelta
        };

        List<IOSProgramWindowSaveState> saveStates = FindWindowSaveStateProviders();
        HashSet<string> capturedKeys = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < saveStates.Count; i++)
        {
            IOSProgramWindowSaveState saveState = saveStates[i];
            string key = saveState.SaveStateKey ?? string.Empty;
            if (string.IsNullOrWhiteSpace(key) || !capturedKeys.Add(key))
            {
                if (!string.IsNullOrWhiteSpace(key))
                    Debug.LogWarning($"Duplicate window save-state key '{key}' in '{name}'.", this);
                continue;
            }

            string json = saveState.CaptureWindowStateJson() ?? string.Empty;
            snapshot.programStates.Add(new OSProgramWindowStateSnapshot { key = key, json = json });
            if (string.IsNullOrEmpty(snapshot.programStateKey))
            {
                snapshot.programStateKey = key;
                snapshot.programStateJson = json;
            }
        }

        return snapshot;
    }

    public void ImportWindowSnapshot(OSProgramWindowSnapshot snapshot)
    {
        if (snapshot == null)
            return;

        CacheComponents();
        CacheFixedSize();
        StopOpenTween(true);
        StopCloseTween(true);
        StopMinimizeTween(true);

        gameObject.SetActive(true);
        isOpen = true;
        isMinimized = false;
        isMaximized = allowResize && snapshot.maximized;
        isRestoringFromMinimize = false;
        hasNormalGeometry = allowResize && snapshot.hasNormalGeometry;
        normalAnchoredPosition = allowResize ? snapshot.normalAnchoredPosition : Vector2.zero;
        normalSizeDelta = allowResize ? snapshot.normalSizeDelta : fixedSizeDelta;
        restoreAnchoredPosition = snapshot.anchoredPosition;
        restoreScale = defaultScale;

        RectTransform.anchoredPosition = snapshot.anchoredPosition;
        RectTransform.sizeDelta = allowResize ? snapshot.sizeDelta : fixedSizeDelta;
        transform.localScale = defaultScale;
        SetAlpha(1f);
        SetInteraction(true);
        RefreshMaximizeButtonVisual();

        if (snapshot.minimized)
            ApplyRestoredMinimizedState();

        RestoreWindowSaveState(snapshot);
    }

    private List<IOSProgramWindowSaveState> FindWindowSaveStateProviders()
    {
        List<IOSProgramWindowSaveState> saveStates = new List<IOSProgramWindowSaveState>();
        MonoBehaviour[] behaviours = GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IOSProgramWindowSaveState saveState)
                saveStates.Add(saveState);
        }

        return saveStates;
    }

    private void RestoreWindowSaveState(OSProgramWindowSnapshot snapshot)
    {
        if (snapshot == null)
            return;

        List<IOSProgramWindowSaveState> providers = FindWindowSaveStateProviders();
        if (snapshot.programStates != null && snapshot.programStates.Count > 0)
        {
            for (int i = 0; i < snapshot.programStates.Count; i++)
            {
                OSProgramWindowStateSnapshot saved = snapshot.programStates[i];
                if (saved == null || string.IsNullOrWhiteSpace(saved.key))
                    continue;

                for (int j = 0; j < providers.Count; j++)
                {
                    if (string.Equals(providers[j].SaveStateKey, saved.key, StringComparison.Ordinal))
                    {
                        providers[j].RestoreWindowStateJson(saved.json ?? string.Empty);
                        break;
                    }
                }
            }
            return;
        }

        if (string.IsNullOrWhiteSpace(snapshot.programStateKey))
            return;

        for (int i = 0; i < providers.Count; i++)
        {
            if (string.Equals(providers[i].SaveStateKey, snapshot.programStateKey, StringComparison.Ordinal))
            {
                providers[i].RestoreWindowStateJson(snapshot.programStateJson ?? string.Empty);
                return;
            }
        }
    }

    public void Open()
    {
        ApplyFixedSize();
        gameObject.SetActive(true);
        isOpen = true;
        isMinimized = false;
        StopMinimizeTween(true);
        StopCloseTween(false);
        SetAlpha(1f);
        SetInteraction(true);

        bool shouldPlayOpenTween = playOpenTween && !skipNextOpenTween;
        skipNextOpenTween = false;

        if (shouldPlayOpenTween)
            PlayOpenTween();
    }

    public void ApplyRestoredClosedState()
    {
        CacheComponents();
        StopOpenTween(true);
        StopCloseTween(true);
        StopMinimizeTween(true);
        gameObject.SetActive(true);
        isOpen = false;
        isMinimized = false;
        transform.localScale = defaultScale;
        SetAlpha(0f);
        SetInteraction(false);
    }

    public void Close()
    {
        StopMinimizeTween(false);

        if (hideInsteadOfDeactivateOnClose && !isOpen)
            return;

        if (!gameObject.activeInHierarchy)
        {
            gameObject.SetActive(false);
            return;
        }

        isOpen = false;

        if (!playCloseTween)
        {
            FinishClose();
            return;
        }

        PlayCloseTween();
    }

    public void RequestClose()
    {
        if (owner != null)
        {
            owner.Close(this);
            return;
        }

        Close();
    }

    public void RequestMinimize()
    {
        if (owner != null)
        {
            owner.Minimize(this);
            return;
        }
    }

    public void RequestMaximizeToggle()
    {
        if (!allowResize || isMinimized)
            return;

        if (isMaximized)
        {
            RestoreMaximized();
            return;
        }

        Maximize();
    }

    public void BringToFront()
    {
        if (owner != null)
        {
            owner.BringToFront(this);
            return;
        }

        transform.SetAsLastSibling();
    }

    public void MinimizeTo(RectTransform target)
    {
        if (target == null || isMinimized)
            return;

        CacheComponents();
        StopOpenTween(false);
        StopCloseTween(false);
        bool keepRestorePosition = isRestoringFromMinimize;
        StopMinimizeTween(false);

        if (!keepRestorePosition)
            restoreAnchoredPosition = RectTransform.anchoredPosition;

        restoreScale = defaultScale;
        isRestoringFromMinimize = false;
        isOpen = true;
        isMinimized = true;
        SetInteraction(false);
        PlayMinimizeTweenAsync(target, true, minimizeTweenVersion).Forget();
    }

    public void RestoreFrom(RectTransform target)
    {
        CacheComponents();
        gameObject.SetActive(true);
        StopOpenTween(false);
        StopCloseTween(false);
        StopMinimizeTween(false);

        isOpen = true;
        isMinimized = false;
        isRestoringFromMinimize = true;
        SetInteraction(false);
        PlayMinimizeTweenAsync(target, false, minimizeTweenVersion).Forget();
    }

    public void Maximize()
    {
        if (!allowResize || isMinimized || isMaximized)
            return;

        RectTransform parentRect = RectTransform.parent as RectTransform;
        if (parentRect == null)
            return;

        CacheComponents();
        StopOpenTween(true);
        StopCloseTween(true);
        StopMinimizeTween(false);
        StoreNormalGeometry();

        Rect parentLocalRect = parentRect.rect;
        Vector2 targetSize = parentLocalRect.size;
        RectTransform.sizeDelta = targetSize;
        RectTransform.anchoredPosition = GetAnchoredPositionForParentLocalPivot(
            parentRect,
            new Vector2(
                parentLocalRect.xMin + targetSize.x * RectTransform.pivot.x,
                parentLocalRect.yMin + targetSize.y * RectTransform.pivot.y));

        isMaximized = true;
        RefreshMaximizeButtonVisual();
        SetAlpha(1f);
        SetInteraction(true);
        BringToFront();
    }

    public void RestoreMaximized()
    {
        if (!isMaximized)
            return;

        CacheComponents();
        StopOpenTween(true);
        StopCloseTween(true);
        StopMinimizeTween(false);
        ApplyNormalGeometry();
        isMaximized = false;
        RefreshMaximizeButtonVisual();
        SetAlpha(1f);
        SetInteraction(true);
        BringToFront();
    }

    public void ResizeFromBottomRight(Vector2 localPointerDelta)
    {
        ResizeFromBottomRight(RectTransform.anchoredPosition, RectTransform.sizeDelta, localPointerDelta);
    }

    public void ResizeToSize(Vector2 targetSize)
    {
        if (!allowResize || isMinimized || isMaximized)
            return;

        ResizeToSizeInternal(targetSize);
    }

    public void SetContentDrivenFixedSize(Vector2 targetSize)
    {
        if (allowResize)
            return;

        ResizeToSizeInternal(targetSize);
        fixedSizeDelta = RectTransform.sizeDelta;
        hasCachedFixedSize = true;
        isMaximized = false;
        hasNormalGeometry = false;
    }

    private void ResizeToSizeInternal(Vector2 targetSize)
    {
        CacheComponents();

        Vector2 safeMinimumSize = new Vector2(
            Mathf.Max(1f, minimumSize.x),
            Mathf.Max(1f, minimumSize.y));

        Vector2 nextSize = new Vector2(
            Mathf.Max(safeMinimumSize.x, targetSize.x),
            Mathf.Max(safeMinimumSize.y, targetSize.y));

        RectTransform parentRect = RectTransform.parent as RectTransform;
        if (parentRect == null)
        {
            RectTransform.sizeDelta = nextSize;
            return;
        }

        Rect parentLocalRect = parentRect.rect;
        nextSize.x = Mathf.Min(nextSize.x, Mathf.Max(safeMinimumSize.x, parentLocalRect.width));
        nextSize.y = Mathf.Min(nextSize.y, Mathf.Max(safeMinimumSize.y, parentLocalRect.height));

        if (!TryGetWindowBounds(parentRect, out Rect bounds))
        {
            RectTransform.sizeDelta = nextSize;
            return;
        }

        float left = bounds.xMin;
        float top = bounds.yMax;
        float right = left + nextSize.x;
        float bottom = top - nextSize.y;

        if (right > parentLocalRect.xMax)
        {
            float correction = right - parentLocalRect.xMax;
            left -= correction;
            right -= correction;
        }

        if (left < parentLocalRect.xMin)
        {
            float correction = parentLocalRect.xMin - left;
            left += correction;
            right += correction;
        }

        if (bottom < parentLocalRect.yMin)
        {
            float correction = parentLocalRect.yMin - bottom;
            bottom += correction;
            top += correction;
        }

        if (top > parentLocalRect.yMax)
        {
            float correction = top - parentLocalRect.yMax;
            bottom -= correction;
            top -= correction;
        }

        Vector2 nextPivotLocalPosition = new Vector2(
            left + nextSize.x * RectTransform.pivot.x,
            bottom + nextSize.y * RectTransform.pivot.y);

        RectTransform.sizeDelta = nextSize;
        RectTransform.anchoredPosition = GetAnchoredPositionForParentLocalPivot(parentRect, nextPivotLocalPosition);
    }

    public void ResizeFromBottomRight(Vector2 startAnchoredPosition, Vector2 startSizeDelta, Vector2 localPointerDelta)
    {
        ResizeFromEdges(
            startAnchoredPosition,
            startSizeDelta,
            localPointerDelta,
            OSProgramResizeEdges.Right | OSProgramResizeEdges.Bottom);
    }

    public void ResizeFromEdges(
        Vector2 startAnchoredPosition,
        Vector2 startSizeDelta,
        Vector2 localPointerDelta,
        OSProgramResizeEdges resizeEdges)
    {
        if (!allowResize || isMinimized || isMaximized)
            return;

        RectTransform parentRect = RectTransform.parent as RectTransform;
        if (parentRect == null)
            return;

        if (!TryGetWindowBounds(parentRect, startAnchoredPosition, startSizeDelta, out Rect bounds))
            return;

        Vector2 safeMinimumSize = new Vector2(
            Mathf.Max(1f, minimumSize.x),
            Mathf.Max(1f, minimumSize.y));
        Rect parentLocalRect = parentRect.rect;
        float left = bounds.xMin;
        float right = bounds.xMax;
        float bottom = bounds.yMin;
        float top = bounds.yMax;

        if (resizeEdges.HasFlag(OSProgramResizeEdges.Left))
            left = Mathf.Clamp(left + localPointerDelta.x, parentLocalRect.xMin, right - safeMinimumSize.x);

        if (resizeEdges.HasFlag(OSProgramResizeEdges.Right))
            right = Mathf.Clamp(right + localPointerDelta.x, left + safeMinimumSize.x, parentLocalRect.xMax);

        if (resizeEdges.HasFlag(OSProgramResizeEdges.Top))
            top = Mathf.Clamp(top + localPointerDelta.y, bottom + safeMinimumSize.y, parentLocalRect.yMax);

        if (resizeEdges.HasFlag(OSProgramResizeEdges.Bottom))
            bottom = Mathf.Clamp(bottom + localPointerDelta.y, parentLocalRect.yMin, top - safeMinimumSize.y);

        float nextWidth = Mathf.Max(safeMinimumSize.x, right - left);
        float nextHeight = Mathf.Max(safeMinimumSize.y, top - bottom);
        Vector2 nextSize = new Vector2(nextWidth, nextHeight);
        Vector2 nextPivotLocalPosition = new Vector2(
            left + nextSize.x * RectTransform.pivot.x,
            bottom + nextSize.y * RectTransform.pivot.y);

        RectTransform.sizeDelta = nextSize;
        RectTransform.anchoredPosition = GetAnchoredPositionForParentLocalPivot(parentRect, nextPivotLocalPosition);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (isMinimized)
            return;

        BringToFront();
    }

    private void OnTransformChildrenChanged()
    {
        InstallInteractiveChildFocusRelays();
    }

    private void InstallInteractiveChildFocusRelays()
    {
        if (!Application.isPlaying || !focusInteractiveChildrenOnPointerDown || isInstallingFocusRelays)
            return;

        isInstallingFocusRelays = true;

        try
        {
            Selectable[] selectables = GetComponentsInChildren<Selectable>(true);

            for (int i = 0; i < selectables.Length; i++)
                InstallFocusRelay(selectables[i] != null ? selectables[i].gameObject : null);

            MonoBehaviour[] behaviours = GetComponentsInChildren<MonoBehaviour>(true);

            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];

                if (behaviour == null
                    || behaviour is OSProgramWindow
                    || behaviour is OSProgramWindowFocusRelay
                    || behaviour is OSProgramDragHandle
                    || behaviour is OSProgramResizeHandle)
                {
                    continue;
                }

                if (behaviour is IPointerDownHandler)
                    InstallFocusRelay(behaviour.gameObject);
            }
        }
        finally
        {
            isInstallingFocusRelays = false;
        }
    }

    private void InstallFocusRelay(GameObject target)
    {
        if (target == null || target == gameObject)
            return;

        if (target.GetComponent<OSProgramWindowFocusRelay>() != null)
            return;

        OSProgramWindow targetWindow = target.GetComponentInParent<OSProgramWindow>(true);
        if (targetWindow != this)
            return;

        OSProgramWindowFocusRelay relay = target.AddComponent<OSProgramWindowFocusRelay>();
        relay.SetWindow(this);
    }

    private void CacheComponents()
    {
        rectTransform = GetComponent<RectTransform>();

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (stateText == null)
        {
            TMP_Text[] textComponents = GetComponentsInChildren<TMP_Text>(true);

            for (int i = 0; i < textComponents.Length; i++)
            {
                if (textComponents[i].name != "StateText")
                    continue;

                stateText = textComponents[i];
                break;
            }
        }
    }

    private void CacheFixedSize()
    {
        if (allowResize || hasCachedFixedSize)
            return;

        fixedSizeDelta = RectTransform.sizeDelta;
        hasCachedFixedSize = true;
    }

    private void ApplyFixedSize()
    {
        if (allowResize)
            return;

        CacheFixedSize();
        isMaximized = false;
        hasNormalGeometry = false;
        RectTransform.sizeDelta = fixedSizeDelta;
    }

    private static bool IsButtonTarget(GameObject target, Button button)
    {
        return button != null
            && target != null
            && target.transform.IsChildOf(button.transform);
    }

    private void RefreshStateText()
    {
        if (stateText != null)
            stateText.text = DisplayName;
    }

    private string ResolveDisplayName()
    {
        return !string.IsNullOrWhiteSpace(stateTextOverride)
            ? stateTextOverride
            : programDefinition != null ? programDefinition.DisplayName : string.Empty;
    }

    private void SubscribeProgramDefinitionDisplayName()
    {
        if (displayNameDefinition == programDefinition)
            return;

        UnsubscribeProgramDefinitionDisplayName();
        displayNameDefinition = programDefinition;

        if (displayNameDefinition != null)
            displayNameDefinition.RegisterDisplayNameChanged(HandleProgramDefinitionDisplayNameChanged);
    }

    private void UnsubscribeProgramDefinitionDisplayName()
    {
        if (displayNameDefinition != null)
            displayNameDefinition.UnregisterDisplayNameChanged(HandleProgramDefinitionDisplayNameChanged);

        displayNameDefinition = null;
    }

    private void HandleProgramDefinitionDisplayNameChanged(string _)
    {
        if (!string.IsNullOrWhiteSpace(stateTextOverride))
            return;

        RefreshStateText();
        DisplayNameChanged?.Invoke(DisplayName);
    }

    private void BindCloseButton()
    {
        if (closeButton == null)
            return;

        closeButton.onClick.RemoveListener(RequestClose);
        closeButton.onClick.AddListener(RequestClose);
    }

    private void BindMinimizeButton()
    {
        if (minimizeButton == null)
            return;

        minimizeButton.onClick.RemoveListener(RequestMinimize);
        minimizeButton.onClick.AddListener(RequestMinimize);
    }

    private void BindMaximizeButton()
    {
        if (maximizeButton == null)
            return;

        maximizeButton.onClick.RemoveListener(RequestMaximizeToggle);
        maximizeButton.onClick.AddListener(RequestMaximizeToggle);
    }

    private void CacheMaximizeButtonVisual()
    {
        if (maximizeButton == null)
            return;

        if (maximizeButtonImage == null)
            maximizeButtonImage = maximizeButton.targetGraphic as Image;

        if (maximizeButtonImage == null)
            maximizeButtonImage = maximizeButton.GetComponent<Image>();

        if (maximizeButtonImage == null || hasCachedNormalMaximizeButtonSprite)
            return;

        normalMaximizeButtonSprite = maximizeButtonImage.sprite;
        hasCachedNormalMaximizeButtonSprite = true;
    }

    private void RefreshMaximizeButtonVisual()
    {
        CacheMaximizeButtonVisual();

        if (maximizeButton != null)
        {
            if (!allowResize && minimizeButton != null)
            {
                RectTransform minimizeButtonRect = minimizeButton.transform as RectTransform;
                RectTransform maximizeButtonRect = maximizeButton.transform as RectTransform;
                if (minimizeButtonRect != null && maximizeButtonRect != null)
                    minimizeButtonRect.anchoredPosition = maximizeButtonRect.anchoredPosition;
            }

            maximizeButton.gameObject.SetActive(allowResize);
            maximizeButton.interactable = allowResize;
        }

        if (maximizeButtonImage == null || !hasCachedNormalMaximizeButtonSprite)
            return;

        maximizeButtonImage.sprite = isMaximized && maximizedButtonSprite != null
            ? maximizedButtonSprite
            : normalMaximizeButtonSprite;
    }

    private void ValidateRequiredReferences()
    {
        if (closeButton == null)
            Debug.LogError($"{name} must have a close button assigned.", this);
    }

    private void PlayOpenTween()
    {
        StopCloseTween(false);
        StopOpenTween(false);
        isOpenTweenPlaying = true;
        PlayScaleBounceAsync(openTweenVersion).Forget();
    }

    private async UniTask PlayMinimizeTweenAsync(RectTransform target, bool minimizing, int version)
    {
        float duration = Mathf.Max(0.01f, minimizeTweenDuration);
        const int stepCount = 5;
        float stepDelay = duration / stepCount;
        Vector2 startPosition = RectTransform.anchoredPosition;
        Vector2 targetPosition = minimizing
            ? GetTargetAnchoredPosition(target)
            : restoreAnchoredPosition;
        Vector3 startScale = transform.localScale;
        Vector3 targetScale = minimizing
            ? restoreScale * minimizeEndScale
            : restoreScale;
        float startAlpha = canvasGroup != null ? canvasGroup.alpha : 1f;
        float targetAlpha = minimizing ? 0f : 1f;

        if (!minimizing && target != null)
        {
            RectTransform.anchoredPosition = GetTargetAnchoredPosition(target);
            transform.localScale = restoreScale * minimizeEndScale;
            SetAlpha(0f);

            startPosition = RectTransform.anchoredPosition;
            startScale = transform.localScale;
            startAlpha = 0f;
        }

        for (int step = 1; step <= stepCount; step++)
        {
            await UniTask.WaitUntil((Window: this, Version: version, End: Time.realtimeSinceStartupAsDouble + stepDelay),
                static state => state.Window == null || state.Version != state.Window.minimizeTweenVersion
                    || Time.realtimeSinceStartupAsDouble >= state.End, PlayerLoopTiming.LastUpdate);
            if (this == null || version != minimizeTweenVersion)
                return;
            float t = step / (float)stepCount;
            float eased = EaseOutCubic(t);

            RectTransform.anchoredPosition = Vector2.LerpUnclamped(startPosition, targetPosition, eased);
            transform.localScale = Vector3.LerpUnclamped(startScale, targetScale, eased);
            SetAlpha(Mathf.Lerp(startAlpha, targetAlpha, eased));
        }

        RectTransform.anchoredPosition = targetPosition;
        transform.localScale = targetScale;
        SetAlpha(targetAlpha);

        if (!minimizing)
        {
            isRestoringFromMinimize = false;
            SetInteraction(true);
        }

    }

    private void StopMinimizeTween(bool resetVisuals)
    {
        minimizeTweenVersion++;

        isRestoringFromMinimize = false;

        if (!resetVisuals)
            return;

        transform.localScale = defaultScale;
        SetAlpha(1f);
        SetInteraction(true);
    }

    private void ApplyRestoredMinimizedState()
    {
        StopOpenTween(true);
        StopCloseTween(true);
        StopMinimizeTween(false);

        isOpen = true;
        isMinimized = true;
        isRestoringFromMinimize = false;
        restoreScale = defaultScale;
        transform.localScale = defaultScale * minimizeEndScale;
        SetAlpha(0f);
        SetInteraction(false);
    }

    private async UniTask PlayScaleBounceAsync(int version)
    {
        float duration = Mathf.Max(0.1f, openTweenDuration);
        const int stepCount = 3;
        float stepDelay = duration / stepCount;

        transform.localScale = defaultScale * openStartScale;

        for (int step = 1; step <= stepCount; step++)
        {
            // 게임 시간이 멈춰도 중단 번호를 매 프레임 확인한다. 정적 조건식은 캡처 객체를 만들지 않는다.
            await UniTask.WaitUntil((Window: this, Version: version, End: Time.timeAsDouble + stepDelay),
                static state => state.Window == null || state.Version != state.Window.openTweenVersion
                    || Time.timeAsDouble >= state.End, PlayerLoopTiming.LastUpdate);
            if (this == null || version != openTweenVersion)
                return;
            float t = step / (float)stepCount;
            float scale = Mathf.Lerp(openStartScale, 1f, EaseOut(t));
            transform.localScale = defaultScale * scale;
        }

        transform.localScale = defaultScale;
        isOpenTweenPlaying = false;
    }

    private void StopOpenTween(bool resetScale)
    {
        openTweenVersion++;
        isOpenTweenPlaying = false;

        if (resetScale)
            transform.localScale = defaultScale;
    }

    private void PlayCloseTween()
    {
        StopOpenTween(false);
        StopCloseTween(false);
        PlayCloseScaleAsync(closeTweenVersion).Forget();
    }

    private async UniTask PlayCloseScaleAsync(int version)
    {
        Vector3 startScale = transform.localScale;
        float duration = Mathf.Max(0.1f, closeTweenDuration);
        const int stepCount = 3;
        float stepDelay = duration / stepCount;

        for (int step = 1; step <= stepCount; step++)
        {
            await UniTask.WaitUntil((Window: this, Version: version, End: Time.timeAsDouble + stepDelay),
                static state => state.Window == null || state.Version != state.Window.closeTweenVersion
                    || Time.timeAsDouble >= state.End, PlayerLoopTiming.LastUpdate);
            if (this == null || version != closeTweenVersion)
                return;
            float t = step / (float)stepCount;
            float eased = t * t;
            float scale = Mathf.Lerp(1f, closeEndScale, eased);
            transform.localScale = startScale * scale;

            if (fadeOutOnClose)
                SetAlpha(Mathf.Lerp(1f, 0f, eased));
        }

        transform.localScale = defaultScale;
        FinishClose();
    }

    private void StopCloseTween(bool resetScale)
    {
        closeTweenVersion++;

        if (resetScale)
            transform.localScale = defaultScale;

        if (resetScale)
            SetAlpha(1f);
    }

    private void SetAlpha(float alpha)
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        canvasGroup.alpha = alpha;
    }

    private void SetInteraction(bool enabled)
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        canvasGroup.interactable = enabled;
        canvasGroup.blocksRaycasts = enabled;
    }

    private void FinishClose()
    {
        StopMinimizeTween(false);
        transform.localScale = defaultScale;
        isOpen = false;
        isMinimized = false;

        if (isMaximized)
        {
            ApplyNormalGeometry();
            isMaximized = false;
            RefreshMaximizeButtonVisual();
        }

        if (hideInsteadOfDeactivateOnClose)
        {
            SetAlpha(0f);
            SetInteraction(false);
            NotifyOwnerClosed();
            return;
        }

        SetAlpha(1f);
        gameObject.SetActive(false);
        NotifyOwnerClosed();
    }

    private void NotifyOwnerClosed()
    {
        if (owner != null)
            owner.NotifyProgramClosed(this);
    }

    private void StoreNormalGeometry()
    {
        normalAnchoredPosition = RectTransform.anchoredPosition;
        normalSizeDelta = RectTransform.sizeDelta;
        hasNormalGeometry = true;
    }

    private void ApplyNormalGeometry()
    {
        if (!hasNormalGeometry)
            return;

        RectTransform.anchoredPosition = normalAnchoredPosition;
        RectTransform.sizeDelta = normalSizeDelta;
    }

    private bool TryGetWindowBounds(RectTransform parentRect, out Rect bounds)
    {
        return TryGetWindowBounds(parentRect, RectTransform.anchoredPosition, RectTransform.rect.size, out bounds);
    }

    private bool TryGetWindowBounds(
        RectTransform parentRect,
        Vector2 anchoredPosition,
        Vector2 size,
        out Rect bounds)
    {
        bounds = default;

        if (parentRect == null)
            return false;

        Vector2 pivotLocalPosition = GetParentLocalPivotPosition(parentRect, anchoredPosition);
        float left = pivotLocalPosition.x - size.x * RectTransform.pivot.x;
        float bottom = pivotLocalPosition.y - size.y * RectTransform.pivot.y;
        bounds = new Rect(left, bottom, size.x, size.y);
        return size.x > 0f && size.y > 0f;
    }

    private Vector2 GetParentLocalPivotPosition(RectTransform parentRect)
    {
        return GetParentLocalPivotPosition(parentRect, RectTransform.anchoredPosition);
    }

    private Vector2 GetParentLocalPivotPosition(RectTransform parentRect, Vector2 anchoredPosition)
    {
        return GetAnchorReference(parentRect) + anchoredPosition;
    }

    private Vector2 GetAnchoredPositionForParentLocalPivot(RectTransform parentRect, Vector2 parentLocalPivotPosition)
    {
        return parentLocalPivotPosition - GetAnchorReference(parentRect);
    }

    private Vector2 GetAnchorReference(RectTransform parentRect)
    {
        Rect parentLocalRect = parentRect.rect;
        return new Vector2(
            parentLocalRect.xMin + parentLocalRect.width * Mathf.Lerp(RectTransform.anchorMin.x, RectTransform.anchorMax.x, RectTransform.pivot.x),
            parentLocalRect.yMin + parentLocalRect.height * Mathf.Lerp(RectTransform.anchorMin.y, RectTransform.anchorMax.y, RectTransform.pivot.y));
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.7f;
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    private static float EaseOut(float t)
    {
        return 1f - (1f - t) * (1f - t);
    }

    private Vector2 GetTargetAnchoredPosition(RectTransform target)
    {
        if (target == null || RectTransform.parent == null)
            return RectTransform.anchoredPosition;

        RectTransform parentRect = RectTransform.parent as RectTransform;
        if (parentRect == null)
            return RectTransform.anchoredPosition;

        Vector3[] worldCorners = new Vector3[4];
        target.GetWorldCorners(worldCorners);
        Vector3 worldCenter = (worldCorners[0] + worldCorners[2]) * 0.5f;
        Vector2 localTarget = parentRect.InverseTransformPoint(worldCenter);
        Rect parentLocalRect = parentRect.rect;
        Vector2 anchorReference = new Vector2(
            parentLocalRect.xMin + parentLocalRect.width * Mathf.Lerp(RectTransform.anchorMin.x, RectTransform.anchorMax.x, RectTransform.pivot.x),
            parentLocalRect.yMin + parentLocalRect.height * Mathf.Lerp(RectTransform.anchorMin.y, RectTransform.anchorMax.y, RectTransform.pivot.y));

        return localTarget - anchorReference;
    }

    private static float EaseOutCubic(float t)
    {
        float x = 1f - t;
        return 1f - x * x * x;
    }
}
