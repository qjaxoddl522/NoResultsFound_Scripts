using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

public sealed class RoomInfoInteractable : RoomInteractable
{
    private static readonly Vector2 DefaultScreenSpaceTextBoxSize = new Vector2(640f, 80f);
    private static readonly Vector2 DefaultWorldTextBoxSize = new Vector2(4f, 0.5f);

    [Header("Info")]
    [SerializeField, TextArea(1, 3)] private string infoText = "Information";
    [SerializeField] private string investigationSubjectKey;

    [Header("Hover Feedback")]
    [FormerlySerializedAs("showBlockedOutline")]
    [SerializeField] private bool showOutline;
    [SerializeField] private Color outlineColor = new Color(0.25f, 0.75f, 1f, 1f);

    [Header("World Label")]
    [SerializeField] private bool useWorldLabel = true;
    [SerializeField] private RoomInfoLabelStyleSO labelStyleOverride;
    [SerializeField] private Transform worldLabelAnchor;
    [SerializeField] private bool overrideWorldLabelOffset;
    [SerializeField] private Vector3 worldLabelOffset = new Vector3(0f, 0.2f, 0f);

    private bool worldLabelVisible;
    private Camera cachedCamera;
    private GameObject worldLabelRoot;
    private TMP_Text worldLabelText;
    private bool currentLabelIsScreenSpace;
    private Canvas screenSpaceCanvas;
    private RectTransform screenSpaceLabelRect;
    private Material runtimeWorldLabelMaterial;
    private Material runtimeWorldLabelMaterialSource;

    public override string PromptText => useWorldLabel ? string.Empty : infoText;

    public override bool CanInteract(RoomInteractionController interactor)
    {
        return false;
    }

