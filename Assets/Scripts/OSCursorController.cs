using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum OSCursorType
{
    Arrow,
    Hand,
    Text,
    Busy,
    ResizeHorizontal,
    ResizeVertical,
    ResizeDiagonalNWSE,
    ResizeDiagonalNESW
}

[DisallowMultipleComponent]
public sealed class OSCursorController : MonoBehaviour
{
    private const string StandaloneOSSceneName = "OS";
    private const string CursorSortingLayerName = "Cursor";
    private const int CursorSortingOrder = short.MaxValue;

    [Header("References")]
    [SerializeField] private Canvas targetCanvas;
    [SerializeField] private RectTransform cursorRoot;
    [SerializeField] private Image cursorImage;

    [Header("Sprites")]
    [SerializeField] private Sprite arrowSprite;
    [SerializeField] private Sprite handSprite;
    [SerializeField] private Sprite textSprite;
    [SerializeField] private Sprite busySprite;
    [SerializeField] private Sprite[] busyAnimationSprites;
    [SerializeField] private Sprite resizeHorizontalSprite;
    [SerializeField] private Sprite resizeVerticalSprite;
    [SerializeField] private Sprite resizeDiagonalNWSESprite;
    [SerializeField] private Sprite resizeDiagonalNESWSprite;

    [Header("Hotspots")]
    [SerializeField] private Vector2 arrowHotspot = new Vector2(6f, 5f);
    [SerializeField] private Vector2 handHotspot = new Vector2(18f, 7f);
    [SerializeField] private Vector2 textHotspot = new Vector2(30f, 30f);
    [SerializeField] private Vector2 busyHotspot = new Vector2(30f, 30f);
    [SerializeField] private Vector2 resizeHorizontalHotspot = new Vector2(30f, 30f);
    [SerializeField] private Vector2 resizeVerticalHotspot = new Vector2(30f, 30f);
    [SerializeField] private Vector2 resizeDiagonalNWSEHotspot = new Vector2(30f, 30f);
    [SerializeField] private Vector2 resizeDiagonalNESWHotspot = new Vector2(30f, 30f);

    [Header("Behavior")]
    [SerializeField] private bool showOnEnable;
    [SerializeField] private bool pixelSnap = true;
    [SerializeField] private bool clampToCanvas = true;
    [SerializeField] private bool hideSystemCursorWhileShown = true;
    [SerializeField] private Vector2 cursorSize = new Vector2(32f, 32f);
    [SerializeField] private float busyAnimationFps = 10f;

    private static readonly List<RaycastResult> RaycastResults = new List<RaycastResult>(32);
    private static OSCursorController activeController;
    private static bool globalBusy;
    private static bool hasForcedCursor;
    private static OSCursorType forcedCursorType;
    private static bool hasDragCursor;
    private static OSCursorType dragCursorType;
    private static int systemCursorOverrideDepth;
    private static int hiddenCursorOverrideDepth;

    private RectTransform canvasRect;
    private PointerEventData pointerEventData;
    private bool visible;
    private bool interactive;
    private bool hasStoredPosition;
    private bool warnedMissingFallback;
    private bool hardwareCursorUnavailable;
    private bool hasAppliedHardwareCursor;
    private OSCursorType appliedHardwareCursorType;
    private Sprite appliedHardwareCursorSprite;
    private OSCursorType currentType = OSCursorType.Arrow;
    private int busyAnimationFrameIndex = -1;

    private bool ShouldUseHardwareCursor =>
        Application.platform == RuntimePlatform.WindowsPlayer && !hardwareCursorUnavailable;

    public static bool HasActiveVirtualCursor => activeController != null && activeController.visible;
    public static bool IsSystemCursorOverrideActive => IsSystemCursorOverridden;
    public static CursorLockMode UnlockedCursorLockMode =>
        Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen
            ? CursorLockMode.Confined
            : CursorLockMode.None;

    public static void HideActive()
    {
        activeController?.Hide();
    }

    public static void SetBusy(bool busy)
    {
        globalBusy = busy;
        activeController?.RefreshCursorType();
    }

    public static void SetForcedCursor(OSCursorType? type)
    {
        hasForcedCursor = type.HasValue;
        forcedCursorType = type.GetValueOrDefault();
        activeController?.RefreshCursorType();
    }

