using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 사진을 프로그램 창 위 오버레이로 확대해 보여주는 공용 뷰어.
// ProgramWeb / ProgramOfficial 등이 각자 인스턴스를 두고 공유한다(같은 창 안에서는 재사용).
// 추후 스크랩 버튼 등 사진 관련 기능을 여기 한 곳에 추가한다.
public class ImageViewer : MonoBehaviour
{
    private const string SaveLabel = "\uC800\uC7A5\uD558\uAE30";
    private const string SavedLabel = "\uC800\uC7A5\uB428";
    private const string SavedMessage = "\uC0AC\uC9C4\uC744 \uC800\uC7A5\uD588\uC2B5\uB2C8\uB2E4.";

    [Tooltip("확대 오버레이 UI 프리팹. 지정하면 이걸 인스턴스화해서 사용(인스펙터에서 직접 수정 가능), 비우면 코드로 자동 생성")]
    [SerializeField] private ImageViewerOverlay overlayPrefab;
    [SerializeField] private RectTransform overlayParent;
    [Tooltip("켜면 확대 뷰어에 갤러리 저장 버튼을 표시한다. 갤러리 프로그램 안의 뷰어에서는 꺼둔다.")]
    [SerializeField] private bool canSaveToGallery = true;

    // 표시 동작 파라미터(스크립트에서 직접 조정).
    private const float ZoomAreaFraction = 0.82f;   // 확대 사진이 창에서 차지하는 최대 비율
    private const float OverlayAlpha = 0.65f;        // 배경 어둡기(최종 불투명도)
    private const float AnimationSeconds = 0.22f;    // 줌인/줌아웃 시간(초)
    private const float ZoomStep = 0.12f;            // 스크롤 한 칸당 확대 비율
    private const float MinZoomScale = 1f;           // 최소(맞춤 크기)
    private const float MaxZoomScale = 6f;           // 최대 확대
    private const float DefaultPanPaddingRatio = 0.1f;

    private readonly List<ScrollRect> frozenScrolls = new List<ScrollRect>();

    private GameObject overlayObject;
    private RectTransform overlayRoot;
    private Image overlayBackground;
    private Image zoomImage;
    private RectTransform zoomImageRect;
    private VolFxUIDitherEffect zoomDitherEffect;
    private Button[] closeButtons;
    private Button saveButton;
    private Coroutine animationCoroutine;
    private RectTransform returnRect;
    private Vector2 returnSize;
    private Vector2 baseSize;
    private Sprite currentSprite;
    private float zoomScale = 1f;
    private float panPaddingRatio = DefaultPanPaddingRatio;
    private bool currentCanSaveToGallery;
    private bool currentIsSavedPhotoSource;
    private string currentSavedPhotoSourceId = string.Empty;
    private string defaultSaveButtonLabel = SaveLabel;
    private bool isShowing;
    private bool isAnimating;
    private RectTransform externalContent;
    private Transform externalContentParent;
    private int externalContentSiblingIndex;
    private Vector2 externalContentAnchorMin;
    private Vector2 externalContentAnchorMax;
    private Vector2 externalContentPivot;
    private Vector2 externalContentAnchoredPosition;
    private Vector2 externalContentSizeDelta;
    private Vector3 externalContentLocalScale;
    private Quaternion externalContentLocalRotation;
    private Action externalContentClosed;

    public bool IsShowing => isShowing;
    public bool CanSaveToGallery
    {
        get => canSaveToGallery;
        set
        {
            canSaveToGallery = value;
            RefreshSaveButton();
        }
    }

    // 호출하는 컴포넌트가 속한 프로그램 창에서 ImageViewer를 찾고, 없으면 창 루트에 새로 만든다.
    public static ImageViewer Resolve(Component context)
    {
        if (context == null)
            return null;

        ImageViewer existing = context.GetComponentInParent<ImageViewer>(true);
        if (existing != null)
            return existing;

        OSProgramWindow window = context.GetComponentInParent<OSProgramWindow>(true);
        GameObject host = window != null ? window.gameObject : context.gameObject;
        return host.AddComponent<ImageViewer>();
    }