    public override bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return showOutline && base.ShouldShowHoverFeedback(interactor);
    }

    public override bool TryGetHoverOutlineColor(bool canInteract, out Color color)
    {
        color = outlineColor;
        return showOutline;
    }

    public override void OnHoverEntered(RoomInteractionController interactor)
    {
        InvestigationEventBus.Raise("room.info.viewed", this, ResolveInvestigationSubjectKey());

        if (useWorldLabel)
            SetWorldLabelVisible(true);
    }

    public override void OnHoverExited(RoomInteractionController interactor)
    {
        SetWorldLabelVisible(false);
    }

    public override void Interact(RoomInteractionController interactor)
    {
    }

    private void LateUpdate()
    {
        if (!worldLabelVisible || worldLabelText == null)
            return;

        worldLabelText.text = infoText;
        ApplyWorldLabelStyle();
        ApplyWorldLabelRenderMode();
        UpdateWorldLabelTransform();
    }

    private void OnDisable()
    {
        SetWorldLabelVisible(false);
    }

    private string ResolveInvestigationSubjectKey()
    {
        return string.IsNullOrWhiteSpace(investigationSubjectKey)
            ? gameObject.name
            : investigationSubjectKey;
    }

    private void SetWorldLabelVisible(bool visible)
    {
        worldLabelVisible = visible;

        if (!visible)
        {
            SetWorldLabelRootActive(false);

            return;
        }

        if (string.IsNullOrWhiteSpace(infoText))
            return;

        EnsureWorldLabel();

        if (worldLabelText == null)
            return;

        worldLabelText.text = infoText;
        ApplyWorldLabelStyle();
        ApplyWorldLabelRenderMode();
        SetWorldLabelRootActive(true);

        UpdateWorldLabelTransform();
    }

    private void EnsureWorldLabel()
    {
        bool needsScreenSpace = GetLabelRenderMode() == RoomInfoLabelRenderMode.ScreenSpaceOverlay;
        if (worldLabelText != null && currentLabelIsScreenSpace == needsScreenSpace)
            return;

        DestroyWorldLabel();

        if (needsScreenSpace)
        {
            CreateScreenSpaceWorldLabel();
            return;
        }

        CreateWorldTextMeshLabel();
    }

    private void CreateScreenSpaceWorldLabel()
    {
        GameObject canvasObject = new GameObject($"{name}_RoomInfoOverlayLabel");
        screenSpaceCanvas = canvasObject.AddComponent<Canvas>();
        screenSpaceCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        screenSpaceCanvas.sortingOrder = GetScreenSpaceSortingOrder();
        FixedAspectRatioRuntime.ConfigureOverlayCanvas(screenSpaceCanvas);

        GameObject labelObject = new GameObject("Label");
        labelObject.transform.SetParent(canvasObject.transform, false);

        TextMeshProUGUI label = labelObject.AddComponent<TextMeshProUGUI>();
        label.raycastTarget = false;

        screenSpaceLabelRect = label.rectTransform;
        screenSpaceLabelRect.anchorMin = new Vector2(0.5f, 0.5f);
        screenSpaceLabelRect.anchorMax = new Vector2(0.5f, 0.5f);
        screenSpaceLabelRect.pivot = new Vector2(0.5f, 0.5f);

        worldLabelRoot = canvasObject;
        worldLabelText = label;
        currentLabelIsScreenSpace = true;
    }

    private void CreateWorldTextMeshLabel()
    {
        GameObject labelObject = new GameObject("RoomInfoWorldLabel");
        labelObject.transform.SetParent(transform, false);

        worldLabelText = labelObject.AddComponent<TextMeshPro>();
        worldLabelRoot = labelObject;
        currentLabelIsScreenSpace = false;
    }

    private void SetWorldLabelRootActive(bool active)
    {
        if (worldLabelRoot != null)
            worldLabelRoot.SetActive(active);

        if (worldLabelText != null)
            worldLabelText.gameObject.SetActive(active);
    }

    private void ApplyWorldLabelStyle()
    {
        if (worldLabelText == null)
            return;

        TMP_FontAsset labelFont = GetLabelFont();
        if (labelFont != null)
            worldLabelText.font = labelFont;

        worldLabelText.fontSize = currentLabelIsScreenSpace ? GetScreenSpaceFontSize() : GetWorldFontSize();
        worldLabelText.color = GetLabelColor();
        worldLabelText.alignment = GetLabelAlignment();
        worldLabelText.textWrappingMode = GetLabelWrapping();
        worldLabelText.overflowMode = GetLabelOverflow();
        worldLabelText.rectTransform.sizeDelta = currentLabelIsScreenSpace
            ? GetScreenSpaceTextBoxSize()
            : GetWorldTextBoxSize();

        if (currentLabelIsScreenSpace && screenSpaceCanvas != null)
            screenSpaceCanvas.sortingOrder = GetScreenSpaceSortingOrder();

        Material labelMaterial = GetLabelMaterial();
        if ((currentLabelIsScreenSpace || !GetRenderOnTop()) && labelMaterial != null)
            worldLabelText.fontMaterial = labelMaterial;
    }

    private void ApplyWorldLabelRenderMode()
    {
        if (currentLabelIsScreenSpace || !GetRenderOnTop() || worldLabelText == null)
            return;

        Material labelMaterial = GetLabelMaterial();
        Material sourceMaterial = labelMaterial != null
            ? labelMaterial
            : worldLabelText.fontSharedMaterial;

        if (sourceMaterial == null)
            return;

        if (runtimeWorldLabelMaterial == null || runtimeWorldLabelMaterialSource != sourceMaterial)
        {
            if (runtimeWorldLabelMaterial != null)
                Destroy(runtimeWorldLabelMaterial);

            runtimeWorldLabelMaterial = new Material(sourceMaterial)
            {
                name = $"{sourceMaterial.name} (Room Info On Top)"
            };
            runtimeWorldLabelMaterialSource = sourceMaterial;
        }

        runtimeWorldLabelMaterial.renderQueue = GetRenderQueue();

        if (runtimeWorldLabelMaterial.HasProperty("_ZTest"))
            runtimeWorldLabelMaterial.SetFloat("_ZTest", (float)CompareFunction.Always);

        if (runtimeWorldLabelMaterial.HasProperty("_ZWrite"))
            runtimeWorldLabelMaterial.SetFloat("_ZWrite", 0f);

        worldLabelText.fontMaterial = runtimeWorldLabelMaterial;
    }

    private void UpdateWorldLabelTransform()
    {
        if (currentLabelIsScreenSpace)
        {
            UpdateScreenSpaceLabelTransform();
            return;
        }

        Transform labelTransform = worldLabelText.transform;
        labelTransform.position = ResolveWorldLabelPosition();

        if (!GetFaceCamera())
            return;

        if (cachedCamera == null)
            cachedCamera = Camera.main;

        if (cachedCamera == null)
            return;

        Vector3 toLabel = labelTransform.position - cachedCamera.transform.position;
        if (toLabel.sqrMagnitude <= 0.0001f)
            return;

        labelTransform.rotation = Quaternion.LookRotation(toLabel.normalized, Vector3.up);
    }

    private void UpdateScreenSpaceLabelTransform()
    {
        if (screenSpaceLabelRect == null)
            return;

        if (cachedCamera == null)
            cachedCamera = Camera.main;

        if (cachedCamera == null)
            return;

        Vector3 screenPosition = cachedCamera.WorldToScreenPoint(ResolveWorldLabelPosition());
        bool isInFrontOfCamera = screenPosition.z > 0f;
        worldLabelText.enabled = isInFrontOfCamera;

        if (!isInFrontOfCamera)
            return;

        Vector2 pixelOffset = GetScreenSpacePixelOffset();
        screenSpaceLabelRect.position = new Vector3(
            screenPosition.x + pixelOffset.x,
            screenPosition.y + pixelOffset.y,
            0f);
    }

    private Vector3 ResolveWorldLabelPosition()
    {
        if (worldLabelAnchor != null)
            return worldLabelAnchor.position + GetLabelOffset();

        if (TryGetWorldBounds(out Bounds bounds))
            return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z) + GetLabelOffset();

        return transform.position + GetLabelOffset();
    }

    private RoomInfoLabelStyleSO GetEffectiveLabelStyle()
    {
        return labelStyleOverride != null
            ? labelStyleOverride
            : RoomInfoLabelStyleProvider.DefaultStyle;
    }

    private Vector3 GetLabelOffset()
    {
        if (overrideWorldLabelOffset)
            return worldLabelOffset;

        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.LabelOffset : worldLabelOffset;
    }

    private RoomInfoLabelRenderMode GetLabelRenderMode()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.RenderMode : RoomInfoLabelRenderMode.ScreenSpaceOverlay;
    }

    private TMP_FontAsset GetLabelFont()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.Font : null;
    }

    private Material GetLabelMaterial()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.Material : null;
    }

    private Color GetLabelColor()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.Color : Color.white;
    }

    private float GetScreenSpaceFontSize()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.ScreenSpaceFontSize : 28f;
    }

    private Vector2 GetScreenSpaceTextBoxSize()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.ScreenSpaceTextBoxSize : DefaultScreenSpaceTextBoxSize;
    }

    private Vector2 GetScreenSpacePixelOffset()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.ScreenSpacePixelOffset : Vector2.zero;
    }

    private int GetScreenSpaceSortingOrder()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.ScreenSpaceSortingOrder : 5000;
    }

    private float GetWorldFontSize()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.WorldFontSize : 0.16f;
    }

    private Vector2 GetWorldTextBoxSize()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.WorldTextBoxSize : DefaultWorldTextBoxSize;
    }

    private TextAlignmentOptions GetLabelAlignment()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.Alignment : TextAlignmentOptions.Center;
    }

    private TextWrappingModes GetLabelWrapping()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.Wrapping : TextWrappingModes.NoWrap;
    }

    private TextOverflowModes GetLabelOverflow()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.Overflow : TextOverflowModes.Overflow;
    }

    private bool GetFaceCamera()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style == null || style.FaceCamera;
    }

    private bool GetRenderOnTop()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style == null || style.RenderOnTop;
    }

    private int GetRenderQueue()
    {
        RoomInfoLabelStyleSO style = GetEffectiveLabelStyle();
        return style != null ? style.RenderQueue : 5000;
    }

    private bool TryGetWorldBounds(out Bounds bounds)
    {
        bounds = default;
        bool hasBounds = false;

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        foreach (Renderer targetRenderer in renderers)
        {
            if (targetRenderer == null || !targetRenderer.enabled || IsWorldLabelTransform(targetRenderer.transform))
                continue;

            if (!hasBounds)
            {
                bounds = targetRenderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(targetRenderer.bounds);
            }
        }

        if (hasBounds)
            return true;

        Collider[] colliders = GetComponentsInChildren<Collider>();
        foreach (Collider targetCollider in colliders)
        {
            if (targetCollider == null || !targetCollider.enabled || IsWorldLabelTransform(targetCollider.transform))
                continue;

            if (!hasBounds)
            {
                bounds = targetCollider.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(targetCollider.bounds);
            }
        }

        return hasBounds;
    }

    private bool IsWorldLabelTransform(Transform target)
    {
        if (worldLabelRoot != null && target.IsChildOf(worldLabelRoot.transform))
            return true;

        return worldLabelText != null && target.IsChildOf(worldLabelText.transform);
    }

    private void OnDestroy()
    {
        DestroyWorldLabel();
    }

    private void DestroyWorldLabel()
    {
        if (worldLabelRoot != null)
            Destroy(worldLabelRoot);

        worldLabelRoot = null;
        worldLabelText = null;
        screenSpaceCanvas = null;
        screenSpaceLabelRect = null;

        if (runtimeWorldLabelMaterial != null)
            Destroy(runtimeWorldLabelMaterial);

        runtimeWorldLabelMaterial = null;
        runtimeWorldLabelMaterialSource = null;
    }
}
