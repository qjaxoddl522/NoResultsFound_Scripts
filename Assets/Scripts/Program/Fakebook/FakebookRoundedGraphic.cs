using UnityEngine;
using UnityEngine.UI;

// Native UI geometry: no generated textures or image assets are required.
[AddComponentMenu("")]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class FakebookRoundedGraphic : MaskableGraphic
{
    public float radius = 14f;
    public float shadowBlur;
    public Vector2 shadowOffset = new Vector2(0, -3);
    public Color shadowColor = new Color(.18f, .21f, .28f, .16f);
    public float borderWidth;
    public Color borderColor = new Color(.3f, .34f, .42f, .12f);
    private const int CornerSteps = 12;
    private const int ContourCount = 4 * (CornerSteps + 1);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= 0 || r.height <= 0) return;
        float corner = Mathf.Clamp(radius, 0f, Mathf.Min(r.width, r.height) * 0.5f);
        if (shadowBlur > 0 && shadowColor.a > 0)
        {
            Rect shadowRect = r;
            shadowRect.position += shadowOffset;
            // Four flat opacity bands and a 2px grid keep the shadow visibly pixelated.
            // Merge identical scanlines so tall cards do not need one quad per pixel.
            for (int band = 0; band < 4; band++)
            {
                float spread = shadowBlur * (3 - band) / 3f;
                Color tint = shadowColor;
                tint.a *= band == 0 ? .08f : band == 1 ? .16f : band == 2 ? .28f : .5f;
                FillPixelShadow(vh, Expand(shadowRect, spread), corner + spread, tint);
            }
        }
        Fill(vh, r, corner, color);
        if (borderWidth > 0 && borderColor.a > 0)
        {
            float width = Mathf.Min(borderWidth, Mathf.Min(r.width, r.height) * .5f);
            int outer = AddContour(vh, r, corner, borderColor);
            int inner = AddContour(vh, Expand(r, -width), Mathf.Max(0, corner - width), borderColor);
            Connect(vh, outer, inner);
        }
    }

    private static Rect Expand(Rect rect, float amount)
        => Rect.MinMaxRect(rect.xMin - amount, rect.yMin - amount, rect.xMax + amount, rect.yMax + amount);

    private static void FillPixelShadow(VertexHelper vh, Rect r, float corner, Color tint)
    {
        const float pixel = 2;
        corner = Mathf.Clamp(corner, 0, Mathf.Min(r.width, r.height) / 2);
        float bottom = Mathf.Floor(r.yMin / pixel) * pixel;
        float top = Mathf.Ceil(r.yMax / pixel) * pixel;
        float runBottom = bottom, left = 0, right = 0;
        for (float y = bottom; y < top; y += pixel)
        {
            float dy = Mathf.Max(0, Mathf.Abs(y + pixel / 2 - r.center.y) - (r.height / 2 - corner));
            float inset = corner - Mathf.Sqrt(Mathf.Max(0, corner * corner - dy * dy));
            float rowLeft = Mathf.Floor((r.xMin + inset) / pixel) * pixel;
            float rowRight = Mathf.Ceil((r.xMax - inset) / pixel) * pixel;
            if (y != bottom && (rowLeft != left || rowRight != right))
            {
                AddQuad(vh, left, runBottom, right, y, tint);
                runBottom = y;
            }
            left = rowLeft;
            right = rowRight;
        }
        AddQuad(vh, left, runBottom, right, top, tint);
    }

    private static void AddQuad(VertexHelper vh, float left, float bottom, float right, float top, Color tint)
    {
        int start = vh.currentVertCount;
        vh.AddVert(new Vector2(left, bottom), tint, Vector2.zero);
        vh.AddVert(new Vector2(left, top), tint, Vector2.zero);
        vh.AddVert(new Vector2(right, top), tint, Vector2.zero);
        vh.AddVert(new Vector2(right, bottom), tint, Vector2.zero);
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }

    private static void Fill(VertexHelper vh, Rect r, float corner, Color tint)
    {
        int center = vh.currentVertCount;
        vh.AddVert(r.center, tint, Vector2.zero);
        int contour = AddContour(vh, r, corner, tint);
        for (int i = 0; i < ContourCount; i++)
            vh.AddTriangle(center, contour + i, contour + (i + 1) % ContourCount);
    }

    private static int AddContour(VertexHelper vh, Rect r, float corner, Color tint)
    {
        int start = vh.currentVertCount;
        for (int i = 0; i < 4; i++)
        {
            Vector2 center = new Vector2(i == 0 || i == 3 ? r.xMax - corner : r.xMin + corner,
                i < 2 ? r.yMax - corner : r.yMin + corner);
            for (int j = 0; j <= CornerSteps; j++)
            {
                float angle = (i * 90f + j * 90f / CornerSteps) * Mathf.Deg2Rad;
                vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * corner, tint, Vector2.zero);
            }
        }
        return start;
    }

    private static void Connect(VertexHelper vh, int first, int second)
    {
        for (int i = 0; i < ContourCount; i++)
        {
            int next = (i + 1) % ContourCount;
            vh.AddTriangle(first + i, second + i, second + next);
            vh.AddTriangle(first + i, second + next, first + next);
        }
    }
}
