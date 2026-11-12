using TMPro;
using UnityEngine;

public enum RoomInfoLabelRenderMode
{
    ScreenSpaceOverlay,
    WorldTextMesh
}

[CreateAssetMenu(menuName = "Playground/Room Info Label Style", fileName = "RoomInfoLabelStyle")]
public sealed class RoomInfoLabelStyleSO : ScriptableObject
{
    [Header("Position")]
    [SerializeField] private Vector3 labelOffset = new Vector3(0f, 0.2f, 0f);

    [Header("Render")]
    [SerializeField] private RoomInfoLabelRenderMode renderMode = RoomInfoLabelRenderMode.ScreenSpaceOverlay;
    [SerializeField] private bool faceCamera = true;
    [SerializeField] private bool renderOnTop = true;
    [SerializeField] private int renderQueue = 5000;

    [Header("Text Style")]
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Material material;
    [SerializeField] private Color color = Color.white;
    [SerializeField] private TextAlignmentOptions alignment = TextAlignmentOptions.Center;
    [SerializeField] private TextWrappingModes wrapping = TextWrappingModes.NoWrap;
    [SerializeField] private TextOverflowModes overflow = TextOverflowModes.Overflow;

    [Header("Screen Space")]
    [SerializeField] private float screenSpaceFontSize = 28f;
    [SerializeField] private Vector2 screenSpaceTextBoxSize = new Vector2(640f, 80f);
    [SerializeField] private Vector2 screenSpacePixelOffset;
    [SerializeField] private int screenSpaceSortingOrder = 5000;

    [Header("World Text Mesh")]
    [SerializeField] private float worldFontSize = 0.16f;
    [SerializeField] private Vector2 worldTextBoxSize = new Vector2(4f, 0.5f);

    public Vector3 LabelOffset => labelOffset;
    public RoomInfoLabelRenderMode RenderMode => renderMode;
    public bool FaceCamera => faceCamera;
    public bool RenderOnTop => renderOnTop;
    public int RenderQueue => renderQueue;
    public TMP_FontAsset Font => font;
    public Material Material => material;
    public Color Color => color;
    public TextAlignmentOptions Alignment => alignment;
    public TextWrappingModes Wrapping => wrapping;
    public TextOverflowModes Overflow => overflow;
    public float ScreenSpaceFontSize => screenSpaceFontSize;
    public Vector2 ScreenSpaceTextBoxSize => screenSpaceTextBoxSize;
    public Vector2 ScreenSpacePixelOffset => screenSpacePixelOffset;
    public int ScreenSpaceSortingOrder => screenSpaceSortingOrder;
    public float WorldFontSize => worldFontSize;
    public Vector2 WorldTextBoxSize => worldTextBoxSize;
}
