using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(-1000)]
public class CameraLetterbox : MonoBehaviour
{
    [SerializeField] private float targetAspect = 16f / 9f;
    [SerializeField] private Color letterboxColor = Color.black;
    [SerializeField] private bool createOverlayBars = true;
    [SerializeField] private int overlaySortingOrder = 32767;
    [SerializeField] private bool blockRaycasts = true;
    [SerializeField] private bool resetCameraRectOnDisable = true;

    private Camera targetCamera;
    private RectTransform overlayRoot;
    private Image topBar;
    private Image bottomBar;
    private Image leftBar;
    private Image rightBar;
    private int lastScreenWidth = -1;
    private int lastScreenHeight = -1;

    public float TargetAspect => Mathf.Max(0.01f, targetAspect);
    public Rect ContentRect { get; private set; } = new Rect(0f, 0f, 1f, 1f);
    public Rect ContentPixelRect { get; private set; } = new Rect(0f, 0f, 1f, 1f);

    private void Awake()
    {
        targetCamera = GetComponent<Camera>();
    }

    private void OnEnable()
    {
        if (targetCamera == null)
            targetCamera = GetComponent<Camera>();

        ApplyLetterbox(true);
    }

    private void LateUpdate()
    {
        ApplyLetterbox(false);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
            RefreshNow();
    }

    /// <summary>
    /// Immediately reapplies the camera viewport and overlay bars. This is used
    /// after a standalone window resize, display-mode change, or scene refresh.
    /// </summary>
    public void RefreshNow()
    {
        if (targetCamera == null)
            targetCamera = GetComponent<Camera>();

        ApplyLetterbox(true);
    }

    private void OnDisable()
    {
        if (resetCameraRectOnDisable && targetCamera != null)
            targetCamera.rect = new Rect(0f, 0f, 1f, 1f);

        ContentRect = new Rect(0f, 0f, 1f, 1f);
        ContentPixelRect = new Rect(
            0f,
            0f,
            Mathf.Max(1, Screen.width),
            Mathf.Max(1, Screen.height));

        DestroyOverlay();
    }

    private void ApplyLetterbox(bool force)
    {
        if (targetCamera == null)
            return;

        int screenWidth = Mathf.Max(1, Screen.width);
        int screenHeight = Mathf.Max(1, Screen.height);

        if (!force && screenWidth == lastScreenWidth && screenHeight == lastScreenHeight)
            return;

        lastScreenWidth = screenWidth;
        lastScreenHeight = screenHeight;

        float safeTargetAspect = Mathf.Max(0.01f, targetAspect);
        float windowAspect = (float)screenWidth / screenHeight;
        Rect cameraRect = CalculateContentRect(windowAspect, safeTargetAspect);

        ContentRect = cameraRect;
        ContentPixelRect = CalculatePixelRect(
            cameraRect,
            screenWidth,
            screenHeight);

        targetCamera.rect = cameraRect;

        if (createOverlayBars)
            UpdateOverlay(cameraRect);
        else
            DestroyOverlay();
    }

    public static Rect CalculateContentRect(float windowAspect, float targetAspect)
    {
        windowAspect = Mathf.Max(0.01f, windowAspect);
        targetAspect = Mathf.Max(0.01f, targetAspect);

        if (windowAspect > targetAspect)
        {
            float width = targetAspect / windowAspect;
            float x = (1f - width) * 0.5f;
            return new Rect(x, 0f, width, 1f);
        }

        float height = windowAspect / targetAspect;
        float y = (1f - height) * 0.5f;
        return new Rect(0f, y, 1f, height);
    }

    public static Rect CalculatePixelRect(
        Rect normalizedRect,
        int screenWidth,
        int screenHeight)
    {
        float width = Mathf.Max(1, screenWidth);
        float height = Mathf.Max(1, screenHeight);
        return new Rect(
            normalizedRect.x * width,
            normalizedRect.y * height,
            normalizedRect.width * width,
            normalizedRect.height * height);
    }

    private void UpdateOverlay(Rect contentRect)
    {
        EnsureOverlay();

        float left = contentRect.xMin;
        float right = 1f - contentRect.xMax;
        float bottom = contentRect.yMin;
        float top = 1f - contentRect.yMax;

        SetBar(topBar, new Vector2(0f, 1f - top), new Vector2(1f, 1f), top > 0.0001f);
        SetBar(bottomBar, new Vector2(0f, 0f), new Vector2(1f, bottom), bottom > 0.0001f);
        SetBar(leftBar, new Vector2(0f, bottom), new Vector2(left, 1f - top), left > 0.0001f);
        SetBar(rightBar, new Vector2(1f - right, bottom), new Vector2(1f, 1f - top), right > 0.0001f);
    }

    private void EnsureOverlay()
    {
        if (overlayRoot != null)
            return;

        GameObject root = new GameObject(
            "LetterboxOverlay",
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(FixedAspectRatioExclusion));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = overlaySortingOrder;

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        overlayRoot = root.GetComponent<RectTransform>();
        overlayRoot.anchorMin = Vector2.zero;
        overlayRoot.anchorMax = Vector2.one;
        overlayRoot.offsetMin = Vector2.zero;
        overlayRoot.offsetMax = Vector2.zero;
        overlayRoot.localScale = Vector3.one;
        overlayRoot.localPosition = Vector3.zero;

        topBar = CreateBar("TopBar", overlayRoot);
        bottomBar = CreateBar("BottomBar", overlayRoot);
        leftBar = CreateBar("LeftBar", overlayRoot);
        rightBar = CreateBar("RightBar", overlayRoot);
    }

    private Image CreateBar(string barName, Transform parent)
    {
        GameObject bar = new GameObject(barName, typeof(Image));
        bar.transform.SetParent(parent, false);

        RectTransform rectTransform = bar.GetComponent<RectTransform>();
        rectTransform.localPosition = Vector3.zero;
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;

        Image image = bar.GetComponent<Image>();
        image.color = letterboxColor;
        image.raycastTarget = blockRaycasts;
        return image;
    }

    private static void SetBar(Image image, Vector2 anchorMin, Vector2 anchorMax, bool active)
    {
        if (image == null)
            return;

        image.gameObject.SetActive(active);

        RectTransform rectTransform = image.rectTransform;
        rectTransform.anchorMin = anchorMin;
        rectTransform.anchorMax = anchorMax;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
        rectTransform.anchoredPosition3D = Vector3.zero;
    }

    private void DestroyOverlay()
    {
        if (overlayRoot == null)
            return;

        if (Application.isPlaying)
            Destroy(overlayRoot.gameObject);
        else
            DestroyImmediate(overlayRoot.gameObject);

        overlayRoot = null;
        topBar = null;
        bottomBar = null;
        leftBar = null;
        rightBar = null;
    }
}
