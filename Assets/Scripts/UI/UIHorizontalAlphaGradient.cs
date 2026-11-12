using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
[RequireComponent(typeof(CanvasRenderer))]
[AddComponentMenu("UI/Effects/Horizontal Alpha Gradient")]
public sealed class UIHorizontalAlphaGradient : MaskableGraphic
{
    public enum FadeDirection
    {
        LeftToRight,
        RightToLeft,
        BottomToTop,
        TopToBottom
    }

    [SerializeField] private FadeDirection fadeDirection = FadeDirection.LeftToRight;
    [SerializeField, Range(0f, 1f)] private float startAlpha = 1f;
    [SerializeField, Range(0f, 1f)] private float endAlpha = 0f;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        raycastTarget = false;
        SetVerticesDirty();
    }

    protected override void OnRectTransformDimensionsChange()
    {
        base.OnRectTransformDimensionsChange();
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = GetPixelAdjustedRect();
        if (rect.width <= 0f || rect.height <= 0f)
            return;

        Color32 bottomLeft = BuildColor(GetAlphaForCorner(false, false));
        Color32 topLeft = BuildColor(GetAlphaForCorner(false, true));
        Color32 topRight = BuildColor(GetAlphaForCorner(true, true));
        Color32 bottomRight = BuildColor(GetAlphaForCorner(true, false));

        int startIndex = vh.currentVertCount;
        UIVertex vertex = UIVertex.simpleVert;

        vertex.position = new Vector3(rect.xMin, rect.yMin, 0f);
        vertex.color = bottomLeft;
        vh.AddVert(vertex);

        vertex.position = new Vector3(rect.xMin, rect.yMax, 0f);
        vertex.color = topLeft;
        vh.AddVert(vertex);

        vertex.position = new Vector3(rect.xMax, rect.yMax, 0f);
        vertex.color = topRight;
        vh.AddVert(vertex);

        vertex.position = new Vector3(rect.xMax, rect.yMin, 0f);
        vertex.color = bottomRight;
        vh.AddVert(vertex);

        vh.AddTriangle(startIndex, startIndex + 1, startIndex + 2);
        vh.AddTriangle(startIndex + 2, startIndex + 3, startIndex);
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        SetVerticesDirty();
    }

    protected override void Reset()
    {
        base.Reset();
        color = Color.white;
        raycastTarget = false;
    }
#endif

    private float GetAlphaForCorner(bool isRight, bool isTop)
    {
        switch (fadeDirection)
        {
            case FadeDirection.RightToLeft:
                return isRight ? startAlpha : endAlpha;
            case FadeDirection.BottomToTop:
                return isTop ? endAlpha : startAlpha;
            case FadeDirection.TopToBottom:
                return isTop ? startAlpha : endAlpha;
            default:
                return isRight ? endAlpha : startAlpha;
        }
    }

    private Color32 BuildColor(float alphaMultiplier)
    {
        Color output = color;
        output.a *= alphaMultiplier;
        return output;
    }
}
