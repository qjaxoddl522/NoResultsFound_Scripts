using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ProgramReportFlowLayoutGroup : LayoutGroup
{
    [SerializeField, Min(0f)] private float horizontalSpacing = 7f;
    [SerializeField, Min(0f)] private float verticalSpacing = 8f;
    [SerializeField, Min(1f)] private float defaultLineHeight = 30f;

    private float measuredHeight;

    public float HorizontalSpacing
    {
        get => horizontalSpacing;
        set
        {
            horizontalSpacing = Mathf.Max(0f, value);
            SetDirty();
        }
    }

    public float VerticalSpacing
    {
        get => verticalSpacing;
        set
        {
            verticalSpacing = Mathf.Max(0f, value);
            SetDirty();
        }
    }

    public float DefaultLineHeight
    {
        get => defaultLineHeight;
        set
        {
            defaultLineHeight = Mathf.Max(1f, value);
            SetDirty();
        }
    }

    public override void CalculateLayoutInputHorizontal()
    {
        base.CalculateLayoutInputHorizontal();
        SetLayoutInputForAxis(padding.horizontal, -1f, -1f, 0);
    }

    public override void CalculateLayoutInputVertical()
    {
        measuredHeight = ArrangeChildren(false);
        SetLayoutInputForAxis(measuredHeight, measuredHeight, -1f, 1);
    }

    public override void SetLayoutHorizontal()
    {
        ArrangeChildren(true);
    }

    public override void SetLayoutVertical()
    {
        measuredHeight = ArrangeChildren(true);
    }

    private float ArrangeChildren(bool apply)
    {
        float availableWidth = Mathf.Max(
            1f,
            rectTransform.rect.width - padding.left - padding.right);
        float x = padding.left;
        float y = padding.top;
        float lineHeight = 0f;
        bool hasItemsOnLine = false;

        for (int i = 0; i < rectChildren.Count; i++)
        {
            RectTransform child = rectChildren[i];
            ProgramReportFlowItem item = child.GetComponent<ProgramReportFlowItem>();
            int forcedBreaks = item != null ? item.ForcedBreaksBefore : 0;

            for (int breakIndex = 0; breakIndex < forcedBreaks; breakIndex++)
            {
                float completedLineHeight = hasItemsOnLine
                    ? Mathf.Max(defaultLineHeight, lineHeight)
                    : defaultLineHeight;
                y += completedLineHeight + verticalSpacing;
                x = padding.left;
                lineHeight = 0f;
                hasItemsOnLine = false;
            }

            float preferredWidth = Mathf.Max(0f, LayoutUtility.GetPreferredWidth(child));
            float preferredHeight = Mathf.Max(defaultLineHeight, LayoutUtility.GetPreferredHeight(child));
            float childWidth = Mathf.Min(preferredWidth, availableWidth);
            int gapCount = item != null ? item.GapCount : 1;
            float gap = hasItemsOnLine ? horizontalSpacing * Mathf.Max(0, gapCount) : 0f;

            if (hasItemsOnLine && x + gap + childWidth > padding.left + availableWidth + 0.01f)
            {
                y += Mathf.Max(defaultLineHeight, lineHeight) + verticalSpacing;
                x = padding.left;
                lineHeight = 0f;
                hasItemsOnLine = false;
                gap = 0f;
            }

            x += gap;
            if (apply)
            {
                SetChildAlongAxis(child, 0, x, childWidth);
                SetChildAlongAxis(child, 1, y, preferredHeight);
            }

            x += childWidth;
            lineHeight = Mathf.Max(lineHeight, preferredHeight);
            hasItemsOnLine = true;
        }

        if (hasItemsOnLine)
            y += Mathf.Max(defaultLineHeight, lineHeight);

        return Mathf.Max(padding.vertical + defaultLineHeight, y + padding.bottom);
    }
}

[DisallowMultipleComponent]
public sealed class ProgramReportFlowItem : MonoBehaviour
{
    [SerializeField, Min(0)] private int gapCount = 1;
    [SerializeField, Min(0)] private int forcedBreaksBefore;

    public int GapCount => gapCount;
    public int ForcedBreaksBefore => forcedBreaksBefore;

    public void Configure(int spacesBefore, int breaksBefore)
    {
        gapCount = Mathf.Max(0, spacesBefore);
        forcedBreaksBefore = Mathf.Max(0, breaksBefore);
    }
}
