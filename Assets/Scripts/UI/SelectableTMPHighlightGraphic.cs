using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SelectableTMPHighlightGraphic : MaskableGraphic
{
    private readonly List<Rect> highlightRects = new List<Rect>();

    protected override void OnEnable()
    {
        EnsureCanvasRenderer();
        base.OnEnable();
    }

    public void SetRects(IReadOnlyList<Rect> rects, Color32 highlightColor)
    {
        highlightRects.Clear();

        if (rects != null)
        {
            for (int i = 0; i < rects.Count; i++)
                highlightRects.Add(rects[i]);
        }

        color = highlightColor;
        SetVerticesDirty();
    }

    public void Clear()
    {
        highlightRects.Clear();
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        for (int i = 0; i < highlightRects.Count; i++)
            AddQuad(vh, highlightRects[i], color);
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
            gameObject.AddComponent<CanvasRenderer>();
    }

    private static void AddQuad(VertexHelper vh, Rect rect, Color32 vertexColor)
    {
        if (rect.width <= 0f || rect.height <= 0f)
            return;

        int startIndex = vh.currentVertCount;
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = vertexColor;

        vertex.position = new Vector3(rect.xMin, rect.yMin, 0f);
        vh.AddVert(vertex);

        vertex.position = new Vector3(rect.xMin, rect.yMax, 0f);
        vh.AddVert(vertex);

        vertex.position = new Vector3(rect.xMax, rect.yMax, 0f);
        vh.AddVert(vertex);

        vertex.position = new Vector3(rect.xMax, rect.yMin, 0f);
        vh.AddVert(vertex);

        vh.AddTriangle(startIndex, startIndex + 1, startIndex + 2);
        vh.AddTriangle(startIndex + 2, startIndex + 3, startIndex);
    }
}