    public static void BeginDragCursor(OSCursorType type)
    {
        if (type == OSCursorType.Arrow)
        {
            EndDragCursor();
            return;
        }

        hasDragCursor = true;
        dragCursorType = type;
        activeController?.RefreshCursorType();
    }

    public static void EndDragCursor()
    {
        hasDragCursor = false;
        activeController?.RefreshCursorType();
    }

    public static void PushSystemCursorOverride()
    {
        systemCursorOverrideDepth++;
        activeController?.ApplyVirtualCursorRootVisibility();
        ApplySystemCursorOverride();
    }

    public static void PopSystemCursorOverride()
    {
        if (systemCursorOverrideDepth <= 0)
            return;

        systemCursorOverrideDepth--;
        activeController?.ApplyVirtualCursorRootVisibility();

        if (systemCursorOverrideDepth > 0)
            ApplySystemCursorOverride();
        else
            activeController?.ApplySystemCursorStateForVirtualCursor();
    }

    public static void PushCursorHiddenOverride()
    {
        hiddenCursorOverrideDepth++;
        activeController?.ApplyVirtualCursorRootVisibility();
        ApplyHiddenCursorOverride();
    }

    public static void PopCursorHiddenOverride()
    {
        if (hiddenCursorOverrideDepth <= 0)
            return;

        hiddenCursorOverrideDepth--;
        activeController?.ApplyVirtualCursorRootVisibility();

        if (hiddenCursorOverrideDepth > 0)
            ApplyHiddenCursorOverride();
        else if (IsSystemCursorOverridden)
            ApplySystemCursorOverride();
        else if (activeController != null)
            activeController.ApplySystemCursorStateForVirtualCursor();
        else
        {
            Cursor.lockState = UnlockedCursorLockMode;
            Cursor.visible = true;
        }
    }

    public void Show()
    {
        ShowInteractive();
    }

    public void ShowIdle()
    {
        ShowInternal(false);
    }

    public void ShowInteractive()
    {
        ShowInternal(true);
    }

    public void SetInteractive(bool isInteractive)
    {
        interactive = isInteractive;

        if (!visible)
            return;

        if (interactive)
        {
            RefreshCursorType();
            if (!ShouldUseHardwareCursor)
                UpdatePosition();
        }
        else
        {
            hasDragCursor = false;
            ApplyCursorType(OSCursorType.Arrow);
            if (!ShouldUseHardwareCursor)
                EnsureStoredPosition();
        }
    }

    private void ShowInternal(bool isInteractive)
    {
        EnsureReferences();
        visible = true;
        interactive = isInteractive;
        activeController = this;

        ApplyVirtualCursorRootVisibility();
        ApplySystemCursorStateForVirtualCursor();

        if (IsSystemCursorOverridden)
            return;

        if (interactive)
        {
            RefreshCursorType();
            if (!ShouldUseHardwareCursor)
                UpdatePosition();
        }
        else
        {
            hasDragCursor = false;
            ApplyCursorType(OSCursorType.Arrow);
            if (!ShouldUseHardwareCursor)
                EnsureStoredPosition();
        }
    }

    public void Hide()
    {
        visible = false;
        interactive = false;

        if (activeController == this)
        {
            activeController = null;
            ResetHardwareCursor();
        }

        hasDragCursor = false;

        if (cursorRoot != null)
            cursorRoot.gameObject.SetActive(false);
    }

    private void Awake()
    {
        EnsureReferences();
        SetRaycastBlocking(false);
    }