    private void OnDisable()
    {
        if (externalContent != null)
            CloseExternalContent(true);

        RestoreScrolls();
        ClearOverlay();
    }

    private void Update()
    {
        if (isShowing
            && !isAnimating
            && Keyboard.current != null
            && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            GameplayModalEscapeGate.Consume();
            Hide();
        }
    }

    public void Show(Image source)
    {
        if (source == null || source.sprite == null)
            return;

        Show(
            source.sprite,
            source.rectTransform,
            source.color,
            source.material,
            source.type,
            canSaveToGallery,
            sourceDitherEffect: ResolveSourceDitherEffect(source));
    }

    public void Show(Sprite sprite, Image sourceForRect)
    {
        if (sprite == null)
            return;

        RectTransform sourceRect = sourceForRect != null ? sourceForRect.rectTransform : null;
        Color color = sourceForRect != null ? sourceForRect.color : Color.white;
        Show(
            sprite,
            sourceRect,
            color,
            null,
            Image.Type.Simple,
            canSaveToGallery,
            sourceDitherEffect: ResolveSourceDitherEffect(sourceForRect));
    }

    public void ShowWithoutGallerySave(Sprite sprite, Image sourceForRect)
    {
        ShowWithoutGallerySave(sprite, sourceForRect, false);
    }

    public void ShowWithoutGallerySave(Sprite sprite, Image sourceForRect, bool openInstantly)
    {
        if (sprite == null)
            return;

        RectTransform sourceRect = sourceForRect != null ? sourceForRect.rectTransform : null;
        Color color = sourceForRect != null ? sourceForRect.color : Color.white;
        Material material = sourceForRect != null ? sourceForRect.material : null;
        Image.Type imageType = sourceForRect != null ? sourceForRect.type : Image.Type.Simple;
        Show(
            sprite,
            sourceRect,
            color,
            material,
            imageType,
            false,
            null,
            openInstantly,
            ResolveSourceDitherEffect(sourceForRect));
    }

    public void ShowSavedPhotoSource(Sprite sprite, Image sourceForRect, string sourceId)
    {
        ShowSavedPhotoSource(sprite, sourceForRect, sourceId, false);
    }

    public void ShowSavedPhotoSource(Sprite sprite, Image sourceForRect, string sourceId, bool openInstantly)
    {
        if (sprite == null)
            return;

        string normalizedSourceId = NormalizeSourceId(sourceId);
        if (string.IsNullOrEmpty(normalizedSourceId))
        {
            ShowWithoutGallerySave(sprite, sourceForRect, openInstantly);
            return;
        }

        SavedPhotoRuntime.RegisterSource(normalizedSourceId, sprite);

        RectTransform sourceRect = sourceForRect != null ? sourceForRect.rectTransform : null;
        Color color = sourceForRect != null ? sourceForRect.color : Color.white;
        Material material = sourceForRect != null ? sourceForRect.material : null;
        Image.Type imageType = sourceForRect != null ? sourceForRect.type : Image.Type.Simple;
        Show(
            sprite,
            sourceRect,
            color,
            material,
            imageType,
            false,
            normalizedSourceId,
            openInstantly,
            ResolveSourceDitherEffect(sourceForRect));
    }

    public void Show(Sprite sprite, RectTransform sourceRect, Color color, Material material, Image.Type imageType)
    {
        Show(sprite, sourceRect, color, material, imageType, canSaveToGallery);
    }

