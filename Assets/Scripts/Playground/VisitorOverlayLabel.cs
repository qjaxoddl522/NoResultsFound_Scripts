using TMPro;
using UnityEngine;

public sealed class VisitorOverlayLabel
{
    private static readonly Vector2 DefaultTextBoxSize = new Vector2(640f, 80f);

    private readonly RoomInfoLabelStyleSO style;

    private GameObject root;
    private Canvas canvas;
    private TextMeshProUGUI label;
    private RectTransform labelRect;
    private Camera cachedCamera;
    private Transform anchor;
    private bool visible;

    public VisitorOverlayLabel(RoomInfoLabelStyleSO style)
    {
        this.style = style;
    }

    public int Show(Transform targetAnchor, string text)
    {
        return Show(targetAnchor, text, int.MaxValue);
    }

    public int Show(Transform targetAnchor, string text, int maxVisibleCharacters)
    {
        anchor = targetAnchor;
        EnsureCreated();

        if (label == null)
            return 0;

        label.text = text ?? string.Empty;
        ApplyStyle();
        SetVisible(true);
        label.maxVisibleCharacters = int.MaxValue;
        label.ForceMeshUpdate();
        int characterCount = label.textInfo != null ? label.textInfo.characterCount : label.text.Length;
        SetMaxVisibleCharacters(maxVisibleCharacters);
        Update();
        return characterCount;
    }

    public void SetMaxVisibleCharacters(int maxVisibleCharacters)
    {
        if (label == null)
            return;

        label.maxVisibleCharacters = Mathf.Max(0, maxVisibleCharacters);
    }

    public void Hide()
    {
        SetVisible(false);
    }

    public void Destroy()
    {
        if (root != null)
            Object.Destroy(root);

        root = null;
        canvas = null;
        label = null;
        labelRect = null;
        anchor = null;
        visible = false;
    }

    public void Update()
    {
        if (!visible || label == null || labelRect == null || anchor == null)
            return;

        if (cachedCamera == null)
            cachedCamera = Camera.main;

        if (cachedCamera == null)
            return;

        Vector3 screenPosition = cachedCamera.WorldToScreenPoint(anchor.position + GetLabelOffset());
        bool isInFront = screenPosition.z > 0f;
        label.enabled = isInFront;
        if (!isInFront)
            return;

        Vector2 pixelOffset = GetScreenSpacePixelOffset();
        labelRect.position = new Vector3(screenPosition.x + pixelOffset.x, screenPosition.y + pixelOffset.y, 0f);
    }

    private void EnsureCreated()
    {
        if (label != null)
            return;

        root = new GameObject("VisitorOverlayLabel");
        canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = GetScreenSpaceSortingOrder();
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(canvas);

        GameObject labelObject = new GameObject("Label");
        labelObject.transform.SetParent(root.transform, false);

        label = labelObject.AddComponent<TextMeshProUGUI>();
        label.raycastTarget = false;
        labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0.5f, 0.5f);
        labelRect.anchorMax = new Vector2(0.5f, 0.5f);
        labelRect.pivot = new Vector2(0.5f, 0.5f);
    }

    private void ApplyStyle()
    {
        if (label == null)
            return;

        if (style != null && style.Font != null)
            label.font = style.Font;

        if (style != null && style.Material != null)
            label.fontMaterial = style.Material;

        label.fontSize = style != null ? style.ScreenSpaceFontSize : 28f;
        label.color = style != null ? style.Color : Color.white;
        label.alignment = style != null ? style.Alignment : TextAlignmentOptions.Center;
        label.textWrappingMode = style != null ? style.Wrapping : TextWrappingModes.NoWrap;
        label.overflowMode = style != null ? style.Overflow : TextOverflowModes.Overflow;
        labelRect.sizeDelta = style != null ? style.ScreenSpaceTextBoxSize : DefaultTextBoxSize;

        if (canvas != null)
            canvas.sortingOrder = GetScreenSpaceSortingOrder();
    }

    private void SetVisible(bool nextVisible)
    {
        visible = nextVisible;

        if (root != null)
            root.SetActive(nextVisible);

        if (label != null)
            label.enabled = nextVisible;
    }

    private Vector3 GetLabelOffset()
    {
        return style != null ? style.LabelOffset : Vector3.up * 0.25f;
    }

    private Vector2 GetScreenSpacePixelOffset()
    {
        return style != null ? style.ScreenSpacePixelOffset : Vector2.zero;
    }

    private int GetScreenSpaceSortingOrder()
    {
        return style != null ? style.ScreenSpaceSortingOrder : 5000;
    }
}
