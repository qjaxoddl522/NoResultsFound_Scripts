using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(TMP_InputField))]
public class ProgramMemoFontZoom : MonoBehaviour, IScrollHandler
{
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private float fontSizeStep = 1f;
    [SerializeField] private float minFontSize = 12f;
    [SerializeField] private float maxFontSize = 48f;
    [SerializeField] private bool disableFocusSelectAll = true;
    [SerializeField] private bool showScrollbarOnlyWhenNeeded = true;
    [SerializeField] private float scrollbarVisibilityTolerance = 1f;

    private Scrollbar verticalScrollbar;
    private Graphic scrollbarBackground;
    private Graphic scrollbarHandle;
    private bool scrollbarRefreshQueued;
    private bool memoAchievementReported;

    private void Awake()
    {
        CacheReferences();
        TMPInputFieldImeSupport.Ensure(inputField);
        ApplyMemoInputBehavior();
    }

    private void OnEnable()
    {
        CacheReferences();
        ApplyMemoInputBehavior();
        BindInputEvents();
        ReportCurrentTextForAchievement();
        QueueScrollbarRefresh();
    }

    private void OnDisable()
    {
        if (inputField != null)
            inputField.onValueChanged.RemoveListener(HandleInputChanged);
    }

    private void OnValidate()
    {
        if (maxFontSize < minFontSize)
            maxFontSize = minFontSize;

        fontSizeStep = Mathf.Max(0.1f, fontSizeStep);
        scrollbarVisibilityTolerance = Mathf.Max(0f, scrollbarVisibilityTolerance);
    }

    private void LateUpdate()
    {
        if (!scrollbarRefreshQueued)
            return;

        scrollbarRefreshQueued = false;
        RefreshScrollbarVisibility();
    }

    private void OnRectTransformDimensionsChange()
    {
        QueueScrollbarRefresh();
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (eventData == null || !IsControlPressed())
            return;

        CacheReferences();

        if (inputField == null || inputField.textComponent == null)
            return;

        float direction = Mathf.Sign(eventData.scrollDelta.y);
        if (Mathf.Approximately(direction, 0f))
            return;

        float nextSize = Mathf.Clamp(inputField.pointSize + direction * fontSizeStep, minFontSize, maxFontSize);
        ApplyFontSize(nextSize);
        eventData.Use();
    }

    private void CacheReferences()
    {
        if (inputField == null)
            inputField = GetComponent<TMP_InputField>();

        if (verticalScrollbar == null && inputField != null)
            verticalScrollbar = inputField.verticalScrollbar;

        if (verticalScrollbar != null)
        {
            if (scrollbarBackground == null)
                scrollbarBackground = verticalScrollbar.GetComponent<Graphic>();
            if (scrollbarHandle == null)
                scrollbarHandle = verticalScrollbar.targetGraphic;
        }
    }

    private void BindInputEvents()
    {
        if (inputField == null)
            return;

        inputField.onValueChanged.RemoveListener(HandleInputChanged);
        inputField.onValueChanged.AddListener(HandleInputChanged);
    }

    private void ApplyMemoInputBehavior()
    {
        if (inputField == null)
            return;

        inputField.lineType = TMP_InputField.LineType.MultiLineNewline;

        if (disableFocusSelectAll)
            inputField.onFocusSelectAll = false;

        QueueScrollbarRefresh();
    }

    private void ApplyFontSize(float fontSize)
    {
        inputField.pointSize = fontSize;
        QueueScrollbarRefresh();
    }

    public void ReportCurrentTextForAchievement()
    {
        CacheReferences();
        if (inputField == null || inputField.readOnly)
            return;

        TryReportMemoAchievement(inputField.text);
    }

    private void HandleInputChanged(string value)
    {
        if (inputField != null && !inputField.readOnly)
            TryReportMemoAchievement(value);

        QueueScrollbarRefresh();
    }

    private void TryReportMemoAchievement(string value)
    {
        if (memoAchievementReported
            || string.IsNullOrEmpty(value)
            || value.Length < AchievementRules.MemoCharacterCountRequired
            || !AchievementRules.HasMemoThreshold(value))
        {
            return;
        }

        memoAchievementReported = true;
        AchievementProgressService.ReportMemoText(value);
    }

    private void QueueScrollbarRefresh()
    {
        scrollbarRefreshQueued = true;
    }

    private void RefreshScrollbarVisibility()
    {
        CacheReferences();

        if (!showScrollbarOnlyWhenNeeded
            || inputField == null
            || inputField.textComponent == null
            || inputField.textViewport == null
            || verticalScrollbar == null)
        {
            return;
        }

        float contentHeight = inputField.textComponent.preferredHeight;
        float viewportHeight = inputField.textViewport.rect.height;
        bool shouldShow = contentHeight > viewportHeight + scrollbarVisibilityTolerance;
        GameObject scrollbarObject = verticalScrollbar.gameObject;

        if (!scrollbarObject.activeSelf)
            scrollbarObject.SetActive(true);

        if (!shouldShow && !Mathf.Approximately(verticalScrollbar.value, 0f))
            verticalScrollbar.value = 0f;

        verticalScrollbar.interactable = shouldShow;
        if (scrollbarBackground != null)
            scrollbarBackground.enabled = shouldShow;
        if (scrollbarHandle != null)
            scrollbarHandle.enabled = shouldShow;
    }

    private static bool IsControlPressed()
    {
        return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
    }
}
