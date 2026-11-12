using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ProgramSubmissionProgressBar : MaskableGraphic
{
    [SerializeField, Min(1)] private int blockCount = 14;
    [SerializeField, Min(0f)] private float blockGap = 3f;
    [SerializeField, Min(0f)] private float frameWidth = 2f;
    [SerializeField, Min(0f)] private float contentPadding = 4f;
    [SerializeField] private Color backgroundColor = Color.white;
    [SerializeField] private Color blockColor = new Color32(0, 0, 168, 255);
    [SerializeField] private Color frameLightColor = Color.white;
    [SerializeField] private Color frameDarkColor = new Color32(128, 128, 128, 255);

    private int visibleBlockCount;

    public int BlockCount => Mathf.Max(1, blockCount);
    public int VisibleBlockCount => visibleBlockCount;

    public void SetVisibleBlockCount(int value)
    {
        int clamped = Mathf.Clamp(value, 0, BlockCount);
        if (visibleBlockCount == clamped)
            return;

        visibleBlockCount = clamped;
        SetVerticesDirty();
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        visibleBlockCount = Mathf.Clamp(visibleBlockCount, 0, BlockCount);
        SetVerticesDirty();
    }
#endif

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();

        Rect rect = GetPixelAdjustedRect();
        AddQuad(vertexHelper, rect, backgroundColor);

        float edge = Mathf.Min(frameWidth, Mathf.Min(rect.width, rect.height) * 0.5f);
        AddQuad(vertexHelper, new Rect(rect.xMin, rect.yMax - edge, rect.width, edge), frameLightColor);
        AddQuad(vertexHelper, new Rect(rect.xMin, rect.yMin, edge, rect.height), frameLightColor);
        AddQuad(vertexHelper, new Rect(rect.xMin, rect.yMin, rect.width, edge), frameDarkColor);
        AddQuad(vertexHelper, new Rect(rect.xMax - edge, rect.yMin, edge, rect.height), frameDarkColor);

        float inset = edge + contentPadding;
        Rect content = new Rect(
            rect.xMin + inset,
            rect.yMin + inset,
            Mathf.Max(0f, rect.width - inset * 2f),
            Mathf.Max(0f, rect.height - inset * 2f));
        float totalGap = blockGap * (BlockCount - 1);
        float blockWidth = Mathf.Max(0f, (content.width - totalGap) / BlockCount);

        for (int i = 0; i < visibleBlockCount; i++)
        {
            AddQuad(
                vertexHelper,
                new Rect(content.xMin + i * (blockWidth + blockGap), content.yMin, blockWidth, content.height),
                blockColor);
        }
    }

    private static void AddQuad(VertexHelper vertexHelper, Rect rect, Color color)
    {
        if (rect.width <= 0f || rect.height <= 0f)
            return;

        int start = vertexHelper.currentVertCount;
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;

        vertex.position = new Vector3(rect.xMin, rect.yMin);
        vertexHelper.AddVert(vertex);
        vertex.position = new Vector3(rect.xMin, rect.yMax);
        vertexHelper.AddVert(vertex);
        vertex.position = new Vector3(rect.xMax, rect.yMax);
        vertexHelper.AddVert(vertex);
        vertex.position = new Vector3(rect.xMax, rect.yMin);
        vertexHelper.AddVert(vertex);
        vertexHelper.AddTriangle(start, start + 1, start + 2);
        vertexHelper.AddTriangle(start + 2, start + 3, start);
    }
}