    private void Show(
        Sprite sprite,
        RectTransform sourceRect,
        Color color,
        Material material,
        Image.Type imageType,
        bool allowGallerySave,
        string savedPhotoSourceId = null,
        bool openInstantly = false,
        VolFxUIDitherEffect sourceDitherEffect = null)
    {
        if (sprite == null || isAnimating || isShowing)
            return;

        EnsureOverlay();

        if (overlayRoot == null || zoomImage == null || zoomImageRect == null || overlayBackground == null)
        {
            Debug.LogWarning("ImageViewer 오버레이 구성이 올바르지 않습니다(프리팹의 Backdrop/ZoomImage 참조 확인).", this);
            return;
        }

        FreezeScrolls();
        ClearSelectedObject();

        zoomImage.gameObject.SetActive(true);

        Vector2 targetSize = CalculateTargetSize(sprite);
        baseSize = targetSize;
        zoomScale = 1f;
        Vector2 targetPosition = Vector2.zero;
        Vector2 startPosition;
        Vector2 startSize;

        if (sourceRect != null)
        {
            Bounds startBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(overlayRoot, sourceRect);
            startPosition = startBounds.center;
            startSize = startBounds.size;
        }
        else
        {
            startPosition = targetPosition;
            startSize = targetSize * 0.9f;
        }

        returnRect = sourceRect;
        returnSize = startSize;
        currentSprite = sprite;
        currentCanSaveToGallery = allowGallerySave;
        currentSavedPhotoSourceId = NormalizeSourceId(savedPhotoSourceId);
        currentIsSavedPhotoSource = !string.IsNullOrEmpty(currentSavedPhotoSourceId);

        overlayBackground.color = new Color(0f, 0f, 0f, 0f);
        zoomImage.sprite = sprite;
        zoomImage.color = color;
        zoomImage.material = material;
        zoomImage.type = imageType;
        zoomImage.preserveAspect = true;
        ConfigureZoomDitherEffect(sourceDitherEffect);
        zoomImageRect.anchoredPosition = startPosition;
        SetRectSize(zoomImageRect, startSize);
        overlayRoot.gameObject.SetActive(true);
        overlayRoot.SetAsLastSibling();
        SetOverlayButtonsVisible(true);
        RefreshSaveButton();

        if (openInstantly)
        {
            zoomImageRect.anchoredPosition = targetPosition;
            SetRectSize(zoomImageRect, targetSize);
            overlayBackground.color = new Color(0f, 0f, 0f, OverlayAlpha);
            isShowing = true;
            isAnimating = false;
            animationCoroutine = null;
            return;
        }

        animationCoroutine = StartCoroutine(Animate(startPosition, targetPosition, startSize, targetSize, 0f, OverlayAlpha, true));
    }

    public bool ShowExternal(RectTransform content, float aspectRatio, Action onClosed = null)
    {
        if (content == null || isShowing || isAnimating)
            return false;

        EnsureOverlay();
        if (overlayRoot == null || overlayBackground == null)
            return false;

        FreezeScrolls();
        ClearSelectedObject();

        externalContent = content;
        externalContentParent = content.parent;
        externalContentSiblingIndex = content.GetSiblingIndex();
        externalContentAnchorMin = content.anchorMin;
        externalContentAnchorMax = content.anchorMax;
        externalContentPivot = content.pivot;
        externalContentAnchoredPosition = content.anchoredPosition;
        externalContentSizeDelta = content.sizeDelta;
        externalContentLocalScale = content.localScale;
        externalContentLocalRotation = content.localRotation;
        externalContentClosed = onClosed;

        ConfigureZoomDitherEffect(null);
        if (zoomImage != null)
            zoomImage.gameObject.SetActive(false);

        currentSprite = null;
        currentCanSaveToGallery = false;
        currentIsSavedPhotoSource = false;
        currentSavedPhotoSourceId = string.Empty;

        overlayBackground.color = new Color(0f, 0f, 0f, OverlayAlpha);
        overlayRoot.gameObject.SetActive(true);
        overlayRoot.SetAsLastSibling();
        SetOverlayButtonsVisible(true);

        content.SetParent(overlayRoot, false);
        content.SetSiblingIndex(Mathf.Min(1, overlayRoot.childCount - 1));
        content.anchorMin = new Vector2(0.5f, 0.5f);
        content.anchorMax = new Vector2(0.5f, 0.5f);
        content.pivot = new Vector2(0.5f, 0.5f);
        content.anchoredPosition = new Vector2(0f, 16f);
        content.localScale = Vector3.one;
        content.localRotation = Quaternion.identity;
        SetRectSize(content, CalculateExternalTargetSize(aspectRatio));

        isShowing = true;
        isAnimating = false;
        animationCoroutine = null;
        return true;
    }

    public bool IsShowingExternal(RectTransform content)
    {
        return content != null && externalContent == content && isShowing;
    }

    public void HideExternal(RectTransform content)
    {
        if (content != null && externalContent == content)
            Hide();
    }

