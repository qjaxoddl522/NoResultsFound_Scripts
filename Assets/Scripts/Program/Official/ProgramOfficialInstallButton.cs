using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ProgramOfficialInstallButton : MonoBehaviour, ICanvasRaycastFilter
{
    [SerializeField] private OSProgramManager programManager;
    [SerializeField] private OSProgramDefinition browserProgram;
    [SerializeField] private string targetAddress = "https://nineocto.com/";
    [Header("Link Hit Area")]
    [SerializeField] private TMP_Text linkText;
    [SerializeField, Min(1f)] private float minimumHitHeight = 48f;
    [SerializeField] private Vector2 hitPadding = new Vector2(12f, 8f);

    private Button button;
    private RectTransform buttonRect;
    private LayoutElement layoutElement;
    private Coroutine layoutRefreshRoutine;
    private bool refreshingLayout;

    private void Awake()
    {
        CacheReferences();
        ConfigureHitArea();
        RefreshLayoutMetrics();
    }

    private void OnEnable()
    {
        CacheReferences();
        ConfigureHitArea();

        button.onClick.RemoveListener(OpenLink);
        button.onClick.AddListener(OpenLink);

        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        ScheduleLayoutRefresh();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;

        if (layoutRefreshRoutine != null)
        {
            StopCoroutine(layoutRefreshRoutine);
            layoutRefreshRoutine = null;
        }

        if (button != null)
            button.onClick.RemoveListener(OpenLink);
    }

    private void OnRectTransformDimensionsChange()
    {
        if (isActiveAndEnabled)
            RefreshLayoutMetrics();
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        CacheReferences();
        if (linkText == null || !linkText.gameObject.activeInHierarchy)
            return false;

        linkText.ForceMeshUpdate();
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                linkText.rectTransform,
                screenPoint,
                eventCamera,
                out Vector2 localPoint))
        {
            return false;
        }

        Bounds textBounds = linkText.textBounds;
        if (textBounds.size.sqrMagnitude <= 0.0001f)
            return false;

        float paddingX = Mathf.Max(0f, hitPadding.x);
        float paddingY = Mathf.Max(0f, hitPadding.y);
        Rect hitRect = Rect.MinMaxRect(
            textBounds.min.x - paddingX,
            textBounds.min.y - paddingY,
            textBounds.max.x + paddingX,
            textBounds.max.y + paddingY);
        return hitRect.Contains(localPoint);
    }

    private void CacheReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (buttonRect == null)
            buttonRect = transform as RectTransform;

        if (layoutElement == null)
        {
            layoutElement = GetComponent<LayoutElement>();
            if (layoutElement == null)
                layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        if (linkText == null)
            linkText = GetComponentInChildren<TMP_Text>(true);
    }

    private void ConfigureHitArea()
    {
        if (GetComponent<OSDisableTextSelection>() == null)
            gameObject.AddComponent<OSDisableTextSelection>();

        if (linkText != null)
            linkText.raycastTarget = false;

        if (button != null && button.targetGraphic != null)
            button.targetGraphic.raycastTarget = true;
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        ScheduleLayoutRefresh();
    }

    private void ScheduleLayoutRefresh()
    {
        if (!isActiveAndEnabled)
            return;

        if (layoutRefreshRoutine != null)
            StopCoroutine(layoutRefreshRoutine);

        layoutRefreshRoutine = StartCoroutine(RefreshLayoutOverSeveralFrames());
    }

    private IEnumerator RefreshLayoutOverSeveralFrames()
    {
        const int layoutPassCount = 4;
        for (int i = 0; i < layoutPassCount; i++)
        {
            Canvas.ForceUpdateCanvases();
            RefreshLayoutMetrics();
            yield return null;
        }

        layoutRefreshRoutine = null;
    }

    private void RefreshLayoutMetrics()
    {
        if (refreshingLayout)
            return;

        CacheReferences();
        if (buttonRect == null || layoutElement == null || linkText == null)
            return;

        refreshingLayout = true;
        try
        {
            ConfigureHitArea();
            linkText.ForceMeshUpdate();

            float availableWidth = linkText.rectTransform.rect.width;
            if (availableWidth <= 0f)
                availableWidth = buttonRect.rect.width;

            if (availableWidth <= 0f && buttonRect.parent is RectTransform parentRect)
                availableWidth = parentRect.rect.width;

            float horizontalPadding = Mathf.Max(0f, hitPadding.x) * 2f;
            float textWidth = Mathf.Max(1f, availableWidth - horizontalPadding);
            float textHeight = linkText.GetPreferredValues(
                linkText.text,
                textWidth,
                Mathf.Infinity).y;
            float preferredHeight = Mathf.Max(
                Mathf.Max(1f, minimumHitHeight),
                textHeight + Mathf.Max(0f, hitPadding.y) * 2f);

            bool changed = !Mathf.Approximately(layoutElement.minHeight, minimumHitHeight)
                || !Mathf.Approximately(layoutElement.preferredHeight, preferredHeight);
            layoutElement.minHeight = Mathf.Max(1f, minimumHitHeight);
            layoutElement.preferredHeight = preferredHeight;

            if (changed && buttonRect.parent is RectTransform layoutParent)
                LayoutRebuilder.MarkLayoutForRebuild(layoutParent);
        }
        finally
        {
            refreshingLayout = false;
        }
    }

    private void OpenLink()
    {
        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();

        if (programManager == null)
        {
            Debug.LogWarning("ProgramOfficial link could not find the program manager.", this);
            return;
        }

        if (browserProgram == null)
        {
            Debug.LogWarning("ProgramOfficial link has no Browser program assigned.", this);
            return;
        }

        OSProgramWindow browserWindow = programManager.OpenProgram(browserProgram, true);
        if (browserWindow == null)
            return;

        ProgramBrowserController browser = browserWindow.GetComponentInChildren<ProgramBrowserController>(true);
        if (browser == null)
        {
            Debug.LogWarning("Opened Browser has no ProgramBrowserController.", browserWindow);
            return;
        }

        browser.NavigateTo(targetAddress);
    }
}
