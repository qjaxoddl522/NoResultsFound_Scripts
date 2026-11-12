using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Keeps standalone presentation cameras and screen-space UI inside a fixed
/// 1920x1080 logical area. The unused display area is owned by CameraLetterbox.
/// </summary>
[DefaultExecutionOrder(-1100)]
public sealed class FixedAspectRatioRuntime : MonoBehaviour
{
    public const float TargetAspect = 16f / 9f;

    public static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

    private static FixedAspectRatioRuntime instance;

    private Camera primaryCamera;
    private int lastScreenWidth = -1;
    private int lastScreenHeight = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (instance != null)
            return;

        GameObject host = new GameObject(nameof(FixedAspectRatioRuntime));
        DontDestroyOnLoad(host);
        instance = host.AddComponent<FixedAspectRatioRuntime>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (instance == this)
            instance = null;
    }

    private void Start()
    {
        RefreshScenePresentation();
    }

    private void Update()
    {
        int width = Mathf.Max(1, Screen.width);
        int height = Mathf.Max(1, Screen.height);
        if (width != lastScreenWidth
            || height != lastScreenHeight
            || primaryCamera == null
            || !primaryCamera.isActiveAndEnabled)
        {
            RefreshScenePresentation();
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshScenePresentation();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
            RefreshScenePresentation();
    }

    public static Rect CalculateContentRect(int screenWidth, int screenHeight)
    {
        float windowAspect = Mathf.Max(1, screenWidth)
            / (float)Mathf.Max(1, screenHeight);
        return CameraLetterbox.CalculateContentRect(windowAspect, TargetAspect);
    }

    /// <summary>
    /// Registers a canvas created after scene loading. Existing scene canvases
    /// are configured automatically by the runtime bootstrap.
    /// </summary>
    public static void ConfigureOverlayCanvas(Canvas canvas)
    {
        if (!Application.isPlaying || canvas == null)
            return;

        Canvas rootCanvas = canvas.rootCanvas;
        if (rootCanvas == null
            || rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            || rootCanvas.GetComponent<FixedAspectRatioExclusion>() != null)
        {
            return;
        }

        Camera outputCamera = ResolveOutputCamera();
        if (outputCamera == null)
            return;

        ConfigureCanvas(rootCanvas, outputCamera);
    }

    public static void ConfigureCanvas(Canvas canvas, Camera outputCamera)
    {
        if (canvas == null || outputCamera == null)
            return;

        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = outputCamera;
        canvas.planeDistance = CalculateCanvasPlaneDistance(outputCamera);

        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null)
            scaler = canvas.gameObject.AddComponent<CanvasScaler>();

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    private void RefreshScenePresentation()
    {
        lastScreenWidth = Mathf.Max(1, Screen.width);
        lastScreenHeight = Mathf.Max(1, Screen.height);

        Camera[] cameras = FindObjectsByType<Camera>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        primaryCamera = ResolveOutputCamera(cameras);

        CameraLetterbox letterbox = null;
        if (primaryCamera != null)
        {
            letterbox = primaryCamera.GetComponent<CameraLetterbox>();
            if (letterbox == null)
                letterbox = primaryCamera.gameObject.AddComponent<CameraLetterbox>();
        }

        Canvas[] canvases = FindObjectsByType<Canvas>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
            ConfigureOverlayCanvas(canvases[i]);

        // CameraLetterbox also polls Screen.width/height in LateUpdate, but a
        // forced refresh here keeps its viewport and blocking bars synchronized
        // in the same frame that the standalone window or display mode changes.
        letterbox?.RefreshNow();
    }

    private static Camera ResolveOutputCamera()
    {
        if (instance != null
            && instance.primaryCamera != null
            && instance.primaryCamera.isActiveAndEnabled)
        {
            return instance.primaryCamera;
        }

        Camera[] cameras = FindObjectsByType<Camera>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        return ResolveOutputCamera(cameras);
    }

    private static Camera ResolveOutputCamera(Camera[] cameras)
    {
        Camera taggedMain = Camera.main;
        if (IsPresentationCamera(taggedMain))
            return taggedMain;

        Camera best = null;
        for (int i = 0; cameras != null && i < cameras.Length; i++)
        {
            Camera candidate = cameras[i];
            if (!IsPresentationCamera(candidate))
                continue;

            if (best == null || candidate.depth > best.depth)
                best = candidate;
        }

        return best;
    }

    private static bool IsPresentationCamera(Camera camera)
    {
        return camera != null
            && camera.isActiveAndEnabled
            && camera.targetTexture == null
            && camera.targetDisplay == 0;
    }

    private static float CalculateCanvasPlaneDistance(Camera camera)
    {
        float minimum = camera.nearClipPlane + 0.01f;
        float maximum = Mathf.Max(minimum, camera.farClipPlane - 0.01f);
        return Mathf.Clamp(100f, minimum, maximum);
    }
}

/// <summary>
/// Marks a full-display compositor canvas that must not be constrained again.
/// </summary>
[DisallowMultipleComponent]
public sealed class FixedAspectRatioExclusion : MonoBehaviour
{
}