    public void Hide()
    {
        if (!isShowing || isAnimating)
            return;

        if (externalContent != null)
        {
            CloseExternalContent(true);
            return;
        }

        if (zoomImage == null)
            return;

        SetOverlayButtonsVisible(false);

        Vector2 startPosition = zoomImageRect.anchoredPosition;
        Vector2 startSize = zoomImageRect.rect.size;
        Vector2 endPosition;
        Vector2 endSize;

        if (returnRect != null)
        {
            Bounds endBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(overlayRoot, returnRect);
            endPosition = endBounds.center;
            endSize = endBounds.size;
        }
        else
        {
            endPosition = startPosition;
            endSize = returnSize;
        }

        animationCoroutine = StartCoroutine(Animate(startPosition, endPosition, startSize, endSize, OverlayAlpha, 0f, false));
    }

    private IEnumerator Animate(
        Vector2 fromPosition,
        Vector2 toPosition,
        Vector2 fromSize,
        Vector2 toSize,
        float fromAlpha,
        float toAlpha,
        bool showAfterAnimation)
    {
        isAnimating = true;

        float duration = Mathf.Max(0.01f, AnimationSeconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            zoomImageRect.anchoredPosition = Vector2.Lerp(fromPosition, toPosition, eased);
            SetRectSize(zoomImageRect, Vector2.Lerp(fromSize, toSize, eased));
            overlayBackground.color = new Color(0f, 0f, 0f, Mathf.Lerp(fromAlpha, toAlpha, eased));
            yield return null;
        }

        zoomImageRect.anchoredPosition = toPosition;
        SetRectSize(zoomImageRect, toSize);
        overlayBackground.color = new Color(0f, 0f, 0f, toAlpha);

        isShowing = showAfterAnimation;
        isAnimating = false;
        animationCoroutine = null;

        if (!showAfterAnimation)
        {
            if (overlayRoot != null)
                overlayRoot.gameObject.SetActive(false);

            currentSprite = null;
            currentCanSaveToGallery = false;
            currentIsSavedPhotoSource = false;
            currentSavedPhotoSourceId = string.Empty;
            RefreshSaveButton();
            RestoreScrolls();
        }
    }

    private Vector2 CalculateTargetSize(Sprite sprite)
    {
        Rect viewportRect = overlayRoot.rect;
        float maxWidth = viewportRect.width * Mathf.Clamp01(ZoomAreaFraction);
        float maxHeight = viewportRect.height * Mathf.Clamp01(ZoomAreaFraction);
        Rect spriteRect = sprite.rect;

        if (spriteRect.width <= 0f || spriteRect.height <= 0f || maxWidth <= 0f || maxHeight <= 0f)
            return Vector2.zero;

        float scale = Mathf.Min(maxWidth / spriteRect.width, maxHeight / spriteRect.height);
        return new Vector2(spriteRect.width * scale, spriteRect.height * scale);
    }

