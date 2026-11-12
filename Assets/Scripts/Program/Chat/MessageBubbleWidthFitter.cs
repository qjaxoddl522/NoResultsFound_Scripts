using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class MessageBubbleWidthFitter : MonoBehaviour
{
    [SerializeField] private RectTransform row;
    [SerializeField] private TMP_Text messageText;
    [Range(0.1f, 1f)]
    [SerializeField] private float maxWidthRatio = 0.75f;
    [SerializeField] private float minWidth;
    [SerializeField] private float maxWidth;
    [SerializeField] private bool disableContentSizeFitters = true;
    [SerializeField] private bool refreshParentHeight = true;

    private RectTransform bubbleRect;
    private RectTransform textRect;
    private LayoutElement bubbleLayoutElement;
    private HorizontalOrVerticalLayoutGroup bubbleLayoutGroup;
    private MessageRowHeightFitter rowHeightFitter;
    private ContentSizeFitter[] contentSizeFitters;
    private bool isRefreshing;

    private void Awake()
    {
        CacheComponents();
    }

    public void RefreshSize()
    {
        if (isRefreshing)
            return;

        isRefreshing = true;

        try
        {
            CacheComponents();

            if (bubbleRect == null || row == null || messageText == null || textRect == null)
                return;

            if (disableContentSizeFitters)
                DisableConflictingFitters();

            float rowWidth = GetRowWidth();

            if (rowWidth <= 0f)
                return;

            float maxBubbleWidth = rowWidth * maxWidthRatio;

            if (maxWidth > 0f)
                maxBubbleWidth = Mathf.Min(maxBubbleWidth, maxWidth);

            float horizontalPadding = GetHorizontalPadding();
            float verticalPadding = GetVerticalPadding();
            float maxTextWidth = Mathf.Max(1f, maxBubbleWidth - horizontalPadding);
            float preferredTextWidth = messageText.GetPreferredValues(messageText.text, 100000f, 0f).x;
            float textWidth = Mathf.Min(preferredTextWidth, maxTextWidth);

            if (minWidth > 0f)
                textWidth = Mathf.Max(textWidth, minWidth - horizontalPadding);

            textWidth = Mathf.Max(1f, textWidth);

            messageText.textWrappingMode = TextWrappingModes.Normal;
            textRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textWidth);

            float textHeight = messageText.GetPreferredValues(messageText.text, textWidth, 0f).y;
            textRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, textHeight);

            float bubbleWidth = textWidth + horizontalPadding;
            float bubbleHeight = textHeight + verticalPadding;

            ApplyBubbleSize(bubbleWidth, bubbleHeight);

            LayoutRebuilder.ForceRebuildLayoutImmediate(bubbleRect);

            if (refreshParentHeight && rowHeightFitter != null)
                rowHeightFitter.RefreshHeight();
        }
        finally
        {
            isRefreshing = false;
        }
    }

    private void CacheComponents()
    {
        if (bubbleRect == null)
            bubbleRect = GetComponent<RectTransform>();

        if (row == null && transform.parent is RectTransform parentRect)
            row = parentRect;

        if (messageText == null)
            messageText = GetComponentInChildren<TMP_Text>(true);

        if (messageText != null && textRect == null)
            textRect = messageText.GetComponent<RectTransform>();

        if (bubbleLayoutElement == null)
            bubbleLayoutElement = GetComponent<LayoutElement>();

        if (bubbleLayoutGroup == null)
            bubbleLayoutGroup = GetComponent<HorizontalOrVerticalLayoutGroup>();

        if (rowHeightFitter == null && row != null)
            rowHeightFitter = row.GetComponent<MessageRowHeightFitter>();

        if (contentSizeFitters == null || contentSizeFitters.Length == 0)
            contentSizeFitters = GetComponentsInChildren<ContentSizeFitter>(true);
    }

    private float GetRowWidth()
    {
        float rowWidth = row.rect.width;

        if (rowWidth <= 0f)
            rowWidth = row.sizeDelta.x;

        return rowWidth;
    }

    private float GetHorizontalPadding()
    {
        if (bubbleLayoutGroup == null)
            return 0f;

        return bubbleLayoutGroup.padding.left + bubbleLayoutGroup.padding.right;
    }

    private float GetVerticalPadding()
    {
        if (bubbleLayoutGroup == null)
            return 0f;

        return bubbleLayoutGroup.padding.top + bubbleLayoutGroup.padding.bottom;
    }

    private void ApplyBubbleSize(float width, float height)
    {
        bubbleRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        bubbleRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

        if (bubbleLayoutElement == null)
            bubbleLayoutElement = GetComponent<LayoutElement>();

        if (bubbleLayoutElement == null)
            bubbleLayoutElement = gameObject.AddComponent<LayoutElement>();

        bubbleLayoutElement.minWidth = width;
        bubbleLayoutElement.preferredWidth = width;
        bubbleLayoutElement.minHeight = height;
        bubbleLayoutElement.preferredHeight = height;
    }

    private void DisableConflictingFitters()
    {
        for (int i = 0; i < contentSizeFitters.Length; i++)
        {
            if (contentSizeFitters[i] == null)
                continue;

            contentSizeFitters[i].horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            contentSizeFitters[i].verticalFit = ContentSizeFitter.FitMode.Unconstrained;
        }
    }
}
