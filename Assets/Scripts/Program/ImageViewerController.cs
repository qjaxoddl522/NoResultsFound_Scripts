using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ImageViewerController : MonoBehaviour
{
    [Header("View")]
    [SerializeField] private Image photoImage;
    [SerializeField] private RectTransform viewportRect;
    [SerializeField] private ImageViewerInteractor interactor;

    [Header("Controls")]
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;

    [Header("Initial Window")]
    [SerializeField, Range(0.5f, 0.95f)] private float maximumInitialScreenRatio = 0.85f;

    [Header("Navigation")]
    [SerializeField, Min(0.01f)] private float zoomStep = 0.12f;
    [SerializeField, Min(0.01f)] private float minZoomScale = 1f;
    [SerializeField, Min(0.01f)] private float maxZoomScale = 6f;
    [SerializeField, Range(0f, 1f)] private float panPaddingRatio = 0.1f;

    private readonly List<Sprite> pictures = new List<Sprite>();
    private RectTransform imageRect;
    private Vector2 viewportCenter;
    private Vector2 viewportSize;
    private Vector2 baseSize;
    private float zoomScale = 1f;
    private int currentIndex;

    private Sprite CurrentPicture => currentIndex >= 0 && currentIndex < pictures.Count
        ? pictures[currentIndex]
        : null;

    private void Awake()
    {
        CacheReferences();
        BindControls();
        AttachInteractor();
    }

    private void OnEnable()
    {
        BindControls();
    }

    private void OnDestroy()
    {
        UnbindControls();

        if (interactor == null)
            return;

        interactor.Zoomed = null;
        interactor.Dragged = null;
    }

    private void Update()
    {
        if (!IsFocusedWindow() || Keyboard.current == null)
            return;

        if (Keyboard.current.leftArrowKey.wasPressedThisFrame)
            ShowPrevious();
        else if (Keyboard.current.rightArrowKey.wasPressedThisFrame)
            ShowNext();
    }

    public void Show(
        IReadOnlyList<Sprite> sourcePictures,
        int startIndex = 0,
        Image sourceImage = null)
    {
        CacheReferences();
        BindControls();
        AttachInteractor();

        pictures.Clear();
        if (sourcePictures != null)
        {
            for (int i = 0; i < sourcePictures.Count; i++)
            {
                Sprite picture = sourcePictures[i];
                if (picture == null)
                    continue;

                pictures.Add(picture);
            }
        }

        if (pictures.Count == 0)
        {
            Debug.LogWarning("채팅 이미지 뷰어에 표시할 사진이 없습니다.", this);
            return;
        }

        currentIndex = Mathf.Clamp(startIndex, 0, pictures.Count - 1);
        baseSize = Vector2.zero;
        ConfigureDitherEffect(ResolveDitherEffect(sourceImage));
        RefreshCurrentPicture(true);
    }

    public void Show(Sprite picture, Image sourceImage = null)
    {
        CacheReferences();
        BindControls();
        AttachInteractor();

        pictures.Clear();

        if (picture == null)
        {
            Debug.LogWarning("이미지 뷰어에 표시할 사진이 없습니다.", this);
            return;
        }

        pictures.Add(picture);

        currentIndex = 0;
        baseSize = Vector2.zero;
        ConfigureDitherEffect(ResolveDitherEffect(sourceImage));
        RefreshCurrentPicture(true);
    }

    public void ZoomBy(float scrollAmount, Vector2 screenPosition)
    {
        if (imageRect == null || Mathf.Approximately(scrollAmount, 0f))
            return;

        float previousScale = zoomScale;
        zoomScale = Mathf.Clamp(
            zoomScale * Mathf.Pow(1f + zoomStep, scrollAmount),
            Mathf.Max(0.01f, minZoomScale),
            Mathf.Max(minZoomScale, maxZoomScale));

        if (Mathf.Approximately(previousScale, zoomScale))
            return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                viewportRect,
                screenPosition,
                GetEventCamera(),
                out Vector2 cursorLocal))
        {
            float ratio = zoomScale / previousScale;
            Vector2 position = imageRect.anchoredPosition;
            imageRect.anchoredPosition = cursorLocal + (position - cursorLocal) * ratio;
        }

        SetImageSize(baseSize * zoomScale);
        ClampPan();
    }

    public void PanBy(Vector2 screenDelta)
    {
        if (imageRect == null)
            return;

        imageRect.anchoredPosition += screenDelta / GetCanvasScaleFactor();
        ClampPan();
    }

    private void ShowPrevious()
    {
        if (currentIndex <= 0)
            return;

        currentIndex--;
        RefreshCurrentPicture(false);
    }

    private void ShowNext()
    {
        if (currentIndex >= pictures.Count - 1)
            return;

        currentIndex++;
        RefreshCurrentPicture(false);
    }

    private void RefreshCurrentPicture(bool fitWindowToPicture)
    {
        Sprite picture = CurrentPicture;
        if (picture == null || photoImage == null)
            return;

        photoImage.sprite = picture;
        photoImage.preserveAspect = true;
        photoImage.enabled = true;
        photoImage.raycastTarget = true;

        if (fitWindowToPicture)
            ResizeWindowToFitPicture(picture);

        ResetView();
        RefreshNavigationControls();
        RefreshWindowTitle();
    }

    private void ResizeWindowToFitPicture(Sprite picture)
    {
        if (picture == null || photoImage == null || viewportRect == null)
            return;

        OSProgramWindow window = GetComponentInParent<OSProgramWindow>(true);
        if (window == null || !window.AllowResize || window.IsMaximized)
            return;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(window.RectTransform);
        LayoutRebuilder.ForceRebuildLayoutImmediate(viewportRect);
        Canvas.ForceUpdateCanvases();

        Vector2 windowSize = window.RectTransform.rect.size;
        Vector2 currentViewportSize = viewportRect.rect.size;
        Vector2 pictureSize = ResolveNativePictureSize(picture);
        if (windowSize.x <= 1f
            || windowSize.y <= 1f
            || currentViewportSize.x <= 1f
            || currentViewportSize.y <= 1f
            || pictureSize.x <= 1f
            || pictureSize.y <= 1f)
        {
            return;
        }

        Vector2 windowChromeSize = new Vector2(
            Mathf.Max(0f, windowSize.x - currentViewportSize.x),
            Mathf.Max(0f, windowSize.y - currentViewportSize.y));
        Vector2 fittedPictureSize = pictureSize;

        RectTransform parentRect = window.RectTransform.parent as RectTransform;
        if (parentRect != null)
        {
            float safeMaximumRatio = Mathf.Clamp(maximumInitialScreenRatio, 0.5f, 0.95f);
            Vector2 maximumWindowSize = parentRect.rect.size * safeMaximumRatio;
            Vector2 availablePictureSize = new Vector2(
                Mathf.Max(1f, maximumWindowSize.x - windowChromeSize.x),
                Mathf.Max(1f, maximumWindowSize.y - windowChromeSize.y));
            float scale = Mathf.Min(
                1f,
                availablePictureSize.x / pictureSize.x,
                availablePictureSize.y / pictureSize.y);
            fittedPictureSize = pictureSize * Mathf.Max(0.0001f, scale);
        }

        window.ResizeToSize(fittedPictureSize + windowChromeSize);
        Canvas.ForceUpdateCanvases();

        if (parentRect != null)
            CenterWindowInParent(window.RectTransform, parentRect);
    }

    private static void CenterWindowInParent(RectTransform windowRect, RectTransform parentRect)
    {
        if (windowRect == null || parentRect == null)
            return;

        Rect parentBounds = parentRect.rect;
        Vector2 windowSize = windowRect.rect.size;
        Vector2 centeredPivotPosition = parentBounds.center + new Vector2(
            (windowRect.pivot.x - 0.5f) * windowSize.x,
            (windowRect.pivot.y - 0.5f) * windowSize.y);
        Vector2 anchorReference = new Vector2(
            parentBounds.xMin + parentBounds.width * Mathf.Lerp(
                windowRect.anchorMin.x,
                windowRect.anchorMax.x,
                windowRect.pivot.x),
            parentBounds.yMin + parentBounds.height * Mathf.Lerp(
                windowRect.anchorMin.y,
                windowRect.anchorMax.y,
                windowRect.pivot.y));

        windowRect.anchoredPosition = centeredPivotPosition - anchorReference;
    }

    private Vector2 ResolveNativePictureSize(Sprite picture)
    {
        Vector2 preferredSize = new Vector2(photoImage.preferredWidth, photoImage.preferredHeight);
        if (preferredSize.x > 1f && preferredSize.y > 1f)
            return preferredSize;

        return picture != null ? picture.rect.size : Vector2.zero;
    }

    private void ResetView()
    {
        if (photoImage == null || photoImage.sprite == null)
            return;

        Canvas.ForceUpdateCanvases();
        CacheReferences();
        CacheViewportFrame();

        imageRect.anchorMin = new Vector2(0.5f, 0.5f);
        imageRect.anchorMax = new Vector2(0.5f, 0.5f);
        imageRect.pivot = new Vector2(0.5f, 0.5f);
        imageRect.anchoredPosition = viewportCenter;

        zoomScale = 1f;
        if (baseSize.x <= 1f || baseSize.y <= 1f)
            baseSize = viewportSize;

        SetImageSize(baseSize);
        ClampPan();
    }

    private void CacheViewportFrame()
    {
        if (imageRect == null)
            return;

        viewportCenter = Vector2.zero;
        viewportSize = viewportRect != null ? viewportRect.rect.size : Vector2.zero;
        if (viewportSize.x <= 1f || viewportSize.y <= 1f)
            viewportSize = new Vector2(640f, 420f);
    }

    private void SetImageSize(Vector2 size)
    {
        if (imageRect == null)
            return;

        imageRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
        imageRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
    }

    private void ClampPan()
    {
        if (imageRect == null)
            return;

        Vector2 imageSize = imageRect.rect.size;
        float padding = Mathf.Clamp01(panPaddingRatio);
        float maxX = Mathf.Max(0f, (imageSize.x - viewportSize.x) * 0.5f) + imageSize.x * padding;
        float maxY = Mathf.Max(0f, (imageSize.y - viewportSize.y) * 0.5f) + imageSize.y * padding;

        Vector2 offset = imageRect.anchoredPosition - viewportCenter;
        offset.x = Mathf.Clamp(offset.x, -maxX, maxX);
        offset.y = Mathf.Clamp(offset.y, -maxY, maxY);
        imageRect.anchoredPosition = viewportCenter + offset;
    }

    private void RefreshNavigationControls()
    {
        bool hasMultiplePictures = pictures.Count > 1;

        if (previousButton != null)
        {
            previousButton.gameObject.SetActive(hasMultiplePictures);
            previousButton.interactable = currentIndex > 0;
        }

        if (nextButton != null)
        {
            nextButton.gameObject.SetActive(hasMultiplePictures);
            nextButton.interactable = currentIndex < pictures.Count - 1;
        }

    }
    private void RefreshWindowTitle()
    {
        OSProgramWindow window = GetComponentInParent<OSProgramWindow>(true);
        if (window == null)
            return;

        window.ClearStateTextOverride();
    }

    private bool IsFocusedWindow()
    {
        OSProgramWindow window = GetComponentInParent<OSProgramWindow>(true);
        OSProgramManager manager = FindFirstObjectByType<OSProgramManager>();
        return window == null || manager == null || manager.FocusedWindow == window;
    }

    private void CacheReferences()
    {
        if (photoImage == null)
        {
            Transform photo = FindChildByName(transform, "PhotoImage");
            photoImage = photo != null ? photo.GetComponent<Image>() : null;
        }

        if (imageRect == null && photoImage != null)
            imageRect = photoImage.rectTransform;

        if (viewportRect == null && imageRect != null)
            viewportRect = imageRect.parent as RectTransform;

    }

    private void AttachInteractor()
    {
        if (photoImage == null)
            return;

        if (interactor == null)
            interactor = photoImage.GetComponent<ImageViewerInteractor>();
        if (interactor == null)
        {
            Debug.LogWarning("PhotoImage에 ImageViewerInteractor가 연결되지 않았습니다.", this);
            return;
        }

        interactor.Zoomed = ZoomBy;
        interactor.Dragged = PanBy;
    }

    private static VolFxUIDitherEffect ResolveDitherEffect(Image sourceImage)
    {
        if (sourceImage == null)
            return null;

        VolFxUIDitherEffect effect = sourceImage.GetComponent<VolFxUIDitherEffect>();
        return effect != null && effect.isActiveAndEnabled ? effect : null;
    }

    private void ConfigureDitherEffect(VolFxUIDitherEffect sourceEffect)
    {
        if (photoImage == null)
            return;

        VolFxUIDitherEffect targetEffect =
            photoImage.GetComponent<VolFxUIDitherEffect>();

        if (sourceEffect == null)
        {
            if (targetEffect != null)
                targetEffect.enabled = false;
            return;
        }

        if (targetEffect == null)
            targetEffect = photoImage.gameObject.AddComponent<VolFxUIDitherEffect>();

        targetEffect.enabled = false;
        targetEffect.CopySettingsFrom(sourceEffect);
        targetEffect.enabled = true;
    }

    private void BindControls()
    {
        if (previousButton != null)
        {
            previousButton.onClick.RemoveListener(ShowPrevious);
            previousButton.onClick.AddListener(ShowPrevious);
        }

        if (nextButton != null)
        {
            nextButton.onClick.RemoveListener(ShowNext);
            nextButton.onClick.AddListener(ShowNext);
        }

    }

    private void UnbindControls()
    {
        if (previousButton != null)
            previousButton.onClick.RemoveListener(ShowPrevious);

        if (nextButton != null)
            nextButton.onClick.RemoveListener(ShowNext);

    }

    private Camera GetEventCamera()
    {
        Canvas canvas = viewportRect != null ? viewportRect.GetComponentInParent<Canvas>() : null;
        return canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    private float GetCanvasScaleFactor()
    {
        Canvas canvas = viewportRect != null ? viewportRect.GetComponentInParent<Canvas>() : null;
        return canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
    }

    public static string BuildSourceId(Sprite picture)
    {
        if (picture == null)
            return string.Empty;

        string textureName = picture.texture != null ? picture.texture.name : "texture";
        Rect rect = picture.rect;
        return $"chat-image:{textureName}:{picture.name}:{Mathf.RoundToInt(rect.x)}:{Mathf.RoundToInt(rect.y)}:{Mathf.RoundToInt(rect.width)}:{Mathf.RoundToInt(rect.height)}";
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildByName(root.GetChild(i), childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