    private void OnEnable()
    {
        EnsureReferences();

        if (showOnEnable || IsStandaloneOSScene())
            ShowInternal(ShouldInteractOnEnable());
        else
            Hide();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            InvalidateHardwareCursor();
            EnforceSystemCursorHidden();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused)
        {
            InvalidateHardwareCursor();
            EnforceSystemCursorHidden();
        }
    }

    private void OnDisable()
    {
        if (activeController == this)
        {
            activeController = null;
            ResetHardwareCursor();
        }

        visible = false;
        interactive = false;

        if (cursorRoot != null)
            cursorRoot.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!visible)
            return;

        EnforceSystemCursorHidden();
        ApplyVirtualCursorRootVisibility();

        if (IsSystemCursorOverridden || IsCursorHiddenOverridden)
            return;

        if (!interactive)
        {
            if (!ShouldUseHardwareCursor && cursorRoot != null)
            {
                cursorRoot.SetAsLastSibling();
                EnsureStoredPosition();
            }

            return;
        }

        RefreshCursorType();

        if (ShouldUseHardwareCursor)
        {
            if (currentType == OSCursorType.Busy)
                TryApplyHardwareCursor(currentType);

            return;
        }

        if (cursorRoot == null)
            return;

        cursorRoot.SetAsLastSibling();
        UpdateBusyAnimation();
        UpdatePosition();
    }

    private void RefreshCursorType()
    {
        if (!visible || !interactive)
            return;

        OSCursorType nextType = ResolveCursorType();
        if (nextType == currentType
            && (ShouldUseHardwareCursor || (cursorImage != null && cursorImage.sprite != null)))
        {
            return;
        }

        ApplyCursorType(nextType);
    }

    private OSCursorType ResolveCursorType()
    {
        if (globalBusy)
            return OSCursorType.Busy;

        if (hasDragCursor)
            return dragCursorType;

        if (hasForcedCursor)
            return forcedCursorType;

        if (TryGetRaycastCursor(out OSCursorType raycastCursor))
            return raycastCursor;

        return OSCursorType.Arrow;
    }

    private bool TryGetRaycastCursor(out OSCursorType cursorType)
    {
        cursorType = OSCursorType.Arrow;

        if (EventSystem.current == null)
            return false;

        if (pointerEventData == null)
            pointerEventData = new PointerEventData(EventSystem.current);

        pointerEventData.Reset();
        pointerEventData.position = GetMousePosition();
        RaycastResults.Clear();
        EventSystem.current.RaycastAll(pointerEventData, RaycastResults);

        for (int i = 0; i < RaycastResults.Count; i++)
        {
            GameObject target = RaycastResults[i].gameObject;
            if (target == null || IsCursorObject(target))
                continue;

            if (TryResolveResizeHandle(target, out cursorType))
                return true;

            if (TryResolveHint(target, out cursorType))
                return true;

            if (IsInputFieldTextTarget(target.transform))
            {
                cursorType = OSCursorType.Text;
                return true;
            }

            if (TryResolveSelectableControl(target, out cursorType))
                return true;

            // Clickable text (for example a community post title or preview) should
            // advertise the action behind it before generic text selection does.
            // Input fields are handled above and keep the text cursor.
            if (TryResolveClickHandler(
                target,
                RaycastResults[i].module != null ? RaycastResults[i].module.eventCamera : null,
                out cursorType))
                return true;

            if (!SelectableTMPText.IsTextSelectionDisabled(target.transform))
            {
                SelectableTMPText selectableText = target.GetComponentInParent<SelectableTMPText>();
                if (selectableText != null)
                {
                    if (selectableText.IsPointerOverCharacter(
                        pointerEventData.position,
                        RaycastResults[i].module != null ? RaycastResults[i].module.eventCamera : null))
                    {
                        cursorType = OSCursorType.Text;
                    }
                    else
                    {
                        cursorType = OSCursorType.Arrow;
                    }

                    // Click relays can live on selectable text for links or collapsed
                    // cards. Empty space in that text rect is not itself clickable text.
                    return true;
                }
            }

            // Raycast results are ordered front-to-back. Once the first real UI
            // target has been checked, do not let covered controls affect the cursor.
            return false;
        }

        return false;
    }

    private static bool IsInputFieldTextTarget(Transform target)
    {
        for (Transform current = target; current != null; current = current.parent)
        {
            // A button nested inside an input field is still a button target.
            // Stop before the parent input field can force the text cursor.
            if (current.GetComponent<Button>() != null)
                return false;

            if (current.GetComponent<TMP_InputField>() != null)
                return true;
        }

        return false;
    }

    private static bool TryResolveResizeHandle(GameObject target, out OSCursorType cursorType)
    {
        OSProgramResizeHandle resizeHandle = target.GetComponentInParent<OSProgramResizeHandle>();
        if (resizeHandle != null && resizeHandle.enabled && resizeHandle.CanShowResizeCursor)
        {
            cursorType = GetResizeCursorType(resizeHandle.ResizeEdges);
            return cursorType != OSCursorType.Arrow;
        }

        cursorType = OSCursorType.Arrow;
        return false;
    }

    public static OSCursorType GetResizeCursorType(OSProgramResizeEdges edges)
    {
        bool hasLeft = edges.HasFlag(OSProgramResizeEdges.Left);
        bool hasRight = edges.HasFlag(OSProgramResizeEdges.Right);
        bool hasTop = edges.HasFlag(OSProgramResizeEdges.Top);
        bool hasBottom = edges.HasFlag(OSProgramResizeEdges.Bottom);
        bool hasHorizontal = hasLeft || hasRight;
        bool hasVertical = hasTop || hasBottom;

        if (hasHorizontal && hasVertical)
        {
            bool isNwse = (hasLeft && hasTop) || (hasRight && hasBottom);
            return isNwse ? OSCursorType.ResizeDiagonalNWSE : OSCursorType.ResizeDiagonalNESW;
        }

        if (hasHorizontal)
            return OSCursorType.ResizeHorizontal;

        if (hasVertical)
            return OSCursorType.ResizeVertical;

        return OSCursorType.Arrow;
    }

    private bool TryResolveHint(GameObject target, out OSCursorType cursorType)
    {
        Selectable selectable = target.GetComponentInParent<Selectable>();
        if (selectable != null
            && (!selectable.enabled
                || !selectable.gameObject.activeInHierarchy
                || !selectable.IsInteractable()))
        {
            cursorType = OSCursorType.Arrow;
            return true;
        }

        OSCursorHint hint = target.GetComponentInParent<OSCursorHint>();
        if (hint != null && hint.enabled && hint.gameObject.activeInHierarchy)
        {
            cursorType = hint.CursorType;
            return true;
        }

        cursorType = OSCursorType.Arrow;
        return false;
    }

    private static bool TryResolveSelectableControl(GameObject target, out OSCursorType cursorType)
    {
        if (target == null)
        {
            cursorType = OSCursorType.Arrow;
            return false;
        }

        if (ShouldKeepArrowCursor(target))
        {
            cursorType = OSCursorType.Arrow;
            return true;
        }

        if (!IsProgramWindowContentTarget(target))
        {
            cursorType = OSCursorType.Arrow;
            return false;
        }

        Selectable selectable = target.GetComponentInParent<Selectable>();
        if (selectable != null)
        {
            cursorType = selectable.enabled
                && selectable.gameObject.activeInHierarchy
                && selectable.IsInteractable()
                    ? OSCursorType.Hand
                    : OSCursorType.Arrow;
            return true;
        }

        cursorType = OSCursorType.Arrow;
        return false;
    }

    private bool TryResolveClickHandler(GameObject target, Camera eventCamera, out OSCursorType cursorType)
    {
        if (target == null || !IsProgramWindowContentTarget(target))
        {
            cursorType = OSCursorType.Arrow;
            return false;
        }

        MonoBehaviour[] behaviours = target.GetComponentsInParent<MonoBehaviour>(false);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour behaviour = behaviours[i];
            if (!(behaviour is IPointerClickHandler)
                || !behaviour.enabled
                || !behaviour.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (behaviour is FakebookMentionLinks mentions)
            {
                // Only the actual linked glyphs are clickable, not the whole
                // paragraph that hosts their pointer-click handler.
                cursorType = mentions.IsPointerOverLink(pointerEventData.position, eventCamera)
                    ? OSCursorType.Hand : OSCursorType.Text;
                return true;
            }

            if (behaviour is CommunityPostLinkOpener linkOpener
                && !linkOpener.IsPointerOverLink(pointerEventData.position, eventCamera))
            {
                continue;
            }

            if (behaviour is WikiReferenceLinkHandler wikiReferenceLink
                && !wikiReferenceLink.IsPointerOverLink(pointerEventData.position, eventCamera))
            {
                continue;
            }

            cursorType = OSCursorType.Hand;
            return true;
        }

        cursorType = OSCursorType.Arrow;
        return false;
    }

    private static bool IsProgramWindowContentTarget(GameObject target)
    {
        return target.GetComponentInParent<OSProgramWindow>() != null;
    }

    private static bool ShouldKeepArrowCursor(GameObject target)
    {
        if (target.GetComponentInParent<OSProgramIcon>() != null)
            return true;

        if (target.GetComponentInParent<OSProgramDragHandle>() != null)
            return true;

        if (target.GetComponentInParent<Scrollbar>() != null)
            return true;

        OSProgramWindow window = target.GetComponentInParent<OSProgramWindow>();
        return window != null && window.IsWindowControlTarget(target);
    }

    private bool IsCursorObject(GameObject target)
    {
        return cursorRoot != null && target.transform.IsChildOf(cursorRoot);
    }

    private void ApplyCursorType(OSCursorType type)
    {
        bool typeChanged = currentType != type;
        currentType = type;

        if (TryApplyHardwareCursor(type, typeChanged))
        {
            ApplyVirtualCursorRootVisibility();
            return;
        }

        if (type == OSCursorType.Busy && TryApplyBusyAnimationFrame(typeChanged))
            return;

        if (type != OSCursorType.Busy)
            busyAnimationFrameIndex = -1;

        if (cursorImage == null)
            return;

        Sprite sprite = GetSprite(type);
        if (sprite == null)
            sprite = GetSprite(OSCursorType.Arrow);

        if (sprite == null)
        {
            if (!warnedMissingFallback)
            {
                warnedMissingFallback = true;
                Debug.LogWarning($"{nameof(OSCursorController)} on {name} has no cursor sprites assigned.", this);
            }

            cursorImage.enabled = false;
            return;
        }

        cursorImage.enabled = true;
        cursorImage.sprite = sprite;
        ApplyCursorSize();
    }

    private void UpdateBusyAnimation()
    {
        if (currentType != OSCursorType.Busy)
            return;

        TryApplyBusyAnimationFrame(false);
    }

    private bool TryApplyBusyAnimationFrame(bool force)
    {
        if (cursorImage == null || !TryGetBusyAnimationFrame(out Sprite frame, out int frameIndex))
            return false;

        if (!force && busyAnimationFrameIndex == frameIndex && cursorImage.sprite == frame)
            return true;

        busyAnimationFrameIndex = frameIndex;
        cursorImage.enabled = true;
        cursorImage.sprite = frame;
        ApplyCursorSize();
        return true;
    }

    private bool TryGetBusyAnimationFrame(out Sprite frame, out int frameIndex)
    {
        frame = null;
        frameIndex = -1;

        if (busyAnimationSprites == null || busyAnimationSprites.Length == 0)
            return false;

        int frameCount = busyAnimationSprites.Length;
        int startIndex = busyAnimationFps > 0f
            ? Mathf.FloorToInt(Time.unscaledTime * busyAnimationFps) % frameCount
            : 0;

        for (int i = 0; i < frameCount; i++)
        {
            int candidateIndex = (startIndex + i) % frameCount;
            Sprite candidate = busyAnimationSprites[candidateIndex];
            if (candidate == null)
                continue;

            frame = candidate;
            frameIndex = candidateIndex;
            return true;
        }

        return false;
    }

    private void UpdatePosition()
    {
        if (targetCanvas == null || canvasRect == null || cursorRoot == null)
            return;

        Vector2 screenPosition = GetMousePosition();
        Camera eventCamera = targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : targetCanvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            screenPosition,
            eventCamera,
            out Vector2 localPoint))
        {
            return;
        }

        if (clampToCanvas)
            localPoint = ClampToCanvas(localPoint);

        Vector2 hotspot = GetDisplayHotspot(currentType);
        Vector2 anchoredPosition = localPoint - new Vector2(hotspot.x, -hotspot.y);

        if (pixelSnap)
            anchoredPosition = new Vector2(Mathf.Round(anchoredPosition.x), Mathf.Round(anchoredPosition.y));

        cursorRoot.anchoredPosition = anchoredPosition;
        hasStoredPosition = true;
    }

    private void EnsureStoredPosition()
    {
        if (cursorRoot == null || hasStoredPosition)
            return;

        cursorRoot.anchoredPosition = Vector2.zero;
        hasStoredPosition = true;
    }

    private Vector2 ClampToCanvas(Vector2 localPoint)
    {
        Rect rect = canvasRect.rect;
        return new Vector2(
            Mathf.Clamp(localPoint.x, rect.xMin, rect.xMax),
            Mathf.Clamp(localPoint.y, rect.yMin, rect.yMax));
    }

    private static Vector2 GetMousePosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
            return Mouse.current.position.ReadValue();
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.mousePosition;
#else
        return Vector2.zero;
