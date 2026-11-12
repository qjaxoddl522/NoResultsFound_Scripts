using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

[DisallowMultipleComponent]
public sealed class IntroSignaturePad : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler
{
    public const int SavedTextureWidth = 1024;
    public const int SavedTextureHeight = 256;

    [Header("Collapsed Field")]
    [SerializeField] private Button compactButton;
    [SerializeField] private RawImage compactPreview;
    [SerializeField] private TMP_Text compactPrompt;
    [SerializeField, Min(1f)] private float compactHoverScale = 1.04f;

    [Header("Expanded Editor")]
    [SerializeField] private GameObject expandedRoot;
    [SerializeField] private CanvasGroup expandedCanvasGroup;
    [SerializeField] private RectTransform expandedPanel;
    [SerializeField] private RectTransform drawingRect;
    [SerializeField] private RawImage drawingPreview;
    [SerializeField] private TMP_Text expandedPrompt;
    [SerializeField] private Image inkCursor;
    [SerializeField] private Button clearButton;
    [SerializeField] private TMP_Text clearButtonText;
    [SerializeField] private Button doneButton;
    [SerializeField] private TMP_Text doneButtonText;

    [Header("Drawing")]
    [SerializeField, Min(0f)] private float minimumValidLength = 60f;
    [SerializeField, Min(0.5f)] private float minimumStrokeWidth = 2f;
    [SerializeField, Min(0.5f)] private float maximumStrokeWidth = 6f;
    [SerializeField, Min(1f)] private float speedForThinStroke = 1400f;
    [SerializeField, Range(0f, 1f)] private float widthSmoothing = 0.35f;

    [Header("Completion Feedback")]
    [SerializeField, Range(0, 255)]
    [InspectorName("Incomplete Action Text Alpha")]
    [Tooltip("Done and Sign-and-Submit label alpha before Minimum Valid Length is reached (0-255).")]
    private int incompleteDoneTextAlpha = 100;

    private Texture2D signatureTexture;
    private Color32[] pixels;
    private Vector2 previousPixel;
    private float previousSampleTime;
    private float currentStrokeWidth;
    private float totalDrawLength;
    private bool hasInk;
    private bool isDrawing;
    private bool isExpanded;
    private bool interactable;
    private bool cursorHidden;
    private Vector3 compactBaseScale;
    private readonly List<Transform> compactHoverExclusions = new List<Transform>();
    private readonly List<Vector3> exclusionBaseLocalPositions = new List<Vector3>();
    private readonly List<Vector3> exclusionBaseLocalScales = new List<Vector3>();

    public bool HasValidSignature =>
        hasInk && totalDrawLength >= Mathf.Max(0f, minimumValidLength);
    public bool IsExpanded => isExpanded;
    public bool IsInteractable => interactable;
    public float IncompleteActionTextAlpha =>
        Mathf.Clamp(incompleteDoneTextAlpha, 0, 255) / 255f;

    public event Action SignatureChanged;
    public event Action<bool> ExpandedStateChanged;
    public event Action IncompleteDoneRequested;

    private void Awake()
    {
        compactBaseScale = transform.localScale;
        CaptureCompactHoverExclusions();
        EnsureTexture();
        BindButtons();
        SetExpandedImmediate(false);

        string savedSignature = PlayerIdentityRuntime.SignaturePngBase64;
        if (!string.IsNullOrEmpty(savedSignature))
            TryLoadPngBase64(savedSignature);
        else
            ClearTexture(notify: false);
    }

    private void OnDisable()
    {
        EndStroke();
        RestoreCursor();
        RestoreCompactScale();
    }

    private void OnDestroy()
    {
        UnbindButtons();
        RestoreCursor();

        if (signatureTexture != null)
            Destroy(signatureTexture);
    }

    public void SetInteractable(bool value)
    {
        interactable = value;
        if (compactButton != null)
            compactButton.interactable = value;
        if (clearButton != null)
            clearButton.interactable = value;
        if (doneButton != null)
            doneButton.interactable = value;

        if (!value && isExpanded)
            CloseExpandedImmediate();
        if (!value)
            RestoreCompactScale();
    }