    private Vector2 CalculateExternalTargetSize(float aspectRatio)
    {
        Rect viewportRect = overlayRoot.rect;
        float maxWidth = viewportRect.width * Mathf.Clamp01(ZoomAreaFraction);
        float maxHeight = viewportRect.height * 0.72f;
        float safeAspectRatio = aspectRatio > 0.01f ? aspectRatio : 16f / 9f;
        float width = maxWidth;
        float height = width / safeAspectRatio;
        if (height > maxHeight)
        {
            height = maxHeight;
            width = height * safeAspectRatio;
        }

        return new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, height));
    }

    private void CloseExternalContent(bool invokeCallback)
    {
        RectTransform content = externalContent;
        Action closed = externalContentClosed;

        externalContent = null;
        externalContentClosed = null;
        if (content != null)
        {
            content.SetParent(externalContentParent, false);
            if (externalContentParent != null)
                content.SetSiblingIndex(Mathf.Clamp(externalContentSiblingIndex, 0, externalContentParent.childCount - 1));
            content.anchorMin = externalContentAnchorMin;
            content.anchorMax = externalContentAnchorMax;
            content.pivot = externalContentPivot;
            content.anchoredPosition = externalContentAnchoredPosition;
            content.sizeDelta = externalContentSizeDelta;
            content.localScale = externalContentLocalScale;
            content.localRotation = externalContentLocalRotation;
        }

        externalContentParent = null;
        if (zoomImage != null)
            zoomImage.gameObject.SetActive(true);
        if (overlayRoot != null)
            overlayRoot.gameObject.SetActive(false);
        if (overlayBackground != null)
            overlayBackground.color = Color.clear;

        currentSprite = null;
        currentCanSaveToGallery = false;
        currentIsSavedPhotoSource = false;
        currentSavedPhotoSourceId = string.Empty;
        isShowing = false;
        isAnimating = false;
        animationCoroutine = null;
        RestoreScrolls();

        if (invokeCallback)
            closed?.Invoke();
    }

    private void EnsureOverlay()
    {
        if (overlayRoot != null)
        {
            overlayRoot.SetAsLastSibling();
            return;
        }

        RectTransform parent = ResolveOverlayParent();
        if (parent == null)
            return;

        if (overlayPrefab != null)
            BuildOverlayFromPrefab(parent);
        else
            BuildRuntimeOverlay(parent);

        if (overlayRoot != null)
        {
            AttachInputBlocker(overlayRoot);
            AttachInteractor(zoomImage);
            AttachInteractor(overlayBackground);
            overlayRoot.gameObject.SetActive(false);
        }
    }

    private void AttachInputBlocker(RectTransform target)
    {
        if (target == null)
            return;

        if (target.GetComponent<OverlayInputBlocker>() == null)
            target.gameObject.AddComponent<OverlayInputBlocker>();
    }

    private void AttachInteractor(Graphic graphic)
    {
        if (graphic == null)
            return;

        graphic.raycastTarget = true;

        ImageViewerInteractor interactor = graphic.GetComponent<ImageViewerInteractor>();
        if (interactor == null)
            interactor = graphic.gameObject.AddComponent<ImageViewerInteractor>();

        interactor.Zoomed = ZoomBy;
        interactor.Dragged = PanBy;
    }

    // 스크롤로 확대/축소(커서 아래 지점 유지).
    public void ZoomBy(float scrollAmount, Vector2 screenPosition)
    {
        if (!isShowing || isAnimating || zoomImageRect == null || Mathf.Approximately(scrollAmount, 0f))
            return;

        float previousScale = zoomScale;
        // 지수형이라 확대/축소 속도가 정확히 대칭(한 번 확대 후 한 번 축소하면 원래 배율).
        zoomScale = Mathf.Clamp(zoomScale * Mathf.Pow(1f + ZoomStep, scrollAmount), MinZoomScale, MaxZoomScale);

        if (Mathf.Approximately(zoomScale, previousScale))
            return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(overlayRoot, screenPosition, GetEventCamera(), out Vector2 cursorLocal))
        {
            float ratio = zoomScale / previousScale;
            Vector2 position = zoomImageRect.anchoredPosition;
            zoomImageRect.anchoredPosition = cursorLocal + (position - cursorLocal) * ratio;
        }

        SetRectSize(zoomImageRect, baseSize * zoomScale);
        ClampPan();
    }

    // 좌클릭 드래그로 이미지 이동.
    public void PanBy(Vector2 screenDelta)
    {
        if (!isShowing || isAnimating || zoomImageRect == null)
            return;

        zoomImageRect.anchoredPosition += screenDelta / GetCanvasScaleFactor();
        ClampPan();
    }

    // 이미지가 창(뷰포트) 밖으로 빠지지 않도록 이동 범위를 제한한다.
    // 이미지가 뷰포트보다 크면 그 차이만큼만 이동 가능, 작으면 중앙에 고정.
    private void ClampPan()
    {
        if (zoomImageRect == null || overlayRoot == null)
            return;

        Vector2 viewport = overlayRoot.rect.size;
        Vector2 image = zoomImageRect.rect.size;

        // 여유는 사진 크기에 비례(줌인할수록 더 많이 허용).
        float maxX = Mathf.Max(0f, (image.x - viewport.x) * 0.5f) + image.x * panPaddingRatio;
        float maxY = Mathf.Max(0f, (image.y - viewport.y) * 0.5f) + image.y * panPaddingRatio;

        Vector2 position = zoomImageRect.anchoredPosition;
        position.x = Mathf.Clamp(position.x, -maxX, maxX);
        position.y = Mathf.Clamp(position.y, -maxY, maxY);
        zoomImageRect.anchoredPosition = position;
    }

    private Camera GetEventCamera()
    {
        Canvas canvas = overlayRoot != null ? overlayRoot.GetComponentInParent<Canvas>() : null;

        if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return canvas.worldCamera;
    }

    private float GetCanvasScaleFactor()
    {
        Canvas canvas = overlayRoot != null ? overlayRoot.GetComponentInParent<Canvas>() : null;
        return canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
    }

    private void BuildOverlayFromPrefab(RectTransform parent)
    {
        ImageViewerOverlay instance = Instantiate(overlayPrefab, parent);
        instance.transform.SetAsLastSibling();

        overlayObject = instance.gameObject;
        overlayRoot = instance.ResolveRoot();
        if (overlayRoot != null)
            StretchToParent(overlayRoot);

        overlayBackground = instance.Backdrop;
        zoomImage = instance.ZoomImage;
        zoomImageRect = zoomImage != null ? zoomImage.rectTransform : null;
        zoomDitherEffect = zoomImage != null
            ? zoomImage.GetComponent<VolFxUIDitherEffect>()
            : null;
        panPaddingRatio = instance.PanPaddingRatio;
        closeButtons = instance.CloseButtons;
        saveButton = instance.SaveButton;
        defaultSaveButtonLabel = GetButtonLabel(saveButton);
        if (string.IsNullOrEmpty(defaultSaveButtonLabel))
            defaultSaveButtonLabel = SaveLabel;

        WireCloseButtons(closeButtons);
        WireSaveButton();
    }

    private void BuildRuntimeOverlay(RectTransform parent)
    {
        GameObject rootObject = new GameObject(
            "ImageViewerOverlay",
            typeof(RectTransform));
        rootObject.layer = parent.gameObject.layer;
        rootObject.transform.SetParent(parent, false);

        overlayObject = rootObject;
        overlayRoot = rootObject.GetComponent<RectTransform>();
        StretchToParent(overlayRoot);

        GameObject backdropObject = new GameObject(
            "Backdrop",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        backdropObject.layer = rootObject.layer;
        backdropObject.transform.SetParent(rootObject.transform, false);

        RectTransform backdropRect = backdropObject.GetComponent<RectTransform>();
        StretchToParent(backdropRect);
        overlayBackground = backdropObject.GetComponent<Image>();
        overlayBackground.color = Color.clear;

        Button backdropButton = backdropObject.GetComponent<Button>();
        backdropButton.targetGraphic = overlayBackground;
        backdropButton.transition = Selectable.Transition.None;

        GameObject imageObject = new GameObject(
            "ZoomImage",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        imageObject.layer = rootObject.layer;
        imageObject.transform.SetParent(rootObject.transform, false);

        zoomImage = imageObject.GetComponent<Image>();
        zoomImage.color = Color.white;
        zoomImage.preserveAspect = true;
        zoomDitherEffect = null;
        zoomImageRect = imageObject.GetComponent<RectTransform>();
        zoomImageRect.anchorMin = new Vector2(0.5f, 0.5f);
        zoomImageRect.anchorMax = new Vector2(0.5f, 0.5f);
        zoomImageRect.pivot = new Vector2(0.5f, 0.5f);
        zoomImageRect.anchoredPosition = Vector2.zero;

        Button imageButton = imageObject.GetComponent<Button>();
        imageButton.targetGraphic = zoomImage;
        imageButton.transition = Selectable.Transition.None;

        closeButtons = new[] { backdropButton, imageButton };
        saveButton = null;
        defaultSaveButtonLabel = SaveLabel;
        WireCloseButtons(closeButtons);
    }

    private void WireCloseButtons(Button[] buttons)
    {
        if (buttons == null)
            return;

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null)
                continue;

            buttons[i].onClick.RemoveListener(Hide);
            buttons[i].onClick.AddListener(Hide);
        }
    }

    private void WireSaveButton()
    {
        if (saveButton == null)
            return;

        saveButton.onClick.RemoveListener(SaveCurrentImageToGallery);
        saveButton.onClick.RemoveListener(HandleSaveButtonClicked);
        saveButton.onClick.AddListener(HandleSaveButtonClicked);
        RefreshSaveButton();
    }

    private void HandleSaveButtonClicked()
    {
        if (currentIsSavedPhotoSource)
        {
            RequestSaveCurrentPhoto();
            return;
        }

        SaveCurrentImageToGallery();
    }

    private void SaveCurrentImageToGallery()
    {
        if (!canSaveToGallery || currentSprite == null)
            return;

        ProgramGalleryController.SaveImage(currentSprite);
        RefreshSaveButton();
    }

    private void RequestSaveCurrentPhoto()
    {
        if (!currentIsSavedPhotoSource
            || string.IsNullOrEmpty(currentSavedPhotoSourceId)
            || currentSprite == null
            || SavedPhotoRuntime.ContainsSource(currentSavedPhotoSourceId))
        {
            RefreshSaveButton();
            return;
        }

        SavedPhotoRuntime.RegisterSource(currentSavedPhotoSourceId, currentSprite);
        bool saved = SavedPhotoRuntime.SaveAsDownload(currentSavedPhotoSourceId, out _);
        RefreshSaveButton();

        if (saved && AlertManager.Instance != null)
            AlertManager.Instance.ShowAlert(OSFileIconCatalog.ResolveDefaultPhotoIcon(), SavedMessage);
    }

    private void RefreshSaveButton()
    {
        if (saveButton == null)
            return;

        bool overlayActive = overlayRoot != null && overlayRoot.gameObject.activeSelf;
        bool visible = overlayActive
            && currentSprite != null
            && (currentIsSavedPhotoSource || currentCanSaveToGallery);
        saveButton.gameObject.SetActive(visible);

        if (!visible)
            return;

        if (currentIsSavedPhotoSource)
        {
            bool alreadySaved = SavedPhotoRuntime.ContainsSource(currentSavedPhotoSourceId);
            SetButtonLabel(saveButton, alreadySaved ? SavedLabel : SaveLabel);
            saveButton.interactable = !alreadySaved;
            return;
        }

        SetButtonLabel(saveButton, defaultSaveButtonLabel);
        saveButton.interactable = !ProgramGalleryController.ContainsSavedImage(currentSprite);
    }

    private void SetOverlayButtonsVisible(bool visible)
    {
        if (closeButtons != null)
        {
            for (int i = 0; i < closeButtons.Length; i++)
            {
                if (closeButtons[i] == null)
                    continue;

                closeButtons[i].gameObject.SetActive(visible);
                closeButtons[i].interactable = visible;
            }
        }

        if (!visible)
        {
            if (saveButton != null)
                saveButton.gameObject.SetActive(false);

            return;
        }

        RefreshSaveButton();
    }

    private static string GetButtonLabel(Button button)
    {
        if (button == null)
            return string.Empty;

        TMP_Text tmpText = button.GetComponentInChildren<TMP_Text>(true);
        if (tmpText != null)
            return tmpText.text;

        UnityEngine.UI.Text legacyText = button.GetComponentInChildren<UnityEngine.UI.Text>(true);
        return legacyText != null ? legacyText.text : string.Empty;
    }

    private static void SetButtonLabel(Button button, string label)
    {
        if (button == null)
            return;

        TMP_Text tmpText = button.GetComponentInChildren<TMP_Text>(true);
        if (tmpText != null)
        {
            tmpText.text = label ?? string.Empty;
            return;
        }

        UnityEngine.UI.Text legacyText = button.GetComponentInChildren<UnityEngine.UI.Text>(true);
        if (legacyText != null)
            legacyText.text = label ?? string.Empty;
    }

    private static string NormalizeSourceId(string sourceId)
    {
        return string.IsNullOrWhiteSpace(sourceId) ? string.Empty : sourceId.Trim();
    }

    private RectTransform ResolveOverlayParent()
    {
        if (overlayParent != null)
            return overlayParent;

        OSProgramWindow window = GetComponentInParent<OSProgramWindow>(true);
        if (window != null && window.transform is RectTransform windowRect)
            return windowRect;

        return transform as RectTransform;
    }

    private void ClearOverlay()
    {
        if (animationCoroutine != null)
        {
            StopCoroutine(animationCoroutine);
            animationCoroutine = null;
        }

        if (overlayObject != null)
            Destroy(overlayObject);

        overlayObject = null;
        overlayRoot = null;
        overlayBackground = null;
        zoomImage = null;
        zoomImageRect = null;
        zoomDitherEffect = null;
        closeButtons = null;
        saveButton = null;
        returnRect = null;
        currentSprite = null;
        currentCanSaveToGallery = false;
        currentIsSavedPhotoSource = false;
        currentSavedPhotoSourceId = string.Empty;
        defaultSaveButtonLabel = SaveLabel;
        isShowing = false;
        isAnimating = false;
    }

    private void FreezeScrolls()
    {
        RestoreScrolls();

        RectTransform parent = ResolveOverlayParent();
        if (parent == null)
            return;

        ScrollRect[] scrolls = parent.GetComponentsInChildren<ScrollRect>(true);
        for (int i = 0; i < scrolls.Length; i++)
        {
            ScrollRect scroll = scrolls[i];
            if (scroll == null || !scroll.enabled)
                continue;

            scroll.StopMovement();
            scroll.enabled = false;
            frozenScrolls.Add(scroll);
        }
    }

    private void RestoreScrolls()
    {
        for (int i = 0; i < frozenScrolls.Count; i++)
        {
            if (frozenScrolls[i] != null)
                frozenScrolls[i].enabled = true;
        }

        frozenScrolls.Clear();
    }

    private static void ClearSelectedObject()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private static VolFxUIDitherEffect ResolveSourceDitherEffect(Image source)
    {
        if (source == null)
            return null;

        VolFxUIDitherEffect effect =
            source.GetComponent<VolFxUIDitherEffect>();
        return effect != null && effect.isActiveAndEnabled ? effect : null;
    }

    private void ConfigureZoomDitherEffect(
        VolFxUIDitherEffect sourceDitherEffect)
    {
        if (zoomImage == null)
            return;

        if (zoomDitherEffect == null)
        {
            zoomDitherEffect =
                zoomImage.GetComponent<VolFxUIDitherEffect>();
        }

        if (sourceDitherEffect == null)
        {
            if (zoomDitherEffect != null)
                zoomDitherEffect.enabled = false;
            return;
        }

        if (zoomDitherEffect == null)
        {
            zoomDitherEffect =
                zoomImage.gameObject.AddComponent<VolFxUIDitherEffect>();
        }

        zoomDitherEffect.enabled = false;
        zoomDitherEffect.CopySettingsFrom(sourceDitherEffect);
        zoomDitherEffect.enabled = true;
    }

    private static void StretchToParent(RectTransform rectTransform)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
        rectTransform.localPosition = Vector3.zero;
        rectTransform.localScale = Vector3.one;
    }

    private static void SetRectSize(RectTransform rectTransform, Vector2 size)
    {
        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
    }

    // 루트까지 올라온 입력을 여기서 끝내 뒤쪽 ScrollRect/윈도우/선택 UI로 흘러가지 않게 한다.
    private sealed class OverlayInputBlocker : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerClickHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler,
        IScrollHandler,
        IMoveHandler,
        ISubmitHandler,
        ICancelHandler
    {
        public void OnPointerDown(PointerEventData eventData) => Use(eventData);
        public void OnPointerUp(PointerEventData eventData) => Use(eventData);
        public void OnPointerClick(PointerEventData eventData) => Use(eventData);
        public void OnBeginDrag(PointerEventData eventData) => Use(eventData);
        public void OnDrag(PointerEventData eventData) => Use(eventData);
        public void OnEndDrag(PointerEventData eventData) => Use(eventData);
        public void OnScroll(PointerEventData eventData) => Use(eventData);
        public void OnMove(AxisEventData eventData) => Use(eventData);
        public void OnSubmit(BaseEventData eventData) => Use(eventData);
        public void OnCancel(BaseEventData eventData) => Use(eventData);

        private static void Use(BaseEventData eventData)
        {
            eventData?.Use();
        }
    }
}