#endif
    }

    private Sprite GetSprite(OSCursorType type)
    {
        return type switch
        {
            OSCursorType.Hand => handSprite,
            OSCursorType.Text => textSprite,
            OSCursorType.Busy => busySprite,
            OSCursorType.ResizeHorizontal => resizeHorizontalSprite,
            OSCursorType.ResizeVertical => resizeVerticalSprite,
            OSCursorType.ResizeDiagonalNWSE => resizeDiagonalNWSESprite,
            OSCursorType.ResizeDiagonalNESW => resizeDiagonalNESWSprite,
            _ => arrowSprite
        };
    }

    private Vector2 GetHotspot(OSCursorType type)
    {
        return type switch
        {
            OSCursorType.Hand => handHotspot,
            OSCursorType.Text => textHotspot,
            OSCursorType.Busy => busyHotspot,
            OSCursorType.ResizeHorizontal => resizeHorizontalHotspot,
            OSCursorType.ResizeVertical => resizeVerticalHotspot,
            OSCursorType.ResizeDiagonalNWSE => resizeDiagonalNWSEHotspot,
            OSCursorType.ResizeDiagonalNESW => resizeDiagonalNESWHotspot,
            _ => arrowHotspot
        };
    }

    private Vector2 GetDisplayHotspot(OSCursorType type)
    {
        Vector2 textureHotspot = GetHotspot(type);
        Sprite sprite = cursorImage != null && cursorImage.sprite != null
            ? cursorImage.sprite
            : GetSprite(type);
        if (sprite == null || sprite.texture == null)
            return textureHotspot;

        Rect spriteRect = sprite.rect;
        if (spriteRect.width <= 0f || spriteRect.height <= 0f)
            return textureHotspot;

        // Cursor.SetCursor uses coordinates in the complete texture, while the
        // fallback Image renders only the imported Sprite rect at cursorSize.
        float spriteTop = sprite.texture.height - spriteRect.yMax;
        Vector2 spriteHotspot = new Vector2(
            textureHotspot.x - spriteRect.xMin,
            textureHotspot.y - spriteTop);

        return new Vector2(
            spriteHotspot.x * cursorSize.x / spriteRect.width,
            spriteHotspot.y * cursorSize.y / spriteRect.height);
    }

    private void ApplyCursorSize()
    {
        if (cursorImage == null)
            return;

        RectTransform imageRect = cursorImage.rectTransform;
        if (imageRect != null)
            imageRect.sizeDelta = cursorSize;
    }

    private void EnsureReferences()
    {
        if (targetCanvas == null)
            targetCanvas = GetComponentInParent<Canvas>();

        if (targetCanvas != null && canvasRect == null)
            canvasRect = targetCanvas.GetComponent<RectTransform>();

        if (cursorRoot == null)
        {
            Transform existing = transform.Find("OSCursor");
            cursorRoot = existing as RectTransform;
        }

        if (cursorRoot == null)
            cursorRoot = CreateCursorRoot();

        if (cursorImage == null && cursorRoot != null)
            cursorImage = cursorRoot.GetComponentInChildren<Image>(true);

        if (cursorImage == null && cursorRoot != null)
            cursorImage = cursorRoot.gameObject.AddComponent<Image>();

        EnsureCursorSortingCanvas();
        ApplyCursorSize();
        SetRaycastBlocking(false);
    }

    private void EnsureCursorSortingCanvas()
    {
        if (cursorRoot == null)
            return;

        Canvas cursorCanvas = cursorRoot.GetComponent<Canvas>();
        if (cursorCanvas == null)
            cursorCanvas = cursorRoot.gameObject.AddComponent<Canvas>();

        cursorCanvas.overrideSorting = true;
        cursorCanvas.sortingLayerID = SortingLayer.NameToID(CursorSortingLayerName);
        cursorCanvas.sortingOrder = CursorSortingOrder;
    }

    private bool ShouldInteractOnEnable()
    {
        EnsureReferences();
        return targetCanvas == null || targetCanvas.renderMode != RenderMode.WorldSpace;
    }

    private bool IsStandaloneOSScene()
    {
        return gameObject.scene.IsValid()
               && string.Equals(
                   gameObject.scene.name,
                   StandaloneOSSceneName,
                   System.StringComparison.Ordinal);
    }

    private RectTransform CreateCursorRoot()
    {
        GameObject cursorObject = new GameObject("OSCursor", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        cursorObject.layer = gameObject.layer;
        cursorObject.transform.SetParent(transform, false);

        RectTransform rect = cursorObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(32f, 32f);

        cursorImage = cursorObject.GetComponent<Image>();
        return rect;
    }

    private void SetRaycastBlocking(bool block)
    {
        if (cursorImage != null)
            cursorImage.raycastTarget = block;

        CanvasGroup group = cursorRoot != null ? cursorRoot.GetComponent<CanvasGroup>() : null;
        if (cursorRoot != null && group == null)
            group = cursorRoot.gameObject.AddComponent<CanvasGroup>();

        if (group != null)
        {
            group.interactable = false;
            group.blocksRaycasts = false;
        }
    }

    private void EnforceSystemCursorHidden()
    {
        if (visible)
            ApplySystemCursorStateForVirtualCursor();
    }

    private void ApplySystemCursorStateForVirtualCursor()
    {
        if (IsCursorHiddenOverridden)
        {
            ApplyHiddenCursorOverride();
            return;
        }

        if (IsSystemCursorOverridden)
        {
            ApplySystemCursorOverride();
            return;
        }

        Cursor.lockState = UnlockedCursorLockMode;

        if (ShouldUseHardwareCursor)
        {
            Cursor.visible = true;
            if (TryApplyHardwareCursor(currentType))
                return;

            ApplyVirtualCursorRootVisibility();
        }

        Cursor.visible = !hideSystemCursorWhileShown;
    }

    private void ApplyVirtualCursorRootVisibility()
    {
        if (cursorRoot == null)
            return;

        bool shouldShow =
            visible
            && !ShouldUseHardwareCursor
            && !IsSystemCursorOverridden
            && !IsCursorHiddenOverridden;
        if (cursorRoot.gameObject.activeSelf != shouldShow)
            cursorRoot.gameObject.SetActive(shouldShow);
    }

    private bool TryApplyHardwareCursor(OSCursorType type, bool force = false)
    {
        if (!ShouldUseHardwareCursor || IsSystemCursorOverridden || IsCursorHiddenOverridden)
            return false;

        Sprite sprite = null;
        int frameIndex = -1;
        if (type == OSCursorType.Busy)
            TryGetBusyAnimationFrame(out sprite, out frameIndex);

        if (sprite == null)
            sprite = GetSprite(type) ?? GetSprite(OSCursorType.Arrow);

        Texture2D texture = sprite != null ? sprite.texture : null;
        if (texture == null || !texture.isReadable)
        {
            hardwareCursorUnavailable = true;
            hasAppliedHardwareCursor = false;

            if (!warnedMissingFallback)
            {
                warnedMissingFallback = true;
                Debug.LogWarning(
                    $"{nameof(OSCursorController)} could not use the assigned cursor texture as a hardware cursor. "
                    + "The texture must have Read/Write enabled. Falling back to the UI cursor.",
                    this);
            }

            return false;
        }

        if (!force
            && hasAppliedHardwareCursor
            && appliedHardwareCursorType == type
            && appliedHardwareCursorSprite == sprite)
        {
            return true;
        }

        Vector2 hotspot = GetHotspot(type);
        hotspot.x = Mathf.Clamp(hotspot.x, 0f, texture.width - 1f);
        hotspot.y = Mathf.Clamp(hotspot.y, 0f, texture.height - 1f);

        try
        {
            Cursor.SetCursor(texture, hotspot, CursorMode.Auto);
        }
        catch (UnityException exception)
        {
            hardwareCursorUnavailable = true;
            hasAppliedHardwareCursor = false;
            Debug.LogWarning(
                $"{nameof(OSCursorController)} failed to apply a hardware cursor and will use its UI fallback.\n{exception}",
                this);
            return false;
        }

        appliedHardwareCursorType = type;
        appliedHardwareCursorSprite = sprite;
        hasAppliedHardwareCursor = true;
        busyAnimationFrameIndex = frameIndex;
        return true;
    }

    private void InvalidateHardwareCursor()
    {
        hasAppliedHardwareCursor = false;
        appliedHardwareCursorSprite = null;
    }

    private void ResetHardwareCursor()
    {
        if (Application.platform == RuntimePlatform.WindowsPlayer)
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);

        InvalidateHardwareCursor();
    }

    private static bool IsSystemCursorOverridden => systemCursorOverrideDepth > 0;
    private static bool IsCursorHiddenOverridden => hiddenCursorOverrideDepth > 0;

    private static void ApplySystemCursorOverride()
    {
        if (Application.platform == RuntimePlatform.WindowsPlayer)
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);

        activeController?.InvalidateHardwareCursor();
        Cursor.lockState = UnlockedCursorLockMode;
        Cursor.visible = true;
    }

    private static void ApplyHiddenCursorOverride()
    {
        activeController?.InvalidateHardwareCursor();
        Cursor.lockState = UnlockedCursorLockMode;
        Cursor.visible = false;
    }
}