    public void SetLocalizedText(
        string prompt,
        string clearLabel,
        string doneLabel)
    {
        if (compactPrompt != null)
            compactPrompt.text = prompt ?? string.Empty;
        if (expandedPrompt != null)
            expandedPrompt.text = prompt ?? string.Empty;
        if (clearButtonText != null)
            clearButtonText.text = clearLabel ?? string.Empty;
        if (doneButtonText != null)
            doneButtonText.text = doneLabel ?? string.Empty;

        RefreshPromptVisibility();
    }

    public void OpenExpanded()
    {
        if (!interactable || isExpanded || expandedRoot == null)
            return;

        RestoreCompactScale();
        isExpanded = true;
        SetExpandedImmediate(true);
        ExpandedStateChanged?.Invoke(true);
    }

    public void OnPointerEnter(PointerEventData _)
    {
        if (!interactable || isExpanded)
            return;

        float scale = Mathf.Max(1f, compactHoverScale);
        transform.localScale = compactBaseScale * scale;
        for (int i = 0; i < compactHoverExclusions.Count; i++)
        {
            Transform excluded = compactHoverExclusions[i];
            if (excluded == null)
                continue;

            // Counter-transform labels or decorations added beside the actual
            // signature box. Their world position and size remain unchanged
            // even though SignatureInput itself grows.
            excluded.localPosition = exclusionBaseLocalPositions[i] / scale;
            excluded.localScale = exclusionBaseLocalScales[i] / scale;
        }
    }

    public void OnPointerExit(PointerEventData _)
    {
        RestoreCompactScale();
    }

    public void CloseExpanded()
    {
        if (!isExpanded)
            return;

        CloseExpandedImmediate();
        ExpandedStateChanged?.Invoke(false);
    }

    public void CloseExpandedImmediate()
    {
        EndStroke();
        RestoreCursor();
        isExpanded = false;
        SetExpandedImmediate(false);
    }

    public void ClearSignature()
    {
        if (!interactable)
            return;

        ClearTexture(notify: true);
    }

    public string ExportPngBase64()
    {
        if (!HasValidSignature)
            return string.Empty;

        EnsureTexture();
        signatureTexture.SetPixels32(pixels);
        signatureTexture.Apply(false, false);
        byte[] png = signatureTexture.EncodeToPNG();
        return png != null && png.Length > 0
            ? Convert.ToBase64String(png)
            : string.Empty;
    }

    public bool TryLoadPngBase64(string encodedPng)
    {
        if (string.IsNullOrWhiteSpace(encodedPng))
            return false;

        try
        {
            byte[] bytes = Convert.FromBase64String(encodedPng);
            Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(source, bytes, false))
                    return false;

                EnsureTexture();
                Color32[] sourcePixels = source.GetPixels32();
                for (int y = 0; y < SavedTextureHeight; y++)
                {
                    int sourceY = Mathf.Clamp(
                        Mathf.RoundToInt(
                            y / (float)Mathf.Max(1, SavedTextureHeight - 1)
                            * Mathf.Max(0, source.height - 1)),
                        0,
                        Mathf.Max(0, source.height - 1));
                    for (int x = 0; x < SavedTextureWidth; x++)
                    {
                        int sourceX = Mathf.Clamp(
                            Mathf.RoundToInt(
                                x / (float)Mathf.Max(1, SavedTextureWidth - 1)
                                * Mathf.Max(0, source.width - 1)),
                            0,
                            Mathf.Max(0, source.width - 1));
                        pixels[y * SavedTextureWidth + x] =
                            sourcePixels[sourceY * source.width + sourceX];
                    }
                }

                hasInk = HasVisiblePixels();
                totalDrawLength = hasInk ? minimumValidLength : 0f;
                UploadTexture();
                RefreshPromptVisibility();
                return hasInk;
            }
            finally
            {
                Destroy(source);
            }
        }
        catch (FormatException)
        {
            return false;
        }
    }

    internal void HandlePointerEnter(PointerEventData eventData)
    {
        if (!CanDraw() || !TryGetDrawingPoint(eventData, out Vector2 pixel, out Vector2 local))
            return;

        ShowInkCursor(local);
        HideCursor();
        if (Input.GetMouseButton(0))
            BeginStroke(pixel);
    }

    internal void HandlePointerExit(PointerEventData _)
    {
        EndStroke();
        HideInkCursor();
        RestoreCursor();
    }

    internal void HandlePointerDown(PointerEventData eventData)
    {
        if (!CanDraw()
            || eventData.button != PointerEventData.InputButton.Left
            || !TryGetDrawingPoint(eventData, out Vector2 pixel, out Vector2 local))
        {
            return;
        }

        ShowInkCursor(local);
        HideCursor();
        BeginStroke(pixel);
        DrawDot(pixel, maximumStrokeWidth * 0.5f);
        UploadTexture();
        RefreshPromptVisibility();
    }

    internal void HandlePointerMove(PointerEventData eventData)
    {
        if (!CanDraw()
            || !TryGetDrawingPoint(eventData, out _, out Vector2 local))
        {
            return;
        }

        ShowInkCursor(local);
        HideCursor();
    }

    internal void HandleDrag(PointerEventData eventData)
    {
        if (!CanDraw()
            || !isDrawing
            || eventData.button != PointerEventData.InputButton.Left
            || !TryGetDrawingPoint(eventData, out Vector2 pixel, out Vector2 local))
        {
            EndStroke();
            return;
        }

        ShowInkCursor(local);
        DrawStrokeSegment(pixel);
    }

    internal void HandlePointerUp(PointerEventData _)
    {
        EndStroke();
    }

