using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MusicTrackListItemView : MonoBehaviour, IPointerClickHandler
{
    private const float MarqueeOverflowTolerance = 1f;
    private const float DoubleClickIntervalSeconds = 0.35f;

    private static MusicTrackListItemView lastClickedRow;
    private static float lastClickedTime = float.NegativeInfinity;
    private static MusicTrackListItemView currentPressedRow;
    private static int pointerPressSerial;
    private static int lastClickedPointerPressSerial = -1;

    [SerializeField] private Image background;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text durationText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Color normalColor = new Color32(232, 225, 210, 255);
    [SerializeField] private Color selectedColor = new Color32(0, 0, 128, 255);
    [SerializeField] private Color normalTextColor = Color.black;
    [SerializeField] private Color selectedTextColor = Color.white;

    [Header("Selected Title Marquee")]
    [SerializeField, Min(1f)] private float marqueeFramesPerSecond = 5f;
    [SerializeField, Min(1f)] private float marqueePixelsPerSecond = 36f;
    [SerializeField, Min(0f)] private float marqueeInitialHoldSeconds = 0.2f;

    private MusicTrackSO track;
    private int index;
    private Action<int> selectAction;
    private Action<int> doubleClickAction;
    private LocalizedString subscribedTitle;
    private RectTransform titleViewport;
    private RectTransform titleRect;
    private string displayedTitle = string.Empty;
    private bool selected;
    private bool marqueeEnabled;
    private bool marqueeActive;
    private bool marqueeReturnPending;
    private bool marqueeLayoutPending;
    private float marqueePositionX;
    private float marqueeTextWidth;
    private float marqueeViewportWidth;
    private float nextMarqueeFrameTime;
    private float marqueeHoldUntil;

    private void Awake()
    {
        EnsureTitleViewport();
    }

    public void Configure(
        MusicTrackSO value,
        int rowIndex,
        bool selected,
        bool current,
        bool playing,
        bool enableSelectedTitleMarquee,
        Action<int> onSelect,
        Action<int> onDoubleClick)
    {
        bool marqueeStateChanged = track != value
            || this.selected != selected
            || marqueeEnabled != enableSelectedTitleMarquee;
        UnsubscribeTitle();
        track = value;
        index = rowIndex;
        selectAction = onSelect;
        doubleClickAction = onDoubleClick;
        this.selected = selected;
        marqueeEnabled = enableSelectedTitleMarquee;

        if (track != null && track.LocalizedTitle != null && !track.LocalizedTitle.IsEmpty)
        {
            subscribedTitle = track.LocalizedTitle;
            subscribedTitle.StringChanged += HandleTitleChanged;
        }

        SetDisplayedTitle(
            track != null ? track.GetDisplayTitle() : string.Empty,
            marqueeStateChanged);
        if (durationText != null)
            durationText.text = FormatTime(track != null ? track.Duration : 0f);
        if (statusText != null)
            statusText.text = current ? (playing ? ">" : "||") : string.Empty;

        Color rowColor = selected ? selectedColor : normalColor;
        Color textColor = selected ? selectedTextColor : normalTextColor;
        if (background != null)
            background.color = rowColor;
        if (titleText != null)
            titleText.color = textColor;
        if (durationText != null)
            durationText.color = textColor;
        if (statusText != null)
            statusText.color = textColor;
    }

    private void Update()
    {
        if (!selected || !marqueeEnabled || titleText == null)
            return;

        if (marqueeLayoutPending
            || (titleViewport != null
                && !Mathf.Approximately(marqueeViewportWidth, titleViewport.rect.width)))
        {
            RefreshMarqueeLayout();
        }

        if (marqueeReturnPending)
        {
            if (Time.unscaledTime < nextMarqueeFrameTime)
                return;

            ResetTitleLayout();
            return;
        }

        if (!marqueeActive || Time.unscaledTime < marqueeHoldUntil)
            return;

        if (Time.unscaledTime < nextMarqueeFrameTime)
            return;

        float frameInterval = 1f / Mathf.Max(1f, marqueeFramesPerSecond);
        nextMarqueeFrameTime = Time.unscaledTime + frameInterval;

        marqueePositionX -= marqueePixelsPerSecond * frameInterval;
        float finalPositionX = marqueeViewportWidth - marqueeTextWidth;
        if (marqueePositionX <= finalPositionX)
        {
            // The library title makes one pass only. Once its end has been
            // revealed for one marquee frame, return to the normal position.
            marqueePositionX = finalPositionX;
            SetMarqueePosition(marqueePositionX);
            marqueeActive = false;
            marqueeReturnPending = true;
            nextMarqueeFrameTime = Time.unscaledTime + frameInterval;
            return;
        }

        SetMarqueePosition(marqueePositionX);
    }

    public void ReplaySelectedTitleMarquee()
    {
        if (!selected || !marqueeEnabled)
            return;

        marqueeLayoutPending = true;
        marqueeActive = false;
        marqueeReturnPending = false;
        nextMarqueeFrameTime = 0f;
        ResetTitleLayout();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        selectAction?.Invoke(index);

        if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        float clickTime = Time.unscaledTime;
        bool isSameRowDoubleClick = currentPressedRow == this
            && lastClickedRow == this
            && clickTime - lastClickedTime <= DoubleClickIntervalSeconds
            && pointerPressSerial == lastClickedPointerPressSerial + 1;

        if (isSameRowDoubleClick)
        {
            ResetDoubleClickSequence();
            doubleClickAction?.Invoke(index);
            return;
        }

        lastClickedRow = this;
        lastClickedTime = clickTime;
        lastClickedPointerPressSerial = pointerPressSerial;
    }

    public static void NotifyGlobalPointerPress(MusicTrackListItemView pressedRow)
    {
        currentPressedRow = pressedRow;
        pointerPressSerial++;
    }

    private void OnDestroy()
    {
        if (lastClickedRow == this)
            ResetDoubleClickSequence();
        UnsubscribeTitle();
    }

    private static void ResetDoubleClickSequence()
    {
        lastClickedRow = null;
        lastClickedTime = float.NegativeInfinity;
        lastClickedPointerPressSerial = -1;
    }

    private void HandleTitleChanged(string value)
    {
        SetDisplayedTitle(string.IsNullOrWhiteSpace(value) && track != null
            ? track.name
            : value);
    }

    private void SetDisplayedTitle(string value, bool forceMarqueeReset = false)
    {
        string nextTitle = value ?? string.Empty;
        bool titleChanged = !string.Equals(displayedTitle, nextTitle, StringComparison.Ordinal);
        displayedTitle = nextTitle;
        if (titleText != null)
            titleText.text = displayedTitle;

        // RefreshAll can configure the same row again while it is selected.
        // Do not restart its initial hold unless the title, track, or selection
        // state actually changed.
        if (!titleChanged && !forceMarqueeReset)
            return;

        marqueeLayoutPending = true;
        marqueeActive = false;
        marqueeReturnPending = false;
        nextMarqueeFrameTime = 0f;
        ResetTitleLayout();
    }

    private void EnsureTitleViewport()
    {
        if (titleText == null)
            return;

        titleRect = titleText.rectTransform;
        RectTransform existingParent = titleRect.parent as RectTransform;
        if (existingParent != null && existingParent.GetComponent<RectMask2D>() != null)
        {
            titleViewport = existingParent;
            return;
        }

        Transform originalParent = titleRect.parent;
        if (originalParent == null)
            return;

        int siblingIndex = titleRect.GetSiblingIndex();
        GameObject viewportObject = new GameObject(
            "TitleViewport",
            typeof(RectTransform),
            typeof(RectMask2D));
        viewportObject.layer = titleText.gameObject.layer;

        titleViewport = viewportObject.GetComponent<RectTransform>();
        titleViewport.SetParent(originalParent, false);
        titleViewport.SetSiblingIndex(siblingIndex);
        titleViewport.anchorMin = titleRect.anchorMin;
        titleViewport.anchorMax = titleRect.anchorMax;
        titleViewport.anchoredPosition = titleRect.anchoredPosition;
        titleViewport.sizeDelta = titleRect.sizeDelta;
        titleViewport.pivot = titleRect.pivot;

        titleRect.SetParent(titleViewport, false);
        ResetTitleLayout();
    }

    private void RefreshMarqueeLayout()
    {
        marqueeLayoutPending = false;
        EnsureTitleViewport();
        if (titleText == null || titleViewport == null || titleRect == null)
            return;

        marqueeViewportWidth = titleViewport.rect.width;
        if (!selected
            || !marqueeEnabled
            || string.IsNullOrEmpty(displayedTitle)
            || marqueeViewportWidth <= 0f)
        {
            marqueeLayoutPending = selected && marqueeEnabled && marqueeViewportWidth <= 0f;
            ResetTitleLayout();
            return;
        }

        titleText.ForceMeshUpdate();
        marqueeTextWidth = titleText.GetPreferredValues(
            displayedTitle,
            float.PositiveInfinity,
            Mathf.Max(1f, titleViewport.rect.height)).x;

        if (marqueeTextWidth <= marqueeViewportWidth + MarqueeOverflowTolerance)
        {
            ResetTitleLayout();
            return;
        }

        marqueeActive = true;
        titleText.overflowMode = TextOverflowModes.Overflow;
        titleRect.anchorMin = new Vector2(0f, 0f);
        titleRect.anchorMax = new Vector2(0f, 1f);
        titleRect.pivot = new Vector2(0f, 0.5f);
        titleRect.sizeDelta = new Vector2(marqueeTextWidth, 0f);
        marqueePositionX = 0f;
        SetMarqueePosition(marqueePositionX);

        marqueeHoldUntil = Time.unscaledTime + marqueeInitialHoldSeconds;
        // Do not spend 5 FPS marquee ticks while the initial hold is active.
        // The first movement now happens on the first rendered frame after the
        // hold, instead of waiting for another marquee tick (up to 0.2 sec).
        nextMarqueeFrameTime = marqueeHoldUntil;
    }

    private void ResetTitleLayout()
    {
        marqueeActive = false;
        marqueeReturnPending = false;
        if (titleText == null || titleRect == null)
            return;

        titleText.overflowMode = TextOverflowModes.Ellipsis;
        titleRect.anchorMin = Vector2.zero;
        titleRect.anchorMax = Vector2.one;
        titleRect.pivot = new Vector2(0f, 0.5f);
        titleRect.offsetMin = Vector2.zero;
        titleRect.offsetMax = Vector2.zero;
        SetMarqueePosition(0f);
    }

    private void SetMarqueePosition(float positionX)
    {
        if (titleRect == null)
            return;

        Vector2 position = titleRect.anchoredPosition;
        position.x = positionX;
        position.y = 0f;
        titleRect.anchoredPosition = position;
    }

    private void UnsubscribeTitle()
    {
        if (subscribedTitle != null)
            subscribedTitle.StringChanged -= HandleTitleChanged;
        subscribedTitle = null;
    }

    public static string FormatTime(float seconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }
}
