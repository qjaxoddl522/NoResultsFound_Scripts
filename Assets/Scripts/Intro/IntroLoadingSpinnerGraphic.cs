using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class IntroLoadingSpinnerGraphic : MaskableGraphic
{
    [SerializeField, Range(3, 32)] private int segmentCount = 12;
    [SerializeField, Min(1f)] private float radius = 28f;
    [SerializeField, Min(1f)] private float segmentLength = 12f;
    [SerializeField, Min(1f)] private float segmentWidth = 5f;
    [SerializeField, Min(0f)] private float stepsPerSecond = 10f;

    private float phase;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    private void Update()
    {
        if (!Application.isPlaying || stepsPerSecond <= 0f)
            return;

        phase = Mathf.Repeat(
            phase + Time.unscaledDeltaTime * stepsPerSecond,
            Mathf.Max(1, segmentCount));
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();

        int count = Mathf.Max(3, segmentCount);
        float currentHead = Mathf.Floor(phase);
        Color baseColor = color;

        for (int i = 0; i < count; i++)
        {
            float angle = (Mathf.PI * 2f * i / count) - Mathf.PI * 0.5f;
            Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 tangent = new Vector2(-radial.y, radial.x);
            Vector2 center = radial * radius;
            Vector2 radialHalf = radial * (segmentLength * 0.5f);
            Vector2 tangentHalf = tangent * (segmentWidth * 0.5f);

            float distanceBehind = Mathf.Repeat(currentHead - i, count);
            float strength = 1f - (distanceBehind / count);
            Color32 segmentColor = baseColor;
            segmentColor.a = (byte)Mathf.RoundToInt(
                baseColor.a * Mathf.Lerp(0.15f, 1f, strength) * 255f);

            int start = vertexHelper.currentVertCount;
            AddVertex(
                vertexHelper,
                center - radialHalf - tangentHalf,
                segmentColor);
            AddVertex(
                vertexHelper,
                center - radialHalf + tangentHalf,
                segmentColor);
            AddVertex(
                vertexHelper,
                center + radialHalf + tangentHalf,
                segmentColor);
            AddVertex(
                vertexHelper,
                center + radialHalf - tangentHalf,
                segmentColor);

            vertexHelper.AddTriangle(start, start + 1, start + 2);
            vertexHelper.AddTriangle(start, start + 2, start + 3);
        }
    }

    private static void AddVertex(
        VertexHelper helper,
        Vector2 position,
        Color32 vertexColor)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = vertexColor;
        vertex.uv0 = Vector2.zero;
        helper.AddVert(vertex);
    }
}