#if UNITY_EDITOR
    public void EditorCreateTestSignature()
    {
        EnsureTexture();
        ClearTexture(notify: false);
        BeginStroke(new Vector2(180f, 80f));
        DrawStrokeSegment(new Vector2(420f, 170f));
        DrawStrokeSegment(new Vector2(720f, 70f));
        EndStroke();
    }

    public Vector2 EditorGetDisplayedBrushSize(float strokeWidth)
    {
        GetTextureBrushRadii(
            Mathf.Max(0.5f, strokeWidth) * 0.5f,
            out float radiusX,
            out float radiusY);
        Rect rect = drawingRect != null ? drawingRect.rect : default;
        return new Vector2(
            radiusX * 2f * Mathf.Abs(rect.width)
                / Mathf.Max(1f, SavedTextureWidth - 1f),
            radiusY * 2f * Mathf.Abs(rect.height)
                / Mathf.Max(1f, SavedTextureHeight - 1f));
    }
#endif

    private bool CanDraw()
    {
        return interactable && isExpanded && drawingRect != null;
    }

    private void BindButtons()
    {
        if (compactButton != null)
            compactButton.onClick.AddListener(OpenExpanded);
        if (clearButton != null)
            clearButton.onClick.AddListener(ClearSignature);
        if (doneButton != null)
            doneButton.onClick.AddListener(HandleDoneButtonClicked);
    }

    private void UnbindButtons()
    {
        if (compactButton != null)
            compactButton.onClick.RemoveListener(OpenExpanded);
        if (clearButton != null)
            clearButton.onClick.RemoveListener(ClearSignature);
        if (doneButton != null)
            doneButton.onClick.RemoveListener(HandleDoneButtonClicked);
    }

    private void HandleDoneButtonClicked()
    {
        if (HasValidSignature)
        {
            CloseExpanded();
            return;
        }

        IncompleteDoneRequested?.Invoke();
    }

    private void SetExpandedImmediate(bool visible)
    {
        if (expandedCanvasGroup != null)
        {
            expandedCanvasGroup.alpha = visible ? 1f : 0f;
            expandedCanvasGroup.interactable = visible;
            expandedCanvasGroup.blocksRaycasts = visible;
        }
        if (expandedPanel != null)
            expandedPanel.localScale = Vector3.one;
        if (expandedRoot != null && expandedRoot.activeSelf != visible)
            expandedRoot.SetActive(visible);
    }

    private void EnsureTexture()
    {
        if (signatureTexture != null)
            return;

        signatureTexture = new Texture2D(
            SavedTextureWidth,
            SavedTextureHeight,
            TextureFormat.RGBA32,
            false)
        {
            name = "Player Signature (Runtime)",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        pixels = new Color32[SavedTextureWidth * SavedTextureHeight];

        if (compactPreview != null)
            compactPreview.texture = signatureTexture;
        if (drawingPreview != null)
            drawingPreview.texture = signatureTexture;
    }

    private void ClearTexture(bool notify)
    {
        EnsureTexture();
        Array.Clear(pixels, 0, pixels.Length);
        hasInk = false;
        totalDrawLength = 0f;
        EndStroke();
        UploadTexture();
        RefreshPromptVisibility();
        if (notify)
            SignatureChanged?.Invoke();
    }

    private void UploadTexture()
    {
        signatureTexture.SetPixels32(pixels);
        signatureTexture.Apply(false, false);
    }

    private bool HasVisiblePixels()
    {
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a > 0)
                return true;
        }
        return false;
    }

    private bool TryGetDrawingPoint(
        PointerEventData eventData,
        out Vector2 pixel,
        out Vector2 local)
    {
        pixel = Vector2.zero;
        local = Vector2.zero;
        if (drawingRect == null
            || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                drawingRect,
                eventData.position,
                eventData.pressEventCamera,
                out local)
            || !drawingRect.rect.Contains(local))
        {
            return false;
        }

        Rect rect = drawingRect.rect;
        float u = Mathf.InverseLerp(rect.xMin, rect.xMax, local.x);
        float v = Mathf.InverseLerp(rect.yMin, rect.yMax, local.y);
        pixel = new Vector2(
            u * (SavedTextureWidth - 1),
            v * (SavedTextureHeight - 1));
        return true;
    }

    private void BeginStroke(Vector2 pixel)
    {
        isDrawing = true;
        previousPixel = pixel;
        previousSampleTime = Time.unscaledTime;
        currentStrokeWidth = maximumStrokeWidth;
    }

    private void EndStroke()
    {
        isDrawing = false;
    }

    private void DrawStrokeSegment(Vector2 pixel)
    {
        float textureDistance = Vector2.Distance(previousPixel, pixel);
        if (textureDistance <= 0.01f)
            return;

        float displayDistance = GetDisplayDistance(previousPixel, pixel);

        float now = Time.unscaledTime;
        float deltaTime = Mathf.Max(0.0001f, now - previousSampleTime);
        float speed = displayDistance / deltaTime;
        float targetWidth = Mathf.Lerp(
            maximumStrokeWidth,
            minimumStrokeWidth,
            Mathf.InverseLerp(0f, Mathf.Max(1f, speedForThinStroke), speed));
        currentStrokeWidth = Mathf.Lerp(
            currentStrokeWidth,
            targetWidth,
            Mathf.Clamp01(widthSmoothing));

        float stepLength = Mathf.Max(0.5f, currentStrokeWidth * 0.35f);
        int steps = Mathf.Max(1, Mathf.CeilToInt(displayDistance / stepLength));
        for (int step = 1; step <= steps; step++)
        {
            Vector2 sample = Vector2.Lerp(previousPixel, pixel, step / (float)steps);
            DrawDot(sample, currentStrokeWidth * 0.5f);
        }

        totalDrawLength += displayDistance;
        hasInk = true;
        previousPixel = pixel;
        previousSampleTime = now;
        UploadTexture();
        RefreshPromptVisibility();
        SignatureChanged?.Invoke();
    }

    private void DrawDot(Vector2 center, float radius)
    {
        GetTextureBrushRadii(radius, out float radiusX, out float radiusY);
        int minX = Mathf.Max(0, Mathf.FloorToInt(center.x - radiusX - 1f));
        int maxX = Mathf.Min(
            SavedTextureWidth - 1,
            Mathf.CeilToInt(center.x + radiusX + 1f));
        int minY = Mathf.Max(0, Mathf.FloorToInt(center.y - radiusY - 1f));
        int maxY = Mathf.Min(
            SavedTextureHeight - 1,
            Mathf.CeilToInt(center.y + radiusY + 1f));

        float safeRadiusX = Mathf.Max(0.5f, radiusX);
        float safeRadiusY = Mathf.Max(0.5f, radiusY);
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float normalizedX = (x - center.x) / safeRadiusX;
                float normalizedY = (y - center.y) / safeRadiusY;
                float normalizedDistance = Mathf.Sqrt(
                    normalizedX * normalizedX + normalizedY * normalizedY);
                float alpha = Mathf.Clamp01((1.1f - normalizedDistance) / 0.25f);
                if (alpha <= 0f)
                    continue;

                int index = y * SavedTextureWidth + x;
                byte nextAlpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
                if (nextAlpha > pixels[index].a)
                    pixels[index] = new Color32(0, 0, 0, nextAlpha);
            }
        }

        hasInk = true;
    }

    private void RefreshPromptVisibility()
    {
        if (compactPrompt != null)
            compactPrompt.gameObject.SetActive(true);
        if (expandedPrompt != null)
            expandedPrompt.gameObject.SetActive(true);
        RefreshDoneTextAlpha();
    }

    private float GetDisplayDistance(Vector2 fromPixel, Vector2 toPixel)
    {
        if (drawingRect == null)
            return Vector2.Distance(fromPixel, toPixel);

        Rect rect = drawingRect.rect;
        Vector2 pixelDelta = toPixel - fromPixel;
        Vector2 displayDelta = new Vector2(
            pixelDelta.x * Mathf.Abs(rect.width)
                / Mathf.Max(1f, SavedTextureWidth - 1f),
            pixelDelta.y * Mathf.Abs(rect.height)
                / Mathf.Max(1f, SavedTextureHeight - 1f));
        return displayDelta.magnitude;
    }

    private void GetTextureBrushRadii(
        float displayRadius,
        out float radiusX,
        out float radiusY)
    {
        if (drawingRect == null)
        {
            radiusX = radiusY = Mathf.Max(0.5f, displayRadius);
            return;
        }

        Rect rect = drawingRect.rect;
        float displayPerTexturePixelX = Mathf.Abs(rect.width)
            / Mathf.Max(1f, SavedTextureWidth - 1f);
        float displayPerTexturePixelY = Mathf.Abs(rect.height)
            / Mathf.Max(1f, SavedTextureHeight - 1f);
        radiusX = Mathf.Max(
            0.5f,
            displayRadius / Mathf.Max(0.0001f, displayPerTexturePixelX));
        radiusY = Mathf.Max(
            0.5f,
            displayRadius / Mathf.Max(0.0001f, displayPerTexturePixelY));
    }

    private void RefreshDoneTextAlpha()
    {
        if (doneButtonText == null)
            return;

        Color color = doneButtonText.color;
        color.a = HasValidSignature
            ? 1f
            : IncompleteActionTextAlpha;
        doneButtonText.color = color;
    }

    private void ShowInkCursor(Vector2 localPosition)
    {
        if (inkCursor == null)
            return;

        RectTransform cursorRect = inkCursor.rectTransform;
        cursorRect.anchoredPosition = localPosition;
        inkCursor.gameObject.SetActive(true);
    }

    private void HideInkCursor()
    {
        if (inkCursor != null)
            inkCursor.gameObject.SetActive(false);
    }

    private void HideCursor()
    {
        if (cursorHidden)
            return;

        cursorHidden = true;
        OSCursorController.PushCursorHiddenOverride();
    }

    private void RestoreCursor()
    {
        if (!cursorHidden)
            return;

        cursorHidden = false;
        OSCursorController.PopCursorHiddenOverride();
    }

    private void RestoreCompactScale()
    {
        transform.localScale = compactBaseScale;
        for (int i = 0; i < compactHoverExclusions.Count; i++)
        {
            Transform excluded = compactHoverExclusions[i];
            if (excluded == null)
                continue;

            excluded.localPosition = exclusionBaseLocalPositions[i];
            excluded.localScale = exclusionBaseLocalScales[i];
        }
    }

    private void CaptureCompactHoverExclusions()
    {
        compactHoverExclusions.Clear();
        exclusionBaseLocalPositions.Clear();
        exclusionBaseLocalScales.Clear();

        Transform previewTransform =
            compactPreview != null ? compactPreview.transform : null;
        Transform promptTransform =
            compactPrompt != null ? compactPrompt.transform : null;
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == previewTransform
                || child == promptTransform
                || string.Equals(child.name, "Image", StringComparison.Ordinal))
            {
                continue;
            }

            compactHoverExclusions.Add(child);
            exclusionBaseLocalPositions.Add(child.localPosition);
            exclusionBaseLocalScales.Add(child.localScale);
        }
    }
}
