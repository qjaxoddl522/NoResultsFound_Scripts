using UnityEngine;

[DisallowMultipleComponent]
public class ProgramBrowserPageLayout : MonoBehaviour
{
    [SerializeField] private RectTransform contentWrapper = null;
    [SerializeField] private float minimumContentWidth = 1200f;
    [SerializeField] private float maximumContentWidth = 1200f;
    [SerializeField] private HorizontalAlignment horizontalAlignment = HorizontalAlignment.Center;
    [SerializeField] private bool updateContinuously = true;

    private RectTransform pageRect;
    private float lastAppliedWidth = -1f;

    public float EffectiveMinimumContentWidth => GetEffectiveMinimumContentWidth();
    public RectTransform ContentWrapper
    {
        get
        {
            CacheReferences();
            return contentWrapper;
        }
    }

    private enum HorizontalAlignment
    {
        Left,
        Center,
        Right
    }

    private void Awake()
    {
        CacheReferences();
        ApplyLayoutNow();
    }

    private void LateUpdate()
    {
        if (updateContinuously)
            ApplyLayoutNow();
    }

    public void ApplyLayoutNow()
    {
        CacheReferences();

        if (pageRect == null || contentWrapper == null)
            return;

        float availableWidth = pageRect.rect.width;
        if (availableWidth <= 0f)
            return;

        float effectiveMinimumWidth = GetEffectiveMinimumContentWidth();
        float targetWidth = Mathf.Max(availableWidth, effectiveMinimumWidth);

        if (maximumContentWidth > 0f)
            targetWidth = Mathf.Min(targetWidth, Mathf.Max(maximumContentWidth, effectiveMinimumWidth));

        ApplyHorizontalAlignment();

        if (Mathf.Approximately(contentWrapper.sizeDelta.x, targetWidth) && Mathf.Approximately(lastAppliedWidth, targetWidth))
            return;

        contentWrapper.sizeDelta = new Vector2(targetWidth, contentWrapper.sizeDelta.y);
        lastAppliedWidth = targetWidth;
    }

    private void CacheReferences()
    {
        if (pageRect == null)
            pageRect = transform as RectTransform;

        if (contentWrapper == null)
            contentWrapper = FindRectTransformByName(transform, "ContentWrapper");
    }

    private void ApplyHorizontalAlignment()
    {
        Vector2 anchorMin = contentWrapper.anchorMin;
        Vector2 anchorMax = contentWrapper.anchorMax;
        Vector2 pivot = contentWrapper.pivot;
        Vector2 anchoredPosition = contentWrapper.anchoredPosition;

        switch (horizontalAlignment)
        {
            case HorizontalAlignment.Left:
                anchorMin.x = 0f;
                anchorMax.x = 0f;
                pivot.x = 0f;
                anchoredPosition.x = 0f;
                break;
            case HorizontalAlignment.Right:
                anchorMin.x = 1f;
                anchorMax.x = 1f;
                pivot.x = 1f;
                anchoredPosition.x = 0f;
                break;
            default:
                anchorMin.x = 0.5f;
                anchorMax.x = 0.5f;
                pivot.x = 0.5f;
                anchoredPosition.x = 0f;
                break;
        }

        contentWrapper.anchorMin = anchorMin;
        contentWrapper.anchorMax = anchorMax;
        contentWrapper.pivot = pivot;
        contentWrapper.anchoredPosition = anchoredPosition;
    }

    private float GetEffectiveMinimumContentWidth()
    {
        return Mathf.Max(0f, minimumContentWidth);
    }

    private static RectTransform FindRectTransformByName(Transform root, string targetName)
    {
        if (root == null)
            return null;

        RectTransform[] rectTransforms = root.GetComponentsInChildren<RectTransform>(true);
        for (int i = 0; i < rectTransforms.Length; i++)
        {
            if (rectTransforms[i].name == targetName)
                return rectTransforms[i];
        }

        return null;
    }
}
