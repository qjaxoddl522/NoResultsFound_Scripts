using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class UIDashedRectangle : MaskableGraphic
{
    [SerializeField] private float thickness = 2f;
    [SerializeField] private float dashLength = 12f;
    [SerializeField] private float gapLength = 8f;
    [SerializeField] private RectOffset padding = new RectOffset();

    protected override void OnEnable()
    {
        EnsureCanvasRenderer();
        base.OnEnable();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = GetPixelAdjustedRect();
        rect.xMin += padding.left;
        rect.xMax -= padding.right;
        rect.yMin += padding.bottom;
        rect.yMax -= padding.top;

        if (rect.width <= 0f || rect.height <= 0f)
        {
            return;
        }

        float lineThickness = Mathf.Max(0.1f, thickness);
        float dash = Mathf.Max(0.1f, dashLength);
        float gap = Mathf.Max(0f, gapLength);

        AddHorizontalDashes(vh, rect.xMin, rect.xMax, rect.yMax, lineThickness, dash, gap);
        AddHorizontalDashes(vh, rect.xMin, rect.xMax, rect.yMin, lineThickness, dash, gap);
        AddVerticalDashes(vh, rect.yMin, rect.yMax, rect.xMin, lineThickness, dash, gap);
        AddVerticalDashes(vh, rect.yMin, rect.yMax, rect.xMax, lineThickness, dash, gap);
    }

    protected override void OnRectTransformDimensionsChange()
    {
        base.OnRectTransformDimensionsChange();
        SetVerticesDirty();
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        EnsureCanvasRenderer();
        base.OnValidate();

        thickness = Mathf.Max(0.1f, thickness);
        dashLength = Mathf.Max(0.1f, dashLength);
        gapLength = Mathf.Max(0f, gapLength);
        SetVerticesDirty();
    }

    protected override void Reset()
    {
        EnsureCanvasRenderer();
        base.Reset();
        raycastTarget = false;
    }
#endif

    private void EnsureCanvasRenderer()
    {
        if (GetComponent<CanvasRenderer>() == null)
        {
            gameObject.AddComponent<CanvasRenderer>();
        }
    }

    private void AddHorizontalDashes(
        VertexHelper vh,
        float startX,
        float endX,
        float centerY,
        float lineThickness,
        float dash,
        float gap)
    {
        float x = startX;
        float halfThickness = lineThickness * 0.5f;

        while (x < endX)
        {
            float dashEnd = Mathf.Min(x + dash, endX);
            AddQuad(
                vh,
                new Vector2(x, centerY - halfThickness),
                new Vector2(dashEnd, centerY + halfThickness));

            x += dash + gap;
        }
    }

    private void AddVerticalDashes(
        VertexHelper vh,
        float startY,
        float endY,
        float centerX,
        float lineThickness,
        float dash,
        float gap)
    {
        float y = startY;
        float halfThickness = lineThickness * 0.5f;

        while (y < endY)
        {
            float dashEnd = Mathf.Min(y + dash, endY);
            AddQuad(
                vh,
                new Vector2(centerX - halfThickness, y),
                new Vector2(centerX + halfThickness, dashEnd));

            y += dash + gap;
        }
    }

    private void AddQuad(VertexHelper vh, Vector2 min, Vector2 max)
    {
        int startIndex = vh.currentVertCount;
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;

        vertex.position = new Vector3(min.x, min.y, 0f);
        vh.AddVert(vertex);

        vertex.position = new Vector3(min.x, max.y, 0f);
        vh.AddVert(vertex);

        vertex.position = new Vector3(max.x, max.y, 0f);
        vh.AddVert(vertex);

        vertex.position = new Vector3(max.x, min.y, 0f);
        vh.AddVert(vertex);

        vh.AddTriangle(startIndex, startIndex + 1, startIndex + 2);
        vh.AddTriangle(startIndex + 2, startIndex + 3, startIndex);
    }
}
