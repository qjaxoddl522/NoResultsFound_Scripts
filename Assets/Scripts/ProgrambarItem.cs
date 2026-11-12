using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

public class ProgrambarItem : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField, Tooltip("프로그램 아이콘을 표시할 이미지")]
    private Image iconImage;
    [SerializeField, Tooltip("프로그램 이름을 표시할 텍스트")]
    private TMP_Text nameText;
    [SerializeField, Tooltip("포커스 상태를 표시할 배경 그래픽")]
    private Graphic backGraphic;
    [SerializeField, Tooltip("포커스가 아닐 때 Back 알파")]
    private float unfocusedAlpha = 0.2f;
    [SerializeField, Tooltip("생성 트윈 시간")]
    private float enterTweenDuration = 0.16f;
    [SerializeField, Tooltip("생성 시작 스케일")]
    private float enterStartScale = 0.85f;
    [SerializeField, Tooltip("생성 중 살짝 커지는 스케일")]
    private float enterOvershootScale = 1.05f;
    [SerializeField, Tooltip("삭제 트윈 시간")]
    private float exitTweenDuration = 0.1f;
    [SerializeField, Tooltip("삭제 끝 스케일")]
    private float exitEndScale = 0.85f;
    [SerializeField, Tooltip("순서 변경 이동 효과를 적용할 시각 루트. 비어 있으면 직계 UI 자식들을 이동")]
    private RectTransform reorderVisualRoot;

    private OSProgramWindow window;
    private Action<OSProgramWindow> focusRequested;
    private Programbar owner;
    private readonly System.Collections.Generic.List<RectTransform> reorderVisualRects = new System.Collections.Generic.List<RectTransform>();
    private readonly System.Collections.Generic.Dictionary<RectTransform, Vector2> reorderBasePositions = new System.Collections.Generic.Dictionary<RectTransform, Vector2>();
    private float focusedAlpha = 1f;
    private float targetBackAlpha;
    private CanvasGroup canvasGroup;
    private Coroutine visibilityTween;
    private Coroutine reorderTween;
    private Vector3 defaultScale = Vector3.one;
    private Vector2 currentReorderOffset;
    private ProgramBrowserController browserSource;
    private OSProgramWindow displayNameSource;
    private string defaultProgramName = string.Empty;
    private bool isExiting;
    private bool suppressNextClick;

    public OSProgramWindow Window => window;

    private void Awake()
    {
        CacheReferences();
        CaptureFocusedAlpha();
        defaultScale = transform.localScale;
        SetBackAlpha(unfocusedAlpha);
    }

    private void OnEnable()
    {
        CacheReferences();
        SubscribeWindowDisplayName();
        SubscribeBrowserSource();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        SetBackAlpha(targetBackAlpha);
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        UnsubscribeWindowDisplayName();
        UnsubscribeBrowserSource();
        StopVisibilityTween(false);
        StopReorderTween(true);
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        UnsubscribeWindowDisplayName();
        UnsubscribeBrowserSource();
    }

    private void Update()
    {
        if (backGraphic == null)
            return;

        SetBackAlpha(targetBackAlpha);
    }

    public void Configure(OSProgramWindow nextWindow, OSProgramDefinition program, Action<OSProgramWindow> onFocusRequested, Programbar ownerProgrambar)
    {
        window = nextWindow;
        focusRequested = onFocusRequested;
        owner = ownerProgrambar;
        isExiting = false;
        suppressNextClick = false;

        CacheReferences();
        ApplyProgram(program);
        SubscribeWindowDisplayName();
        SubscribeBrowserSource();
        SetFocused(false, true);
    }

    public void SetFocused(bool focused, bool instant = false)
    {
        targetBackAlpha = focused ? focusedAlpha : unfocusedAlpha;
        SetBackAlpha(targetBackAlpha);
    }

    public void PlayEnter()
    {
        CacheReferences();
        StopVisibilityTween(false);
        transform.localScale = defaultScale;
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;
    }

    public void PlayExitThenDestroy()
    {
        CacheReferences();
        StopVisibilityTween(false);
        StopReorderTween(true);
        isExiting = true;
        Destroy(gameObject);
    }

    public void PlayReorderOffset(Vector2 rootDelta, float duration)
    {
        CacheReferences();
        CacheReorderVisuals();
        StopReorderTween(true);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (suppressNextClick)
        {
            suppressNextClick = false;
            return;
        }

        if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            return;

        if (window != null)
            focusRequested?.Invoke(window);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (isExiting || owner == null)
            return;

        if (owner.BeginItemDrag(this, eventData))
            suppressNextClick = true;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (owner != null)
            owner.DragItem(this, eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (owner != null)
            owner.EndItemDrag(this, eventData);
    }

    private void CacheReferences()
    {
        if (iconImage == null)
            iconImage = FindChildComponent<Image>("Icon");

        if (nameText == null)
            nameText = FindChildComponent<TMP_Text>("Text");

        if (backGraphic == null)
            backGraphic = FindChildComponent<Graphic>("Back");

        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }
    }

    private void CacheReorderVisuals()
    {
        reorderVisualRects.Clear();
        reorderBasePositions.Clear();

        if (reorderVisualRoot != null)
        {
            AddReorderVisualRect(reorderVisualRoot);
            return;
        }

        Transform ownTransform = transform;
        for (int i = 0; i < ownTransform.childCount; i++)
        {
            RectTransform childRect = ownTransform.GetChild(i) as RectTransform;
            if (childRect != null)
                AddReorderVisualRect(childRect);
        }
    }

    private void AddReorderVisualRect(RectTransform rect)
    {
        if (rect == null)
            return;

        reorderVisualRects.Add(rect);
        reorderBasePositions[rect] = rect.anchoredPosition - currentReorderOffset;
    }

    private void CaptureFocusedAlpha()
    {
        if (backGraphic != null)
            focusedAlpha = backGraphic.color.a;
    }

    private void ApplyProgram(OSProgramDefinition program)
    {
        defaultProgramName = program != null
            ? program.name
            : window != null
                ? window.name
                : string.Empty;

        if (iconImage != null)
        {
            Sprite icon = ResolveIcon(program);
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
        }

        if (nameText != null)
            RefreshNameText();
    }

    private void SubscribeWindowDisplayName()
    {
        if (displayNameSource == window)
        {
            RefreshNameText();
            return;
        }

        UnsubscribeWindowDisplayName();
        displayNameSource = window;

        if (displayNameSource != null)
            displayNameSource.DisplayNameChanged += HandleWindowDisplayNameChanged;

        RefreshNameText();
    }

    private void UnsubscribeWindowDisplayName()
    {
        if (displayNameSource != null)
            displayNameSource.DisplayNameChanged -= HandleWindowDisplayNameChanged;

        displayNameSource = null;
    }

    private void HandleWindowDisplayNameChanged(string displayName)
    {
        RefreshNameText();
    }

    private void SubscribeBrowserSource()
    {
        ProgramBrowserController nextSource = window != null
            ? window.GetComponentInChildren<ProgramBrowserController>(true)
            : null;

        if (browserSource == nextSource)
        {
            RefreshBrowserName();
            return;
        }

        UnsubscribeBrowserSource();
        browserSource = nextSource;

        if (browserSource != null)
            browserSource.CurrentSiteChanged += HandleBrowserSiteChanged;

        RefreshNameText();
    }

    private void UnsubscribeBrowserSource()
    {
        if (browserSource != null)
            browserSource.CurrentSiteChanged -= HandleBrowserSiteChanged;

        browserSource = null;
    }

    private void HandleBrowserSiteChanged(ProgramBrowserSiteData site)
    {
        RefreshNameText();
    }

    private void RefreshBrowserName()
    {
        RefreshNameText();
    }

    private void RefreshNameText()
    {
        if (nameText == null)
            return;

        string pageName = browserSource != null
            ? browserSource.CurrentPageDisplayName
            : string.Empty;
        if (!string.IsNullOrWhiteSpace(pageName))
        {
            nameText.text = pageName;
            return;
        }

        nameText.text = window != null && !string.IsNullOrWhiteSpace(window.DisplayName)
                ? window.DisplayName
                : defaultProgramName;
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        RefreshNameText();
    }

    private static Sprite ResolveIcon(OSProgramDefinition program)
    {
        if (program == null)
            return null;

        return OSProgramIcon.FindIconSprite(program);
    }

    private void SetBackAlpha(float alpha)
    {
        if (backGraphic == null)
            return;

        Color color = backGraphic.color;
        color.a = Mathf.Clamp01(alpha);
        backGraphic.color = color;
    }

    private IEnumerator PlayEnterTween()
    {
        float duration = Mathf.Max(0.01f, enterTweenDuration);
        float overshootTime = duration * 0.65f;
        float elapsed = 0f;

        transform.localScale = defaultScale * enterStartScale;
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        while (elapsed < overshootTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / overshootTime);
            float eased = EaseOutBack(t);
            transform.localScale = defaultScale * Mathf.LerpUnclamped(enterStartScale, enterOvershootScale, eased);
            canvasGroup.alpha = Mathf.Lerp(0f, 1f, t);
            yield return null;
        }

        elapsed = 0f;
        float settleTime = Mathf.Max(0.01f, duration - overshootTime);

        while (elapsed < settleTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / settleTime);
            transform.localScale = defaultScale * Mathf.Lerp(enterOvershootScale, 1f, EaseOut(t));
            canvasGroup.alpha = 1f;
            yield return null;
        }

        transform.localScale = defaultScale;
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;
        visibilityTween = null;
    }

    private IEnumerator PlayExitTween()
    {
        float duration = Mathf.Max(0.01f, exitTweenDuration);
        float elapsed = 0f;
        Vector3 startScale = transform.localScale;
        float startAlpha = canvasGroup.alpha;

        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EaseOut(t);
            transform.localScale = Vector3.Lerp(startScale, defaultScale * exitEndScale, eased);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
            yield return null;
        }

        visibilityTween = null;
        Destroy(gameObject);
    }

    private void StopVisibilityTween(bool resetVisuals)
    {
        if (visibilityTween != null)
        {
            StopCoroutine(visibilityTween);
            visibilityTween = null;
        }

        if (!resetVisuals)
            return;

        transform.localScale = defaultScale;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }
    }

    private IEnumerator PlayReorderOffsetTween(Vector2 startOffset, float duration)
    {
        float tweenDuration = Mathf.Max(0.01f, duration);
        float elapsed = 0f;

        SetReorderOffset(startOffset);

        while (elapsed < tweenDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / tweenDuration);
            SetReorderOffset(Vector2.LerpUnclamped(startOffset, Vector2.zero, EaseOutCubic(t)));
            yield return null;
        }

        SetReorderOffset(Vector2.zero);
        reorderTween = null;
    }

    private void SetReorderOffset(Vector2 offset)
    {
        currentReorderOffset = offset;

        for (int i = 0; i < reorderVisualRects.Count; i++)
        {
            RectTransform rect = reorderVisualRects[i];
            if (rect == null || !reorderBasePositions.TryGetValue(rect, out Vector2 basePosition))
                continue;

            rect.anchoredPosition = basePosition + offset;
        }
    }

    private void StopReorderTween(bool resetVisuals)
    {
        if (reorderTween != null)
        {
            StopCoroutine(reorderTween);
            reorderTween = null;
        }

        if (resetVisuals)
            SetReorderOffset(Vector2.zero);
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

    private static float EaseOutCubic(float t)
    {
        float x = 1f - t;
        return 1f - x * x * x;
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName && children[i].TryGetComponent(out T component))
                return component;
        }

        return GetComponentInChildren<T>(true);
    }

}
